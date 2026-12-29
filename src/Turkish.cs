using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace AdaStudio {
    // Native Vosk API. The model and its files ship beside the executable.
    internal sealed class Turkish : IDisposable {
        const string Lib="libvosk.dll";
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern void vosk_set_log_level(int value);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vosk_model_new(byte[] path);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern void vosk_model_free(IntPtr model);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_new(IntPtr model,float sampleRate);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_new_grm(IntPtr model,float sampleRate,byte[] grammar);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern void vosk_recognizer_free(IntPtr recognizer);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int vosk_recognizer_accept_waveform(IntPtr recognizer,byte[] data,int len);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_result(IntPtr recognizer);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_partial_result(IntPtr recognizer);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr vosk_recognizer_final_result(IntPtr recognizer);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern void vosk_recognizer_reset(IntPtr recognizer);
        IntPtr model,recognizer,commands;
        static readonly string[] Phrases={
            "hey ada","ada","ada not defterini aç","not defterini aç","not defterini kapat",
            "hesap makinesini aç","hesap makinesini kapat","ekranı oku","dosya oku","dosyayı kopyala","klasörü listele","merhaba","[unk]"
        };
        string candidate="";
        public Turkish(int hz=16000){
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"vosk-model-small-tr-0.3");
            if(!File.Exists(Path.Combine(path,"final.mdl")))throw new InvalidOperationException("Türkçe ses modeli eksik. Kurulum paketini yeniden aç.");
            vosk_set_log_level(-1);
            model=vosk_model_new(Encoding.UTF8.GetBytes(path+"\0"));
            if(model==IntPtr.Zero)throw new InvalidOperationException("Türkçe konuşma modeli yüklenemedi.");
            recognizer=vosk_recognizer_new(model,hz);
            if(recognizer==IntPtr.Zero){Dispose();throw new InvalidOperationException("Konuşma tanıma başlatılamadı.");}
            commands=vosk_recognizer_new_grm(model,hz,Encoding.UTF8.GetBytes(GeminiLive.Json(Phrases)+"\0"));
        }
        static string Read(IntPtr ptr,string key){
            if(ptr==IntPtr.Zero)return "";
            int n=0;while(n<100000&&Marshal.ReadByte(ptr,n)!=0)n++;
            var data=new byte[n];Marshal.Copy(ptr,data,0,n);
            return GeminiLive.Str(GeminiLive.Decode(Encoding.UTF8.GetString(data)),key)??"";
        }
        public string Feed(byte[] pcm,out bool final){
            if(commands!=IntPtr.Zero){
                int status=vosk_recognizer_accept_waveform(commands,pcm,pcm.Length);
                string constrained=status==1?Read(vosk_recognizer_result(commands),"text"):Read(vosk_recognizer_partial_result(commands),"partial");
                if(constrained.Length>0)candidate=constrained;
            }
            int code=vosk_recognizer_accept_waveform(recognizer,pcm,pcm.Length);
            if(code<0)throw new InvalidOperationException("Ses verisi çözümlenemedi.");
            final=code==1;
            if(!final)return Read(vosk_recognizer_partial_result(recognizer),"partial");
            return Resolve(Read(vosk_recognizer_result(recognizer),"text"));
        }
        string Resolve(string general){
            if(commands==IntPtr.Zero)return general;
            var last=Read(vosk_recognizer_final_result(commands),"text");
            var phrase=last.Length>0?last:candidate;
            candidate="";vosk_recognizer_reset(commands);
            if(phrase=="hey ada" && general.Length>0 && general.Split(' ').Length<=3)return phrase;
            var command=Regex.Replace(phrase,@"^hey ada\s+","").Trim();
            if(Regex.IsMatch(general,@"\b(not|defterini|hesap|makinesini|ekranı|dosya|klasörü)\b") &&
                !phrase.Contains("[unk]") && Intent.Local(command)!=null && general.Split(' ').Length<=phrase.Split(' ').Length+2)return phrase;
            return general;
        }
        public void Reset(){candidate="";vosk_recognizer_reset(recognizer);if(commands!=IntPtr.Zero)vosk_recognizer_reset(commands);}
        public string Finish(){return Resolve(Read(vosk_recognizer_final_result(recognizer),"text"));}
        public void Dispose(){
            if(commands!=IntPtr.Zero){vosk_recognizer_free(commands);commands=IntPtr.Zero;}
            if(recognizer!=IntPtr.Zero){vosk_recognizer_free(recognizer);recognizer=IntPtr.Zero;}
            if(model!=IntPtr.Zero){vosk_model_free(model);model=IntPtr.Zero;}
        }
    }
}
