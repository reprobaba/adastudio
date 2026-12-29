using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.SpeechSynthesis;
using LC=AdaStudio.LocalCore;

namespace AdaStudio {
    internal sealed partial class App {
        readonly LC.Dialogue dialogue=new LC.Dialogue();
        bool includeContext,registeredF10;
        LC.Personality StylePrefs()=>new LC.Personality(db.Get("address","auto"),db.Get("tone","balanced"),db.Get("length","auto"));
        int Setting(string key,int fallback,int min=0,int max=100)=>
            int.TryParse(db.Get(key),out int n)?Math.Min(max,Math.Max(min,n)):fallback;
        static string[][] VoiceList(){
            try{return SpeechSynthesizer.AllVoices.Where(x=>x.Language.StartsWith("tr",StringComparison.OrdinalIgnoreCase))
                .Select(x=>new[]{x.Id,x.DisplayName}).ToArray();}
            catch{return new string[0][];}
        }
        object Extras(){
            var style=StylePrefs();
            return new {address=style.Address,tone=style.Tone,length=style.Length,includeContext,registeredF10,
                rate=Setting("rate",100,70,140),pitch=Setting("pitch",100,85,115),volume=Setting("volume",80),
                sensitivity=Setting("sensitivity",50),recognition=db.Get("recognition","vosk"),review=db.Get("review")=="true",
                inputDevice=db.Get("inputDevice"),voice=db.Get("voice","ilkiz"),voices=VoiceList(),devices=Microphone.List()};
        }
        void ChangeExtra(string name,string value){
            bool valid=name switch{
                "includeContext" or "review"=>value=="true"||value=="false",
                "address"=>value is "auto" or "sen" or "siz",
                "tone"=>value is "balanced" or "formal" or "warm" or "bright" or "serious",
                "length"=>value is "auto" or "brief" or "detail",
                "voice"=>value=="ilkiz"||VoiceList().Any(v=>v[0]==value),
                "inputDevice"=>value==""||Microphone.List().Any(v=>v[0]==value),
                "recognition"=>value=="vosk"||value=="whisper",
                "rate"=>int.TryParse(value,out int rate)&&rate>=70&&rate<=140,
                "pitch"=>int.TryParse(value,out int pitch)&&pitch>=85&&pitch<=115,
                "volume" or "sensitivity"=>int.TryParse(value,out int level)&&level>=0&&level<=100,
                _=>false
            };
            if(!valid)throw new InvalidOperationException("Bu ayar kullanılamıyor.");
            if(name=="includeContext")includeContext=value=="true";
            else db.Pref(name,value);
        }
        string PromptContext(LC.Personality style){
            string context=LC.Dialogue.Style(style);
            if(!includeContext)return context;
            string notes="\nProfil: "+profile+"\nGeçmiş:\n"+db.Context()+"\nHafıza:\n"+db.Memory();
            return context+notes.Substring(0,Math.Min(notes.Length,16000));
        }
        LC.Capability[] Available()=>LC.Capabilities.For(provider!="local");
        Intent ResolveLocal(string text,LC.Personality style,DateTime now){
            var effective=dialogue.FollowUp(text,now);
            string quick=dialogue.Quick(effective,profile,style,now);
            if(LC.Capabilities.Asked(text)){
                var topic=LC.Capabilities.Topic(LC.Dialogue.Plain(text));
                var items=Available().Where(x=>topic==null||x.Category==topic).ToArray();
                Send(new{type="guide",items});
                return new Intent("answer",LC.Capabilities.Summary(items,style));
            }
            if(LC.Dialogue.Planning(LC.Dialogue.Plain(text)))
                Send(new{type="suggest",examples=LC.Capabilities.Suggest(text,Available())});
            if(quick!=null)return new Intent("answer",quick);
            return ResolveAction(effective);
        }
        static Intent ResolveAction(string text){
            var cmd=LC.Intent.Parse(text);
            if(cmd==null)return Intent.Local(text);
            string val=cmd.Value;
            switch(cmd.Kind){
                case "close":case "open":
                    return new Intent("app_"+cmd.Kind,val=="calc"?"Hesap Makinesi":val=="mspaint"?"Paint":"Not Defteri");
                case "copy":case "move":case "list":return new Intent("file_"+cmd.Kind);
                case "url":return new Intent("web_open",val.StartsWith("https://")?val:"https://"+val);
                case "write_text":return new Intent("write",val);
                case "press_named":return new Intent("press",val);
                case "click_at":return new Intent("click"){X=cmd.X,Y=cmd.Y};
                default:return new Intent(cmd.Kind,val);
            }
        }
        static List<Intent> TaskSteps(string text){
            if(!text.Contains(" -> "))return Intent.Sequence(text);
            string[] parts=text.Split(new[]{" -> "},StringSplitOptions.None);
            if(parts.Length>5)throw new InvalidOperationException("Görevi en fazla beş adıma böl.");
            var steps=new List<Intent>();
            foreach(string part in parts){
                var plan=ResolveAction(part.Trim());
                if(plan==null||plan.Kind=="answer"||String.IsNullOrWhiteSpace(part))
                    throw new InvalidOperationException("Görevde tanınmayan bir adım var.");
                if(steps.Count+1<parts.Length&&(plan.Kind is "web_open" or "click" or "press"))
                    throw new InvalidOperationException("Bağlantı veya tıklama adımını görevin sonuna koy.");
                steps.Add(plan);
            }
            return steps;
        }
        async Task<string> LocalAction(Intent plan,CancellationToken ct){
            string val=plan.Value,kind=plan.Kind.StartsWith("task")?"task":"memory";
            switch(plan.Kind){
                case "navigate":Send(new{type="navigate",page=val});return "İstediğin bölümü açtım.";
                case "volume":case "volume_status":
                    int v=Setting("volume",80);
                    if(plan.Kind=="volume"){
                        v=Math.Max(0,Math.Min(100,val=="up"?v+10:val=="down"?v-10:int.Parse(val)));
                        ChangeExtra("volume",v.ToString());Send(new{type="volume",value=v});
                    }
                    return "Ada’nın ses düzeyi yüzde "+v+".";
                case "system":
                    dialogue.Topic("system",DateTime.Now);
                    return await Task.Run(()=>LC.Inspection.SystemInfo(val),ct);
                case "memory_add":case "task_add":
                    LC.SensitiveText.Check(val);
                    await Confirm((kind=="task"?"Görev":"Not")+" olarak kaydedilsin mi?\n"+val,ct);
                    ct.ThrowIfCancellationRequested();
                    db.Add(kind,kind=="task"?"Görev":"Hafıza",val);
                    return kind=="task"?"Görevi ekledim.":"Notunu kaydettim.";
                case "memory_list":case "task_list":case "memory_search":case "task_search":
                    string[] rows=db.FindLocal(kind,val);
                    Send(new{type="privateRows",title=kind=="task"?"Görevler":"Notlar",rows});
                    return rows.Length==0?"Eşleşen kayıt bulamadım.":rows.Length+" kaydı ekranda gösterdim.";
                default:throw new InvalidOperationException("Bu işlem desteklenmiyor.");
            }
        }
        async Task<string> InspectLocally(CancellationToken ct){
            var src=source;
            if(src==null)throw new InvalidOperationException("Önce paylaşım menüsünden ekran veya pencere seç.");
            await Confirm(src.Label+" üzerindeki yazılar bu bilgisayarda okunsun mu?",ct);
            if(source!=src||verify!=null)throw new OperationCanceledException();
            string content="";
            try{
                var frame=await Task.Run(src.Capture,ct);
                content=await LC.Inspection.Text(frame.Jpeg,ct);
            }catch(Exception ex) when(src.Window!=null&&!(ex is OperationCanceledException)){ct.ThrowIfCancellationRequested();}
            if(String.IsNullOrWhiteSpace(content)&&src.Window!=null)content=await Task.Run(()=>Desktop.Read(src.Window),ct);
            ct.ThrowIfCancellationRequested();
            if(source!=src)throw new OperationCanceledException();
            if(String.IsNullOrWhiteSpace(content))return "Bu görüntüde okunabilir metin bulamadım.";
            Send(new{type="privateRows",title="Ekrandaki metin",rows=new[]{content}});
            return "Okuduğum metni ekranda gösterdim.";
        }
    }
}
