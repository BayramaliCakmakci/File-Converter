namespace FileConverter.Windows.Models
{
    public sealed class AppSettings
    {
        public bool IsDarkMode { get; set; }

        public string DefaultOutputDirectory { get; set; } = string.Empty;

        public bool OpenFolderAfterConversion { get; set; }
    }
}
