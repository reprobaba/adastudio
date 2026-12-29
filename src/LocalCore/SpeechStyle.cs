using System;
using System.Text.RegularExpressions;
using System.Linq;

namespace AdaStudio.LocalCore;

internal static class SpeechStyle
{
    static string Number(int x)
    {
        string[] units=["sıfır","bir","iki","üç","dört","beş","altı","yedi","sekiz","dokuz"];
        string[] tens=["","on","yirmi","otuz","kırk","elli","altmış","yetmiş","seksen","doksan"];
        if(x<10)return units[x];
        int part=x>=1000?1000:x>=100?100:10;
        string head=part==10?tens[x/10]:(x/part==1?"":units[x/part]+" ")+(part==100?"yüz":"bin");
        return head+(x%part==0?"":" "+Number(x%part));
    }
    internal static string Normalize(string s)
    {
        s=Regex.Replace(s,@"\b([01]?\d|2[0-3]):([0-5]\d)(?::([0-5]\d))?\b",match=>{
            string hour=Number(int.Parse(match.Groups[1].Value));
            int min=int.Parse(match.Groups[2].Value);
            return hour+(min==0&&!match.Groups[3].Success?"":" "+(min<10?"sıfır ":"")+Number(min))+
                (match.Groups[3].Success?" ve "+Number(int.Parse(match.Groups[3].Value))+" saniye":"");
        },RegexOptions.ECMAScript);
        s=Regex.Replace(s,@"\b([0-9]{1,2})[./]([0-9]{1,2})[./]([0-9]{4})\b",m=>
            DateTime.TryParseExact(string.Join("/",m.Groups[1].Value,m.Groups[2].Value,m.Groups[3].Value),
                "d/M/yyyy",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var day)
            ?day.ToString("d MMMM yyyy",Local.Turkish):m.Value);
        s=Regex.Replace(s,@"(?<![\d.,])(%\s*)?(-?)([0-9]{1,4})[,.]([0-9]{1,4})(?![0-9]|[.,][0-9])\b",m=>{
            string tail=m.Groups[4].Value.TrimEnd('0');
            string decimals=tail.Length==0?"":" virgül "+
                string.Concat(tail.TakeWhile(c=>c=='0').Select(_=>"sıfır "))+Number(int.Parse(tail));
            return (m.Groups[1].Success?"yüzde ":"")+(m.Groups[2].Length==1?"eksi ":"")+Number(int.Parse(m.Groups[3].Value))+decimals;
        });
        s=Regex.Replace(s,@"(?<![\w.-])-([0-9]{1,4})\b","eksi $1");
        s=Regex.Replace(s,@"\b(?:Wi-Fi|WiFi|Bluetooth|Windows|PDF|URL|JSON|HTML|CSS|SQL|GB|MB|TB|KB|GHz|MHz|RAM|CPU|GPU|SSD|USB|API|HTTPS)\b",m=>m.Value switch{
            "Wi-Fi" or "WiFi"=>"vay fay","Bluetooth"=>"blutut","Windows"=>"Vindovs",
            "PDF"=>"pe de fe","URL"=>"u re le","JSON"=>"ceysın","HTML"=>"ha te me le",
            "CSS"=>"ce se se","SQL"=>"es ku el","KB"=>"kilobayt","GHz"=>"gigahertz","MHz"=>"megahertz",

            "GB"=>"gigabayt","MB"=>"megabayt","TB"=>"terabayt","RAM"=>"ram","CPU"=>"işlemci",
            "GPU"=>"grafik işlemcisi","SSD"=>"es es de","USB"=>"u es be","API"=>"ey pi ay",_=>"güvenli bağlantı"});
        s=Regex.Replace(s,@"(?<![\d.,])(%\s*)?\b([0-9]{1,4})(?![0-9]|[,.][0-9])\b",m=>
            (m.Groups[1].Success?"yüzde ":"")+Number(int.Parse(m.Groups[2].Value)));
        s=Regex.Replace(s,@"([.!?])[\s.]*\.+","$1");
        return Regex.Replace(s.Replace(" · ",", ").Replace("“","").Replace("”",""),@"\s+"," ").Trim();
    }
    internal static string[] Parts(string text)
    {
        // A short opening sentence can play while the rest is synthesized.
        if(text.Length<145)return [text];
        var cut=Regex.Match(text,@"^.{23,140}?[.!?](?=\s)");
        if(!cut.Success||text.Length-cut.Length<35)return [text];
        return [cut.Value,text.Substring(cut.Length).TrimStart()];
    }
    internal static (int Rate,int Pitch) Tune(string message,Personality style,int rate,int pitch)
    {
        string q=Dialogue.Plain(message);
        bool serious=new[]{"hata","parola","ödeme","uyarı","silme","güvenlik","iptal","başarısız","hassas","üzgün","tehlike","kaybettim"}.Any(w=>q.Contains(Dialogue.Plain(w)));
        bool technical=Regex.IsMatch(q,@"\b(?:bellek|islemci|disk|windows|ram|sistem)\b");
        var mood=serious?"serious":technical?"formal":style.Tone=="balanced"?
            Regex.IsMatch(q,@"\b(?:kaydettim|ekledim|tamamlandi|gunaydin|tesekkurler)\b")?"bright":"balanced":style.Tone;
        var (speed,tune)=mood switch{"serious"=>(-7,-2),"formal"=>(-4,0),"warm"=>(-1,2),"bright"=>(3,3),_=>(0,0)};
        if(!serious&&!technical&&message.TrimEnd().EndsWith("?")){speed-=2;tune+=1;}
        return (Math.Max(70,Math.Min(140,rate+speed)),Math.Max(85,Math.Min(115,pitch+tune)));
    }
}
