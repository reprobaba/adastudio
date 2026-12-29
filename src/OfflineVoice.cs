using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AdaStudio {
    internal static class OfflineVoice {
        static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
        static void CheckFiles(string folder,CancellationToken ct){
            using var reader=new StreamReader(typeof(App).Assembly.GetManifestResourceStream("VoiceAssets.json"));
            var assets=GeminiLive.Decode(reader.ReadToEnd());
            using var sha=SHA256.Create();
            foreach(var item in assets.Where(x=>x.Key.StartsWith(folder+"/",StringComparison.Ordinal))){
                ct.ThrowIfCancellationRequested();
                var pair=(IList)item.Value;
                using var file=File.OpenRead(Path.Combine(Root,item.Key));
                if(file.Length!=Convert.ToInt64(pair[0])||
                    !string.Equals(BitConverter.ToString(sha.ComputeHash(file)).Replace("-",""),(string)pair[1],StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Ses bileşeni doğrulanamadı. Kurulumu yenile.");
            }
        }
        static async Task<byte[]> Run(bool speak,byte[] input,string arguments,CancellationToken ct){
            string folder=speak?"voice":"whisper";
            await Task.Run(()=>CheckFiles(folder,ct),ct);
            string path=Path.Combine(Root,folder);
            var info=new ProcessStartInfo(Path.Combine(path,speak?"piper.exe":"whisper-cli.exe"),arguments){
                WorkingDirectory=path,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                RedirectStandardOutput=true,RedirectStandardError=true
            };
            ct.ThrowIfCancellationRequested();
            using var process=Process.Start(info);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(22000);
            using var stop=timeout.Token.Register(()=>{try{if(!process.HasExited)process.Kill();}catch(InvalidOperationException){}});
            using var output=new MemoryStream();
            var stdout=process.StandardOutput.BaseStream.CopyToAsync(output);
            var stderr=process.StandardError.BaseStream.CopyToAsync(Stream.Null);
            try{
                using(var stdin=process.StandardInput.BaseStream)await stdin.WriteAsync(input,0,input.Length,timeout.Token);
                await Task.WhenAll(stdout,stderr);
                while(!process.HasExited)await Task.Delay(15,timeout.Token);
            }finally{
                if(!process.HasExited)try{process.Kill();}catch(InvalidOperationException){}
            }
            ct.ThrowIfCancellationRequested();
            if(timeout.IsCancellationRequested||process.ExitCode!=0)throw new InvalidOperationException("Yerel ses işlemi tamamlanamadı.");
            return output.ToArray();
        }
        internal static byte[] Wave(byte[] pcm,int hz){
            using var data=new MemoryStream();
            using var w=new BinaryWriter(data);
            w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+pcm.Length);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(hz);w.Write(2*hz);w.Write((short)2);w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));w.Write(pcm.Length);w.Write(pcm);
            return data.ToArray();
        }
        internal static async Task<byte[]> Render(string text,int rate,int pitch,CancellationToken ct){
            string scale=(pitch/(double)rate).ToString("F3",CultureInfo.InvariantCulture);
            var raw=await Run(true,Encoding.UTF8.GetBytes(LocalCore.SpeechStyle.Normalize(text)+"\n"),
                "-m ilkiz.onnx --output_raw --quiet --espeak_data espeak-ng-data --length_scale "+scale+
                " --noise_scale 0.57 --noise_w 0.69 --sentence_silence 0.15",ct);
            if(raw.Length<2)throw new InvalidDataException("İlkiz ses üretemedi.");
            return Wave(raw,22050*pitch/100);
        }
        internal static async Task<string> Review(byte[] pcm,CancellationToken ct){
            if(pcm==null||pcm.Length<6400||pcm.Length>8*32000)return "";
            var raw=await Run(false,Wave(pcm,16000),"-m ggml-base-q5_1.bin -l tr -t 4 -ng -nt -np -nf -bs 1 -bo 1 -sns -ac 512 -of transcript -f -",ct);
            return Encoding.UTF8.GetString(raw).Trim();
        }
    }
    internal sealed partial class App {
        async Task PreviewVoice(){
            if(current!=null||mic)throw new InvalidOperationException("Sesi denemek için önce mikrofonu veya işlemi durdur.");
            using var session=CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
            current=session;
            try{await Speak("Merhaba, ben Ada. Bugün birlikte ne yapalım?",session.Token,true);}
            finally{if(current==session)current=null;}
        }
        async Task Speak(string text,CancellationToken token,bool preview=false){
            var style=StylePrefs();
            if(Setting("volume",80)==0){
                if(preview)throw new InvalidOperationException("Önce Ada’nın ses düzeyini yükselt.");
                return;
            }
            var tune=LocalCore.SpeechStyle.Tune(text,style,Setting("rate",100,70,140),Setting("pitch",100,85,115));
            string id=db.Get("voice","ilkiz");
            try{
                while(text.Length>0){
                    int end=Math.Min(text.Length,270);
                    if(end<text.Length){int split=text.LastIndexOf(' ',end);if(split>120)end=split;}
                    string chunk=text.Substring(0,end);text=text.Substring(end).TrimStart();
                    byte[] data=null;
                    if(id=="ilkiz"){
                        try{data=await OfflineVoice.Render(chunk,tune.Rate,tune.Pitch,token);}
                        catch(Exception ex) when(!preview&&!token.IsCancellationRequested){db.Add("event","İlkiz",ex.Message);}
                    }
                    if(data==null)data=await TurkishVoice(chunk,token,id,tune.Rate,tune.Pitch);
                    if(data==null)throw new InvalidOperationException("Türkçe ses bulunamadı.");
                    token.ThrowIfCancellationRequested();
                    Send(new{type="audio",wav=true,data=Convert.ToBase64String(data)});
                    int rate=BitConverter.ToInt32(data,28);
                    if(rate>0)await Task.Delay(Math.Min(90000,(int)(1000L*data.Length/rate)+80),token);
                }
            }catch(OperationCanceledException){throw;}
            catch(Exception ex){if(preview)throw;db.Add("event","Seslendirme",ex.Message);}
        }
        async Task Heard(string line,byte[] pcm,CancellationToken ct){
            LocalCore.SensitiveText.Check(line);
            bool edit=db.Get("review")=="true"||LocalCore.VoiceReview.Declined(line)||LocalCore.VoiceReview.AmbiguousNumbers(line);
            bool unknown=ResolveAction(line)==null&&LocalCore.Local.Answer(line,profile,DateTime.Now)==null;
            string suggestion=unknown?LocalCore.VoiceReview.AlternativeText(line):null;
            string alt="";
            if(unknown&&pcm!=null){
                State("thinking","Sesini bu bilgisayarda tekrar kontrol ediyorum…");
                try{alt=await OfflineVoice.Review(pcm,ct);}
                catch(Exception) when(!ct.IsCancellationRequested){db.Add("event","Whisper","İkinci ses kontrolü tamamlanamadı.");}
                if(!LocalCore.VoiceReview.Offer(line,alt)||LocalCore.SensitiveText.LooksSensitive(alt))alt="";
            }
            ct.ThrowIfCancellationRequested();
            if(current!=null)return;
            if(edit||alt!=""||suggestion!=null){
                if(suggestion!=null&&LocalCore.Dialogue.Plain(suggestion)==LocalCore.Dialogue.Plain(alt))alt="";
                if(mini)SetMini(false);
                State("idle","Komutu kontrol edip gönderebilirsin.");
                Send(new{type="review",line,alt,suggestion});return;
            }
            await Command(line);
        }
    }
}
