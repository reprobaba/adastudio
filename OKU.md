# Ada Studio 1.6.0 · Windows x64

**Ada.exe** tek dosyadan başlatılabilir. İlk açılışta doğrulanan dosyalar `%LOCALAPPDATA%\AdaStudio\Runtime` altına çıkarılır. Taşınabilir ZIP’i kullanıyorsan klasörün tamamını çıkar. Kurulu sürümü Windows Ayarlar → Uygulamalar bölümünden kaldırabilirsin. Kişisel kayıtlar, değiştirdiğin dosyalar ve anahtarlar korunur.

**Ada-Kurulum.exe** uygulamayı Windows hesabındaki Programlar klasörüne kurar ve Başlat menüsüne ekler. Masaüstü kısayolunu kurulumda seçebilirsin. Taşınabilir sürüm için **Ada-Windows.zip** arşivini bir klasöre çıkar ve içindeki **Ada.exe** dosyasını çalıştır. Bu çalışma alanında `bin\Ada.exe` de kullanıma hazırdır. Uygulama Windows 10/11 x64, .NET Framework 4.8 ve Microsoft Edge WebView2 Runtime kullanır.

## İlk deneme

1. Ana ekrandaki **Animasyon demosu** düğmesini aç. Sekiz durumun her birini seçebilir veya **Tümünü oynat** düğmesine basabilirsin. Demo sırasında gösterilen işlemler temsili, mikrofon kapalıdır.
2. Demodan çıkıp **Ada, not defterini aç** yaz veya mikrofon simgesine tıklayıp izin verdikten sonra aynı cümleyi söyle. Konuşman bittiğinde Ada kendiliğinden işler. Otomatik kontrol açıkken Not Defteri doğrudan açılır.
3. Sesli görüşmeyi veya bir görevi durdurmak için kare simgesini ya da **Esc** tuşunu kullan. **Ctrl + Alt + F8** başka bir penceredeyken de acil durdurma yapar. Kısayolun kaydedilme durumunu Ayarlar bölümünden kontrol edebilirsin. Başlamış ve tamamlanmış bir eylem bu yolla geri alınmaz.

## Mikrofon izni

Ada mikrofon iznini kendi ekranında sorar. **Bu izni hatırla** seçiliyken onay verirsen Ada aynı sağlayıcı ve aynı dinleme biçimi için iznini bu Windows hesabında hatırlar. Seçimi kaldırmak yalnızca o kullanım için izin verir. **Vazgeç** ve **Esc** mikrofonu açmaz. “Hey Ada” ile normal konuşma izni ayrıdır. Mikrofon kendiliğinden başlamaz.

**Ayarlar → Mikrofon izinlerini sıfırla** seçeneği kayıtlı izinleri kaldırır. Devam eden görüşmeyi ayrıca durdurabilirsin. Bir işlem için onay gerektiğinde Ada uygulamanın içinde bekler.

## Mini mod

Sağ üstten **Mini mod** seç. Pencere küçülerek kürenin son konumuna döner. Küreyi sürükleyerek taşıyabilir, tek tıkla ana ekrana geri dönebilirsin. Mikrofonu açıp kapatmak için küreye sağ tıkla ve **Mikrofonu aç / kapat** seçeneğini kullan. İki yöndeki geçiş animasyonlarını **Ayarlar → Hareketi azalt** seçeneğiyle kapatabilirsin.

## Bilgisayar kontrolü

Sol menüdeki monitör simgesi **Bilgisayar** sayfasını açar. **Komut provası** alanına “Yeni sekme aç sonra yakınlaştır” yazıp **Önizle**’ye bas. Ada komutu bu bilgisayarda adımlara ayırır. **Çalıştır**’a kadar herhangi bir tuşa basmaz. Prova yalnızca yerel komutları tanır. Serbest anlatım için ana ekranı kullan.

**Uygulamalar** bölümünde Başlat menüsündeki uygun kısayollar ve Windows uygulamaları listelenir. Bir adı seçince yalnızca açma komutu hazırlanır. Yeni kurduğun bir uygulama görünmezse **Yenile**’yi dene. Ada listeyi modele göndermez. Bazı özel başlatıcılar, komut satırı araçları ve parametre gerektiren kısayollar listelenmeyebilir.

| Amaç | Örnek komutlar |
| --- | --- |
| Uygulama açma ve pencere değiştirme | Discord’u aç · Chrome’a geç · Paint’i kapat |
| Pencere düzeni | Pencereyi sola yasla · Pencereyi büyüt · Pencereyi küçült · Pencereyi geri yükle |
| Sekmeler ve sayfa | Chrome’da yeni sekme aç · Sonraki sekmeye geç · Önceki sekme · Sayfayı yenile · Kapatılan sekmeyi aç |
| Gezinme | Üç adım aşağı kaydır · Biraz daha · Yukarı kaydır · En başa git · Yakınlaştır |
| Klavye | Sayfada bul · Tümünü seç · Kopyala · Yapıştır · Geri al · Kaydet · Ctrl+L |
| Fare ve metin | Tıkla · Çift tıkla · Sağ tıkla · Tıkla Kaydet · Yaz Merhaba · Metin ekle dünya |

Tek komutta en fazla sekiz adımı “sonra” ile bağlayabilirsin. **Chrome’a geç sonra yeni sekme aç** iki adımı da adı verilen pencerede uygular. Hedef belirsizse Ada durur. Bir uygulamayı açmak veya öne getirmek ekran paylaşımını değiştirmez. Yeni açtığın pencereyi Ada’nın görmesini istiyorsan onu ayrıca seç.

### Otomatik kontrol

**Bilgisayar → Otomatik kontrol** başlangıçta açıktır. Ayar bu Windows hesabında saklanır. Kapatırsan Ada bilgisayara müdahale eden adımları tek tek sorar. Bu tercih mikrofonu veya ekran paylaşımını açmaz.

1. Gemini bağlantını ayarladıktan sonra **Pencere seç** ile tek bir pencere paylaş. Birkaç uygulama üzerinde çalışacaksan **Ekranlar** sekmesinden tüm ekranı seçebilirsin. Bu durumda ekrandaki diğer bilgiler de modele görünür.
2. Mikrofonu aç ve hedefi söyle. Örneğin “Açık sayfayı aşağı kaydırıp teslim tarihini bul ve bana söyle.” Gemini Live, işlemden sonra yeni bir görüntü alarak göreve devam edebilir. Görüntüyü yalnızca seçtiğin kaynaktan alır. Bağlantı veya hedef değişirse Ada durabilir. Metinle çalışan görsel modeller de her adım için yeni bir görüntü alır.
3. İstediğinde durdurma düğmesini kullan. **Ctrl + Alt + F8** kayıtlıysa başka bir uygulamadayken de çalışır. **Vazgeç** bekleyen işlemi ve devam adımlarını iptal eder. Yapılmış işlemleri geri almaz.

| Ada kendi yapabilir | Ada önce sorar |
| --- | --- |
| Adını söylediğin desteklenen bir uygulamayı açma, pencereyi öne getirme veya hizalama | Uygulamayı kapatma, tanınmayan bir programı açma |
| Kaydırma, tarayıcıda sekme açma veya değiştirme, yakınlaştırma, Windows’un tanımladığı gezinme öğelerini kullanma | İşlevi doğrulanamayan tıklamalar, sürükleme, çift tıklama ve sağ tıklama |
| Belirttiğin terimlerle desteklenen bir sitede arama, uygun bir boş alana kısa metin yazma | Mevcut metni değiştirme, panoyu kullanma, Enter, kaydetme, dosya değişiklikleri ve dışarıya gönderme |

Ada site içeriğindeki bir düğmenin sonucunu her zaman doğrulayamaz. Gönderme, satın alma, izin verme ve silme gibi işlemlerde işaretlenen hedefi kontrol et. Bir model isteğinde en fazla 16 işlem denenir. Aynı adım tekrarlanırsa Ada daha erken durabilir.

Tek başına “çift tıkla” gibi bir komut imlecin konumunu kullanır. Görsel model veya Gemini Live ile gördüğün öğeyi tarif edebilirsin. Tıklama konumu onaydan önce işaretlenir. Aynı pencerede sürükleyip bırakma için başlangıç ve bitiş noktaları gösterilir. Görüntü veya hedef değişirse işlem durabilir. Bazı uygulamalar tuşları farklı yorumlar veya uzaktan girdi kabul etmez. Ada yönetici izni istemez.

## Türkçe komutlar

- **Hesap makinesini aç**, **Not defterini kapat** ve **Paint aç** komutlarını ana ekrandan da kullanabilirsin.
- **Google’da hava durumu ara** sonuçları varsayılan tarayıcıda açar. Aradığın metin Google’a gider.
- **Ada, YouTube’da piyano dersi ara** veya **YouTube’a gir ve gitar dersi arat** komutları arama terimlerini doğrudan YouTube’a gönderir. Ada uygun bir tarayıcı penceresi paylaştıysan önce o tarayıcıyı kullanır. Diğer durumlarda Windows’un varsayılan tarayıcısı açılır. Sonuçlar yeni bir sekmede veya pencerede açılabilir. Ada kendiliğinden video oynatmaz.

### YouTube araması

Tek bir arama için ekran paylaşmana gerek yok. Otomatik kontrol açıkken Ada normal bir aramayı tıklama, yazma ve Enter adımlarına ayırmadan açar. Hassas görünen sorgularda veya otomatik kontrol kapalıyken onay ister. Arama bağlantısını açması, sonuçların yüklendiğini gördüğü anlamına gelmez. Sonuçları incelemesini istersen doğru pencereyi veya ekranı paylaş.

Gemini Live açıkken de aynı komutu söyleyebilir veya yazabilirsin. Sesli istekte Ada, Gemini’nin ilettiği konuşma metnini kullanır. Bir arama için modelden birden fazla işlem gelirse aynı sonuç sayfasını tekrar açmaz.

**YouTube arama kutusuna İstanbul metro haritası yaz** komutu yalnızca boş kutuyu doldurur. Bu işlem için YouTube’un açık olduğu tarayıcı penceresini paylaş. Windows kutuyu tanımlayamazsa veya kutu zaten doluysa Ada durur. **YouTube’da İstanbul metro haritası ara** dediğinde doğrudan sonuç sayfasını açar.
- **Dosya oku**, **dosya kopyala**, **dosya taşı** ve **klasörü listele** Windows dosya seçicisini açar. Taşıma ve kopyalamada yeni bir hedef adı seç. **+** işaretiyle en fazla 96 KB boyutunda TXT, CSV, JSON, MD veya LOG dosyası eklenebilir.
- **Hatırla kahvemi sade içerim** bir hafıza kaydı oluşturur. Hafıza menüsünden kaldırabilirsin. Görevler sayfasında tekrar kullanacağın komutları ekleyip çalıştırabilirsin.
- **Araştır İzmir** Türkçe Vikipedi’de arama yapar. **Tarayıcıda ara İzmir vapur saatleri** varsayılan tarayıcıya arama isteği gönderir. **Site aç example.org** HTTPS adresini açar.
## Ekran paylaşımı

**Ekran paylaşımı kapalı** düğmesinin üzerinde açılan panelden **Ekranlar** veya **Pencereler** sekmesini seç. Pencereleri başlığa veya uygulama adına göre arayabilirsin. Her kartta uygulamanın kendi simgesi görünür. Windows simgeyi sağlayamazsa genel bir pencere simgesi görürsün. Yeni açılan pencereler için sağ üstteki yenile düğmesine bas.

Panel açıkken görünür kartların küçük görüntüleri otomatik yenilenir. **Canlı** işareti önizlemenin çalıştığını gösterir. Önizlemeler cihazında kalır ve modele gönderilmez. Paneli kapatınca önizleme durur. Küçültülmüş bir pencereyi görmek için önce normal boyutuna getir. Bazı uygulamalar görüntü alınmasına izin vermeyebilir.

Kaynağı işaretleyip **Paylaş**’a bas. Paylaşımı durdurmak için aynı düğmeye tekrar bas. Bu işlem açık sesli oturumu da durdurur. Seçim paneli açıkken **Esc** yalnızca paneli kapatır.

**Ekranı oku** seçili ekran veya penceredeki yazıları onayından sonra Windows metin tanıma ile yerel olarak okur. Bir pencere seçildiyse gerekirse erişilebilir etiketleri kullanır. **Tıkla Kaydet** ve **yaz Merhaba** Windows erişilebilirlik arabirimini kullanır. Yazma, düzenlenebilir alanın mevcut metnini değiştirir. Birden fazla uygun alan varsa hedef belirlenemeyebilir.

## Konuşma ve kayıtlar

- **Neler yapabiliyorsun?** komut rehberini açar. **Dosyalarla neler yapabiliriz?** dosya örneklerini gösterir. Rehberdeki örnekleri göndermeden düzenleyebilirsin.
- Tarih, saat, hesap ve bilgisayar durumunu sorabilirsin. Üç dakika içinde “Peki ya disk?” gibi takip soruları sor. Ayarlar → Kişilik ve yanıtlar bölümünde hitap, tarz ve uzunluğu seç.
- **Notlarımda prova ara** ve **Görevlerimde sunum bul** en son 20 eşleşmeyi ekranda gösterir. Sonuç metinleri seslendirilmez ve sohbet kaydına girmez. Görevleri çalıştırmak için Görevler’i aç. Beş adıma kadar komutları ` -> ` ile ayırabilirsin.
- Profil → Eski Ada kayıtlarını içe aktar ile güvendiğin bir `.sqlite` veya `.bak` dosyasını seç. 0.7.0 kayıtları genelde `%LOCALAPPDATA%\Ada\ada.sqlite` içinde bulunur. En fazla 64 MB ve 10.000 kayıt kabul edilir. Aynı zaman, tür, rol ve metne sahip kayıtlar tekrar eklenmez. Ayarlar ve anahtarlar aktarılmaz.
- **Ctrl + Alt + F10** kullanılabiliyorsa F8 kısayoluna ek olarak durdurma işlevi görür.

## Model ve veri tercihleri

Yerel komutlar ile Türkçe Vosk ses tanıma anahtarsız çalışır. **Hey Ada** seçeneği o oturumda mikrofonu yerel olarak dinler. Ayarlar → Ses ve mikrofon bölümünden giriş aygıtı, hassasiyet, konuşma hızı, ses düzeyi ve perdeyi seç. Yerel İlkiz sesi varsayılandır. Yüklü Türkçe Windows sesleri de seçilebilir. Vosk + Whisper seçimi anlaşılmayan, en fazla sekiz saniyelik yerel komutlarda düzeltme önerebilir. Sesli komutları önce düzenle seçeneği yalnız yerel konuşma tanımayı etkiler.

Ayarlar’da OpenAI, Gemini, Claude, OpenRouter, Ollama veya LM Studio seçebilirsin. **Modelleri bul** ile listeyi getir veya tam adı gir. **Bağlantıyı kaydet** seçimini saklar. Modelin görüntü desteği ekran analizi için gereklidir. Ollama için 11434 ve LM Studio için 1234 portunda uygulamanın kendi yerel sunucusu açık olmalıdır. Genel amaçlı dil modeli pakete dahil değildir.

**Gemini Live** için Ayarlar’da Gemini seç, anahtarını kaydet ve mikrofonu aç. Görüntüyü de aktarmak için mikrofonu açmadan önce ekranı veya tek pencereyi seç. Canlı modda mikrofon sesi ve seçildiyse yaklaşık saniyede bir ekran karesi Google’a gider. Canlı model otomatik seçilir. Diğer modlarda metin ve paylaşıma açtığın görüntü görev adımlarında seçilen modele iletilir. Eski konuşmalar ve notlar varsayılan olarak gönderilmez. Oturum ve gizlilik bölümünden izin verirsen metin modeline profilin, son 10 sohbet kaydı ve son 20 nottan toplam en fazla 16.000 karakter eklenir. Durdurma, sağlayıcı değişikliği ve yeniden başlatma bu izni kapatır. Hassas eylemler için uygulamanın içindeki onay ekranını kullan.

API anahtarları Windows Kimlik Bilgisi Yöneticisi’nde sağlayıcı bazında tutulur. **Anahtarı unut** ile silebilirsin. Profil, sohbet, görevler, işlem geçmişi ve hafıza `%LOCALAPPDATA%\AdaStudio\ada.sqlite` içindedir. Mikrofon sesi ve ekran kareleri geçmişe yazılmaz. Uygulama ve kurulum paketi dijital imzasızdır.

## Kaynak ve derleme

`src` altında C# Windows ana uygulaması, `ui` altında WebGL, GLSL ve yerel arayüz, `Installer.cs` içinde kullanıcı hesabına kurulum kodu bulunur. .NET 9 SDK veya üstüyle PowerShell 7’de önce `.\restore.ps1`, ardından `.\build.ps1` çalıştır. Kaynak paketi indirilen modelleri ve kitaplıkları içermez. Yalnız uygulamayı derlemek için `.\build.ps1 -AppOnly` kullan. `Ada.exe --verify <boş-test-klasörü>` izole test veritabanıyla arayüzü, animasyonları ve Türkçe ses zincirini kontrol eder.

- [Freefall 0.3.1](https://github.com/walidboulanouar/freefall/tree/v0.3.1) içindeki piksel eşleme ve OpenAI uyumlu istek biçimi Ada’ya uyarlanmıştır. MIT lisansı `licenses/Freefall.txt` dosyasındadır.
- Türkçe ses için [Vosk 0.3.38](https://www.nuget.org/packages/Vosk/0.3.38) ve [vosk-model-small-tr-0.3](https://alphacephei.com/vosk/models) kullanılır. Apache 2.0 metni `licenses/Vosk-Apache.txt` içindedir.
- Microsoft WebView2 SDK lisans ve bildirimleri `licenses` klasöründedir.
