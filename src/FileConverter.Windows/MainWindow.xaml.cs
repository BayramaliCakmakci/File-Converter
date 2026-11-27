using System;
using System.ComponentModel;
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
                new WpfThemeService())
        {
        }

        public MainWindow(
            IDocumentConversionService conversionService,
            IPdfOperationsService pdfOperationsService,
            IImageThumbnailService thumbnailService,
            IPlatformServices platformServices,
            IAppSettingsService settingsService,
            IThemeService themeService)
        {
            if (conversionService == null) throw new ArgumentNullException(nameof(conversionService));
            if (pdfOperationsService == null) throw new ArgumentNullException(nameof(pdfOperationsService));
            if (thumbnailService == null) throw new ArgumentNullException(nameof(thumbnailService));
            if (platformServices == null) throw new ArgumentNullException(nameof(platformServices));
            if (settingsService == null) throw new ArgumentNullException(nameof(settingsService));
            if (themeService == null) throw new ArgumentNullException(nameof(themeService));

            AppSettings settings = settingsService.Load();
            themeService.ApplyTheme(settings.IsDarkMode);

            InitializeComponent();

            ConvertViewControl.Initialize(conversionService, platformServices, settings);
            ImagesToPdfViewControl.Initialize(pdfOperationsService, thumbnailService, platformServices, settings);
            PdfToolsViewControl.Initialize(pdfOperationsService, conversionService, platformServices, settings);
            SettingsViewControl.Initialize(settingsService, themeService, platformServices, settings);

            ConvertViewControl.BusyStateChanged += SetNavigationBusy;
            ImagesToPdfViewControl.BusyStateChanged += SetNavigationBusy;
            PdfToolsViewControl.BusyStateChanged += SetNavigationBusy;
            PdfToolsViewControl.OpenImagesToPdfRequested += NavigateToImagesToPdf;
            PdfToolsViewControl.OpenPdfToDocumentRequested += NavigateToPdfToDocument;
            SettingsViewControl.DefaultOutputDirectoryChanged += OnDefaultOutputDirectoryChanged;

            _isReady = true;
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
