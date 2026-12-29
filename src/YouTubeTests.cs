using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace AdaStudio {
    internal sealed partial class App {
        static async Task Until(Func<bool> ready,string description){
            for(int i=0;i<120&&!ready();i++)await Task.Delay(25);
            Require(ready(),description);
        }
        async Task VerifyYouTube(string report){
            string[] cases={
                "Ada, YouTube’da piyano dersi ara.",
                "YouTube'a gir ve piyano dersi arat",
                "YouTube'u aç sonra piyano dersi ara",
                "You Tube da piyano dersi araması yap",
                "YouTube arama kısmına piyano dersi yaz ve ara",
                "piyano dersi YouTube'da ara",
                "Yutub'da piyano dersi bul",
                "YouTube'dan “piyano dersi” ara",
                "YouTube’da piyano dersi aratır mısın?"
            };
            foreach(var line in cases){
                Require(YouTubeSearch.Extract(line)=="piyano dersi","search grammar "+line);
                Require(Intent.Sequence(line)==null,"standalone search");
                var intent=Intent.Local(line);
                Require(YouTubeSearch.IsSearch(intent),"YouTube routing");
                intent.Request=line;
                Require(AutomationPolicy.Website(intent,new Uri(intent.Value)),"YouTube ordinary query");
            }
            foreach(var line in new[]{"YouTube'u aç","YouTube'da piyano ara sonra ilk videoyu aç","YouTube’da piyano ara deme","ara","YouTube'da arama yapma","YouTube'da piyano aramayı iptal et"})
                Require(YouTubeSearch.Extract(line)==null,"unexpected search "+line);
            const string term="İzmir & Çeşme #1 + 50%";
            var encoded=YouTubeSearch.Plan(term);
            Require(encoded.Value=="https://www.youtube.com/results?search_query=%C4%B0zmir%20%26%20%C3%87e%C5%9Fme%20%231%20%2B%2050%25","encoded terms");
            Require(YouTubeSearch.Terms(encoded)==term,"query roundtrip");
            var fill=Intent.Local("Ada, YouTube arama kutusuna İstanbul metro haritası yaz");
            Require(fill.Kind=="youtube_field"&&fill.Value=="İstanbul metro haritası"&&!YouTubeSearch.IsSearch(fill),"draft does not submit");
            Require(YouTubeSearch.IsSearch(Intent.Local("Ada, YouTube arama kutusuna İstanbul metro haritası yaz ve ara")),"explicit submission");
            Require(Desktop.SearchIdentity(ControlType.ComboBox,"","Ara",""),"empty accessible name and Turkish placeholder");
            Require(Desktop.SearchIdentity(ControlType.ComboBox,"","","search_query"),"YouTube search ID");
            Require(Desktop.SearchIdentity(ControlType.Edit,"Search","",""),"search edit");
            Require(!Desktop.SearchIdentity(ControlType.ComboBox,"Şifre","Ara","search_query"),"conflicting label");
            Require(!Desktop.SearchIdentity(ControlType.ComboBox,"","","")&&!Desktop.SearchIdentity(ControlType.Button,"Ara","",""),"no unknown controls");
            Reject(()=>YouTubeSearch.Plan(""),"empty search");
            Reject(()=>YouTubeSearch.Plan("abc\nxyz"),"newline search");
            Require(!AutomationPolicy.Website(new Intent("web_open"){Request="YouTube'da şehir ara"},new Uri(encoded.Value)),"different query");
            var sensitive=YouTubeSearch.Plan("şifre 123456");sensitive.Request="YouTube'da şifre 123456 ara";
            Require(!AutomationPolicy.Website(sensitive,new Uri(sensitive.Value)),"sensitive query");
            Require(GeminiLive.Json(GeminiLive.Setup("models/test")).Contains("\"search_youtube\""),"tool declaration");
            Require(Intent.Parse("{\"action\":\"search_youtube\",\"value\":\"piyano\"}",null).Value==YouTubeSearch.Plan("piyano").Value,"text provider");
            Require(LiveSession.Plan("search_youtube",GeminiLive.Decode("{\"query\":\"piyano\"}"),null).Value==YouTubeSearch.Plan("piyano").Value,"live provider");

            checkedSteps.Clear();
            await web.ExecuteScriptAsync("go('home');command('Ada, YouTube’da piyano dersi ara')");
            await ExpectUI("state==='success' && !busy");
            Require(checkedSteps.Count==1&&checkedSteps[0].EndsWith("piyano%20dersi")&&pending==null,"typed route");
            File.AppendAllText(report,"YouTube grammar, URL escaping, privacy gate, typed command OK\n");

            var peer=new TestPeer();
            var wire=new GeminiLive(peer,"models/qa");
            var actions=new ConcurrentQueue<string>();
            var completions=new ConcurrentQueue<string>();
            using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(15))){
                var ct=stop.Token;
                await wire.Handshake(ct);
                var session=new LiveSession(wire,null,(deliver,token)=>token.WaitHandle.WaitOne(),
                    (plan,image,token)=>{
                        actions.Enqueue(plan.Kind);
                        if(plan.Kind=="scroll")return Task.FromResult("scroll");
                        if(!YouTubeSearch.IsSearch(plan))throw new Exception("No generic click, write or Enter allowed.");
                        return Dispatcher.InvokeAsync(()=>Execute(plan,image,token)).Task.Unwrap();
                    },unused=>{},(who,message)=>{});
                session.Completed=(user,reply)=>{if(reply.Length>0)completions.Enqueue(reply);};
                var job=session.Run(ct);
                try{
                    var click=new {id="old-click",name="click_at",args=new {frame=3,x=57,y=80}};
                    var write=new {id="old-write",name="write_text",args=new {text="wrong"}};
                    peer.Queue(new {serverContent=new {inputTranscription=new {text="Ada, YouTube’da"}}});
                    peer.Queue(new {serverContent=new {inputTranscription=new {text=" "}}});
                    peer.Queue(new {serverContent=new {inputTranscription=new {text="gitar dersi ara."},turnComplete=true},
                        toolCall=new {functionCalls=new object[]{click,write}}});
                    await Until(()=>peer.Responses.Count==2,"response after complete");
                    Require(actions.Count==1&&checkedSteps.Count==2&&checkedSteps[1].EndsWith("gitar%20dersi")&&pending==null,"no stale clicks or duplicate writes");
                    peer.Queue(new {serverContent=new {inputTranscription=new {text="YouTube'da çiçek ara"},turnComplete=true}});
                    await Until(()=>completions.Count==1,"transcript-only fallback");
                    var search=new {id="late-search",name="search_youtube",args=new {query="çiçek"}};
                    peer.Queue(new {toolCall=new {functionCalls=new[]{search}}});
                    await Until(()=>peer.Responses.Count==3,"late duplicate answered");
                    Require(actions.Count==2&&checkedSteps[2].EndsWith("%C3%A7i%C3%A7ek"),"one search per request");
                    await session.Type("YouTube'da dağ bisikleti ara",ct);
                    await Until(()=>completions.Count==2,"typed during Live");
                    Require(actions.Count==3&&checkedSteps[3].EndsWith("da%C4%9F%20bisikleti"),"typed during live terms");
                    peer.Queue(new {serverContent=new {inputTranscription=new {text="Sayfayı kaydır"},turnComplete=true}});
                    peer.Queue(new {toolCall=new {functionCalls=new[]{new {id="late-scroll",name="scroll",args=new {direction="down",steps=2}}}}});
                    await Until(()=>peer.Responses.Count==4,"late tool");
                    Require(actions.Count==4&&actions.ToArray()[3]=="scroll"&&pending==null,"post-turn action bound to current request");
                }finally{
                    stop.Cancel();try{await job;}catch(OperationCanceledException){}
                }
            }
            checkedSteps.Clear();
            File.AppendAllText(report,"Live partial transcription, old click + write, turn completion, no-tool fallback, late duplicate, in-call typing OK\n");
        }
    }
}
