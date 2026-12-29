using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

using Windows.Foundation;
using Windows.Storage.Streams;

using Windows.Media.SpeechSynthesis;

namespace AdaStudio {
    internal sealed partial class App {
        CancellationTokenSource recognition;
        volatile bool muted;
        TaskCompletionSource<string> permissionWait;
        string permissionToken="";
        void StopAudio(){
            var old=recognition;recognition=null;
            old?.Cancel();
            Send(new{type="silence"});
        }
        void UI(CancellationToken token,Action action){
            if(!token.IsCancellationRequested&&!closing.IsCancellationRequested)
                Dispatcher.BeginInvoke(new Action(()=>{if(!token.IsCancellationRequested&&!closing.IsCancellationRequested)action();}));
        }
        internal static async Task WaitFor(IAsyncInfo operation,CancellationToken ct){
            while(operation.Status==AsyncStatus.Started){
                if(ct.IsCancellationRequested){operation.Cancel();ct.ThrowIfCancellationRequested();}
                await Task.Delay(15);
            }
            if(operation.Status==AsyncStatus.Error)throw operation.ErrorCode;
            if(operation.Status==AsyncStatus.Canceled)throw new OperationCanceledException();
        }
        static async Task<byte[]> TurkishVoice(string text,CancellationToken ct,string voiceId="",int rate=100,int pitch=100){
            using(var synth=new SpeechSynthesizer()){
                var voiceInfo=SpeechSynthesizer.AllVoices.FirstOrDefault(v=>v.Language.StartsWith("tr",StringComparison.OrdinalIgnoreCase));
                if(voiceInfo==null)return null;
                synth.Voice=SpeechSynthesizer.AllVoices.FirstOrDefault(v=>v.Id==voiceId)??voiceInfo;
                synth.Options.SpeakingRate=rate/100d;synth.Options.AudioPitch=pitch/100d;
                var operation=synth.SynthesizeTextToStreamAsync(text);
                await WaitFor(operation,ct);
                using(var stream=operation.GetResults())
                using(var reader=new DataReader(stream.GetInputStreamAt(0))){
                    var read=reader.LoadAsync((uint)stream.Size);
                    await WaitFor(read,ct);
                    var bytes=new byte[read.GetResults()];
                    reader.ReadBytes(bytes);return bytes;
                }
            }
        }
        async Task<bool> PermitMic(bool hotword){
            if(pending!=null||permissionWait!=null||quitting)return false;
            string scope="micApproval:"+(hotword?"wake:":"talk:")+provider;
            if(db.Get(scope)=="allow")return true;
            bool live=!hotword&&provider=="Gemini";
            string info=hotword?"Ada, “Hey Ada” sözünü bu bilgisayarda dinler. Bu özellik açıkken mikrofon açık kalır.":
                live?"Sesin ve paylaşmayı seçtiğin ekran veya pencere görüntüsü Gemini Live’a gönderilir.":
                "Ada, konuşmanı bu bilgisayarda metne dönüştürür.";
            if(!live&&provider!="local")
                info+=" İsteğinin metni ve paylaşmayı seçtiğin görüntü "+provider+" ile paylaşılabilir.";
            if(mini)SetMini(false);
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            if(verify==null)Activate();
            var wait=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            string token=Guid.NewGuid().ToString("N");
            permissionWait=wait;permissionToken=token;
            try{
                Send(new{type="micPrompt",token,hotword,info,
                    mode=live?"Gemini Live":provider=="local"?"Yerel komutlar":provider});
                string choice=await wait.Task;
                if(permissionWait!=wait||quitting)return false;
                if(choice=="remember")db.Pref(scope,"allow");
                return choice=="remember"||choice=="once";
            }finally{
                if(permissionWait==wait){permissionWait=null;permissionToken="";}
                Send(new{type="micDismiss",token});
            }
        }
        async Task<bool> EnableWake(){
            if(recognition!=null)throw new InvalidOperationException("Önce açık mikrofonu durdur.");
            if(!await PermitMic(true))return false;
            await StartRecognition(true);
            return wake;
        }
        async Task StartRecognition(bool hotword){
            if(recognition!=null)return;
            var stop=CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
            recognition=stop;wake=hotword;mic=true;muted=false;Inputs();
            State("thinking","Türkçe ses modeli yükleniyor…");
            try{
                var sr=await Task.Run(()=>new Turkish(),stop.Token);
                if(stop.IsCancellationRequested){sr.Dispose();stop.Dispose();return;}
                State("listening",wake?"“Hey Ada” bekleniyor.":"Seni dinliyorum.");
                _=PumpSpeech(sr,stop,hotword);
            }catch{
                if(recognition==stop){recognition=null;mic=false;wake=false;Inputs();}
                stop.Dispose();throw;
            }
        }
        async Task PumpSpeech(Turkish sr,CancellationTokenSource stop,bool hotword){
            var ct=stop.Token;
            try{
                bool review=db.Get("recognition")=="whisper";
                string device=db.Get("inputDevice");int sensitivity=Setting("sensitivity",50);
                using(sr)await Task.Run(()=>{
                    using var clip=new MemoryStream();
                    string last="";
                    DateTime armedUntil=DateTime.MinValue;
                    bool reset=false;
                    Microphone.Run(bytes=>{
                        if(muted){reset=true;return;}
                        if(reset){sr.Reset();last="";reset=false;clip.SetLength(0);}
                        UI(ct,()=>Send(new{type="sample",data=Convert.ToBase64String(bytes)}));
                        bool final;
                        var line=sr.Feed(bytes,out final).Trim();
                        if(review&&clip.Length<=8*32000)clip.Write(bytes,0,bytes.Length);
                        byte[] segment=final&&review&&clip.Length<=8*32000?clip.ToArray():null;
                        if(final)clip.SetLength(0);
                        if(line.Length==0)return;
                        if(hotword&&DateTime.UtcNow>armedUntil){
                            if(!line.StartsWith("hey ada",StringComparison.OrdinalIgnoreCase))return;
                            line=line.Substring(7).Trim(' ','.',',','!');
                            if(line.Length==0){
                                if(final)armedUntil=DateTime.UtcNow.AddSeconds(9);
                                UI(ct,()=>State("listening","Seni dinliyorum."));return;
                            }
                        }
                        if(!final){
                            if(line!=last)UI(ct,()=>{if(current==null)State("listening",line);});
                            last=line;return;
                        }
                        armedUntil=DateTime.MinValue;last="";muted=true;reset=true;
                        UI(ct,async ()=>{
                            try{if(current==null)await Heard(line,segment,ct);}
                            catch(OperationCanceledException){}
                            catch(Exception ex){State("error",ex.Message);}
                            finally{if(recognition==stop)muted=false;}
                        });
                    },ct,device,sensitivity);
                },ct);
            }catch(Exception ex){
                if(!ct.IsCancellationRequested)State("error",ex.Message);
            }finally{
                if(recognition==stop){recognition=null;mic=false;wake=false;Inputs();}
                stop.Dispose();
            }
        }
        async Task Listen(bool hotword){
            if(!await PermitMic(hotword))return;
            if(provider!="Gemini"){await StartRecognition(false);return;}
            string key=Keys.Read("Gemini");
            if(key.Length==0)throw new InvalidOperationException("Ayarlar’dan Gemini API anahtarını kaydet.");
            using(var session=new CancellationTokenSource()){
                var ct=session.Token;current=session;State("thinking","Gemini Live’a bağlanıyorum…");
                var shared=source;GeminiLive wire=null;
                try{
                    using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct)){
                        timeout.CancelAfter(35000);wire=await GeminiLive.Connect(key,null,timeout.Token);
                    }
                    ct.ThrowIfCancellationRequested();mic=true;Inputs();State("listening","Seni dinliyorum.");
                    Func<Frame> capture=shared==null?null:new Func<Frame>(shared.Capture);
                    string device=db.Get("inputDevice");int sensitivity=Setting("sensitivity",50);
                    voice=new LiveSession(wire,capture,(deliver,token)=>Microphone.Run(bytes=>{
                        UI(token,()=>Send(new{type="sample",data=Convert.ToBase64String(bytes)}));
                        deliver(bytes);
                    },token,device,sensitivity),
                    (plan,image,token)=>Dispatcher.InvokeAsync(()=>Execute(plan,image,token)).Task.Unwrap(),frame=>{},(who,message)=>UI(ct,()=>{
                        if(pending!=null)return;
                        if(who=="İşlem"){db.Add("event","Canlı işlem",message);Records();}
                        State(who=="Sen"?"listening":who=="Ada"?"speaking":"executing",message);
                    }));
                    voice.Playback=bytes=>UI(ct,()=>{if(tts&&pending==null)Send(new{type="audio",wav=false,data=Convert.ToBase64String(bytes)});});
                    voice.Interrupt=()=>UI(ct,()=>Send(new{type="silence"}));
                    voice.Completed=(input,output)=>UI(ct,()=>{
                        db.Add("chat","Sen",input);db.Add("chat","Ada",output);Records();
                        if(pending==null)State("listening",String.IsNullOrEmpty(output)?"Seni dinliyorum.":output);
                    });
                    await voice.Run(ct);
                }catch(OperationCanceledException){if(!ct.IsCancellationRequested)State("error","Canlı oturum zaman aşımına uğradı.");}
                catch(Exception ex){if(!ct.IsCancellationRequested)State("error",ex.Message);}
                finally{
                    if(current==session){current=null;voice=null;mic=false;source=null;Inputs();}
                    session.Cancel();wire?.Dispose();
                }
            }
        }
    }
}
