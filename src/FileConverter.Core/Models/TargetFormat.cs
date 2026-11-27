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
        Md,
        Docx,
        Pptx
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
                TargetFormat.Md => ".md",
                TargetFormat.Docx => ".docx",
                TargetFormat.Pptx => ".pptx",
                _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported target format.")
            };
        }
    }
}
