using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Models;
using FileConverter.Windows.Models;
using FileConverter.Windows.ViewModels;
using Microsoft.Win32;

namespace FileConverter.Windows.Views
{
    public partial class ImagesToPdfView : UserControl
    {
        private const string PhotoDragFormat = "FileConverter.ImagePdfItem";

        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp"
        };

        private IPdfOperationsService? _pdfOperationsService;
        private IImageThumbnailService? _thumbnailService;
        private IPlatformServices? _platformServices;
        private AppSettings? _settings;
        private string _outputDirectory = string.Empty;
        private string? _lastCreatedPdfPath;
        private CancellationTokenSource? _cancellation;

        private Point _dragStartPoint;
        private ImagePdfItemViewModel? _dragCandidate;

        public ObservableCollection<ImagePdfItemViewModel> Photos { get; }

        public bool IsBusy => _cancellation != null;

        public event Action<bool>? BusyStateChanged;

        public ImagesToPdfView()
        {
            Photos = new ObservableCollection<ImagePdfItemViewModel>();
            Photos.CollectionChanged += OnPhotosChanged;

            InitializeComponent();
            DataContext = this;
        }

        public void Initialize(
            IPdfOperationsService pdfOperationsService,
            IImageThumbnailService thumbnailService,
            IPlatformServices platformServices,
            AppSettings settings)
        {
            _pdfOperationsService = pdfOperationsService ?? throw new ArgumentNullException(nameof(pdfOperationsService));
            _thumbnailService = thumbnailService ?? throw new ArgumentNullException(nameof(thumbnailService));
            _platformServices = platformServices ?? throw new ArgumentNullException(nameof(platformServices));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

            SyncOutputDirectory(settings.DefaultOutputDirectory);
            UpdateUiState();
        }

        public void SyncOutputDirectory(string outputDirectory)
        {
            _outputDirectory = outputDirectory;
        }

        public void CancelActiveWork()
        {
            _cancellation?.Cancel();
        }

        private void OnPhotosChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            ReindexPages();
            UpdateUiState();
        }

        private void ReindexPages()
        {
            for (int i = 0; i < Photos.Count; i++)
            {
                Photos[i].PageNumber = i + 1;
            }
        }

        private void UpdateUiState()
        {
            if (EmptyGalleryPanel != null)
            {
                EmptyGalleryPanel.Visibility = Photos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }

            if (CreatePdfButton != null)
            {
                CreatePdfButton.Content = Photos.Count > 0
                    ? $"{Photos.Count} sayfalı PDF oluştur"
                    : "PDF oluştur";
            }
        }

        private async void AddPhotos(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Multiselect = true,
                Title = "PDF'ye eklenecek fotoğrafları seç",
                Filter = "Görseller (*.png;*.jpg;*.webp;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp"
            };

            if (dialog.ShowDialog() == true)
            {
                await AddPhotoPathsAsync(dialog.FileNames);
            }
        }

        private async Task AddPhotoPathsAsync(IEnumerable<string> paths)
        {
            int skipped = 0;
            var newlyAdded = new List<ImagePdfItemViewModel>();

            foreach (string path in paths)
            {
                string ext = Path.GetExtension(path);
                if (!File.Exists(path) || !SupportedExtensions.Contains(ext))
                {
                    skipped++;
                    continue;
                }

                var item = new ImagePdfItemViewModel(path, Photos.Count + 1);
                Photos.Add(item);
                newlyAdded.Add(item);
            }

            StatusText.Text = $"{Photos.Count} fotoğraf hazır." +
                              (skipped > 0 ? $" {skipped} desteklenmeyen dosya atlandı." : string.Empty);

            if (_thumbnailService == null || newlyAdded.Count == 0)
            {
                return;
            }

            foreach (ImagePdfItemViewModel item in newlyAdded)
            {
                try
                {
                    byte[] thumbBytes = await Task.Run(() => _thumbnailService.CreatePngThumbnail(item.FilePath, 260));
                    item.Thumbnail = DecodeFrozenImage(thumbBytes);
                }
                catch
                {
                    // Önizleme üretilemese bile fotoğraf listede kalır.
                }
            }
        }

        private static BitmapImage DecodeFrozenImage(byte[] pngBytes)
        {
            var bitmap = new BitmapImage();
            using (var ms = new MemoryStream(pngBytes))
            {
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = ms;
                bitmap.EndInit();
            }

            bitmap.Freeze();
            return bitmap;
        }

        // --- Sıralama Butonları ---

        private void SortByNameAsc(object sender, RoutedEventArgs e)
        {
            ApplySort(
                Photos.OrderBy(p => p.Name, NaturalFileNameComparer.Instance),
                "Fotoğraflar dosya adına göre (A → Z) sıralandı.");
        }

        private void SortByNameDesc(object sender, RoutedEventArgs e)
        {
            ApplySort(
                Photos.OrderByDescending(p => p.Name, NaturalFileNameComparer.Instance),
                "Fotoğraflar dosya adına göre (Z → A) sıralandı.");
        }

        private void SortByDateAsc(object sender, RoutedEventArgs e)
        {
            ApplySort(
                Photos.OrderBy(p => p.LastModified).ThenBy(p => p.Name, NaturalFileNameComparer.Instance),
                "Fotoğraflar tarihe göre (eskiden yeniye) sıralandı.");
        }

        private void SortByDateDesc(object sender, RoutedEventArgs e)
        {
            ApplySort(
                Photos.OrderByDescending(p => p.LastModified).ThenBy(p => p.Name, NaturalFileNameComparer.Instance),
                "Fotoğraflar tarihe göre (yeniden eskiye) sıralandı.");
        }

        private void ReverseOrder(object sender, RoutedEventArgs e)
        {
            if (IsBusy || Photos.Count < 2) return;
            ApplySort(Photos.Reverse(), "Fotoğraf sırası ters çevrildi.");
        }

        private void ApplySort(IEnumerable<ImagePdfItemViewModel> orderedItems, string statusMessage)
        {
            if (IsBusy || Photos.Count < 2)
            {
                return;
            }

            List<ImagePdfItemViewModel> sorted = orderedItems.ToList();
            for (int targetIndex = 0; targetIndex < sorted.Count; targetIndex++)
            {
                int currentIndex = Photos.IndexOf(sorted[targetIndex]);
                if (currentIndex >= 0 && currentIndex != targetIndex)
                {
                    Photos.Move(currentIndex, targetIndex);
                }
            }

            StatusText.Text = statusMessage;
        }

        // --- Karttan Karta Sürükle-Bırak Sıralama ---

        private void OnPhotoCardMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (IsBusy)
            {
                return;
            }

            if (IsClickInsideButton(e.OriginalSource as DependencyObject))
            {
                _dragCandidate = null;
                return;
            }

            if (sender is Border card && card.Tag is ImagePdfItemViewModel photo)
            {
                _dragStartPoint = e.GetPosition(this);
                _dragCandidate = photo;
            }
        }

        private void OnPhotoCardMouseMove(object sender, MouseEventArgs e)
        {
            if (IsBusy || _dragCandidate == null || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            Point currentPos = e.GetPosition(this);
            Vector diff = currentPos - _dragStartPoint;

            if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
            {
                ImagePdfItemViewModel dragging = _dragCandidate;
                _dragCandidate = null;

                var data = new DataObject(PhotoDragFormat, dragging);
                DragDrop.DoDragDrop((DependencyObject)sender, data, DragDropEffects.Move);
            }
        }

        private void OnPhotoCardDragEnter(object sender, DragEventArgs e)
        {
            if (IsBusy) return;

            if (e.Data.GetDataPresent(PhotoDragFormat) && sender is Border targetCard)
            {
                SetCardDropHighlight(targetCard, true);
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
            }
        }

        private void OnPhotoCardDragOver(object sender, DragEventArgs e)
        {
            if (IsBusy) return;

            if (e.Data.GetDataPresent(PhotoDragFormat))
            {
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
            }
        }

        private void OnPhotoCardDragLeave(object sender, DragEventArgs e)
        {
            if (sender is Border targetCard)
            {
                SetCardDropHighlight(targetCard, false);
            }
        }

        private void OnPhotoCardDrop(object sender, DragEventArgs e)
        {
            if (sender is Border targetCard)
            {
                SetCardDropHighlight(targetCard, false);

                if (!IsBusy &&
                    e.Data.GetDataPresent(PhotoDragFormat) &&
                    e.Data.GetData(PhotoDragFormat) is ImagePdfItemViewModel draggedPhoto &&
                    targetCard.Tag is ImagePdfItemViewModel targetPhoto &&
                    !ReferenceEquals(draggedPhoto, targetPhoto))
                {
                    int oldIndex = Photos.IndexOf(draggedPhoto);
                    int newIndex = Photos.IndexOf(targetPhoto);
                    if (oldIndex >= 0 && newIndex >= 0 && oldIndex != newIndex)
                    {
                        Photos.Move(oldIndex, newIndex);
                        StatusText.Text = $"'{draggedPhoto.Name}' Sayfa {newIndex + 1} konumuna taşındı.";
                    }

                    e.Handled = true;
                }
            }
        }

        private static void SetCardDropHighlight(Border card, bool active)
        {
            card.SetResourceReference(
                Border.BorderBrushProperty,
                active ? "DropActiveBorderBrush" : "CardBorderBrush");
            card.BorderThickness = active ? new Thickness(2.2) : new Thickness(1);
        }

        private static bool IsClickInsideButton(DependencyObject? source)
        {
            DependencyObject? current = source;
            while (current != null)
            {
                if (current is Button)
                {
                    return true;
                }

                current = VisualTreeHelper.GetParent(current);
            }

            return false;
        }

        // --- Tekil Kart Butonları ---

        private void MovePhotoLeft(object sender, RoutedEventArgs e)
        {
            if (IsBusy) return;
            if (sender is Button btn && btn.Tag is ImagePdfItemViewModel item)
            {
                int index = Photos.IndexOf(item);
                if (index > 0)
                {
                    Photos.Move(index, index - 1);
                }
            }
        }

        private void MovePhotoRight(object sender, RoutedEventArgs e)
        {
            if (IsBusy) return;
            if (sender is Button btn && btn.Tag is ImagePdfItemViewModel item)
            {
                int index = Photos.IndexOf(item);
                if (index >= 0 && index < Photos.Count - 1)
                {
                    Photos.Move(index, index + 1);
                }
            }
        }

        private void RotatePhoto(object sender, RoutedEventArgs e)
        {
            if (IsBusy) return;
            if (sender is Button btn && btn.Tag is ImagePdfItemViewModel item)
            {
                item.RotateClockwise();
            }
        }

        private void RemovePhoto(object sender, RoutedEventArgs e)
        {
            if (IsBusy) return;
            if (sender is Button btn && btn.Tag is ImagePdfItemViewModel item)
            {
                Photos.Remove(item);
                StatusText.Text = Photos.Count == 0 ? "Fotoğraf listesi boş." : $"{Photos.Count} fotoğraf hazır.";
            }
        }

        private void ClearPhotos(object sender, RoutedEventArgs e)
        {
            if (IsBusy) return;
            Photos.Clear();
            _lastCreatedPdfPath = null;
            OpenLastPdfButton.Visibility = Visibility.Collapsed;
            StatusText.Text = "Liste temizlendi.";
        }

        // --- Dışarıdan Dosya Sürükle-Bırak ---

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(PhotoDragFormat))
            {
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
                return;
            }

            bool canAccept = !IsBusy && e.Data.GetDataPresent(DataFormats.FileDrop);
            SetDropHighlight(canAccept);
            e.Effects = canAccept ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(PhotoDragFormat))
            {
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
                return;
            }

            bool canAccept = !IsBusy && e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects = canAccept ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnDragLeave(object sender, DragEventArgs e)
        {
            SetDropHighlight(false);
        }

        private async void OnDrop(object sender, DragEventArgs e)
        {
            SetDropHighlight(false);
            if (!IsBusy && e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            {
                await AddPhotoPathsAsync(paths);
            }
        }

        private void SetDropHighlight(bool active)
        {
            GalleryDropBorder.SetResourceReference(
                Border.BackgroundProperty,
                active ? "DropActiveBackgroundBrush" : "CardSurfaceBrush");
            GalleryDropBorder.SetResourceReference(
                Border.BorderBrushProperty,
                active ? "DropActiveBorderBrush" : "CardBorderBrush");
        }

        // --- PDF Oluşturma ---

        private ImagePdfLayoutMode GetSelectedLayoutMode()
        {
            if (LayoutA4LandscapeRadio.IsChecked == true) return ImagePdfLayoutMode.FitToA4Landscape;
            if (LayoutOriginalRadio.IsChecked == true) return ImagePdfLayoutMode.OriginalSize;
            return ImagePdfLayoutMode.FitToA4Portrait;
        }

        private async void CreatePdf(object sender, RoutedEventArgs e)
        {
            if (_pdfOperationsService == null) return;

            if (Photos.Count == 0)
            {
                StatusText.Text = "PDF oluşturmak için önce en az bir fotoğraf ekle.";
                return;
            }

            string outputName = string.IsNullOrWhiteSpace(OutputNameInput.Text)
                ? "GorselBelgesi"
                : OutputNameInput.Text.Trim();

            ImagePdfLayoutMode layoutMode = GetSelectedLayoutMode();
            List<ImagePdfPageInput> pageInputs = Photos
                .Select(p => new ImagePdfPageInput(p.FilePath, p.RotationDegrees))
                .ToList();

            _cancellation = new CancellationTokenSource();
            SetBusy(true);
            OpenLastPdfButton.Visibility = Visibility.Collapsed;

            try
            {
                StatusText.Text = $"{pageInputs.Count} fotoğraf tek PDF belgesinde birleştiriliyor…";
                string pdfPath = await _pdfOperationsService.MergeImagesToPdfAsync(
                    pageInputs,
                    _outputDirectory,
                    outputName,
                    layoutMode,
                    _cancellation.Token);

                _lastCreatedPdfPath = pdfPath;
                OpenLastPdfButton.Visibility = Visibility.Visible;
                StatusText.Text = $"Tamamlandı: {Path.GetFileName(pdfPath)} ({pageInputs.Count} sayfa)";

                if (_settings?.OpenFolderAfterConversion == true)
                {
                    TryOpenOutputDirectory();
                }
            }
            catch (OperationCanceledException)
            {
                StatusText.Text = "PDF oluşturma iptal edildi.";
            }
            catch (Exception error)
            {
                StatusText.Text = "Hata: " + error.Message;
                MessageBox.Show(error.Message, "PDF Oluşturma Hatası");
            }
            finally
            {
                _cancellation.Dispose();
                _cancellation = null;
                SetBusy(false);
            }
        }

        private void CancelCreate(object sender, RoutedEventArgs e)
        {
            CancelActiveWork();
        }

        private void OpenLastPdf(object sender, RoutedEventArgs e)
        {
            if (_platformServices == null || string.IsNullOrWhiteSpace(_lastCreatedPdfPath)) return;
            try
            {
                _platformServices.OpenFile(_lastCreatedPdfPath);
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, "PDF açılamadı");
            }
        }

        private void OpenOutput(object sender, RoutedEventArgs e)
        {
            TryOpenOutputDirectory();
        }

        private void TryOpenOutputDirectory()
        {
            if (_platformServices == null) return;
            try
            {
                _platformServices.OpenDirectoryInFileManager(_outputDirectory);
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, "Klasör açılamadı");
            }
        }

        private void SetBusy(bool busy)
        {
            AddPhotosButton.IsEnabled = !busy;
            ClearPhotosButton.IsEnabled = !busy;
            SortNameAscButton.IsEnabled = !busy;
            SortNameDescButton.IsEnabled = !busy;
            SortDateAscButton.IsEnabled = !busy;
            SortDateDescButton.IsEnabled = !busy;
            ReverseOrderButton.IsEnabled = !busy;
            CreatePdfButton.IsEnabled = !busy;
            CancelCreateButton.IsEnabled = busy;
            BusyStateChanged?.Invoke(busy);
        }
    }
}
