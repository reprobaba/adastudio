using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
#if REMOVE || SINGLE_FILE
[assembly:AssemblyVersion("1.6.0.0")]
#endif
internal static partial class BundleFiles {
    static Stream Resource(string name){
        return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
    }
    static string Hash(string path){
        using(var file=File.OpenRead(path))using(var hash=SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(file)).Replace("-","");
    }
    static string Checked(string root,string relative){
        if(Path.IsPathRooted(relative)||relative.Contains(":"))throw new InvalidDataException();
        string result=Path.GetFullPath(Path.Combine(root,relative.Replace('/','\\')));
        if(!result.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
        for(var p=new DirectoryInfo(Path.GetDirectoryName(result));p!=null;p=p.Parent){
            if(p.Exists&&(p.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Bağlantılı dizin kullanılamaz.");
            if(string.Equals(p.FullName,root,StringComparison.OrdinalIgnoreCase))break;
        }
        return result;
    }
    static Dictionary<string,string> Contents(){
        var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        using(var r=new StreamReader(Resource("manifest"),Encoding.UTF8)){
            string l;while((l=r.ReadLine())!=null)result.Add(l.Substring(65),l.Substring(0,64));
        }
        return result;
    }
#if REMOVE
    const string Reg=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\AdaStudio";
    const string Title="Ada Studio";
    static string target, desktop, start;
    static string AppFile=>Path.Combine(target,"Ada.exe");
    static void RemoveShortcut(string path){
        if(!File.Exists(path))return;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(path);
        if(string.Equals((string)link.TargetPath,AppFile,StringComparison.OrdinalIgnoreCase))File.Delete(path);
    }
    static void RemoveFiles(string root){
        if(!Directory.Exists(root))return;
        var folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in Contents()){
            string p=Checked(root,entry.Key);
            if(File.Exists(p)&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)==0&&Hash(p)==entry.Value)File.Delete(p);
            for(string f=Path.GetDirectoryName(p);f!=null&&f.Length>=root.Length;f=Path.GetDirectoryName(f))folders.Add(f);
        }
        var list=new List<string>(folders);list.Sort((a,b)=>b.Length.CompareTo(a.Length));
        foreach(var f in list)if(Directory.Exists(f)&&Directory.GetFileSystemEntries(f).Length==0)Directory.Delete(f);
    }
    [STAThread] static int Main(string[] args){
        const string name="Ada Studio.lnk";
        target=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","AdaStudio");
        desktop=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),name);
        start=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),name);
        if(args.Length!=0||!File.Exists(Path.Combine(target,".ada-install"))||
           !String.Equals(Application.ExecutablePath,Path.Combine(target,"Ada-Kaldir.exe"),StringComparison.OrdinalIgnoreCase))return 1;
        if(MessageBox.Show("Ada Studio kaldırılsın mı? Değiştirdiğin dosyalar, kişisel kayıtlar ve kayıtlı anahtarlar korunur.",Title,
            MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return 0;
        try{
            if(File.Exists(AppFile))using(var app=File.Open(AppFile,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
            RemoveFiles(target);RemoveShortcut(start);RemoveShortcut(desktop);
            Registry.CurrentUser.DeleteSubKey(Reg,false);
            MessageBox.Show("Ada kaldırıldı. Bu pencere kapandıktan sonra kaldırma aracını silebilirsin.\n"+Application.ExecutablePath,Title);
            return 0;
        }catch(Exception ex){MessageBox.Show("Ada’yı kapatıp tekrar dene.\n"+ex.Message,Title);return 2;}
    }
#else
    internal static void Extract(string folder){
        var expected=Contents();
        using(var archive=new ZipArchive(Resource("payload"),ZipArchiveMode.Read)){
            foreach(var item in archive.Entries){
                if(item.Name.Length==0)continue;
                string path=Checked(folder,item.FullName);
                string hash;
                if(!expected.TryGetValue(item.FullName,out hash))throw new InvalidDataException("Dosya listesi bozuk.");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using(var input=item.Open())using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);
                if(!string.Equals(Hash(path),hash,StringComparison.Ordinal))throw new InvalidDataException("Dosya doğrulanamadı.");
                expected.Remove(item.FullName);
            }
        }
        if(expected.Count!=0)throw new InvalidDataException("Eksik kurulum dosyası.");
    }
#endif
}
