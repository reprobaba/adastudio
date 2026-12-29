using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace AdaStudio {
    internal sealed partial class App {
        readonly List<string> checkedSteps=new List<string>();
        void VerifyPolicy(){
            Require(automatic,"automatic default");
            foreach(string key in new[]{"Ctrl+T","Ctrl+F","Ctrl+Tab","PageDown","Ctrl+Plus"})
                Require(AutomationPolicy.Navigation(Intent.Shortcut(key),"chrome"),"browser navigation "+key);
            foreach(string key in new[]{"Enter","Ctrl+V","Ctrl+S","Ctrl+X","Ctrl+C","Ctrl+W","Space"})
                Require(!AutomationPolicy.Navigation(Intent.Shortcut(key),"chrome"),"gated "+key);
            Require(!AutomationPolicy.Navigation(Intent.Shortcut("Ctrl+T"),"powershell"),"unknown app shortcut");
            Require(!AutomationPolicy.Navigation(Intent.WindowCommand("close",""),"chrome"),"close");
            Require(AutomationPolicy.Navigation(Intent.WindowCommand("left",""),"chrome"),"snap");
            foreach(string label in new[]{"Sil","Öde","İzin ver","Delete","Send","Gönder","Onayla","Purchase","Buy","Yayınla","OK","Next","Yeni sekme ve sil"})
                Require(!AutomationPolicy.NavigationLabel(label),"risky button "+label);
            Require(AutomationPolicy.NavigationLabel("Yeni sekme"),"native new tab");
            var notepad=new ProgramEntry("Not Defteri",Path.Combine(Environment.SystemDirectory,"notepad.exe"));
            Require(AutomationPolicy.Launch(notepad,new Intent("app_open","Not Defteri"){Request="Not defterini aç"}),"launch explicit");
            Require(!AutomationPolicy.Launch(notepad,new Intent("app_open","Not Defteri"){Request="Kaç sekme var?"}),"unrequested app");
            Require(!AutomationPolicy.Launch(new ProgramEntry("Not Defteri",@"C:\Temp\any.exe"),new Intent("app_open","Not Defteri"){Direct=true}),"fake app");
            Require(!AutomationPolicy.Launch(new ProgramEntry("Google Chrome",@"C:\Temp\chrome.exe"),new Intent("app_open","Chrome"){Direct=true}),"untrusted directory");
            foreach(var command in new[]{"Google’da hava durumu ara","YouTube'da piyano dersi ara","YouTube’u aç"}){
                var webPlan=Intent.Local(command);webPlan.Direct=true;webPlan.Request=command;
                Require(webPlan.Kind=="web_open"&&AutomationPolicy.Website(webPlan,new Uri(webPlan.Value)),"direct search "+command);
            }
            var query=new Intent("web_open"){Request="Google’da Ankara hava durumunu ara"};
            Require(AutomationPolicy.Website(query,new Uri("https://www.google.com/search?q=Ankara+hava+durumu")),"requested search");
            foreach(string url in new[]{"https://example.com/delete","https://www.google.com/search?q=hidden","https://www.google.com/search?q=Ankara&user=anything","https://google.com.evil.test/","https://google.com:1234/"})
                Require(!AutomationPolicy.Website(query,new Uri(url)),"unsafe url "+url);
            Require(!AutomationPolicy.Plain("Şifre 123456"),"sensitive data");
            var guard=new StepGuard();guard.Check(query);Reject(()=>guard.Check(query),"repeated web action");
        }
        static void Require(bool pass,string label){
            if(!pass)throw new Exception("Control check: "+label);
        }
        static void Reject(Action test,string label){
            try{test();}catch(InvalidOperationException){return;}
            throw new Exception("Expected rejection: "+label);
        }
        async Task VerifyControls(string report){
            var installed=await Programs.List();
            Require(installed.Length>=4,"desktop catalog");
            File.AppendAllText(report,"Windows catalog entries: "+installed.Length+" (names kept private)\n");
            var list=await Catalog();
            Require(Programs.Find(list,Intent.Local("Ada, Discord’u aç").Value).Name=="Discord","app match");
            Require(Programs.Find(list,"Chrome'u").Name=="Google Chrome","Chrome alias");
            Require(Programs.LocalEntry("App",@"C:\Apps\App.exe","/run me")==null,"shortcut args");
            Require(Programs.LocalEntry("App",@"C:\Apps\cmd.exe","")==null,"shell");
            Reject(()=>Programs.Find(new[]{new ProgramEntry("App","a"),new ProgramEntry("App","b")},"App"),"ambiguous app");
            Reject(()=>Desktop.MatchWindow(new[]{new Target{App="Code"},new Target{App="Code"}},"Code"),"ambiguous target");
            Reject(()=>Intent.Parse("{\"action\":\"app_open\",\"value\":\"C:/Temp/test.exe\"}",null),"raw file");
            Reject(()=>Intent.Shortcut("Win+R"),"unknown key");
            Reject(()=>Intent.Scroll("down",30),"scroll bound");
            Reject(()=>Intent.Sequence(String.Join(" sonra ",Enumerable.Repeat("yenile",9))),"long sequence");
            Require(Intent.Local("Üç adım aşağı kaydır").Steps==3&&Intent.Local("yukarı iki kez kaydır").Steps==2,"spoken count");
            Require(Intent.Local("pencereyi sağa yasla").Operation=="right","snap");
            Require(Intent.Local("biraz daha").Kind=="repeat_scroll","repeat");
            Require(Intent.Local("önceki sekmeye geç").Value=="Ctrl+Shift+Tab","previous tab");
            VerifyPolicy();
            Require((await PreviewControl("Yeni sekme aç, sonra yakınlaştır")).Length==2,"local sequence");
            Require((await PreviewControl("Uygulama Google Chrome aç"))[0].Contains("Google Chrome"),"exact app");
            Require(Intent.Sequence("Chrome’a geç sonra yeni sekme aç")[1].Destination=="chromea","focused sequence");
            Require(Intent.Local("Chrome’da yeni sekme aç").Destination=="Chrome","named keyboard target");
            Reject(()=>Intent.Sequence("Paint aç sonra kaydet"),"implicit target change");
            Require(Intent.Sequence("yaz Ali ve Veli")==null&&Intent.Sequence("yenile sonra yaz Ali ve Veli")[1].Value=="Ali ve Veli","dictation");
            Require(Marshal.SizeOf(typeof(Desktop.NativeInput))==40,"native size");
            var events=Desktop.KeySequence("Ctrl+Shift+Tab");
            Require(events.Length==6&&events[2].data.key.vk==9&&events[3].data.key.flags==2&&events[5].data.key.vk==17,"key release order");
            Require(Desktop.Wheel("down",4).data.mouse.data==-480&&Desktop.Wheel("right",2).data.mouse.flags==4096,"wheel");
            foreach(string key in Intent.Shortcuts.Values)Desktop.KeySequence(key);
            var live=GeminiLive.Json(GeminiLive.Setup("models/test"));
            foreach(string key in new[]{"open_program","open_site","window_control","send_shortcut","scroll","click_at","double_click_at","right_click_at","drag_to","write_text","append_text","press_named"})
                Require(live.Contains("\"name\":\""+key+"\""),"Live "+key);
            Require(LiveSession.Plan("send_shortcut",GeminiLive.Decode("{\"keys\":\"Ctrl+T\"}"),null).Value=="Ctrl+T","Live shortcut");
            Require(LiveSession.Plan("scroll",GeminiLive.Decode("{\"direction\":\"left\",\"steps\":2}"),null).Steps==2,"Live scroll");
            Require(Intent.Parse("{\"action\":\"window\",\"operation\":\"focus\",\"value\":\"Paint\"}",null).Operation=="focus","model focus");
            File.AppendAllText(report,"Commands, native key sequences, scroll, ambiguity, permissions, model actions OK\n");
            StartSamples();
            try{
                samples.Add(new SampleWindow("Proje notları","Google Chrome",System.Drawing.Color.MidnightBlue,
                    "Deneme sayfası",null));
                source=samples.Last().Source;Inputs();
                // PrintWindow can return black for an entirely off-screen QA form.
                // Render only the owned form into the mock transport.
                var sample=samples.Last();
                Frame frame;
                using(var bitmap=new System.Drawing.Bitmap(sample.Width,sample.Height))
                using(var data=new MemoryStream()){
                    sample.DrawToBitmap(bitmap,sample.ClientRectangle);
                    bitmap.Save(data,System.Drawing.Imaging.ImageFormat.Jpeg);
                    frame=new Frame{Bounds=sample.Bounds,Width=sample.Width,Height=sample.Height,Jpeg=data.ToArray()};
                }
                await web.ExecuteScriptAsync("go('home')");
                await VerifyLiveControls(frame);
                File.AppendAllText(report,"Offline Live video, transcription, scroll, duplicate call, marked drag, rejection OK\n");
                var video=new LiveFrame(7,frame);
                var args=GeminiLive.Decode("{\"frame\":7,\"x\":125,\"y\":210,\"endX\":660,\"endY\":350}");
                Require(LiveSession.Plan("drag_to",args,video).EndX>300,"drag");
                Require(LiveSession.Plan("double_click_at",args,video).Kind=="double_click","double");
                Require(Intent.Parse("{\"action\":\"right_click\",\"x\":9,\"y\":10}",frame).Kind=="right_click","context menu");
                args["frame"]=6;Reject(()=>LiveSession.Plan("click_at",args,video),"stale frame");
                args["frame"]=7;args["y"]=1000;Reject(()=>LiveSession.Plan("click_at",args,video),"frame footer");
                await web.ExecuteScriptAsync("document.querySelector('[data-page=computer]').click()");
                await ExpectUI("$('pc-apps')?.childElementCount===8 && $('pc-auto').checked && !$('pc-auto').disabled");
                await web.ExecuteScriptAsync("$('pc-preview').click()");
                await ExpectUI("$('pc-plan').querySelectorAll('li').length===2 && $('pc-run')");
                await Task.Delay(410);await Snapshot("computer");
                checkedSteps.Clear();
                await web.ExecuteScriptAsync("$('pc-run').click()");
                await ExpectUI("state==='success' && !busy");
                Require(checkedSteps.Count==2&&pending==null,"two automatic steps");
                await web.ExecuteScriptAsync("command('üç adım aşağı kaydır sonra kaydet sonra yakınlaştır')");
                await ExpectUI("state==='confirmation' && $('utterance').textContent.includes('Ctrl+S')");
                Require(checkedSteps.Count==3,"paused before save");
                await web.ExecuteScriptAsync("decision(false)");
                await ExpectUI("state==='idle' && !busy");
                Require(checkedSteps.Count==3,"remaining steps stopped");
                await web.ExecuteScriptAsync("go('computer');$('pc-preview').click()");
                await ExpectUI("$('pc-run')");
                await web.ExecuteScriptAsync("$('pc-auto').click()");
                await ExpectUI("!autoControl && !$('pc-auto').disabled");
                Require(!automatic&&db.Get("automatic")=="false","manual saved");
                await web.ExecuteScriptAsync("$('pc-run').click()");
                await ExpectUI("state==='confirmation' && $('utterance').textContent.includes('Ctrl+T')");
                await web.ExecuteScriptAsync("decision(false)");
                await ExpectUI("state==='idle' && !busy");
                Require(current==null&&pending==null,"denial cancels whole sequence");
                await web.ExecuteScriptAsync("go('computer');$('pc-search').value='disc';$('pc-search').oninput()");
                await ExpectUI("$('pc-apps').childElementCount===1 && $('pc-apps').textContent.includes('Discord')");
                await web.ExecuteScriptAsync("$('pc-apps').firstChild.click()");
                await ExpectUI("$('pc-plan').textContent.toLowerCase().includes('discord')");
                await web.ExecuteScriptAsync("$('pc-choose').click()");
                await ExpectUI("!autoControl && !share && !$('pc-auto').checked");
                Require(source==null,"stop shared target");
                await web.ExecuteScriptAsync("$('pc-choose').click()");
                await ExpectUI("$('share-picker').matches(':popover-open') && $('windows').getAttribute('aria-pressed')==='true' && $('share-list').children.length===6");
                await web.ExecuteScriptAsync("$('share-cancel').click()");
                await ExpectUI("!$('share-picker').matches(':popover-open')");
                await web.ExecuteScriptAsync("command('Chrome’da yeni sekme aç')");
                await ExpectUI("state==='confirmation' && $('utterance').textContent.includes('Proje notları')");
                await web.ExecuteScriptAsync("decision(false)");
                await ExpectUI("state==='idle' && !busy");
                await web.ExecuteScriptAsync("go('computer')");
                await web.ExecuteScriptAsync("$('pc-auto').click()");
                await ExpectUI("autoControl && $('pc-auto').checked");
                Require(automatic&&source==null&&db.Get("automatic")=="true","auto saved without sharing");
                Width=680;Height=490;
                await ExpectUI("innerHeight<=500 && $('panel').scrollWidth<=$('panel').clientWidth && document.querySelector('.avatar').getBoundingClientRect().bottom<=innerHeight");
                await Task.Delay(370);await Snapshot("computer-compact");
                Width=1160;Height=730;
                await web.ExecuteScriptAsync("go('home')");
                await ExpectUI("innerHeight>700");
                File.AppendAllText(report,"Automatic sequence, dynamic risk gate, rejection stops queue, manual mode, scope, app filters OK\n");
            }finally{EndSamples();}
        }
    }
}
