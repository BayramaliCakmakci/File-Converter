# FileConverter (.NET 10)

[![Build and Test](https://github.com/BayramaliCakmakci/File-Converter/actions/workflows/ci.yml/badge.svg)](https://github.com/BayramaliCakmakci/File-Converter/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)
![Language](https://img.shields.io/badge/Language-C%23-239120)
![Platform](https://img.shields.io/badge/Platform-Windows-0078D4)

A privacy-first, local document and image conversion suite written in C# (.NET 10). All conversions and PDF operations run entirely on your machine using open-source .NET libraries — **no external Office/LibreOffice installation and no cloud uploads required**.

## Features

- **Document → PDF:** Convert `.docx`, `.pptx` (coordinate-based slide renderer with themes, shapes, images, tables, charts, and SmartArt), `.txt`, `.md`, and images to PDF.
- **PDF → Document:** Convert `.pdf` files into selectable target document formats — **Word (`DOCX`)**, **PowerPoint (`PPTX`)**, **Markdown (`MD`)**, or **Plain Text (`TXT`)** — via dedicated batch queue or quick PDF Tools card.
- **Photos → Single PDF Editor:** Interactive gallery with thumbnail previews (including WEBP), drag-and-drop card reordering, natural name/date sorting, per-page 90° rotation, custom filename, and A4 Portrait / A4 Landscape / Original Size layouts.
- **Image Format Converter:** Accepts `PNG`, `JPG`/`JPEG`, `WEBP`, `BMP`, and `GIF` inputs and converts them to `PNG`, `JPG`, or `WEBP` outputs with automatic EXIF orientation handling.
- **PDF Tools:** Ordered PDF merging, splitting into individual pages, page range extraction (`1-3, 5`), page rotation (`90°` / `180°` / `270°`), and selectable `PDF → Document` export (`DOCX`, `PPTX`, `MD`, `TXT`).
- **Modern WPF Desktop App (Windows):** Sidebar navigation, instant Light/Dark theme switching (`DynamicResource`), drag-and-drop queues, batch progress tracking, and persistent JSON settings.
- **Windows 11 Primary Context Menu (`FileConverter >`):** Pure C# `.NET 10 NativeAOT` `IExplorerCommand` shell extension + Sparse MSIX identity with context-aware actions (instant `Convert to PDF`, `Combine Photos to Single PDF…`, image format conversion, `PDF → DOCX / PPTX / MD / TXT`, and `Merge Selected PDFs…`), manageable directly from **Settings**.
- **Cross-Platform CLI (Windows / Linux / macOS):** Full command-line interface sharing the same `FileConverter.Core` engine (includes self-contained Linux `SkiaSharp` native assets).

## Architecture & Design Patterns

Built with classic object-oriented C# and SOLID principles:

- **Strategy Pattern** (`IDocumentConverter`): Independent, swappable converter implementations per format.
- **Template Method Pattern** (`DocumentConverterBase`): Centralizes input validation, atomic `FileMode.CreateNew` output path reservation (race-condition safe), timing, cancellation, and cleanup.
- **Registry + Factory Method + Builder + Facade** (`DocumentConverterRegistry`, `DocumentConversionServiceBuilder`, `DocumentConversionService`): Register new converters without modifying existing service code (Open/Closed Principle).
- **Decorator Pattern** (`LoggingDocumentConverter`): Wraps any `IDocumentConverter` with structured file logging without touching converter internals.
- **Abstract / Platform Factory** (`IPlatformServices`, `PlatformServicesFactory`): Encapsulates Windows, Linux, and macOS font discovery, directories, and shell actions.

## Solution Structure

- `src/FileConverter.Core` — Cross-platform (`net10.0`) conversion and PDF operations engine.
- `src/FileConverter.Windows` — Windows WPF desktop application (`net10.0-windows`) split into focused `Views/`, `ViewModels/`, `Models/`, `Services/`, and `Themes/`.
- `src/FileConverter.ShellExtension` — Pure C# `.NET 10 NativeAOT` Windows 11 `IExplorerCommand` shell context menu COM extension (`net10.0-windows`).
- `src/FileConverter.Cli` — Cross-platform CLI tool (`net10.0`).
- `tests/FileConverter.Core.Tests` — Automated xUnit test suite (25 tests).

## Open-Source Dependencies (Zero License Keys / Zero Known Vulnerabilities)

- **`PDFsharp`** (`6.2.4`, MIT) — PDF generation, graphics drawing, merging, splitting, extraction, and rotation.
- **`SkiaSharp`** (`4.158.0`, MIT) & **`SkiaSharp.NativeAssets.Linux.NoDependencies`** (`4.158.0`, MIT) — Cross-platform image decoding, EXIF auto-orientation, thumbnail generation, and format encoding across Windows, Linux, and macOS.
- **`DocumentFormat.OpenXml`** (`3.5.1`, MIT) — Reading and generating `.docx` and `.pptx` OpenXML packages.
- **`PdfPig`** (`0.1.16`, Apache-2.0) — Local PDF text and line-layout extraction (`PDF → DOCX / PPTX / MD / TXT`).
- **`System.Security.Cryptography.Pkcs`** (`11.0.0`, MIT) — Patched cryptography dependency.

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Build, Test, and Run

```powershell
dotnet build FileConverter.sln
dotnet test FileConverter.sln
dotnet run --project src/FileConverter.Windows
```

### CLI Usage (Windows / Linux / macOS)

```bash
dotnet run --project src/FileConverter.Cli -- formats
dotnet run --project src/FileConverter.Cli -- convert report.docx --to pdf
dotnet run --project src/FileConverter.Cli -- convert document.pdf --to docx
dotnet run --project src/FileConverter.Cli -- convert document.pdf --to pptx
dotnet run --project src/FileConverter.Cli -- convert document.pdf --to md
dotnet run --project src/FileConverter.Cli -- convert document.pdf --to txt
dotnet run --project src/FileConverter.Cli -- images-to-pdf photo1.png photo2.jpg --name Album
dotnet run --project src/FileConverter.Cli -- merge part1.pdf part2.pdf --name Combined
dotnet run --project src/FileConverter.Cli -- extract document.pdf --pages "1-3, 5"
dotnet run --project src/FileConverter.Cli -- rotate document.pdf --degrees 90
```

## Known Limitations

- **DOCX & PPTX Fidelity:** OpenXML content is rendered directly to PDF via `PDFsharp`. While PPTX preserves slide dimensions, backgrounds, positioned shapes, images, tables, and basic charts, complex custom vector geometry, animations, or intricate Word templates may differ slightly from Microsoft Office.
- **PDF → Document (`DOCX` / `PPTX` / `MD` / `TXT`):** Extracts selectable text and relative heading structure into editable `.docx`, `.pptx` slides, `.md`, or `.txt` files; scanned image-only PDFs (requiring OCR) and complex multi-column graphic layouts are not reconstructed.
- **Legacy Binary Office Formats:** `.doc` and `.ppt` (Office 97–2003) are not supported; save them as `.docx` or `.pptx` first.
- **Safe Output Naming:** Existing files are never overwritten; unique filenames (`document (1).pdf`) are reserved atomically.
- **Default Output Folder & Cloud Sync (OneDrive):** FileConverter processes all files strictly offline and never uploads data itself. However, the default output path resolves to `Documents/ConvertedFiles`; on Windows machines where **OneDrive Folder Backup** syncs `Documents`, OneDrive may sync generated files according to your OS settings. You can set any non-synced local folder in **Settings** or via `--out`.
