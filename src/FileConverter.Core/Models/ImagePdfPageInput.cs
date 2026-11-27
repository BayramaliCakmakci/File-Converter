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
                throw new ArgumentException("Görsel dosya yolu boş olamaz.", nameof(imagePath));
            }

            int normalized = ((rotationDegrees % 360) + 360) % 360;
            if (normalized != 0 && normalized != 90 && normalized != 180 && normalized != 270)
            {
                throw new ArgumentException("Döndürme açısı 0, 90, 180 veya 270 derece olmalıdır.", nameof(rotationDegrees));
            }

            ImagePath = imagePath;
            RotationDegrees = normalized;
        }
    }
}
