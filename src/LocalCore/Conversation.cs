using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Linq;

namespace AdaStudio.LocalCore;

internal sealed partial class Dialogue
{
    string recentAddress;
    DateTime addressAt;
    int thanks;
    public Personality Adapt(Personality saved,string input,DateTime now)
    {
        if(saved.Address!="auto") { recentAddress=null;return saved; }
        string q=Plain(input);
        if(now<addressAt||now-addressAt>TimeSpan.FromMinutes(3))recentAddress=null;
        if(Regex.IsMatch(q,@"\b(?:siz|sizden|size|misiniz|musunuz|nasilsiniz|eder misiniz|yapabilirsiniz|yapabiliyorsunuz|edebilir misiniz)\b")){
            recentAddress="siz";addressAt=now;
        }
        else if(Regex.IsMatch(q,@"\b(?:sen|senden|sana|misin|musun|selam|naber|nasilsin|yapabilirsin|yapabiliyorsun)\b")){
            recentAddress="sen";addressAt=now;
        }
        bool sensitive=Regex.IsMatch(q,@"\b(?:parola|sifre|odeme|guvenlik|tehlike|kayip|kaybettim|hastalik|acil|uzgunum)\b");
        string address=sensitive||saved.Tone is "formal" or "serious"?"siz":recentAddress??"sen";
        return saved with{Address=address,Tone=sensitive?"serious":saved.Tone};
    }
    static readonly string[] Small=["sifir","bir","iki","uc","dort","bes","alti","yedi","sekiz","dokuz"];
    static readonly string[] Tens=["","on","yirmi","otuz","kirk","elli","altmis","yetmis","seksen","doksan"];
    internal static string Numbers(string s)
    {
        if(s.Length>160)return s;
        return Regex.Replace(s,@"\b(?:(on|yirmi|otuz|kirk|elli|altmis|yetmis|seksen|doksan)(?: (bir|iki|uc|dort|bes|alti|yedi|sekiz|dokuz))?|(sifir|bir|iki|uc|dort|bes|alti|yedi|sekiz|dokuz))\b",m=>{
            int number=m.Groups[1].Success?10*Array.IndexOf(Tens,m.Groups[1].Value)+Math.Max(0,Array.IndexOf(Small,m.Groups[2].Value)):Array.IndexOf(Small,m.Groups[3].Value);
            return number.ToString(CultureInfo.InvariantCulture);
        });
    }
    string Calculation(decimal value,DateTime now,bool brief)
    {
        if(Math.Abs(value)<1_000_000_000_000m){Topic("math",now);subtotal=value;}
        return (brief?"":"Sonuç ")+value.ToString("0.########",Local.Turkish)+".";
    }
    string ExtraAnswer(string raw,DateTime now,bool brief,decimal? previous)
    {
        if(raw.Length>180)return null;
        string q=Numbers(raw).Replace("yarim saat ","30 dakika ");
        var delta=Regex.Match(q,@"^([0-9]{1,3}) (gun|hafta|saat|dakika) (sonra|once)(?:si)?(?: (?:hangi gun|ayin kaci|tarih ne|saat kac|ne zaman)(?: olur| olacak| olacakti| idi)?)?$");
        if(delta.Success){
            int amount=int.Parse(delta.Groups[1].Value)*(delta.Groups[3].Value=="once"?-1:1);
            string unit=delta.Groups[2].Value;
            if(unit is "gun" or "hafta"){
                Topic("date",now);
                return now.AddDays(unit=="gun"?amount:amount*7).ToString("d MMMM yyyy dddd",Local.Turkish);
            }
            var at=now.AddMinutes(unit=="saat"?amount*60:amount);
            return at.ToString(at.Date==now.Date?"HH:mm":"d MMMM dddd, HH:mm",Local.Turkish)+".";
        }
        var adjustment=Regex.Match(q,@"^(?:(?:bunu|sonucu|bu sayiyi) )?(?:yuzde |%)([0-9]{1,3}(?:[.,][0-9]{1,2})?) (artir|arttir|azalt|dusur)$");
        if(adjustment.Success){
            if(!previous.HasValue)return "Hangi sayıyı değiştirelim?";
            var deltaPercent=decimal.Parse(adjustment.Groups[1].Value.Replace(',','.'),CultureInfo.InvariantCulture);
            var direction=adjustment.Groups[2].Value is "azalt" or "dusur"?-1:1;
            return Calculation(previous.Value*(1+direction*deltaPercent/100m),now,brief);
        }
        var percent=Regex.Match(q,@"^(?:([0-9]{1,10}(?:[.,][0-9]{1,4})?)(?:nin|nun|in|un)?|bunun|sonucun|onun) (?:yuzde |%)([0-9]{1,4}(?:[.,][0-9]{1,2})?)(?:si|su|i|u)?(?: kac(?: eder)?| ne kadar| nedir)?$");
        if(!percent.Success)return null;
        decimal Read(int index)=>decimal.Parse(percent.Groups[index].Value.Replace(',','.'),CultureInfo.InvariantCulture);
        decimal? basis=percent.Groups[1].Success?Read(1):previous;
        if(!basis.HasValue)return "Hangi sayının yüzdesini hesaplayayım?";
        return Calculation(basis.Value*Read(2)/100m,now,brief);
    }
}
