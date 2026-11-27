using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Infrastructure;
using FileConverter.Core.Models;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace FileConverter.Core.Converters
{
    public sealed class TextToPdfConverter : DocumentConverterBase
    {
        private static readonly string[] Extensions = { ".txt", ".md" };
        private static readonly TargetFormat[] Targets = { TargetFormat.Pdf };
        private readonly IPlatformServices? _platformServices;

        public TextToPdfConverter(IPlatformServices? platformServices = null)
        {
            _platformServices = platformServices;
        }

        public override string Name => "PDFsharp Metin -> PDF Dönüştürücü";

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
            using (var document = new PdfDocument())
            using (var writer = new PdfPageWriter(document, PageSize.A4, PageOrientation.Portrait))
            using (var reader = new StreamReader(validatedInputPath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            {
                document.Info.Title = Path.GetFileNameWithoutExtension(validatedInputPath);
                document.Info.Creator = "FileConverter (.NET)";

                var bodyFont = new XFont("Segoe UI", 10.5, XFontStyleEx.Regular);
                var headingFont = new XFont("Segoe UI", 14.0, XFontStyleEx.Bold);

                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (line.StartsWith("# ", StringComparison.Ordinal))
                    {
                        writer.WriteParagraph(line.Substring(2).Trim(), headingFont, XBrushes.Black, 10.0);
                    }
                    else
                    {
                        writer.WriteParagraph(line, bodyFont, XBrushes.Black, 3.0);
                    }
                }

                document.Save(outputPath);
            }
        }
    }
}
