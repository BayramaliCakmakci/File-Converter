using System.Collections.Generic;

namespace FileConverter.Core.Abstractions
{
    public interface IPlatformServices
    {
        string PlatformName { get; }

        string GetDefaultOutputDirectory();

        string GetLogDirectory();

        IReadOnlyList<string> GetSystemFontDirectories();

        IReadOnlyList<string> GetPreferredFontFamilies();

        void OpenDirectoryInFileManager(string directoryPath);

        void OpenFile(string filePath);
    }
}
