# AI kullanım kaydı

## 27 Kasım 2026 — İlk Windows sürümü

**Araç:** ChatGPT içindeki Codex.

**Kullanıcının kararları:** Web servislerine dosya yüklemek yerine yerel bir dosya dönüştürücü geliştirme fikri; ilk hedef Windows; ileride Ubuntu ve macOS desteği isteği. Kullanım örnekleri PDF → Word ve PowerPoint → PDF olarak belirtildi.

**AI’ın katkısı:** C# WPF arayüzünü ve arayüzden bağımsız dönüşüm servisini oluşturdu. İlk uygulama kapsamını Word/PowerPoint → PDF olarak daralttı. LibreOffice komut satırı entegrasyonu, dosya kuyruğu, iptal, zaman aşımı, mevcut çıktıları koruma ve dokümantasyon kodunu yazdı.

**Teknik dayanaklar:**
- https://help.libreoffice.org/latest/en-US/text/shared/guide/start_parameters.html
- https://support.microsoft.com/en-au/word/opening-pdfs-in-word

**Kapsam sınırı:** PDF → Word henüz uygulanmadı. İlk kodlar AI tarafından üretildi; kullanıcının bunları henüz incelemiş veya test etmiş olduğu iddia edilmez.

**Doğrulama:** .NET 10.0.401 ile Release derlemesi başarılı; 0 hata, 0 uyarı. Gerçek LibreOffice dönüşümü ve arayüzün görsel kontrolü henüz yapılmadı. LibreOffice standart kurulum konumlarında bulunamadı. Bu kayıt çalışma zamanında bütün özelliklerin doğrulandığı anlamına gelmez.

## 27 Kasım 2026 — Windows derlemesi ve kaynak kod incelemesi

**Araç:** ChatGPT içindeki Codex.

**Kullanıcının yönlendirmesi:** Windows ile ilerle, önce mevcut projeyi derle ve C# öğrenimine uygun küçük adımlarla çalış. AI destekli çalışmaları bu dosyaya kaydet.

**AI’ın katkısı:** README, önceki kullanım kaydı, WPF arayüzü ve dönüşüm servisi incelendi. Dosya listesinden LibreOffice çağrısına ve PDF’nin çıktı klasörüne kopyalanmasına kadar olan akış açıklandı. Bu oturumdaki dosya değişikliği bu kayıtla sınırlı kaldı.

**Doğrulama:** Windows’ta .NET SDK 10.0.401 ile `dotnet build .\FileConverter.sln --nologo` çalıştırıldı. İlk deneme Windows SDK dizinine erişim kısıtı nedeniyle durdu. SDK erişimiyle yapılan tekrar denemesinde iki proje de Debug yapılandırmasında 0 hata ve 0 uyarıyla derlendi. LibreOffice standart kurulum konumlarında ve PATH’te bulunamadı. Bu oturumda WPF penceresi açılmadı ve gerçek PDF dönüşümü çalıştırılmadı.

**Açık işler:** Örnek Word ve PowerPoint belgeleriyle çıktı, dosya adı çakışması ve iptal davranışını doğrulamak. Seçilen çıktı klasörü ve LibreOffice yolunun kalıcı kaydı ile PDF → Word desteği henüz uygulanmadı.

## 27 Kasım 2026 — LibreOffice'siz dönüşüm ve mimari incelemesi

**Araç** — ChatGPT içindeki Codex.

**Kullanıcının katkısı** — LibreOffice bağımlılığını kaldırdı ve dönüştürme kodunu tasarım desenleri ile SOLID ilkelerine göre yeniden düzenledi.

**AI katkısı** — README, WPF giriş noktaları, Core dönüştürücüleri, servisler ve testler incelendi. Dönüştürücü seçimi Strategy, ortak işlem akışı Template Method, servis kurulumu Builder ve bağımlılık aktarımı açısından değerlendirildi. İnceleme kapsamında bu kayıt güncellendi.

**Doğrulama** — .NET SDK 10.0.401 ile Windows'ta `dotnet build FileConverter.sln -t:Rebuild` başarılı oldu. İlk deneme Windows SDK dizini erişimine takıldı, izinli tekrar 0 hata ve 36 NuGet uyarısıyla tamamlandı. Uyarılar ImageSharp 3.1.12 için altı ayrı güvenlik duyurusundan geliyor ve projeler ile derleme aşamalarında tekrarlanıyor. `dotnet test tests/FileConverter.Core.Tests/FileConverter.Core.Tests.csproj --no-build` ile 9 testin tamamı geçti. WPF penceresi ve PPTX çıktısı çalışırken incelenmedi.

**Bulgular** — Güncel dönüşüm kodu LibreOffice çalıştırmıyor. DOCX ve PPTX içeriği yeni bir PDF düzeninde çiziliyor. PPTX için otomatik test eksik. Görselden JPG, PNG ve WebP üretme desteği Core katmanında bulunuyor. WPF dönüşüm akışında hedef PDF olarak seçiliyor. Dönüşüm servisi yeni stratejilerle genişletilebiliyor, fakat kayıt defteri aynı biçim çiftinde ilk eşleşeni seçiyor. Çıktı adı denetimi dosyayı ayırmadığı için paralel dönüşümlerde aynı yol seçilebilir.

**Sonraki küçük adım** — ImageSharp güncellemesini uyumluluk ve lisans koşullarıyla birlikte değerlendirip derleme ve testleri tekrar çalıştırmak. Ardından basit bir PPTX dönüşüm testi eklemek ve README'de belge düzeni sınırlarını belirtmek.


## 27 Kasım 2026 — ImageSharp güvenlik değerlendirmesi, PPTX testi ve eşzamanlı çıktı çakışması düzeltmesi

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** Önce mevcut durumu derleme ve testlerle doğrula; ardından sırasıyla (1) ImageSharp güvenlik/lisans/PdfSharpCore uyumluluğunu değerlendir, (2) kodla üretilen basit bir PPTX → PDF testi ekleyip README'de belge düzeni sınırını belirt, (3) `ReserveUniqueOutputPath` eşzamanlı çıktı çakışmasını mevcut dosyaları koruyup yalnızca ilgili işlemin çıktısını temizleyecek şekilde düzelt ve paralel test ekle.

**AI katkısı:**
- `dotnet list FileConverter.sln package --vulnerable --include-transitive`, NuGet sürüm listesi ve Six Labors sürüm/lisans notları incelendi. `3.1.12` üzerindeki 6 duyurunun (`GHSA-v76p-62qx-wwq2`, `GHSA-gwg2-r3hj-4w44`, `GHSA-j3p4-wp97-rph4`, `GHSA-j9gm-c75j-xc9q`, `GHSA-wmxv-xphr-5c9g`, `GHSA-jjfr-hcj7-qf5w`) `3.2.0`/`3.2.1` ve `4.1.2+`/`4.1.4` sürümlerinde kapatıldığı, ancak `3.2.0+` ve `4.x` sürümlerinin doğrudan paket referanslarında `Release` derlemelerini geçerli bir Six Labors lisans anahtarı olmadan durdurduğu doğrulandı. Lisans kararı gerektirdiği için `3.1.12` sürümü değiştirilmedi ve seçenekler raporlandı.
- `tests/FileConverter.Core.Tests/DocumentConversionTests.cs` içine OpenXML ile tek slaytlı PPTX üreten `PptxToPdf_ConvertsSingleSlidePresentationToSinglePagePdf` testi eklendi; `README.md` içine DOCX/PPTX içeriğinin yeni PDF düzeninde yeniden çizildiğine dair açık not eklendi.
- `src/FileConverter.Core/Infrastructure/PathValidationHelper.cs` içindeki `ReserveUniqueOutputPath` metodu `File.Exists` yerine işletim sistemi düzeyinde atomik `FileMode.CreateNew` rezervasyonu kullanacak şekilde güncellendi ve ortak `TryDeleteFile` yardımcısı eklendi.
- `src/FileConverter.Core/Converters/DocumentConverterBase.cs` ve `src/FileConverter.Core/Services/PdfSharpOperationsService.cs` (`MergeInternal`, `SplitInternal`) yalnızca kendi rezerve ettikleri çıktıları hata/iptal durumunda silecek şekilde düzenlendi; `ParallelConversions_WithSameOutputBaseName_ProduceDistinctFilesAndPreserveExisting` ve `FailedConversion_CleansUpOnlyItsOwnReservedFileAndPreservesExisting` testleri eklendi.

**Doğrulama:** Windows'ta .NET SDK 10.0.401 ile başlangıçta 0 hata / 9 test geçti doğrulandı. Değişiklikler sonrasında `dotnet build FileConverter.sln --no-restore` (Debug), `dotnet test FileConverter.sln --no-build --verbosity normal` ve `dotnet build FileConverter.sln -c Release --no-restore` çalıştırıldı: Debug ve Release derlemeleri 0 hatayla tamamlandı (yalnızca `SixLabors.ImageSharp 3.1.12` kaynaklı bilinen NuGet güvenlik uyarıları mevcut, C# derleyici uyarısı 0); **12/12 birim testi geçti**.

**Açık konular:**
- `SixLabors.ImageSharp` için lisans/paket kararı (ücretsiz Six Labors Community Key ile `3.2.1`/`4.1.4` güncellemesi veya MIT lisanslı alternatif görsel + PDF motoru değerlendirmesi).
- WPF penceresinde görsel hedef biçimi seçimi, `DocumentConverterRegistry` öncelik/override davranışı, ayarların kalıcı kaydı ve gerçek belgelerle WPF görsel kontrolü ayrı geliştirmeler olarak bırakıldı.


## 27 Kasım 2026 — Tamamen ücretsiz MIT paketlerine geçiş (`PDFsharp 6.2.4` + `SkiaSharp 4.158.0`)

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** Lisans anahtarı gerektirmeyen ücretsiz seçenekle devam edilmesi istendi.

**AI katkısı:**
- `SixLabors.ImageSharp` ve `PdfSharpCore` paketleri kaldırılıp tamamı MIT lisanslı **`PDFsharp 6.2.4`**, **`SkiaSharp 4.158.0`** ve geçişli güvenlik uyarılarını kapatmak için **`System.Security.Cryptography.Pkcs 11.0.0`** paketlerine geçildi. *(Not: `PDFsharp 6.5.0` çalışma zamanında `PdfSharpLicense.CheckLicense()` denetimi yaptığı için lisans anahtarsız saf MIT sürüm olan `6.2.4` seçildi.)*
- Artık gerekmeyen `ImageSharp3ImageSource.cs` adaptörü kaldırıldı; yerine `SkiaSharp` ile EXIF yön düzeltmesi ve PNG/JPG/WEBP kodlamasını yapan [SkiaImageHelper.cs](src/FileConverter.Core/Infrastructure/SkiaImageHelper.cs) eklendi.
- `SystemFontResolver`, `PdfPageWriter`, tüm dönüştürücüler, `PdfSharpOperationsService` ve birim testleri `PdfSharp.*` + `SkiaSharp` API'lerine güncellendi. `IDocumentConverter`, `IDocumentConversionService`, `IPdfOperationsService` ve WPF (`MainWindow`) arayüz kodlarında hiçbir sözleşme değişikliği gerekmedi.
- `README.md` yeni MIT paket listesine göre güncellendi.

**Doğrulama:**
- `dotnet build FileConverter.sln` (Debug) → **0 hata, 0 uyarı**.
- `dotnet build FileConverter.sln -c Release --no-restore` (Release) → **0 hata, 0 uyarı**.
- `dotnet test FileConverter.sln --no-build --verbosity normal` → **12/12 test geçti** (`1,39 sn`).
- `dotnet list FileConverter.sln package --vulnerable --include-transitive` → **3 projenin tamamında 0 güvenlik açığı**.

**Açık konular:**
- Linux/Ubuntu dağıtımına geçildiğinde `SkiaSharp.NativeAssets.Linux.NoDependencies` paketinin eklenmesi gerekecek (Windows ve macOS yerel kütüphaneleri `SkiaSharp` ile hazır gelir).
- WPF penceresinde görsel hedef biçimi seçimi, `DocumentConverterRegistry` öncelik/override davranışı, ayarların kalıcı kaydı ve gerçek belgelerle WPF görsel kontrolü ayrı geliştirmeler olarak bırakıldı.


## 27 Kasım 2026 — Koordinat tabanlı PPTX görsel çizim motoru iyileştirmesi

**Araç:** Google Antigravity.

**Kullanıcının geri bildirimi:** Gerçek PPTX → PDF testinde metin dışındaki öğelerin (şekiller, arka planlar, tablolar, konumlandırılmış görseller) büyük ölçüde kaybolduğu bildirildi.

**AI katkısı:**
- [PptxColorResolver.cs](src/FileConverter.Core/Converters/Pptx/PptxColorResolver.cs) eklendi: Tema renk şemasını (`ThemePart`), HEX/sistem/şema renklerini ve ton/parlaklık/saydamlık (`tint`, `shade`, `lumMod`, `lumOff`, `alpha`) değiştiricilerini çözümler.
- [PptxSlideRenderer.cs](src/FileConverter.Core/Converters/Pptx/PptxSlideRenderer.cs) eklendi: Slaytları düz madde listesi yerine gerçek EMU → PDF puan (`1 pt = 12700 EMU`) koordinatlarıyla çizer. Slayt arka planları, `SlideMaster`/`SlideLayout` dekoratif öğeleri, `GroupShape` içi koordinat dönüşümleri, şekil dolgu/kenarlıkları (`rect`, `roundRect`, `ellipse`, `triangle`, `rightArrow`, `line`), konumlandırılmış `Picture` görselleri, bağlantı çizgileri (`ConnectionShape`), PowerPoint tabloları (`GraphicFrame` → `Drawing.Table`), temel grafik çubuk çizimi (`ChartPart`) ve SmartArt düğümleri (`DiagramDataPart`) eklendi.
- [PptxToPdfConverter.cs](src/FileConverter.Core/Converters/Pptx/PptxToPdfConverter.cs) her slayt için `Presentation.SlideSize` boyutlarını (ör. 16:9 `960 × 540 pt`) birebir PDF sayfası boyutu olarak kullanacak şekilde güncellendi.
- [DocumentConversionTests.cs](tests/FileConverter.Core.Tests/DocumentConversionTests.cs) içine şekil, görsel, tablo, arka plan ve 16:9 sayfa boyutunu doğrulayan `PptxToPdf_RendersPositionedShapesImageTableAndPreservesSlideSize` testi eklendi.

**Doğrulama:**
- `dotnet build FileConverter.sln --no-restore` (Debug) → **0 hata, 0 uyarı**.
- `dotnet build FileConverter.sln -c Release --no-restore` (Release) → **0 hata, 0 uyarı**.
- `dotnet test FileConverter.sln --no-build --verbosity normal` → **13/13 test geçti** (`1,32 sn`).

**Açık konular:**
- Kullanıcının aynı gerçek `.pptx` dosyasıyla güncellenmiş çıktıyı tekrar görsel olarak kontrol etmesi.
- Karmaşık özel vektör şekilleri (serbest çizim `custGeom`), 3D efektler, gölgeler veya WMF/EMF/SVG vektör görselleri saf OpenXML çiziminde sınırlı kalmaya devam edebilir; birebir PowerPoint kalitesi gerekiyorsa ileride isteğe bağlı yüksek sadakatli bir `IDocumentConverter` stratejisi eklenebilir.


## 27 Kasım 2026 — WPF modern arayüz (Adım 1-2) ve uygulama simgesi (`app.ico`)

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** Önce ilk 2 UI iyileştirmesini (modern buton/kart stilleri ve etkileşimli sürükle-bırak alanı) ekle, diğerlerini sonraki adımlar için sakla ve uygulamaya özel uygulama simgesi (`.ico`) tanımla.

**AI katkısı:**
- `src/FileConverter.Windows/Assets/app.ico` (16x16, 32x32, 48x48, 256x256 çoklu çözünürlüklü PNG-in-ICO) oluşturuldu ve [FileConverter.Windows.csproj](src/FileConverter.Windows/FileConverter.Windows.csproj) içine `<ApplicationIcon>` ile `<Resource>` olarak bağlandı.
- [App.xaml](src/FileConverter.Windows/App.xaml) içine merkezi renk fırçaları, yumuşak gölgeli `CardBorderStyle`, `ControlTemplate` tabanlı yuvarlatılmış `PrimaryButtonStyle`, `SecondaryButtonStyle`, `DangerButtonStyle` (Hover/Pressed/Disabled tetikleyicili) ve `FormatBadgeStyle` eklendi.
- [MainWindow.xaml](src/FileConverter.Windows/MainWindow.xaml) ve [MainWindow.xaml.cs](src/FileConverter.Windows/MainWindow.xaml.cs) güncellendi: pencere simgesi (`Icon="Assets/app.ico"`), başlık ikonu, kesikli çerçeveli etkileşimli sürükle-bırak alanı (`OnDragEnter`/`OnDragLeave`/`SetDropHighlight`), renkli uzantı rozetleri ve kart tabanlı yerleşim eklendi.

**Doğrulama:**
- `dotnet build FileConverter.sln --no-restore` (Debug) → **0 hata, 0 uyarı**.
- `dotnet build FileConverter.sln -c Release --no-restore` (Release) → **0 hata, 0 uyarı**.
- `dotnet test FileConverter.sln --no-build --verbosity normal` → **13/13 test geçti** (`0,98 sn`).

**Sonraki UI adımları (akılda tutulanlar):** Zengin dosya listesi satırları (dosya türü rozeti, boyut, renkli durum etiketi, satır silme/açma ve boş durum görünümü), ilerleme çubuğu (`ProgressBar`) ve isteğe bağlı Açık/Koyu tema anahtarı.


## 27 Kasım 2026 — Sol menü sekmeleri, Açık/Koyu tema ve kalıcı Ayarlar ekranı

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** İşlem türünün kolayca seçilebileceği bir menü sekmesi ile koyu mod ve varsayılan çıktı klasörü gibi tercihlerin yönetilebileceği Ayarlar sekmesi eklenmesi istendi.

**AI katkısı:**
- [LightTheme.xaml](src/FileConverter.Windows/Themes/LightTheme.xaml), [DarkTheme.xaml](src/FileConverter.Windows/Themes/DarkTheme.xaml) ve [ThemeManager.cs](src/FileConverter.Windows/Services/ThemeManager.cs) eklendi; [App.xaml](src/FileConverter.Windows/App.xaml) içindeki tüm fırçalar çalışma zamanında anında tema geçişi için `DynamicResource` kullanımına geçirildi.
- [AppSettings.cs](src/FileConverter.Windows/Models/AppSettings.cs) ve [JsonAppSettingsService.cs](src/FileConverter.Windows/Services/JsonAppSettingsService.cs) eklendi; tema, varsayılan çıktı klasörü ve dönüşüm sonrası klasörü otomatik açma ayarları `%LocalAppData%\FileConverter\settings.json` dosyasına otomatik kaydedilir.
- [MainWindow.xaml](src/FileConverter.Windows/MainWindow.xaml) ve [MainWindow.xaml.cs](src/FileConverter.Windows/MainWindow.xaml.cs) sol kenar menüsüne (Sidebar) taşındı: **Belge → PDF**, **Görsel Dönüştür** (`PNG`/`JPG`/`WEBP` seçici), **PDF Araçları** (**PDF Birleştir** ve **PDF Sayfalara Böl**) ve **Ayarlar** sekmeleri eklendi.

**Doğrulama:**
- `dotnet build FileConverter.sln --no-restore` (Debug) → **0 hata, 0 uyarı**.
- `dotnet build FileConverter.sln -c Release --no-restore` (Release) → **0 hata, 0 uyarı**.
- `dotnet test FileConverter.sln --no-build --verbosity normal` → **13/13 test geçti** (`1,00 sn`).


## 27 Kasım 2026 — Zengin dosya listesi satırları, boş durum görünümü ve ilerleme çubuğu

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** Önceki UI listesinden kalan tüm özelliklerin (zengin dosya satırları, dosya türü/durum rozetleri, satır içi aç/kaldır aksiyonları, boş durum ekranı, ilerleme çubuğu ve kompakt çıktı klasörü kartı) eklenmesi istendi.

**AI katkısı:**
- [ConversionItem.cs](src/FileConverter.Windows/Models/ConversionItem.cs) ayrı bir model dosyasına taşındı; `ConversionItemState` (`Pending`, `Running`, `Completed`, `Cancelled`, `Failed`), renkli dosya türü rozeti (`DOCX`/`PPTX`/Görsel/Metin), insan okunur dosya boyutu + klasör bilgisi, renkli durum rozetleri ve üretilen dosyayı doğrudan açma (`OutputPath` / `OpenOutputVisibility`) eklendi.
- [App.xaml](src/FileConverter.Windows/App.xaml), [LightTheme.xaml](src/FileConverter.Windows/Themes/LightTheme.xaml) ve [DarkTheme.xaml](src/FileConverter.Windows/Themes/DarkTheme.xaml) içine `ModernProgressBarStyle`, `RowActionButtonStyle`, kart görünümlü `ListBoxItem` şablonu ve ilerleme çubuğu/boş durum tema fırçaları eklendi.
- [MainWindow.xaml](src/FileConverter.Windows/MainWindow.xaml) ve [MainWindow.xaml.cs](src/FileConverter.Windows/MainWindow.xaml.cs) içine `DataTemplate` tabanlı zengin dosya listesi, boş durum (*Empty State*) paneli, satır bazında **Aç** / **✕ (Kaldır)** butonları, toplu dönüşüm **ProgressBar** göstergesi ve **Değiştir** + **Klasörü aç** butonlarını yan yana tutan kompakt çıktı kartı eklendi.

**Doğrulama:**
- `dotnet build FileConverter.sln --no-restore` (Debug) → **0 hata, 0 uyarı**.
- `dotnet build FileConverter.sln -c Release --no-restore` (Release) → **0 hata, 0 uyarı**.
- `dotnet test FileConverter.sln --no-build --verbosity normal` → **13/13 test geçti** (`1,07 sn`).


## 27 Kasım 2026 — WPF UI katmanı SOLID iyileştirmesi (SRP & DIP refactoring)

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** SOLID ve Design Patterns incelemesinde tespit edilen 3 UI katmanı esnetmesinin (`IPlatformServices.OpenFile`, `IThemeService`, `ViewModels` ayrımı ve `MainWindow` parçalama) giderilmesi istendi.

**AI katkısı:**
- [IPlatformServices.cs](src/FileConverter.Core/Abstractions/IPlatformServices.cs) arayüzüne `OpenFile(string filePath)` eklendi ve `WindowsPlatformServices`, `LinuxPlatformServices`, `MacOsPlatformServices` içinde uygulandı; UI katmanındaki doğrudan `Process.Start` çağrısı kaldırıldı (DIP).
- Statik `ThemeManager` kaldırılıp [WpfThemeService.cs](src/FileConverter.Windows/Services/WpfThemeService.cs) içinde `IThemeService` + `WpfThemeService` oluşturuldu ve constructor injection ile aktarıldı (DIP).
- `Models/ConversionItem.cs` dosyası WPF görsel sunum özellikleri taşıdığı için [ConversionItemViewModel.cs](src/FileConverter.Windows/ViewModels/ConversionItemViewModel.cs) altına taşındı; `Models/` yalnızca saf veri modellerini (`AppSettings`) barındıracak şekilde ayrıldı (SRP).
- ~630 satırlık `MainWindow` üç odaklanmış `UserControl` görünümüne bölündü: [ConvertView](src/FileConverter.Windows/Views/ConvertView.xaml), [PdfToolsView](src/FileConverter.Windows/Views/PdfToolsView.xaml) ve [SettingsView](src/FileConverter.Windows/Views/SettingsView.xaml). [MainWindow.xaml.cs](src/FileConverter.Windows/MainWindow.xaml.cs) 116 satırlık saf navigasyon ve koordinasyon kabuğuna indirildi (SRP).

**Doğrulama:**
- `dotnet build FileConverter.sln --no-restore` (Debug) → **0 hata, 0 uyarı**.
- `dotnet build FileConverter.sln -c Release --no-restore` (Release) → **0 hata, 0 uyarı**.
- `dotnet test FileConverter.sln --no-build --verbosity normal` → **13/13 test geçti** (`1,36 sn`).

## 27 Kasım 2026 — Güncel Windows sürümünün incelemesi

**Araç** — ChatGPT içindeki Codex.

**AI katkısı** — WPF görünümleri, Core dönüşüm akışı ve `dist` paketi incelendi. `dist` paketindeki Core DLL’inde LibreOffice koduna ait izler bulundu. Güncel Release DLL’inde PPTX dönüştürücü ve PDF araçları bulunuyor. Görsel dönüşümü sürerken hedef biçim seçilebildiği için kuyruk durumu ve çıktı biçimi birbirinden kopabiliyor.

**Doğrulama** — Release derlemesi 0 hata ve 0 uyarıyla tamamlandı. Release yapılandırmasında 13 Core testinin tamamı geçti. Windows penceresini açma isteği zaman aşımına uğradı. Arayüz bulgusu kaynak kod incelemesine dayanıyor.


## 27 Kasım 2026 — Genişletilmiş PDF araçları, PDF → TXT/DOCX, DOCX iyileştirmesi, Decorator loglama ve çapraz platform CLI

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** 1. (PDF/dönüştürme özellikleri) ve 3. (Decorator Pattern loglama ve Ubuntu/macOS uyumlu CLI) öneri gruplarının uygulanması istendi; 2. grup ayrı planlandığı için kapsam dışında bırakıldı.

**AI katkısı:**
- `PdfPig` (`0.1.16`, Apache-2.0) eklendi; [PdfToTextConverter.cs](src/FileConverter.Core/Converters/PdfToTextConverter.cs) ile `PDF → TXT` ve basit `PDF → DOCX` dönüştürme eklendi.
- [IPdfOperationsService.cs](src/FileConverter.Core/Abstractions/IPdfOperationsService.cs) ve [PdfSharpOperationsService.cs](src/FileConverter.Core/Services/PdfSharpOperationsService.cs) genişletildi: çoklu görselden tek PDF (`MergeImagesToPdfAsync`), sayfa aralığı çıkarma (`ExtractPagesAsync` — `1-3, 5`) ve sayfa döndürme (`RotatePdfPagesAsync` — 90°/180°/270°).
- [DocxToPdfConverter.cs](src/FileConverter.Core/Converters/DocxToPdfConverter.cs) güçlendirildi: `SdtBlock` içerik denetimleri, `HeaderPart`/`FooterPart`, metin kutuları (`TextBoxContent`), tablo içi görseller ve iç içe tablolar, hizalama, yazı boyutu ve RGB metin rengi eklendi.
- **Decorator Pattern:** [IConversionLogger.cs](src/FileConverter.Core/Abstractions/IConversionLogger.cs), [FileConversionLogger.cs](src/FileConverter.Core/Infrastructure/FileConversionLogger.cs) ve [LoggingDocumentConverter.cs](src/FileConverter.Core/Converters/LoggingDocumentConverter.cs) eklendi; [DocumentConversionServiceBuilder.cs](src/FileConverter.Core/Services/DocumentConversionServiceBuilder.cs) üzerinden tüm dönüştürücüler otomatik olarak loglama dekoratörüyle sarılabiliyor.
- **Çapraz Platform CLI (`src/FileConverter.Cli`):** Windows, Ubuntu ve macOS'ta çalışan klasik OOP [Program.cs](src/FileConverter.Cli/Program.cs) ve [CliApplication.cs](src/FileConverter.Cli/CliApplication.cs) eklendi (`convert`, `merge`, `split`, `extract`, `rotate`, `images-to-pdf`, `formats`).
- **WPF PDF Araçları ([PdfToolsView.xaml](src/FileConverter.Windows/Views/PdfToolsView.xaml)):** Sıralamalı (▲/▼/✕) PDF birleştirme listesi, çoklu görsel → tek PDF, sayfa aralığı çıkarma, sayfa döndürme ve PDF → TXT/DOCX kartları eklendi.
- 6 yeni birim testi eklendi ve [README.md](README.md) güncellendi.

**Doğrulama:**
- `dotnet build FileConverter.sln` (Debug, 4 proje) → **0 hata, 0 uyarı**.
- `dotnet build FileConverter.sln -c Release --no-restore` (Release, 4 proje) → **0 hata, 0 uyarı**.
- `dotnet test FileConverter.sln --no-build --verbosity normal` → **19/19 test geçti** (`2,87 sn`).
- `dotnet run --project src/FileConverter.Cli --no-build -- formats` → Platform, klasörler ve desteklenen biçimler doğrulandı.
- `dotnet list FileConverter.sln package --vulnerable --include-transitive` → **4 projenin tamamında 0 güvenlik açığı**.


## 27 Kasım 2026 — Önizlemeli ve düzenlenebilir Fotoğraf → Tek PDF galerisi

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** Çoklu fotoğraf → PDF akışının önizleme, sıra değiştirme ve düzenlenebilirlik özellikleriyle daha kullanışlı hâle getirilmesi istendi.

**AI katkısı:**
- `FileConverter.Core` tarafına [ImagePdfPageInput.cs](src/FileConverter.Core/Models/ImagePdfPageInput.cs) (sayfa bazlı 0°/90°/180°/270° döndürme + `ImagePdfLayoutMode`: `OriginalSize`, `FitToA4Portrait`, `FitToA4Landscape`), [IImageThumbnailService.cs](src/FileConverter.Core/Abstractions/IImageThumbnailService.cs) ve [SkiaImageThumbnailService.cs](src/FileConverter.Core/Services/SkiaImageThumbnailService.cs) eklendi; `PdfSharpOperationsService.MergeImagesToPdfAsync` yeni düzen ve döndürme seçenekleriyle genişletildi.
- WPF tarafına [ImagePdfItemViewModel.cs](src/FileConverter.Windows/ViewModels/ImagePdfItemViewModel.cs) ve ayrı bir sekme olarak [ImagesToPdfView.xaml](src/FileConverter.Windows/Views/ImagesToPdfView.xaml) / [ImagesToPdfView.xaml.cs](src/FileConverter.Windows/Views/ImagesToPdfView.xaml.cs) eklendi: sürükle-bırak ekleme, WEBP dâhil SkiaSharp önizleme kartları, canlı `Sayfa N` numarası, **◀ / ▶** sıralama, **↻ 90°** anlık önizlemeli döndürme, tekil kaldırma, PDF dosya adı ve A4/orijinal sayfa düzeni seçimi.
- Sol menüye **`📸 Fotoğraf → PDF`** sekmesi eklendi; `PdfToolsView` içindeki ilgili kart da bu düzenleyiciye yönlendirildi.
- `MergeImagesToPdf_SupportsPerPageRotationAndA4PortraitLayout` ve `SkiaImageThumbnailService_ScalesDownLargeImageToValidPng` birim testleri eklendi.

**Doğrulama:**
- `dotnet build FileConverter.sln --no-restore` (Debug, 4 proje) → **0 hata, 0 uyarı**.
- `dotnet build FileConverter.sln -c Release --no-restore` (Release, 4 proje) → **0 hata, 0 uyarı**.
- `dotnet test FileConverter.sln --no-build --verbosity normal` → **21/21 test geçti** (`1,96 sn`).


## 27 Kasım 2026 — Fotoğraf → PDF kart sürükleyerek sıralama ve ad/tarih sıralaması

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** Fotoğraf kartlarını sürükleyip bırakarak yer değiştirebilme ve dosya adı/tarih gibi seçeneklerle sıralayabilme istendi.

**AI katkısı:**
- [ImagePdfItemViewModel.cs](src/FileConverter.Windows/ViewModels/ImagePdfItemViewModel.cs) içine dosya değişiklik tarihi (`LastModified`) ve sayısal/doğal ad karşılaştırıcısı (`NaturalFileNameComparer` — `sayfa2` < `sayfa10`) eklendi.
- [ImagesToPdfView.xaml](src/FileConverter.Windows/Views/ImagesToPdfView.xaml) ve [ImagesToPdfView.xaml.cs](src/FileConverter.Windows/Views/ImagesToPdfView.xaml.cs) içine karttan karta sürükle-bırak sıralama (`PhotoDragFormat` ile dosya sürüklemeden ayrıştırılmış, hedef kart vurgulu) ve tek tık sıralama çubuğu (**Ad A → Z**, **Ad Z → A**, **Tarih Eski → Yeni**, **Tarih Yeni → Eski**, **⇄ Ters çevir**) eklendi.

**Doğrulama:**
- `dotnet build FileConverter.sln --no-restore` (Debug, 4 proje) → **0 hata, 0 uyarı**.
- `dotnet build FileConverter.sln -c Release --no-restore` (Release, 4 proje) → **0 hata, 0 uyarı**.
- `dotnet test FileConverter.sln --no-build --verbosity normal` → **21/21 test geçti** (`1,53 sn`).

## 27 Kasım 2026 — Fotoğraf galerisi, PDF araçları ve CLI yeniden incelemesi

**Araç** — ChatGPT içindeki Codex.

**Doğrulama** — `e2da7f4` sürümünde dört proje Release modunda 0 hata ve 0 uyarıyla derlendi. 21 Core testi geçti. Windows CLI ile metinden PDF üretimi, sıralı birleştirme, bölme, sayfa çıkarma, döndürme, PDF → TXT/DOCX, PNG ve GIF → tek PDF ve GIF → WEBP örnekleri çalıştırıldı. Birleştirme sırası çıkarılan metinden doğrulandı. Windows penceresini açma isteği zaman aşımına uğradı. Linux ve macOS üzerinde çalışma zamanı testi yapılmadı.

**Bulgular** — `dist` eski paketi içeriyor. CLI çıktısına Linux için `libSkiaSharp.so` dahil edilmiyor. CLI, `--too` gibi bilinmeyen seçenekleri sessizce yok sayıyor. README, BMP ve GIF için çıktı desteği izlenimi veriyor. WPF görsel dönüşümü devam ederken hedef biçim seçilebiliyor.

## 27 Kasım 2026 — İnceleme bulgularının giderilmesi (DOCX sayfa sonu, CLI bayrak doğrulaması, Linux SkiaSharp ve paket yenileme)

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** İncelemede tespit edilen beş bulgunun giderilmesi istendi.

**AI katkısı:**
- [DocxToPdfConverter.cs](src/FileConverter.Core/Converters/DocxToPdfConverter.cs) ve [PdfPageWriter.cs](src/FileConverter.Core/Infrastructure/PdfPageWriter.cs) güncellendi: paragraf içi `<w:br w:type="page"/>` düğümleri metin sırasına göre parçalanarak (`ExtractParagraphSegments`) sayfa sonundan önceki metnin mevcut sayfada, sonraki metnin ise yeni sayfada yer alması sağlandı.
- [CliApplication.cs](src/FileConverter.Cli/CliApplication.cs) içinde `ParseArguments` katı doğrulama yapacak şekilde güncellendi: `--too` gibi tanınmayan seçenekler ve eksik değerli bayraklar hata mesajıyla `1` çıkış kodu döndürüyor.
- [FileConverter.Core.csproj](src/FileConverter.Core/FileConverter.Core.csproj) dosyasına `SkiaSharp.NativeAssets.Linux.NoDependencies` (`4.158.0`) eklendi; CLI derleme çıktısında `runtimes/linux-x64/native/libSkiaSharp.so` varlığı doğrulandı.
- [ConvertView.xaml.cs](src/FileConverter.Windows/Views/ConvertView.xaml.cs) içinde dönüşüm sürerken hedef görsel biçim çubuğu (`ImageTargetBar`) kilitlendi; [README.md](README.md) üzerinde girdi/çıktı görsel biçimleri ile OneDrive eşitleme notu netleştirildi; `dist/` klasörü güncel `Release` derlemesiyle yeniden üretildi.
- [DocumentConversionTests.cs](tests/FileConverter.Core.Tests/DocumentConversionTests.cs) dosyasına paragraf içi sayfa sonu ve hatalı CLI bayrak testleri eklendi.

**Doğrulama:**
- `dotnet build FileConverter.sln -c Release --no-restore` → **0 hata, 0 uyarı**.
- `dotnet test FileConverter.sln --verbosity normal` → **23/23 test geçti**.
- `dotnet list FileConverter.sln package --vulnerable --include-transitive` → **0 güvenlik açığı**.

## 27 Kasım 2026 — Seçilebilir hedef biçimli PDF → Document (`DOCX` / `PPTX` / `MD` / `TXT`) aracı

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** `Document → PDF` aracının karşılığı olarak, belge türünün seçilebildiği `PDF → Document` aracının eklenmesi istendi.

**AI katkısı:**
- [TargetFormat.cs](src/FileConverter.Core/Models/TargetFormat.cs) içine `Md` ve `Pptx` hedef biçimleri eklendi; [PdfToTextConverter.cs](src/FileConverter.Core/Converters/PdfToTextConverter.cs) Y-koordinatlarına göre satır ve göreli başlık tespiti yapacak ve `DOCX` (stilli Word belgesi), `PPTX` (16:9 tema/düzen yapılı slayt sunumu), `MD` (Markdown) ile `TXT` üretecek şekilde genişletildi.
- [MainWindow.xaml](src/FileConverter.Windows/MainWindow.xaml), [ConvertView.xaml](src/FileConverter.Windows/Views/ConvertView.xaml) ve [PdfToolsView.xaml](src/FileConverter.Windows/Views/PdfToolsView.xaml) güncellendi: sol **TOOLS** menüsüne `📝 PDF → Document` sekmesi (toplu sürükle-bırak kuyruğu + `DOCX` / `PPTX` / `MD` / `TXT` seçici çubuğu) ve **PDF Tools** ekranına seçilebilir belge türlü `PDF → Document` kartı eklendi.
- [CliApplication.cs](src/FileConverter.Cli/CliApplication.cs) içine `--to md` ve `--to pptx` desteği, [DocumentConversionTests.cs](tests/FileConverter.Core.Tests/DocumentConversionTests.cs) içine de yapılandırılmış Markdown ve gidiş-dönüş (`PDF → PPTX → PDF`) doğrulama testleri eklendi.

**Doğrulama:**
- `dotnet build FileConverter.sln -c Release --no-restore` → **0 hata, 0 uyarı**.
- `dotnet test FileConverter.sln --verbosity normal` → **25/25 test geçti**.

## 28 Kasım 2026 — Windows 11 sağ tık menüsü (`FileConverter >`) entegrasyonu

**Araç:** Google Antigravity.

**Kullanıcının yönlendirmesi:** Windows 11 Dosya Gezgini'nde dosyalara sağ tıklandığında ("Daha fazla seçenek göster" altına düşmeden doğrudan ana sağ tık menüsünde) `FileConverter >` açılır alt menüsünün çıkması ve uygulama içinden yönetilebilmesi istendi.

**AI katkısı:**
- [FileConverter.ShellExtension](src/FileConverter.ShellExtension/NativeComExports.cs) projesi oluşturuldu: `.NET 10 NativeAOT` ile yerel x64 COM sunucusu (`IClassFactory`, `IExplorerCommand`, `IEnumExplorerCommand`) yazıldı; seçili dosya uzantılarına göre bağlama duyarlı alt menü (`Combine Photos to Single PDF…`, `Convert to PDF`, `Convert Image → PNG/JPG/WEBP`, `Convert PDF → DOCX/PPTX/MD/TXT`, `Merge Selected PDFs…`, `Open in FileConverter`) sağlandı.
- [App.xaml.cs](src/FileConverter.Windows/App.xaml.cs), [ShellLaunchParser.cs](src/FileConverter.Windows/Services/ShellLaunchParser.cs) ve [MainWindow.xaml.cs](src/FileConverter.Windows/MainWindow.xaml.cs) güncellendi: sağ tıktan gelen sessiz hızlı dönüşüm (`quick-convert`, kaynak dosyanın yanına anında çıktı üretir) ve seçili dosyalarla ilgili sekmeyi açma akışları eklendi.
- [WindowsContextMenuService.cs](src/FileConverter.Windows/Services/WindowsContextMenuService.cs), [SettingsView.xaml](src/FileConverter.Windows/Views/SettingsView.xaml), [AppxManifest.xml](packaging/SparsePackage/AppxManifest.xml) ve [Build-ReleasePackage.ps1](scripts/Build-ReleasePackage.ps1) eklendi: Sparse MSIX paketi üretimi/imzalanması ve **Settings** ekranından tek tıkla sağ tık menüsüne ekleme/kaldırma desteği kuruldu.
