using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Dict=System.Collections.Generic.Dictionary<string,object>;
[assembly:System.Reflection.AssemblyTitle("Ada")]
[assembly:System.Reflection.AssemblyProduct("Ada Studio")]
[assembly:System.Reflection.AssemblyVersion("1.6.0.0")]

namespace AdaStudio {
    internal sealed partial class App : Window {
        [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
        [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32")] static extern bool ReleaseCapture();
        [DllImport("user32")] static extern IntPtr SendMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
        const string Site="https://ada.local/index.html";
        const int Hotkey=0x4144;
        readonly string home,verify;
        readonly Storage db;
        readonly WebView2CompositionControl view;
        CoreWebView2 web;
        IntPtr handle;
        bool mini,quitting,ready,registered,forceExit;
        Rect normal;
        bool wasMax;
        Point? lastMini;
        CancellationTokenSource current;
        LiveSource source;
        LiveSession voice;
        string file="",profile,provider,model;
        bool reduced,pin,tts,mic,wake;
        bool automatic;
        readonly CancellationTokenSource closing=new CancellationTokenSource();

        [STAThread] public static int Main(string[] args){
            string qa=args.Length==2 && args[0]=="--verify"?Path.GetFullPath(args[1]):null;
            try{
                if(qa!=null)Directory.CreateDirectory(qa);
                System.Net.ServicePointManager.SecurityProtocol|=System.Net.SecurityProtocolType.Tls12;
                using var single=qa==null?new Mutex(false,@"Local\AdaStudio-"+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value):null;
                if(single!=null){try{if(!single.WaitOne(0))return 0;}catch(AbandonedMutexException){}}
                var application=new Application();
                return application.Run(new App(qa));
            }catch(Exception e){
                if(qa!=null)File.WriteAllText(Path.Combine(qa,"failure.txt"),e.ToString());
                else MessageBox.Show(e.Message,"Ada",MessageBoxButton.OK,MessageBoxImage.Error);
                return 1;
            }
        }
        App(string qa){
            verify=qa;home=qa??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AdaStudio");
            db=new Storage(home);
            automatic=db.Get("automatic","true")=="true";
            profile=db.Get("profile",Environment.UserName);provider=db.Get("provider","local");
            model=db.Get("model:"+provider);
            reduced=db.Get("reduce")=="true";pin=db.Get("pin","true")=="true";tts=db.Get("tts","true")=="true";
            Title="Ada";WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
            using(var data=typeof(App).Assembly.GetManifestResourceStream("Ada.ico")){
                var icons=new IconBitmapDecoder(data,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                Icon=icons.Frames.OrderByDescending(f=>f.PixelWidth).First();
            }
            ResizeMode=ResizeMode.CanResize;WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Width=Math.Min(1240,SystemParameters.WorkArea.Width*.93);Height=Math.Min(780,SystemParameters.WorkArea.Height*.94);
            MinWidth=680;MinHeight=490;
            if(qa!=null){ShowInTaskbar=false;ShowActivated=false;WindowStartupLocation=WindowStartupLocation.Manual;Left=-12000;Top=-12000;Width=1160;Height=730;}
            view=new WebView2CompositionControl{DefaultBackgroundColor=System.Drawing.Color.Transparent,AllowExternalDrop=false};
            Content=view;
            SourceInitialized+=delegate{
                handle=new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(handle).AddHook(WindowProc);
                registeredF10=qa==null&&RegisterHotKey(handle,Hotkey+1,0x4003,0x79);
                registered=qa==null && RegisterHotKey(handle,Hotkey,0x4003,0x77);
            };
            Loaded+=async delegate{try{await Start();}catch(Exception e){Fatal(e);}};
            StateChanged+=delegate{if(WindowState==WindowState.Minimized)CancelPreviews();};
            Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
                if(!forceExit&&ready){e.Cancel=true;Quit();}
            };
            Closed+=delegate{ready=false;closing.Cancel();Stop(false);if(registeredF10)UnregisterHotKey(handle,Hotkey+1);if(registered)UnregisterHotKey(handle,Hotkey);view.Dispose();db.Dispose();};
        }
        IntPtr WindowProc(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg==0x312&&(w.ToInt32()==Hotkey||w.ToInt32()==Hotkey+1)){handled=true;Stop(true);}
            if(msg==0x84&&!mini&&WindowState==WindowState.Normal&&IsVisible){
                int pos=unchecked((int)l.ToInt64());
                Point p=PointFromScreen(new Point((short)(pos&65535),(short)(pos>>16)));
                int x=p.X<6?-1:p.X>ActualWidth-6?1:0;
                int y=p.Y<6?-1:p.Y>ActualHeight-6?1:0;
                if(x!=0||y!=0){handled=true;return new IntPtr(y<0?(x<0?13:x>0?14:12):y>0?(x<0?16:x>0?17:15):x<0?10:11);}
            }
            return IntPtr.Zero;
        }
        async Task Start(){
            var settings=new CoreWebView2EnvironmentOptions();
            if(verify!=null)settings.AdditionalBrowserArguments="--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows";
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(home,"WebView"),settings);
            await view.EnsureCoreWebView2Async(env);
            web=view.CoreWebView2;
            web.Settings.AreDefaultContextMenusEnabled=false;
            web.Settings.AreDevToolsEnabled=verify!=null;
            web.Settings.IsZoomControlEnabled=false;
            web.Settings.AreHostObjectsAllowed=false;
            web.Settings.IsPasswordAutosaveEnabled=false;
            web.Settings.IsGeneralAutofillEnabled=false;
            web.SetVirtualHostNameToFolderMapping("ada.local",Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ui"),CoreWebView2HostResourceAccessKind.DenyCors);
            web.NavigationStarting+=(s,e)=>{if(e.Uri!=Site)e.Cancel=true;};
            web.NewWindowRequested+=(s,e)=>e.Handled=true;
            web.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
            if(verify!=null){
                await web.AddScriptToExecuteOnDocumentCreatedAsync("window.addEventListener('error',e=>window.chrome.webview.postMessage({action:'diagnose',text:e.message+' '+e.filename+' '+e.lineno}));");
                web.ProcessFailed+=(s,e)=>File.AppendAllText(Path.Combine(verify,"log.txt"),e.ProcessFailedKind+" "+e.Reason+"\n");
            }
            web.NavigationCompleted+=(s,e)=>{if(!e.IsSuccess)Fatal(new Exception("Ada arayüzü açılamadı. "+e.WebErrorStatus));};
            web.WebMessageReceived+=async (s,e)=>{
                if(verify!=null)File.AppendAllText(Path.Combine(verify,"log.txt"),e.Source+" "+Get(GeminiLive.Decode(e.WebMessageAsJson),"action")+"\n");
                if(e.Source!=Site||closing.IsCancellationRequested)return;
                var payload=e.WebMessageAsJson;
                await Task.Yield();
                if(closing.IsCancellationRequested)return;
                string id=null;
                try{
                    var d=GeminiLive.Decode(payload);id=Get(d,"id");
                    object value=await Message(Get(d,"action"),d);
                    if(!String.IsNullOrEmpty(id))Send(new{type="reply",id,value});
                }catch(OperationCanceledException){if(!String.IsNullOrEmpty(id))Send(new{type="reply",id,error="İptal edildi."});}
                catch(Exception ex){
                    if(!String.IsNullOrEmpty(id))Send(new{type="reply",id,error=ex.Message});
                    else State("error",ex.Message);
                }
            };
            web.Navigate(Site);
            if(verify!=null){
                await Task.Delay(1500);
                if(!ready)File.AppendAllText(Path.Combine(verify,"log.txt"),await web.ExecuteScriptAsync("document.body?.innerText.slice(0,200)+' '+typeof window.adaTest+' '+location.href"));
            }
            await Task.Delay(14000);
            if(!ready&&!closing.IsCancellationRequested)Fatal(new Exception("WebView2 arayüzü başlatılamadı."));
        }
        void Fatal(Exception e){
            if(closing.IsCancellationRequested)return;
            if(verify!=null)File.WriteAllText(Path.Combine(verify,"failure.txt"),e.ToString());
            else MessageBox.Show(e.Message,"Ada",MessageBoxButton.OK,MessageBoxImage.Error);
            forceExit=true;Application.Current.Shutdown(1);
        }
        void Send(object data){
            if(!ready||closing.IsCancellationRequested)return;
            if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action(()=>Send(data)));return;}
            web.PostWebMessageAsJson(GeminiLive.Json(data));
        }
        void State(string state,string text,string token=""){Send(new{type="state",state,text,token});}
        void Inputs(){Send(new{type="inputs",mic,singleWindow=source?.Window!=null,automatic,share=source?.Label??"",file=Path.GetFileName(file),wake});}
        void Records(){Send(new{type="records",items=db.Items()});}
        object Prefs(){return new{profile,provider,model,reduce=reduced,pin,tts,wake,registered,extra=Extras()};}
        static string Get(Dict d,string key){return GeminiLive.Str(d,key)??"";}
        static bool Yes(Dict d,string key){return d.ContainsKey(key)&&true.Equals(d[key]);}
        void Quit(){
            if(quitting)return;
            quitting=true;Stop(false);Send(new{type="shutdown"});
            Dispatcher.InvokeAsync(async ()=>{await Task.Delay(800);if(!closing.IsCancellationRequested){forceExit=true;Close();}});
        }
        Point MiniSpot(){
            if(lastMini.HasValue)return lastMini.Value;
            // Measure before restoring a maximized window. WPF positions use logical pixels.
            var screen=PointToScreen(new Point(ActualWidth*.5,ActualHeight*.4));
            var center=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(screen);
            return new Point(center.X-80,center.Y-80);
        }
        object MiniTarget(){
            if(mini||pending!=null||permissionWait!=null)return null;
            var spot=MiniSpot();
            var device=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
            var center=PointFromScreen(device.Transform(new Point(spot.X+80,spot.Y+80)));
            return new{x=center.X,y=center.Y};
        }
        void SetMini(bool small){
            if(mini==small)return;
            Point origin=new Point();
            if(small){
                var spot=MiniSpot();
                wasMax=WindowState==WindowState.Maximized;WindowState=WindowState.Normal;
                normal=new Rect(Left,Top,Width,Height);MinWidth=1;MinHeight=1;
                Width=160;Height=160;Left=spot.X;Top=spot.Y;Topmost=pin;
            }else{
                origin=PointToScreen(new Point(ActualWidth/2,ActualHeight/2));
                lastMini=new Point(Left,Top);Topmost=false;
                Left=normal.X;Top=normal.Y;Width=normal.Width;Height=normal.Height;MinWidth=680;MinHeight=490;
                if(wasMax)WindowState=WindowState.Maximized;
                origin=PointFromScreen(origin);
            }
            mini=small;Send(new{type="mini",value=mini,x=origin.X,y=origin.Y});
        }
        void WindowAction(string op){
            switch(op){
                case "close":Quit();break;
                case "min":WindowState=WindowState.Minimized;break;
                case "max":if(!mini)WindowState=WindowState==WindowState.Normal?WindowState.Maximized:WindowState.Normal;break;
                case "mini":if(pending==null&&permissionWait==null)SetMini(true);break;
                case "restore":SetMini(false);break;
            }
        }
        async Task<object> Message(string action,Dict d){
            if(quitting&&action!="exit")return null;
            if(permissionWait!=null&&action!="micDecision"&&action!="stop"&&action!="window"&&
                action!="drag"&&action!="diagnose"&&action!="sharePause"&&action!="shareCancel")return null;
            var text=Get(d,"text");var p=Get(d,"provider");var key=Get(d,"key").Trim();
            switch(action){
                case "diagnose":if(verify!=null)File.AppendAllText(Path.Combine(verify,"log.txt"),text+"\n");break;
                case "ready":
                    ready=true;Send(new{type="init",prefs=Prefs(),records=db.Items()});Inputs();
                    if(verify!=null)_=Verify();
                    break;
                case "exit":if(quitting){forceExit=true;Close();}break;
                case "miniTarget":return MiniTarget();
                case "window":WindowAction(Get(d,"op"));return mini;
                case "drag":
                    if(verify==null&&System.Windows.Input.Mouse.LeftButton==System.Windows.Input.MouseButtonState.Pressed){
                        ReleaseCapture();SendMessage(handle,0xA1,new IntPtr(2),IntPtr.Zero);
                    }break;
                case "stop":Stop(true);break;
                case "micDecision":
                    if(permissionWait!=null&&Get(d,"token")==permissionToken)
                        permissionWait.TrySetResult(Yes(d,"allow")?(Yes(d,"remember")?"remember":"once"):"deny");
                    break;
                case "resetMicPermissions":db.ResetMicPermissions();break;
                case "decision":if(pending!=null&&Get(d,"token")==approval)pending.TrySetResult(Yes(d,"allow"));break;
                case "extra":ChangeExtra(Get(d,"name"),Get(d,"value"));break;
                case "voicePreview":await PreviewVoice();break;
                case "guide":return Available();
                case "importDb":
                    if(verify!=null||current!=null||mic||pending!=null)throw new InvalidOperationException("Önce açık işlemi durdur.");
                    var picker=new Microsoft.Win32.OpenFileDialog{Title="Eski Ada kayıtlarını seç",Filter="Ada kayıtları|*.sqlite;*.bak"};
                    if(picker.ShowDialog(this)!=true)return null;
                    if(String.Equals(Path.GetFullPath(picker.FileName),Path.Combine(home,"ada.sqlite"),StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Başka bir Ada kayıt dosyası seç.");
                    using(var importing=new CancellationTokenSource()){
                        current=importing;
                        try{
                            await Confirm("Seçilen dosyadaki sohbet, geçmiş, görev ve notlar profiline eklensin mi?\n"+picker.FileName,importing.Token);
                            includeContext=false;
                            var count=db.Import(picker.FileName);
                            Records();State("success",count+" yeni kayıt eklendi.");return count;
                        }finally{if(current==importing)current=null;}
                    }
                case "command":
                    LocalCore.SensitiveText.Check(text);
                    if(voice!=null&&pending==null)await voice.Type(text,current.Token);
                    else if(current==null)await Command(text);
                    break;
                case "microphone":if(current!=null||mic||wake)Stop(true);else await Listen(false);break;
                case "wake":
                    if(Yes(d,"enabled")){
                        if(current!=null)throw new InvalidOperationException("Önce açık oturumu durdur.");
                        return await EnableWake();
                    }else Stop(true);
                    break;
                case "programs":return (await Catalog(Yes(d,"refresh"))).Select(p=>p.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                case "previewControl":return await PreviewControl(text);
                case "automatic":
                    if(pending!=null||current!=null&&voice==null)throw new InvalidOperationException("Önce işlemi tamamla veya durdur.");
                    bool enable=Yes(d,"enabled");
                    db.Pref("automatic",enable?"true":"false");automatic=enable;Inputs();return automatic;
                case "shareList":return ListSources();
                case "shareIcon":return await SourceIcon(Get(d,"selection"));
                case "sharePreview":return await PreviewSource(Get(d,"selection"));
                case "sharePause":CancelPreviews();break;
                case "shareSelect":SelectSource(Get(d,"selection"));break;
                case "shareCancel":ClearChoices();break;
                case "shareStop":if(source!=null)Stop(true);break;
                case "attach":if(current==null){file=SelectText();Inputs();}break;
                case "detach":file="";Inputs();break;
                case "task":case "memory":
                    LocalCore.SensitiveText.Check(text);
                    if(text.Length>0&&text.Length<=5000)db.Add(action,action=="task"?"Görev":"Hafıza",text);
                    Records();break;
                case "remove":db.Remove(Get(d,"kind"),Get(d,"record"));Records();break;
                case "pref":
                    string name=Get(d,"name"),val=Get(d,"value");
                    switch(name){
                        case "reduce":reduced=val=="true";break;
                        case "profile":LocalCore.SensitiveText.Check(val);profile=val;break;
                        case "pin":pin=val=="true";if(mini)Topmost=pin;break;
                        case "tts":tts=val=="true";break;
                        default:return null;
                    }
                    db.Pref(name,val);break;
                case "models":
                    if(!Providers.Local(p)&&key.Length==0)key=Keys.Read(p);
                    return await Providers.Models(p,key,closing.Token);
                case "forget":
                    if(p!="local"){Stop(true);Keys.Forget(p);}break;
                case "saveProvider":
                    if(!Providers.Names.Contains(p))throw new InvalidOperationException("Bilinmeyen sağlayıcı.");
                    string next=Get(d,"model").Trim();
                    if(p!="local" && next.Length==0){
                        var choices=await Providers.Models(p,!Providers.Local(p)&&key.Length==0?Keys.Read(p):key,closing.Token);
                        next=choices.FirstOrDefault(n=>n.Contains("flash")&&!n.Contains("image")&&!n.Contains("audio")&&!n.Contains("lite"))??choices.FirstOrDefault();
                        if(String.IsNullOrEmpty(next))throw new InvalidOperationException("Model bulunamadı. Model adını el ile yaz.");
                    }
                    if(!Providers.Local(p)){
                        if(key.Length==0 && Keys.Read(p).Length==0)throw new InvalidOperationException("Bir API anahtarı gerekli.");
                        if(key.Length>0)Keys.Save(p,key);
                    }
                    Stop(true);provider=p;model=next;db.Pref("model:"+provider,model);db.Pref("provider",provider);return Prefs();
                case "getkey":Process.Start(new ProcessStartInfo("https://aistudio.google.com/apikey"){UseShellExecute=true});break;
            }
            return null;
        }
    }
}
