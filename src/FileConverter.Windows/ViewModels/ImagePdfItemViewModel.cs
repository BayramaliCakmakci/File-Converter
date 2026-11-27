using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace FileConverter.Windows.ViewModels
{
    public sealed class ImagePdfItemViewModel : INotifyPropertyChanged
    {
        private int _pageNumber;
        private int _rotationDegrees;
        private ImageSource? _thumbnail;

        public string FilePath { get; }
        public string Name => Path.GetFileName(FilePath);
        public DateTime LastModified { get; }

        public int PageNumber
        {
            get => _pageNumber;
            set
            {
                if (_pageNumber != value)
                {
                    _pageNumber = value;
                    OnPropertyChanged(nameof(PageNumber));
                    OnPropertyChanged(nameof(PageBadgeText));
                }
            }
        }

        public string PageBadgeText => $"Sayfa {PageNumber}";

        public int RotationDegrees
        {
            get => _rotationDegrees;
            private set
            {
                if (_rotationDegrees != value)
                {
                    _rotationDegrees = value;
                    OnPropertyChanged(nameof(RotationDegrees));
                    OnPropertyChanged(nameof(RotationLabel));
                    OnPropertyChanged(nameof(RotationBadgeVisibility));
                }
            }
        }

        public string RotationLabel => $"{RotationDegrees}°";

        public Visibility RotationBadgeVisibility =>
            RotationDegrees != 0 ? Visibility.Visible : Visibility.Collapsed;

        public ImageSource? Thumbnail
        {
            get => _thumbnail;
            set
            {
                _thumbnail = value;
                OnPropertyChanged(nameof(Thumbnail));
            }
        }

        public ImagePdfItemViewModel(string filePath, int pageNumber)
        {
            FilePath = filePath;
            _pageNumber = pageNumber;
            LastModified = ReadLastModified(filePath);
        }

        public void RotateClockwise()
        {
            RotationDegrees = (RotationDegrees + 90) % 360;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private static DateTime ReadLastModified(string filePath)
        {
            try
            {
                return File.Exists(filePath) ? File.GetLastWriteTime(filePath) : DateTime.MinValue;
            }
            catch (IOException)
            {
                return DateTime.MinValue;
            }
        }
    }

    internal sealed class NaturalFileNameComparer : IComparer<string>
    {
        public static readonly NaturalFileNameComparer Instance = new NaturalFileNameComparer();
        private static readonly Regex ChunkRegex = new Regex("(\\d+)", RegexOptions.Compiled);

        public int Compare(string? x, string? y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return -1;
            if (y == null) return 1;

            string[] xParts = ChunkRegex.Split(x);
            string[] yParts = ChunkRegex.Split(y);
            int count = Math.Min(xParts.Length, yParts.Length);

            for (int i = 0; i < count; i++)
            {
                if (long.TryParse(xParts[i], out long xNum) && long.TryParse(yParts[i], out long yNum))
                {
                    int numCmp = xNum.CompareTo(yNum);
                    if (numCmp != 0) return numCmp;
                }
                else
                {
                    int textCmp = StringComparer.CurrentCultureIgnoreCase.Compare(xParts[i], yParts[i]);
                    if (textCmp != 0) return textCmp;
                }
            }

            return xParts.Length.CompareTo(yParts.Length);
        }
    }
}
