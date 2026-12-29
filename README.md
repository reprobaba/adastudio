# Ada Studio 1.6.0

Windows için Türkçe sesli masaüstü asistanı. Bu sürüm WPF, WebView2 ve yerel Vosk ses tanımayı kullanır. Gemini Live ile seçilen pencere veya ekran üzerinden sesli komutları işleyebilir.

## 1.6.0 ile gelenler

Ada Studio 1.5.2’nin canlı paylaşım, otomatik bilgisayar denetimi ve YouTube akışlarına Ada 0.7.0’ın Türkçe komutları, üç dakikalık takip soruları, yerel ekran okuma ve gelişmiş ses seçenekleri eklendi. WPF ve WebView2 tabanlı Studio uygulaması korunuyor. Türkçe komut kaynakları ve uyarlamalar `src/LocalCore` altında.

- “Neler yapabiliyorsun?” ile rehberi aç. Bir örneği seçtiğinde yalnızca giriş alanına kopyalanır.
- “Yirmi beş artı yedi” dedikten sonra “Bunun yüzde 25’i kaç?” diye sor. “Bilgisayar ne zamandır açık?” sorusundan sonra “Peki ya disk?” de çalışır.
- “Notlarımda prova ara” veya “Görevlerimde sunum bul” son 20 eşleşmeyi gösterir. Profil sayfasından eski bir Ada kayıt dosyası seçebilirsin.
- Ayarlar’da İlkiz veya yüklü bir Türkçe Windows sesi seç. Vosk varsayılandır. Whisper çevrimdışı ikinci görüş sunar. Öneri kendiliğinden çalışmaz.
- Oturum ve gizlilik bölümünden profilini, son mesajlarını ve notlarını metin modeline eklemeye izin verebilirsin. Başlangıçta kapalıdır.

## Windows x64 üzerinde derleme

Windows 10 veya 11, .NET Framework 4.8, .NET SDK 9 veya üzeri ve Microsoft Edge WebView2 Runtime gerekir. Proje klasöründe PowerShell 7 ile çalıştır.

```powershell
.\restore.ps1
.\build.ps1
.\bin\Ada.exe
```

İlk komut WebView2 kitaplıklarını, Vosk, Piper, İlkiz ve Whisper bileşenlerini indirir ve dosyaların SHA-256 değerlerini doğrular. İndirilen paketler `.packages` klasöründe tutulur. Derleme, tek dosyalık `Ada.exe` başlatıcısını, taşınabilir `Ada-Windows.zip` paketini ve `Ada-Kurulum.exe` yükleyicisini oluşturur. Yalnızca uygulamayı derlemek için `.\build.ps1 -AppOnly` kullan.

Ses bileşenlerinin boyutları ve SHA-256 değerleri `scripts/voice-assets.json` içinde sabittir. İlkiz için yayıncının güncel 7.676 baytlık yapılandırması kullanılır. 0.7.0 listesindeki 4.886 baytlık JSON farklıdır. Model ağırlıklarının özetleri aynıdır. Uygulama ses araçlarını çalıştırmadan önce ilgili bileşenleri yeniden doğrular.

## Kullanım

- **Yerel komutlar** için API anahtarı gerekmez. Örneğin “Ada, not defterini aç” veya “YouTube’da İstanbul metro haritası ara” diyebilirsin.
- **Gemini Live** için anahtarını uygulamanın Ayarlar sayfasına gir. Önce paylaşmak istediğin pencereyi seç ve mikrofonu aç. Ses ve seçtiğin görüntü Gemini’ye iletilir.
- **Bilgisayar** sayfasından otomatik kontrolü kapatabilir veya bir komutun adımlarını çalıştırmadan inceleyebilirsin.
- Kullanım, izinler ve veri saklama ayrıntıları [OKU.md](OKU.md) dosyasında yer alır. Üçüncü taraf lisansları [licenses](licenses/) klasöründedir.

## Testler

Uygulamayı ayrı bir test profiliyle başlatmak için aşağıdaki komutu kullan. Test, örnek pencerelerde arayüzü ve komut akışını doğrular. Gemini Live istekleri çevrimdışı olarak canlandırılır.

```powershell
$test = Join-Path $env:TEMP ("AdaTest-" + [guid]::NewGuid())
Start-Process .\bin\Ada.exe -ArgumentList @('--verify', ('"' + $test + '"')) -Wait -WindowStyle Hidden
Get-Content (Join-Path $test 'run.txt')
```

API anahtarlarını, kişisel ayarları ve test profillerini Git deposuna ekleme.
