using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace AdaStudio {
    internal static class YouTubeSearch {
        const string Prefix="https://www.youtube.com/results?search_query=";
        const string Service=@"(?:you\s*tube|yu\s*tu[bp])";
        const string Suffix=@"(?:\s*['’]?\s*(?:da[n]?|de[n]?|ta[n]?|te[n]?|ya|ye|yi|yu|u|a|e))?";
        const string Request=@"(?:ara(?:t[ıi]r|t|r|ma(?:s[ıi])?\s+yap)?|bul(?:ur)?)(?:\s+m[ıi]s[ıi]n)?";
        const RegexOptions Options=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
        static readonly Regex Space=new Regex(@"\s+");
        static readonly Regex Start=new Regex(@"^(?:(?:hey\s+)?ada[,! ]+\s*)?(?:lütfen\s+)?(?:bana\s+)?"+Service+Suffix+@"[\s,:]+(?:(?:gir|git|a[çc]|girip|a[çc][ıi]p|gidip)[\s,]+(?:(?:ve|sonra|ve sonra|ardından)\s+)?)?(?:bana\s+)?",Options);
        static readonly Regex End=new Regex(@"^(.+?)\s+(?:diye\s+|i[çc]in\s+)?"+Request+@"(?:\s+lütfen)?$",Options);
        static readonly Regex SearchField=new Regex(@"^(?:arama\s+(?:k[ıi]sm[ıi]na|[çc]ubu[ğg]una|kutusuna|yerine|alan[ıi]na))\s+(.+?)\s+(?:yaz(?:[ıi]p|\s+ve)?\s+)?"+Request+@"$",Options);
        static readonly Regex Reverse=new Regex(@"^(.+?)\s+"+Service+Suffix+@"\s+"+Request+"$",Options);
        static readonly Regex OnlyWrite=new Regex(@"^(?:arama\s+(?:k[ıi]sm[ıi]na|[çc]ubu[ğg]una|kutusuna|yerine|alan[ıi]na))\s+(.+?)\s+yaz(?:ar\s+m[ıi]s[ıi]n)?$",Options);
        static readonly Regex Multiple=new Regex(@"\b(?:sonra|ardından|daha sonra|gönder|paylaş|sil|arama yapma|istemiyorum|vazgeç|iptal et)\b",Options);
        static string Clean(string s){
            return (s??"").Trim().Trim('“','”','"','«','»','‘','’','\'').Trim();
        }
        internal static Intent Direct(string text){
            if(String.IsNullOrWhiteSpace(text)||text.Length>1200||text.Any(char.IsControl))return null;
            string terms=Extract(text);
            if(terms!=null)return Plan(terms);
            string phrase=Space.Replace(text.Trim().TrimEnd('!','?','.')," ");
            var start=Start.Match(phrase);
            if(!start.Success)return null;
            var match=OnlyWrite.Match(phrase.Substring(start.Length));
            if(!match.Success)return null;
            var value=Clean(match.Groups[1].Value);
            if(value.Length==0||value.Length>500||Multiple.IsMatch(value))return null;
            return new Intent("youtube_field",value);
        }
        internal static string Extract(string text){
            if(String.IsNullOrWhiteSpace(text)||text.Length>1200||text.Any(char.IsControl))return null;
            string phrase=Space.Replace(text.Trim().TrimEnd('!','?','.')," ");
            var start=Start.Match(phrase);
            Match query;
            if(start.Success){
                string rest=phrase.Substring(start.Length);
                query=SearchField.Match(rest);
                if(!query.Success)query=End.Match(rest);
                if(!query.Success)query=Regex.Match(rest,@"^(?:ara|arat|arama yap)\s*:\s*(.+)$",Options);
            }else{
                phrase=Regex.Replace(phrase,@"^(?:hey\s+)?ada[,! ]+\s*","",Options);
                query=Reverse.Match(phrase);
            }
            if(!query.Success)return null;
            string value=Clean(query.Groups[1].Value);
            if(value.Length<1||value.Length>500||Multiple.IsMatch(value)||Regex.IsMatch(value,@"^(?:arama |ara$|arat$|bir şey$)",Options))return null;
            return value;
        }
        internal static Intent Plan(string query){
            if(String.IsNullOrWhiteSpace(query)||query.Length>500||query.Any(char.IsControl))
                throw new InvalidOperationException("YouTube arama metni eksik veya çok uzun.");
            return new Intent("web_open",Prefix+Uri.EscapeDataString(query.Trim()));
        }
        internal static bool IsSearch(Intent plan){
            return plan?.Kind=="web_open"&&plan.Value.StartsWith(Prefix,StringComparison.Ordinal);
        }
        internal static string Terms(Intent plan){
            return Uri.UnescapeDataString(plan.Value.Substring(Prefix.Length).Replace("+"," "));
        }
        // Prefer the explicitly shared browser. No profile switches, shell text or injected keys.
        internal static string BrowserPath(Target t){
            if(t==null||!AutomationPolicy.Browser(t.App))return null;
            try{
                Desktop.Check(t);
                using(var p=Process.GetProcessById(t.Pid)){
                    var exe=p.MainModule.FileName;
                    string name=Path.GetFileNameWithoutExtension(exe);
                    if(!name.Equals(t.App,StringComparison.OrdinalIgnoreCase)||!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return null;
                    return AutomationPolicy.Launch(new ProgramEntry(name,exe),new Intent("app_open",name){Direct=true})?exe:null;
                }
            }catch(Exception){return null;}
        }
        internal static void Open(string query,Target target){
            string url=Plan(query).Value;
            string browser=BrowserPath(target);
            if(browser==null)Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
            else Process.Start(new ProcessStartInfo(browser,"\""+url+"\""){UseShellExecute=false});
        }
    }
}
