using System;
using System.IO;

namespace FileConverter.Core.Infrastructure
{
    public static class PathValidationHelper
    {
        public static string ValidateInputFile(string inputPath)
        {
            if (string.IsNullOrWhiteSpace(inputPath))
            {
                throw new ArgumentException("Kaynak dosya yolu boş olamaz.", nameof(inputPath));
            }

            string fullPath = Path.GetFullPath(inputPath);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("Kaynak dosya bulunamadı.", fullPath);
            }

            return fullPath;
        }

        public static string EnsureOutputDirectory(string outputDirectory)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory))
            {
                throw new ArgumentException("Çıktı klasörü boş olamaz.", nameof(outputDirectory));
            }

            string fullDirectory = Path.GetFullPath(outputDirectory);
            Directory.CreateDirectory(fullDirectory);
            return fullDirectory;
        }

        public static string ReserveUniquePdfPath(string outputDirectory, string baseFileName)
        {
            return ReserveUniqueOutputPath(outputDirectory, baseFileName, ".pdf");
        }

        public static string ReserveUniqueOutputPath(string outputDirectory, string baseFileName, string fileExtension)
        {
            string normalizedExt = fileExtension.StartsWith(".", StringComparison.Ordinal)
                ? fileExtension
                : "." + fileExtension;
            string sanitizedName = SanitizeFileName(baseFileName);

            for (int index = 0; ; index++)
            {
                string suffix = index == 0 ? string.Empty : $" ({index})";
                string candidate = Path.Combine(outputDirectory, sanitizedName + suffix + normalizedExt);

                try
                {
                    using (new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                    }

                    return candidate;
                }
                catch (IOException) when (File.Exists(candidate))
                {
                    // Bu dosya adı başka bir işlem tarafından zaten ayrılmış; sıradaki numarayı dene.
                }
            }
        }

        public static void TryDeleteFile(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "Belge";
            }

            char[] invalidChars = Path.GetInvalidFileNameChars();
            foreach (char invalid in invalidChars)
            {
                name = name.Replace(invalid, '_');
            }

            return name.Trim();
        }
    }
}
