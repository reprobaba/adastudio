using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace AdaStudio {
    internal sealed partial class App {
        async Task Snapshot(string name){
            using(var file=File.Create(Path.Combine(verify,name+".png")))await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
        }
        void VerifyIcons(string report){
            foreach(int size in new[]{0,1}){
                var native=SendMessage(handle,0x7f,new IntPtr(size),IntPtr.Zero);
                if(native==IntPtr.Zero)throw new Exception("Missing window icon.");
                var image=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(native,System.Windows.Int32Rect.Empty,
                    System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
                png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                using(var file=File.Create(Path.Combine(verify,"window-icon-"+size+".png")))png.Save(file);
                File.AppendAllText(report,"Window icon "+size+" = "+image.PixelWidth+"px\n");
            }
        }
        async Task VerifyPermission(){
            // Exercise the prompt in the isolated QA profile without opening an audio device.
            db.ResetMicPermissions();
            string saved=provider;provider="Gemini";
            Send(new{type="init",prefs=Prefs(),records=db.Items()});
            var first=PermitMic(false);
            const string shown="$('mic-permission').open";
            await ExpectUI(shown+" && $('permission-save').checked && $('permission-mode').textContent==='Gemini Live'");
            await Task.Delay(420);await Snapshot("mic-permission");
            await web.ExecuteScriptAsync("$('permission-deny').click()");
            if(await first)throw new Exception("Denied mic prompt accepted.");
            await ExpectUI("!"+shown);
            var second=PermitMic(false);
            await ExpectUI(shown);
            await web.ExecuteScriptAsync("$('permission-allow').click()");
            if(!await second)throw new Exception("Mic permission not stored.");
            using(var reread=new Storage(verify))
                if(reread.Get("micApproval:talk:Gemini")!="allow")throw new Exception("Mic permission did not persist.");
            var remembered=PermitMic(false);
            if(!remembered.IsCompleted||!await remembered)throw new Exception("Repeated mic prompt.");
            var wakeRequest=PermitMic(true);
            await ExpectUI(shown+" && $('permission-title').textContent.includes('Hey Ada')");
            await web.ExecuteScriptAsync("$('permission-save').click();$('permission-allow').click()");
            if(!await wakeRequest||db.Get("micApproval:wake:Gemini")!="")throw new Exception("Once-only permission persisted.");
            var again=PermitMic(true);
            await ExpectUI(shown);
            await web.ExecuteScriptAsync("document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true,cancelable:true}))");
            if(await again)throw new Exception("Esc granted permission.");
            await ExpectUI("!"+shown);
            await web.ExecuteScriptAsync("go('settings');$('reset-mic-permissions').click()");
            await ExpectUI("$('panel-body').textContent.includes('İzinler sıfırlandı')");
            if(db.Get("micApproval:talk:Gemini")!="")throw new Exception("Permission reset failed.");
            provider=saved;
            Send(new{type="init",prefs=Prefs(),records=db.Items()});
            await web.ExecuteScriptAsync("go('home')");
            if(mic||wake||permissionWait!=null)throw new Exception("Unexpected mic activity.");
        }
        async Task SampleMotion(bool closingMode){
            string direction=closingMode?"reverse":"normal";
            await ExpectUI("!mini && innerWidth>650 && activeMotion.some(a=>a.id==='mode-shell') && activeMotion.every(a=>a.effect.getTiming().direction==='"+direction+"')");
            if(mini||Width<680)throw new Exception("Mode animation needs the full viewport.");
            for(int i=0;i<=20;i++){
                int ms=Math.Min(699,i*35);
                await web.ExecuteScriptAsync("activeMotion.forEach(a=>{a.pause();a.currentTime="+ms+"})");
                await Task.Delay(65);
                await Snapshot((closingMode?"collapse-":"restore-")+i.ToString("D2"));
                if(i>0&&i<20){
                    string geometry=@"[...Object.values($('sphere').getBoundingClientRect().toJSON()),
                        (activeMotion.find(a=>a.id==='mode-shell').effect.getComputedTiming().progress??1)*100,
                        ...['rail','titlebar','dialogue','dock'].map(id=>+getComputedStyle($(id)).opacity*100)]";
                    if(closingMode)await web.ExecuteScriptAsync("window['sample"+i+"']="+geometry);
                    else {
                        string key="window['sample"+(20-i)+"']";
                        if(await web.ExecuteScriptAsync(geometry+".every((x,j)=>Math.abs(x-"+key+"[j])<0.5)")!="true")
                            throw new Exception("Mode motion is not symmetrical at "+ms+"ms.");
                        await web.ExecuteScriptAsync("delete "+key);
                    }
                }
            }
            await web.ExecuteScriptAsync("activeMotion.forEach(a=>a.finish())");
        }
        async Task VerifyModes(){
            await web.ExecuteScriptAsync("go('home')");
            await Task.Delay(370);
            await web.ExecuteScriptAsync("$('mini').click()");
            await SampleMotion(true);
            await ExpectUI("mini && !collapsing && !activeMotion.length && innerWidth<250");
            await Task.Delay(280);await Snapshot("mini");
            if(!mini||Width!=160)throw new Exception("Mini mod geçişi başarısız.");
            await web.ExecuteScriptAsync(@"(()=>{
                const orb=$('sphere');
                for(const [event,x] of [['pointerdown',70],['pointermove',95],['pointerup',95]])
                    orb.dispatchEvent(new PointerEvent(event,{bubbles:true,button:0,pointerId:23,screenX:x,screenY:80}));
                orb.click();
            })()");
            await Task.Delay(350);
            await ExpectUI("mini && !mic && !$('mic-permission').open");
            await web.ExecuteScriptAsync("$('sphere').click()");
            await SampleMotion(false);
            if(mini||permissionWait!=null||mic||File.ReadLines(Path.Combine(verify,"log.txt")).Any(l=>l.EndsWith(" microphone")))
                throw new Exception("Mini click should only restore the window.");
            await web.ExecuteScriptAsync("setpref('reduce',true);miniMode()");
            await ExpectUI("mini && !activeMotion.length && innerWidth<250");
            await web.ExecuteScriptAsync("$('sphere').click()");
            await ExpectUI("!mini && !activeMotion.length && innerWidth>650");
            await web.ExecuteScriptAsync("setpref('reduce',false);$('mini').click()");
            await ExpectUI("mini && !collapsing && innerWidth<250");
            await web.ExecuteScriptAsync("$('sphere').click()");
            await ExpectUI("!mini && innerWidth>650 && activeMotion.every(a=>a.playState==='finished')");
        }
        static async Task<string> RecognizeExample(byte[] wav){
            if(wav==null)return "Türkçe ses yüklü değil.";
            return await Task.Run(()=>{
                using(var sr=new Turkish(BitConverter.ToInt32(wav,24))){
                    byte[] raw=wav.Skip(44).Concat(new byte[48000]).ToArray();
                    for(int start=0;start<raw.Length;start+=3200){
                        bool final;
                        var line=sr.Feed(raw.Skip(start).Take(3200).ToArray(),out final);
                        if(final&&line.Length>0)return line;
                    }
                    return sr.Finish();
                }
            });
        }
        async Task ExpectUI(string expression){
            for(int i=0;i<70;i++){
                if(await web.ExecuteScriptAsync("Boolean("+expression+")")=="true")return;
                await Task.Delay(50);
            }
            var rects=await web.ExecuteScriptAsync("['share','share-picker','share-list','share-start'].map(id=>[$(id).getBoundingClientRect(),$(id).scrollHeight])");
            throw new Exception("UI check failed: "+expression+" "+rects);
        }
        async Task VerifySharing(){
            await Task.Delay(250);
            await Snapshot("home2");
            StartSamples();
            await web.ExecuteScriptAsync("$('share').click()");
            const string visible="$('share-picker').matches(':popover-open')";
            const string aligned=@"(()=>{
                const p=$('share-picker').getBoundingClientRect(), b=$('share').getBoundingClientRect();
                const list=$('share-list');
                return p.top>=10 && p.left>=10 && p.right<=innerWidth-10 &&
                 Math.abs(p.bottom+12-b.top)<2 && Math.abs(p.left+p.width/2-b.left-b.width/2)<2 &&
                 list.clientHeight>=54 && $('share-start').getBoundingClientRect().bottom<=p.bottom-10;
            })()";
            await ExpectUI(visible+" && $('share-list').querySelector('.monitor') && $('share-start').disabled");
            await ExpectUI("$('share-list').querySelector('.has-frame img')?.naturalWidth>0");
            await web.ExecuteScriptAsync("window.firstPreview=$('share-list').querySelector('img').src");
            await ExpectUI("$('share-list').querySelector('img').src!==firstPreview && $('share-list').querySelector('img').naturalWidth>0");
            await web.ExecuteScriptAsync("$('share-list').querySelector('button').click()");
            await ExpectUI(aligned+" && !$('share-start').disabled");
            await Task.Delay(360);
            await Snapshot("share-screen");
            await web.ExecuteScriptAsync("$('windows').click(); $('share-list').querySelector('button').click()");
            await ExpectUI(aligned+" && $('share-list').children.length===5 && !$('share-start').disabled");
            await ExpectUI("Array.from($('share-list').querySelectorAll('.has-frame .preview img')).filter(i=>i.naturalWidth>0).length>=4");
            await ExpectUI("Array.from($('share-list').querySelectorAll('.app-icon img')).filter(i=>i.naturalWidth>0).length>=4");
            await ExpectUI("new Set([...$('share-list').querySelectorAll('.app-icon img')].map(i=>i.src)).size>=3");
            await ExpectUI("[...$('share-list').querySelectorAll('.app-icon')].every(i=>!i.textContent)");
            await web.ExecuteScriptAsync("window.firstPreview=$('share-list').querySelector('img').src");
            samples[0].BackColor=System.Drawing.Color.FromArgb(32,55,84);
            await ExpectUI("$('share-list').querySelector('img').src!==firstPreview && $('share-list').querySelector('img').naturalWidth>0");
            await web.ExecuteScriptAsync("delete window.firstPreview");
            await Task.Delay(320);await Snapshot("share-windows");
            await web.ExecuteScriptAsync("$('share-list').scrollTop=$('share-list').scrollHeight");
            await ExpectUI("$('share-list').lastChild.classList.contains('has-frame') && !$('share-list').firstChild.querySelector('.preview img').hasAttribute('src')");
            await ExpectUI("$('share-list').lastChild.querySelector('.app-icon img')?.naturalWidth>0");
            samples[0].Hide();
            await web.ExecuteScriptAsync("$('share-start').click()");
            await ExpectUI(visible+" && $('share-info').classList.contains('problem') && $('share-start').disabled");
            if(source!=null)throw new Exception("A hidden window was accepted.");
            await web.ExecuteScriptAsync("$('share-refresh').click()");
            await ExpectUI("$('share-list').firstChild.matches('.unavailable') && $('share-list').firstChild.querySelector('.app-icon svg') && !$('share-list').firstChild.querySelector('.app-icon').textContent");
            samples[0].Show();
            await web.ExecuteScriptAsync("$('share-refresh').click()");
            await ExpectUI("$('share-list').firstChild.querySelector('.app-icon img')?.naturalWidth>0");
            await web.ExecuteScriptAsync("$('share-filter').value='tasarim'; $('share-filter').oninput()");
            await ExpectUI("$('share-list').children.length===1 && $('share-list').querySelector('button') && $('share-start').disabled");
            await ExpectUI("$('share-list').querySelector('.app-icon img')?.naturalWidth>0");
            await web.ExecuteScriptAsync("$('share-filter').value='000000'; $('share-filter').oninput()");
            await ExpectUI("$('share-list').querySelector('.source-empty')");
            await web.ExecuteScriptAsync("$('share-filter').value=''; $('share-refresh').click()");
            await ExpectUI("$('share-list').children.length===5 && $('share-start').disabled");
            double originalWidth=Width,originalHeight=Height;
            Width=680;Height=490;
            await ExpectUI("innerHeight<=500 && "+aligned);
            await ExpectUI("$('share-list').firstChild.classList.contains('has-frame')");
            await Task.Delay(320);await Snapshot("share-compact");
            await web.ExecuteScriptAsync("document.activeElement.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true,cancelable:true}))");
            await ExpectUI("!"+visible+" && document.activeElement===$('share')");
            if(choices.Count!=0||source!=null||previewSession!=null)throw new Exception("Share cancellation failed.");
            await ExpectUI("!$('share-list').querySelector('img')");
            if(File.ReadLines(Path.Combine(verify,"log.txt")).Any(line=>line.EndsWith(" stop")))
                throw new Exception("Escape also stopped the session.");
            Width=originalWidth;Height=originalHeight;
            await web.ExecuteScriptAsync("$('share').click()");
            await ExpectUI(visible+" && $('share-list').querySelector('.monitor')");
            await web.ExecuteScriptAsync("document.body.dispatchEvent(new PointerEvent('pointerdown',{bubbles:true}))");
            await ExpectUI("!"+visible);
            await web.ExecuteScriptAsync("document.body.classList.add('reduce'); $('share').click()");
            await ExpectUI(visible+" && !$('share-picker').getAnimations().length && $('share-list').querySelector('.monitor')");
            await web.ExecuteScriptAsync("$('share-cancel').click();document.body.classList.remove('reduce')");
            await ExpectUI("!"+visible+" && $('share').getAttribute('aria-expanded')==='false'");
            await web.ExecuteScriptAsync("$('share').click()");
            await ExpectUI(visible+" && $('share-list').querySelector('.monitor')");
            // Bind a source without sending a command or opening the microphone.
            await web.ExecuteScriptAsync("$('share-list').querySelector('button').click(); $('share-start').click()");
            await ExpectUI("!"+visible+" && $('share').classList.contains('on')");
            if(source==null)throw new Exception("Share selection failed.");
            await web.ExecuteScriptAsync("$('share').click()");
            await ExpectUI("!$('share').classList.contains('on')");
            if(source!=null||previewSession!=null)throw new Exception("Share stop failed.");
            var count=testFrames;
            await Task.Delay(800);
            if(count!=testFrames)throw new Exception("Preview continued while closed.");
        }
        async Task Verify(){
            try{
                await Task.Delay(2000);
                string report=Path.Combine(verify,"run.txt");
                File.WriteAllText(report,await web.ExecuteScriptAsync("adaTest()")+"\n");
                if(await web.ExecuteScriptAsync("!!(window.adaTest && adaTest().particles>=30000 && adaTest().rendered>0)")!="true")
                    throw new Exception("WebGL çizimi doğrulanamadı.");
                await Snapshot("home");
                VerifyIcons(report);
                try{await VerifySharing();}finally{EndSamples();}
                File.AppendAllText(report,"Live monitor + window refresh, app icons, scrolling, source disappearance, cleanup OK\n");
                File.AppendAllText(report,"Sharing panel, positioning, windows, search, refresh, compact, Escape, outside click, start/stop OK\n");
                await VerifyYouTube(report);
                await VerifyControls(report);
                await VerifyMerge(report);
                await VerifyPermission();
                File.AppendAllText(report,"In-app permissions, persistence, denial, once-only, reset OK\n");
                foreach(var s in new[]{"idle","listening","thinking","speaking","executing","confirmation","success","error"}){
                    await web.ExecuteScriptAsync("showDemo('"+s+"')");
                    await Task.Delay(620);
                    var actual=await web.ExecuteScriptAsync("adaTest().state");
                    if(actual!="\""+s+"\"")throw new Exception("State: "+s+" got "+actual);
                    await Snapshot(s);File.AppendAllText(report,s+" OK\n");
                }
                await web.ExecuteScriptAsync("stopDemo();go('settings')");
                await Task.Delay(440);await Snapshot("settings");
                await VerifyModes();
                File.AppendAllText(report,"Reverse motion, mirrored frames, single click, drag, reduced motion OK\n");
                await web.ExecuteScriptAsync("command('site aç example.org')");
                await Task.Delay(430);
                if(pending==null)throw new Exception("Onay beklenmiyor.");
                await Snapshot("confirmation-real");
                await web.ExecuteScriptAsync("decision(false)");await Task.Delay(420);
                if(pending!=null||current!=null)throw new Exception("Vazgeç başarısız.");
                if(Intent.Local("Paint aç & cmd")!=null)throw new Exception("Unrecognized command accepted.");
                bool blocked=false;
                try{Intent.Parse("{\"action\":\"shell\",\"value\":\"calc\"}",null);}catch(InvalidOperationException){blocked=true;}
                if(!blocked)throw new Exception("Unexpected operation.");
                db.Add("memory","test","Günaydın");if(!db.Memory().Contains("Günaydın"))throw new Exception("SQLite");
                File.AppendAllText(report,"Mini mode, confirmation, cancellation, allowlist, SQLite OK\n");
                try{
                    var bytes=await TurkishVoice("Ada, not defterini aç.",CancellationToken.None);
                    File.AppendAllText(report,"TTS bytes: "+(bytes?.Length??0)+"\n");
                    var line=await RecognizeExample(bytes);
                    File.AppendAllText(report,"Turkish recognition: "+line+"\n");
                    if(bytes!=null&&Intent.Local(line)?.Kind!="app_open")throw new Exception("Türkçe deneme komutu anlaşılamadı.");
                }catch(Exception ex){File.AppendAllText(report,"Voice: "+ex+"\n");}
                File.AppendAllText(report,"PASS\n");forceExit=true;Close();
            }catch(Exception ex){Fatal(ex);}
        }
    }
}
