using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AdaStudio {
    internal sealed partial class Intent {
        internal int EndX,EndY,Steps=3;
        internal string Operation="";
        internal string Destination="";
        internal string Request="";
        internal bool Direct;
        internal static Intent WebCommand(string original){
            var youtube=YouTubeSearch.Direct(original);
            if(youtube!=null)return youtube;
            var home=Regex.Match(Simple(original),@"^(youtube|google|github|reddit)(?: ?(?:yi|yu|u|i|a|e|ya|ye))? (?:ac|git)$");
            if(home.Success)return new Intent("web_open","https://"+home.Groups[1].Value+".com/");
            var search=Regex.Match(original,@"^(google)(?:['’ ]?(?:da|de|ta|te))?\s+(.+?)\s+(?:ara|arat)[.!?]?$",RegexOptions.IgnoreCase);
            if(!search.Success)return null;
            string url="https://www.google.com/search?q=";
            return new Intent("web_open",url+Uri.EscapeDataString(search.Groups[2].Value.Trim()));
        }
        internal bool Navigation=>Kind=="shortcut"||Kind=="scroll";
        internal Intent InApp(string app){
            if(!String.IsNullOrWhiteSpace(app)&&Navigation)Destination=TargetName(app);
            return this;
        }
        internal bool PointAction=>Kind=="click"||Kind=="double_click"||Kind=="right_click"||Kind=="drag";
        internal static string Simple(string s){
            string name=(s??"").Trim().TrimEnd('!','?','.').ToLowerInvariant().Replace('İ','i').Replace('ı','i')
                .Replace('ğ','g').Replace('ç','c').Replace('ö','o').Replace('ş','s').Replace('ü','u').Replace("’","").Replace("'","");
            return Regex.Replace(name,@"\s+"," ");
        }
        internal static readonly Dictionary<string,string> Shortcuts=new Dictionary<string,string>{
            {"yeni sekme","Ctrl+T"},{"yeni sekme ac","Ctrl+T"},{"sekme ac","Ctrl+T"},
            {"sonraki sekme","Ctrl+Tab"},{"sonraki sekmeye gec","Ctrl+Tab"},{"sekme degistir","Ctrl+Tab"},
            {"onceki sekme","Ctrl+Shift+Tab"},{"onceki sekmeye gec","Ctrl+Shift+Tab"},
            {"sekmeyi kapat","Ctrl+W"},{"sekmeyi geri ac","Ctrl+Shift+T"},{"kapatilan sekmeyi ac","Ctrl+Shift+T"},
            {"sayfayi yenile","Ctrl+R"},{"yenile","Ctrl+R"},{"sayfada bul","Ctrl+F"},{"bul","Ctrl+F"},
            {"adres cubuguna git","Ctrl+L"},{"adres cubugunu sec","Ctrl+L"},
            {"geri git","Alt+Left"},{"ileri git","Alt+Right"},{"yakinlastir","Ctrl+Plus"},{"uzaklastir","Ctrl+Minus"},
            {"yaklastir","Ctrl+Plus"},{"yakinlastirmayi sifirla","Ctrl+0"},
            {"en basa git","Ctrl+Home"},{"en sona git","Ctrl+End"},{"basa don","Ctrl+Home"},
            {"tumunu sec","Ctrl+A"},{"hepsini sec","Ctrl+A"},{"kopyala","Ctrl+C"},{"yapistir","Ctrl+V"},
            {"kes","Ctrl+X"},{"geri al","Ctrl+Z"},{"yinele","Ctrl+Y"},{"kaydet","Ctrl+S"},
            {"enter","Enter"},{"entera bas","Enter"},{"tab","Tab"},{"esc","Escape"},{"esc tusuna bas","Escape"},
            {"sayfa asagi","PageDown"},{"sayfa yukari","PageUp"},{"bosluk","Space"},{"tam ekran","F11"}
        };
        static readonly Dictionary<string,string> Operations=new Dictionary<string,string>{
            {"one getir","focus"},{"gec","focus"},{"gecis yap","focus"},{"odaklan","focus"},
            {"buyut","maximize"},{"ekrani kapla","maximize"},{"kucult","minimize"},{"simge durumuna kucult","minimize"},
            {"geri yukle","restore"},{"eski boyutuna getir","restore"},{"sola yasla","left"},{"saga yasla","right"},
            {"kapat","close"}
        };
        internal static readonly Dictionary<string,string> WindowNames=new Dictionary<string,string>{
            {"focus","öne getir"},{"maximize","büyüt"},{"minimize","küçült"},{"restore","geri yükle"},
            {"left","sola yasla"},{"right","sağa yasla"},{"close","kapat"}
        };
        static string TargetName(string s){
            string v=(s??"").Trim();
            if(v.Length<1||v.Length>140||Regex.IsMatch(v,@"[\\/:*?""<>|;&\r\n]")||v.Contains(".."))
                throw new InvalidOperationException("Yalnızca uygulama veya pencere adı kullan.");
            return v;
        }
        internal static Intent WindowCommand(string operation,string target){
            if(!WindowNames.ContainsKey(operation??""))throw new InvalidOperationException("Bu pencere işlemi desteklenmiyor.");
            return new Intent("window",String.IsNullOrWhiteSpace(target)?"":TargetName(target)){Operation=operation};
        }
        internal static Intent Shortcut(string text){
            string key=Simple(text);
            if(Shortcuts.TryGetValue(key,out string known))key=known;
            return new Intent("shortcut",Desktop.KeyName(key));
        }
        internal static Intent Scroll(string direction,int steps){
            if(steps<1||steps>10||!new[]{"up","down","left","right"}.Contains(direction))
                throw new InvalidOperationException("Kaydırma yönü veya miktarı geçersiz. 1 ile 10 arası bir sayı kullan.");
            return new Intent("scroll",direction){Steps=steps};
        }
        static Intent LocalControl(string original,bool allowTarget=true){
            string cmd=Simple(original);
            if(Shortcuts.TryGetValue(cmd,out string key))return Shortcut(key);
            var web=WebCommand(original);
            if(web!=null)return web;
            var app=Regex.Match(original,@"^uygulama\s+(.+)\s+a[çc][.!?]?$",RegexOptions.IgnoreCase);
            if(app.Success)return new Intent("app_open",TargetName(app.Groups[1].Value));
            var directed=Regex.Match(original,@"^(.{1,100}?)['’ ](?:da|de|ta|te)\s+(.+)$",RegexOptions.IgnoreCase);
            if(allowTarget&&directed.Success){
                var nav=LocalControl(directed.Groups[2].Value,false);
                if(nav!=null&&nav.Navigation)return nav.InApp(directed.Groups[1].Value);
            }
            var keys=Regex.Match(cmd,@"^(?:kisayol |tusa bas |bas )?((?:ctrl|kontrol|control|alt|shift)[+ ].+|pageup|pagedown|f5|f11|enter|tab|escape|home|end|space|left|right|up|down)(?: tusuna bas)?$");
            if(keys.Success)return Shortcut(Regex.Replace(keys.Groups[1].Value,@"(?: tusuna bas| bas)$",""));
            if(cmd.EndsWith(" kaydir")){
                var words=new[]{"","bir","iki","uc","dort","bes","alti","yedi","sekiz","dokuz","on"};
                cmd=Regex.Replace(cmd,@"\b(bir|iki|uc|dort|bes|alti|yedi|sekiz|dokuz|on)\b",m=>Array.IndexOf(words,m.Value).ToString());
            }
            var wheel=Regex.Match(cmd,@"^(?:sayfayi |ekrani )?(?:(\d{1,2}) (?:kez |adim )?)?(asagi|yukari|saga|sola)(?: dogru)?(?: (\d{1,2})(?: kez| adim)?)? kaydir$");
            if(wheel.Success){
                if(wheel.Groups[1].Success&&wheel.Groups[3].Success)throw new InvalidOperationException("Tek bir kaydırma miktarı seç.");
                string d=wheel.Groups[2].Value,n=wheel.Groups[1].Value+wheel.Groups[3].Value;
                return Scroll(d=="asagi"?"down":d=="yukari"?"up":d=="saga"?"right":"left",n==""?3:Int32.Parse(n));
            }
            if(cmd=="biraz daha"||cmd=="tekrar kaydir")return new Intent("repeat_scroll");
            if(cmd=="tikla"||cmd=="cift tikla"||cmd=="sag tikla")
                return new Intent(cmd=="tikla"?"click":cmd=="cift tikla"?"double_click":"right_click"){X=-1,Y=-1};
            if(cmd.StartsWith("metin ekle "))return new Intent("append",original.Substring("metin ekle ".Length).Trim());
            foreach(var op in Operations.OrderByDescending(p=>p.Key.Length)){
                if(!cmd.EndsWith(" "+op.Key))continue;
                var name=cmd.Substring(0,cmd.Length-op.Key.Length-1);
                if(name=="pencereyi"||name=="pencere"||name=="bu pencereyi"||name=="uygulamayi")name="";
                name=Regex.Replace(name,@" penceresi(ni|ne)?$","");
                return WindowCommand(op.Value,name);
            }
            if(cmd.EndsWith(" ac")&&cmd.Length>3){
                string value=Regex.Replace(cmd.Substring(0,cmd.Length-3),@"^(uygulama )| (uygulamasini|programini)$","");
                return new Intent("app_open",TargetName(value));
            }
            return null;
        }
        internal static List<Intent> Sequence(string text){
            if(YouTubeSearch.Direct(text)!=null)return null;
            if(Regex.IsMatch(Simple(text),@"^((hey )?ada[,!]? )?(yaz|metin ekle|hatirla|arastir|tarayicida ara|tikla|site ac|uygulama):? "))return null;
            const string separator=@"\s*,?\s+(?:ve sonra|ardından|sonra|ve)\s+";
            var parts=Regex.Split(text,separator,RegexOptions.IgnoreCase);
            if(parts.Length<2)return null;
            if(parts.Length>8)throw new InvalidOperationException("Bir seferde en fazla sekiz adım verebilirsin.");
            var plans=new List<Intent>();
            var separators=Regex.Matches(text,separator,RegexOptions.IgnoreCase);
            string destination="";
            bool changed=false;
            for(int i=0;i<parts.Length;i++){
                string part=parts[i];
                int pos=i==0?0:separators[i-1].Index+separators[i-1].Length;
                bool literal=Regex.IsMatch(Simple(part),@"^(yaz|metin ekle|tikla):? ");
                var plan=Local(literal?text.Substring(pos):part.Trim().TrimEnd(','));
                if(plan==null||plan.Kind=="answer"||plan.Kind=="remember"||plan.Kind=="research"||plan.Kind.StartsWith("file_"))return null;
                if(plan.Navigation){
                    if(plan.Destination.Length==0)plan.InApp(destination);
                    if(changed&&plan.Destination.Length==0)
                        throw new InvalidOperationException("Uygulama değiştikten sonra hedefi belirt. Örneğin “Chrome’da yeni sekme aç”.");
                }
                if(changed&&(literal||plan.PointAction||plan.Kind=="read"||plan.Kind=="repeat_scroll"))
                    throw new InvalidOperationException("Bu adım için önce yeni pencereyi paylaş.");
                if(plan.Kind=="app_open"||plan.Kind=="web_open"||plan.Kind=="app_close"||plan.Kind=="window"){
                    destination=plan.Operation=="focus"?plan.Value:"";
                    changed=plan.Kind!="window"||plan.Value.Length!=0||plan.Operation=="close"||plan.Operation=="minimize";
                }
                plans.Add(plan);
                if(literal)break;
            }
            return plans;
        }
        internal static Intent FromControl(string kind,string value,string operation,int steps){
            switch(kind){
                case "app_open":return new Intent(kind,TargetName(value));
                case "app_close":return WindowCommand("close",TargetName(value));
                case "window":return WindowCommand(operation,value);
                case "shortcut":return Shortcut(value);
                case "scroll":return Scroll(value,steps);
                case "append":case "write":case "press":
                    if(String.IsNullOrWhiteSpace(value)||value.Length>4000)throw new InvalidOperationException("Metin geçersiz.");
                    return new Intent(kind,value);
                default:throw new InvalidOperationException("Bilinmeyen işlem.");
            }
        }
        public string Describe(){
            switch(Kind){
                case "scroll":return (Destination==""?"":Destination+" · ")+Steps+" adım "+(Value=="up"?"yukarı":Value=="down"?"aşağı":Value=="left"?"sola":"sağa")+" kaydır";
                case "window":return (Value==""?"Pencere":Value)+" · "+WindowNames[Operation];
                case "app_open":return "Uygulama aç · "+Value;
                case "app_close":return "Uygulama kapat · "+Value;
                case "shortcut":
                    return (Destination==""?"":Destination+" · ")+ShortcutLabel(Value)+" · "+Value;
                case "press":return "Düğmeye bas · "+Value;
                case "system":return "Sistem bilgisi";
                case "navigate":return "Ada içinde gezin";
                case "volume":case "volume_status":return "Ses düzeyi";
                case "task_add":case "task_search":case "task_list":return "Görevler";
                case "memory_add":case "memory_search":case "memory_list":return "Notlar";
                case "click":return "Tıkla";
                case "double_click":return "Çift tıkla";
                case "right_click":return "Sağ tıkla";
                case "drag":return "Sürükle ve bırak";
                case "append":return "Metin ekle · "+Value;
                case "write":return "Metni değiştir · "+Value;
                case "youtube_field":return "YouTube arama kutusuna yaz · "+Value;
                case "repeat_scroll":return "Son kaydırmayı tekrarla";
                case "read":return "Pencereyi oku";
                case "web_open":return YouTubeSearch.IsSearch(this)?"YouTube’da ara · "+YouTubeSearch.Terms(this):"Tarayıcıda aç · "+Value;
                default:throw new InvalidOperationException("Bu komut için yerel önizleme yok.");
            }
        }
        static string ShortcutLabel(string key){
            switch(key){
                case "Ctrl+T":return "Yeni sekme aç";
                case "Ctrl+Tab":return "Sonraki sekmeye geç";
                case "Ctrl+Shift+Tab":return "Önceki sekmeye geç";
                case "Ctrl+W":return "Sekmeyi kapat";
                case "Ctrl+Shift+T":return "Son sekmeyi geri aç";
                case "Ctrl+Plus":return "Yakınlaştır";
                case "Ctrl+Minus":return "Uzaklaştır";
                case "Ctrl+R":return "Yenile";
                case "Ctrl+L":return "Adres çubuğunu seç";
                case "Ctrl+F":return "Sayfada bul";
                case "Ctrl+A":return "Tümünü seç";
                case "Ctrl+S":return "Kaydet";
                case "Ctrl+C":return "Kopyala";
                case "Ctrl+V":return "Yapıştır";
                case "Ctrl+X":return "Kes";
                case "Ctrl+Z":return "Geri al";
                default:return "Kısayol";
            }
        }
    }
}
