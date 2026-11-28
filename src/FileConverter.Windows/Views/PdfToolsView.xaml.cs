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

        public event Action<TargetFormat>? OpenPdfToDocumentRequested;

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
            PdfToolsOutputLabel.Text = "Output folder: " + _outputDirectory;
        }

        public void CancelActiveWork()
        {
            _cancellation?.Cancel();
        }

        public void AddMergePdfPaths(IEnumerable<string> paths)
        {
            int added = 0;
            foreach (string path in paths)
            {
                if (File.Exists(path) && Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    MergeQueue.Add(new PdfQueueItem(path));
                    added++;
                }
            }

            if (added > 0)
            {
                PdfToolsStatusText.Text = $"{MergeQueue.Count} PDF(s) in merge queue.";
            }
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
                Title = "Select PDF files to merge",
                Filter = "PDF files (*.pdf)|*.pdf"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            foreach (string file in dialog.FileNames)
            {
                MergeQueue.Add(new PdfQueueItem(file));
            }

            PdfToolsStatusText.Text = $"{MergeQueue.Count} PDF(s) in merge queue.";
        }

        private void ClearMergeList(object sender, RoutedEventArgs e)
        {
            MergeQueue.Clear();
            PdfToolsStatusText.Text = "Merge queue cleared.";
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
                MessageBox.Show("Add at least two PDF files to the merge queue.", "Information");
                return;
            }

            await RunPdfOperationAsync(
                "Merging PDF files in selected order…",
                async token =>
                {
                    string mergedPath = await _pdfOperationsService.MergePdfsAsync(
                        MergeQueue.Select(q => q.FilePath).ToList(),
                        _outputDirectory,
                        "MergedDocument",
                        token);
                    return $"Merge completed: {Path.GetFileName(mergedPath)}";
                },
                "PDF Merge Error");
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
                Title = "Select a PDF file to split",
                Filter = "PDF files (*.pdf)|*.pdf"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            await RunPdfOperationAsync(
                "Splitting PDF into individual pages…",
                async token =>
                {
                    IReadOnlyList<string> pages = await _pdfOperationsService.SplitPdfAsync(
                        dialog.FileName,
                        _outputDirectory,
                        token);
                    return $"Completed: created {pages.Count} separate PDF page files.";
                },
                "PDF Split Error");
        }

        private async void ExtractPages(object sender, RoutedEventArgs e)
        {
            if (_pdfOperationsService == null) return;

            string rangeText = PageRangeInput.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(rangeText))
            {
                MessageBox.Show("Please enter a valid page range (example: 1-3, 5).", "Information");
                return;
            }

            var dialog = new OpenFileDialog
            {
                Multiselect = false,
                Title = "Select a PDF file to extract pages from",
                Filter = "PDF files (*.pdf)|*.pdf"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            await RunPdfOperationAsync(
                $"Extracting pages ({rangeText})…",
                async token =>
                {
                    string outputPath = await _pdfOperationsService.ExtractPagesAsync(
                        dialog.FileName,
                        rangeText,
                        _outputDirectory,
                        token);
                    return $"Completed: {Path.GetFileName(outputPath)}";
                },
                "Page Extraction Error");
        }

        private async void RotatePdf(object sender, RoutedEventArgs e)
        {
            if (_pdfOperationsService == null) return;

            int degrees = Rotate180Radio.IsChecked == true ? 180 : (Rotate270Radio.IsChecked == true ? 270 : 90);

            var dialog = new OpenFileDialog
            {
                Multiselect = false,
                Title = $"Select a PDF file to rotate {degrees}°",
                Filter = "PDF files (*.pdf)|*.pdf"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            await RunPdfOperationAsync(
                $"Rotating PDF pages by {degrees}°…",
                async token =>
                {
                    string outputPath = await _pdfOperationsService.RotatePdfPagesAsync(
                        dialog.FileName,
                        degrees,
                        _outputDirectory,
                        token);
                    return $"Completed ({degrees}°): {Path.GetFileName(outputPath)}";
                },
                "PDF Rotation Error");
        }

        private TargetFormat GetSelectedPdfDocumentFormat()
        {
            if (PdfToolPptxRadio?.IsChecked == true) return TargetFormat.Pptx;
            if (PdfToolMdRadio?.IsChecked == true) return TargetFormat.Md;
            if (PdfToolTxtRadio?.IsChecked == true) return TargetFormat.Txt;
            return TargetFormat.Docx;
        }

        private void OnPdfDocumentFormatChanged(object sender, RoutedEventArgs e)
        {
            if (PdfToDocConvertButton == null)
            {
                return;
            }

            TargetFormat target = GetSelectedPdfDocumentFormat();
            PdfToDocConvertButton.Content = $"Convert to {target.ToString().ToUpperInvariant()}";
        }

        private async void ConvertPdfToSelectedDocument(object sender, RoutedEventArgs e)
        {
            await ConvertPdfToFormatAsync(GetSelectedPdfDocumentFormat());
        }

        private void OpenPdfToDocumentQueue(object sender, RoutedEventArgs e)
        {
            OpenPdfToDocumentRequested?.Invoke(GetSelectedPdfDocumentFormat());
        }

        private async System.Threading.Tasks.Task ConvertPdfToFormatAsync(TargetFormat target)
        {
            if (_conversionService == null) return;

            var dialog = new OpenFileDialog
            {
                Multiselect = false,
                Title = $"Select a PDF file to convert to {target.ToString().ToUpperInvariant()}",
                Filter = "PDF files (*.pdf)|*.pdf"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            await RunPdfOperationAsync(
                $"Converting PDF to {target.ToString().ToUpperInvariant()}…",
                async token =>
                {
                    var request = new ConversionRequest(dialog.FileName, _outputDirectory, target);
                    ConversionResult result = await _conversionService.ConvertAsync(request, token);
                    return $"Completed: {Path.GetFileName(result.OutputPath)} ({result.Elapsed.TotalMilliseconds:0} ms)";
                },
                "PDF Export Error");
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
                PdfToolsStatusText.Text = "Operation cancelled.";
            }
            catch (Exception error)
            {
                PdfToolsStatusText.Text = "Error: " + error.Message;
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
            PdfDocFormatPanel.IsEnabled = !busy;
            PdfToDocConvertButton.IsEnabled = !busy;
            OpenPdfToDocQueueButton.IsEnabled = !busy;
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
                MessageBox.Show(error.Message, "Unable to Open Folder");
            }
        }
    }
}
