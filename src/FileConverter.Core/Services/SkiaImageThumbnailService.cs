using FileConverter.Core.Abstractions;
using FileConverter.Core.Infrastructure;

namespace FileConverter.Core.Services
{
    public sealed class SkiaImageThumbnailService : IImageThumbnailService
    {
        public byte[] CreatePngThumbnail(string imagePath, int maxDimension = 260)
        {
            string validated = PathValidationHelper.ValidateInputFile(imagePath);
            return SkiaImageHelper.CreateThumbnailPngBytes(validated, maxDimension);
        }
    }
}
