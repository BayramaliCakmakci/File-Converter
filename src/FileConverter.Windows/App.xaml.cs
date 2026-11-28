using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Models;
using FileConverter.Core.Platform;
using FileConverter.Core.Services;
using FileConverter.Windows.Models;
using FileConverter.Windows.Services;

namespace FileConverter.Windows
{
    public partial class App : Application
    {
        private async void OnStartup(object sender, StartupEventArgs e)
        {
            ShellLaunchRequest request = ShellLaunchParser.Parse(e.Args);

            if (request.Action == ShellActionKind.QuickConvert &&
                request.QuickTargetFormat.HasValue &&
                request.HasFiles)
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                await RunQuickConversionAsync(request.Files, request.QuickTargetFormat.Value);
                Shutdown(0);
                return;
            }

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            mainWindow.Show();

            if (request.HasFiles)
            {
                await mainWindow.ApplyShellLaunchAsync(request);
            }
        }

        private static async Task RunQuickConversionAsync(IReadOnlyList<string> files, TargetFormat targetFormat)
        {
            IPlatformServices platform = PlatformServicesFactory.CreateForCurrentOS();
            IDocumentConversionService conversionService = DocumentConversionService.CreateDefault(platform);

            var errors = new List<string>();

            foreach (string inputPath in files)
            {
                try
                {
                    string outputDir = Path.GetDirectoryName(inputPath) ?? platform.GetDefaultOutputDirectory();
                    var request = new ConversionRequest(inputPath, outputDir, targetFormat);
                    await conversionService.ConvertAsync(request);
                }
                catch (Exception ex)
                {
                    errors.Add($"{Path.GetFileName(inputPath)}: {ex.Message}");
                }
            }

            if (errors.Count > 0)
            {
                MessageBox.Show(
                    "Some files could not be converted:\n\n" + string.Join("\n", errors),
                    "FileConverter — Quick Convert",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }
}
