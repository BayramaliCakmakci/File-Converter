using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using DocumentFormat.OpenXml.Wordprocessing;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Converters;
using FileConverter.Core.Models;
using FileConverter.Core.Platform;
using FileConverter.Core.Services;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using SkiaSharp;
using Xunit;
using DrawingParagraph = DocumentFormat.OpenXml.Drawing.Paragraph;
using DrawingRun = DocumentFormat.OpenXml.Drawing.Run;
using DrawingText = DocumentFormat.OpenXml.Drawing.Text;
using PresentationShape = DocumentFormat.OpenXml.Presentation.Shape;
using PresentationTextBody = DocumentFormat.OpenXml.Presentation.TextBody;
using WordParagraph = DocumentFormat.OpenXml.Wordprocessing.Paragraph;
using WordRun = DocumentFormat.OpenXml.Wordprocessing.Run;
using WordText = DocumentFormat.OpenXml.Wordprocessing.Text;

namespace FileConverter.Core.Tests
{
    public sealed class DocumentConversionTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly IDocumentConversionService _conversionService;
        private readonly IPdfOperationsService _pdfOperationsService;

        public DocumentConversionTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "FileConverterTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _conversionService = DocumentConversionService.CreateDefault();
            _pdfOperationsService = new PdfSharpOperationsService();
        }

        [Fact]
        public async Task TextToPdf_ConvertsTurkishCharactersAndCreatesValidPdf()
        {
            string inputPath = Path.Combine(_tempDir, "ornek.txt");
            await File.WriteAllTextAsync(inputPath, "# Başlık Örneği\nTürkçe karakterler: ğüşıöç ĞÜŞİÖÇ.\nİkinci satır.");

            ConversionResult result = await _conversionService.ConvertToPdfAsync(inputPath, _tempDir);

            Assert.True(File.Exists(result.OutputPath));
            Assert.Equal(TargetFormat.Pdf, result.TargetFormat);
            using (PdfDocument pdf = PdfReader.Open(result.OutputPath, PdfDocumentOpenMode.Import))
            {
                Assert.True(pdf.PageCount >= 1);
            }
        }

        [Fact]
        public async Task ImageToPdf_ConvertsPngAndCreatesSinglePagePdf()
        {
            string imagePath = Path.Combine(_tempDir, "test.png");
            CreateSamplePng(imagePath, 200, 120, SKColors.CornflowerBlue);

            ConversionResult result = await _conversionService.ConvertToPdfAsync(imagePath, _tempDir);

            Assert.True(File.Exists(result.OutputPath));
            using (PdfDocument pdf = PdfReader.Open(result.OutputPath, PdfDocumentOpenMode.Import))
            {
                Assert.Equal(1, pdf.PageCount);
            }
        }

        [Fact]
        public async Task ImageFormatConverter_ConvertsPngToJpgAndWebp()
        {
            string pngPath = Path.Combine(_tempDir, "gorsel.png");
            CreateSamplePng(pngPath, 160, 90, SKColors.SeaGreen);

            ConversionResult jpgResult = await _conversionService.ConvertAsync(
                new ConversionRequest(pngPath, _tempDir, TargetFormat.Jpg));
            ConversionResult webpResult = await _conversionService.ConvertAsync(
                new ConversionRequest(pngPath, _tempDir, TargetFormat.Webp));

            Assert.True(File.Exists(jpgResult.OutputPath));
            Assert.EndsWith(".jpg", jpgResult.OutputPath, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(webpResult.OutputPath));
            Assert.EndsWith(".webp", webpResult.OutputPath, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task DocxToPdf_ConvertsWordDocumentWithParagraphAndTable()
        {
            string docxPath = Path.Combine(_tempDir, "rapor.docx");
            CreateSampleDocx(docxPath);

            ConversionResult result = await _conversionService.ConvertToPdfAsync(docxPath, _tempDir);

            Assert.True(File.Exists(result.OutputPath));
            using (PdfDocument pdf = PdfReader.Open(result.OutputPath, PdfDocumentOpenMode.Import))
            {
                Assert.True(pdf.PageCount >= 1);
            }
        }

        [Fact]
        public async Task PptxToPdf_ConvertsSingleSlidePresentationToSinglePagePdf()
        {
            string pptxPath = Path.Combine(_tempDir, "sunum.pptx");
            CreateSampleSingleSlidePptx(pptxPath);

            ConversionResult result = await _conversionService.ConvertToPdfAsync(pptxPath, _tempDir);

            Assert.True(File.Exists(result.OutputPath));
            Assert.Equal(TargetFormat.Pdf, result.TargetFormat);
            using (PdfDocument pdf = PdfReader.Open(result.OutputPath, PdfDocumentOpenMode.Import))
            {
                Assert.Equal(1, pdf.PageCount);
            }
        }

        [Fact]
        public async Task PptxToPdf_RendersPositionedShapesImageTableAndPreservesSlideSize()
        {
            string pptxPath = Path.Combine(_tempDir, "zengin_sunum.pptx");
            CreateRichVisualPptx(pptxPath);

            ConversionResult result = await _conversionService.ConvertToPdfAsync(pptxPath, _tempDir);

            Assert.True(File.Exists(result.OutputPath));
            Assert.True(new FileInfo(result.OutputPath).Length > 1000);
            using (PdfDocument pdf = PdfReader.Open(result.OutputPath, PdfDocumentOpenMode.Import))
            {
                Assert.Equal(1, pdf.PageCount);
                Assert.InRange(pdf.Pages[0].Width.Point, 959.0, 961.0);
                Assert.InRange(pdf.Pages[0].Height.Point, 539.0, 541.0);
            }
        }

        [Fact]
        public async Task ParallelConversions_WithSameOutputBaseName_ProduceDistinctFilesAndPreserveExisting()
        {
            string existingPdf = Path.Combine(_tempDir, "ortak.pdf");
            const string existingContent = "MEVCUT_KULLANICI_DOSYASI";
            await File.WriteAllTextAsync(existingPdf, existingContent);

            string inputPath = Path.Combine(_tempDir, "ortak.txt");
            await File.WriteAllTextAsync(inputPath, "Eşzamanlı dönüştürme testi");

            Task<ConversionResult> firstTask = _conversionService.ConvertToPdfAsync(inputPath, _tempDir);
            Task<ConversionResult> secondTask = _conversionService.ConvertToPdfAsync(inputPath, _tempDir);

            ConversionResult[] results = await Task.WhenAll(firstTask, secondTask);

            Assert.NotEqual(results[0].OutputPath, results[1].OutputPath, StringComparer.OrdinalIgnoreCase);
            Assert.DoesNotContain(results, r => string.Equals(r.OutputPath, existingPdf, StringComparison.OrdinalIgnoreCase));
            Assert.Equal(existingContent, await File.ReadAllTextAsync(existingPdf));

            foreach (ConversionResult result in results)
            {
                Assert.True(File.Exists(result.OutputPath));
                using (PdfDocument pdf = PdfReader.Open(result.OutputPath, PdfDocumentOpenMode.Import))
                {
                    Assert.Equal(1, pdf.PageCount);
                }
            }
        }

        [Fact]
        public async Task FailedConversion_CleansUpOnlyItsOwnReservedFileAndPreservesExisting()
        {
            string existingPdf = Path.Combine(_tempDir, "bozuk.pdf");
            const string existingContent = "KORUNMASI_GEREKEN_DOSYA";
            await File.WriteAllTextAsync(existingPdf, existingContent);

            string corruptDocx = Path.Combine(_tempDir, "bozuk.docx");
            await File.WriteAllTextAsync(corruptDocx, "Bu geçerli bir zip/docx dosyası değil.");

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _conversionService.ConvertToPdfAsync(corruptDocx, _tempDir));

            Assert.Equal(existingContent, await File.ReadAllTextAsync(existingPdf));
            string[] pdfFiles = Directory.GetFiles(_tempDir, "bozuk*.pdf");
            Assert.Single(pdfFiles);
            Assert.Equal(existingPdf, pdfFiles[0], ignoreCase: true);
        }

        [Fact]
        public async Task Builder_AllowsRegisteringCustomConverterWithoutModifyingService()
        {
            string csvPath = Path.Combine(_tempDir, "veri.csv");
            await File.WriteAllTextAsync(csvPath, "Ad,Deger\nA,1");

            IDocumentConversionService customService = new DocumentConversionServiceBuilder()
                .WithDefaultConverters()
                .AddConverter(new DummyCsvConverter())
                .Build();

            Assert.True(customService.IsSupported(csvPath, TargetFormat.Pdf));
            ConversionResult result = await customService.ConvertToPdfAsync(csvPath, _tempDir);
            Assert.True(File.Exists(result.OutputPath));
            Assert.Equal("Custom CSV Converter", result.ConverterName);
        }

        [Fact]
        public void PlatformServicesFactory_ResolvesCurrentPlatformAndAllImplementationsExist()
        {
            IPlatformServices current = PlatformServicesFactory.CreateForCurrentOS();
            Assert.False(string.IsNullOrWhiteSpace(current.PlatformName));
            Assert.False(string.IsNullOrWhiteSpace(current.GetDefaultOutputDirectory()));
            Assert.NotEmpty(current.GetPreferredFontFamilies());

            IPlatformServices linux = new LinuxPlatformServices();
            IPlatformServices mac = new MacOsPlatformServices();
            Assert.Equal("Linux", linux.PlatformName);
            Assert.Equal("macOS", mac.PlatformName);
            Assert.NotEmpty(linux.GetPreferredFontFamilies());
            Assert.NotEmpty(mac.GetPreferredFontFamilies());
        }

        [Fact]
        public async Task MergeAndSplitPdf_PreservesTotalPageCount()
        {
            string txt1 = Path.Combine(_tempDir, "a.txt");
            string txt2 = Path.Combine(_tempDir, "b.txt");
            await File.WriteAllTextAsync(txt1, "Birinci belge");
            await File.WriteAllTextAsync(txt2, "İkinci belge");

            ConversionResult pdf1 = await _conversionService.ConvertToPdfAsync(txt1, _tempDir);
            ConversionResult pdf2 = await _conversionService.ConvertToPdfAsync(txt2, _tempDir);

            string mergedPath = await _pdfOperationsService.MergePdfsAsync(
                new[] { pdf1.OutputPath, pdf2.OutputPath },
                _tempDir,
                "Birlesik");

            Assert.True(File.Exists(mergedPath));
            using (PdfDocument merged = PdfReader.Open(mergedPath, PdfDocumentOpenMode.Import))
            {
                Assert.Equal(2, merged.PageCount);
            }

            IReadOnlyList<string> splitFiles = await _pdfOperationsService.SplitPdfAsync(mergedPath, _tempDir);
            Assert.Equal(2, splitFiles.Count);
            Assert.All(splitFiles, path => Assert.True(File.Exists(path)));
        }

        [Fact]
        public async Task ConvertToPdf_ThrowsNotSupportedForLegacyDoc()
        {
            string legacyPath = Path.Combine(_tempDir, "eski.doc");
            await File.WriteAllTextAsync(legacyPath, "dummy");

            await Assert.ThrowsAsync<NotSupportedException>(() =>
                _conversionService.ConvertToPdfAsync(legacyPath, _tempDir));
        }

        [Fact]
        public async Task ConvertToPdf_ThrowsFileNotFoundForMissingFile()
        {
            string missingPath = Path.Combine(_tempDir, "olmayan.txt");

            await Assert.ThrowsAsync<FileNotFoundException>(() =>
                _conversionService.ConvertToPdfAsync(missingPath, _tempDir));
        }

        [Fact]
        public async Task MergeImagesToPdf_CombinesMultipleImagesIntoSingleMultiPagePdf()
        {
            string img1 = Path.Combine(_tempDir, "sayfa1.png");
            string img2 = Path.Combine(_tempDir, "sayfa2.png");
            CreateSamplePng(img1, 180, 120, SKColors.SteelBlue);
            CreateSamplePng(img2, 180, 120, SKColors.DarkOrange);

            string pdfPath = await _pdfOperationsService.MergeImagesToPdfAsync(
                new[] { img1, img2 },
                _tempDir,
                "Album");

            Assert.True(File.Exists(pdfPath));
            using (PdfDocument pdf = PdfReader.Open(pdfPath, PdfDocumentOpenMode.Import))
            {
                Assert.Equal(2, pdf.PageCount);
            }
        }

        [Fact]
        public async Task MergeImagesToPdf_SupportsPerPageRotationAndA4PortraitLayout()
        {
            string wideImg = Path.Combine(_tempDir, "yatay.png");
            CreateSamplePng(wideImg, 300, 100, SKColors.RoyalBlue);

            string rotatedOriginal = await _pdfOperationsService.MergeImagesToPdfAsync(
                new[] { new ImagePdfPageInput(wideImg, rotationDegrees: 90) },
                _tempDir,
                "DondurulmusOrijinal",
                ImagePdfLayoutMode.OriginalSize);

            using (PdfDocument pdf = PdfReader.Open(rotatedOriginal, PdfDocumentOpenMode.Import))
            {
                Assert.Equal(1, pdf.PageCount);
                Assert.True(pdf.Pages[0].Height.Point > pdf.Pages[0].Width.Point);
            }

            string fittedA4 = await _pdfOperationsService.MergeImagesToPdfAsync(
                new[] { new ImagePdfPageInput(wideImg, rotationDegrees: 0) },
                _tempDir,
                "A4Dikey",
                ImagePdfLayoutMode.FitToA4Portrait);

            using (PdfDocument pdf = PdfReader.Open(fittedA4, PdfDocumentOpenMode.Import))
            {
                Assert.Equal(1, pdf.PageCount);
                Assert.InRange(pdf.Pages[0].Width.Point, 594.0, 596.0);
                Assert.InRange(pdf.Pages[0].Height.Point, 841.0, 843.0);
            }
        }

        [Fact]
        public void SkiaImageThumbnailService_ScalesDownLargeImageToValidPng()
        {
            string largeImg = Path.Combine(_tempDir, "buyuk.png");
            CreateSamplePng(largeImg, 800, 400, SKColors.MediumSeaGreen);

            IImageThumbnailService thumbService = new SkiaImageThumbnailService();
            byte[] pngBytes = thumbService.CreatePngThumbnail(largeImg, maxDimension: 200);

            Assert.NotEmpty(pngBytes);
            using (SKBitmap decoded = SKBitmap.Decode(pngBytes))
            {
                Assert.NotNull(decoded);
                Assert.Equal(200, decoded.Width);
                Assert.Equal(100, decoded.Height);
            }
        }

        [Fact]
        public async Task ExtractPages_ExtractsRequestedRangeAndRejectsOutOfBounds()
        {
            string img1 = Path.Combine(_tempDir, "p1.png");
            string img2 = Path.Combine(_tempDir, "p2.png");
            string img3 = Path.Combine(_tempDir, "p3.png");
            CreateSamplePng(img1, 100, 100, SKColors.Red);
            CreateSamplePng(img2, 100, 100, SKColors.Green);
            CreateSamplePng(img3, 100, 100, SKColors.Blue);

            string threePagePdf = await _pdfOperationsService.MergeImagesToPdfAsync(
                new[] { img1, img2, img3 },
                _tempDir,
                "UcSayfa");

            string extractedPath = await _pdfOperationsService.ExtractPagesAsync(threePagePdf, "1, 3", _tempDir);
            Assert.True(File.Exists(extractedPath));
            using (PdfDocument extracted = PdfReader.Open(extractedPath, PdfDocumentOpenMode.Import))
            {
                Assert.Equal(2, extracted.PageCount);
            }

            await Assert.ThrowsAsync<ArgumentException>(() =>
                _pdfOperationsService.ExtractPagesAsync(threePagePdf, "1-5", _tempDir));
        }

        [Fact]
        public async Task RotatePdfPages_RotatesAllPagesBy90Degrees()
        {
            string txtPath = Path.Combine(_tempDir, "dondur.txt");
            await File.WriteAllTextAsync(txtPath, "Döndürülecek sayfa");
            ConversionResult pdfRes = await _conversionService.ConvertToPdfAsync(txtPath, _tempDir);

            string rotatedPath = await _pdfOperationsService.RotatePdfPagesAsync(pdfRes.OutputPath, 90, _tempDir);

            Assert.True(File.Exists(rotatedPath));
            using (PdfDocument rotated = PdfReader.Open(rotatedPath, PdfDocumentOpenMode.Import))
            {
                Assert.Equal(1, rotated.PageCount);
                Assert.Equal(90, rotated.Pages[0].Rotate);
            }
        }

        [Fact]
        public async Task PdfToTextAndDocx_ExtractsTextFromGeneratedPdf()
        {
            string txtPath = Path.Combine(_tempDir, "kaynak.txt");
            await File.WriteAllTextAsync(txtPath, "Merhaba FileConverter PdfPig testi.");
            ConversionResult pdfResult = await _conversionService.ConvertToPdfAsync(txtPath, _tempDir);

            ConversionResult extractedTxt = await _conversionService.ConvertAsync(
                new ConversionRequest(pdfResult.OutputPath, _tempDir, TargetFormat.Txt));
            ConversionResult extractedDocx = await _conversionService.ConvertAsync(
                new ConversionRequest(pdfResult.OutputPath, _tempDir, TargetFormat.Docx));

            Assert.True(File.Exists(extractedTxt.OutputPath));
            string content = await File.ReadAllTextAsync(extractedTxt.OutputPath);
            Assert.Contains("FileConverter", content, StringComparison.OrdinalIgnoreCase);

            Assert.True(File.Exists(extractedDocx.OutputPath));
            using (WordprocessingDocument docx = WordprocessingDocument.Open(extractedDocx.OutputPath, false))
            {
                string docxText = docx.MainDocumentPart?.Document?.Body?.InnerText ?? string.Empty;
                Assert.Contains("FileConverter", docxText, StringComparison.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public async Task DocxToPdf_RendersContentControlSdtBlockAndHeader()
        {
            string docxPath = Path.Combine(_tempDir, "sablon.docx");
            using (WordprocessingDocument doc = WordprocessingDocument.Create(docxPath, WordprocessingDocumentType.Document))
            {
                MainDocumentPart mainPart = doc.AddMainDocumentPart();
                HeaderPart headerPart = mainPart.AddNewPart<HeaderPart>();
                headerPart.Header = new Header(new WordParagraph(new WordRun(new WordText("Kurumsal Üstbilgi"))));
                headerPart.Header.Save();

                mainPart.Document = new Document();
                Body body = mainPart.Document.AppendChild(new Body());

                var sdtBlock = new SdtBlock(
                    new SdtContentBlock(
                        new WordParagraph(
                            new ParagraphProperties(new Justification { Val = JustificationValues.Center }),
                            new WordRun(
                                new DocumentFormat.OpenXml.Wordprocessing.RunProperties(
                                    new DocumentFormat.OpenXml.Wordprocessing.Color { Val = "1D4ED8" },
                                    new FontSize { Val = "32" }),
                                new WordText("İçerik Denetimi Başlığı")))));
                body.AppendChild(sdtBlock);
                mainPart.Document.Save();
            }

            ConversionResult result = await _conversionService.ConvertToPdfAsync(docxPath, _tempDir);
            Assert.True(File.Exists(result.OutputPath));
            using (PdfDocument pdf = PdfReader.Open(result.OutputPath, PdfDocumentOpenMode.Import))
            {
                Assert.Equal(1, pdf.PageCount);
            }
        }

        [Fact]
        public async Task DocxToPdf_MidParagraphPageBreak_SplitsTextAcrossFirstAndSecondPages()
        {
            string docxPath = Path.Combine(_tempDir, "page_break.docx");
            using (WordprocessingDocument doc = WordprocessingDocument.Create(docxPath, WordprocessingDocumentType.Document))
            {
                MainDocumentPart mainPart = doc.AddMainDocumentPart();
                mainPart.Document = new Document();
                Body body = mainPart.Document.AppendChild(new Body());

                var paragraph = new WordParagraph(
                    new WordRun(new WordText("FirstPageUniqueToken")),
                    new WordRun(new Break { Type = BreakValues.Page }),
                    new WordRun(new WordText("SecondPageUniqueToken")));

                body.AppendChild(paragraph);
                mainPart.Document.Save();
            }

            ConversionResult result = await _conversionService.ConvertToPdfAsync(docxPath, _tempDir);

            using (UglyToad.PdfPig.PdfDocument pdf = UglyToad.PdfPig.PdfDocument.Open(result.OutputPath))
            {
                Assert.Equal(2, pdf.NumberOfPages);
                string page1Text = pdf.GetPage(1).Text;
                string page2Text = pdf.GetPage(2).Text;

                Assert.Contains("FirstPageUniqueToken", page1Text, StringComparison.Ordinal);
                Assert.DoesNotContain("SecondPageUniqueToken", page1Text, StringComparison.Ordinal);

                Assert.Contains("SecondPageUniqueToken", page2Text, StringComparison.Ordinal);
                Assert.DoesNotContain("FirstPageUniqueToken", page2Text, StringComparison.Ordinal);
            }
        }

        [Fact]
        public async Task CliApplication_UnknownOrIncompleteOption_ReturnsErrorExitCodeWithoutCreatingOutput()
        {
            string inputTxt = Path.Combine(_tempDir, "cli_input.txt");
            string outDir = Path.Combine(_tempDir, "cli_out");
            Directory.CreateDirectory(outDir);
            await File.WriteAllTextAsync(inputTxt, "CLI strict option parsing test");

            var cli = new FileConverter.Cli.CliApplication(
                _conversionService,
                _pdfOperationsService,
                PlatformServicesFactory.CreateForCurrentOS());

            int typoExitCode = await cli.RunAsync(new[] { "convert", inputTxt, "--too", "txt", "--out", outDir });
            Assert.Equal(1, typoExitCode);
            Assert.Empty(Directory.GetFiles(outDir));

            int missingValExitCode = await cli.RunAsync(new[] { "convert", inputTxt, "--out", outDir, "--to" });
            Assert.Equal(1, missingValExitCode);
            Assert.Empty(Directory.GetFiles(outDir));

            int validExitCode = await cli.RunAsync(new[] { "convert", inputTxt, "--to", "pdf", "--out", outDir });
            Assert.Equal(0, validExitCode);
            Assert.Single(Directory.GetFiles(outDir, "*.pdf"));
        }

        [Fact]
        public async Task PdfToMarkdownAndPptx_ExportsStructuredMarkdownAndRoundTrippableSlides()
        {
            string sourceDocx = Path.Combine(_tempDir, "structured_source.docx");
            using (WordprocessingDocument doc = WordprocessingDocument.Create(sourceDocx, WordprocessingDocumentType.Document))
            {
                MainDocumentPart mainPart = doc.AddMainDocumentPart();
                mainPart.Document = new Document();
                Body body = mainPart.Document.AppendChild(new Body());

                WordParagraph heading = body.AppendChild(new WordParagraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "Heading1" }),
                    new WordRun(
                        new DocumentFormat.OpenXml.Wordprocessing.RunProperties(new FontSize { Val = "36" }),
                        new WordText("Architecture Overview"))));

                body.AppendChild(new WordParagraph(
                    new WordRun(
                        new DocumentFormat.OpenXml.Wordprocessing.RunProperties(new FontSize { Val = "22" }),
                        new WordText("Core module implements Strategy and Decorator patterns."))));

                body.AppendChild(new WordParagraph(
                    new WordRun(new Break { Type = BreakValues.Page }),
                    new WordRun(
                        new DocumentFormat.OpenXml.Wordprocessing.RunProperties(new FontSize { Val = "22" }),
                        new WordText("Second page summary details."))));

                mainPart.Document.Save();
            }

            ConversionResult pdfResult = await _conversionService.ConvertToPdfAsync(sourceDocx, _tempDir);

            ConversionResult mdResult = await _conversionService.ConvertAsync(
                new ConversionRequest(pdfResult.OutputPath, _tempDir, TargetFormat.Md));
            Assert.True(File.Exists(mdResult.OutputPath));
            Assert.EndsWith(".md", mdResult.OutputPath, StringComparison.OrdinalIgnoreCase);

            string mdText = await File.ReadAllTextAsync(mdResult.OutputPath);
            Assert.Contains("## Architecture Overview", mdText, StringComparison.Ordinal);
            Assert.Contains("Strategy and Decorator", mdText, StringComparison.Ordinal);
            Assert.Contains("---", mdText, StringComparison.Ordinal);
            Assert.Contains("Second page summary details.", mdText, StringComparison.Ordinal);

            ConversionResult pptxResult = await _conversionService.ConvertAsync(
                new ConversionRequest(pdfResult.OutputPath, _tempDir, TargetFormat.Pptx));
            Assert.True(File.Exists(pptxResult.OutputPath));
            Assert.EndsWith(".pptx", pptxResult.OutputPath, StringComparison.OrdinalIgnoreCase);

            using (PresentationDocument pptx = PresentationDocument.Open(pptxResult.OutputPath, false))
            {
                SlideIdList? slideIds = pptx.PresentationPart?.Presentation?.SlideIdList;
                Assert.NotNull(slideIds);
                Assert.Equal(2, slideIds!.Elements<SlideId>().Count());
            }

            ConversionResult roundTripPdf = await _conversionService.ConvertToPdfAsync(pptxResult.OutputPath, _tempDir);
            Assert.True(File.Exists(roundTripPdf.OutputPath));
            using (UglyToad.PdfPig.PdfDocument reopened = UglyToad.PdfPig.PdfDocument.Open(roundTripPdf.OutputPath))
            {
                Assert.Equal(2, reopened.NumberOfPages);
                Assert.Contains("Architecture Overview", reopened.GetPage(1).Text, StringComparison.Ordinal);
            }
        }

        [Fact]
        public async Task CliApplication_ConvertPdfToDocumentFormats_ProducesExpectedOutputs()
        {
            string txtPath = Path.Combine(_tempDir, "cli_pdf_src.txt");
            string outDir = Path.Combine(_tempDir, "cli_doc_out");
            Directory.CreateDirectory(outDir);
            await File.WriteAllTextAsync(txtPath, "# Project Plan\nDeliverable milestone one.");

            ConversionResult pdfResult = await _conversionService.ConvertToPdfAsync(txtPath, _tempDir);

            var cli = new FileConverter.Cli.CliApplication(
                _conversionService,
                _pdfOperationsService,
                PlatformServicesFactory.CreateForCurrentOS());

            Assert.Equal(0, await cli.RunAsync(new[] { "convert", pdfResult.OutputPath, "--to", "md", "--out", outDir }));
            Assert.Equal(0, await cli.RunAsync(new[] { "convert", pdfResult.OutputPath, "--to", "pptx", "--out", outDir }));

            Assert.Single(Directory.GetFiles(outDir, "*.md"));
            Assert.Single(Directory.GetFiles(outDir, "*.pptx"));
        }

        [Fact]
        public async Task LoggingDocumentConverter_DecoratorLogsSuccessAndFailure()
        {
            var logger = new InMemoryTestLogger();
            IDocumentConversionService loggedService = new DocumentConversionServiceBuilder()
                .WithDefaultConverters()
                .WithLogger(logger)
                .Build();

            string txtPath = Path.Combine(_tempDir, "log_test.txt");
            await File.WriteAllTextAsync(txtPath, "Decorator log testi");

            await loggedService.ConvertToPdfAsync(txtPath, _tempDir);
            Assert.Contains(logger.InfoMessages, m => m.Contains("Completed", StringComparison.Ordinal));

            string missingPath = Path.Combine(_tempDir, "missing_log_file.txt");
            await Assert.ThrowsAsync<FileNotFoundException>(() =>
                loggedService.ConvertToPdfAsync(missingPath, _tempDir));
            Assert.Contains(logger.ErrorMessages, m => m.Contains("Failed", StringComparison.Ordinal));
        }

        private sealed class InMemoryTestLogger : IConversionLogger
        {
            public List<string> InfoMessages { get; } = new List<string>();
            public List<string> ErrorMessages { get; } = new List<string>();

            public void LogInfo(string message) => InfoMessages.Add(message);

            public void LogError(string message, Exception? exception = null) => ErrorMessages.Add(message);
        }

        private static void CreateSamplePng(string path, int width, int height, SKColor fillColor)
        {
            using (var bitmap = new SKBitmap(width, height))
            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(fillColor);
                canvas.Flush();

                using (SKImage image = SKImage.FromBitmap(bitmap))
                using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
                using (var fileStream = File.OpenWrite(path))
                {
                    data.SaveTo(fileStream);
                }
            }
        }

        private static void CreateSampleDocx(string path)
        {
            using (WordprocessingDocument doc = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document))
            {
                MainDocumentPart mainPart = doc.AddMainDocumentPart();
                mainPart.Document = new Document();
                Body body = mainPart.Document.AppendChild(new Body());

                WordParagraph heading = body.AppendChild(new WordParagraph());
                heading.ParagraphProperties = new ParagraphProperties(new ParagraphStyleId { Val = "Heading1" });
                heading.AppendChild(new WordRun(new WordText("Aylık Proje Raporu")));

                WordParagraph para = body.AppendChild(new WordParagraph());
                para.AppendChild(new WordRun(new WordText("Bu belge LibreOffice olmadan doğrudan OpenXML + PDFsharp ile dönüştürüldü.")));

                DocumentFormat.OpenXml.Wordprocessing.Table table = body.AppendChild(new DocumentFormat.OpenXml.Wordprocessing.Table());
                TableRow headerRow = table.AppendChild(new TableRow());
                headerRow.AppendChild(new TableCell(new WordParagraph(new WordRun(new WordText("Modül")))));
                headerRow.AppendChild(new TableCell(new WordParagraph(new WordRun(new WordText("Durum")))));

                TableRow dataRow = table.AppendChild(new TableRow());
                dataRow.AppendChild(new TableCell(new WordParagraph(new WordRun(new WordText("FileConverter.Core")))));
                dataRow.AppendChild(new TableCell(new WordParagraph(new WordRun(new WordText("Hazır")))));

                mainPart.Document.Save();
            }
        }

        private static void CreateSampleSingleSlidePptx(string path)
        {
            using (PresentationDocument presentationDoc = PresentationDocument.Create(path, PresentationDocumentType.Presentation))
            {
                PresentationPart presentationPart = presentationDoc.AddPresentationPart();
                presentationPart.Presentation = new Presentation();

                SlidePart slidePart = presentationPart.AddNewPart<SlidePart>("rId1");

                var titleShape = new PresentationShape(
                    new NonVisualShapeProperties(
                        new NonVisualDrawingProperties { Id = 2U, Name = "Title 1" },
                        new NonVisualShapeDrawingProperties(),
                        new ApplicationNonVisualDrawingProperties(new PlaceholderShape { Type = PlaceholderValues.Title })),
                    new ShapeProperties(),
                    new PresentationTextBody(
                        new DocumentFormat.OpenXml.Drawing.BodyProperties(),
                        new DocumentFormat.OpenXml.Drawing.ListStyle(),
                        new DrawingParagraph(new DrawingRun(new DrawingText("Proje Sunumu"))),
                        new DrawingParagraph(new DrawingRun(new DrawingText("Türkçe metin örneği: ğüşıöç ĞÜŞİÖÇ.")))));

                var shapeTree = new ShapeTree(
                    new NonVisualGroupShapeProperties(
                        new NonVisualDrawingProperties { Id = 1U, Name = string.Empty },
                        new NonVisualGroupShapeDrawingProperties(),
                        new ApplicationNonVisualDrawingProperties()),
                    new GroupShapeProperties(),
                    titleShape);

                slidePart.Slide = new Slide(new CommonSlideData(shapeTree));
                slidePart.Slide.Save();

                presentationPart.Presentation.AppendChild(
                    new SlideIdList(new SlideId { Id = 256U, RelationshipId = "rId1" }));
                presentationPart.Presentation.Save();
            }
        }

        private void CreateRichVisualPptx(string path)
        {
            string tempImg = Path.Combine(_tempDir, "slayt_gorsel.png");
            CreateSamplePng(tempImg, 240, 140, SKColors.SteelBlue);

            using (PresentationDocument presentationDoc = PresentationDocument.Create(path, PresentationDocumentType.Presentation))
            {
                PresentationPart presentationPart = presentationDoc.AddPresentationPart();
                presentationPart.Presentation = new Presentation(
                    new SlideSize { Cx = 12192000, Cy = 6858000, Type = SlideSizeValues.Screen16x9 });

                SlidePart slidePart = presentationPart.AddNewPart<SlidePart>("rId1");
                ImagePart imagePart = slidePart.AddImagePart(ImagePartType.Png, "rImg1");
                using (var fs = File.OpenRead(tempImg))
                {
                    imagePart.FeedData(fs);
                }

                var headerBox = new PresentationShape(
                    new NonVisualShapeProperties(
                        new NonVisualDrawingProperties { Id = 2U, Name = "Banner" },
                        new NonVisualShapeDrawingProperties(),
                        new ApplicationNonVisualDrawingProperties()),
                    new DocumentFormat.OpenXml.Presentation.ShapeProperties(
                        new DocumentFormat.OpenXml.Drawing.Transform2D(
                            new DocumentFormat.OpenXml.Drawing.Offset { X = 457200, Y = 304800 },
                            new DocumentFormat.OpenXml.Drawing.Extents { Cx = 11277600, Cy = 914400 }),
                        new DocumentFormat.OpenXml.Drawing.PresetGeometry { Preset = DocumentFormat.OpenXml.Drawing.ShapeTypeValues.RoundRectangle },
                        new DocumentFormat.OpenXml.Drawing.SolidFill(new DocumentFormat.OpenXml.Drawing.RgbColorModelHex { Val = "1E3A8A" })),
                    new PresentationTextBody(
                        new DocumentFormat.OpenXml.Drawing.BodyProperties(),
                        new DocumentFormat.OpenXml.Drawing.ListStyle(),
                        new DrawingParagraph(
                            new DrawingRun(
                                new DocumentFormat.OpenXml.Drawing.RunProperties { FontSize = 2400, Bold = true },
                                new DrawingText("Görsel, Şekil ve Tablo İçeren Slayt")))));

                var picture = new DocumentFormat.OpenXml.Presentation.Picture(
                    new NonVisualPictureProperties(
                        new NonVisualDrawingProperties { Id = 3U, Name = "Picture 1" },
                        new NonVisualPictureDrawingProperties(),
                        new ApplicationNonVisualDrawingProperties()),
                    new DocumentFormat.OpenXml.Presentation.BlipFill(
                        new DocumentFormat.OpenXml.Drawing.Blip { Embed = "rImg1" }),
                    new DocumentFormat.OpenXml.Presentation.ShapeProperties(
                        new DocumentFormat.OpenXml.Drawing.Transform2D(
                            new DocumentFormat.OpenXml.Drawing.Offset { X = 457200, Y = 1524000 },
                            new DocumentFormat.OpenXml.Drawing.Extents { Cx = 3657600, Cy = 2286000 })));

                var table = new DocumentFormat.OpenXml.Drawing.Table(
                    new DocumentFormat.OpenXml.Drawing.TableGrid(
                        new DocumentFormat.OpenXml.Drawing.GridColumn { Width = 3000000 },
                        new DocumentFormat.OpenXml.Drawing.GridColumn { Width = 3000000 }),
                    new DocumentFormat.OpenXml.Drawing.TableRow(
                        new DocumentFormat.OpenXml.Drawing.TableCell(
                            new DocumentFormat.OpenXml.Drawing.TextBody(
                                new DocumentFormat.OpenXml.Drawing.BodyProperties(),
                                new DocumentFormat.OpenXml.Drawing.ListStyle(),
                                new DrawingParagraph(new DrawingRun(new DrawingText("Bileşen")))),
                            new DocumentFormat.OpenXml.Drawing.TableCellProperties()),
                        new DocumentFormat.OpenXml.Drawing.TableCell(
                            new DocumentFormat.OpenXml.Drawing.TextBody(
                                new DocumentFormat.OpenXml.Drawing.BodyProperties(),
                                new DocumentFormat.OpenXml.Drawing.ListStyle(),
                                new DrawingParagraph(new DrawingRun(new DrawingText("Durum")))),
                            new DocumentFormat.OpenXml.Drawing.TableCellProperties())) { Height = 457200 },
                    new DocumentFormat.OpenXml.Drawing.TableRow(
                        new DocumentFormat.OpenXml.Drawing.TableCell(
                            new DocumentFormat.OpenXml.Drawing.TextBody(
                                new DocumentFormat.OpenXml.Drawing.BodyProperties(),
                                new DocumentFormat.OpenXml.Drawing.ListStyle(),
                                new DrawingParagraph(new DrawingRun(new DrawingText("Tablo & Görsel")))),
                            new DocumentFormat.OpenXml.Drawing.TableCellProperties()),
                        new DocumentFormat.OpenXml.Drawing.TableCell(
                            new DocumentFormat.OpenXml.Drawing.TextBody(
                                new DocumentFormat.OpenXml.Drawing.BodyProperties(),
                                new DocumentFormat.OpenXml.Drawing.ListStyle(),
                                new DrawingParagraph(new DrawingRun(new DrawingText("Çizildi")))),
                            new DocumentFormat.OpenXml.Drawing.TableCellProperties())) { Height = 457200 });

                var tableFrame = new DocumentFormat.OpenXml.Presentation.GraphicFrame(
                    new NonVisualGraphicFrameProperties(
                        new NonVisualDrawingProperties { Id = 4U, Name = "Table 1" },
                        new NonVisualGraphicFrameDrawingProperties(),
                        new ApplicationNonVisualDrawingProperties()),
                    new DocumentFormat.OpenXml.Presentation.Transform(
                        new DocumentFormat.OpenXml.Drawing.Offset { X = 4572000, Y = 1524000 },
                        new DocumentFormat.OpenXml.Drawing.Extents { Cx = 6858000, Cy = 1828800 }),
                    new DocumentFormat.OpenXml.Drawing.Graphic(
                        new DocumentFormat.OpenXml.Drawing.GraphicData(table)
                        {
                            Uri = "http://schemas.openxmlformats.org/drawingml/2006/table"
                        }));

                var shapeTree = new ShapeTree(
                    new NonVisualGroupShapeProperties(
                        new NonVisualDrawingProperties { Id = 1U, Name = string.Empty },
                        new NonVisualGroupShapeDrawingProperties(),
                        new ApplicationNonVisualDrawingProperties()),
                    new GroupShapeProperties(),
                    headerBox,
                    picture,
                    tableFrame);

                var background = new Background(
                    new BackgroundProperties(
                        new DocumentFormat.OpenXml.Drawing.SolidFill(
                            new DocumentFormat.OpenXml.Drawing.RgbColorModelHex { Val = "F8FAFC" })));

                slidePart.Slide = new Slide(new CommonSlideData(background, shapeTree));
                slidePart.Slide.Save();

                presentationPart.Presentation.AppendChild(
                    new SlideIdList(new SlideId { Id = 256U, RelationshipId = "rId1" }));
                presentationPart.Presentation.Save();
            }
        }

        private sealed class DummyCsvConverter : DocumentConverterBase
        {
            public override string Name => "Custom CSV Converter";
            public override IReadOnlyCollection<string> SupportedInputExtensions => new[] { ".csv" };
            public override IReadOnlyCollection<TargetFormat> SupportedTargetFormats => new[] { TargetFormat.Pdf };

            protected override void ExecuteConversion(
                string validatedInputPath,
                string outputPath,
                ConversionRequest request,
                CancellationToken cancellationToken)
            {
                File.WriteAllText(outputPath, "%PDF-1.4 dummy");
            }
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_tempDir))
                {
                    Directory.Delete(_tempDir, recursive: true);
                }
            }
            catch (IOException)
            {
            }
        }
    }
}
