using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AdaStudio {
    // Only --verify uses these sources. Never sample the user's desktop in automated runs.
    internal sealed partial class App {
        [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc,IntPtr bitmap);
        [DllImport("gdi32")] static extern bool DeleteObject(IntPtr bitmap);
        [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
        int testFrames;
        byte[] TestMonitorPreview(){
            var frame=System.Threading.Interlocked.Increment(ref testFrames);
            using(var sample=new Bitmap(Path.Combine(verify,frame%2==0?"home2.png":"home.png"))){
                IntPtr dc=CreateCompatibleDC(IntPtr.Zero);
                IntPtr bitmap=sample.GetHbitmap(),old=SelectObject(dc,bitmap);
                try{return Desktop.MonitorPreview(dc,new Rectangle(System.Drawing.Point.Empty,sample.Size));}
                finally{SelectObject(dc,old);DeleteObject(bitmap);DeleteDC(dc);}
            }
        }

        sealed class SampleWindow : Form {
            protected override bool ShowWithoutActivation=>true;
            public readonly LiveSource Source;
            public SampleWindow(string title,string app,Color color,string body,string executable){
                StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;
                FormBorderStyle=FormBorderStyle.None;
                Bounds=new Rectangle(-12000,-12000,800,450);
                Text=title;BackColor=color;
                if(File.Exists(executable))Icon=System.Drawing.Icon.ExtractAssociatedIcon(executable);
                if(body!=null){
                    Controls.Add(new Label{Text=title,Bounds=new Rectangle(48,46,710,68),ForeColor=Color.White,
                        Font=new Font("Segoe UI",29,System.Drawing.FontStyle.Bold)});
                    Controls.Add(new Label{Text=body,Bounds=new Rectangle(50,140,710,270),ForeColor=Color.White,
                        Font=new Font("Segoe UI",20)});
                }
                Show();
                using(var process=Process.GetCurrentProcess()){
                    var target=new Target{Handle=Handle,Pid=process.Id,Started=process.StartTime.ToUniversalTime().Ticks,Title=title,App=app};
                    Source=new LiveSource{Window=target,Label=target.ToString()};
                }
            }
        }
        readonly List<SampleWindow> samples=new List<SampleWindow>();
        List<LiveSource> TestSources(){
            var list=LiveSource.List(true);
            foreach(var sample in samples)list.Add(sample.Source);
            return list;
        }
        void StartSamples(){
            string system=Environment.SystemDirectory;
            samples.Add(new SampleWindow("Tasarım notları","Not Defteri",Color.FromArgb(41,48,66),
                "01     Renk ve tipografi\n\n02     Yeni paylaşım paneli\n\n03     Pencere önizlemeleri",Path.Combine(system,"notepad.exe")));
            var homeWindow=new SampleWindow("Ada Studio","Ada",Color.Black,null,System.Windows.Forms.Application.ExecutablePath);
            using(var bitmap=new Bitmap(Path.Combine(verify,"home.png")))
                homeWindow.BackgroundImage=new Bitmap(bitmap,homeWindow.ClientSize);
            samples.Add(homeWindow);
            samples.Add(new SampleWindow("Performans","Görev Yöneticisi",Color.FromArgb(16,93,101),
                "İşlemci        % 12\n\nBellek          % 38\n\nDisk              % 1",Path.Combine(system,"taskmgr.exe")));
            samples.Add(new SampleWindow("Standart","Hesap Makinesi",Color.FromArgb(93,64,156),
                "128 × 12\n\n1.536",Path.Combine(system,"calc.exe")));
            samples.Add(new SampleWindow("Belgeler","Dosya Gezgini",Color.FromArgb(42,68,98),"Projeler\n\nNotlar",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")));
        }
        void EndSamples(){
            foreach(var sample in samples){
                sample.BackgroundImage?.Dispose();
                var artwork=sample.Icon;
                sample.Dispose();
                artwork?.Dispose();
            }
            samples.Clear();
        }
    }
}
