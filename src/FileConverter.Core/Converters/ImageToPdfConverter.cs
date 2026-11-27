using System.Collections.Generic;
using System.IO;
using System.Threading;
using FileConverter.Core.Infrastructure;
using FileConverter.Core.Models;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace FileConverter.Core.Converters
{
    public sealed class ImageToPdfConverter : DocumentConverterBase
    {
        private static readonly string[] Extensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" };
        private static readonly TargetFormat[] Targets = { TargetFormat.Pdf };

        public override string Name => "SkiaSharp + PDFsharp Görsel -> PDF Dönüştürücü";

        public override IReadOnlyCollection<string> SupportedInputExtensions => Extensions;

        public override IReadOnlyCollection<TargetFormat> SupportedTargetFormats => Targets;

        protected override void ExecuteConversion(
            string validatedInputPath,
            string outputPath,
            ConversionRequest request,
            CancellationToken cancellationToken)
        {
            byte[] normalizedPngBytes = SkiaImageHelper.NormalizeToPngBytes(validatedInputPath);
            cancellationToken.ThrowIfCancellationRequested();

            using (var document = new PdfDocument())
            {
                document.Info.Title = Path.GetFileNameWithoutExtension(validatedInputPath);
                document.Info.Creator = "FileConverter (.NET)";

                PdfPage page = document.AddPage();
                using (var imageStream = new MemoryStream(normalizedPngBytes))
                using (XImage pdfImage = XImage.FromStream(imageStream))
                {
                    page.Width = XUnit.FromPoint(pdfImage.PointWidth);
                    page.Height = XUnit.FromPoint(pdfImage.PointHeight);

                    using (XGraphics graphics = XGraphics.FromPdfPage(page))
                    {
                        graphics.DrawImage(pdfImage, 0, 0, page.Width.Point, page.Height.Point);
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                document.Save(outputPath);
            }
        }
    }
}
