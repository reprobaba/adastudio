using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace AdaStudio {
    internal sealed class Target {
        public IntPtr Handle;
        public int Pid;
        public long Started;
        public string Title, App;
        public override string ToString() { return Title + "  ·  " + App; }
    }
    internal sealed class Frame {
        public byte[] Jpeg;
        public Rectangle Bounds;
        public int Width, Height;
        // C# adaptation of Freefall Mapping::to_global, clients/core/src/plan.rs.
        // MIT, Copyright (c) 2026 Freefall contributors. See Freefall-LICENSE.txt.
        public Point Map(int px, int py, Rectangle current) {
            if (Width <= 0 || Height <= 0 || px < 0 || py < 0 || px >= Width || py >= Height)
                throw new InvalidOperationException("Nokta görüntünün dışında.");
            if (Bounds.Size != current.Size) throw new InvalidOperationException("Pencerenin boyutu değişti. Komutu tekrar çalıştır.");
            return new Point(current.Left + (int)((px + .5) * current.Width / Width),
                             current.Top + (int)((py + .5) * current.Height / Height));
        }
    }
    internal static partial class Desktop {
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int L,T,R,B; }
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32")] static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Rect r);
        [DllImport("user32")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] static extern bool SetCursorPos(int x,int y);
        [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int len);
        public static List<Target> Windows() {
            var list = new List<Target>();
            int own = Process.GetCurrentProcess().Id;
            EnumWindows(delegate(IntPtr h,IntPtr unused) {
                int pid, cloaked;
                if (!IsWindowVisible(h) || (DwmGetWindowAttribute(h,14,out cloaked,4)==0 && cloaked!=0)) return true;
                GetWindowThreadProcessId(h,out pid);
                if (pid==own) return true;
                var sb=new StringBuilder(512); if(GetWindowText(h,sb,sb.Capacity)==0) return true;
                try { using(var p=Process.GetProcessById(pid)) {
                    if(sb.ToString()!="Program Manager") list.Add(new Target {Handle=h,Pid=pid,Started=p.StartTime.ToUniversalTime().Ticks,Title=sb.ToString(),App=p.ProcessName});
                }} catch(System.ComponentModel.Win32Exception) {} catch(InvalidOperationException) {} catch(ArgumentException) {}
                return true;
            },IntPtr.Zero);
            return list;
        }
        public static void Check(Target t) {
            int pid;
            if(t==null) throw new InvalidOperationException("Önce bir hedef pencere seç.");
            GetWindowThreadProcessId(t.Handle,out pid);
            if(pid!=t.Pid || !IsWindowVisible(t.Handle)) throw new InvalidOperationException("Hedef pencere kapandı. Yeni bir pencere seç.");
            using(var p=Process.GetProcessById(pid)) if(p.StartTime.ToUniversalTime().Ticks!=t.Started) throw new InvalidOperationException("Hedef uygulama değişti.");
        }
        static Rectangle Bounds(Target t) {
            Check(t); Rect r;
            if(IsIconic(t.Handle) || !GetWindowRect(t.Handle,out r) || r.R<=r.L || r.B<=r.T) throw new InvalidOperationException("Hedef pencereyi simge durumundan çıkar.");
            if((long)(r.R-r.L)*(r.B-r.T)>32000000) throw new InvalidOperationException("Görüntü almak için pencereyi biraz küçült.");
            return Rectangle.FromLTRB(r.L,r.T,r.R,r.B);
        }
        public static Frame Capture(Target t) {
            Check(t);
            if(IsHungAppWindow(t.Handle))throw new InvalidOperationException("Hedef uygulama yanıt vermiyor.");
            if(GetWindowDisplayAffinity(t.Handle,out uint affinity)&&affinity!=0)
                throw new InvalidOperationException("Korumalı pencere paylaşılamıyor.");
            return Capture(Bounds(t),t);
        }
        public static Frame Capture(Rectangle b,Target t,bool thumbnail=false) {
            if(b.Width<=0 || b.Height<=0 || (long)b.Width*b.Height>64000000)
                throw new InvalidOperationException("Görüntü boyutu desteklenmiyor.");
            using(var bmp=new Bitmap(b.Width,b.Height,PixelFormat.Format24bppRgb)) {
                using(var g=Graphics.FromImage(bmp)) {
                    if(t==null)g.CopyFromScreen(b.Location,Point.Empty,b.Size,CopyPixelOperation.SourceCopy);
                    else {
                        var dc=g.GetHdc();
                        try { if(!PrintWindow(t.Handle,dc,2)) throw new InvalidOperationException("Uygulama görüntü yakalamaya izin vermedi."); }
                        finally { g.ReleaseHdc(dc); }
                    }
                }
                double scale=thumbnail?Math.Min(1.0,Math.Min(384.0/b.Width,240.0/b.Height))
                                      :Math.Min(1.0,1280.0/Math.Max(b.Width,b.Height));
                int w=Math.Max(1,(int)(scale*b.Width)), h=Math.Max(1,(int)(scale*b.Height));
                using(var smaller=new Bitmap(w,h)) using(var ms=new MemoryStream()) {
                    using(var g=Graphics.FromImage(smaller)) {
                        g.InterpolationMode=thumbnail?InterpolationMode.Bilinear:InterpolationMode.HighQualityBicubic;
                        g.DrawImage(bmp,0,0,w,h);
                    }
                    if(BlankPreview(smaller)){
                        if(thumbnail)return null;
                        throw new InvalidOperationException("Görüntü boş. Hedefi görünür hale getirip tekrar dene.");
                    }
                    smaller.Save(ms,ImageFormat.Jpeg); if(t!=null)Check(t);
                    return new Frame {Bounds=b,Width=w,Height=h,Jpeg=ms.ToArray()};
                }
            }
        }
        static List<AutomationElement> Elements(Target t) {
            Check(t); var root=AutomationElement.FromHandle(t.Handle);
            var nodes=new List<AutomationElement>(); var q=new Queue<AutomationElement>(); q.Enqueue(root);
            var walk=TreeWalker.ControlViewWalker;
            int visited=0;
            while(q.Count>0 && visited++<320) {
                var el=q.Dequeue(); if(el.Current.IsPassword) continue;
                if(!el.Current.IsOffscreen) nodes.Add(el);
                for(var child=walk.GetFirstChild(el);child!=null && nodes.Count+q.Count<320;child=walk.GetNextSibling(child))
                    q.Enqueue(child);
            }
            return nodes;
        }
        public static string Read(Target t) {
            var names=Elements(t).Select(e=>e.Current.Name).Where(s=>!String.IsNullOrWhiteSpace(s)).Distinct().Take(26).ToArray();
            return names.Length==0 ? "Bu pencere erişilebilir metin sunmuyor. Görsel modelle inceleyebilirsin." : String.Join("   ·   ",names);
        }
        static AutomationElement Button(Target t,string name) {
            var matches=Elements(t).Where(e=>e.Current.IsEnabled && String.Equals(e.Current.Name.Trim(),name.Trim(),StringComparison.CurrentCultureIgnoreCase))
                .Where(e=>e.GetSupportedPatterns().Any(p=>p==InvokePattern.Pattern || p==TogglePattern.Pattern || p==SelectionItemPattern.Pattern)).ToList();
            if(matches.Count!=1) throw new InvalidOperationException(matches.Count==0?"Bu adla bir düğme bulunamadı. “Ekranı oku” ile adları görebilirsin.":"Aynı adlı birkaç düğme var. Görsel modda konumunu belirt.");
            return matches[0];
        }
        public static void Press(Target t,string name,CancellationToken token=default(CancellationToken)) {
            var e=Button(t,name); Check(t);
            token.ThrowIfCancellationRequested();
            object p;
            if(e.TryGetCurrentPattern(TogglePattern.Pattern,out p)) ((TogglePattern)p).Toggle();
            else if(e.TryGetCurrentPattern(SelectionItemPattern.Pattern,out p)) ((SelectionItemPattern)p).Select();
            else ((InvokePattern)e.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        }
        public static void Write(Target t,string value,CancellationToken token,bool append=false) {
            var fields=Elements(t).Where(e=>e.Current.ControlType==ControlType.Edit && e.Current.IsEnabled)
                .Select(e=> {object p; return e.TryGetCurrentPattern(ValuePattern.Pattern,out p) && !((ValuePattern)p).Current.IsReadOnly ? e : null;})
                .Where(e=>e!=null).ToList();
            var field=fields.FirstOrDefault(e=>e.Current.HasKeyboardFocus);
            if(field==null && fields.Count==1) field=fields[0];
            if(field==null) throw new InvalidOperationException("Tek bir düzenlenebilir alan bulunamadı. Hedef uygulamada metin alanını seç.");
            Check(t); if(field.Current.IsPassword) throw new InvalidOperationException("Parola alanına yazılamaz.");
            var pattern=(ValuePattern)field.GetCurrentPattern(ValuePattern.Pattern);
            if(append)value=pattern.Current.Value+value;
            token.ThrowIfCancellationRequested();pattern.SetValue(value);
        }
        static bool Similar(Frame a,Frame b,int px,int py) {
            using(var sa=new MemoryStream(a.Jpeg)) using(var sb=new MemoryStream(b.Jpeg))
            using(var x=new Bitmap(sa)) using(var y=new Bitmap(sb)) {
                if(x.Size!=y.Size) return false;
                int n=0,err=0;
                for(int i=Math.Max(0,px-30);i<Math.Min(x.Width,px+31);i+=3)
                for(int j=Math.Max(0,py-20);j<Math.Min(x.Height,py+21);j+=3) {
                    var c=x.GetPixel(i,j);var d=y.GetPixel(i,j);
                    err+=Math.Abs(c.R-d.R)+Math.Abs(c.G-d.G)+Math.Abs(c.B-d.B);n+=3;
                }
                return n>0 && err/n<14;
            }
        }
    }
}
