using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Models;
using FileConverter.Core.Platform;
using FileConverter.Core.Services;
using FileConverter.Windows.Models;
using FileConverter.Windows.Services;
using FileConverter.Windows.Views;

namespace FileConverter.Windows
{
    public partial class MainWindow : Window
    {
        private static readonly HashSet<string> ImageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif"
        };

        private readonly bool _isReady;

        public MainWindow()
            : this(PlatformServicesFactory.CreateForCurrentOS())
        {
        }

        private MainWindow(IPlatformServices platformServices)
            : this(
                DocumentConversionService.CreateDefault(platformServices),
                new PdfSharpOperationsService(),
                new SkiaImageThumbnailService(),
                platformServices,
                new JsonAppSettingsService(platformServices),
                new WpfThemeService(),
                new WindowsContextMenuService())
        {
        }

        public MainWindow(
            IDocumentConversionService conversionService,
            IPdfOperationsService pdfOperationsService,
            IImageThumbnailService thumbnailService,
            IPlatformServices platformServices,
            IAppSettingsService settingsService,
            IThemeService themeService,
            IContextMenuService contextMenuService)
        {
            if (conversionService == null) throw new ArgumentNullException(nameof(conversionService));
            if (pdfOperationsService == null) throw new ArgumentNullException(nameof(pdfOperationsService));
            if (thumbnailService == null) throw new ArgumentNullException(nameof(thumbnailService));
            if (platformServices == null) throw new ArgumentNullException(nameof(platformServices));
            if (settingsService == null) throw new ArgumentNullException(nameof(settingsService));
            if (themeService == null) throw new ArgumentNullException(nameof(themeService));
            if (contextMenuService == null) throw new ArgumentNullException(nameof(contextMenuService));

            AppSettings settings = settingsService.Load();
            themeService.ApplyTheme(settings.IsDarkMode);

            InitializeComponent();

            ConvertViewControl.Initialize(conversionService, platformServices, settings);
            ImagesToPdfViewControl.Initialize(pdfOperationsService, thumbnailService, platformServices, settings);
            PdfToolsViewControl.Initialize(pdfOperationsService, conversionService, platformServices, settings);
            SettingsViewControl.Initialize(settingsService, themeService, platformServices, contextMenuService, settings);

            ConvertViewControl.BusyStateChanged += SetNavigationBusy;
            ImagesToPdfViewControl.BusyStateChanged += SetNavigationBusy;
            PdfToolsViewControl.BusyStateChanged += SetNavigationBusy;
            PdfToolsViewControl.OpenImagesToPdfRequested += NavigateToImagesToPdf;
            PdfToolsViewControl.OpenPdfToDocumentRequested += NavigateToPdfToDocument;
            SettingsViewControl.DefaultOutputDirectoryChanged += OnDefaultOutputDirectoryChanged;

            _isReady = true;
        }

        public async Task ApplyShellLaunchAsync(ShellLaunchRequest request)
        {
            if (request == null || !request.HasFiles)
            {
                return;
            }

            if (request.Action == ShellActionKind.PhotosToPdf)
            {
                NavImagesToPdf.IsChecked = true;
                ShowView(ImagesToPdfViewControl);
                await ImagesToPdfViewControl.AddPhotoPathsAsync(request.Files);
                return;
            }

            if (request.Action == ShellActionKind.MergePdfs)
            {
                NavPdfTools.IsChecked = true;
                ShowView(PdfToolsViewControl);
                PdfToolsViewControl.AddMergePdfPaths(request.Files);
                return;
            }

            bool allImages = request.Files.All(f => ImageExtensions.Contains(Path.GetExtension(f)));
            bool allPdfs = request.Files.All(f => Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase));

            if (allImages && request.Files.Count >= 2)
            {
                NavImagesToPdf.IsChecked = true;
                ShowView(ImagesToPdfViewControl);
                await ImagesToPdfViewControl.AddPhotoPathsAsync(request.Files);
            }
            else if (allPdfs)
            {
                ConvertViewControl.SetMode(ConverterViewMode.PdfToDocument);
                NavPdfToDocument.IsChecked = true;
                ShowView(ConvertViewControl);
                ConvertViewControl.AddPaths(request.Files);
            }
            else
            {
                ConvertViewControl.SetMode(ConverterViewMode.DocumentToPdf);
                NavDocumentToPdf.IsChecked = true;
                ShowView(ConvertViewControl);
                ConvertViewControl.AddPaths(request.Files);
            }
        }

        private void NavigateToImagesToPdf()
        {
            NavImagesToPdf.IsChecked = true;
        }

        private void NavigateToPdfToDocument(TargetFormat preselectedFormat)
        {
            ConvertViewControl.SetMode(ConverterViewMode.PdfToDocument, preselectedFormat);
            NavPdfToDocument.IsChecked = true;
            ShowView(ConvertViewControl);
        }

        private void OnNavigationChanged(object sender, RoutedEventArgs e)
        {
            if (!_isReady)
            {
                return;
            }

            if (NavDocumentToPdf.IsChecked == true)
            {
                ConvertViewControl.SetMode(ConverterViewMode.DocumentToPdf);
                ShowView(ConvertViewControl);
            }
            else if (NavPdfToDocument.IsChecked == true)
            {
                ConvertViewControl.SetMode(ConverterViewMode.PdfToDocument);
                ShowView(ConvertViewControl);
            }
            else if (NavImagesToPdf.IsChecked == true)
            {
                ShowView(ImagesToPdfViewControl);
            }
            else if (NavImageConvert.IsChecked == true)
            {
                ConvertViewControl.SetMode(ConverterViewMode.ImageConverter);
                ShowView(ConvertViewControl);
            }
            else if (NavPdfTools.IsChecked == true)
            {
                ShowView(PdfToolsViewControl);
            }
            else if (NavSettings.IsChecked == true)
            {
                SettingsViewControl.RefreshContextMenuStatus();
                ShowView(SettingsViewControl);
            }
        }

        private void ShowView(UIElement activeView)
        {
            ConvertViewControl.Visibility = activeView == ConvertViewControl ? Visibility.Visible : Visibility.Collapsed;
            ImagesToPdfViewControl.Visibility = activeView == ImagesToPdfViewControl ? Visibility.Visible : Visibility.Collapsed;
            PdfToolsViewControl.Visibility = activeView == PdfToolsViewControl ? Visibility.Visible : Visibility.Collapsed;
            SettingsViewControl.Visibility = activeView == SettingsViewControl ? Visibility.Visible : Visibility.Collapsed;
        }

        private void SetNavigationBusy(bool busy)
        {
            NavDocumentToPdf.IsEnabled = !busy;
            NavPdfToDocument.IsEnabled = !busy;
            NavImagesToPdf.IsEnabled = !busy;
            NavImageConvert.IsEnabled = !busy;
            NavPdfTools.IsEnabled = !busy;
            NavSettings.IsEnabled = !busy;
        }

        private void OnDefaultOutputDirectoryChanged(string newDirectory)
        {
            ConvertViewControl.SyncOutputDirectory(newDirectory);
            ImagesToPdfViewControl.SyncOutputDirectory(newDirectory);
            PdfToolsViewControl.SyncOutputDirectory(newDirectory);
        }

        private void OnClosing(object? sender, CancelEventArgs e)
        {
            if (ConvertViewControl.IsBusy || ImagesToPdfViewControl.IsBusy || PdfToolsViewControl.IsBusy)
            {
                e.Cancel = true;
                ConvertViewControl.CancelActiveWork();
                ImagesToPdfViewControl.CancelActiveWork();
                PdfToolsViewControl.CancelActiveWork();
                MessageBox.Show(
                    "An operation is currently stopping. You can close the window once it finishes.",
                    "Operation In Progress");
            }
        }
    }
}
