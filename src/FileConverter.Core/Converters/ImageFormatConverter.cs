using System.Collections.Generic;
using System.Threading;
using FileConverter.Core.Infrastructure;
using FileConverter.Core.Models;

namespace FileConverter.Core.Converters
{
    public sealed class ImageFormatConverter : DocumentConverterBase
    {
        private static readonly string[] Extensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" };
        private static readonly TargetFormat[] Targets = { TargetFormat.Png, TargetFormat.Jpg, TargetFormat.Webp };

        public override string Name => "SkiaSharp Görsel Biçim Dönüştürücü";

        public override IReadOnlyCollection<string> SupportedInputExtensions => Extensions;

        public override IReadOnlyCollection<TargetFormat> SupportedTargetFormats => Targets;

        protected override void ExecuteConversion(
            string validatedInputPath,
            string outputPath,
            ConversionRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SkiaImageHelper.ConvertImageFile(validatedInputPath, outputPath, request.TargetFormat);
        }
    }
}
