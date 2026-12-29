using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LC=AdaStudio.LocalCore;

namespace AdaStudio {
    internal sealed partial class App {
        async Task VerifyMerge(string report){
            void Require(bool ok,string label){
                if(!ok)throw new InvalidOperationException("Birleşim testi başarısız · "+label);
                File.AppendAllText(report,label+" OK\n");
            }
            var now=new DateTime(2026,12,25,10,0,0);
            var p=StylePrefs();
            string Answer(string text)=>ResolveLocal(text,p,now)?.Value??"";
            var sum=Answer("Yirmi beş artı yedi");
            var fraction=Answer("Bunun yüzde 25’i kaç?");
            Require(sum.Contains("32")&&fraction.Contains("8"),"Hesap ve takip "+sum+" / "+fraction);
            var sys=ResolveLocal("Bilgisayar ne zamandır açık?",p,now);
            Require(sys?.Value=="uptime"&&LC.Inspection.SystemInfo(sys.Value).Length>5,"Çalışma süresi");
            dialogue.Topic("system",now);
            Require(Answer("Peki ya disk?")=="disk","Sistem takibi");
            Require(ResolveAction("Ayarları aç")?.Kind=="navigate"&&ResolveAction("Notlarımda prova ara")?.Kind=="memory_search"&&
                ResolveAction("Görevlerimde sunum bul")?.Kind=="task_search"&&ResolveAction("Sesin yüzde kaç?")?.Kind=="volume_status","Yerel komutlar");
            Require(TaskSteps("Not defteri aç -> Sesini yüzde 60 yap")?.Count==2,"Görev zinciri");
            db.Add("memory","Hafıza","Özel prova kaydı");
            Require(db.FindLocal("memory","prova").Length==1&&!PromptContext(p).Contains("prova"),"Özel notlar");
            ChangeExtra("includeContext","true");
            Require(PromptContext(p).Contains("prova"),"İzinli bağlam");
            includeContext=false;
            Require(LC.SensitiveText.LooksSensitive("parola=ornek1234"),"Gizli değer filtresi");
            await Command("Neler yapabiliyorsun?");
            await Task.Delay(200);
            var guides=await web.ExecuteScriptAsync("document.querySelectorAll('.guide-list section').length");
            Require(guides=="21","Rehber "+guides);
            await Snapshot("guide");
            await web.ExecuteScriptAsync("document.querySelector('.guide-list .example').click()");
            Require(await web.ExecuteScriptAsync("page==='home'&&$('entry').value.length>0&&!busy")=="true","Örnek komut taslağı");
            await web.ExecuteScriptAsync("draft('');go('settings');document.querySelectorAll('.settings-group')[1].open=true;document.querySelectorAll('.settings-group')[1].scrollIntoView()");
            await Task.Delay(250);await Snapshot("voice-settings");
            Require(await web.ExecuteScriptAsync("document.querySelectorAll('.settings-group input[type=range]').length")=="4","Ses ayarları");
            await web.ExecuteScriptAsync("go('home')");
            using(var image=new System.Drawing.Bitmap(720,150))
            using(var g=System.Drawing.Graphics.FromImage(image))
            using(var f=new System.Drawing.Font("Arial",44))
            using(var buffer=new MemoryStream()){
                g.Clear(System.Drawing.Color.White);g.DrawString("ADA 12345",f,System.Drawing.Brushes.Black,25,23);
                image.Save(buffer,System.Drawing.Imaging.ImageFormat.Jpeg);
                if(Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages.Count>0)
                    Require((await LC.Inspection.Text(buffer.ToArray(),CancellationToken.None)).Contains("12345"),"Windows OCR");
                else File.AppendAllText(report,"Windows dil paketi bulunamadı. OCR testi atlandı.\n");
            }
            var previous=Path.Combine(verify,"legacy");
            using(var sample=new Storage(previous)){sample.Add("task","Görev","Sunumu hazırla");sample.Pref("tone","warm");}
            string legacy=Path.Combine(previous,"ada.sqlite");
            Require(db.Import(legacy)==1&&db.Import(legacy)==0&&db.Get("tone")!="warm"&&db.FindLocal("task","sunum").Length==1,"Kayıt aktarımı");
            Require(!LC.VoiceReview.Offer("hayır","Saat kaç")&&!LC.VoiceReview.Offer("bu nedir","Paint aç"),"Sesli öneri sınırları");
            var speech=await OfflineVoice.Render("Bilgisayar ne zamandır açık?",100,100,CancellationToken.None);
            Require(speech.Length>9000&&BitConverter.ToInt32(speech,24)==22050,"İlkiz");
            int count=(speech.Length-44)/2*16000/22050;
            byte[] pcm=new byte[2*count+16000];
            for(int i=0;i<count;i++)Buffer.BlockCopy(speech,44+2*(int)(i*22050L/16000),pcm,2*i,2);
            var review=await OfflineVoice.Review(pcm,CancellationToken.None);
            Require(!String.IsNullOrWhiteSpace(review),"Whisper metin üretti · "+review);
            Require(LC.VoiceReview.Offer("anlaşılamadı","Bilgisayar ne zamandır açık?"),"Whisper öneri filtresi");
            dialogue.Clear();
        }
    }
}
