using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using FileConverter.Core.Models;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace FileConverter.Core.Converters
{
    public sealed class PdfToTextConverter : DocumentConverterBase
    {
        private static readonly string[] Extensions = { ".pdf" };
        private static readonly TargetFormat[] Targets =
        {
            TargetFormat.Docx,
            TargetFormat.Pptx,
            TargetFormat.Md,
            TargetFormat.Txt
        };

        private const int MaxLinesPerSlide = 14;

        public override string Name => "PdfPig PDF to Document Converter";

        public override IReadOnlyCollection<string> SupportedInputExtensions => Extensions;

        public override IReadOnlyCollection<TargetFormat> SupportedTargetFormats => Targets;

        private sealed class ExtractedLine
        {
            public string Text { get; }
            public bool IsHeading { get; }

            public ExtractedLine(string text, bool isHeading)
            {
                Text = text;
                IsHeading = isHeading;
            }
        }

        private sealed class ExtractedPage
        {
            public int PageNumber { get; }
            public string RawText { get; }
            public IReadOnlyList<ExtractedLine> Lines { get; }

            public ExtractedPage(int pageNumber, string rawText, IReadOnlyList<ExtractedLine> lines)
            {
                PageNumber = pageNumber;
                RawText = rawText;
                Lines = lines;
            }
        }

        protected override void ExecuteConversion(
            string validatedInputPath,
            string outputPath,
            ConversionRequest request,
            CancellationToken cancellationToken)
        {
            var pages = new List<ExtractedPage>();

            using (PdfDocument pdf = PdfDocument.Open(validatedInputPath))
            {
                int pageIndex = 1;
                foreach (Page page in pdf.GetPages())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    pages.Add(ExtractPage(page, pageIndex++));
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            switch (request.TargetFormat)
            {
                case TargetFormat.Txt:
                    WritePlainText(pages, outputPath);
                    break;
                case TargetFormat.Md:
                    WriteMarkdownDocument(pages, outputPath);
                    break;
                case TargetFormat.Docx:
                    WriteWordDocument(pages, outputPath);
                    break;
                case TargetFormat.Pptx:
                    WritePowerPointDocument(pages, outputPath);
                    break;
                default:
                    throw new NotSupportedException($"Unsupported target format: {request.TargetFormat}");
            }
        }

        private static ExtractedPage ExtractPage(Page page, int pageNumber)
        {
            string rawText = ContentOrderTextExtractor.GetText(page) ?? string.Empty;
            List<Word> words = page.GetWords().Where(w => !string.IsNullOrWhiteSpace(w.Text)).ToList();

            if (words.Count == 0)
            {
                List<ExtractedLine> fallbackLines = SplitLines(rawText)
                    .Where(l => !string.IsNullOrWhiteSpace(l))
                    .Select(l => new ExtractedLine(l.Trim(), isHeading: false))
                    .ToList();
                return new ExtractedPage(pageNumber, rawText, fallbackLines);
            }

            // Group words into visual lines using PDF Y-coordinates (top-to-bottom).
            List<Word> sortedByTop = words
                .OrderByDescending(w => w.BoundingBox.Bottom)
                .ThenBy(w => w.BoundingBox.Left)
                .ToList();

            var wordLines = new List<(List<Word> Words, double ReferenceY)>();
            foreach (Word word in sortedByTop)
            {
                double y = word.BoundingBox.Bottom;
                double tolerance = Math.Max(3.0, word.BoundingBox.Height * 0.45);

                int matchIndex = -1;
                for (int i = wordLines.Count - 1; i >= 0; i--)
                {
                    if (Math.Abs(wordLines[i].ReferenceY - y) <= tolerance)
                    {
                        matchIndex = i;
                        break;
                    }
                }

                if (matchIndex >= 0)
                {
                    wordLines[matchIndex].Words.Add(word);
                }
                else
                {
                    wordLines.Add((new List<Word> { word }, y));
                }
            }

            var measuredLines = new List<(string Text, double Height)>();
            foreach ((List<Word> lineWords, _) in wordLines.OrderByDescending(l => l.ReferenceY))
            {
                List<Word> ordered = lineWords.OrderBy(w => w.BoundingBox.Left).ToList();
                string lineText = string.Join(" ", ordered.Select(w => w.Text.Trim())).Trim();
                if (string.IsNullOrWhiteSpace(lineText))
                {
                    continue;
                }

                double avgHeight = ordered.Average(w => Math.Max(1.0, w.BoundingBox.Height));
                measuredLines.Add((lineText, avgHeight));
            }

            double medianHeight = ComputeMedianHeight(measuredLines);
            bool allowHeadingDetection = measuredLines.Count > 1 && medianHeight > 0;

            List<ExtractedLine> extractedLines = measuredLines
                .Select(item =>
                {
                    bool isHeading = allowHeadingDetection
                                     && item.Height >= medianHeight * 1.22
                                     && item.Text.Length <= 120;
                    return new ExtractedLine(item.Text, isHeading);
                })
                .ToList();

            return new ExtractedPage(pageNumber, rawText, extractedLines);
        }

        private static double ComputeMedianHeight(IReadOnlyList<(string Text, double Height)> lines)
        {
            if (lines.Count == 0)
            {
                return 0;
            }

            List<double> sorted = lines.Select(l => l.Height).OrderBy(h => h).ToList();
            int mid = sorted.Count / 2;
            return sorted.Count % 2 == 1
                ? sorted[mid]
                : (sorted[mid - 1] + sorted[mid]) / 2.0;
        }

        private static IEnumerable<string> SplitLines(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }

        private static void WritePlainText(IReadOnlyList<ExtractedPage> pages, string outputPath)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < pages.Count; i++)
            {
                if (pages.Count > 1)
                {
                    sb.AppendLine($"--- Page {pages[i].PageNumber} ---");
                }

                string content = pages[i].Lines.Count > 0
                    ? string.Join(Environment.NewLine, pages[i].Lines.Select(l => l.Text))
                    : pages[i].RawText.Trim();

                sb.AppendLine(content);
                if (i < pages.Count - 1)
                {
                    sb.AppendLine();
                }
            }

            File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static void WriteMarkdownDocument(IReadOnlyList<ExtractedPage> pages, string outputPath)
        {
            var sb = new StringBuilder();

            for (int i = 0; i < pages.Count; i++)
            {
                ExtractedPage page = pages[i];
                if (i > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("---");
                    sb.AppendLine();
                }

                if (pages.Count > 1)
                {
                    sb.AppendLine($"<!-- Page {page.PageNumber} -->");
                }

                if (page.Lines.Count == 0)
                {
                    sb.AppendLine("*(No extractable text on this page)*");
                    continue;
                }

                foreach (ExtractedLine line in page.Lines)
                {
                    if (line.IsHeading)
                    {
                        sb.AppendLine("## " + line.Text);
                        sb.AppendLine();
                    }
                    else if (IsBulletLine(line.Text, out string bulletBody))
                    {
                        sb.AppendLine("- " + bulletBody);
                    }
                    else
                    {
                        sb.AppendLine(line.Text);
                        sb.AppendLine();
                    }
                }
            }

            File.WriteAllText(outputPath, sb.ToString().TrimEnd() + Environment.NewLine, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        private static bool IsBulletLine(string text, out string body)
        {
            string trimmed = text.TrimStart();
            if (trimmed.StartsWith("• ", StringComparison.Ordinal) ||
                trimmed.StartsWith("- ", StringComparison.Ordinal) ||
                trimmed.StartsWith("* ", StringComparison.Ordinal))
            {
                body = trimmed.Substring(2).Trim();
                return !string.IsNullOrEmpty(body);
            }

            if (trimmed.StartsWith("•", StringComparison.Ordinal) && trimmed.Length > 1)
            {
                body = trimmed.Substring(1).Trim();
                return !string.IsNullOrEmpty(body);
            }

            body = string.Empty;
            return false;
        }

        private static void WriteWordDocument(IReadOnlyList<ExtractedPage> pages, string outputPath)
        {
            using (WordprocessingDocument wordDoc = WordprocessingDocument.Create(outputPath, WordprocessingDocumentType.Document))
            {
                MainDocumentPart mainPart = wordDoc.AddMainDocumentPart();
                AddDefaultWordStyles(mainPart);

                mainPart.Document = new W.Document();
                W.Body body = mainPart.Document.AppendChild(new W.Body());

                for (int i = 0; i < pages.Count; i++)
                {
                    if (i > 0)
                    {
                        W.Paragraph pageBreakPara = body.AppendChild(new W.Paragraph());
                        pageBreakPara.AppendChild(new W.Run(new W.Break { Type = W.BreakValues.Page }));
                    }

                    ExtractedPage page = pages[i];
                    if (page.Lines.Count == 0)
                    {
                        body.AppendChild(new W.Paragraph(new W.Run(new W.Text(string.Empty))));
                        continue;
                    }

                    foreach (ExtractedLine line in page.Lines)
                    {
                        W.Paragraph paragraph = body.AppendChild(new W.Paragraph());

                        if (line.IsHeading)
                        {
                            paragraph.ParagraphProperties = new W.ParagraphProperties(
                                new W.ParagraphStyleId { Val = "Heading1" },
                                new W.SpacingBetweenLines { Before = "160", After = "120" });

                            var headingRunProps = new W.RunProperties(
                                new W.Bold(),
                                new W.Color { Val = "1E3A8A" },
                                new W.FontSize { Val = "30" });

                            paragraph.AppendChild(new W.Run(
                                headingRunProps,
                                new W.Text(line.Text) { Space = SpaceProcessingModeValues.Preserve }));
                        }
                        else
                        {
                            paragraph.ParagraphProperties = new W.ParagraphProperties(
                                new W.SpacingBetweenLines { After = "100" });

                            var bodyRunProps = new W.RunProperties(
                                new W.FontSize { Val = "22" });

                            paragraph.AppendChild(new W.Run(
                                bodyRunProps,
                                new W.Text(line.Text) { Space = SpaceProcessingModeValues.Preserve }));
                        }
                    }
                }

                body.AppendChild(new W.SectionProperties(
                    new W.PageSize { Width = 11906U, Height = 16838U },
                    new W.PageMargin { Top = 1134, Right = 1134U, Bottom = 1134, Left = 1134U }));

                mainPart.Document.Save();
            }
        }

        private static void AddDefaultWordStyles(MainDocumentPart mainPart)
        {
            StyleDefinitionsPart stylePart = mainPart.AddNewPart<StyleDefinitionsPart>();
            stylePart.Styles = new W.Styles(
                new W.Style(
                    new W.StyleName { Val = "Normal" },
                    new W.PrimaryStyle())
                {
                    Type = W.StyleValues.Paragraph,
                    StyleId = "Normal",
                    Default = true
                },
                new W.Style(
                    new W.StyleName { Val = "heading 1" },
                    new W.BasedOn { Val = "Normal" },
                    new W.NextParagraphStyle { Val = "Normal" },
                    new W.PrimaryStyle(),
                    new W.StyleRunProperties(
                        new W.Bold(),
                        new W.Color { Val = "1E3A8A" },
                        new W.FontSize { Val = "30" }))
                {
                    Type = W.StyleValues.Paragraph,
                    StyleId = "Heading1"
                });
            stylePart.Styles.Save();
        }

        private static void WritePowerPointDocument(IReadOnlyList<ExtractedPage> pages, string outputPath)
        {
            using (PresentationDocument presentationDoc = PresentationDocument.Create(outputPath, PresentationDocumentType.Presentation))
            {
                PresentationPart presentationPart = presentationDoc.AddPresentationPart();
                var presentation = new P.Presentation();
                presentationPart.Presentation = presentation;

                SlideLayoutPart slideLayoutPart = CreatePresentationStructure(presentationPart, presentation);
                var slideIdList = new P.SlideIdList();

                uint slideId = 256U;
                int relationshipCounter = 10;

                IReadOnlyList<ExtractedPage> effectivePages = pages.Count > 0
                    ? pages
                    : new[] { new ExtractedPage(1, string.Empty, Array.Empty<ExtractedLine>()) };

                foreach (ExtractedPage page in effectivePages)
                {
                    string defaultTitle = $"Page {page.PageNumber}";
                    List<ExtractedLine> remainingLines = page.Lines.ToList();
                    string slideTitle = defaultTitle;

                    if (remainingLines.Count > 0 && (remainingLines[0].IsHeading || remainingLines[0].Text.Length <= 80))
                    {
                        slideTitle = remainingLines[0].Text;
                        remainingLines.RemoveAt(0);
                    }

                    List<List<ExtractedLine>> chunks = ChunkLines(remainingLines, MaxLinesPerSlide);
                    for (int chunkIndex = 0; chunkIndex < chunks.Count; chunkIndex++)
                    {
                        string relId = $"rIdSlide{relationshipCounter++}";
                        SlidePart slidePart = presentationPart.AddNewPart<SlidePart>(relId);
                        slidePart.AddPart(slideLayoutPart);

                        string effectiveTitle = chunkIndex == 0
                            ? slideTitle
                            : $"{slideTitle} ({chunkIndex + 1})";

                        slidePart.Slide = BuildSlide(effectiveTitle, chunks[chunkIndex]);
                        slidePart.Slide.Save();

                        slideIdList.AppendChild(new P.SlideId
                        {
                            Id = slideId++,
                            RelationshipId = relId
                        });
                    }
                }

                presentation.SlideIdList = slideIdList;
                presentation.Save();
            }
        }

        private static List<List<ExtractedLine>> ChunkLines(IReadOnlyList<ExtractedLine> lines, int chunkSize)
        {
            var chunks = new List<List<ExtractedLine>>();
            if (lines.Count == 0)
            {
                chunks.Add(new List<ExtractedLine>());
                return chunks;
            }

            for (int i = 0; i < lines.Count; i += chunkSize)
            {
                chunks.Add(lines.Skip(i).Take(chunkSize).ToList());
            }

            return chunks;
        }

        private static SlideLayoutPart CreatePresentationStructure(PresentationPart presentationPart, P.Presentation presentation)
        {
            SlideMasterPart slideMasterPart = presentationPart.AddNewPart<SlideMasterPart>("rIdMaster1");
            ThemePart themePart = slideMasterPart.AddNewPart<ThemePart>("rIdTheme1");
            themePart.Theme = CreateDefaultTheme();
            themePart.Theme.Save();

            SlideLayoutPart slideLayoutPart = slideMasterPart.AddNewPart<SlideLayoutPart>("rIdLayout1");
            slideLayoutPart.SlideLayout = new P.SlideLayout(
                new P.CommonSlideData(new P.ShapeTree(
                    new P.NonVisualGroupShapeProperties(
                        new P.NonVisualDrawingProperties { Id = 1U, Name = string.Empty },
                        new P.NonVisualGroupShapeDrawingProperties(),
                        new P.ApplicationNonVisualDrawingProperties()),
                    new P.GroupShapeProperties(new A.TransformGroup()))),
                new P.ColorMapOverride(new A.MasterColorMapping()))
            {
                Type = P.SlideLayoutValues.Blank
            };
            slideLayoutPart.SlideLayout.Save();

            slideMasterPart.SlideMaster = new P.SlideMaster(
                new P.CommonSlideData(new P.ShapeTree(
                    new P.NonVisualGroupShapeProperties(
                        new P.NonVisualDrawingProperties { Id = 1U, Name = string.Empty },
                        new P.NonVisualGroupShapeDrawingProperties(),
                        new P.ApplicationNonVisualDrawingProperties()),
                    new P.GroupShapeProperties(new A.TransformGroup()))),
                new P.ColorMap
                {
                    Background1 = A.ColorSchemeIndexValues.Light1,
                    Text1 = A.ColorSchemeIndexValues.Dark1,
                    Background2 = A.ColorSchemeIndexValues.Light2,
                    Text2 = A.ColorSchemeIndexValues.Dark2,
                    Accent1 = A.ColorSchemeIndexValues.Accent1,
                    Accent2 = A.ColorSchemeIndexValues.Accent2,
                    Accent3 = A.ColorSchemeIndexValues.Accent3,
                    Accent4 = A.ColorSchemeIndexValues.Accent4,
                    Accent5 = A.ColorSchemeIndexValues.Accent5,
                    Accent6 = A.ColorSchemeIndexValues.Accent6,
                    Hyperlink = A.ColorSchemeIndexValues.Hyperlink,
                    FollowedHyperlink = A.ColorSchemeIndexValues.FollowedHyperlink
                },
                new P.SlideLayoutIdList(
                    new P.SlideLayoutId { Id = 2147483649U, RelationshipId = "rIdLayout1" }));
            slideMasterPart.SlideMaster.Save();

            presentation.SlideMasterIdList = new P.SlideMasterIdList(
                new P.SlideMasterId { Id = 2147483648U, RelationshipId = "rIdMaster1" });
            presentation.SlideSize = new P.SlideSize
            {
                Cx = 12192000,
                Cy = 6858000,
                Type = P.SlideSizeValues.Screen16x9
            };
            presentation.NotesSize = new P.NotesSize
            {
                Cx = 6858000,
                Cy = 9144000
            };
            presentation.DefaultTextStyle = new P.DefaultTextStyle();

            return slideLayoutPart;
        }

        private static P.Slide BuildSlide(string titleText, IReadOnlyList<ExtractedLine> bodyLines)
        {
            var titleShape = new P.Shape(
                new P.NonVisualShapeProperties(
                    new P.NonVisualDrawingProperties { Id = 2U, Name = "Slide Title" },
                    new P.NonVisualShapeDrawingProperties(new A.ShapeLocks { NoGrouping = true }),
                    new P.ApplicationNonVisualDrawingProperties()),
                new P.ShapeProperties(
                    new A.Transform2D(
                        new A.Offset { X = 548640L, Y = 365760L },
                        new A.Extents { Cx = 11094720L, Cy = 822960L }),
                    new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }),
                new P.TextBody(
                    new A.BodyProperties { Wrap = A.TextWrappingValues.Square },
                    new A.ListStyle(),
                    new A.Paragraph(
                        new A.Run(
                            new A.RunProperties(
                                new A.SolidFill(new A.RgbColorModelHex { Val = "1E3A8A" }))
                            {
                                FontSize = 2400,
                                Bold = true
                            },
                            new A.Text(titleText)))));

            var bodyTextBody = new P.TextBody(
                new A.BodyProperties { Wrap = A.TextWrappingValues.Square },
                new A.ListStyle());

            if (bodyLines.Count == 0)
            {
                bodyTextBody.AppendChild(new A.Paragraph(new A.EndParagraphRunProperties { Language = "en-US" }));
            }
            else
            {
                foreach (ExtractedLine line in bodyLines)
                {
                    var runProps = new A.RunProperties(
                        new A.SolidFill(new A.RgbColorModelHex { Val = line.IsHeading ? "1E3A8A" : "1E293B" }))
                    {
                        FontSize = line.IsHeading ? 1900 : 1500,
                        Bold = line.IsHeading
                    };

                    bodyTextBody.AppendChild(new A.Paragraph(
                        new A.Run(runProps, new A.Text(line.Text))));
                }
            }

            var contentShape = new P.Shape(
                new P.NonVisualShapeProperties(
                    new P.NonVisualDrawingProperties { Id = 3U, Name = "Slide Content" },
                    new P.NonVisualShapeDrawingProperties(new A.ShapeLocks { NoGrouping = true }),
                    new P.ApplicationNonVisualDrawingProperties()),
                new P.ShapeProperties(
                    new A.Transform2D(
                        new A.Offset { X = 548640L, Y = 1325880L },
                        new A.Extents { Cx = 11094720L, Cy = 5029200L }),
                    new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }),
                bodyTextBody);

            var shapeTree = new P.ShapeTree(
                new P.NonVisualGroupShapeProperties(
                    new P.NonVisualDrawingProperties { Id = 1U, Name = string.Empty },
                    new P.NonVisualGroupShapeDrawingProperties(),
                    new P.ApplicationNonVisualDrawingProperties()),
                new P.GroupShapeProperties(new A.TransformGroup()),
                titleShape,
                contentShape);

            return new P.Slide(
                new P.CommonSlideData(shapeTree),
                new P.ColorMapOverride(new A.MasterColorMapping()));
        }

        private static A.Theme CreateDefaultTheme()
        {
            return new A.Theme(
                new A.ThemeElements(
                    new A.ColorScheme(
                        new A.Dark1Color(new A.SystemColor { Val = A.SystemColorValues.WindowText, LastColor = "000000" }),
                        new A.Light1Color(new A.SystemColor { Val = A.SystemColorValues.Window, LastColor = "FFFFFF" }),
                        new A.Dark2Color(new A.RgbColorModelHex { Val = "1E293B" }),
                        new A.Light2Color(new A.RgbColorModelHex { Val = "F8FAFC" }),
                        new A.Accent1Color(new A.RgbColorModelHex { Val = "2563EB" }),
                        new A.Accent2Color(new A.RgbColorModelHex { Val = "0EA5E9" }),
                        new A.Accent3Color(new A.RgbColorModelHex { Val = "10B981" }),
                        new A.Accent4Color(new A.RgbColorModelHex { Val = "F59E0B" }),
                        new A.Accent5Color(new A.RgbColorModelHex { Val = "6366F1" }),
                        new A.Accent6Color(new A.RgbColorModelHex { Val = "EC4899" }),
                        new A.Hyperlink(new A.RgbColorModelHex { Val = "2563EB" }),
                        new A.FollowedHyperlinkColor(new A.RgbColorModelHex { Val = "7C3AED" }))
                    { Name = "FileConverterTheme" },
                    new A.FontScheme(
                        new A.MajorFont(
                            new A.LatinFont { Typeface = "Segoe UI" },
                            new A.EastAsianFont { Typeface = string.Empty },
                            new A.ComplexScriptFont { Typeface = string.Empty }),
                        new A.MinorFont(
                            new A.LatinFont { Typeface = "Segoe UI" },
                            new A.EastAsianFont { Typeface = string.Empty },
                            new A.ComplexScriptFont { Typeface = string.Empty }))
                    { Name = "FileConverterFonts" },
                    new A.FormatScheme(
                        new A.FillStyleList(
                            new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor }),
                            new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor }),
                            new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor })),
                        new A.LineStyleList(
                            new A.Outline(new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor })) { Width = 9525 },
                            new A.Outline(new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor })) { Width = 19050 },
                            new A.Outline(new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor })) { Width = 25400 }),
                        new A.EffectStyleList(
                            new A.EffectStyle(new A.EffectList()),
                            new A.EffectStyle(new A.EffectList()),
                            new A.EffectStyle(new A.EffectList())),
                        new A.BackgroundFillStyleList(
                            new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor }),
                            new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor }),
                            new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor })))
                    { Name = "FileConverterFormat" }))
            { Name = "FileConverter Default Theme" };
        }
    }
}
