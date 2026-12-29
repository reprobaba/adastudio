using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AdaStudio {
    internal sealed class LiveSession {
        readonly GeminiLive wire;
        readonly Func<Frame> capture;
        readonly Action<Action<byte[]>,CancellationToken> microphone;
        readonly Func<Intent,Frame,CancellationToken,Task<string>> act;
        public Action<byte[]> Playback;
        public Action Interrupt;
        public Action<string,string> Completed;
        readonly Action<Frame> preview;
        readonly Action<string,string> display;
        readonly object sync=new object();
        readonly Dictionary<int,LiveFrame> frames=new Dictionary<int,LiveFrame>();
        readonly Dictionary<string,CancellationTokenSource> calls=new Dictionary<string,CancellationTokenSource>();
        readonly HashSet<string> received=new HashSet<string>();
        readonly HashSet<string> blocked=new HashSet<string>();
        readonly BlockingCollection<Dictionary<string,object>> tools=new BlockingCollection<Dictionary<string,object>>(16);
        sealed class Turn {
            internal string Text;
            internal DateTime Heard,Ended;
            internal int Actions;
            internal bool Revoked,SearchAttempted,Queued;
            internal readonly StepGuard Guard=new StepGuard();
            internal bool Accepts(DateTime time){
                return !Revoked&&time-Heard<TimeSpan.FromSeconds(90)&&
                    (Ended==default(DateTime)||time-Ended<TimeSpan.FromSeconds(4));
            }
        }
        Turn turn;
        int generation,firstValid;
        TaskCompletionSource<int> nextImage;
        string spoken="",reply="";
        public LiveSession(GeminiLive wire,Func<Frame> capture,Action<Action<byte[]>,CancellationToken> microphone,
            Func<Intent,Frame,CancellationToken,Task<string>> act,Action<Frame> preview,Action<string,string> display){
            this.wire=wire;this.capture=capture;this.microphone=microphone;this.act=act;this.preview=preview;this.display=display;
        }
        public async Task Run(CancellationToken stop){
            using(var lifetime=CancellationTokenSource.CreateLinkedTokenSource(stop))
            using(lifetime.Token.Register(wire.Abort)){
                var ct=lifetime.Token;
                var jobs=new[]{Task.Run(()=>Screens(ct)),Task.Run(()=>Audio(ct)),Task.Run(()=>Events(ct)),Task.Run(()=>Actions(ct))};
                var first=await Task.WhenAny(jobs).ConfigureAwait(false);
                lifetime.Cancel();
                try{await Task.WhenAll(jobs).ConfigureAwait(false);}catch{}
                lock(sync){foreach(var token in calls.Values)token.Dispose();calls.Clear();frames.Clear();}
                tools.Dispose();wire.Dispose();
                await first.ConfigureAwait(false);
            }
        }
        async Task Screens(CancellationToken ct){
            if(capture==null){await Task.Delay(Timeout.Infinite,ct);return;}
            for(int id=1;!ct.IsCancellationRequested;id++){
                int started;lock(sync)started=generation;
                var captureTask=Task.Run(capture,ct);
                if(await Task.WhenAny(captureTask,Task.Delay(6000,ct)).ConfigureAwait(false)!=captureTask){
                    ct.ThrowIfCancellationRequested();throw new TimeoutException("Paylaşılan pencere görüntü vermiyor.");
                }
                var image=new LiveFrame(id,await captureTask.ConfigureAwait(false));
                ct.ThrowIfCancellationRequested();
                lock(sync){frames[id]=image;frames.Remove(id-12);}
                await wire.Send(new {realtimeInput=new {video=new {mimeType="image/jpeg",data=Convert.ToBase64String(image.Video)}}},ct).ConfigureAwait(false);
                lock(sync){
                    if(started==generation&&nextImage!=null){
                        firstValid=id;nextImage.TrySetResult(id);nextImage=null;
                    }
                }
                preview(image.Original);
                await Task.Delay(1000,ct).ConfigureAwait(false);
            }
        }
        void Audio(CancellationToken ct){
            microphone(bytes=>wire.Send(new {realtimeInput=new {audio=new {mimeType="audio/pcm;rate=16000",data=Convert.ToBase64String(bytes)}}},ct).GetAwaiter().GetResult(),ct);
        }
        async Task<int> Observe(CancellationToken token){
            if(capture==null)return 0;
            // Do not reuse frames whose capture began before this step settled.
            await Task.Delay(250,token).ConfigureAwait(false);
            Task<int> picture;
            lock(sync){
                generation++;
                nextImage=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                picture=nextImage.Task;
            }
            if(await Task.WhenAny(picture,Task.Delay(5500,token)).ConfigureAwait(false)!=picture){
                token.ThrowIfCancellationRequested();
                throw new TimeoutException("Yeni ekran görüntüsü gelmedi. Canlı işlemi durdurdum.");
            }
            return await picture.ConfigureAwait(false);
        }
        void Speech(string text,bool begin){
            lock(sync){
                if(begin||turn==null)turn=new Turn();
                turn.Heard=DateTime.UtcNow;turn.Text=text;
            }
        }
        void Halt(string current,Turn owner){
            lock(sync){
                if(owner!=null)owner.Revoked=true;
                if(turn!=owner)return;
                foreach(var call in calls)if(call.Key!=current)blocked.Add(call.Key);
            }
        }
        void Queue(Dictionary<string,object> call,CancellationToken ct,bool local=false){
            string id=GeminiLive.Str(call,"id");
            if(String.IsNullOrWhiteSpace(id))id=Guid.NewGuid().ToString("N");
            call["localId"]=id;
            call["privateSearch"]=local;
            lock(sync){
                if(!received.Add(id))return;
                if(received.Count>4096)throw new InvalidOperationException("Yeni bir canlı oturum başlat.");
                var owner=turn!=null&&turn.Accepts(DateTime.UtcNow)?turn:null;
                call["owner"]=owner;
                if(owner!=null)owner.Queued=true;
                calls[id]=CancellationTokenSource.CreateLinkedTokenSource(ct);
            }
            if(!tools.TryAdd(call))throw new InvalidOperationException("Canlı işlem sırası doldu.");
        }
        void FinishTurn(CancellationToken ct){
            lock(sync){
                if(turn==null||turn.Revoked||turn.Ended!=default(DateTime))return;
                turn.Ended=DateTime.UtcNow;
                // Some Live replies contain only a transcript. Complete a clearly
                // dictated, single search locally without synthesizing a server tool reply.
                if(!turn.Queued&&turn.Accepts(turn.Ended)&&YouTubeSearch.Direct(turn.Text)!=null)
                    Queue(new Dictionary<string,object>{{"name","search_youtube"}},ct,true);
            }
        }
        public async Task Type(string text,CancellationToken ct){
            if(String.IsNullOrWhiteSpace(text))return;
            Speech(text,true);
            if(YouTubeSearch.Direct(text)!=null){
                display("Sen",text);Completed?.Invoke(text,"");FinishTurn(ct);return;
            }
            await wire.Send(new {realtimeInput=new {text=text}},ct).ConfigureAwait(false);
        }
        static string Append(string previous,string piece){
            string joined=previous+piece;return joined.Length>4096?joined.Substring(joined.Length-4096):joined;
        }
        async Task Events(CancellationToken ct){
            while(!ct.IsCancellationRequested){
                var msg=await wire.Receive(ct).ConfigureAwait(false);
                bool finished=false;
                var content=GeminiLive.Part(msg,"serverContent");
                if(content!=null){
                    if(content.ContainsKey("interrupted")){
                        lock(sync){if(turn!=null)turn.Revoked=true;}
                        spoken="";reply="";Interrupt?.Invoke();
                    }
                    foreach(var part in GeminiLive.Items(GeminiLive.Part(content,"modelTurn"),"parts").OfType<Dictionary<string,object>>()){
                        var inline=GeminiLive.Part(part,"inlineData");
                        var data=GeminiLive.Str(inline,"data");
                        if(data!=null && (GeminiLive.Str(inline,"mimeType")??"").StartsWith("audio/pcm"))Playback?.Invoke(Convert.FromBase64String(data));
                    }
                    string input=GeminiLive.Str(GeminiLive.Part(content,"inputTranscription"),"text");
                    string output=GeminiLive.Str(GeminiLive.Part(content,"outputTranscription"),"text");
                    if(!String.IsNullOrEmpty(input)&&(spoken.Length!=0||!String.IsNullOrWhiteSpace(input))){
                        bool begin=spoken=="";
                        spoken=Append(spoken,input);Speech(spoken,begin);display("Sen",spoken);
                    }
                    if(!String.IsNullOrEmpty(output)){reply=Append(reply,output);display("Ada",reply);}
                    object complete;
                    if(content.TryGetValue("turnComplete",out complete) && true.Equals(complete)){Completed?.Invoke(spoken,reply);spoken="";reply="";finished=true;}
                }
                foreach(string id in GeminiLive.Items(GeminiLive.Part(msg,"toolCallCancellation"),"ids").OfType<string>()){
                    lock(sync){CancellationTokenSource token;if(calls.TryGetValue(id,out token))token.Cancel();}
                }
                foreach(var call in GeminiLive.Items(GeminiLive.Part(msg,"toolCall"),"functionCalls").OfType<Dictionary<string,object>>())
                    Queue(call,ct);
                if(finished)FinishTurn(ct);
            }
        }
        static int Number(Dictionary<string,object> args,string name){
            object n;int value;
            if(args==null||!args.TryGetValue(name,out n)||!Int32.TryParse(Convert.ToString(n,CultureInfo.InvariantCulture),NumberStyles.Integer,CultureInfo.InvariantCulture,out value))
                throw new InvalidOperationException("Geçersiz görüntü koordinatı.");
            return value;
        }
        internal static Intent Plan(string name,Dictionary<string,object> args,LiveFrame frame){
            string value=GeminiLive.Str(args,"name");
            switch(name){
                case "open_program":return Intent.WebCommand((value??"")+" aç")??Intent.FromControl("app_open",value,null,0);
                case "open_site":return new Intent("web_open",GeminiLive.Str(args,"url")??"");
                case "search_youtube":return YouTubeSearch.Plan(GeminiLive.Str(args,"query"));
                case "window_control":return Intent.WindowCommand(GeminiLive.Str(args,"operation"),value);
                case "press_named":return Intent.FromControl("press",value,null,0);
                case "write_text":case "append_text":
                    return Intent.FromControl(name=="write_text"?"write":"append",GeminiLive.Str(args,"text"),null,0);
                case "send_shortcut":return Intent.Shortcut(GeminiLive.Str(args,"keys")).InApp(value);
                case "scroll":return Intent.Scroll(GeminiLive.Str(args,"direction"),Number(args,"steps")).InApp(value);
                case "click_at":case "right_click_at":case "double_click_at":case "drag_to":
                    if(frame==null||frame.Id!=Number(args,"frame")||DateTime.UtcNow-frame.Created>TimeSpan.FromSeconds(12))
                        throw new InvalidOperationException("Görüntü eskidi. Güncel kareyi kullan.");
                    var p=frame.Pixel(Number(args,"x"),Number(args,"y"));
                    var plan=new Intent(name=="drag_to"?"drag":name.Substring(0,name.Length-3)){X=p.X,Y=p.Y};
                    if(name=="drag_to"){
                        var end=frame.Pixel(Number(args,"endX"),Number(args,"endY"));
                        plan.EndX=end.X;plan.EndY=end.Y;
                    }
                    return plan;
                default:throw new InvalidOperationException("Desteklenmeyen işlem.");
            }
        }
        async Task Actions(CancellationToken ct){
            foreach(var call in tools.GetConsumingEnumerable(ct)){
                string id=GeminiLive.Str(call,"localId"),name=GeminiLive.Str(call,"name");
                var args=GeminiLive.Part(call,"args");CancellationTokenSource cancel;
                var owner=call["owner"] as Turn;
                bool local=(bool)call["privateSearch"];
                lock(sync){cancel=calls[id];}
                var token=cancel.Token;
                try{
                    string result;bool ok=false;int observed=0;
                    try{
                        lock(sync){
                            if(blocked.Remove(id))throw new InvalidOperationException("Önceki işlem durduruldu. Bu adım çalıştırılmadı.");
                        }
                        // Transcripts and tool calls may arrive on separate server messages.
                        for(int i=0;owner==null&&i<20;i++){
                            lock(sync){
                                if(turn!=null&&turn.Accepts(DateTime.UtcNow)){owner=turn;owner.Queued=true;}
                            }
                            if(owner==null)await Task.Delay(100,token).ConfigureAwait(false);
                        }
                        string request;
                        Intent search;
                        lock(sync){
                            if(owner==null||owner!=turn||owner.Revoked||DateTime.UtcNow-owner.Heard>=TimeSpan.FromSeconds(90)||owner.Actions>=AutomationPolicy.StepLimit)
                                throw new InvalidOperationException("Yeni bir sesli komut bekleniyor.");
                            if(owner.SearchAttempted)throw new InvalidOperationException("YouTube araması zaten işlendi. Tekrar tıklama veya yazma.");
                            owner.Actions++;
                            request=owner.Text;
                            search=YouTubeSearch.Direct(request);
                            if(search!=null)owner.SearchAttempted=true;
                        }
                        LiveFrame frame=null;
                        if(search==null&&(name=="click_at"||name=="right_click_at"||name=="double_click_at"||name=="drag_to")){
                            int seq=Number(args,"frame");
                            lock(sync){if(seq>=firstValid)frames.TryGetValue(seq,out frame);}
                        }
                        var plan=search??Plan(name,args,frame);
                        lock(sync){
                            plan.Request=request;
                            try{owner.Guard.Check(plan);}catch(InvalidOperationException){Halt(id,owner);throw;}
                        }
                        token.ThrowIfCancellationRequested();
                        result=await act(plan,frame?.Original,token).ConfigureAwait(false);
                        observed=await Observe(token).ConfigureAwait(false);
                        ok=true;display("İşlem",result);
                    }catch(OperationCanceledException)when(token.IsCancellationRequested){continue;}
                    catch(OperationCanceledException){Halt(id,owner);result="Kullanıcı işlemi iptal etti. Dur.";display("İşlem",result);}
                    catch(TimeoutException){throw;}
                    catch(Exception ex){result=ex.Message;display("İşlem",result);}
                    if(local){Completed?.Invoke("",result);continue;}
                    var response=new Dictionary<string,object>{{"name",name},{"response",new {ok=ok,result=result,observedFrame=observed}}};
                    if(!String.IsNullOrEmpty(GeminiLive.Str(call,"id")))response.Add("id",id);
                    await wire.Send(new {toolResponse=new {functionResponses=new[]{response}}},token).ConfigureAwait(false);
                }catch(OperationCanceledException){ct.ThrowIfCancellationRequested();}
                finally{lock(sync){calls.Remove(id);blocked.Remove(id);cancel.Cancel();cancel.Dispose();}}
            }
        }
    }
}
