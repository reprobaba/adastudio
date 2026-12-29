using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AdaStudio {
    // Resolve names locally. A model never supplies a path, arguments, or a shell verb.
    internal sealed class ProgramEntry {
        public readonly string Name,File,Args;
        public ProgramEntry(string name,string file,string args=""){Name=name;File=file;Args=args;}
        public string Identity=>File+"|"+Args;
        public void Open(){
            Process.Start(new ProcessStartInfo(File,Args){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(File)});
        }
    }
    internal static class Programs {
        static readonly object gate=new object();
        static Task<ProgramEntry[]> pending;
        static DateTime refreshed;
        static readonly Regex Excluded=new Regex(@"^(cmd|powershell(_ise)?|pwsh|wt|windowsterminal|conhost|cscript|wscript|mshta|rundll32|regsvr32|msiexec|regedit|reg|schtasks|wsl|bash|pythonw?[0-9.]*|node|mmc|unins.*|uninstall.*|setup)$",RegexOptions.IgnoreCase);
        static readonly Regex PackageId=new Regex(@"^[A-Za-z0-9][\w.\-]{1,190}![\w.\-]{1,100}$");
        static bool AllowedName(string name){
            return !String.IsNullOrWhiteSpace(name)&&name.Length<=100&&!Regex.IsMatch(Intent.Simple(name),
                @"\b(uninstall|kaldir|remove|setup|powershell|komut istemi|terminal|command prompt|registry editor|kayit defteri duzenleyicisi)\b");
        }
        static void Release(object obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
        static IEnumerable<string> Links(string folder,int depth){
            if(depth>5||!Directory.Exists(folder))yield break;
            string[] paths;
            try{paths=Directory.GetFileSystemEntries(folder);}catch{yield break;}
            foreach(var path in paths){
                FileAttributes attributes;
                try{attributes=File.GetAttributes(path);}catch{continue;}
                if((attributes&FileAttributes.ReparsePoint)!=0)continue;
                if((attributes&FileAttributes.Directory)!=0){
                    foreach(var child in Links(path,depth+1))yield return child;
                }else if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))yield return path;
            }
        }
        internal static ProgramEntry LocalEntry(string name,string file,string args){
            if(!AllowedName(name)||String.IsNullOrEmpty(file)||!Regex.IsMatch(file,@"^[a-zA-Z]:\\")||
               !file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||Excluded.IsMatch(Path.GetFileNameWithoutExtension(file)))return null;
            args=(args??"").Trim();
            if(Path.GetFileName(file).Equals("Update.exe",StringComparison.OrdinalIgnoreCase)){
                if(!Regex.IsMatch(args,@"^--processStart [A-Za-z0-9_-]+\.exe$",RegexOptions.IgnoreCase))return null;
            }else if(args.Length!=0)return null;
            return new ProgramEntry(name,file,args);
        }
        static ProgramEntry[] Read(){
            var all=new List<ProgramEntry>();
            foreach(var p in Intent.Apps)all.Add(new ProgramEntry(p.Key,Path.Combine(Environment.SystemDirectory,p.Value)));
            string explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
            all.Add(new ProgramEntry("Dosya Gezgini",explorer));
            dynamic wsh=null,shell=null,folder=null,items=null;
            try{
                wsh=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                foreach(var root in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms}){
                    foreach(string path in Links(Environment.GetFolderPath(root),0).Take(1500)){
                        dynamic link=null;
                        try{
                            link=wsh.CreateShortcut(path);
                            var entry=LocalEntry(Path.GetFileNameWithoutExtension(path),(string)link.TargetPath,(string)link.Arguments);
                            if(entry!=null&&File.Exists(entry.File))all.Add(entry);
                        }catch(Exception){}finally{Release(link);}
                    }
                }
            }catch(Exception){}finally{Release(wsh);}
            try{
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                folder=shell.NameSpace("shell:AppsFolder");
                items=folder.Items();
                int count=items.Count;
                for(int i=0;i<count;i++){
                    dynamic item=null;
                    try{
                        item=items.Item(i);
                        string id=item.Path,name=item.Name;
                        if(AllowedName(name)&&id!=null&&PackageId.IsMatch(id)&&
                            !id.StartsWith("Microsoft.WindowsTerminal",StringComparison.OrdinalIgnoreCase))
                            all.Add(new ProgramEntry(name,explorer,"shell:AppsFolder\\"+id));
                    }catch(Exception){}finally{Release(item);}
                }
            }catch(Exception){}finally{Release(items);Release(folder);Release(shell);}
            var builtins=all.Take(4).Select(a=>Intent.Simple(a.Name)).ToArray();
            return all.Where((a,i)=>i<4||!builtins.Contains(Intent.Simple(a.Name)))
                .GroupBy(a=>a.Name+"|"+a.Identity,StringComparer.OrdinalIgnoreCase).Select(g=>g.First())
                .OrderBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
        }
        public static Task<ProgramEntry[]> List(bool refresh=false){
            lock(gate){
                if(pending!=null&&(!pending.IsCompleted||(!refresh&&DateTime.UtcNow-refreshed<TimeSpan.FromMinutes(5))))return pending;
                var wait=new TaskCompletionSource<ProgramEntry[]>(TaskCreationOptions.RunContinuationsAsynchronously);
                var thread=new Thread(()=>{try{wait.TrySetResult(Read());}catch(Exception ex){wait.TrySetException(ex);}});
                thread.IsBackground=true;thread.SetApartmentState(ApartmentState.STA);
                pending=wait.Task;refreshed=DateTime.UtcNow;thread.Start();return pending;
            }
        }
        internal static string Alias(string name){
            switch(Intent.Simple(name)){
                case "chrome":case "krom":case "google krom":return "google chrome";
                case "edge":case "edg":return "microsoft edge";
                case "explorer":case "dosyalar":return "dosya gezgini";
                case "notepad":return "not defteri";
                case "calc":case "hesap makinasi":return "hesap makinesi";
                case "vscode":case "vs code":return "visual studio code";
                case "diskord":return "discord";
                default:return Intent.Simple(name);
            }
        }
        internal static int Score(string query,string candidate){
            string c=Intent.Simple(candidate),q=Intent.Simple(query);
            if(q.Length==0||c.Length==0)return 0;
            if(c==q)return 5;
            if(c==Alias(q))return 4;
            if(q.Length<2)return 0;
            var bare=Regex.Replace(q,@"(yi|yu|ni|nu|ya|ye|i|u|a|e)$","");
            if(bare.Length>=2&&(c==bare||c==Alias(bare)))return 3;
            if(q.Length>=3&&(c.StartsWith(q+" ")||c.EndsWith(" "+q)))return 2;
            if(bare.Length>=3&&c.StartsWith(bare+" "))return 1;
            return 0;
        }
        public static ProgramEntry Find(IEnumerable<ProgramEntry> all,string query){
            var ranked=all.Select(p=>new{item=p,score=Score(query,p.Name)}).Where(x=>x.score>0).OrderByDescending(x=>x.score).ToList();
            if(ranked.Count==0)throw new InvalidOperationException("Uygulama bulunamadı. Bilgisayar bölümünden listedeki adını seç.");
            var best=ranked.Where(x=>x.score==ranked[0].score).GroupBy(x=>x.item.Identity,StringComparer.OrdinalIgnoreCase).ToList();
            if(best.Count!=1)throw new InvalidOperationException("Birden fazla eşleşme var. Tam adı belirt. "+String.Join(" • ",best.Take(4).Select(x=>x.First().item.Name)));
            return best[0].First().item;
        }
    }
}
