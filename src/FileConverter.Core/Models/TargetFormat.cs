using System;

namespace FileConverter.Core.Models
{
    public enum TargetFormat
    {
        Pdf,
        Png,
        Jpg,
        Webp,
        Txt,
        Docx
    }

    public static class TargetFormatExtensions
    {
        public static string ToFileExtension(this TargetFormat format)
        {
            return format switch
            {
                TargetFormat.Pdf => ".pdf",
                TargetFormat.Png => ".png",
                TargetFormat.Jpg => ".jpg",
                TargetFormat.Webp => ".webp",
                TargetFormat.Txt => ".txt",
                TargetFormat.Docx => ".docx",
                _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported target format.")
            };
        }
    }
}
