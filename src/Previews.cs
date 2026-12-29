using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace AdaStudio {
    internal static partial class Desktop {
        [DllImport("user32")] static extern bool IsHungAppWindow(IntPtr window);
        [DllImport("user32")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
        [DllImport("user32")] static extern bool GetWindowDisplayAffinity(IntPtr window,out uint affinity);
        [DllImport("gdi32")] static extern int SetStretchBltMode(IntPtr dc,int mode);
        [DllImport("gdi32")] static extern bool SetBrushOrgEx(IntPtr dc,int x,int y,IntPtr previous);
        [DllImport("gdi32")] static extern bool StretchBlt(IntPtr dest,int x,int y,int width,int height,
            IntPtr from,int sx,int sy,int sw,int sh,int op);

        // Hardware-accelerated and protected windows can return an entirely black surface.
        static bool BlankPreview(Bitmap b){
            for(int y=0;y<b.Height;y+=Math.Max(1,b.Height/14))
                for(int x=0;x<b.Width;x+=Math.Max(1,b.Width/20)){
                    var pixel=b.GetPixel(x,y);
                    if(pixel.R>4||pixel.G>4||pixel.B>4)return false;
                }
            return true;
        }

        internal static byte[] WindowPreview(Target target,out string message){
            message="Önizleme yok";
            Check(target);
            if(IsIconic(target.Handle)){message="Küçültüldü";return null;}
            if(IsHungAppWindow(target.Handle)){message="Yanıt vermiyor";return null;}
            if(GetWindowDisplayAffinity(target.Handle,out uint affinity)&&affinity!=0){
                message="Korumalı pencere";return null;
            }
            // Never replace an inaccessible window with a crop of whatever is on top of it.
            return Capture(Bounds(target),target,true)?.Jpeg;
        }

        internal static byte[] MonitorPreview(Rectangle bounds){
            IntPtr dc=GetDC(IntPtr.Zero);
            if(dc==IntPtr.Zero)return null;
            try{return MonitorPreview(dc,bounds);}
            finally{ReleaseDC(IntPtr.Zero,dc);}
        }
        // Scale straight into the small output surface, even for 4K monitors.
        internal static byte[] MonitorPreview(IntPtr src,Rectangle bounds){
            double scale=Math.Min(1,Math.Min(640.0/bounds.Width,360.0/bounds.Height));
            int w=Math.Max(1,(int)(bounds.Width*scale)),h=Math.Max(1,(int)(bounds.Height*scale));
            using(var bitmap=new Bitmap(w,h,PixelFormat.Format24bppRgb))
            using(var stream=new MemoryStream()){
                using(var output=Graphics.FromImage(bitmap)){
                    IntPtr dest=output.GetHdc();
                    try{
                        SetStretchBltMode(dest,4); // HALFTONE
                        SetBrushOrgEx(dest,0,0,IntPtr.Zero);
                        if(!StretchBlt(dest,0,0,w,h,src,bounds.X,bounds.Y,bounds.Width,bounds.Height,0x00CC0020))
                            return null;
                    }finally{output.ReleaseHdc(dest);}
                }
                bitmap.Save(stream,ImageFormat.Jpeg);
                return stream.ToArray();
            }
        }
    }

    internal sealed partial class App {
        CancellationTokenSource previewSession;
        readonly SemaphoreSlim windowSlots=new SemaphoreSlim(2);
        readonly SemaphoreSlim screenSlots=new SemaphoreSlim(1);
        readonly ConcurrentDictionary<IntPtr,byte> rendering=new ConcurrentDictionary<IntPtr,byte>();
        void CancelPreviews(){
            var previous=previewSession;
            previewSession=null;
            if(previous!=null){previous.Cancel();previous.Dispose();}
        }
        void ClearChoices(){
            CancelPreviews();
            choices.Clear();
        }
        byte[] PreviewScreen(LiveSource item){
            if(verify!=null)return TestMonitorPreview();
            return Desktop.MonitorPreview(item.ScreenBounds());
        }
        async Task<object> PreviewSource(string id){
            if(!choices.TryGetValue(id,out var item)||mini||quitting||source!=null||
                WindowState==System.Windows.WindowState.Minimized)return null;
            if(previewSession==null)previewSession=new CancellationTokenSource();
            var token=previewSession.Token;
            var target=item.Window;
            var slots=target==null?screenSlots:windowSlots;
            if(!await slots.WaitAsync(500,token))return null;
            if(token.IsCancellationRequested){slots.Release();return null;}
            // Limit outstanding PrintWindow calls even when the source application stalls.
            if(target!=null&&!rendering.TryAdd(target.Handle,0)){slots.Release();return null;}
            var work=Task.Run<object>(()=>{
                try{
                    if(token.IsCancellationRequested)return null;
                    string reason="Önizleme yok";
                    var bytes=target==null?PreviewScreen(item):Desktop.WindowPreview(target,out reason);
                    if(bytes==null)return new{reason};
                    if(token.IsCancellationRequested)return null;
                    return new{image="data:image/jpeg;base64,"+Convert.ToBase64String(bytes)};
                }catch(InvalidOperationException){return new{reason="Kaynak kullanılamıyor"};}
                catch(Exception){return new{reason="Önizleme yok"};}
                finally{
                    if(target!=null)rendering.TryRemove(target.Handle,out _);
                    slots.Release();
                }
            });
            if(await Task.WhenAny(work,Task.Delay(850,token))!=work||token.IsCancellationRequested)return null;
            return await work;
        }
    }
}
