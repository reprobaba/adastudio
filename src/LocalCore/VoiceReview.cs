using System;
using System.Linq;
using System.Text.RegularExpressions;
namespace AdaStudio.LocalCore;
internal static class VoiceReview
{
    // A recognizer can transcribe “on artı iki” as a range. Never promote
    // that second opinion to a command or an action without correction.
    static readonly string[] examples=Capabilities.For(false)
        .Where(x=>x.Id is "read" or "navigate" or "system" or "memory_list" or "task_list")
        .SelectMany(x=>x.Examples)
        .Concat(["Ekranı oku","Saat kaç","Neler yapabiliyorsun","Bugün hangi gün","Ne kadar yer kaldı","Pil durumu","Bellek durumu","Sistem bilgileri"])
        .Distinct().ToArray();

    internal static string AlternativeText(string phrase)
    {
        if (string.IsNullOrWhiteSpace(phrase) || phrase.Length>160 || VoiceReview.Declined(phrase)
            || Intent.Parse(phrase)!=null || Local.Answer(phrase,"",DateTime.Now)!=null || Capabilities.Asked(phrase))
            return null;
        var heard=Dialogue.Plain(phrase).Split(' ');
        if (heard.Length<2 || heard.Any(w=>w.Length==0 || !w.All(char.IsLetter))) return null;
        string match=null;
        foreach (var example in examples)
        {
            var words=Dialogue.Plain(example).Split(' ');
            if (heard.Length!=words.Length) continue;
            int changed=0, exact=0;
            for (int i=0;i<heard.Length;i++)
            {
                if (heard[i]==words[i]) { exact+=words[i].Length; continue; }
                if (++changed>1 || !NearWord(heard[i],words[i])) { changed=-1; break; }
            }
            if (changed!=1 || exact<4 || !VoiceReview.Offer(phrase,example)) continue;
            if (match!=null) return null; // Ambiguous suggestions are not useful.
            match=example;
        }
        return match;
    }
    static bool NearWord(string heard,string expected)
    {
        if (heard.Length<2 || expected.Length<2 || heard[0]!=expected[0]) return false;
        if (heard.Length==expected.Length)
            return heard.Length>=4 && heard.Zip(expected,(a,b)=>a!=b).Count(x=>x)==1;
        var (shorter,longer)=heard.Length<expected.Length?(heard,expected):(expected,heard);
        if (longer.Length-shorter.Length>2 || shorter[shorter.Length-1]!=longer[longer.Length-1]) return false;
        // Allow up to two inserted letters inside a word, e.g. “ağaç” for “aç”.
        int i=0;
        foreach(char c in longer)
            if (c==shorter[i] && ++i==shorter.Length) return true;
        return false;
    }
    internal static bool AmbiguousNumbers(string s)=>s!=null&&Regex.IsMatch(s,@"\d\s*[-–—−/]\s*\d");
    internal static bool Declined(string text)=>Regex.IsMatch(Dialogue.Plain(text),
        @"\b(?:vazgectim|iptal|sakin|hayir|istemiyorum|yapma|acma|kapatma|okuma|tasima|kopyalama|degistirme|silme|gosterme|calistirma|yerine|veya)\b");
    // A second pass is never authority, even if it sounds like a valid imperative.
    internal static bool Offer(string heard,string other)
    {
        if(Declined(heard)||AmbiguousNumbers(other)||string.IsNullOrWhiteSpace(other)||other.Length>160||other.Contains("->")||other.Contains(":"))return false;
        string q=Dialogue.Plain(other);
        if(q.Length<3||q==Dialogue.Plain(heard)||Regex.IsMatch(q,@"\b(?:altyazi|abone|izlediginiz|reklam)\b"))return false;
        return Intent.Parse(other)?.Kind is "read" or "system" or "navigate" or "task_list" or "memory_list" or "volume_status"
            || Local.Answer(other,"",DateTime.Today)!=null;
    }
    internal static bool Required(SpeechInput phrase,ToolCall intent,bool remote,bool dialogueQuick)
    {
        if(AmbiguousNumbers(phrase.Text)||Declined(phrase.Text)||!phrase.Final||phrase.Confidence is not (>=.65 and <=1)||phrase.Text.Contains(" -> "))return true;
        if(intent!=null)return intent.Name is not ("volume_status" or "read" or "system" or "navigate" or "task_list" or "memory_list");
        return !dialogueQuick;
    }
    internal static string ForSpeech(string text,Personality p){
        var s=Regex.Replace(text,@"\x60{3}[\s\S]*?\x60{3}"," Kod örneği ekranda. ");
        s=Regex.Replace(s,@"(?i)https?://[^\s]+","bağlantı");
        s=Regex.Replace(s,@"\[[^\]\n]{1,100}\]\(bağlantı","bağlantı");
        s=Regex.Replace(s,@"(?i)\b[A-Z]:\\[^\r\n]+","dosya yolu");
        s=Regex.Replace(s,@"\b[\p{L}0-9._%+-]+@[\p{L}0-9.-]+\.[\p{L}]{2,}\b","e-posta adresi");
        s=Regex.Replace(s,@"[*#\x60_]","").Replace(" · ",", ").Replace("\n",". ");
        s=Regex.Replace(s,@"\s+"," ").Trim();
        int limit=p.Length=="brief"?300:p.Length=="detail"?2000:900;
        if(s.Length<=limit)return s;
        int pos=s.LastIndexOfAny(['.','?','!'],limit-1);
        if(pos<limit/3)pos=s.LastIndexOf(' ',limit-1);
        return s.Substring(0,pos<0?limit:pos+1).Trim()+" Devamı ekranda.";
    }
}
