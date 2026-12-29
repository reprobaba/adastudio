using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace AdaStudio {
    internal sealed partial class Intent {
        internal static readonly Dictionary<string,string> Apps=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
            {"Not Defteri","notepad.exe"},{"Hesap Makinesi","calc.exe"},{"Paint","mspaint.exe"}};
        internal string Kind,Value;
        internal int X,Y;
        internal Intent(string kind,string value=""){Kind=kind;Value=value;}
        static string Fold(string text){
            return text.ToLower(new CultureInfo("tr-TR")).Replace("’","").Replace("'","").Trim().TrimEnd('.','!','?');
        }
        public static Intent Local(string text){
            string cmd=Regex.Replace(text.Trim(),@"^(hey\s+)?ada[,\s!]+","",RegexOptions.IgnoreCase);
            string folded=Fold(cmd);
            // Retains the fixed program list of Ada 0.1 and accepts Turkish object suffixes.
            var app=Regex.Match(folded,@"^(not defteri(ni)?|notepad|hesap makinesi(ni)?|painti?) (aç|kapat)$");
            if(app.Success){
                var appName=folded.StartsWith("not")?"Not Defteri":folded.StartsWith("hesap")?"Hesap Makinesi":"Paint";
                return new Intent(folded.EndsWith("aç")?"app_open":"app_close",appName);
            }
            switch(folded){
                case "dosya oku":case "dosyayı oku":return new Intent("file_read");
                case "dosya kopyala":case "dosyayı kopyala":return new Intent("file_copy");
                case "dosya taşı":case "dosyayı taşı":return new Intent("file_move");
                case "klasörü listele":case "klasör listele":return new Intent("file_list");
                case "ekranı oku":case "pencereyi oku":return new Intent("read");
                case "merhaba":case "selam":return new Intent("answer","Merhaba! Sana nasıl yardımcı olabilirim?");
            }
            var match=Regex.Match(cmd,@"^(araştır|tarayıcıda ara|site aç|tıkla|yaz|hatırla)\s*:?\s+(.+)$",RegexOptions.IgnoreCase);
            if(match.Success){
                string v=match.Groups[2].Value.Trim();
                switch(Fold(match.Groups[1].Value)){
                    case "araştır":return new Intent("research",v);
                    case "tarayıcıda ara":return new Intent("web_open","https://www.google.com/search?q="+Uri.EscapeDataString(v));
                    case "site aç":return new Intent("web_open",v.StartsWith("https://")?v:"https://"+v);
                    case "tıkla":return new Intent("press",v);case "yaz":return new Intent("write",v);case "hatırla":return new Intent("remember",v);
                }
            }
            return LocalControl(cmd);
        }
        public static Intent Parse(string answer,Frame frame){
            string body=Regex.Replace(answer.Trim(),"^"+new string((char)96,3)+"(json)?\\s*|"+new string((char)96,3)+"$","",RegexOptions.IgnoreCase).Trim();
            if(!body.StartsWith("{")||!body.EndsWith("}"))return new Intent("answer",answer);
            var d=GeminiLive.Decode(body);
            string kind=GeminiLive.Str(d,"action"),val=GeminiLive.Str(d,"value")??"";
            if(kind==null)return new Intent("answer",answer);
            if(val.Length>4000)throw new InvalidOperationException("İşlem metni çok uzun.");
            switch(kind){
                case "search_youtube":return YouTubeSearch.Plan(val);
                case "app_open":case "app_close":case "shortcut":case "window":case "scroll":case "press":case "write":case "append":
                    return FromControl(kind,val,GeminiLive.Str(d,"operation"),d.ContainsKey("steps")?(d["steps"] is int count?count:0):3)
                        .InApp(GeminiLive.Str(d,"name"));
                case "research":case "web_open":
                    if(String.IsNullOrWhiteSpace(val))throw new InvalidOperationException("İşlem hedefi eksik.");break;
                case "click":case "double_click":case "right_click":case "drag":
                    if(frame==null||!d.ContainsKey("x")||!d.ContainsKey("y")||!(d["x"] is int x)||!(d["y"] is int y))
                        throw new InvalidOperationException("Geçerli bir tıklama noktası yok.");
                    frame.Map(x,y,frame.Bounds);
                    var point=new Intent(kind){X=x,Y=y};
                    if(kind=="drag"){
                        if(!d.ContainsKey("endX")||!d.ContainsKey("endY")||!(d["endX"] is int ex)||!(d["endY"] is int ey))
                            throw new InvalidOperationException("Bırakma noktası eksik.");
                        frame.Map(ex,ey,frame.Bounds);point.EndX=ex;point.EndY=ey;
                    }
                    return point;
                case "file_read":case "file_list":case "file_move":case "file_copy":break;
                default:throw new InvalidOperationException("Model desteklenmeyen bir işlem önerdi.");
            }
            return new Intent(kind,val);
        }
    }
    internal sealed partial class App {
        TaskCompletionSource<bool> pending;
        string approval="";
        async Task Confirm(string title,CancellationToken ct){
            ct.ThrowIfCancellationRequested();
            if(pending!=null)throw new InvalidOperationException("Önce bekleyen işlemi tamamla.");
            if(mini)SetMini(false);
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            if(verify==null)Activate();
            var wait=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            pending=wait;approval=Guid.NewGuid().ToString("N");
            try{
                State("confirmation",title,approval);
                using(ct.Register(()=>wait.TrySetCanceled())){
                    if(!await wait.Task)throw new OperationCanceledException();
                }
                ct.ThrowIfCancellationRequested();
                State("executing","İşlem uygulanıyor…");
            }finally{if(pending==wait){pending=null;approval="";}}
        }
        void Stop(bool notify){
            includeContext=false;dialogue.Clear();
            permissionWait?.TrySetCanceled();permissionWait=null;permissionToken="";
            ClearChoices();pending?.TrySetCanceled();pending=null;approval="";
            current?.Cancel();current=null;voice=null;mic=false;wake=false;
            StopAudio();
            source=null;
            if(notify){Send(new{type="stopped"});Inputs();State("idle","Durduruldu.");}
        }
        // Only expose opaque, single-list IDs to the view. Listing never captures the desktop.
        readonly Dictionary<string,LiveSource> choices=new Dictionary<string,LiveSource>();
        void CheckShareReady(){
            if(source!=null||current!=null||pending!=null||mini)
                throw new InvalidOperationException("Paylaşım seçmeden önce açık işlemi durdur.");
        }
        object ListSources(){
            CheckShareReady();
            ClearChoices();
            var items=new List<object>();
            foreach(var option in verify==null?LiveSource.List():TestSources()){
                string id=Guid.NewGuid().ToString("N");
                choices.Add(id,option);
                items.Add(new{
                    id,
                    kind=option.Window==null?"screen":"window",
                    title=option.Window?.Title??option.DisplayName,
                    detail=option.Window?.App??option.Resolution,
                    primary=option.Primary
                });
            }
            return items;
        }
        void SelectSource(string id){
            CheckShareReady();
            if(!choices.TryGetValue(id,out var selected))
                throw new InvalidOperationException("Liste değişti. Yenile ve bir kaynak seç.");
            selected.Validate();
            ClearChoices();
            source=selected;
            Inputs();
            State("idle","Görüntü seçildi. Komutunu söyle veya yaz.");
        }
        string SelectText(){
            var picker=new OpenFileDialog{Filter="Metin dosyası|*.txt;*.md;*.csv;*.json;*.log",Title="Ada · Metin dosyası seç"};
            return picker.ShowDialog(this)==true?picker.FileName:"";
        }
        static string ReadFile(string path){
            if(String.IsNullOrEmpty(path))throw new OperationCanceledException();
            if(!new[]{".txt",".md",".json",".log",".csv"}.Contains(Path.GetExtension(path).ToLowerInvariant()))throw new InvalidOperationException("Bir metin dosyası seç.");
            using(var stream=File.OpenRead(path)){
                if(stream.Length>96000)throw new InvalidOperationException("En fazla 96 KB boyutunda bir metin dosyası seç.");
                using(var reader=new StreamReader(stream))return reader.ReadToEnd();
            }
        }
        async Task<string> Files(string kind,CancellationToken ct){
            if(kind=="file_read")return ReadFile(SelectText());
            if(kind=="file_list"){
                using(var folder=new System.Windows.Forms.FolderBrowserDialog()){
                    if(folder.ShowDialog()!=System.Windows.Forms.DialogResult.OK)throw new OperationCanceledException();
                    return "Klasör içeriği\n"+String.Join("\n",Directory.EnumerateFileSystemEntries(folder.SelectedPath).Take(100).Select(Path.GetFileName));
                }
            }
            var picker=new OpenFileDialog{Title="Kaynak dosyayı seç"};
            if(picker.ShowDialog(this)!=true)throw new OperationCanceledException();
            var target=new SaveFileDialog{Title="Yeni konum seç",FileName=Path.GetFileName(picker.FileName),OverwritePrompt=false};
            if(target.ShowDialog(this)!=true)throw new OperationCanceledException();
            if(File.Exists(target.FileName))throw new InvalidOperationException("Hedefte bu isimde bir dosya var. Farklı bir ad seç.");
            bool move=kind=="file_move";
            await Confirm(picker.FileName+"\n"+target.FileName+" konumuna "+(move?"taşınsın mı?":"kopyalansın mı?"),ct);
            ct.ThrowIfCancellationRequested();
            if(move){File.Move(picker.FileName,target.FileName);return "Dosya taşındı.";}
            string staging=target.FileName+"."+Guid.NewGuid().ToString("N")+".part";
            try{
                using(var input=File.OpenRead(picker.FileName))
                using(var output=new FileStream(staging,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    await input.CopyToAsync(output,81920,ct);
                }
                ct.ThrowIfCancellationRequested();File.Move(staging,target.FileName);
            }finally{if(File.Exists(staging))File.Delete(staging);}
            return "Dosya kopyalandı.";
        }
        async Task<string> Execute(Intent plan,Frame frame,CancellationToken ct){
            string val=plan.Value;ct.ThrowIfCancellationRequested();
            if(plan.Kind.StartsWith("file_"))return await Files(plan.Kind,ct);
            switch(plan.Kind){
                case "app_open":return await OpenProgram(plan,ct);
                case "youtube_field":return await FillYouTube(plan,ct);
                case "app_close":return await Control(Intent.WindowCommand("close",val),ct);
                case "window":case "shortcut":case "scroll":case "repeat_scroll":return await Control(plan,ct);
                case "click":case "double_click":case "right_click":case "drag":return await MouseAction(plan,frame,ct);
                case "read":
                    return await InspectLocally(ct);
                case "web_open":
                    Uri site;
                    if(!Uri.TryCreate(val,UriKind.Absolute,out site)||site.Scheme!="https"||site.UserInfo.Length!=0||site.IsLoopback||site.Host.Length==0)
                        throw new InvalidOperationException("Geçerli bir HTTPS adresi gerekli.");
                    bool youtube=YouTubeSearch.IsSearch(plan);
                    if(!automatic||!AutomationPolicy.Website(plan,site))
                        await Confirm(youtube?"YouTube’da aransın mı?\n"+YouTubeSearch.Terms(plan):"Tarayıcıda açılsın mı?\n"+site.AbsoluteUri,ct);
                    ct.ThrowIfCancellationRequested();
                    if(youtube){
                        var terms=YouTubeSearch.Terms(plan);
                        if(verify!=null)checkedSteps.Add(YouTubeSearch.Plan(terms).Value);
                        else YouTubeSearch.Open(terms,source?.Window);
                        return "YouTube araması tarayıcıya gönderildi · "+terms;
                    }
                    if(verify!=null)throw new InvalidOperationException("Denemede tarayıcı açılmaz.");
                    Process.Start(new ProcessStartInfo(site.AbsoluteUri){UseShellExecute=true});return "Bağlantı tarayıcıya gönderildi.";
                case "research":
                    if(!automatic||!AutomationPolicy.Query(plan,val))
                        await Confirm("Türkçe Vikipedi’de “"+val+"” araştırılsın mı?",ct);
                    if(verify!=null)throw new InvalidOperationException("Denemede araştırma yapılmaz.");
                    return await Providers.Research(val,ct);
                case "remember":db.Add("memory","Hafıza",val);return "Hafızaya kaydettim.";
                case "press":case "write":case "append":
                    var src=source;
                    if(src!=null&&src.Window==null&&plan.Kind!="press"&&automatic&&verify==null&&
                       await TryAutomaticElement(src,Desktop.OnMonitor(src),plan,null,ct))
                        return "YouTube arama alanına yazıldı.";
                    if(src?.Window==null)throw new InvalidOperationException("Metin ve düğme işlemleri için tek bir pencere paylaş.");
                    if(await TryAutomaticElement(src,src.Window,plan,null,ct))
                        return plan.Kind=="press"?"Gezinme öğesi etkinleştirildi.":"Boş alana metin yazıldı.";
                    await Confirm(src.Label+(plan.Kind=="write"?" içindeki metin şu içerikle değiştirilsin mi?\n":plan.Kind=="append"?" alanına bu metin eklensin mi?\n":" · Şu öğe etkinleştirilsin mi?\n")+val,ct);
                    if(verify!=null||source!=src)throw new InvalidOperationException("İşlem durduruldu.");
                    if(plan.Kind=="press")await Task.Run(()=>Desktop.Press(src.Window,val,ct),ct);
                    else await Task.Run(()=>Desktop.Write(src.Window,val,ct,plan.Kind=="append"),ct);
                    return plan.Kind=="press"?"Öğe etkinleştirildi.":"Metin yazıldı.";
                default:return await LocalAction(plan,ct);
            }
        }
        async Task ConfirmPoint(LiveSource src,Frame frame,Intent plan,CancellationToken ct){
            int x=plan.X,y=plan.Y;
            using(var ms=new MemoryStream(frame.Jpeg))
            using(var img=new System.Drawing.Bitmap(ms))
            using(var g=System.Drawing.Graphics.FromImage(img))
            using(var data=new MemoryStream()){
                using(var p=new System.Drawing.Pen(System.Drawing.Color.Black,6))g.DrawEllipse(p,x-15,y-15,30,30);
                using(var p=new System.Drawing.Pen(System.Drawing.Color.Orange,3))g.DrawEllipse(p,x-15,y-15,30,30);
                if(plan.Kind=="drag"){
                    using(var arrow=new System.Drawing.Pen(System.Drawing.Color.Turquoise,4)){
                        arrow.EndCap=System.Drawing.Drawing2D.LineCap.ArrowAnchor;
                        g.DrawLine(arrow,x,y,plan.EndX,plan.EndY);
                        g.DrawEllipse(arrow,plan.EndX-15,plan.EndY-15,30,30);
                    }
                }
                img.Save(data,System.Drawing.Imaging.ImageFormat.Jpeg);
                Send(new{type="point",url="data:image/jpeg;base64,"+Convert.ToBase64String(data.ToArray())});
            }
            await Confirm(plan.Describe()+" · "+(automatic?"Hedefi kontrol et. ":"")+src.Label+" · Onaylıyor musun?",ct);
        }
        async Task Command(string text){
            if(String.IsNullOrWhiteSpace(text)||text.Length>5000)return;
            using(var session=new CancellationTokenSource()){
                current=session;var ct=session.Token;muted=true;
                try{
                    LocalCore.SensitiveText.Check(text);
                    DateTime now=DateTime.Now;
                    var style=dialogue.Adapt(StylePrefs(),text,now);
                    var sequence=TaskSteps(text);
                    if(sequence!=null)dialogue.ForgetTopic();
                    var local=sequence==null?ResolveLocal(text,style,now):null;
                    // "Ekrandaki ilk sonucu aç" is a visual task, not an installed app.
                    if(provider!="local"&&local?.Kind=="app_open"&&
                        !(await Catalog()).Any(item=>Programs.Score(local.Value,item.Name)>0)){
                        ct.ThrowIfCancellationRequested();
                        local=null;
                    }
                    string context=PromptContext(style);
                    db.Add("chat","Sen",text);Records();
                    var history=new List<string>();string result="";
                    var guard=new StepGuard();
                    for(int i=0;i<AutomationPolicy.StepLimit;i++){
                        ct.ThrowIfCancellationRequested();Frame frame=null;var intent=sequence==null?local:sequence[i];
                        if(intent==null){
                            if(provider=="local"){
                                Send(new{type="suggest",examples=LocalCore.Capabilities.Suggest(text,Available())});
                                result=dialogue.Unknown(text,style);break;
                            }
                            State("thinking",text);
                            string prompt=context;
                            if(file.Length>0){
                                string path=file;
                                await Confirm(Path.GetFileName(path)+" dosyasının metni "+provider+" ile paylaşılsın mı?",ct);
                                prompt+="\nEk dosya:\n"+ReadFile(path);file="";Inputs();
                            }
                            if(source!=null){var src=source;frame=await Task.Run(src.Capture,ct);prompt+="\nEkran "+frame.Width+"x"+frame.Height;}
                            prompt+="\nKalan işlem sayısı: "+(AutomationPolicy.StepLimit-i)+"\nTamamlanan adımlar: "+String.Join("\n",history)+"\nGüncel kullanıcı isteği: "+text;
                            State("thinking",text);
                            string reply=await Providers.Answer(provider,model,Providers.Local(provider)?"":Keys.Read(provider),prompt,frame,ct);
                            ct.ThrowIfCancellationRequested();intent=Intent.Parse(reply,frame);
                        }
                        if(intent.Kind=="answer"){result=intent.Value;break;}
                        intent.Direct=sequence!=null||local!=null;
                        intent.Request=text;
                        if(!intent.Direct)guard.Check(intent);
                        State("executing",sequence==null?"Adım "+(i+1)+" · "+text:(i+1)+" / "+sequence.Count+" · "+intent.Describe());
                        if(intent.Direct&&intent.Kind=="click"&&source!=null&&verify==null){
                            var src=source;frame=await Task.Run(src.Capture,ct);
                            if(src!=source)throw new OperationCanceledException();
                            frame.Map(intent.X,intent.Y,frame.Bounds);
                        }
                        result=await Execute(intent,frame,ct);ct.ThrowIfCancellationRequested();
                        db.Add("event","İşlem",result);history.Add(result);Records();
                        if(sequence!=null?i+1>=sequence.Count:local!=null||intent.Kind.StartsWith("file_")||intent.Kind=="research")break;
                        if(i==AutomationPolicy.StepLimit-1)
                            throw new InvalidOperationException("16 adım sınırına ulaştım. Sonucu doğrulamak için yeni bir komut ver.");
                        await Task.Delay(450,ct);
                    }
                    if(sequence!=null)result=sequence.Count+" adım tamamlandı. "+result;
                    ct.ThrowIfCancellationRequested();
                    if(local?.Kind is "answer" or "system" or "volume_status"||local==null&&sequence==null&&history.Count==0)dialogue.Remember(result);
                    db.Add("chat","Ada",result);Records();
                    if(tts&&result.Length>0&&verify==null&&local?.Kind is not ("file_read" or "file_list" or "memory_search" or "task_search" or "memory_list" or "task_list" or "read")){
                        State("speaking",result);await Speak(LocalCore.VoiceReview.ForSpeech(result,style),ct);
                    }
                    ct.ThrowIfCancellationRequested();State("success",result);
                }catch(OperationCanceledException){if(current==session)State("idle","İşlem iptal edildi.");}
                catch(Exception ex){if(current==session){State("error",ex.Message);db.Add("event","Hata",ex.Message);Records();}}
                finally{if(current==session){current=null;muted=false;}}
            }
        }
    }
}
