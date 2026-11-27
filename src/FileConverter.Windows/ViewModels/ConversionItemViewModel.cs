using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace FileConverter.Windows.ViewModels
{
    public enum ConversionItemState
    {
        Pending,
        Running,
        Completed,
        Cancelled,
        Failed
    }

    public sealed class ConversionItemViewModel : INotifyPropertyChanged
    {
        private static readonly Brush DocxBadgeBg = CreateFrozenBrush(235, 243, 255);
        private static readonly Brush DocxBadgeFg = CreateFrozenBrush(29, 78, 216);
        private static readonly Brush PptxBadgeBg = CreateFrozenBrush(255, 241, 230);
        private static readonly Brush PptxBadgeFg = CreateFrozenBrush(194, 65, 12);
        private static readonly Brush PdfBadgeBg = CreateFrozenBrush(254, 226, 226);
        private static readonly Brush PdfBadgeFg = CreateFrozenBrush(185, 28, 28);
        private static readonly Brush ImageBadgeBg = CreateFrozenBrush(236, 253, 243);
        private static readonly Brush ImageBadgeFg = CreateFrozenBrush(21, 128, 61);
        private static readonly Brush NeutralBadgeBg = CreateFrozenBrush(241, 245, 249);
        private static readonly Brush NeutralBadgeFg = CreateFrozenBrush(71, 85, 105);

        private static readonly Brush RunningBadgeBg = CreateFrozenBrush(219, 234, 254);
        private static readonly Brush RunningBadgeFg = CreateFrozenBrush(29, 78, 216);
        private static readonly Brush SuccessBadgeBg = CreateFrozenBrush(220, 252, 231);
        private static readonly Brush SuccessBadgeFg = CreateFrozenBrush(21, 128, 61);
        private static readonly Brush WarningBadgeBg = CreateFrozenBrush(254, 243, 199);
        private static readonly Brush WarningBadgeFg = CreateFrozenBrush(180, 83, 9);
        private static readonly Brush ErrorBadgeBg = CreateFrozenBrush(254, 226, 226);
        private static readonly Brush ErrorBadgeFg = CreateFrozenBrush(185, 28, 28);

        private string _status;
        private string? _outputPath;
        private ConversionItemState _state;

        public string FilePath { get; }
        public string Name => Path.GetFileName(FilePath);
        public string ExtensionLabel { get; }
        public string MetaText { get; }
        public Brush ExtensionBadgeBackground { get; }
        public Brush ExtensionBadgeForeground { get; }

        public bool Completed => _state == ConversionItemState.Completed;

        public string? OutputPath
        {
            get => _outputPath;
            set
            {
                _outputPath = value;
                OnPropertyChanged(nameof(OutputPath));
                OnPropertyChanged(nameof(OpenOutputVisibility));
            }
        }

        public Visibility OpenOutputVisibility =>
            !string.IsNullOrWhiteSpace(_outputPath) && File.Exists(_outputPath)
                ? Visibility.Visible
                : Visibility.Collapsed;

        public ConversionItemState State
        {
            get => _state;
            set
            {
                _state = value;
                OnPropertyChanged(nameof(State));
                OnPropertyChanged(nameof(Completed));
                OnPropertyChanged(nameof(StateBadgeText));
                OnPropertyChanged(nameof(StateBadgeBackground));
                OnPropertyChanged(nameof(StateBadgeForeground));
            }
        }

        public string Status
        {
            get => _status;
            set
            {
                _status = value;
                OnPropertyChanged(nameof(Status));
            }
        }

        public string StateBadgeText => _state switch
        {
            ConversionItemState.Running => "Processing",
            ConversionItemState.Completed => "Completed",
            ConversionItemState.Cancelled => "Cancelled",
            ConversionItemState.Failed => "Error",
            _ => "Waiting"
        };

        public Brush StateBadgeBackground => _state switch
        {
            ConversionItemState.Running => RunningBadgeBg,
            ConversionItemState.Completed => SuccessBadgeBg,
            ConversionItemState.Cancelled => WarningBadgeBg,
            ConversionItemState.Failed => ErrorBadgeBg,
            _ => NeutralBadgeBg
        };

        public Brush StateBadgeForeground => _state switch
        {
            ConversionItemState.Running => RunningBadgeFg,
            ConversionItemState.Completed => SuccessBadgeFg,
            ConversionItemState.Cancelled => WarningBadgeFg,
            ConversionItemState.Failed => ErrorBadgeFg,
            _ => NeutralBadgeFg
        };

        public ConversionItemViewModel(string filePath)
        {
            FilePath = filePath;
            string ext = Path.GetExtension(filePath).TrimStart('.').ToUpperInvariant();
            ExtensionLabel = string.IsNullOrEmpty(ext) ? "FILE" : ext;

            (ExtensionBadgeBackground, ExtensionBadgeForeground) = ResolveExtensionColors(ext);
            MetaText = BuildMetaText(filePath);
            _state = ConversionItemState.Pending;
            _status = "Waiting to convert";
        }

        public void ResetToPending()
        {
            OutputPath = null;
            State = ConversionItemState.Pending;
            Status = "Waiting to convert";
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private static (Brush Background, Brush Foreground) ResolveExtensionColors(string upperExt)
        {
            return upperExt switch
            {
                "PDF" => (PdfBadgeBg, PdfBadgeFg),
                "DOCX" or "DOC" => (DocxBadgeBg, DocxBadgeFg),
                "PPTX" or "PPT" => (PptxBadgeBg, PptxBadgeFg),
                "PNG" or "JPG" or "JPEG" or "WEBP" or "BMP" or "GIF" => (ImageBadgeBg, ImageBadgeFg),
                _ => (NeutralBadgeBg, NeutralBadgeFg)
            };
        }

        private static string BuildMetaText(string filePath)
        {
            string sizeLabel = string.Empty;
            try
            {
                if (File.Exists(filePath))
                {
                    long bytes = new FileInfo(filePath).Length;
                    sizeLabel = FormatFileSize(bytes);
                }
            }
            catch (IOException)
            {
            }

            string folderName = Path.GetFileName(Path.GetDirectoryName(filePath) ?? string.Empty);
            if (!string.IsNullOrEmpty(sizeLabel) && !string.IsNullOrEmpty(folderName))
            {
                return $"{sizeLabel}  ·  {folderName}";
            }

            return !string.IsNullOrEmpty(sizeLabel) ? sizeLabel : folderName;
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.#} KB";
            return $"{bytes / (1024.0 * 1024.0):0.##} MB";
        }

        private static Brush CreateFrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }
    }
}
