using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace AdaStudio {
    internal static partial class Desktop {
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int show);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint n,NativeInput[] inputs,int size);

        [StructLayout(LayoutKind.Sequential)] internal struct Mouse {
            public int x,y,data; public uint flags,time; public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Key {
            public ushort vk,scan;public uint flags,time;public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Explicit)] internal struct Payload {
            [FieldOffset(0)]public Mouse mouse;
            [FieldOffset(0)]public Key key;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct NativeInput {public uint type;public Payload data;}
        static readonly Dictionary<string,ushort[]> Chords=MakeKeys();
        static Dictionary<string,ushort[]> MakeKeys(){
            var keys=new Dictionary<string,ushort[]>{
                {"Tab",new ushort[]{9}},{"Shift+Tab",new ushort[]{16,9}},{"Enter",new ushort[]{13}},{"Escape",new ushort[]{27}},
                {"Space",new ushort[]{32}},{"Home",new ushort[]{36}},{"End",new ushort[]{35}},
                {"PageUp",new ushort[]{33}},{"PageDown",new ushort[]{34}},{"F5",new ushort[]{116}},{"F11",new ushort[]{122}},
                {"Left",new ushort[]{37}},{"Right",new ushort[]{39}},{"Up",new ushort[]{38}},{"Down",new ushort[]{40}},
                {"Alt+Left",new ushort[]{18,37}},{"Alt+Right",new ushort[]{18,39}},
                {"Ctrl+Home",new ushort[]{17,36}},{"Ctrl+End",new ushort[]{17,35}},
                {"Ctrl+Plus",new ushort[]{17,107}},{"Ctrl+Minus",new ushort[]{17,109}},
                {"Ctrl+Tab",new ushort[]{17,9}},{"Ctrl+Shift+Tab",new ushort[]{17,16,9}},{"Ctrl+Shift+T",new ushort[]{17,16,84}}
            };
            foreach(char c in "ACVXYZFLRSTW0123456789")keys.Add("Ctrl+"+c,new ushort[]{17,c});
            return keys;
        }
        internal static string KeyName(string value){
            string k=Intent.Simple(value).Replace("kontrol","ctrl").Replace("control","ctrl").Replace("arti","plus").Replace("eksi","minus");
            k=Regex.Replace(k,@"\s*\+\s*","+").Replace(" ","+").Replace("++","+plus").Replace("+-","+minus");
            return Chords.Keys.FirstOrDefault(name=>name.Equals(k,StringComparison.OrdinalIgnoreCase))
                ??throw new InvalidOperationException("Bu kısayol desteklenmiyor. Örnekler: Ctrl+T, Ctrl+F, Ctrl+Tab, Enter.");
        }
        internal static NativeInput[] KeySequence(string name){
            var keys=Chords[KeyName(name)];
            return keys.Concat(keys.Reverse()).Select((k,i)=>new NativeInput{type=1,
                data=new Payload{key=new Key{vk=k,flags=(i>=keys.Length?2u:0u)|(k>=33&&k<=40?1u:0u)}}}).ToArray();
        }
        static NativeInput PointerEvent(uint flags,int delta=0){
            return new NativeInput{type=0,data=new Payload{mouse=new Mouse{flags=flags,data=delta}}};
        }
        internal static NativeInput Wheel(string direction,int steps){
            Intent.Scroll(direction,steps);
            return PointerEvent(direction=="up"||direction=="down"?0x0800u:0x1000u,
                (direction=="down"||direction=="left"?-120:120)*steps);
        }
        static void Input(params NativeInput[] events){
            if(SendInput((uint)events.Length,events,Marshal.SizeOf(typeof(NativeInput)))!=events.Length)
                throw new InvalidOperationException("Windows bu girdiyi uygulamaya iletemedi.");
        }
        static void Ready(Target t,CancellationToken ct){
            ct.ThrowIfCancellationRequested();
            if(GetForegroundWindow()!=t.Handle||IsIconic(t.Handle))
                throw new InvalidOperationException("Etkin pencere değişti. İşlem durduruldu.");
            foreach(int key in new[]{16,17,18,91,92})
                if(GetAsyncKeyState(key)<0)throw new InvalidOperationException("Önce basılı tuşları bırak.");
        }
        internal static void ActivateTarget(Target t,CancellationToken ct){
            ct.ThrowIfCancellationRequested();Check(t);
            if(IsHungAppWindow(t.Handle))throw new InvalidOperationException("Uygulama yanıt vermiyor.");
            if(IsIconic(t.Handle))ShowWindowAsync(t.Handle,9);
            SetForegroundWindow(t.Handle);
        }
        internal static Target MatchWindow(IEnumerable<Target> list,string name){
            var scores=list.Select(w=>new{w,rank=Math.Max(Programs.Score(name,w.Title),Programs.Score(name,w.App))})
                .Where(x=>x.rank>0).OrderByDescending(x=>x.rank).ToList();
            if(scores.Count==0)throw new InvalidOperationException("Bu ada sahip açık bir pencere bulamadım.");
            if(scores.Count>1&&scores[0].rank==scores[1].rank)
                throw new InvalidOperationException("Birden fazla pencere eşleşti. Pencerenin tam başlığını belirt veya paylaşım menüsünden seç.");
            return scores[0].w;
        }
        internal static Target OnMonitor(LiveSource source){
            var screen=source.ScreenBounds();
            var target=Windows().FirstOrDefault(w=>!IsIconic(w.Handle)&&Screen.FromHandle(w.Handle).Bounds==screen);
            return target??throw new InvalidOperationException("Seçilen ekranda bir uygulama penceresi aç.");
        }
        internal static void ChangeWindow(Target target,string operation,CancellationToken ct){
            ct.ThrowIfCancellationRequested();Check(target);
            IntPtr h=target.Handle;
            switch(operation){
                case "focus":Ready(target,ct);return;
                case "minimize":ShowWindowAsync(h,6);break;
                case "maximize":ShowWindowAsync(h,3);break;
                case "restore":ShowWindowAsync(h,9);break;
                case "left":case "right":
                    if(IsZoomed(h)||IsIconic(h)){
                        ShowWindowAsync(h,9);
                        for(int i=0;i<16&&(IsZoomed(h)||IsIconic(h));i++){ct.ThrowIfCancellationRequested();Thread.Sleep(20);}
                    }
                    var rect=Screen.FromHandle(h).WorkingArea;
                    Check(target);ct.ThrowIfCancellationRequested();
                    if(!SetWindowPos(h,IntPtr.Zero,rect.Left+(operation=="left"?0:rect.Width/2),rect.Top,
                        rect.Width/2,rect.Height,0x4004))throw new InvalidOperationException("Pencere taşınamadı.");
                    return;
                default:throw new InvalidOperationException("Bilinmeyen pencere işlemi.");
            }
            for(int i=0;i<25;i++){
                ct.ThrowIfCancellationRequested();
                if(operation=="minimize"?IsIconic(h):operation=="maximize"?IsZoomed(h):!IsIconic(h)&&!IsZoomed(h))return;
                Thread.Sleep(20);
            }
            throw new InvalidOperationException("Pencere durumunu değiştiremedim.");
        }
        internal static void Navigate(Target target,Intent plan,CancellationToken ct){
            Check(target);Ready(target,ct);
            if(plan.Kind=="shortcut"){
                var batch=KeySequence(plan.Value);
                Ready(target,ct);Input(batch);return;
            }
            if(plan.Kind!="scroll")throw new InvalidOperationException("Geçersiz gezinme komutu.");
            var bounds=Bounds(target);
            var point=new Point(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2);
            var cursor=Cursor.Position;
            if(bounds.Contains(cursor)&&GetAncestor(WindowFromPoint(cursor),2)==target.Handle)point=cursor;
            if(GetAncestor(WindowFromPoint(point),2)!=target.Handle||!SetCursorPos(point.X,point.Y))
                throw new InvalidOperationException("Kaydırma alanı başka bir pencerenin altında.");
            Ready(target,ct);
            if(Cursor.Position!=point||GetAncestor(WindowFromPoint(point),2)!=target.Handle)
                throw new InvalidOperationException("Fare hedefi değişti.");
            Input(Wheel(plan.Value,plan.Steps));
        }
        internal static Point CursorPixel(LiveSource source,Frame frame){
            var pos=Cursor.Position;
            if(!frame.Bounds.Contains(pos))throw new InvalidOperationException("İmleç paylaşılan alanın dışında.");
            return new Point((int)((pos.X-frame.Bounds.Left)*(double)frame.Width/frame.Bounds.Width),
                (int)((pos.Y-frame.Bounds.Top)*(double)frame.Height/frame.Bounds.Height));
        }
        internal static Target PointTarget(LiveSource source,Frame frame,Intent plan){
            var p=frame.Map(plan.X,plan.Y,frame.Bounds);
            if(source.Window!=null)return source.Window;
            var h=GetAncestor(WindowFromPoint(p),2);
            return Windows().FirstOrDefault(t=>t.Handle==h)
                ??throw new InvalidOperationException("Bu nokta bir uygulamaya ait değil. Ada’yı mini moda alıp tekrar dene.");
        }
        internal static void Gesture(LiveSource source,Target target,Frame frame,Intent plan,CancellationToken ct){
            Check(target);Ready(target,ct);
            var rect=source.Window==null?source.ScreenBounds():Bounds(target);
            if(source.Window==null&&frame.Bounds!=rect)throw new InvalidOperationException("Ekran düzeni değişti.");
            Point p=frame.Map(plan.X,plan.Y,rect);
            Point end=plan.Kind=="drag"?frame.Map(plan.EndX,plan.EndY,rect):p;
            var fresh=source.Capture();
            if(fresh.Bounds!=rect||!Similar(frame,fresh,plan.X,plan.Y)||
                (plan.Kind=="drag"&&!Similar(frame,fresh,plan.EndX,plan.EndY)))
                throw new InvalidOperationException("Hedefin görünümü değişti. İşlem durduruldu.");
            if(GetAncestor(WindowFromPoint(p),2)!=target.Handle||GetAncestor(WindowFromPoint(end),2)!=target.Handle)
                throw new InvalidOperationException("İki nokta da aynı görünür pencerede olmalı.");
            Ready(target,ct);
            if(GetAsyncKeyState(1)<0||GetAsyncKeyState(2)<0||!SetCursorPos(p.X,p.Y))
                throw new InvalidOperationException("Fare kullanılıyor.");
            if(GetAncestor(WindowFromPoint(p),2)!=target.Handle||Cursor.Position!=p)throw new InvalidOperationException("Hedef değişti.");
            Ready(target,ct);
            switch(plan.Kind){
                case "click":Input(PointerEvent(2),PointerEvent(4));return;
                case "right_click":Input(PointerEvent(8),PointerEvent(16));return;
                case "double_click":Input(PointerEvent(2),PointerEvent(4),PointerEvent(2),PointerEvent(4));return;
                case "drag":
                    Input(PointerEvent(2));
                    try{
                        var previous=p;
                        for(int i=1;i<=24;i++){
                            Thread.Sleep(15);
                            Ready(target,ct);
                            Point next=new Point(p.X+(end.X-p.X)*i/24,p.Y+(end.Y-p.Y)*i/24);
                            if(Cursor.Position!=previous||GetAncestor(WindowFromPoint(next),2)!=target.Handle||!SetCursorPos(next.X,next.Y))
                                throw new InvalidOperationException("İmleç veya hedef değişti. Sürükleme kesildi.");
                            previous=next;
                        }
                    }finally{Input(PointerEvent(4));}
                    return;
                default:throw new InvalidOperationException("Bilinmeyen fare işlemi.");
            }
        }
    }
}
