using System;
using System.Text.RegularExpressions;
namespace AdaStudio.LocalCore;

internal record Intent(string Kind, string Value, int X = 0, int Y = 0)
{
    public ToolCall Call=>new(Kind,Value,X,Y);
    public static Intent From(ToolCall call)=>call==null?null:new(call.Name,call.Value,call.X,call.Y);
    internal static Intent Parse(string raw)
    {
        if(string.IsNullOrWhiteSpace(raw)||raw.Length>5000||raw.Contains(" -> "))return null;
        string q=NaturalRequest.Form(Dialogue.Plain(raw));
        q=Regex.Replace(q,@"\b(misiniz|musunuz)$",m=>m.Value=="misiniz"?"misin":"musun");
        q=Regex.Replace(q,@" (acabilir|acar|baslatir|baslatabilir|calistirir|calistirabilir|gosterir|gosterebilir|kapatabilir|kapatir|okuyabilir|okur|tasir|tasiyabilir|kopyalar|kopyalayabilir|listeler|listeleyebilir|kisar|kisabilir|yukseltir|artirir|azaltir|dusurur|inceler|inceleyebilir) (?:misin|musun)$",m=>" "+(m.Groups[1].Value switch {
          "gosterir" or "gosterebilir"=>"goster","okuyabilir" or "okur"=>"oku","inceler" or "inceleyebilir"=>"incele",
          "kapatabilir" or "kapatir"=>"kapat","tasir" or "tasiyabilir"=>"tasi","kopyalar" or "kopyalayabilir"=>"kopyala",
          "listeler" or "listeleyebilir"=>"listele","kisar" or "kisabilir" or "azaltir" or "dusurur"=>"kis",
          "yukseltir" or "artirir"=>"artir","baslatir" or "baslatabilir" or "calistirir" or "calistirabilir"=>"baslat",_=>"ac"}));
        q=Regex.Replace(q,@"\b(?:su anda|su an|simdi|lutfen|birazcik|bana) ","");
        if(Regex.IsMatch(q,@"\b(?:vazgectim|iptal|haric|sakin|istemiyorum|yapma|olmasin|yerine|ama|veya|yahut)\b")&&!raw.Contains(":"))return null;
        if(NaturalRequest.Extra(q) is Intent extra)return extra;
        if(Is(@"(?:ekran(?:im)?daki|penceredeki) (?:her seyi|yaziyi|metinleri|yazilari|icerigi|metni) (?:oku|incele|yaz|goster)|(?:ekran(?:im)?da|pencerede) (?:neler yaziyor|ne yazili|ne goruluyor|hangi yazilar var)|(?:bu |aktif |acik olan )?pencere(?:m)?nin icerigini (?:oku|incele)|(?:ekrana|ekranima) (?:bir )?bak(?:ar misin)?|(?:ekrani|ekranimi) (?:kontrol et|analiz eder misin)|ne goruyorsun ekranda"))return new("read","");
        bool Is(string r)=>Regex.IsMatch(q,"^(?:"+r+")$",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(150));
        if(Is(@"(?:(?:bu|acik|acik olan|sectigim|secili|aktif|ondaki|karsimdaki) )?(?:ekran(?:i|imi|im|da|imda)?|pencere(?:yi|mi|mde|de)?)(?:ki (?:yazilari|metni|icerigi))? (?:bir )?(?:oku|incele|tara|analiz et|okur musun|okuyabilir misin|inceler misin|inceleyebilir misin|ne (?:var|yaziyor|goruyorsun|gorunuyor)|neler var|neler goruyorsun|bana oku)")||
           Is(@"(?:ne goruyorsun|neler goruyorsun|ne yaziyor bu ekranda|ekrandakileri oku|ekrani bana okur musun|ekrandaki metin ne|ekrani bir oku)"))return new("read","");
        q=Regex.Replace(q,@"^(?:bir )?(not defteri(?:ni)?|hesap makine(?:si|sini)|paint(?:i)?|notepad(?:i)?) (?:uygulamasini |programini |bir |hemen )?(?:acabilir miyiz|acalim|aciver|ac|baslatabilir miyiz)$","$1 ac");
        q=Regex.Replace(q,@"^(ac|baslat|kapat) (not defteri(?:ni)?|paint(?:i)?|hesap makinesi(?:ni)?)$","$2 $1");
        var app=Regex.Match(q,@"^(not defteri(?:ni)?|notepad(?:i)?|paint(?:i)?|hesap makinesi(?:ni)?|hesap makinasi(?:ni)?) (ac|baslat|acar misin|acabilir misin|calistir|kapat|kapatir misin|kapatabilir misin)$");
        if(app.Success)return new(app.Groups[2].Value.StartsWith("kapat")?"close":"open",q.StartsWith("not")?"notepad":q.StartsWith("paint")?"mspaint":"calc");
        var click=Regex.Match(q,@"^tikla[: ]+([0-9]{1,4})[, ]+([0-9]{1,4})$");
        if(click.Success)return new("click_at","",int.Parse(click.Groups[1].Value),int.Parse(click.Groups[2].Value));
        var add=Regex.Match(raw.Trim(),@"^(?:[Aa]da[, ]+)?(?:[Ll]ütfen |[Bb]enim için )?(?:[Şş]unu (?:not al|hatırla)|[Nn]otlarıma ekle|[Yy]apılacaklara ekle|[Gg]örevlerime ekle|[Hh]atırla|[Nn]ot al|[Gg]örev ekle|[Hh]afızaya ekle)(?:[,:]\s*|\s+)([^\r\n]{1,1200})$");
        if(add.Success&&add.Groups[1].Value.Trim().Length>0){
            string prefix=Dialogue.Plain(raw.Trim().Substring(0,add.Groups[1].Index).TrimEnd(' ',':',','));
            return new(prefix.Contains("gorev")||prefix.Contains("yapilacak")?"task_add":"memory_add",add.Groups[1].Value.Trim());
        }
        var i=raw.IndexOf(':');
        if(i>0&&i<raw.Length-1){
            string value=raw.Substring(i+1).Trim();if(value.Length==0||value.Length>4000)return null;
            return Dialogue.Plain(raw.Substring(0,i)) switch{
                "notlarimda ara" or "hafizada ara" when value.Length<=75=>new("memory_search",Dialogue.Plain(value)),
                "gorevlerimde ara" or "gorevlerde ara" when value.Length<=75=>new("task_search",Dialogue.Plain(value)),
                "dugmeye bas" or "dugme" or "butona bas"=>new("press_named",value),
                "metin yaz" or "yaz"=>new("write_text",value),
                "baglanti ac" or "site ac"=>new("url",value),
                "arastir"=>new("research",value),
                "gorev ekle" or "gorev olustur"=>new("task_add",value),
                "hatirla" or "not al" or "hafizaya ekle" when value.Length<=1200=>new("memory_add",value),
                _=>null};
        }
        var note=Regex.Match(raw.Trim(),@"^(?:[Aa]da[, ]+)?(not al|hatırla|hafızaya ekle|görev ekle)\s+(.{1,1200})$",RegexOptions.IgnoreCase);
        if(note.Success)return new(Dialogue.Plain(note.Groups[1].Value)=="gorev ekle"?"task_add":"memory_add",note.Groups[2].Value);
        if(Is(@"(?:ayarlara|ayarlar bolumune|ayarlar sayfasina) (?:git|gec|don|gotur)"))return new("navigate","settings");
        if(Is(@"(?:sohbete|sohbet ekranina) (?:git|gec|don|gotur)"))return new("navigate","chat");
        if(Is(@"profil(?:im)?e (?:git|gec|don)"))return new("navigate","profile");
        if(Is(@"(?:ana ekrana|basa) (?:git|gec|don)"))return new("navigate","home");
        if(Is(@"(?:gorevlerime|gorevlere) (?:git|gec|don)"))return new("navigate","tasks");
        if(Is(@"(?:hafizaya|notlarima) (?:git|gec|don)"))return new("navigate","memory");
        if(Is(@"(?:islem )?gecmis(?:im)?e (?:git|gec|don)"))return new("navigate","history");
        var nav=Regex.Match(q,@"^(ana ekran[aıi]?|sohbet[i]?|gecmis[i]?|gorevler[i]?|hafiza(?:yi)?|ayarlar[i]?|profil(?:im)?i?)(?: sayfasini| ekranini| bolumunu)? (?:ac|goster|getir|git|gec|acar misin)$");
        if(nav.Success)return new("navigate",q.Split(' ')[0] switch{var a when a.StartsWith("sohbet")=>"chat",var a when a.StartsWith("gecmis")=>"history",var a when a.StartsWith("gorev")=>"tasks",var a when a.StartsWith("hafiza")=>"memory",var a when a.StartsWith("ayar")=>"settings",var a when a.StartsWith("profil")=>"profile",_=>"home"});
        if(Is(@"(?:sesini|ses seviyeni|ada sesini|sesi) (?:biraz )?(artir|yukselt|ac)"))return new("volume","up");
        if(Is(@"(?:sesini|ses seviyeni|ada sesini|sesi) (?:biraz )?(azalt|kis|dusur)"))return new("volume","down");
        if(Is("sesini kapat|sessiz ol|sessize gec"))return new("volume","0");
        if(q.StartsWith("sesini ")||q.StartsWith("ses seviyeni ")||q.StartsWith("sesi "))q=Dialogue.Numbers(q);
        q=Regex.Replace(q,@"^(sesini|ses seviyeni|sesi) (?:yuzde |%)?([0-9]{1,3})(?:ye|ya|e|a)? (?:getir|ayarla|indir|cikar|yap)$","$1 $2 yap");
        var vol=Regex.Match(q,@"^(?:sesini|ses seviyeni|ses seviyesi|sesi) (?:yuzde |%)?(100|[0-9]{1,2})(?: yap| olarak ayarla)?$");
        if(vol.Success)return new("volume",vol.Groups[1].Value);
        if(Is(@"(?:bilgisayar(?:im|in|imin)?|sistem) (?:bilgileri(?:ni)?|ozellikleri(?:ni)?|durumu|nasil)(?: goster| nedir)?|hangi windows surumu|windows surumu"))return new("system","summary");
        if(Is(@"(?:bellek|ram) (?:kullanimi|durumu|ne kadar|kac gb)|ne kadar ram var"))return new("system","memory");
        if(Is(@"(?:sarj(?:im)?|pil(?:im)?) (?:durumu|kac|ne kadar|yuzde kac)|ne kadar sarjim kaldi"))return new("system","battery");
        if(Is(@"(?:bilgisayarimda|bilgisayarin da|bilgisayarin|diskimde|diskte|depolamada) (?:ne kadar|kac gb) (?:bos )?(?:yer|alan) (?:kaldi|var)|ne kadar bos (?:alan|yer) (?:kaldi|var)"))return new("system","disk");
        if(Is(@"(?:bilgisayarimda |sistemde )?(?:kac gb|ne kadar) (?:ram|bellek) (?:var|kaldi)|(?:ram|bellek) (?:kullanimini goster|ne durumda)"))return new("system","memory");
        if(Is(@"(?:pilim|sarjim|batarya|pil|sarj) (?:ne durumda|ne kadar kaldi|kac kaldi|yuzde kac kaldi)|pil yuzdesi"))return new("system","battery");
        if(Is(@"(?:bu |secili )?klasorde (?:neler|ne) var"))return new("list","");
        if(Is("disk durumu|bos alan|ne kadar yer kaldi|diskte ne kadar yer var|depolama alani"))return new("system","disk");
        if(Is(@"(?:bir |bu |secili |ekli )?dosya(?:yi)? (?:oku|icerigini oku|okur musun|okuyabilir misin)"))return new("file_read","");
        if(Is(@"(?:bir |bu |secili )?dosya(?:yi)? kopyala"))return new("copy","");
        if(Is(@"(?:bir |bu |secili )?dosya(?:yi)? tasi"))return new("move","");
        if(Is(@"(?:bir |bu |secili )?klasor(?:u|un)? (?:listele|icerigini goster|icerigini listele)"))return new("list","");
        if(Is("hafizamda ne var|notlarimi oku|neleri hatirliyorsun|notlarim neler|ne hatirliyorsun|hafizanda neler var|notlarimi listele|hafizanda ne var"))return new("memory_list","");
        if(Is("gorevlerimi oku|gorevlerimi listele|gorevlerim neler|hangi gorevlerim var|gorev listemi goster|gorevlerimi goster|yapilacaklar listem"))return new("task_list","");
        return null;
    }
    internal static Uri Https(string url)
    {
        if (url.Length > 2048 || url.Contains("\\") || !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.HostNameType != UriHostNameType.Dns || uri.IsLoopback ||
            !uri.IsDefaultPort || uri.UserInfo != "" || uri.Host.IndexOf('.') < 0 || uri.IdnHost.EndsWith(".local"))
            throw new InvalidOperationException("Yalnız açık bir HTTPS alan adı kullanılabilir.");
        return uri;
    }
}
