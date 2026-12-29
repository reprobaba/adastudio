## Yerel ses bileşenleri


- [Piper 2023.11.14-2](https://github.com/rhasspy/piper/releases/tag/2023.11.14-2) Windows x64, [Piper Phonemize](https://github.com/rhasspy/piper-phonemize), [ONNX Runtime 1.14](https://github.com/microsoft/onnxruntime/tree/v1.14.1), MIT. İlgili metinler bu klasörde.
- [İlkiz Türkçe ses modeli](https://huggingface.co/ilkeraktuna/piper-tts-tr-ilkiz-medium) · Yayıncının model kartında MIT. ONNX ağı ve model konfigürasyonu kullanılır.
- [eSpeak NG](https://github.com/espeak-ng/espeak-ng) DLL ve dil verileri, GNU GPL v3 metni gcc-libs-COPYING3.txt içinde. Piper ayrı bir süreçtir. [Piper kaynakları](https://github.com/rhasspy/piper/tree/2023.11.14-2). Kişisel geliştirme kopyası. Dış dağıtımdan önce DLL ve veri dosyalarının tam sürümlerini, karşılık gelen kaynak kodunu, ve ONNX üçüncü taraf bildirimlerini ayrıca doğrulayın.

- [whisper.cpp v1.8.2](https://github.com/ggml-org/whisper.cpp/releases/tag/v1.8.2), ggml ve [Whisper Base Q5_1](https://huggingface.co/ggerganov/whisper.cpp/blob/main/ggml-base-q5_1.bin). MIT metni ve atıflar Whisper.txt dosyasında. Windows x64 CLI ve dört CPU kütüphanesi yerel düzeltme önerilerinde kullanılır.

0.7.0 paketinden Türkçe ses için gerekmeyen libtashkeel_model.ort çıkarıldı. Özel kaynak deposunda çalıştırılabilir üçüncü taraf ikilileri, indirilen model ağırlıkları ve dağıtım paketleri bulunmaz. Test girdileri yalnızca sentetik İlkiz ses örnekleridir. Freefall lisansı Ada kodunun tümüne verilmiş bir lisans değildir.
