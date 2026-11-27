using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using FileConverter.Core.Models;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace FileConverter.Core.Converters
{
    public sealed class PdfToTextConverter : DocumentConverterBase
    {
        private static readonly string[] Extensions = { ".pdf" };
        private static readonly TargetFormat[] Targets = { TargetFormat.Txt, TargetFormat.Docx };

        public override string Name => "PdfPig PDF -> Metin/DOCX Dönüştürücü";

        public override IReadOnlyCollection<string> SupportedInputExtensions => Extensions;

        public override IReadOnlyCollection<TargetFormat> SupportedTargetFormats => Targets;

        protected override void ExecuteConversion(
            string validatedInputPath,
            string outputPath,
            ConversionRequest request,
            CancellationToken cancellationToken)
        {
            var pagesText = new List<string>();

            using (PdfDocument pdf = PdfDocument.Open(validatedInputPath))
            {
                foreach (Page page in pdf.GetPages())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string text = ContentOrderTextExtractor.GetText(page);
                    pagesText.Add(text ?? string.Empty);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (request.TargetFormat == TargetFormat.Txt)
            {
                WritePlainText(pagesText, outputPath);
            }
            else if (request.TargetFormat == TargetFormat.Docx)
            {
                WriteWordDocument(pagesText, outputPath);
            }
            else
            {
                throw new NotSupportedException($"Desteklenmeyen hedef biçim: {request.TargetFormat}");
            }
        }

        private static void WritePlainText(IReadOnlyList<string> pagesText, string outputPath)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < pagesText.Count; i++)
            {
                if (pagesText.Count > 1)
                {
                    sb.AppendLine($"--- Sayfa {i + 1} ---");
                }

                sb.AppendLine(pagesText[i].Trim());
                if (i < pagesText.Count - 1)
                {
                    sb.AppendLine();
                }
            }

            File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static void WriteWordDocument(IReadOnlyList<string> pagesText, string outputPath)
        {
            using (WordprocessingDocument wordDoc = WordprocessingDocument.Create(outputPath, WordprocessingDocumentType.Document))
            {
                MainDocumentPart mainPart = wordDoc.AddMainDocumentPart();
                mainPart.Document = new Document();
                Body body = mainPart.Document.AppendChild(new Body());

                for (int i = 0; i < pagesText.Count; i++)
                {
                    if (i > 0)
                    {
                        Paragraph pageBreakPara = body.AppendChild(new Paragraph());
                        pageBreakPara.AppendChild(new Run(new Break { Type = BreakValues.Page }));
                    }

                    string pageContent = pagesText[i].Replace("\r\n", "\n").Replace('\r', '\n');
                    string[] lines = pageContent.Split('\n');

                    foreach (string line in lines.Where(l => !string.IsNullOrWhiteSpace(l)))
                    {
                        Paragraph paragraph = body.AppendChild(new Paragraph());
                        paragraph.AppendChild(new Run(new Text(line.Trim()) { Space = SpaceProcessingModeValues.Preserve }));
                    }
                }

                mainPart.Document.Save();
            }
        }
    }
}
