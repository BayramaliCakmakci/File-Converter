# Dosya Dönüştürücü (.NET)

Harici bir programa (LibreOffice vb.) ihtiyaç duymadan, doğrudan açık kaynaklı .NET kütüphaneleriyle belgeleri ve görselleri yerel olarak dönüştüren ve PDF araçları sunan C# (.NET 10) projesi. Dosyalar sunucuya gönderilmez.

## Projeler

- `src/FileConverter.Core`: Platform bağımsız (`net10.0`) dönüştürme ve PDF işlemleri çekirdek kütüphanesi.
- `src/FileConverter.Windows`: Windows için WPF masaüstü uygulaması (sol menü sekmeleri, açık/koyu tema, kalıcı ayarlar).
- `src/FileConverter.Cli`: Windows, Ubuntu/Linux ve macOS'ta çalışan terminal (CLI) uygulaması.
- `tests/FileConverter.Core.Tests`: xUnit birim testleri.

## Gereksinimler

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Harici kurulum (LibreOffice / MS Office) **gerekmez**.

## Kullanılan NuGet Paketleri (Tamamı Açık Kaynak — Lisans Anahtarsız)

- `PDFsharp` (`6.2.4`, MIT): PDF oluşturma, metin/tablo/görsel çizimi, PDF birleştirme, bölme, sayfa çıkarma ve döndürme.
- `SkiaSharp` (`4.158.0`, MIT): Görselleri (`PNG`, `JPG`, `WEBP`, `BMP`, `GIF`) okuma, EXIF yön düzeltme ve biçim dönüştürme.
- `DocumentFormat.OpenXml` (`3.5.1`, MIT): `.docx` ve `.pptx` OpenXML paketlerini doğrudan .NET üzerinden okuma ve oluşturma.
- `PdfPig` (`0.1.16`, Apache-2.0): PDF dosyalarından yerel metin çıkarma (`PDF → TXT` ve basit `PDF → DOCX`).
- `System.Security.Cryptography.Pkcs` (`11.0.0`, MIT): Güncel ve güvenlik açığı içermeyen PKCS paketi.

## Çalıştırma ve Test

```powershell
dotnet build FileConverter.sln
dotnet test
dotnet run --project src/FileConverter.Windows
```

### Terminal (CLI — Windows / Ubuntu / macOS)

```powershell
dotnet run --project src/FileConverter.Cli -- formats
dotnet run --project src/FileConverter.Cli -- convert rapor.docx --to pdf
dotnet run --project src/FileConverter.Cli -- convert belge.pdf --to txt
dotnet run --project src/FileConverter.Cli -- convert belge.pdf --to docx
dotnet run --project src/FileConverter.Cli -- images-to-pdf foto1.png foto2.jpg
dotnet run --project src/FileConverter.Cli -- merge a.pdf b.pdf --name Birlesik
dotnet run --project src/FileConverter.Cli -- extract belge.pdf --pages "1-3, 5"
dotnet run --project src/FileConverter.Cli -- rotate belge.pdf --degrees 90
```

## Desteklenen Biçimler ve PDF Araçları

- **Belge → PDF**: `.docx`, `.pptx`, `.txt`, `.md`, `.png`, `.jpg`, `.jpeg`, `.bmp`, `.gif`, `.webp` → `.pdf`
- **Görsel → Görsel**: `.png`, `.jpg`, `.jpeg`, `.bmp`, `.gif`, `.webp` → `.png` / `.jpg` / `.webp`
- **PDF → Metin / DOCX**: `.pdf` → `.txt` / basit `.docx`
- **PDF Araçları (`IPdfOperationsService`)**: Sıralamalı PDF birleştirme, sayfalara bölme, sayfa aralığı çıkarma (`1-3, 5`), sayfa döndürme (`90°`/`180°`/`270°`) ve çoklu görseli tek PDF yapma.

## Sınırlar ve Belge Düzeni Notu

- **DOCX ve PPTX yerleşimi:** `.docx` ve `.pptx` dosyaları OpenXML üzerinden okunup yeni bir PDF düzeninde çizilir (PPTX gerçek slayt koordinatlarını kullanır). Karmaşık şablonlar, özel vektör efektleri veya slayt animasyonları değişebilir; önemli belgelerde görsel kontrol önerilir.
- **PDF → DOCX:** `PdfPig` ile çıkarılan metin düzenlenebilir bir `.docx` belgesine yazılır; karmaşık görsel yerleşim/tablo kopyalaması içermez ve taranmış (OCR gerektiren) PDF'lerde metin çıkaramaz.
- **Eski Office biçimleri:** `.doc` ve `.ppt` desteklenmez; `.docx` / `.pptx` olarak kaydedilmesi gerekir.
- **Mevcut dosyaları koruma:** Çıktı klasöründe aynı isimde dosya varsa üzerine yazılmaz; atomik olarak `dosya (1).pdf` şeklinde benzersiz ad ayrılır.
