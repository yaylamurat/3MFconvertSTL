# Doğrulama kaydı — 10 Aralık 2026

Sürüm: **1.0.0**. C# / Windows Forms uygulaması, .NET Framework 4.8 çalışma zamanı hedefi, AnyCPU. Kurulum derleyicisi: **Inno Setup 7.1.1 x64**. Derleyici resmî GitHub dağıtımından alındı; çalıştırılmadan önce Authenticode imzası `Valid`, yayıncı `Pyrsys B.V.` olarak doğrulandı.

## Dönüştürme — 37 test geçti, 0 hata

`powershell -ExecutionPolicy Bypass -File .\build.ps1`

- Kapalı 20 mm küp: 12 üçgen, binary STL uzunluğu 684 bayt, her eksende 0–20 mm, pozitif hacim 8.000 mm³.
- Binary dosya başlığı/uzunluğu, üçgen sayısı, köşeler, yüz normal vektörleri ve yönleri bağımsız test okuyucusuyla kontrol edildi. ASCII çıktıda 12 yüz ve 36 köşe doğrulandı; koordinatlar binary çıktıyla karşılaştırıldı.
- Altı ölçü birimi, ötelemenin birimle ölçeklenmesi, iç içe bileşenler, sırası değiştirilemeyen dönüşümler, aynalama ve pozitif hacim doğrulandı.
- Üretim listesinde kullanılan nesneler, tekrarlanan örnekler, üretim dışı kayıt, destek/yüzey ağları, farklı kök dosya yolu, Production uzantısında ayrı model dosyası ve farklı alt model birimi kontrol edildi.
- Türkçe yerel ayar ve Türkçe/boşluk içeren dosya yolları denendi. Çakışan dosyalarda numaralandırma ve mevcut verinin korunması doğrulandı.
- Geçersiz üçgen/nesne başvurusu, döngü, bilinmeyen zorunlu uzantı, birim, NaN, float taşması, bozuk/tekil matris, boş üretim listesi, DTD/harici XML varlığı, paket dışına çıkan yol, bozuk ZIP ve yinelenen ZIP yolu reddedildi.
- İşlem öncesi ve üçgen yazımı sırasında iptal kontrol edildi. Kısmi STL ve geçici dosya bırakılmadığı doğrulandı.

## Arayüz — geçti

`build\ConverterTests.exe --ui`

Gerçek Windows Forms olay döngüsünde dosya ekleme, yinelenen/geçersiz dosya eleme, varsayılan biçim, arka planda toplu dönüştürme, bozuk dosya sonrası devam, başarı/hata durumu, ASCII seçimi ve çakışan çıktı adı kontrol edildi. Varsayılan/minimum pencere boyutlarında çizim görüntüleri incelendi. Çıktı biçimi seçimi ve üretilen dosyanın biçimi işlevsel olarak doğrulandı.

## Kurulum ve kaldırma — geçti

`powershell -ExecutionPolicy Bypass -File .\tests\installer-smoke.ps1`

Son kurulum EXE'si proje altında benzersiz bir test klasörüne sessizce kuruldu. Uygulama, yapılandırma, kullanım belgesi, örnek model ve kaldırıcı dosyaları doğrulandı. Kurulan uygulamanın SHA-256 değeri dağıtılan EXE ile eşleşti. Kurulan EXE açıldı ve Windows input-idle durumuna ulaştı. Ardından kapatıldı, sessizce kaldırıldı; uygulama dosyasının ve kullanıcıya ait kaldırma kayıt anahtarının silindiği doğrulandı. Mevcut aynı AppId ile kurulum varsa test onu değiştirmeden durur.

## Teslim edilen dosyalar

- `dist/3MFSTL-Setup-1.0.0.exe`: kurulabilir paket.
- `dist/3MFSTL.exe` ve `dist/3MFSTL.exe.config`: kurulumsuz uygulama.
- `dist/3MFSTL-Kaynak-1.0.0.zip`: kaynaklar, testler, örnek model, derleme/kurulum betikleri ve belgeler.
- `dist/SHA256SUMS.txt`: teslim dosyalarının sağlama toplamları.

Bu kayıt hazırlanırken uygulama SHA-256: `2F68D8E434093C45D259CEDC5FCF565102EB3FD7DE7A8352B36AD0BDE13F8145`.

Kurulum SHA-256: `CB0C987079E1F8BF1352E5914D97850C9EB3C2DFC0437FAC755F7F5177E88C78`.

## Kontrolün sınırları

Kullanıcıya ait örnek 3MF sağlanmadı; denemeler üretilen kontrol modelleriyle yapıldı. Her üreticinin tüm 3MF uzantıları, çok büyük gerçek modeller, farklı Windows/DPI/ekran okuyucu kombinasyonları veya fiziksel baskı doğrulanmadı. Örtüşen katıların Boolean birleştirmesi ve ağ onarımı uygulanmaz. Uygulama ve kurulum EXE'si kod imzasızdır. Ayrıntılı biçim sınırları ve kaynak bağlantıları README.md içindedir.
