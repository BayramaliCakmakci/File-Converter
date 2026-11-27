using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Models;
using FileConverter.Windows.Models;
using FileConverter.Windows.ViewModels;
using Microsoft.Win32;

namespace FileConverter.Windows.Views
{
    public partial class ConvertView : UserControl
    {
        private IDocumentConversionService? _conversionService;
        private IPlatformServices? _platformServices;
        private AppSettings? _settings;

        private string _outputDirectory = string.Empty;
        private bool _isImageMode;
        private TargetFormat _selectedImageFormat = TargetFormat.Png;
        private bool _isInitializing = true;
        private CancellationTokenSource? _cancellation;

        public ObservableCollection<ConversionItemViewModel> Items { get; }

        public bool IsBusy => _cancellation != null;

        public event Action<bool>? BusyStateChanged;

        public ConvertView()
        {
            Items = new ObservableCollection<ConversionItemViewModel>();
            Items.CollectionChanged += OnItemsCollectionChanged;

            InitializeComponent();
            DataContext = this;
        }

        public void Initialize(
            IDocumentConversionService conversionService,
            IPlatformServices platformServices,
            AppSettings settings)
        {
            _conversionService = conversionService ?? throw new ArgumentNullException(nameof(conversionService));
            _platformServices = platformServices ?? throw new ArgumentNullException(nameof(platformServices));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

            _outputDirectory = settings.DefaultOutputDirectory;
            _isInitializing = false;

            RefreshLabels();
            UpdateConversionModeUi();
            UpdateEmptyState();
        }

        public void SetImageMode(bool isImageMode)
        {
            if (_isImageMode != isImageMode)
            {
                _isImageMode = isImageMode;
                Items.Clear();
                ProgressPanel.Visibility = Visibility.Collapsed;
                Summary.Text = isImageMode
                    ? "Görsel dönüştürme modu seçildi. Hedef biçimi seçip görsellerini ekle."
                    : "Belge → PDF modu seçildi. Dosyalarını sürükle veya seç.";
            }

            UpdateConversionModeUi();
        }

        public void SyncOutputDirectory(string outputDirectory)
        {
            _outputDirectory = outputDirectory;
            RefreshLabels();
        }

        public void CancelActiveWork()
        {
            _cancellation?.Cancel();
        }

        private TargetFormat ActiveTargetFormat => _isImageMode ? _selectedImageFormat : TargetFormat.Pdf;

        private void OnItemsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            UpdateEmptyState();
        }

        private void UpdateEmptyState()
        {
            if (EmptyStatePanel != null)
            {
                EmptyStatePanel.Visibility = Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void RefreshLabels()
        {
            OutputLabel.Text = _outputDirectory;
        }

        private void UpdateConversionModeUi()
        {
            if (_isImageMode)
            {
                ViewTitle.Text = "Görsel Biçim Dönüştürücü";
                ViewSubtitle.Text = "PNG, JPG, WEBP, BMP ve GIF görsellerini seçtiğin hedef biçime dönüştür.";
                ImageTargetBar.Visibility = Visibility.Visible;
                DocBadgesPanel.Visibility = Visibility.Collapsed;
                ImageBadgesPanel.Visibility = Visibility.Visible;
                ConvertButton.Content = $"{_selectedImageFormat.ToString().ToUpperInvariant()} biçimine dönüştür";
            }
            else
            {
                ViewTitle.Text = "Belge → PDF Dönüştürücü";
                ViewSubtitle.Text = "DOCX, PPTX, TXT, MD ve görselleri yerel .NET motoruyla PDF’ye dönüştür.";
                ImageTargetBar.Visibility = Visibility.Collapsed;
                DocBadgesPanel.Visibility = Visibility.Visible;
                ImageBadgesPanel.Visibility = Visibility.Collapsed;
                ConvertButton.Content = "PDF’ye dönüştür";
            }
        }

        private void OnImageTargetChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing)
            {
                return;
            }

            if (TargetPngRadio.IsChecked == true) _selectedImageFormat = TargetFormat.Png;
            else if (TargetJpgRadio.IsChecked == true) _selectedImageFormat = TargetFormat.Jpg;
            else if (TargetWebpRadio.IsChecked == true) _selectedImageFormat = TargetFormat.Webp;

            foreach (ConversionItemViewModel item in Items)
            {
                item.ResetToPending();
            }

            ProgressPanel.Visibility = Visibility.Collapsed;
            UpdateConversionModeUi();
        }

        private void AddFiles(object sender, RoutedEventArgs e)
        {
            string filter = _isImageMode
                ? "Görseller (*.png;*.jpg;*.webp;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp"
                : "Desteklenen dosyalar|*.docx;*.pptx;*.txt;*.md;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|" +
                  "Office belgeleri (*.docx;*.pptx)|*.docx;*.pptx|" +
                  "Görseller (*.png;*.jpg;*.webp;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|" +
                  "Metin dosyaları (*.txt;*.md)|*.txt;*.md";

            var dialog = new OpenFileDialog
            {
                Multiselect = true,
                Filter = filter
            };

            if (dialog.ShowDialog() == true)
            {
                AddPaths(dialog.FileNames);
            }
        }

        private void AddPaths(IEnumerable<string> paths)
        {
            if (_conversionService == null)
            {
                return;
            }

            int skipped = 0;
            TargetFormat target = ActiveTargetFormat;

            foreach (string path in paths)
            {
                if (!File.Exists(path) || !_conversionService.IsSupported(path, target))
                {
                    skipped++;
                    continue;
                }

                bool alreadyExists = Items.Any(item =>
                    string.Equals(item.FilePath, path, StringComparison.OrdinalIgnoreCase));

                if (!alreadyExists)
                {
                    Items.Add(new ConversionItemViewModel(path));
                }
            }

            Summary.Text = $"{Items.Count} dosya listede." +
                           (skipped > 0 ? $" {skipped} desteklenmeyen öğe atlandı." : string.Empty);
        }

        private void RemoveItem(object sender, RoutedEventArgs e)
        {
            if (IsBusy)
            {
                return;
            }

            if (sender is Button button && button.Tag is ConversionItemViewModel item)
            {
                Items.Remove(item);
                Summary.Text = Items.Count == 0 ? "Liste boş." : $"{Items.Count} dosya listede.";
            }
        }

        private void OpenItemOutput(object sender, RoutedEventArgs e)
        {
            if (_platformServices == null)
            {
                return;
            }

            if (sender is Button button && button.Tag is ConversionItemViewModel item &&
                !string.IsNullOrWhiteSpace(item.OutputPath))
            {
                try
                {
                    _platformServices.OpenFile(item.OutputPath);
                }
                catch (Exception error)
                {
                    MessageBox.Show(error.Message, "Dosya açılamadı");
                }
            }
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            bool canAccept = !IsBusy && e.Data.GetDataPresent(DataFormats.FileDrop);
            SetDropHighlight(canAccept);
            e.Effects = canAccept ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnDragOver(object sender, DragEventArgs e)
        {
            bool canAccept = !IsBusy && e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects = canAccept ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnDragLeave(object sender, DragEventArgs e)
        {
            SetDropHighlight(false);
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            SetDropHighlight(false);
            if (!IsBusy && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            {
                AddPaths(paths);
            }
        }

        private void SetDropHighlight(bool active)
        {
            DropZoneCard.SetResourceReference(
                Border.BackgroundProperty,
                active ? "DropActiveBackgroundBrush" : "CardSurfaceBrush");
            DropDashedOutline.SetResourceReference(
                System.Windows.Shapes.Shape.StrokeProperty,
                active ? "DropActiveBorderBrush" : "DropIdleBorderBrush");
            DropTitleText.Text = active
                ? "Bırakarak dosyaları listeye ekle"
                : "Dosyalarını buraya sürükleyip bırak";
        }

        private void ChooseFolder(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFolderDialog();
            if (dialog.ShowDialog() == true)
            {
                _outputDirectory = dialog.FolderName;
                RefreshLabels();
            }
        }

        private async void ConvertFiles(object sender, RoutedEventArgs e)
        {
            if (_conversionService == null)
            {
                return;
            }

            List<ConversionItemViewModel> pending = Items.Where(item => !item.Completed).ToList();
            if (pending.Count == 0)
            {
                Summary.Text = "Dönüştürmek için yeni dosya ekle.";
                return;
            }

            TargetFormat target = ActiveTargetFormat;
            _cancellation = new CancellationTokenSource();
            SetBusy(true);

            int total = pending.Count;
            int processed = 0;
            int succeeded = 0;

            ProgressPanel.Visibility = Visibility.Visible;
            ConversionProgressBar.Maximum = total;
            UpdateProgressUi(0, total, "Başlatılıyor…");

            try
            {
                foreach (ConversionItemViewModel item in pending)
                {
                    if (_cancellation.IsCancellationRequested)
                    {
                        break;
                    }

                    item.State = ConversionItemState.Running;
                    item.Status = "Dönüştürülüyor…";
                    UpdateProgressUi(processed, total, $"İşleniyor: {item.Name}");

                    try
                    {
                        var request = new ConversionRequest(item.FilePath, _outputDirectory, target);
                        ConversionResult result = await _conversionService.ConvertAsync(request, _cancellation.Token);

                        item.OutputPath = result.OutputPath;
                        item.State = ConversionItemState.Completed;
                        item.Status = $"{Path.GetFileName(result.OutputPath)} ({result.Elapsed.TotalMilliseconds:0} ms)";
                        succeeded++;
                    }
                    catch (OperationCanceledException)
                    {
                        item.State = ConversionItemState.Cancelled;
                        item.Status = "Kullanıcı tarafından iptal edildi";
                        break;
                    }
                    catch (Exception error)
                    {
                        item.State = ConversionItemState.Failed;
                        item.Status = error.Message;
                    }

                    processed++;
                    UpdateProgressUi(processed, total, $"{processed} / {total} dosya işlendi");
                }

                Summary.Text = $"{succeeded}/{total} dosya dönüştürüldü." +
                               (_cancellation.IsCancellationRequested ? " İşlem iptal edildi." : string.Empty);

                if (succeeded > 0 && !_cancellation.IsCancellationRequested && _settings?.OpenFolderAfterConversion == true)
                {
                    TryOpenOutputDirectory();
                }
            }
            finally
            {
                _cancellation.Dispose();
                _cancellation = null;
                SetBusy(false);
            }
        }

        private void UpdateProgressUi(int completed, int total, string label)
        {
            ConversionProgressBar.Value = completed;
            ProgressLabel.Text = label;
            int percent = total > 0 ? (int)Math.Round((completed * 100.0) / total) : 0;
            ProgressPercentText.Text = $"{percent}%";
        }

        private void SetBusy(bool busy)
        {
            AddButton.IsEnabled = !busy;
            FolderButton.IsEnabled = !busy;
            ConvertButton.IsEnabled = !busy;
            ClearButton.IsEnabled = !busy;
            CancelButton.IsEnabled = busy;
            BusyStateChanged?.Invoke(busy);
        }

        private void CancelConversion(object sender, RoutedEventArgs e)
        {
            CancelActiveWork();
        }

        private void ClearFiles(object sender, RoutedEventArgs e)
        {
            Items.Clear();
            ProgressPanel.Visibility = Visibility.Collapsed;
            Summary.Text = "Liste temizlendi.";
        }

        private void OpenOutput(object sender, RoutedEventArgs e)
        {
            TryOpenOutputDirectory();
        }

        private void TryOpenOutputDirectory()
        {
            if (_platformServices == null)
            {
                return;
            }

            try
            {
                _platformServices.OpenDirectoryInFileManager(_outputDirectory);
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, "Klasör açılamadı");
            }
        }
    }
}
