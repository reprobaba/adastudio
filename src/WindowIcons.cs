using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace AdaStudio {
    internal static partial class Desktop {
        const uint WM_GETICON=0x007f, SMTO_ABORTIFHUNG=2;
        const int ICON_SMALL=0, ICON_BIG=1, ICON_SMALL2=2, GCLP_HICON=-14, GCLP_HICONSM=-34;
        [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")]
        static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam,
                                               uint flags,uint milliseconds,out IntPtr result);
        [DllImport("user32.dll",EntryPoint="GetClassLongPtrW")]
        static extern IntPtr GetClassLongPtr(IntPtr hwnd,int index);
        [DllImport("user32.dll")] static extern IntPtr CopyIcon(IntPtr icon);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);

        static IntPtr QueryIcon(IntPtr window,int type){
            var ok=SendMessageTimeout(window,WM_GETICON,new IntPtr(type),IntPtr.Zero,SMTO_ABORTIFHUNG,90,out var handle);
            return ok==IntPtr.Zero?IntPtr.Zero:handle;
        }
        static string PngIcon(IntPtr icon){
            var image=Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using(var stream=new MemoryStream()){
                encoder.Save(stream);
                return "data:image/png;base64,"+Convert.ToBase64String(stream.ToArray());
            }
        }
        static string WindowIcon(Target target){
            var hwnd=target.Handle;
            var handle=QueryIcon(hwnd,ICON_BIG);
            if(handle==IntPtr.Zero)handle=QueryIcon(hwnd,ICON_SMALL2);
            if(handle==IntPtr.Zero)handle=QueryIcon(hwnd,ICON_SMALL);
            if(handle==IntPtr.Zero)handle=GetClassLongPtr(hwnd,GCLP_HICON);
            if(handle==IntPtr.Zero)handle=GetClassLongPtr(hwnd,GCLP_HICONSM);
            if(handle==IntPtr.Zero||handle==SystemIcons.Application.Handle)return null;
            // The original handle belongs to the other application.
            var copy=CopyIcon(handle);
            if(copy==IntPtr.Zero)return null;
            try{return PngIcon(copy);}
            finally{DestroyIcon(copy);}
        }
        internal static string AppIcon(Target target){
            try{
                Check(target);
                string result=null;
                try{result=WindowIcon(target);}
                catch(Exception e) when(e is ExternalException||e is ArgumentException||e is InvalidOperationException){}
                if(result==null){
                    using(var process=Process.GetProcessById(target.Pid))
                    using(var executable=process.MainModule){
                        string path=executable.FileName;
                        if(path.StartsWith(@"\\",StringComparison.Ordinal))return null;
                        using(var icon=Icon.ExtractAssociatedIcon(path)){
                            if(icon!=null)result=PngIcon(icon.Handle);
                        }
                    }
                }
                Check(target);
                return result;
            }catch(Exception){
                // A closing or inaccessible window can still be shown with the generic glyph.
                return null;
            }
        }
    }
    internal sealed partial class App {
        async Task<string> SourceIcon(string id){
            if(!choices.TryGetValue(id,out var item)||item.Window==null)return null;
            var icon=await Task.Run(()=>Desktop.AppIcon(item.Window));
            return choices.ContainsKey(id)?icon:null;
        }
    }
}
