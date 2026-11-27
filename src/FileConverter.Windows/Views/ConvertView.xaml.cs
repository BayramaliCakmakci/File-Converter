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
    public enum ConverterViewMode
    {
        DocumentToPdf,
        PdfToDocument,
        ImageConverter
    }

    public partial class ConvertView : UserControl
    {
        private IDocumentConversionService? _conversionService;
        private IPlatformServices? _platformServices;
        private AppSettings? _settings;

        private string _outputDirectory = string.Empty;
        private ConverterViewMode _mode = ConverterViewMode.DocumentToPdf;
        private TargetFormat _selectedDocumentFormat = TargetFormat.Docx;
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

        public void SetMode(ConverterViewMode mode, TargetFormat? preselectedDocumentFormat = null)
        {
            bool modeChanged = _mode != mode;
            _mode = mode;

            if (mode == ConverterViewMode.PdfToDocument && preselectedDocumentFormat.HasValue)
            {
                ApplyDocumentFormatSelection(preselectedDocumentFormat.Value);
            }

            if (modeChanged)
            {
                Items.Clear();
                ProgressPanel.Visibility = Visibility.Collapsed;
                Summary.Text = mode switch
                {
                    ConverterViewMode.PdfToDocument => "PDF → Document mode active. Select a document type and add PDF files.",
                    ConverterViewMode.ImageConverter => "Image converter mode active. Choose a target format and add images.",
                    _ => "Document → PDF mode active. Drag and drop or browse for files."
                };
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

        private TargetFormat ActiveTargetFormat => _mode switch
        {
            ConverterViewMode.PdfToDocument => _selectedDocumentFormat,
            ConverterViewMode.ImageConverter => _selectedImageFormat,
            _ => TargetFormat.Pdf
        };

        private void ApplyDocumentFormatSelection(TargetFormat format)
        {
            bool previousInit = _isInitializing;
            _isInitializing = true;
            try
            {
                switch (format)
                {
                    case TargetFormat.Pptx:
                        _selectedDocumentFormat = TargetFormat.Pptx;
                        TargetPptxRadio.IsChecked = true;
                        break;
                    case TargetFormat.Md:
                        _selectedDocumentFormat = TargetFormat.Md;
                        TargetMdRadio.IsChecked = true;
                        break;
                    case TargetFormat.Txt:
                        _selectedDocumentFormat = TargetFormat.Txt;
                        TargetTxtRadio.IsChecked = true;
                        break;
                    default:
                        _selectedDocumentFormat = TargetFormat.Docx;
                        TargetDocxRadio.IsChecked = true;
                        break;
                }
            }
            finally
            {
                _isInitializing = previousInit;
            }
        }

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
            switch (_mode)
            {
                case ConverterViewMode.PdfToDocument:
                    ViewTitle.Text = "PDF → Document Converter";
                    ViewSubtitle.Text = "Convert PDF files into editable Word (DOCX), PowerPoint (PPTX), Markdown (MD), or plain text (TXT) documents locally.";
                    DocumentTargetBar.Visibility = Visibility.Visible;
                    ImageTargetBar.Visibility = Visibility.Collapsed;
                    DocBadgesPanel.Visibility = Visibility.Collapsed;
                    PdfBadgesPanel.Visibility = Visibility.Visible;
                    ImageBadgesPanel.Visibility = Visibility.Collapsed;
                    ConvertButton.Content = $"Convert to {_selectedDocumentFormat.ToString().ToUpperInvariant()}";
                    break;

                case ConverterViewMode.ImageConverter:
                    ViewTitle.Text = "Image Format Converter";
                    ViewSubtitle.Text = "Convert PNG, JPG, WEBP, BMP, and GIF images to your selected target format.";
                    DocumentTargetBar.Visibility = Visibility.Collapsed;
                    ImageTargetBar.Visibility = Visibility.Visible;
                    DocBadgesPanel.Visibility = Visibility.Collapsed;
                    PdfBadgesPanel.Visibility = Visibility.Collapsed;
                    ImageBadgesPanel.Visibility = Visibility.Visible;
                    ConvertButton.Content = $"Convert to {_selectedImageFormat.ToString().ToUpperInvariant()}";
                    break;

                default:
                    ViewTitle.Text = "Document → PDF Converter";
                    ViewSubtitle.Text = "Convert DOCX, PPTX, TXT, MD, and images to PDF locally using pure .NET libraries.";
                    DocumentTargetBar.Visibility = Visibility.Collapsed;
                    ImageTargetBar.Visibility = Visibility.Collapsed;
                    DocBadgesPanel.Visibility = Visibility.Visible;
                    PdfBadgesPanel.Visibility = Visibility.Collapsed;
                    ImageBadgesPanel.Visibility = Visibility.Collapsed;
                    ConvertButton.Content = "Convert to PDF";
                    break;
            }
        }

        private void OnDocumentTargetChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing || IsBusy)
            {
                return;
            }

            if (TargetDocxRadio.IsChecked == true) _selectedDocumentFormat = TargetFormat.Docx;
            else if (TargetPptxRadio.IsChecked == true) _selectedDocumentFormat = TargetFormat.Pptx;
            else if (TargetMdRadio.IsChecked == true) _selectedDocumentFormat = TargetFormat.Md;
            else if (TargetTxtRadio.IsChecked == true) _selectedDocumentFormat = TargetFormat.Txt;

            foreach (ConversionItemViewModel item in Items)
            {
                item.ResetToPending();
            }

            ProgressPanel.Visibility = Visibility.Collapsed;
            UpdateConversionModeUi();
        }

        private void OnImageTargetChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing || IsBusy)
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
            string filter = _mode switch
            {
                ConverterViewMode.PdfToDocument => "PDF files (*.pdf)|*.pdf",
                ConverterViewMode.ImageConverter => "Images (*.png;*.jpg;*.webp;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp",
                _ => "Supported files|*.docx;*.pptx;*.txt;*.md;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|" +
                     "Office documents (*.docx;*.pptx)|*.docx;*.pptx|" +
                     "Images (*.png;*.jpg;*.webp;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|" +
                     "Text files (*.txt;*.md)|*.txt;*.md"
            };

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

            Summary.Text = $"{Items.Count} file(s) queued." +
                           (skipped > 0 ? $" {skipped} unsupported item(s) skipped." : string.Empty);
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
                Summary.Text = Items.Count == 0 ? "Queue is empty." : $"{Items.Count} file(s) queued.";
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
                    MessageBox.Show(error.Message, "Unable to Open File");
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
                ? "Release to add files to the queue"
                : "Drag and drop your files here";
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
                Summary.Text = "Add new files to start converting.";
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
            UpdateProgressUi(0, total, "Starting…");

            try
            {
                foreach (ConversionItemViewModel item in pending)
                {
                    if (_cancellation.IsCancellationRequested)
                    {
                        break;
                    }

                    item.State = ConversionItemState.Running;
                    item.Status = "Converting…";
                    UpdateProgressUi(processed, total, $"Processing: {item.Name}");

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
                        item.Status = "Cancelled by user";
                        break;
                    }
                    catch (Exception error)
                    {
                        item.State = ConversionItemState.Failed;
                        item.Status = error.Message;
                    }

                    processed++;
                    UpdateProgressUi(processed, total, $"{processed} / {total} processed");
                }

                Summary.Text = $"{succeeded}/{total} file(s) converted." +
                               (_cancellation.IsCancellationRequested ? " Operation cancelled." : string.Empty);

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
            DocumentTargetBar.IsEnabled = !busy;
            ImageTargetBar.IsEnabled = !busy;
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
            Summary.Text = "Queue cleared.";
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
                MessageBox.Show(error.Message, "Unable to Open Folder");
            }
        }
    }
}
