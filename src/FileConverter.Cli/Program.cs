using System;
using System.Threading.Tasks;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Platform;
using FileConverter.Core.Services;

namespace FileConverter.Cli
{
    public static class Program
    {
        public static async Task<int> Main(string[] args)
        {
            IPlatformServices platformServices = PlatformServicesFactory.CreateForCurrentOS();
            IDocumentConversionService conversionService = DocumentConversionService.CreateDefault(platformServices);
            IPdfOperationsService pdfOperationsService = new PdfSharpOperationsService();

            var app = new CliApplication(conversionService, pdfOperationsService, platformServices);
            return await app.RunAsync(args).ConfigureAwait(false);
        }
    }
}
