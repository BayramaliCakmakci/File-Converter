using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using FileConverter.Core.Abstractions;

namespace FileConverter.Core.Platform
{
    public sealed class WindowsPlatformServices : IPlatformServices
    {
        public string PlatformName => "Windows";

        public string GetDefaultOutputDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "DonusturulenDosyalar");
        }

        public string GetLogDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FileConverter",
                "logs");
        }

        public IReadOnlyList<string> GetSystemFontDirectories()
        {
            var directories = new List<string>();
            string systemFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            if (!string.IsNullOrWhiteSpace(systemFonts) && Directory.Exists(systemFonts))
            {
                directories.Add(systemFonts);
            }

            string userFonts = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "Windows", "Fonts");
            if (Directory.Exists(userFonts))
            {
                directories.Add(userFonts);
            }

            return directories;
        }

        public IReadOnlyList<string> GetPreferredFontFamilies()
        {
            return new[] { "segoe ui", "arial", "calibri", "tahoma" };
        }

        public void OpenDirectoryInFileManager(string directoryPath)
        {
            Directory.CreateDirectory(directoryPath);
            Process.Start(new ProcessStartInfo(directoryPath)
            {
                UseShellExecute = true
            });
        }

        public void OpenFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException("Açılacak dosya bulunamadı.", filePath);
            }

            Process.Start(new ProcessStartInfo(filePath)
            {
                UseShellExecute = true
            });
        }
    }
}
