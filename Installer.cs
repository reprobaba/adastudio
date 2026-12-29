using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly:AssemblyTitle("Ada Kurulum")]
[assembly:AssemblyProduct("Ada Studio")]
[assembly:AssemblyVersion("1.6.0.0")]

internal sealed class Setup : Form {
    static readonly string destination=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","AdaStudio");
    static readonly string app=Path.Combine(destination,"Ada.exe");
    readonly CheckBox shortcut=new CheckBox();
    readonly Label message=new Label();
    readonly Button install=new Button();
    static void Unpack(string folder){
        BundleFiles.Extract(folder);
    }
    static void RegisterRemoval(){
        string tool=Path.Combine(destination,"Ada-Kaldir.exe");
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("remove"))
        using(var output=new FileStream(tool,FileMode.CreateNew))input.CopyTo(output);
        using(var reg=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\AdaStudio")){
            reg.SetValue("DisplayName","Ada Studio");reg.SetValue("DisplayVersion","1.6.0");
            reg.SetValue("DisplayIcon",app);reg.SetValue("InstallLocation",destination);
            reg.SetValue("UninstallString","\""+tool+"\"");reg.SetValue("NoModify",1);reg.SetValue("NoRepair",1);
        }
    }
    static void Link(Environment.SpecialFolder location){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic file=shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(location),"Ada Studio.lnk"));
        try{
            file.Arguments="";file.TargetPath=app;file.WorkingDirectory=destination;file.IconLocation=app+",0";file.Description="Ada · Masaüstü asistanı";file.Save();
        }finally{Marshal.FinalReleaseComObject(file);Marshal.FinalReleaseComObject(shell);}
    }
    static void Install(bool desktop){
        var stage=destination+"-staging-"+Guid.NewGuid().ToString("N");
        if(Directory.Exists(destination)&&!File.Exists(Path.Combine(destination,".ada-install")))
            throw new InvalidOperationException("Hedef klasör başka bir uygulamaya ait. "+destination);
        if(Directory.Exists(destination)&&(File.GetAttributes(destination)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidOperationException("Hedef klasör bağlantı olamaz.");
        Unpack(stage);File.WriteAllText(Path.Combine(stage,".ada-install"),"Ada Studio");
        var backup=destination+"-previous-"+Guid.NewGuid().ToString("N");
        bool existed=Directory.Exists(destination);
        if(existed)Directory.Move(destination,backup);
        try{
            Directory.Move(stage,destination);
            Link(Environment.SpecialFolder.Programs);
            if(desktop)Link(Environment.SpecialFolder.DesktopDirectory);
            RegisterRemoval();
        }catch{
            if(Directory.Exists(destination))Directory.Move(destination,stage);
            if(existed)Directory.Move(backup,destination);
            throw;
        }
    }
    Setup(){
        Text="Ada Studio";StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;
        BackColor=Color.FromArgb(3,12,20);ForeColor=Color.White;ClientSize=new Size(508,319);
        MaximizeBox=false;MinimizeBox=false;Font=new Font("Segoe UI",10);Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var mint=Color.FromArgb(100,255,218);
        Controls.Add(new Label{Text="Ada",Font=new Font("Segoe UI",28,FontStyle.Bold),ForeColor=mint,Left=26,Top=20,AutoSize=true});
        message.SetBounds(32,86,442,100);message.ForeColor=Color.FromArgb(199,217,228);
        message.Text="Türkçe masaüstü asistanı · Windows x64\n\nKurulum konumu\n"+destination;Controls.Add(message);
        shortcut.SetBounds(32,180,435,36);shortcut.Text="Masaüstü kısayolu oluştur";shortcut.Checked=true;Controls.Add(shortcut);
        var back=new Button{Text="Kapat",BackColor=Color.FromArgb(18,37,47),FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
        back.FlatAppearance.BorderSize=0;back.SetBounds(32,244,128,43);Controls.Add(back);CancelButton=back;
        install.SetBounds(266,244,205,43);install.BackColor=mint;install.ForeColor=BackColor;install.FlatStyle=FlatStyle.Flat;install.FlatAppearance.BorderSize=0;
        install.Text=File.Exists(app)?"Güncelle ve aç":"Kur ve aç";Controls.Add(install);AcceptButton=install;
        install.Click+=delegate{
            install.Enabled=false;
            try{Install(shortcut.Checked);Process.Start(new ProcessStartInfo(app){WorkingDirectory=destination,UseShellExecute=false});Close();}
            catch(Exception e){message.Text=e.Message;install.Enabled=true;}
        };
    }
    [STAThread] static int Main(string[] args){
        if(args.Length==2 && args[0]=="--extract"){
            try{Unpack(Path.GetFullPath(args[1]));return 0;}catch{return 1;}
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Setup());return 0;
    }
}
