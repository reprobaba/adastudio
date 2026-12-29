using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace AdaStudio {
    internal sealed class LiveSource {
        public Target Window;
        public string Device,Label,DisplayName,Resolution;
        public bool Primary;
        public Intent LastScroll;
        public override string ToString(){return Label;}
        public static List<LiveSource> List(bool screensOnly=false){
            var sources=new List<LiveSource>();
            int i=0;
            foreach(var screen in Screen.AllScreens){
                string name="Ekran "+(++i);
                string resolution=screen.Bounds.Width+" × "+screen.Bounds.Height;
                sources.Add(new LiveSource{Device=screen.DeviceName,DisplayName=name,Resolution=resolution,Primary=screen.Primary,
                    Label=name+" · "+resolution+(screen.Primary?" (ana ekran)":"")});
            }
            if(!screensOnly)sources.AddRange(Desktop.Windows().Select(t=>new LiveSource{Window=t,Label=t.ToString()}));
            return sources;
        }
        public void Validate(){
            if(Window!=null)Desktop.Check(Window);
            else ScreenBounds();
        }
        internal Rectangle ScreenBounds(){
            var screen=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==Device);
            if(screen==null)throw new InvalidOperationException("Paylaşılan ekranın bağlantısı kesildi.");
            return screen.Bounds;
        }
        public Frame Capture(){return Window==null?Desktop.Capture(ScreenBounds(),null):Desktop.Capture(Window);}
    }
    internal sealed class LiveFrame {
        public const int Footer=26;
        public readonly int Id;
        public readonly Frame Original;
        public readonly DateTime Created=DateTime.UtcNow;
        public readonly byte[] Video;
        public LiveFrame(int id,Frame original){
            Id=id;Original=original;
            using(var stream=new MemoryStream(original.Jpeg))
            using(var source=new Bitmap(stream))
            using(var marked=new Bitmap(original.Width,original.Height+Footer))
            using(var font=new Font("Segoe UI",13,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var output=new MemoryStream()){
                using(var g=Graphics.FromImage(marked)){
                    g.Clear(Color.FromArgb(22,30,26));g.DrawImageUnscaled(source,0,0);
                    g.DrawString("FRAME "+id,font,Brushes.White,5,original.Height+3);
                }
                marked.Save(output,ImageFormat.Jpeg);Video=output.ToArray();
            }
        }
        public Point Pixel(int x,int y){
            if(x<0||x>1000||y<0||y>1000)throw new InvalidOperationException("Nokta ekranın dışında.");
            int px=(int)Math.Round(x*(Original.Width-1)/1000.0);
            int py=(int)Math.Round(y*(Original.Height+Footer-1)/1000.0);
            if(py>=Original.Height)throw new InvalidOperationException("Nokta görüntünün bilgi satırında.");
            return new Point(px,py);
        }
    }
}
