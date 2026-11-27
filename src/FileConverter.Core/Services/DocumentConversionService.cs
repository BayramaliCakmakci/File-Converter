using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Models;

namespace FileConverter.Core.Services
{
    public sealed class DocumentConversionService : IDocumentConversionService
    {
        private readonly IDocumentConverterFactory _converterFactory;

        public DocumentConversionService(IDocumentConverterFactory converterFactory)
        {
            _converterFactory = converterFactory ?? throw new ArgumentNullException(nameof(converterFactory));
        }

        public static IDocumentConversionService CreateDefault(
            IPlatformServices? platformServices = null,
            IConversionLogger? logger = null)
        {
            var builder = new DocumentConversionServiceBuilder()
                .WithDefaultConverters();

            if (platformServices != null)
            {
                builder.WithPlatformServices(platformServices);
            }

            if (logger != null)
            {
                builder.WithLogger(logger);
            }
            else
            {
                builder.WithDefaultFileLogging();
            }

            return builder.Build();
        }

        public IReadOnlyCollection<string> SupportedExtensions =>
            _converterFactory.GetSupportedInputExtensions(TargetFormat.Pdf);

        public bool IsSupported(string inputPath, TargetFormat targetFormat = TargetFormat.Pdf)
        {
            return _converterFactory.TryResolve(inputPath, targetFormat, out _);
        }

        public async Task<ConversionResult> ConvertAsync(
            ConversionRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            IDocumentConverter converter = _converterFactory.Resolve(request.InputPath, request.TargetFormat);
            return await converter.ConvertAsync(request, cancellationToken).ConfigureAwait(false);
        }

        public Task<ConversionResult> ConvertToPdfAsync(
            string inputPath,
            string outputDirectory,
            CancellationToken cancellationToken = default)
        {
            var request = new ConversionRequest(inputPath, outputDirectory, TargetFormat.Pdf);
            return ConvertAsync(request, cancellationToken);
        }
    }
}
