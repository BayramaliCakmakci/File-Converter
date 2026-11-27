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
using Microsoft.Win32;

namespace FileConverter.Windows.Views
{
    public sealed class PdfQueueItem
    {
        public string FilePath { get; }
        public string DisplayName => Path.GetFileName(FilePath);

        public PdfQueueItem(string filePath)
        {
            FilePath = filePath;
        }
    }

    public partial class PdfToolsView : UserControl
    {
        private IPdfOperationsService? _pdfOperationsService;
        private IDocumentConversionService? _conversionService;
        private IPlatformServices? _platformServices;
        private AppSettings? _settings;
        private string _outputDirectory = string.Empty;
        private CancellationTokenSource? _cancellation;

        public ObservableCollection<PdfQueueItem> MergeQueue { get; }

        public bool IsBusy => _cancellation != null;

        public event Action<bool>? BusyStateChanged;

        public event Action? OpenImagesToPdfRequested;

        public PdfToolsView()
        {
            MergeQueue = new ObservableCollection<PdfQueueItem>();
            MergeQueue.CollectionChanged += OnMergeQueueChanged;

            InitializeComponent();
            DataContext = this;
        }

        public void Initialize(
            IPdfOperationsService pdfOperationsService,
            IDocumentConversionService conversionService,
            IPlatformServices platformServices,
            AppSettings settings)
        {
            _pdfOperationsService = pdfOperationsService ?? throw new ArgumentNullException(nameof(pdfOperationsService));
            _conversionService = conversionService ?? throw new ArgumentNullException(nameof(conversionService));
            _platformServices = platformServices ?? throw new ArgumentNullException(nameof(platformServices));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

            SyncOutputDirectory(settings.DefaultOutputDirectory);
            UpdateMergeHint();
        }

        public void SyncOutputDirectory(string outputDirectory)
        {
            _outputDirectory = outputDirectory;
            PdfToolsOutputLabel.Text = "Çıktı klasörü: " + _outputDirectory;
        }

        public void CancelActiveWork()
        {
            _cancellation?.Cancel();
        }

        private void OnMergeQueueChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            UpdateMergeHint();
        }

        private void UpdateMergeHint()
        {
            if (MergeEmptyHint != null)
            {
                MergeEmptyHint.Visibility = MergeQueue.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void AddMergePdfs(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Multiselect = true,
                Title = "Birleştirilecek PDF dosyalarını seç",
                Filter = "PDF dosyaları (*.pdf)|*.pdf"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            foreach (string file in dialog.FileNames)
            {
                MergeQueue.Add(new PdfQueueItem(file));
            }

            PdfToolsStatusText.Text = $"Birleştirme listesinde {MergeQueue.Count} PDF var.";
        }

        private void ClearMergeList(object sender, RoutedEventArgs e)
        {
            MergeQueue.Clear();
            PdfToolsStatusText.Text = "Birleştirme listesi temizlendi.";
        }

        private void MoveMergeItemUp(object sender, RoutedEventArgs e)
        {
            if (IsBusy) return;
            if (sender is Button btn && btn.Tag is PdfQueueItem item)
            {
                int index = MergeQueue.IndexOf(item);
                if (index > 0)
                {
                    MergeQueue.Move(index, index - 1);
                }
            }
        }

        private void MoveMergeItemDown(object sender, RoutedEventArgs e)
        {
            if (IsBusy) return;
            if (sender is Button btn && btn.Tag is PdfQueueItem item)
            {
                int index = MergeQueue.IndexOf(item);
                if (index >= 0 && index < MergeQueue.Count - 1)
                {
                    MergeQueue.Move(index, index + 1);
                }
            }
        }

        private void RemoveMergeItem(object sender, RoutedEventArgs e)
        {
            if (IsBusy) return;
            if (sender is Button btn && btn.Tag is PdfQueueItem item)
            {
                MergeQueue.Remove(item);
            }
        }

        private async void MergeQueuedPdfs(object sender, RoutedEventArgs e)
        {
            if (_pdfOperationsService == null) return;

            if (MergeQueue.Count < 2)
            {
                MessageBox.Show("PDF birleştirme için listeye en az iki PDF dosyası eklemelisin.", "Bilgi");
                return;
            }

            await RunPdfOperationAsync(
                "PDF dosyaları seçtiğin sırayla birleştiriliyor…",
                async token =>
                {
                    string mergedPath = await _pdfOperationsService.MergePdfsAsync(
                        MergeQueue.Select(q => q.FilePath).ToList(),
                        _outputDirectory,
                        "BirlestirilmisBelge",
                        token);
                    return $"Birleştirme tamamlandı: {Path.GetFileName(mergedPath)}";
                },
                "PDF Birleştirme Hatası");
        }

        private void OpenImagesToPdfEditor(object sender, RoutedEventArgs e)
        {
            OpenImagesToPdfRequested?.Invoke();
        }

        private async void SplitPdf(object sender, RoutedEventArgs e)
        {
            if (_pdfOperationsService == null) return;

            var dialog = new OpenFileDialog
            {
                Multiselect = false,
                Title = "Sayfalara bölünecek PDF dosyasını seç",
                Filter = "PDF dosyaları (*.pdf)|*.pdf"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            await RunPdfOperationAsync(
                "PDF sayfalara bölünüyor…",
                async token =>
                {
                    IReadOnlyList<string> pages = await _pdfOperationsService.SplitPdfAsync(
                        dialog.FileName,
                        _outputDirectory,
                        token);
                    return $"Tamamlandı: {pages.Count} ayrı PDF sayfası oluşturuldu.";
                },
                "PDF Bölme Hatası");
        }

        private async void ExtractPages(object sender, RoutedEventArgs e)
        {
            if (_pdfOperationsService == null) return;

            string rangeText = PageRangeInput.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(rangeText))
            {
                MessageBox.Show("Lütfen geçerli bir sayfa aralığı gir (örnek: 1-3, 5).", "Bilgi");
                return;
            }

            var dialog = new OpenFileDialog
            {
                Multiselect = false,
                Title = "Sayfa çıkarılacak PDF dosyasını seç",
                Filter = "PDF dosyaları (*.pdf)|*.pdf"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            await RunPdfOperationAsync(
                $"Sayfalar çıkarılıyor ({rangeText})…",
                async token =>
                {
                    string outputPath = await _pdfOperationsService.ExtractPagesAsync(
                        dialog.FileName,
                        rangeText,
                        _outputDirectory,
                        token);
                    return $"Tamamlandı: {Path.GetFileName(outputPath)}";
                },
                "Sayfa Çıkarma Hatası");
        }

        private async void RotatePdf(object sender, RoutedEventArgs e)
        {
            if (_pdfOperationsService == null) return;

            int degrees = Rotate180Radio.IsChecked == true ? 180 : (Rotate270Radio.IsChecked == true ? 270 : 90);

            var dialog = new OpenFileDialog
            {
                Multiselect = false,
                Title = $"{degrees}° döndürülecek PDF dosyasını seç",
                Filter = "PDF dosyaları (*.pdf)|*.pdf"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            await RunPdfOperationAsync(
                $"PDF {degrees}° döndürülüyor…",
                async token =>
                {
                    string outputPath = await _pdfOperationsService.RotatePdfPagesAsync(
                        dialog.FileName,
                        degrees,
                        _outputDirectory,
                        token);
                    return $"Tamamlandı ({degrees}°): {Path.GetFileName(outputPath)}";
                },
                "PDF Döndürme Hatası");
        }

        private async void ConvertPdfToTxt(object sender, RoutedEventArgs e)
        {
            await ConvertPdfToFormatAsync(TargetFormat.Txt);
        }

        private async void ConvertPdfToDocx(object sender, RoutedEventArgs e)
        {
            await ConvertPdfToFormatAsync(TargetFormat.Docx);
        }

        private async System.Threading.Tasks.Task ConvertPdfToFormatAsync(TargetFormat target)
        {
            if (_conversionService == null) return;

            var dialog = new OpenFileDialog
            {
                Multiselect = false,
                Title = $"{target.ToString().ToUpperInvariant()} biçimine aktarılacak PDF dosyasını seç",
                Filter = "PDF dosyaları (*.pdf)|*.pdf"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            await RunPdfOperationAsync(
                $"PDF metni {target.ToString().ToUpperInvariant()} olarak çıkarılıyor…",
                async token =>
                {
                    var request = new ConversionRequest(dialog.FileName, _outputDirectory, target);
                    ConversionResult result = await _conversionService.ConvertAsync(request, token);
                    return $"Tamamlandı: {Path.GetFileName(result.OutputPath)} ({result.Elapsed.TotalMilliseconds:0} ms)";
                },
                "PDF Dönüştürme Hatası");
        }

        private async System.Threading.Tasks.Task RunPdfOperationAsync(
            string progressMessage,
            Func<CancellationToken, System.Threading.Tasks.Task<string>> operation,
            string errorTitle)
        {
            _cancellation = new CancellationTokenSource();
            SetBusy(true);

            try
            {
                PdfToolsStatusText.Text = progressMessage;
                string successMessage = await operation(_cancellation.Token);
                PdfToolsStatusText.Text = successMessage;

                if (_settings?.OpenFolderAfterConversion == true)
                {
                    TryOpenOutputDirectory();
                }
            }
            catch (OperationCanceledException)
            {
                PdfToolsStatusText.Text = "İşlem iptal edildi.";
            }
            catch (Exception error)
            {
                PdfToolsStatusText.Text = "Hata: " + error.Message;
                MessageBox.Show(error.Message, errorTitle);
            }
            finally
            {
                _cancellation.Dispose();
                _cancellation = null;
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            AddMergePdfButton.IsEnabled = !busy;
            MergeClearButton.IsEnabled = !busy;
            MergeButton.IsEnabled = !busy;
            ImagesToPdfButton.IsEnabled = !busy;
            ExtractButton.IsEnabled = !busy;
            SplitButton.IsEnabled = !busy;
            RotateButton.IsEnabled = !busy;
            PdfToTxtButton.IsEnabled = !busy;
            PdfToDocxButton.IsEnabled = !busy;
            BusyStateChanged?.Invoke(busy);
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
    }
}
