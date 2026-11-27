using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using FileConverter.Core.Abstractions;

namespace FileConverter.Core.Platform
{
    public sealed class MacOsPlatformServices : IPlatformServices
    {
        public string PlatformName => "macOS";

        public string GetDefaultOutputDirectory()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, "Documents", "DonusturulenDosyalar");
        }

        public string GetLogDirectory()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, "Library", "Application Support", "FileConverter", "logs");
        }

        public IReadOnlyList<string> GetSystemFontDirectories()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] candidates = new[]
            {
                "/System/Library/Fonts",
                "/System/Library/Fonts/Supplemental",
                "/Library/Fonts",
                Path.Combine(home, "Library", "Fonts")
            };

            var existing = new List<string>();
            foreach (string path in candidates)
            {
                if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                {
                    existing.Add(path);
                }
            }

            return existing;
        }

        public IReadOnlyList<string> GetPreferredFontFamilies()
        {
            return new[] { "arial", "helvetica", "dejavu sans", "noto sans" };
        }

        public void OpenDirectoryInFileManager(string directoryPath)
        {
            Directory.CreateDirectory(directoryPath);
            Process.Start(new ProcessStartInfo("open", directoryPath)
            {
                UseShellExecute = false
            });
        }

        public void OpenFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException("Açılacak dosya bulunamadı.", filePath);
            }

            Process.Start(new ProcessStartInfo("open", filePath)
            {
                UseShellExecute = false
            });
        }
    }
}
