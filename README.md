# 3MF STL Dönüştürücü

Windows 10 (1809+) / Windows 11 için Türkçe masaüstü uygulaması. İnternet, Python, dilimleyici veya ek model dönüştürme yazılımı gerektirmez. .NET Framework 4.8 veya üzeri gerekir. Windows 11'de dahildir; eksikse kurulum programı bilgi verir.

## Kurulum ve kullanım

1. `dist/3MFSTL-Setup-1.0.0.exe` dosyasını çalıştırın. Kurulum kullanıcı hesabınıza yapılır, yönetici izni istemez.
2. Başlat menüsünden **3MF STL Dönüştürücü** uygulamasını açın.
3. **Dosya ekle** ile bir veya daha fazla `.3mf` seçin; dosyaları pencereye sürüklemek de mümkündür.
4. Çıktı klasörünü ve Binary ya da ASCII biçimini seçin. Genellikle Binary daha az yer kaplar.
5. **Dönüştür** düğmesine basın. **Klasörü aç** ile sonuçlara ulaşın. Hata ayrıntısı için ilgili satırı seçin.

Her 3MF dosyasının üretim listesindeki nesneleri, konumları korunarak tek STL dosyasına yazılır. Kaynak 3MF değiştirilmez. Mevcut STL dosyaları korunur; çakışmada `model (1).stl` gibi adlar üretilir. İşlem iptal edildiğinde mevcut dosyanın geçici çıktısı silinir; daha önce tamamlanan çıktılar kalır. Hatalı dosyadan sonra sıradaki dosyaya devam edilir.

Kurulumsuz kullanım için `dist/3MFSTL.exe` ve yanındaki `3MFSTL.exe.config` dosyasını aynı klasörde tutun. 3MF dosyalarını EXE üzerine sürükleyerek de listeye ekleyebilirsiniz. Kaldırma işlemi Windows Ayarlar → Uygulamalar üzerinden yapılır; oluşturduğunuz STL dosyaları silinmez.

## Biçim ve sınırlar

- Standart 3MF üçgen ağları, build listesi, iç içe bileşenler, döndürme/ölçek/öteleme ve aynalama desteklenir. Production uzantısının ayrı `.model` dosyalarına yaptığı başvurular okunur; şifreleme ve alternatif geometri desteklenmez.
- Micron, millimeter, centimeter, inch, foot ve meter birimleri **milimetreye** dönüştürülür. STL'nin kendi birim bilgisi yoktur: STL'yi içe aktardığınız programda **mm** seçin.
- Renk, doku, malzeme, yazıcı, tabla ve dilimleme ayarları STL'ye aktarılmaz. Desteklenmeyen zorunlu uzantılar açık bir hata ile reddedilir.
- Üretim listesindeki destek ve yüzey nesnelerinin ağları da aktarılır; STL bu nesnelerin destek/yüzey türünü saklamaz.
- Üçgen kabuklar bir araya getirilir; kesişen parçalar için Boolean birleştirme, delik kapatma veya ağ onarımı yapılmaz. Kaynak ağın hataları çıktıda kalabilir. Bu araç fiziksel baskı veya su geçirmez ağ garantisi vermez.
- Üçgen sınırı çıktı başına 10 milyon; açılmış XML parçası sınırı 128 MB, toplam okunan XML sınırı 512 MB; paket başına 20.000 dosya, en fazla 128 bileşen derinliği. Büyük dosyalar kullanılabilir RAM'e bağlıdır. Sınır aşıldığında yarım STL bırakılmaz.
- Paket içeriği diske açılmaz; XML DTD/harici kaynak erişimi kapalıdır. Dönüştürme sırasında ağ bağlantısı kurulmaz.
- Uygulama ve oluşturulan kurulum EXE'si kod imzalı değildir. Dağıtımcı olarak imzalama sertifikası kullanmak isterseniz son çıktıları ayrıca imzalayın.

## Kaynaktan derleme

C# kaynakları `src/`, testler `tests/`, Inno Setup betiği `installer.iss` içindedir. Çalışma zamanı bağımlılığı yalnızca .NET Framework 4.8'dir; NuGet paketi yoktur. Derleme Windows'un .NET Framework C# derleyicisini kullanır; .NET SDK/Visual Studio gerekmez.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
# Inno Setup farklı bir klasördeyse:
powershell -ExecutionPolicy Bypass -File .\build.ps1 -InnoCompiler 'C:\Program Files\Inno Setup 7\ISCC.exe'
# Yalnızca uygulama ve testler:
powershell -ExecutionPolicy Bypass -File .\build.ps1 -SkipInstaller
# Arayüz ve gerçek dosya dönüştürme testi (önce derleyin):
.\build\ConverterTests.exe --ui
```

`build.ps1` uygulamayı derler, dönüştürme testlerini çalıştırır, sonra `installer.iss` dosyasını ISCC ile derler. Test hatasında kurulum derlemesini durdurur. Kurulum betiği Inno Setup 6/7 sözdizimini kullanır; teslim edilen EXE Inno Setup 7.1.1 ile üretilmiştir. Inno Setup'ı [resmî kaynaktan](https://jrsoftware.org/inno-setup/downloads) edinebilirsiniz; derleyicinin kullanım lisansı için aynı sitenin lisans koşullarını inceleyin. Derleyici ve üçüncü taraf araçlar uygulamanın içine eklenmez.

Ölçü, dönüşüm ve paket okuma uygulaması [3MF Core şartnamesi](https://github.com/3MFConsortium/spec_core/blob/master/3MF%20Core%20Specification.md) ile [Production uzantısını](https://github.com/3MFConsortium/spec_production/blob/master/3MF%20Production%20Extension.md) temel alır. Bu program resmî 3MF uygunluk sertifikasına sahip değildir. Kurulum derlemesi için [ISCC belgeleri](https://jrsoftware.org/inno-setup/documentation/topic_compilercmdline.htm) esas alınmıştır.

`samples/20mm-kup.3mf` kapalı, 12 üçgenli 20 × 20 × 20 mm kontrol modelidir. Testler bağımsız STL okuyucusuyla boyut, üçgen sayısı, yön ve dosya yapısını kontrol eder. Ayrıntılı doğrulama kaydı kaynak paketindeki `DOGRULAMA.md` içindedir.

## Lisans

Uygulama MIT lisansıyla dağıtılır. Kurulum motoru Inno Setup lisansına tabidir. Dağıtım dosyalarına [MIT lisans metni](LICENSE) ve [Inno Setup bildirimi](THIRD-PARTY-NOTICES.txt) eklenir.
