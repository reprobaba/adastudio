using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AdaStudio {
    internal sealed partial class App {
        Task<ProgramEntry[]> Catalog(bool refresh=false){
            if(verify==null)return Programs.List(refresh);
            return Task.FromResult(new[]{"Not Defteri","Paint","Hesap Makinesi","Dosya Gezgini","Google Chrome","Discord","Spotify","Microsoft Edge"}
                .Select(n=>new ProgramEntry(n,"sample-"+n)).ToArray());
        }
        async Task<string> OpenProgram(Intent plan,CancellationToken ct){
            var candidate=Programs.Find(await Catalog(),plan.Value);
            ct.ThrowIfCancellationRequested();
            if(!automatic||!AutomationPolicy.Launch(candidate,plan))
                await Confirm(candidate.Name+" açılsın mı?",ct);
            ct.ThrowIfCancellationRequested();
            if(verify!=null)throw new InvalidOperationException("Denemede uygulama başlatılamaz.");
            candidate.Open();
            return candidate.Name+" için açma isteği gönderildi.";
        }
        static string WindowAlias(string name){
            var key=Programs.Alias(name);
            switch(key){
                case "not defteri":return "notepad";
                case "hesap makinesi":return "calculatorapp";
                case "paint":return "mspaint";
                case "dosya gezgini":return "explorer";
                case "google chrome":return "chrome";
                case "microsoft edge":return "msedge";
                case "visual studio code":return "code";
                default:return name;
            }
        }
        Target TargetFor(Intent action,LiveSource shared){
            var name=action.Kind=="window"?action.Value:action.Destination;
            if(name.Length>0){
                var all=verify==null?Desktop.Windows():samples.Select(s=>s.Source.Window).ToList();
                string key=WindowAlias(name);
                if(!all.Any(t=>Programs.Score(key,t.App)>0||Programs.Score(key,t.Title)>0))key=name;
                return Desktop.MatchWindow(all,key);
            }
            if(shared==null)throw new InvalidOperationException("Önce ekran paylaşımından bir pencere seç.");
            if(shared.Window!=null)return shared.Window;
            if(verify!=null)throw new InvalidOperationException("Denemede tek pencere seç.");
            return Desktop.OnMonitor(shared);
        }
        async Task<string> Control(Intent action,CancellationToken ct){
            var shared=source;
            if(action.Kind=="repeat_scroll")
                action=shared?.LastScroll??throw new InvalidOperationException("Önce bir kaydırma komutu ver.");
            var t=TargetFor(action,shared);
            Desktop.Check(t);
            bool quick=automatic&&AutomationPolicy.Within(t,shared,action)&&AutomationPolicy.Navigation(action,t.App);
            var title=action.Kind=="window"?Intent.WindowNames[action.Operation]:action.Describe();
            if(!quick)await Confirm(title+" · "+t.App+" · Onaylıyor musun?\n"+t.Title,ct);
            else State("executing",title+" · "+t.App);
            ct.ThrowIfCancellationRequested();
            if(shared!=source)throw new InvalidOperationException("Paylaşım değişti. Yeniden dene.");
            if(verify!=null){
                if(!quick)throw new InvalidOperationException("Denemede gerçek girdi gönderilemez.");
                checkedSteps.Add(action.Describe());return "Deneme · "+title;
            }
            Desktop.Check(t);
            if(action.Kind=="window"&&action.Operation=="close"){
                using(var process=Process.GetProcessById(t.Pid)){
                    if(process.MainWindowHandle!=t.Handle||!process.CloseMainWindow())
                        throw new InvalidOperationException("Ana pencereyi doğrulayamadım. Pencere kapatılmadı.");
                }
                return "Kapatma isteği gönderildi.";
            }
            if(action.Kind!="window"||action.Operation=="focus"){
                Desktop.ActivateTarget(t,ct);
                await Task.Delay(180,ct);
            }
            if(action.Kind=="window"){
                await Task.Run(()=>Desktop.ChangeWindow(t,action.Operation,ct),ct);
                return "Pencere işlemi uygulandı · "+title;
            }
            await Task.Run(()=>Desktop.Navigate(t,action,ct),ct);
            if(action.Kind=="scroll"&&action.Destination.Length==0&&shared!=null&&shared==source)shared.LastScroll=action;
            return "Uygulandı · "+title;
        }
        async Task<string> MouseAction(Intent action,Frame frame,CancellationToken ct){
            var shared=source??throw new InvalidOperationException("Önce bir ekran veya pencere seç.");
            if(frame==null&&action.X==-1){
                if(verify!=null)throw new InvalidOperationException("Denemede ekran yakalanamaz.");
                frame=await Task.Run(shared.Capture,ct);
                var px=Desktop.CursorPixel(shared,frame);
                action.X=px.X;action.Y=px.Y;
            }
            if(frame==null)throw new InvalidOperationException("Güncel ekran görüntüsü gerekli.");
            ct.ThrowIfCancellationRequested();
            if(verify!=null&&shared.Window==null)throw new InvalidOperationException("Denemede tek pencere seç.");
            var target=Desktop.PointTarget(shared,frame,action);
            if(action.Kind=="click"&&await TryAutomaticElement(shared,target,action,frame,ct))
                return "Penceredeki gezinme öğesi etkinleştirildi.";
            if(action.Kind=="drag")frame.Map(action.EndX,action.EndY,frame.Bounds);
            await ConfirmPoint(shared,frame,action,ct);
            ct.ThrowIfCancellationRequested();
            if(source!=shared||verify!=null)throw new InvalidOperationException("Fare işlemi durduruldu.");
            Desktop.ActivateTarget(target,ct);
            await Task.Delay(225,ct);
            await Task.Run(()=>Desktop.Gesture(shared,target,frame,action,ct),ct);
            return "Uygulandı · "+action.Describe();
        }
        async Task<string[]> PreviewControl(string text){
            if(String.IsNullOrWhiteSpace(text)||text.Length>1000)throw new InvalidOperationException("Komut uzunluğu uygun değil.");
            var plans=Intent.Sequence(text)??new List<Intent>{Intent.Local(text)};
            if(plans.Any(x=>x==null))throw new InvalidOperationException("Bu komutu yerel olarak çözemedim. Örneklerden birini dene.");
            foreach(var plan in plans){
                if(plan.Kind=="app_open")plan.Value=Programs.Find(await Catalog(),plan.Value).Name;
            }
            return plans.Select(x=>x.Describe()).ToArray();
        }
    }
}
