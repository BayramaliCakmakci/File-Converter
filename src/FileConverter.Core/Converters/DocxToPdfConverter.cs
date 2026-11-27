using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Infrastructure;
using FileConverter.Core.Models;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using DrawingBlip = DocumentFormat.OpenXml.Drawing.Blip;

namespace FileConverter.Core.Converters
{
    public sealed class DocxToPdfConverter : DocumentConverterBase
    {
        private static readonly string[] Extensions = { ".docx" };
        private static readonly TargetFormat[] Targets = { TargetFormat.Pdf };
        private readonly IPlatformServices? _platformServices;

        public DocxToPdfConverter(IPlatformServices? platformServices = null)
        {
            _platformServices = platformServices;
        }

        public override string Name => "OpenXML + PDFsharp DOCX to PDF Converter";

        public override IReadOnlyCollection<string> SupportedInputExtensions => Extensions;

        public override IReadOnlyCollection<TargetFormat> SupportedTargetFormats => Targets;

        protected override void OnBeforeConvert(ConversionRequest request)
        {
            SystemFontResolver.EnsureRegistered(_platformServices);
        }

        protected override void ExecuteConversion(
            string validatedInputPath,
            string outputPath,
            ConversionRequest request,
            CancellationToken cancellationToken)
        {
            try
            {
                using (WordprocessingDocument wordDoc = WordprocessingDocument.Open(validatedInputPath, false))
                using (var pdfDoc = new PdfDocument())
                using (var writer = new PdfPageWriter(pdfDoc, PdfSharp.PageSize.A4, PageOrientation.Portrait))
                {
                    pdfDoc.Info.Title = Path.GetFileNameWithoutExtension(validatedInputPath);
                    pdfDoc.Info.Creator = "FileConverter (.NET)";

                    MainDocumentPart? mainPart = wordDoc.MainDocumentPart;
                    Body? body = mainPart?.Document?.Body;
                    if (body == null)
                    {
                        throw new InvalidOperationException("DOCX document does not contain a valid body.");
                    }

                    RenderHeaderOrFooter(mainPart!.HeaderParts.Select(p => p.Header), writer);
                    RenderContainerElements(body, mainPart, writer, cancellationToken);
                    RenderHeaderOrFooter(mainPart.FooterParts.Select(p => p.Footer), writer);

                    pdfDoc.Save(outputPath);
                }
            }
            catch (OpenXmlPackageException ex)
            {
                throw new InvalidOperationException("Unable to open DOCX file. It may be corrupted or password-protected.", ex);
            }
        }

        private static void RenderHeaderOrFooter(IEnumerable<OpenXmlPartRootElement?> parts, PdfPageWriter writer)
        {
            var metaFont = new XFont("Segoe UI", 9.0, XFontStyleEx.Italic);
            foreach (OpenXmlPartRootElement? root in parts)
            {
                if (root == null)
                {
                    continue;
                }

                string combined = string.Join(
                    " | ",
                    root.Descendants<Paragraph>()
                        .Select(ExtractParagraphText)
                        .Where(t => !string.IsNullOrWhiteSpace(t))
                        .Select(t => t.Trim()));

                if (!string.IsNullOrWhiteSpace(combined))
                {
                    writer.WriteParagraph(combined, metaFont, XBrushes.Gray, 8.0, XStringAlignment.Far);
                }
            }
        }

        private static void RenderContainerElements(
            OpenXmlCompositeElement container,
            MainDocumentPart mainPart,
            PdfPageWriter writer,
            CancellationToken cancellationToken)
        {
            foreach (OpenXmlElement element in container.ChildElements)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (element is Paragraph paragraph)
                {
                    RenderParagraph(paragraph, mainPart, writer, cancellationToken);
                }
                else if (element is Table table)
                {
                    RenderTable(table, mainPart, writer, cancellationToken);
                }
                else if (element is SdtBlock sdtBlock && sdtBlock.SdtContentBlock != null)
                {
                    RenderContainerElements(sdtBlock.SdtContentBlock, mainPart, writer, cancellationToken);
                }
                else if (element is SdtContentBlock contentBlock)
                {
                    RenderContainerElements(contentBlock, mainPart, writer, cancellationToken);
                }
            }
        }

        private static void RenderParagraph(
            Paragraph paragraph,
            MainDocumentPart mainPart,
            PdfPageWriter writer,
            CancellationToken cancellationToken)
        {
            PageBreakBefore? breakBefore = paragraph.ParagraphProperties?.PageBreakBefore;
            if (breakBefore != null && (breakBefore.Val == null || breakBefore.Val.Value) && writer.HasContentOnCurrentPage)
            {
                writer.StartNewPage();
            }

            List<DrawingBlip> directBlips = CollectDirectBlips(paragraph).ToList();
            foreach (DrawingBlip blip in directBlips)
            {
                RenderBlipImage(blip, mainPart, writer);
            }

            IReadOnlyList<string> pageSegments = ExtractParagraphSegments(paragraph);
            bool wroteAnyText = false;

            XStringAlignment alignment = ResolveAlignment(paragraph.ParagraphProperties?.Justification?.Val?.Value);
            (XFont font, XBrush brush, double spacingAfter) = ResolveParagraphTypography(paragraph);
            string bulletPrefix = paragraph.ParagraphProperties?.NumberingProperties != null ? "• " : string.Empty;
            bool prefixPending = !string.IsNullOrEmpty(bulletPrefix);

            for (int i = 0; i < pageSegments.Count; i++)
            {
                string segment = pageSegments[i];
                if (!string.IsNullOrWhiteSpace(segment))
                {
                    string prefix = prefixPending ? bulletPrefix : string.Empty;
                    prefixPending = false;
                    writer.WriteParagraph(prefix + segment, font, brush, spacingAfter, alignment);
                    wroteAnyText = true;
                }

                if (i < pageSegments.Count - 1)
                {
                    writer.StartNewPage();
                }
            }

            if (!wroteAnyText && pageSegments.Count == 1 && directBlips.Count == 0)
            {
                writer.AddVerticalSpace(6.0);
            }

            foreach (TextBoxContent textBox in CollectTextBoxes(paragraph))
            {
                RenderContainerElements(textBox, mainPart, writer, cancellationToken);
            }
        }

        private static void RenderTable(
            Table table,
            MainDocumentPart mainPart,
            PdfPageWriter writer,
            CancellationToken cancellationToken)
        {
            var tableFont = new XFont("Segoe UI", 9.5, XFontStyleEx.Regular);
            var rows = new List<IReadOnlyList<string>>();
            var tableImages = new List<DrawingBlip>();
            var nestedTables = new List<Table>();

            foreach (TableRow row in table.Elements<TableRow>())
            {
                var cells = new List<string>();
                foreach (TableCell cell in row.Elements<TableCell>())
                {
                    List<Paragraph> cellParagraphs = CollectCellParagraphs(cell);
                    foreach (Paragraph cellPara in cellParagraphs)
                    {
                        tableImages.AddRange(CollectDirectBlips(cellPara));
                    }

                    nestedTables.AddRange(cell.Elements<Table>());

                    string cellText = string.Join(
                        "\n",
                        cellParagraphs
                            .Select(ExtractParagraphText)
                            .Where(t => !string.IsNullOrWhiteSpace(t)));
                    cells.Add(cellText);
                }

                if (cells.Count > 0)
                {
                    rows.Add(cells);
                }
            }

            if (rows.Count > 0)
            {
                writer.WriteTable(rows, tableFont);
            }

            foreach (DrawingBlip blip in tableImages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RenderBlipImage(blip, mainPart, writer);
            }

            foreach (Table nested in nestedTables)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RenderTable(nested, mainPart, writer, cancellationToken);
            }
        }

        private static List<Paragraph> CollectCellParagraphs(OpenXmlCompositeElement cell)
        {
            var paragraphs = new List<Paragraph>();
            foreach (OpenXmlElement child in cell.ChildElements)
            {
                if (child is Paragraph p)
                {
                    paragraphs.Add(p);
                }
                else if (child is SdtBlock sdt && sdt.SdtContentBlock != null)
                {
                    paragraphs.AddRange(CollectCellParagraphs(sdt.SdtContentBlock));
                }
            }

            return paragraphs;
        }

        private static IEnumerable<DrawingBlip> CollectDirectBlips(Paragraph paragraph)
        {
            var blips = new List<DrawingBlip>();
            WalkAvoidingAlternateDuplicates(paragraph, node =>
            {
                if (node is TextBoxContent)
                {
                    return false;
                }

                if (node is DrawingBlip blip)
                {
                    blips.Add(blip);
                }

                return true;
            });
            return blips;
        }

        private static IEnumerable<TextBoxContent> CollectTextBoxes(Paragraph paragraph)
        {
            var boxes = new List<TextBoxContent>();
            WalkAvoidingAlternateDuplicates(paragraph, node =>
            {
                if (node is TextBoxContent box)
                {
                    boxes.Add(box);
                    return false;
                }

                return true;
            });
            return boxes;
        }

        private static string ExtractParagraphText(Paragraph paragraph)
        {
            return string.Join("\n", ExtractParagraphSegments(paragraph));
        }

        private static IReadOnlyList<string> ExtractParagraphSegments(Paragraph paragraph)
        {
            var segments = new List<string>();
            var current = new StringBuilder();

            WalkAvoidingAlternateDuplicates(paragraph, node =>
            {
                if (node is TextBoxContent)
                {
                    return false;
                }

                if (node is Text textNode)
                {
                    current.Append(textNode.Text);
                }
                else if (node is TabChar)
                {
                    current.Append("    ");
                }
                else if (node is Break br)
                {
                    if (br.Type != null && br.Type.Value == BreakValues.Page)
                    {
                        segments.Add(current.ToString());
                        current.Clear();
                    }
                    else
                    {
                        current.Append('\n');
                    }
                }

                return true;
            });

            segments.Add(current.ToString());
            return segments;
        }

        private static void WalkAvoidingAlternateDuplicates(OpenXmlElement root, Func<OpenXmlElement, bool> visitor)
        {
            foreach (OpenXmlElement child in root.ChildElements)
            {
                if (child is AlternateContent alt)
                {
                    OpenXmlElement? branch = (OpenXmlElement?)alt.GetFirstChild<AlternateContentChoice>()
                                             ?? alt.GetFirstChild<AlternateContentFallback>();
                    if (branch != null)
                    {
                        WalkAvoidingAlternateDuplicates(branch, visitor);
                    }
                    continue;
                }

                if (visitor(child))
                {
                    WalkAvoidingAlternateDuplicates(child, visitor);
                }
            }
        }

        private static void RenderBlipImage(DrawingBlip blip, MainDocumentPart mainPart, PdfPageWriter writer)
        {
            string? embedId = blip.Embed?.Value;
            if (string.IsNullOrEmpty(embedId))
            {
                return;
            }

            try
            {
                if (mainPart.GetPartById(embedId) is ImagePart imagePart)
                {
                    using (Stream imageStream = imagePart.GetStream(FileMode.Open, FileAccess.Read))
                    using (var memoryStream = new MemoryStream())
                    {
                        imageStream.CopyTo(memoryStream);
                        writer.WriteImageBytes(memoryStream.ToArray());
                    }
                }
            }
            catch
            {
                // Skip unsupported embedded vector images (e.g., WMF/EMF) without failing the document.
            }
        }

        private static (XFont Font, XBrush Brush, double SpacingAfter) ResolveParagraphTypography(Paragraph paragraph)
        {
            string? styleId = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value;
            List<Run> runs = paragraph.Elements<Run>().ToList();
            RunProperties? firstRunProps = runs.FirstOrDefault()?.RunProperties;

            XBrush brush = ResolveRunBrush(firstRunProps);

            if (!string.IsNullOrEmpty(styleId) &&
                (styleId.StartsWith("Heading1", StringComparison.OrdinalIgnoreCase) ||
                 styleId.Equals("Title", StringComparison.OrdinalIgnoreCase) ||
                 styleId.Equals("Balk1", StringComparison.OrdinalIgnoreCase)))
            {
                return (new XFont("Segoe UI", 18.0, XFontStyleEx.Bold), brush, 10.0);
            }

            if (!string.IsNullOrEmpty(styleId) &&
                (styleId.StartsWith("Heading", StringComparison.OrdinalIgnoreCase) ||
                 styleId.Equals("Subtitle", StringComparison.OrdinalIgnoreCase)))
            {
                return (new XFont("Segoe UI", 14.5, XFontStyleEx.Bold), brush, 8.0);
            }

            double fontSize = 11.0;
            if (firstRunProps?.FontSize?.Val?.Value != null &&
                double.TryParse(firstRunProps.FontSize.Val.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double halfPoints))
            {
                fontSize = Math.Max(7.5, Math.Min(halfPoints / 2.0, 36.0));
            }

            bool isBold = runs.Count > 0 && runs.All(r => r.RunProperties?.Bold != null);
            bool isItalic = runs.Count > 0 && runs.All(r => r.RunProperties?.Italic != null);

            XFontStyleEx style = (isBold, isItalic) switch
            {
                (true, true) => XFontStyleEx.BoldItalic,
                (true, false) => XFontStyleEx.Bold,
                (false, true) => XFontStyleEx.Italic,
                _ => XFontStyleEx.Regular
            };

            return (new XFont("Segoe UI", fontSize, style), brush, 6.0);
        }

        private static XBrush ResolveRunBrush(RunProperties? runProperties)
        {
            string? hex = runProperties?.Color?.Val?.Value;
            if (!string.IsNullOrWhiteSpace(hex) && hex.Length == 6 &&
                !hex.Equals("auto", StringComparison.OrdinalIgnoreCase) &&
                byte.TryParse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r) &&
                byte.TryParse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g) &&
                byte.TryParse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
            {
                return new XSolidBrush(XColor.FromArgb(255, r, g, b));
            }

            return XBrushes.Black;
        }

        private static XStringAlignment ResolveAlignment(JustificationValues? justification)
        {
            if (justification == null)
            {
                return XStringAlignment.Near;
            }

            if (justification.Value == JustificationValues.Center)
            {
                return XStringAlignment.Center;
            }

            if (justification.Value == JustificationValues.Right)
            {
                return XStringAlignment.Far;
            }

            return XStringAlignment.Near;
        }
    }
}
