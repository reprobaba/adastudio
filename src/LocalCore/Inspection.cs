using System;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Globalization;
using Windows.Storage.Streams;
using Microsoft.VisualBasic.Devices;
using System.Windows.Forms;

namespace AdaStudio.LocalCore;
internal static class Inspection
{
    public static async Task<string> Text(byte[] jpeg,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if(jpeg==null||jpeg.Length==0||jpeg.Length>8000000)throw new InvalidDataException("Görüntü okunamadı.");
        var engine=OcrEngine.TryCreateFromLanguage(new Language("tr-TR"))??OcrEngine.TryCreateFromUserProfileLanguages()
            ??OcrEngine.AvailableRecognizerLanguages.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault(x=>x!=null);
        if(engine==null)throw new InvalidOperationException("Windows dil ayarlarında metin tanıma paketini yükle.");
        using var stream=new InMemoryRandomAccessStream();
        using(var writer=new DataWriter(stream)){writer.WriteBytes(jpeg);var write=writer.StoreAsync();await App.WaitFor(write,ct);write.GetResults();writer.DetachStream();}
        stream.Seek(0);
        var decode=BitmapDecoder.CreateAsync(stream);await App.WaitFor(decode,ct);var decoder=decode.GetResults();
        if(decoder.PixelWidth>4096||decoder.PixelHeight>4096)throw new InvalidDataException("Görüntü çok büyük.");
        var read=decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore);await App.WaitFor(read,ct);using var bitmap=read.GetResults();
        var recognize=engine.RecognizeAsync(bitmap);await App.WaitFor(recognize,ct);var result=recognize.GetResults();
        string text=string.Join("\n",result.Lines.Select(x=>x.Text.Trim()).Where(x=>x.Length!=0));
        return text.Length>6000?text.Substring(0,6000)+"…":text;
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    public static string SystemInfo(string field)
    {
        if(field=="uptime"){
            var span=TimeSpan.FromMilliseconds((long)GetTickCount64());
            return "Windows’un son başlangıcından beri "+(span.Days>0?span.Days+" gün, ":"")+span.Hours+" saat "+span.Minutes+" dakika geçti.";
        }
        var pc=new ComputerInfo();
        static string Size(double n)=>(n/1073741824d).ToString("N1",Local.Turkish)+" GB";
        if(field=="memory")return Size(pc.TotalPhysicalMemory-pc.AvailablePhysicalMemory)+" kullanılıyor. Toplam bellek "+Size(pc.TotalPhysicalMemory)+".";
        if(field=="disk"){
            var d=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
            return "Windows sürücüsünde "+Size(d.AvailableFreeSpace)+" boş alan var. Toplam "+Size(d.TotalSize)+".";
        }
        if(field=="battery"){
            var p=SystemInformation.PowerStatus;
            if(p.BatteryChargeStatus==BatteryChargeStatus.Unknown||p.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery)
                ||p.BatteryLifePercent<0||p.BatteryLifePercent>1)return "Windows bu bilgisayarda pil bilgisi bildirmiyor.";
            return "Pil yüzde "+Math.Round(p.BatteryLifePercent*100)+(p.PowerLineStatus==PowerLineStatus.Online?". Güç kablosu takılı.":".");
        }
        return "Windows "+(Environment.OSVersion.Version.Build>=22000?"11":"10")+" · "+Environment.OSVersion.Version.Build+" · x64\n"+Environment.ProcessorCount+" mantıksal işlemci · "+Size(pc.TotalPhysicalMemory)+" RAM";
    }
}
