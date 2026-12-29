using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace AdaStudio {
    internal static partial class Desktop {
        static bool NativeElement(AutomationElement element,Target t){
            var root=AutomationElement.FromHandle(t.Handle);
            var node=element;
            for(int depth=0;node!=null&&depth<24;depth++){
                if(Automation.Compare(node,root))return true;
                if(node.Current.ControlType==ControlType.Document||node.Current.IsPassword)return false;
                node=TreeWalker.ControlViewWalker.GetParent(node);
            }
            return false;
        }
        // Resolve the OS element and invoke that exact object. Never auto-send a raw click.
        internal static bool TryNavigation(Target target,Intent plan,LiveSource shared,Frame frame,CancellationToken ct){
            bool dispatching=false;
            try{
                Check(target);
                if(!AutomationPolicy.Browser(target.App)&&Intent.Simple(target.App)!="explorer")return false;
                AutomationElement el;
                if(plan.Kind=="click"){
                    if(frame==null||GetForegroundWindow()!=target.Handle)return false;
                    var b=shared.Window==null?shared.ScreenBounds():Bounds(target);
                    var p=frame.Map(plan.X,plan.Y,b);
                    if(GetAncestor(WindowFromPoint(p),2)!=target.Handle)return false;
                    var fresh=shared.Capture();
                    if(fresh.Bounds!=b||!Similar(frame,fresh,plan.X,plan.Y))return false;
                    el=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
                }else if(plan.Kind=="press"){
                    var matches=Elements(target).Where(e=>Intent.Simple(e.Current.Name)==Intent.Simple(plan.Value)).Take(2).ToArray();
                    if(matches.Length!=1)return false;
                    el=matches[0];
                }else return false;
                if(el==null||!el.Current.IsEnabled||el.Current.IsOffscreen||!NativeElement(el,target))return false;
                var role=el.Current.ControlType;
                var name=el.Current.Name;
                object pattern;
                Action invoke;
                if(role==ControlType.TabItem&&el.TryGetCurrentPattern(SelectionItemPattern.Pattern,out pattern))
                    invoke=((SelectionItemPattern)pattern).Select;
                else if(role==ControlType.Edit&&AutomationPolicy.SearchBox(name))
                    invoke=el.SetFocus;
                else if(role==ControlType.Button&&AutomationPolicy.NavigationLabel(name)&&
                        el.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))invoke=((InvokePattern)pattern).Invoke;
                else return false;
                if(el.Current.Name!=name||el.Current.ControlType!=role||el.Current.IsPassword||el.Current.IsOffscreen)return false;
                Check(target);ct.ThrowIfCancellationRequested();
                dispatching=true;invoke();return true;
            }catch(Exception ex)when(!dispatching&&!(ex is OperationCanceledException)){return false;}
        }
        internal static bool SearchIdentity(ControlType role,string name,string hint,string id){
            if(role!=ControlType.Edit&&role!=ControlType.ComboBox)return false;
            if(AutomationPolicy.SearchBox(name))return true;
            return String.IsNullOrWhiteSpace(name)&&(AutomationPolicy.SearchBox(hint)||
                new[]{"search_query","search","search-input"}.Contains(Intent.Simple(id)));
        }
        static bool SearchCandidate(AutomationElement el){
            if(el==null)return false;
            var state=el.Current;
            return !state.IsPassword&&!state.IsOffscreen&&state.IsEnabled&&
                SearchIdentity(state.ControlType,state.Name,state.HelpText,state.AutomationId);
        }
        // Only an identified, empty field inside the selected page. No clipboard or Enter.
        static bool TryYouTubeField(Target target,string text,CancellationToken ct,ref bool dispatched,bool explicitField=false){
            if(GetForegroundWindow()!=target.Handle)return false;
            var title=new System.Text.StringBuilder(512);
            if(GetWindowText(target.Handle,title,title.Capacity)==0||!Intent.Simple(title.ToString()).Contains("youtube"))return false;
            var field=AutomationElement.FocusedElement;
            if(explicitField&&(!SearchCandidate(field)||NativeElement(field,target))){
                var candidates=Elements(target).Where(e=>SearchCandidate(e)&&!NativeElement(e,target)).Take(2).ToList();
                if(candidates.Count!=1)return false;
                field=candidates[0];
            }
            if(!SearchCandidate(field)||!field.TryGetCurrentPattern(ValuePattern.Pattern,out object value))return false;
            var edit=(ValuePattern)value;
            if(edit.Current.IsReadOnly||edit.Current.Value!="")return false;
            var ancestor=field;
            bool document=false;
            var root=AutomationElement.FromHandle(target.Handle);
            for(int depth=0;ancestor!=null&&depth<48;depth++){
                if(Automation.Compare(root,ancestor)){
                    if(!document)return false;
                    if(explicitField&&!field.Current.HasKeyboardFocus){
                        Check(target);Ready(target,ct);
                        field.SetFocus();
                        for(int i=0;i<8&&!field.Current.HasKeyboardFocus;i++){ct.ThrowIfCancellationRequested();Thread.Sleep(25);}
                    }
                    if(!field.Current.HasKeyboardFocus||!SearchCandidate(field)||edit.Current.Value!=""||
                       !Automation.Compare(field,AutomationElement.FocusedElement))return false;
                    Check(target);Ready(target,ct);
                    dispatched=true;edit.SetValue(text);
                    for(int i=0;i<10&&edit.Current.Value!=text;i++){ct.ThrowIfCancellationRequested();Thread.Sleep(25);}
                    if(edit.Current.Value!=text)throw new InvalidOperationException("YouTube arama alanına yazıldığını doğrulayamadım.");
                    return true;
                }
                if(ancestor.Current.ControlType==ControlType.Document)document=true;
                ancestor=TreeWalker.ControlViewWalker.GetParent(ancestor);
            }
            return false;
        }
        internal static bool FillSearch(Target target,string text,CancellationToken ct){
            bool dispatched=false;
            return TryYouTubeField(target,text,ct,ref dispatched,true);
        }
        internal static bool TryDraft(Target target,Intent plan,CancellationToken ct,bool fieldOnly){
            string app=Intent.Simple(target.App);
            bool notepad=app=="notepad"||app=="not defteri";
            if(!notepad&&!AutomationPolicy.Browser(app)&&app!="explorer")return false;
            if(!AutomationPolicy.Plain(plan.Value)||(!plan.Direct&&!plan.Request.Contains(plan.Value)))return false;
            bool dispatched=false;
            try{
                if(AutomationPolicy.Browser(app)&&TryYouTubeField(target,plan.Value,ct,ref dispatched))return true;
                if(fieldOnly)return false;
                var fields=Elements(target).Where(e=>e.Current.ControlType==ControlType.Edit&&e.Current.IsEnabled&&!e.Current.IsPassword)
                    .Where(e=>notepad||AutomationPolicy.SearchBox(e.Current.Name)).Take(2).ToList();
                if(fields.Count!=1)return false;
                var field=fields[0];
                if(!NativeElement(field,target)||!field.TryGetCurrentPattern(ValuePattern.Pattern,out object value))return false;
                var edit=(ValuePattern)value;
                if(edit.Current.IsReadOnly||edit.Current.Value!=""||field.Current.IsPassword||field.Current.IsOffscreen)return false;
                Check(target);ct.ThrowIfCancellationRequested();
                dispatched=true;edit.SetValue(plan.Value);return true;
            }catch(Exception ex)when(!dispatched&&!(ex is OperationCanceledException)){return false;}
        }
    }
    internal sealed partial class App {
        async Task<string> FillYouTube(Intent plan,CancellationToken ct){
            var selected=source;
            if(selected==null)throw new InvalidOperationException("Sadece yazmam için YouTube penceresini paylaş. Arama yapmak için “YouTube’da … ara” diyebilirsin.");
            var target=selected.Window??Desktop.OnMonitor(selected);
            if(!AutomationPolicy.Browser(target.App))throw new InvalidOperationException("YouTube’un açık olduğu tarayıcı penceresini seç.");
            if(!automatic||!AutomationPolicy.Plain(plan.Value))await Confirm("YouTube arama kutusuna yazılsın mı?\n"+plan.Value,ct);
            ct.ThrowIfCancellationRequested();
            if(source!=selected||verify!=null)throw new InvalidOperationException("Yazma durduruldu.");
            Desktop.ActivateTarget(target,ct);
            await Task.Delay(200,ct);
            using(var limit=CancellationTokenSource.CreateLinkedTokenSource(ct)){
                limit.CancelAfter(4000);
                if(!await Task.Run(()=>Desktop.FillSearch(target,plan.Value,limit.Token),ct))
                    throw new InvalidOperationException("YouTube’daki boş arama kutusunu seçip yeniden dene. Doğrudan aramak için “YouTube’da … ara” de.");
            }
            return "YouTube arama kutusuna yazdım. Aramayı başlatmadım.";
        }
        async Task<bool> TryAutomaticElement(LiveSource selected,Target target,Intent plan,Frame frame,CancellationToken ct){
            if(!automatic||verify!=null||source!=selected||target==null)return false;
            using(var limit=CancellationTokenSource.CreateLinkedTokenSource(ct)){
                limit.CancelAfter(3500);
                var token=limit.Token;
                var task=Task.Run(()=>plan.Kind=="write"||plan.Kind=="append"
                    ?Desktop.TryDraft(target,plan,token,selected.Window==null):Desktop.TryNavigation(target,plan,selected,frame,token),token);
                if(await Task.WhenAny(task,Task.Delay(4100,ct))!=task){
                    ct.ThrowIfCancellationRequested();
                    throw new InvalidOperationException("Pencere yanıt vermedi. İşlemi tekrarlamadan önce hedefi kontrol et.");
                }
                ct.ThrowIfCancellationRequested();
                if(task.IsCanceled)return false;
                return await task;
            }
        }
    }
}
