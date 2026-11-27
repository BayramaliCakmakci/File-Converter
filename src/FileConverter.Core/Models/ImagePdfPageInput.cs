using System;

namespace FileConverter.Core.Models
{
    public enum ImagePdfLayoutMode
    {
        OriginalSize,
        FitToA4Portrait,
        FitToA4Landscape
    }

    public sealed class ImagePdfPageInput
    {
        public string ImagePath { get; }
        public int RotationDegrees { get; }

        public ImagePdfPageInput(string imagePath, int rotationDegrees = 0)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
            {
                throw new ArgumentException("Image file path cannot be empty.", nameof(imagePath));
            }

            int normalized = ((rotationDegrees % 360) + 360) % 360;
            if (normalized != 0 && normalized != 90 && normalized != 180 && normalized != 270)
            {
                throw new ArgumentException("Rotation angle must be 0, 90, 180, or 270 degrees.", nameof(rotationDegrees));
            }

            ImagePath = imagePath;
            RotationDegrees = normalized;
        }
    }
}
