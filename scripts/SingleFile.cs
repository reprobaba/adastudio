// Compiled with BundleFiles.cs and SINGLE_FILE. Only the verified payload reader is shared.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static partial class BundleFiles
{
    static string BundleId(){
        using(var m=Resource("manifest"))
        using(var sha=SHA256.Create())
            return typeof(BundleFiles).Assembly.GetName().Version.ToString(3)+"-"+
                BitConverter.ToString(sha.ComputeHash(m)).Replace("-","").Substring(0,20);
    }

    static bool IsLink(string path){
        return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;
    }

    // Do not run additional DLLs, stale files, or linked files from a modified cache.
    static bool Intact(string folder){
        if(!Directory.Exists(folder)||IsLink(folder))return false;
        var remaining=Contents();
        var pending=new Stack<string>();
        pending.Push(folder);
        while(pending.Count>0){
            foreach(string path in Directory.EnumerateFileSystemEntries(pending.Pop())){
                if(IsLink(path))return false;
                if(Directory.Exists(path)){pending.Push(path);continue;}
                string name=path.Substring(folder.Length+1).Replace('\\','/');
                string expected;
                if(!remaining.TryGetValue(name,out expected)||Hash(path)!=expected)return false;
                remaining.Remove(name);
            }
        }
        return remaining.Count==0;
    }

    static ProcessStartInfo Prepare(string root){
        string id=BundleId();
        Directory.CreateDirectory(root);
        if(IsLink(root))throw new IOException("Ada çalışma klasörü bir bağlantı olamaz.");
        using(var gate=new Mutex(false,@"Local\AdaStudio_Bundle_"+id)){
            try{
                if(!gate.WaitOne(TimeSpan.FromMinutes(3)))throw new IOException("Diğer Ada açılışı henüz tamamlanmadı.");
            }catch(AbandonedMutexException){ /* the previous launch stopped mid-extraction */ }
            try{
                for(int i=0;i<32;i++){
                    var folder=Path.Combine(root,id+(i==0?"":"-"+i));
                    if(File.Exists(folder))continue;
                    if(Directory.Exists(folder)){
                        if(!Intact(folder))continue; // preserve modified files, recover in a new directory
                    }else{
                        var scratch=Path.Combine(root,"new-"+Guid.NewGuid().ToString("N").Substring(0,20));
                        Directory.CreateDirectory(scratch);
                        if(IsLink(scratch))throw new InvalidDataException();
                        Extract(scratch); // each entry checked against its embedded SHA-256 before publication
                        Directory.Move(scratch,folder);
                    }
                    return new ProcessStartInfo(Path.Combine(folder,"Ada.exe")){
                        WorkingDirectory=folder,Arguments=String.Empty,UseShellExecute=false
                    };
                }
                throw new IOException("Ada çalışma klasöründe çok fazla değiştirilmiş kopya var.");
            }finally{gate.ReleaseMutex();}
        }
    }

    // No desktop, registry, network, user profile or child process in this path.
    static int CheckPackage(){
        string root=Path.Combine(Path.GetTempPath(),"Ada-"+Guid.NewGuid().ToString("N").Substring(0,16));
        var initial=Prepare(root);
        if(initial.Arguments!=""||initial.UseShellExecute||
            initial.FileName!=Path.Combine(initial.WorkingDirectory,"Ada.exe")||
            !File.Exists(initial.FileName)||!Intact(initial.WorkingDirectory))return 3;
        if(Prepare(root).FileName!=initial.FileName)return 4;
        string sample=Path.Combine(initial.WorkingDirectory,"README.md");
        File.AppendAllText(sample,"check");
        var repaired=Prepare(root);
        if(repaired.WorkingDirectory==initial.WorkingDirectory||
            !File.ReadAllText(sample).EndsWith("check")||!Intact(repaired.WorkingDirectory))return 5;
        return 0;
    }

    [STAThread] static int Main(string[] args){
        AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
        AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
        if(args.Length==1&&args[0]=="--check-package"){
            try{return CheckPackage();}catch(Exception error){Console.Error.WriteLine(error);return 2;}
        }
        // Never pass command line switches from a shortcut to the desktop application.
        try{
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if(String.IsNullOrEmpty(local))throw new IOException("Yerel uygulama klasörü bulunamadı.");
            string parent=Path.Combine(local,"AdaStudio");
            if(Directory.Exists(parent)&&IsLink(parent))throw new IOException("Bağlantılı klasör kullanılamaz.");
            string root=Path.Combine(parent,"Runtime");
            Application.EnableVisualStyles();
            using(var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using(var window=new Form()){
                window.Text="Ada";
                window.Icon=icon;
                window.StartPosition=FormStartPosition.CenterScreen;
                window.FormBorderStyle=FormBorderStyle.FixedDialog;
                window.MaximizeBox=false;
                window.BackColor=Color.FromArgb(19,22,31);
                window.ClientSize=new Size(365,92);
                window.Controls.Add(new Label{Text="Ada hazırlanıyor…",ForeColor=Color.White,
                    Location=new Point(20,16),Size=new Size(325,30),Font=new Font("Segoe UI",12)});
                window.Controls.Add(new ProgressBar{Style=ProgressBarStyle.Marquee,MarqueeAnimationSpeed=25,
                    Location=new Point(24,59),Size=new Size(317,6)});
                ProcessStartInfo start=null;
                Exception problem=null;
                window.Shown+=async delegate{
                    try{start=await Task.Run(()=>Prepare(root));}
                    catch(Exception e){problem=e;}
                    finally{if(!window.IsDisposed)window.Close();}
                };
                Application.Run(window);
                if(problem!=null)throw problem;
                if(start==null)return 0;
                using(var child=Process.Start(start)){
                    if(child==null)throw new IOException("Ada başlatılamadı.");
                }
            }
            return 0;
        }catch(Exception e){
            MessageBox.Show("Ada başlatılamadı. Yerel diskte yeterli alan ve yazma izni olduğunu kontrol et.\n\n"+
                e.Message,"Ada",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
}
