using System;
using System.Text.RegularExpressions;

namespace AdaStudio.LocalCore;

// Fold polite Turkish requests into small, complete clauses. Never discard unknown content
// or infer authority from proximity, negation or a previous action.
internal static class NaturalRequest
{
    internal static string Form(string q)
    {
        if(q.Length>240||q.Contains(":"))return q;
        q=Regex.Replace(q,@"^(?:peki |bir de |rica etsem |senden ricam |mumkunse |bana |benim icin |lutfen |zahmet olmazsa )+","");
        q=Regex.Replace(q,@"(?: lutfen| sana zahmet| mumkunse| rica etsem| zahmet olmazsa| acaba| benim icin)+$","");
        q=Regex.Replace(q,@"\b(?:misiniz|musunuz)$",m=>m.Value=="misiniz"?"misin":"musun");
        q=Regex.Replace(q,@"\b(?:bi|bir) (?:bakabilir misin|bakiver|bakar misin)$","bak");
        q=Regex.Replace(q,@" (?:yapar misin|yapabilir misin|yapabilir miyiz)$"," yap");
        q=Regex.Replace(q,@" (?:soyleyebilir misin|soyler misin|soyle|ogrenebilir miyim|gorebilir miyim)$"," goster");
        q=Regex.Replace(q,@" (?:acmani|baslatmani|kapatmani|okumani|incelemeni|gostermeni|listelemeni) (?:istiyorum|rica ediyorum|rica etsem)$",
            m=>m.Value.Trim().Split(' ')[0] switch {
                "acmani"=>" ac","baslatmani"=>" baslat","kapatmani"=>" kapat","okumani"=>" oku",
                "incelemeni"=>" incele","gostermeni"=>" goster",_=>" listele"});
        return q;
    }
    internal static Intent Extra(string q)
    {
        if(q.Length>240)return null;
        bool Is(string pattern)=>Regex.IsMatch(q,"^(?:"+pattern+")$",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
        if(Is(@"(?:su |bu |acik olan |secili |aktif )?(?:pencere(?:yi|mi)|ekran(?:i|imi)) (?:yorumla|gozden gecir|okuyup anlat|anlat|inceleyebilir miyiz|okur musun)|(?:su |bu )?(?:ekran(?:im)?da|pencere(?:m)?de) (?:ne goruyorsun|neler goruyorsun|ne yazdigini anlat|yazilanlari aktar)|(?:bu |su )?(?:ekranin|pencerenin) (?:ustunde |icinde )?ne var"))return new("read","");
        if(Is(@"(?:bana )?(?:hangi notlarim var|neleri not almisim|notlarima bakalim|notlarimi gormek istiyorum|notlarimi getir)"))return new("memory_list","");
        if(Is(@"(?:yapilacaklarima bakalim|yapilacak neler var|bekleyen gorevlerim neler|gorevlerime bakalim|gorevlerimi gormek istiyorum|gorevlerimi getir)"))return new("task_list","");
        if(Is(@"(?:bu |su |acik olan |aktif |secili |onumdeki )?(?:ekran(?:im)?da|pencere(?:m)?de)(?:ki)? (?:neler oldugunu|ne oldugunu|ne yazdigini|yazanlari|gorunenleri|yazilanlari|yazan metni|gorunen yazilari|metinleri) (?:oku|goster|incele|aktar)|(?:bir )?(?:bak|goz at) (?:ekrana|ekranima)|(?:ekrana|ekranima|bu pencereye|su pencereye) (?:bir )?(?:goz at|bakabilir misin|bak)|(?:ekrani|ekranimi|bu pencereyi) ayrintili incele"))return new("read","");
        if(Is(@"(?:bilgisayar(?:im)?|windows|sistem|bu cihaz) (?:ne zamandir|kac saattir|ne kadar suredir) (?:acik|calisiyor)|(?:sistem )?(?:calisma suresi|acik kalma suresi)(?:ni)?(?: goster)?"))return new("system","uptime");
        if(Is(@"(?:bilgisayar(?:im)?da|disk(?:im)?de|depolamada|windows surucusunde) (?:kalan |ne kadar )?(?:bos )?(?:yeri|alani|alan oldugunu|yer oldugunu|yer kaldigini|alan kaldigini) goster|(?:diskim|depolama|disk) (?:ne kadar dolu|nasil|ne durumda)|kalan (?:bos )?(?:depolama )?alani(?: goster)?|(?:diskte |bilgisayarimda )?ne kadar (?:bos )?(?:yerim|alanim) (?:kaldi|var)"))return new("system","disk");
        if(Is(@"(?:bellek|ram)(?:in|imin|im)? (?:ne kadari dolu|ne kadar dolu|nasil|kullanimim ne durumda|kullanimini goster)|(?:ne kadar|kac gb) (?:ram|bellek) kullaniyorum|(?:bilgisayarimin |bilgisayarin )?(?:ram|bellek) kullanimini goster"))return new("system","memory");
        if(Is(@"(?:pil|sarj|batarya)(?:im|m|min|in)? (?:seviyesi|yuzdesi|durumunu|seviyesini|kac oldugunu)(?: ne| ne kadar| goster)?|(?:sarjdan|pilden) ne kadar kaldi"))return new("system","battery");
        if(Is(@"(?:yanit )?(?:sesin|sesin su an|ses seviyen|ses duzeyin|ses seviyesi|sesin seviyesi)(?: su an)? (?:kac|yuzde kac|ne kadar|ne durumda)|ses seviyeni goster"))return new("volume_status","");
        if(Is(@"(?:beni )?(?:ayarlar(?:a|ina)|ayarlar (?:sayfasina|bolumune)) (?:gotur|goturur musun|al|yonlendir)|ayarlari (?:gormek|acmak) istiyorum"))return new("navigate","settings");
        if(Is(@"(?:bir |su |bu |ekli |sectigim |secili )?(?:metin )?dosya(?:nin|sinin|daki|mdaki) (?:icinde ne var|icerigini (?:goster|oku)|yazilari oku|metni oku|icinde ne yaziyor)"))return new("file_read","");
        if(Is(@"(?:bu |sectigim |secili )?klasor(?:deki|un icindeki) (?:dosyalari|ogeleri|her seyi) (?:listele|goster)"))return new("list","");
        if(Is(@"(?:hangi |kayitli )?(?:notlarim|notlar) (?:var|kaldi)|(?:aldigim |kaydettigim |kayitli )?notlar(?:im)?i (?:goster|getir|ac)|neler not aldim"))return new("memory_list","");
        if(Is(@"(?:yapilacaklarimi|gorev listemi|kayitli gorevlerimi) (?:goster|listele|getir)|yapilacaklar listemde ne var"))return new("task_list","");
        var search=Regex.Match(q,@"^(notlarimda|hafizamda|hafizanda|gorevlerimde|gorevlerde) ([\p{L}0-9 ]{2,75}?) (?:ara|bul|gecenleri goster|ile ilgili (?:ne var|olanlari goster))$");
        if(search.Success)return new(q.StartsWith("gorev")?"task_search":"memory_search",search.Groups[2].Value.Trim());
        return null;
    }
}
