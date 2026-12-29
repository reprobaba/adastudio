using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace AdaStudio.LocalCore;

internal sealed record Capability(string Id, string Category, string Label, string[] Examples, string Access);
internal static class Capabilities
{
    internal static bool Asked(string raw)
    {
        var q=Dialogue.Plain(raw);
        if(Topic(q)!=null)return true;
        if(Regex.IsMatch(q,@"^(?:sen |peki |seninle )?(?:neler yapabildigini (?:soyler misin|anlatir misin)|hangi isleri yapabilirsin|ne tur (?:isler|seyler) yapabilirsin|nelerde (?:yardim edebilirsin|yardimci olabilirsin)|neler yapabiliyoruz|neler yaparsin|komut listesini goster|yapabileceklerin neler|ne yapmayi biliyorsun|ozelliklerini anlat|yeteneklerin nelerdir|nasil yardim edebilirsin)$"))return true;
        return Regex.IsMatch(q,@"^(?:sen |senin |peki )?(?:ne(?:ler)? yapabili(?:rsin|yorsun|rsiniz|yorsunuz)|ne ise yariyorsun|nelerde yardimci olabilirsin|(?:hangi konularda |nasil )?yardimci olabilirsin|yeteneklerin (?:ne|neler|nelerdir)|hangi komutlari (?:biliyorsun|anliyorsun|destekliyorsun)|neler yapabiliriz|yardim(?: et)?|komutlar(?:i goster)?|(?:yetenek|komut) rehberi(?:ni ac)?|ozelliklerin neler|ne yapabilirim|yeteneklerini (?:goster|anlat|say)|neler yapabildigini (?:anlat|goster))(?: ada)?$");
    }
    internal static string Topic(string q)
    {
        var match=Regex.Match(q,@"^(dosyalarla|dosyalarla ilgili|dosya konusunda|ekranla|pencerelerle|uygulamalarla(?: ilgili)?|notlarla|gorevlerle|bilgisayarla|sesle|ses konusunda) (?:ne|neler) (?:yapabilirsin|yapabiliyorsun|yapabiliriz)$");
        if(!match.Success)return null;
        return q.Split(' ')[0] switch {
            "dosyalarla" or "dosya"=>"Dosyalar","ekranla" or "pencerelerle"=>"Ekran ve pencere",
            "notlarla" or "gorevlerle"=>"Notlar ve görevler","uygulamalarla"=>"Uygulamalar",_=>"Bilgisayar ve ses"};
    }
    internal static Capability[] For(bool online)
    {
        var rows=new List<Capability>();
        foreach(var tool in ToolCatalog.All)
        {
            if(!online&&tool.Name=="research")continue;
            var access=tool.Permission switch {
                Permission.SourceAndConfirmation=>"Seçim ve onay",Permission.ReadOnly=>"Yerel",
                _=>"Onay"};
            void Add(string group,string label,params string[] examples)=>rows.Add(new(tool.Name,group,label,examples,access));
            const string screen="Ekran ve pencere",app="Uygulamalar",files="Dosyalar",notes="Notlar ve görevler",device="Bilgisayar ve ses";
            switch(tool.Name)
            {
                case "read":Add(screen,"Görünen yazıları oku","Ekranımda ne var?","Ekrandaki yazıları okur musun?","Açık olan pencereyi incele","Bu ekranda ne yazıyor?");break;
                case "press_named":Add(screen,"Seçili pencerede düğmeye bas","Düğmeye bas: Tamam");break;
                case "write_text":Add(screen,"İzin verilen alana metin yaz","Metin yaz: İyi günler");break;
                case "click_at":Add(screen,"Pencerede koordinata tıkla","Tıkla 120, 80");break;
                case "open":Add(app,"Uygulama başlat","Not Defteri’ni açar mısın?","Hesap makinesini aç","Paint aç");break;
                case "close":Add(app,"Seçili uygulamayı kapat","Paint’i kapat","Not defterini kapat","Hesap makinesini kapat");break;
                case "url":Add(app,"HTTPS bağlantısını tarayıcıda aç","Bağlantı aç: https://www.microsoft.com");break;
                case "research":Add(app,"Türkçe Vikipedi’de ara","Araştır: Samanyolu");break;
                case "navigate":Add(app,"Ada içinde gezin","Ayarları aç","Sohbete dön","Profilime git");break;
                case "list":Add(files,"Klasörün içeriğine bak","Klasörde neler var?","Klasörü listele");break;
                case "file_read":Add(files,"Metin dosyasını oku","Dosyayı okur musun?");break;
                case "copy":Add(files,"Dosya kopyala","Dosyayı kopyala");break;
                case "move":Add(files,"Dosya taşı","Dosyayı taşı");break;
                case "memory_add":Add(notes,"Hafızaya not ekle","Not al: Bitkileri cuma günü sula","Şunu hatırla, cuma günü prova var");break;
                case "memory_list":Add(notes,"Kayıtlı notlara bak","Neleri hatırlıyorsun?","Notlarım neler?");break;
                case "task_add":Add(notes,"Elle çalıştırılabilen görev kaydet","Görev ekle: Not Defteri aç");break;
                case "task_list":Add(notes,"Görevleri görüntüle","Hangi görevlerim var?");break;
                case "memory_search":Add(notes,"Notların içinde ara","Notlarımda toplantı ara","Hafızada ara: kitap");break;
                case "task_search":Add(notes,"Görevlerin içinde ara","Görevlerimde sunum bul","Görevlerde ara: rapor");break;
                case "volume_status":Add(device,"Yanıt sesinin düzeyini öğren","Sesin yüzde kaç?");break;
                case "system":Add(device,"Sistem durumunu kontrol et","Bellek kullanımı","Pilim yüzde kaç?","Diskte ne kadar yer var?","Sistem bilgilerini göster","Bilgisayar ne zamandır açık?");break;
                case "volume":Add(device,"Ada’nın yanıt sesini değiştir","Sesini biraz kısar mısın?","Sesini yüzde 60 yap");break;
            }
        }
        return rows.ToArray();
    }
    internal static string Summary(Capability[] items,Personality style)
    {
        var categories=items.Select(x=>x.Category.ToLower(Local.Turkish)).Distinct().ToArray();
        if(categories.Length==0)return "Bu oturumda kullanılabilir araç yok.";
        if(categories.Length==1){
            string options=string.Join(", ",items.Take(style.Length=="brief"?2:4).Select(x=>"“"+x.Examples[0]+"”"));
            return (style.Address=="siz"?"Şunları deneyebilirsiniz. ":"Şunları deneyebilirsin. ")+options+".";
        }
        if(style.Length=="brief")return "Rehberde "+categories.Length+" başlık var. Örneğin “"+items[0].Examples[0]+"”";
        var optionsById=new Dictionary<string,string>{
            ["read"]="seçilen ekrandaki yazıları okuyabilirim",["system"]="bilgisayarın durumuna bakabilirim",
            ["open"]="izinli uygulamaları açabilirim",["memory_search"]="notlarda arama yapabilirim",
            ["copy"]="dosya kopyalayabilirim",["task_add"]="görev kaydedebilirim",["research"]="Türkçe Vikipedi’de arama yapabilirim"};
        var phrases=optionsById.Where(k=>items.Any(x=>x.Id==k.Key)).Select(k=>k.Value).ToList();
        if(phrases.Count==0)return "Örneğin “"+items[0].Examples[0]+"”";
        string sentence=string.Join(", ",phrases.Take(style.Length=="detail"?7:4));
        return char.ToUpper(sentence[0],Local.Turkish)+sentence.Substring(1)+". "+
            (items.Any(c=>c.Id=="read")?"Ekran için önce kaynak seçimi ve onay isterim. ":"")+
            (style.Address=="siz"?"Rehberden bir örnek seçebilirsiniz.":"Rehberden bir örnek seçebilirsin.");
    }
    internal static string[] Suggest(string text,Capability[] available)
    {
        string q=Dialogue.Plain(text);
        if(Dialogue.Planning(q))
            return available.Where(x=>x.Id is "task_list" or "memory_add" or "task_add").Select(x=>x.Examples[0]).ToArray();
        if(q.Contains("ne kadar yer")||q.Contains("bos alan")||q.Contains("depolama"))
            return available.Where(x=>x.Id=="system").SelectMany(x=>x.Examples).Where(x=>x.Contains("Disk")).ToArray();
        if(q.Contains("dosya")&&q.Contains("tasi")&&!q.Contains("tasima"))
            return available.Where(x=>x.Id=="move").Select(x=>x.Examples[0]).ToArray();
        string[] keys= q.Contains("dosya")||q.Contains("klasor")?["file_read","copy","list"]:
        q.Contains("ekran")||q.Contains("pencere")?["read","press_named","write_text"]:
        q.Contains("not")||q.Contains("gorev")||q.Contains("hatirla")?["memory_list","task_list","memory_add"]:
        q.Contains("ses")||q.Contains("mikrofon")?["navigate","volume"]:
        q.Contains("bilgisayar")||q.Contains("ram")||q.Contains("disk")?["system","navigate"]:["read","system","open"];
        return keys.Select(id=>available.FirstOrDefault(x=>x.Id==id)?.Examples[0]).Where(x=>x!=null).ToArray();
    }
}
