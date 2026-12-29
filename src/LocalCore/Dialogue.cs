using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace AdaStudio.LocalCore;

internal sealed partial class Dialogue
{
    string lastAnswer="";
    decimal? subtotal;
    DateTime contextAt;
    string topic="";
    public void ForgetTopic(){topic="";subtotal=null;}
    public void Topic(string name,DateTime now){ForgetTopic();topic=name;contextAt=now;}
    internal string FollowUp(string raw,DateTime now)
    {
        if(now<contextAt||now-contextAt>TimeSpan.FromMinutes(3)){ForgetTopic();return raw;}
        var q=Regex.Replace(Plain(raw),@"^(?:peki |ya |peki ya )+","");
        if(topic=="math"&&Regex.IsMatch(q,@"^(?:(?:buna|bundan|bunu|sonuca|sonucu|ustune|uzerine|bunun|bunun uzerine|sonuctan) )?(?:yuzde |%)?[\p{L}\d., ]{1,80} (?:daha )?(?:ekle|cikar|carp|bol|artir|azalt|kac|kac eder)$"))return q;
        return topic switch
        {
            "date" when q is "yarin" or "bugun" or "dun"=>q+" hangi gun",
            "date" when q is "obur gun" or "yarindan sonraki gun"=>"obur gun hangi gun",
            "system" when q is "disk" or "depolama" or "bos alan"=>"disk durumu",
            "system" when q is "bellek" or "ram" or "ram nasil" or "bellek nasil"=>"bellek durumu",
            "system" when q is "calisma suresi" or "ne zamandir acik"=>"sistem calisma suresi",
            "system" when q is "sarj" or "pil"=>"pil durumu",
            _=>raw
        };
    }
    int greetings, unknowns;
    public static string Plain(string raw)
    {
        if(string.IsNullOrWhiteSpace(raw)||raw.Length>5000)return "";
        var s=Local.Normalize(raw).Replace('ı','i').Replace('ş','s').Replace('ğ','g').Replace('ü','u').Replace('ö','o').Replace('ç','c');
        s=s.Replace("’","").Replace("'","").Replace("â","a").Replace("î","i");
        s=Regex.Replace(s,@"(?<![0-9])[,;]+\s*"," ");
        s=Regex.Replace(s,@"^(?:(?:hey ada|ada|lutfen|bana|rica etsem|simdi|su an|su anda|bir de|benim icin|acaba|mumkunse|bir zahmet|zahmet olmazsa|simdi de)\s+)+","");
        s=Regex.Replace(s,@" (?:lutfen|rica etsem|acaba|simdi|benim icin|ada)$","");
        return Regex.Replace(s,@"\s+"," ").Trim();
    }
    public static string Clarify(string raw,bool formal=false,int n=0)
    {
        var q=Plain(raw);
        if(q.Contains("ekran")||q.Contains("pencere"))return formal?"Ekrandaki yazıları mı okumamı istiyorsunuz? Kaynak seçmek için “ekranı oku” yazabilirsiniz.":"Ekrandaki yazıları mı okumamı istiyorsun? “Ekranı oku” dersen birlikte kaynak seçebiliriz.";
        if(q.Contains("dosya"))return formal?"Dosyayı okumamı mı, kopyalamamı mı istersiniz?":"Dosyayı okuyayım mı, kopyalayayım mı? İstersen metni düzeltebilirsin.";
        if(formal)return "Ne yapmak istediğinizi biraz daha anlatır mısınız?";
        return (n%3) switch{0=>"Tam anlayamadım. Ne yapmamı istiyorsun?",1=>"Biraz daha anlatır mısın? İstersen yazdığımı düzeltebilirsin.",_=>"Hangi konuda yardımcı olayım? Birkaç örnek için “yardım” yazabilirsin."};
    }
    internal static bool Planning(string q)=>q is "gunumu planlamak istiyorum" or "nereden baslasam" or "nereden baslayalim" or "bugun ne yapalim" or "bugun cok yoruldum" or "cok yoruldum" or "yorgunum" or "moralim bozuk" or "kendimi iyi hissetmiyorum";
    public string Unknown(string raw,Personality p)=>Clarify(raw,p.Address=="siz",unknowns++);
    public void Remember(string answer){if(!string.IsNullOrWhiteSpace(answer))lastAnswer=answer.Substring(0,Math.Min(answer.Length,4000));}
    public void Clear(){lastAnswer="";ForgetTopic();recentAddress=null;unknowns=greetings=thanks=0;}
    public static string Style(Personality p)=>"Türkçe yanıt ver. "+(p.Address=="siz"?"Siz diye hitap et. ":"Sen diye hitap et. ")+
        (p.Tone=="bright"?"İyi haberleri neşeyle karşıla. Ciddi konularda sakin kal. ":p.Tone=="serious"?"Kısa, ciddi ve saygılı konuş. ":p.Tone=="warm"?"Gündelik konularda samimi ol. ":p.Tone=="formal"?"Ölçülü ve profesyonel ol. ":"Gündelik konuşmada doğal ol. ")+
        (p.Length=="brief"?"Kısa yanıt ver. ":p.Length=="detail"?"Gerekiyorsa adımları açıkla. ":"Uzunluğu sorunun kapsamına göre seç. ")+
        "Teknik sorularda açık ol. Ciddi konularda özenli ol. Her yanıtta selamlama ve isim tekrarlama. Belirsiz istekte açıklama iste.";
    public string Quick(string text,string profile,Personality p,DateTime now)
    {
        p=Adapt(p,text,now);
        string s=Plain(FollowUp(text,now));
        var previous=subtotal;
        ForgetTopic();
        if(Capabilities.Asked(text))return Capabilities.Summary(Capabilities.For(false),p);
        bool polite=p.Address=="siz",detailed=p.Length=="detail",brief=p.Length=="brief";
        if(s is "merhaba" or "selam" or "selamlar" or "gunaydin" or "iyi aksamlar" or "iyi geceler" or "merhaba ada" or "selam ada" or "orada misin" || Local.Normalize(text) is "ada" or "hey ada")
        {
            int i=greetings++;
            string who=i==0&&!string.IsNullOrWhiteSpace(profile)?" "+profile:"";
            string start=(i%3) switch {0=>s=="gunaydin"?"Günaydın":s=="iyi aksamlar"?"İyi akşamlar":p.Tone is "bright" or "warm"&&!polite?"Selam":"Merhaba",1=>"Buradayım",_=>"Hazırım"};
            return start+who+(brief?".":polite?". Size nasıl yardımcı olabilirim?":p.Tone=="formal"?". Nasıl yardımcı olabilirim?":". Bugün ne yapalım?");
        }
        if(s is "tesekkurler" or "tesekkur ederim" or "cok tesekkur ederim" or "cok tesekkurler" or "sag ol" or "sagol" or "eyvallah" or "eline saglik" or "sag olun")
            return (thanks++%3) switch{0=>p.Tone=="warm"&&!polite?"Ne demek, her zaman.":"Rica ederim.",1=>polite?"Memnuniyetle.":"Ne demek.",_=>"Yardımcı olabildiysem ne mutlu."};
        if(s is "gorusuruz" or "hosca kal" or "hoscakal" or "sonra gorusuruz")return polite?"Görüşmek üzere. İyi günler.":"Görüşürüz. İhtiyacın olursa buradayım.";
        if(s is "bugun cok yoruldum" or "cok yoruldum" or "yorgunum" or "moralim bozuk" or "kendimi iyi hissetmiyorum")
            return polite?"Zor bir gün olmuş. İsterseniz görevlerinize birlikte bakalım.":"Zor bir gün olmuş. İstersen görevlerine bakıp nereden başlayacağına birlikte karar verelim.";
        if(s is "gunumu planlamak istiyorum" or "nereden baslasam" or "nereden baslayalim" or "bugun ne yapalim")
            return polite?"Önce görevlerinize bakalım mı? İsterseniz yeni bir not da alabilirim.":"Önce görevlerine bakalım mı? İstersen aklındakileri not alabilirim.";
        if(s is "nasilsin" or "nasilsiniz" or "naber" or "ne haber")return polite?"Hazırım. Bugün nasıl yardımcı olabilirim?":"Buradayım. Neler yapıyoruz?";
        if(s is "sen kimsin" or "kimsin" or "adin ne")return "Ben Ada. Bu bilgisayarda çalışan bir masaüstü asistanıyım.";
        if(s is "tekrar et" or "bir daha soyle" or "son cevabin neydi" or "ne dedin" or "onu tekrar soyle" or "son yanitini tekrarla" or "tekrarla" or "tekrar soyler misin")
            return lastAnswer.Length==0?"Bu oturumda tekrar edebileceğim bir yanıt yok.":lastAnswer;
        if(s is "saat su anda kac" or "saati alabilir miyim" or "saatin kac oldugunu soyle" or "saati soylesene" or "saat kac acaba" or "saati ogrenmek istiyorum")s="saat kac";
        if(s is "haftanin hangi gunundeyiz" or "bugun gunlerden nedir" or "bugun hangi tarihteyiz" or "tarihi soyle" or "bugun ayin kaci oldu")s="bugun hangi gun";
        if(s is "saat" or "saat kac" or "saat kactir" or "saati soyle" or "saati soyleyebilir misin" or "saati soyler misin" or "kac oldu" or "saat kac oldu" or "saat kaci gosteriyor" or "saat kac soyle" or "saat kac simdi" or "saati ogrenebilir miyim" or "saatin kac oldugunu soyler misin" or "saat kac acaba" or "saat su an kac" or "kac su an saat")
            return (brief?"":"Saat ")+now.ToString(detailed?"HH:mm:ss":"HH:mm",Local.Turkish)+".";
        if(s is "bugun" or "tarih" or "bugun gunlerden ne" or "bugun ayin kaci" or "hangi gundeyiz" or "bugunun tarihi" or "bugun hangi gun" or "ayin kaci" or "yarin hangi gun" or "yarin gunlerden ne" or "dun hangi gundu" or "tarih ne" or "dun hangi gun" or "bugun tarih ne" or "yarin ayin kaci" or "obur gun hangi gun" or "bugunun tarihini soyler misin"){
            Topic("date",now);
            return now.AddDays(s.StartsWith("yarin")?1:s.StartsWith("dun")?-1:s.StartsWith("obur")?2:0).ToString(brief?"d MMM ddd":"d MMMM yyyy dddd",Local.Turkish);
        }
        if(s is "adim ne" or "benim adim ne" or "beni hatirliyor musun")return profile==""?(polite?"Profil bölümünde bir ad seçebilirsiniz.":"Profilinden bir ad seçebilirsin."):(polite?"Adınız ":"Adın ")+profile+".";
        if(ExtraAnswer(s,now,brief,previous) is string extra)return extra;
        s=Numbers(s);
        s=Regex.Replace(s,@"^(?:sonucu |bunu )?(iki|2) katina (?:cikar|yukselt)$","2 ile carp");
        s=Regex.Replace(s,@"^(?:sonucu |bunu )?yarisina indir$","2 ye bol");
        s=Regex.Replace(s,@"^(?:bir de )?(?:bunu |sonucu )?([0-9]{1,8})(?:yla|yle|la|le|ye|ya|e|a) (carp|bol)$","$1 $2");
        var more=Regex.Match(s,@"^(?:(?:buna|bundan|bunu|sonuca|uzerine|ustune|bunun uzerine|sonuctan|sonucu) )?([0-9]{1,8})(?: ile| e| a| ye| ya)? (?:daha )?(ekle|cikar|carp|bol)$");
        if(more.Success){
            if(!previous.HasValue)return polite?"Hangi sayıdan devam edelim?":"Hangi sayıyla devam edelim?";
            string op2=more.Groups[2].Value switch{"ekle"=>"+","cikar"=>"-","carp"=>"*",_=>"/"};
            s=previous.Value.ToString("0.########",CultureInfo.InvariantCulture)+op2+more.Groups[1].Value;
        }
        var m=Regex.Match(s,@"^(?:hesapla )?(-?[0-9]{1,12}(?:[.,][0-9]{1,8})?)\s*(\+|-|\*|/|arti|eksi|carpi|bolu)\s*(-?[0-9]{1,12}(?:[.,][0-9]{1,8})?)(?: kac(?: eder)?)?$");
        if(!m.Success)return null;
        decimal a=decimal.Parse(m.Groups[1].Value.Replace(',','.'),CultureInfo.InvariantCulture),b=decimal.Parse(m.Groups[3].Value.Replace(',','.'),CultureInfo.InvariantCulture);
        string op=m.Groups[2].Value;
        if(b==0&&op is "/" or "bolu")return "Sıfıra bölme tanımsız.";
        decimal result=op switch{"+" or "arti"=>a+b,"-" or "eksi"=>a-b,"*" or "carpi"=>a*b,_=>a/b};
        return Calculation(result,now,brief);
    }
}
