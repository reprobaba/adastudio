using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AdaStudio {
    internal sealed partial class App {
        // An in-memory peer drives the actual Live receive loop. No network or audio devices.
        sealed class TestPeer:WebSocket {
            readonly BlockingCollection<byte[]> messages=new BlockingCollection<byte[]>();
            public readonly ConcurrentQueue<string> Responses=new ConcurrentQueue<string>();
            public readonly TaskCompletionSource<bool> Video=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public override WebSocketCloseStatus? CloseStatus=>null;
            public override string CloseStatusDescription=>null;
            public override string SubProtocol=>null;
            public override WebSocketState State=>WebSocketState.Open;
            public override void Abort(){}
            public override void Dispose(){}
            public override Task CloseAsync(WebSocketCloseStatus status,string message,CancellationToken ct)=>Task.CompletedTask;
            public override Task CloseOutputAsync(WebSocketCloseStatus status,string message,CancellationToken ct)=>Task.CompletedTask;
            public void Queue(object obj){messages.Add(Encoding.UTF8.GetBytes(GeminiLive.Json(obj)));}
            public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> dest,CancellationToken ct){
                var bytes=messages.Take(ct);
                Array.Copy(bytes,0,dest.Array,dest.Offset,bytes.Length);
                return Task.FromResult(new WebSocketReceiveResult(bytes.Length,WebSocketMessageType.Text,true));
            }
            public override Task SendAsync(ArraySegment<byte> data,WebSocketMessageType kind,bool end,CancellationToken ct){
                string json=Encoding.UTF8.GetString(data.Array,data.Offset,data.Count);
                if(json.Contains("\"setup\""))Queue(new {setupComplete=new {}});
                if(json.Contains("\"video\""))Video.TrySetResult(true);
                if(json.Contains("\"toolResponse\""))Responses.Enqueue(json);
                return Task.CompletedTask;
            }
        }
        async Task VerifyLiveControls(Frame frame){
            var peer=new TestPeer();
            var wire=new GeminiLive(peer,"models/test");
            using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(10))){
                await wire.Handshake(stop.Token);
                int sent=0;checkedSteps.Clear();
                var session=new LiveSession(wire,()=>frame,
                    (deliver,ct)=>ct.WaitHandle.WaitOne(),
                    (plan,image,ct)=>{
                        Interlocked.Increment(ref sent);
                        if(plan.Kind=="scroll"&&plan.Value=="down"&&plan.Steps==2&&plan.Request.Contains("kaydır"))
                            return Dispatcher.InvokeAsync(()=>Execute(plan,null,ct)).Task.Unwrap();
                        if(plan.Kind=="drag"&&image==frame)return Dispatcher.InvokeAsync(()=>Execute(plan,image,ct)).Task.Unwrap();
                        throw new Exception("Unexpected action.");
                    },image=>{},(who,text)=>{});
                var job=session.Run(stop.Token);
                try{
                    Require(await Task.WhenAny(peer.Video.Task,Task.Delay(3000))==peer.Video.Task,"Live sample video");
                    peer.Queue(new {serverContent=new {inputTranscription=new {text="İki adım aşağı kaydır"}}});
                    var scroll=new {id="test1",name="scroll",args=new {direction="down",steps=2,name=""}};
                    peer.Queue(new {toolCall=new {functionCalls=new object[]{scroll,scroll}}});
                    for(int i=0;i<100&&peer.Responses.IsEmpty;i++)await Task.Delay(40);
                    Require(checkedSteps.Count==1&&peer.Responses.Count==1,"Live scroll without approval");
                    var first=GeminiLive.Decode(peer.Responses.ToArray()[0]);
                    var fn=GeminiLive.Items(GeminiLive.Part(first,"toolResponse"),"functionResponses")[0] as System.Collections.Generic.Dictionary<string,object>;
                    int seq=(int)GeminiLive.Part(fn,"response")["observedFrame"];
                    Require(seq>1,"post-action observation");
                    var stale=new {id="stale",name="click_at",args=new {frame=1,x=250,y=280}};
                    var drag=new {id="test2",name="drag_to",args=new {frame=seq,x=120,y=280,endX=590,endY=650}};
                    var tail=new {id="queued",name="scroll",args=scroll.args};
                    peer.Queue(new {toolCall=new {functionCalls=new object[]{stale,drag,tail}}});
                    await ExpectUI("state==='confirmation' && $('target-shot')?.naturalWidth>0 && $('utterance').textContent.includes('Sürükle')");
                    await Task.Delay(230);await Snapshot("computer-drag");
                    await web.ExecuteScriptAsync("decision(false)");
                    for(int i=0;i<80&&peer.Responses.Count<4;i++)await Task.Delay(35);
                    var results=peer.Responses.ToArray();
                    Require(sent==2&&results.Length==4&&results[0].Contains("\"ok\":true")&&results[1].Contains("\"ok\":false")&&results[2].Contains("\"ok\":false")&&results[3].Contains("\"ok\":false")&&pending==null,"Live replies and denial");
                }finally{
                    stop.Cancel();
                    try{await job;}catch(OperationCanceledException){}
                    State("idle","Deneme bitti.");
                }
            }
        }
    }
}
