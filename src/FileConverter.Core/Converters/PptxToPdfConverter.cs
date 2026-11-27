using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Converters.Pptx;
using FileConverter.Core.Infrastructure;
using FileConverter.Core.Models;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace FileConverter.Core.Converters
{
    public sealed class PptxToPdfConverter : DocumentConverterBase
    {
        private const double EmusPerPoint = 12700.0;
        private const double DefaultSlideWidthPt = 960.0;
        private const double DefaultSlideHeightPt = 540.0;

        private static readonly string[] Extensions = { ".pptx" };
        private static readonly TargetFormat[] Targets = { TargetFormat.Pdf };
        private readonly IPlatformServices? _platformServices;

        public PptxToPdfConverter(IPlatformServices? platformServices = null)
        {
            _platformServices = platformServices;
        }

        public override string Name => "OpenXML + PDFsharp PPTX to PDF Converter";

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
                using (PresentationDocument presentationDoc = PresentationDocument.Open(validatedInputPath, false))
                using (var pdfDoc = new PdfDocument())
                {
                    pdfDoc.Info.Title = Path.GetFileNameWithoutExtension(validatedInputPath);
                    pdfDoc.Info.Creator = "FileConverter (.NET)";

                    PresentationPart? presentationPart = presentationDoc.PresentationPart;
                    Presentation? presentation = presentationPart?.Presentation;
                    SlideIdList? slideIdList = presentation?.SlideIdList;
                    if (presentationPart == null || presentation == null || slideIdList == null || !slideIdList.Elements<SlideId>().Any())
                    {
                        throw new InvalidOperationException("PPTX presentation does not contain any valid slides.");
                    }

                    (double slideWidthPt, double slideHeightPt) = ResolveSlideDimensions(presentation.SlideSize);
                    ThemePart? themePart = presentationPart.ThemePart
                                           ?? presentationPart.SlideMasterParts.FirstOrDefault()?.ThemePart;
                    var colorResolver = new PptxColorResolver(themePart);
                    var slideRenderer = new PptxSlideRenderer(colorResolver, slideWidthPt, slideHeightPt);

                    foreach (SlideId slideId in slideIdList.Elements<SlideId>())
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        string? relId = slideId.RelationshipId?.Value;
                        if (string.IsNullOrEmpty(relId))
                        {
                            continue;
                        }

                        if (presentationPart.GetPartById(relId) is SlidePart slidePart && slidePart.Slide != null)
                        {
                            PdfPage page = pdfDoc.AddPage();
                            page.Width = XUnit.FromPoint(slideWidthPt);
                            page.Height = XUnit.FromPoint(slideHeightPt);

                            using (XGraphics graphics = XGraphics.FromPdfPage(page))
                            {
                                slideRenderer.RenderSlide(slidePart, graphics);
                            }
                        }
                    }

                    pdfDoc.Save(outputPath);
                }
            }
            catch (OpenXmlPackageException ex)
            {
                throw new InvalidOperationException("Unable to open PPTX file. It may be corrupted or password-protected.", ex);
            }
        }

        private static (double WidthPt, double HeightPt) ResolveSlideDimensions(SlideSize? slideSize)
        {
            if (slideSize?.Cx != null && slideSize.Cy != null && slideSize.Cx.Value > 0 && slideSize.Cy.Value > 0)
            {
                return (slideSize.Cx.Value / EmusPerPoint, slideSize.Cy.Value / EmusPerPoint);
            }

            return (DefaultSlideWidthPt, DefaultSlideHeightPt);
        }
    }
}
