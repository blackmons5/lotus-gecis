# Lotus Geçiş

Windows’ta açık LotusMt2 ve Metin2 pencerelerini listeler. Seçilen pencerelerde **Space** basılı kalır. **1** tuşunun iki basışı arasındaki hedef süre **45 ms**’dir (22 ms basılı, 23 ms bırakılmış). Windows zamanlaması ve oyunun giriş işleme hızı gerçek aralığı etkileyebilir. Varsayılan pencere geçiş aralığı 5 saniyedir.

**[Son sürümü indir (LotusGecis.exe)](https://github.com/blackmons5/lotus-gecis/releases/latest/download/LotusGecis.exe)** · [Sürümler](https://github.com/blackmons5/lotus-gecis/releases)

## Kullanım

1. EXE’yi yazma izniniz olan bir klasöre kaydedin. Windows 10 veya 11 ve .NET Framework 4.8 önerilir.
2. Oyunları pencere modunda açın. Uygulamanın bulduğu pencereleri kontrol edin. İstemediğiniz pencerelerin işaretini kaldırın. Yeni algılanan oyunlar otomatik seçilir.
3. Oyun içi sohbeti kapatın. Önce **3 sn dene** ile kontrol edin. Devamlı kullanım için **F8** veya **Başlat** düğmesine basın. Durdurmak için tekrar **F8** kullanın.
4. Windows erişimi reddederse oyunla uygulamanın yetkilerini kontrol edin. Mümkünse ikisini de normal kullanıcı olarak açın. Oyun yönetici olarak çalışıyorsa normal bir uygulamanın iletileri engellenebilir.

Etkin oyun için ek klavye girdisi seçeneği varsayılan olarak açıktır. Bu seçenek açıkken program 1’e basmadan önce Space’in basılı olduğunu kontrol eder. Seçili oyunlar arasında geçiş yaparken Space’i bırakmaz. Oyun dışına çıkıldığında ek klavye girdisi bırakılır. Arka plandaki oyunlara pencere iletileri sürer. Her şeyi durdurmak için F8’e basın.

Bazı oyunlar arka planda bu iletileri işlemez. Testin başarılı görünmesi oyunun tuşlara tepki verdiğini garanti etmez. Sunucu kurallarını kontrol edin. Bu araç oyun korumalarını değiştirmez.

## Güncelleme

Sürüm 1.1.0 ile birlikte uygulama açılışta GitHub Releases üzerinden son kararlı sürümü kontrol eder. Kullanım sırasında yeni bir sürüm yayımlanırsa işlemi durdurup **Güncellemeleri denetle** düğmesine basın. **Güncelle** seçeneğini onayladıktan sonra dosya doğrulanır, eski EXE aynı klasörde `.bak` uzantısıyla saklanır ve uygulama kapanır. Aynı EXE’yi yeniden açın. 1.0.0 sürümünde güncelleme ekranı bulunmadığından ilk kurulum için yukarıdaki indirme bağlantısını kullanın.

Güncelleme için GitHub hesabı gerekmez. Sürüm ve indirme istekleri GitHub’a gider. Oyun başlıkları veya tuş bilgileri gönderilmez. Program yayıncı ve yükleyici hesaplarının kimliğini, sürümü, dosya boyutunu ve SHA-256 özetini denetler. Doğrulama GitHub’a ve yayıncı hesabına güvenir. EXE bağımsız bir kod imzası taşımaz.

## Derleme ve test

PowerShell ile proje kökünde çalıştırın.

```powershell
.\kaynak\derle.ps1
.\kaynak\test.ps1
```

Çıktı `dist\LotusGecis.exe` konumundadır. Testler iki gizli yerel pencere kullanır. Klavye girdisi ve ön plana alma testlerde taklit edilir. `.\kaynak\test.ps1 -Online` komutunu yalnızca yayımlanan derlemenin özgün dosyası hâlâ dist klasöründeyken çalıştırın.

## Yeni sürüm yayımlama

Yayıncı bilgisayarında Git, Git Credential Manager ve bu deponun sahibi olan GitHub hesabı gerekir. Kaynak dosyalarını düzenleyip test ettikten sonra sürüm numarasını artırın. Örneğin 1.1.0 sonrasında şu komutu kullanabilirsiniz.

```powershell
.\Yayinla.ps1 -Surum 1.1.1 -Notlar "Pencere geçişi düzeltildi."
```

Komut sürüm numarasını yazar, uygulamayı derler, testleri çalıştırır, listedeki kaynakları herkese açık main dalına gönderir ve EXE’yi GitHub Releases üzerinden yayımlar. Yeni bir kaynak dosyası eklediğinizde derleme ve yayınlama listelerini de güncelleyin. Yayınlama yarıda kalırsa GitHub Releases sayfasında taslak olup olmadığını kontrol edin. Arkadaşınıza yalnızca EXE’yi veya indirme bağlantısını gönderin.
