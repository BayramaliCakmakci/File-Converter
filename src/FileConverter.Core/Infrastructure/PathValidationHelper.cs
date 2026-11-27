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
                throw new ArgumentException("Input file path cannot be empty.", nameof(inputPath));
            }

            string fullPath = Path.GetFullPath(inputPath);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("Input file not found.", fullPath);
            }

            return fullPath;
        }

        public static string EnsureOutputDirectory(string outputDirectory)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory))
            {
                throw new ArgumentException("Output directory cannot be empty.", nameof(outputDirectory));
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
                    // Path was already claimed by another operation; try the next index.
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
                return "Document";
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
