using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace AdaStudio {
    internal sealed class StepGuard {
        string previous="";
        int count;
        internal void Check(Intent plan){
            string key=String.Join("|",plan.Kind,plan.Operation,plan.Value,plan.Destination,
                plan.X,plan.Y,plan.EndX,plan.EndY);
            count=previous==key?count+1:1;previous=key;
            int max=plan.Kind=="scroll"?6:plan.Kind=="shortcut"?4:
                plan.Kind=="app_open"||plan.Kind=="append"||plan.Kind=="web_open"?1:2;
            if(count>max)throw new InvalidOperationException("Aynı adım tekrarlanıyor. İşlemi durdurdum.");
        }
    }
    // This decision belongs to the desktop, never to a model or to text seen on screen.
    internal static class AutomationPolicy {
        internal const int StepLimit=16;
        internal static bool Browser(string app){
            return new[]{"chrome","google chrome","msedge","microsoft edge","opera","brave","firefox","vivaldi"}.Contains(Intent.Simple(app));
        }
        internal static bool Mentioned(string request,string name){
            string key=Intent.Simple(name);
            if(key.Length<2)return false;
            return Regex.IsMatch(Intent.Simple(request),@"(?<![\p{L}\p{N}])"+Regex.Escape(key)+@"(?:yi|yu|ni|nu|ya|ye|da|de|ta|te|i|u|a|e)?(?![\p{L}\p{N}])");
        }
        internal static bool Launch(ProgramEntry app,Intent plan){
            string path=app.File.ToLowerInvariant();
            string file=Path.GetFileNameWithoutExtension(path);
            string name=Intent.Simple(app.Name);
            if(Programs.Score(plan.Value,app.Name)<3)return false;
            if(!plan.Direct&&!Mentioned(plan.Request,app.Name)&&!Mentioned(plan.Request,plan.Value)&&!Mentioned(plan.Request,file))return false;
            if(Intent.Apps.TryGetValue(app.Name,out string exe))
                return String.Equals(Path.Combine(Environment.SystemDirectory,exe),path,StringComparison.OrdinalIgnoreCase)&&app.Args=="";
            if(name=="dosya gezgini"&&app.Args=="")
                return String.Equals(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),path,StringComparison.OrdinalIgnoreCase);
            // Avoid treating unknown shortcuts, commands, setup programs and arbitrary arguments as safe.
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if(file=="update"&&name=="discord"&&String.Equals(path,Path.Combine(local,@"Discord\Update.exe"),StringComparison.OrdinalIgnoreCase))
                return app.Args.Equals("--processStart Discord.exe",StringComparison.OrdinalIgnoreCase);
            if(file=="explorer")return app.Args.StartsWith(@"shell:AppsFolder\SpotifyAB.SpotifyMusic_",StringComparison.OrdinalIgnoreCase);
            string[] roots={Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Path.Combine(local,"Programs"),Path.Combine(local,"Google","Chrome","Application"),Path.Combine(local,"Discord"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Spotify")};
            if(!roots.Any(root=>!String.IsNullOrEmpty(root)&&Path.GetFullPath(path).StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))return false;
            return app.Args.Length==0&&new[]{"chrome","msedge","opera","brave","firefox","vivaldi","spotify","discord","vlc","notepad++","code","winword","excel","powerpnt","steam","teams","ms-teams"}.Contains(file)
                &&(name.Contains(file)||file=="msedge"&&name=="microsoft edge"||file=="winword"&&name=="word"||file=="powerpnt"&&name=="powerpoint");
        }
        internal static bool Within(Target target,LiveSource source,Intent action){
            if(source?.Window!=null&&source.Window.Handle==target.Handle&&source.Window.Pid==target.Pid&&source.Window.Started==target.Started)return true;
            if(source!=null&&source.Window==null&&System.Windows.Forms.Screen.FromHandle(target.Handle).Bounds==source.ScreenBounds())return true;
            string name=action.Kind=="window"?action.Value:action.Destination;
            return name.Length!=0&&(action.Direct||Mentioned(action.Request,name));
        }
        internal static bool Navigation(Intent action,string app){
            if(action.Kind=="window")return action.Operation!="close"&&Intent.WindowNames.ContainsKey(action.Operation);
            if(action.Kind=="scroll")return true;
            if(action.Kind!="shortcut")return false;
            string key=action.Value;
            if(new[]{"PageUp","PageDown","Home","End","Ctrl+Home","Ctrl+End"}.Contains(key))return true;
            if(!Browser(app)){
                if(Intent.Simple(app)=="explorer")return new[]{"Ctrl+F","Ctrl+L","Ctrl+Tab","Ctrl+Shift+Tab","Ctrl+T","Alt+Left","Alt+Right"}.Contains(key);
                return new[]{"notepad","not defteri","winword","code","notepad++"}.Contains(Intent.Simple(app))
                    &&new[]{"Ctrl+F","Ctrl+Plus","Ctrl+Minus","Ctrl+0"}.Contains(key);
            }
            return new[]{"Ctrl+T","Ctrl+Tab","Ctrl+Shift+Tab","Ctrl+F","Ctrl+L","Ctrl+Plus","Ctrl+Minus","Ctrl+0","Tab","Shift+Tab","F11"}.Contains(key)
                ||Regex.IsMatch(key,@"^Ctrl\+[1-9]$");
        }
        internal static bool Plain(string value){
            return !String.IsNullOrWhiteSpace(value)&&value.Length<=250&&!value.Any(char.IsControl)&&
                !Regex.IsMatch(Intent.Simple(value),@"\b(password|parola|sifre|token|api key|api anahtari|iban|cvv|otp|pin|secret|dogrulama kodu)\b|\d{6,}|(?:sk-|AIza|Bearer |[a-z0-9_-]{35,})",RegexOptions.IgnoreCase);
        }
        internal static bool Query(Intent action,string text){
            if(!Plain(text)||!Intent.Simple(action.Request).Contains(Intent.Simple(text)))return false;
            return Regex.IsMatch(Intent.Simple(action.Request),@"\b(ara|arat|bul|arastir|arama|google|youtube|vikipedi|search)\b");
        }
        internal static bool Website(Intent action,Uri site){
            if(!site.IsDefaultPort||site.Fragment.Length!=0||site.UserInfo.Length!=0||site.Scheme!="https"||site.OriginalString.Contains("\\"))return false;
            string domain=site.IdnHost.ToLowerInvariant();
            if(domain.StartsWith("www."))domain=domain.Substring(4);
            if(site.AbsolutePath=="/"&&site.Query.Length==0){
                if(!new[]{"google.com","youtube.com","wikipedia.org","tr.wikipedia.org","github.com","spotify.com","reddit.com","bing.com","duckduckgo.com"}.Contains(domain))return false;
                return action.Direct||Mentioned(action.Request,domain.Split('.')[0])||Mentioned(action.Request,domain);
            }
            string prefix=domain=="google.com"&&site.AbsolutePath=="/search"?"?q=":
                domain=="youtube.com"&&site.AbsolutePath=="/results"?"?search_query=":"";
            if(prefix.Length==0||!site.Query.StartsWith(prefix)||site.Query.Contains("&"))return false;
            var terms=Uri.UnescapeDataString(site.Query.Substring(prefix.Length).Replace("+"," "));
            if(domain=="youtube.com"){
                string dictated=YouTubeSearch.Extract(action.Request);
                if(dictated!=null)return Plain(terms)&&Intent.Simple(dictated)==Intent.Simple(terms);
                if(!Regex.IsMatch(Intent.Simple(action.Request),@"\b(?:you\s*tube|yu\s*tu[bp])"))return false;
            }
            return Query(action,terms);
        }
        // No generic "OK", "next", "allow", arbitrary links, form submission or toggle.
        internal static bool NavigationLabel(string name){
            return new[]{"yeni sekme","new tab","adres ve arama cubugu","address and search bar","sayfada bul","find in page",
                "yakinlastir","uzaklastir","zoom in","zoom out","yer imleri","bookmarks","kitaplik","library",
                "onceki sayfa","sonraki sayfa","next page","previous page","arama kutusu","search box"}.Contains(Intent.Simple(name));
        }
        internal static bool SearchBox(string name){
            return new[]{"ara","arama","search","search box","arama kutusu","sayfada bul","find in page","find","bul"}.Contains(Intent.Simple(name));
        }
    }
}
