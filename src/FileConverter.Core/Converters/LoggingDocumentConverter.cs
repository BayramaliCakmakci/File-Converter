using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Models;

namespace FileConverter.Core.Converters
{
    public sealed class LoggingDocumentConverter : IDocumentConverter
    {
        private readonly IDocumentConverter _inner;
        private readonly IConversionLogger _logger;

        public LoggingDocumentConverter(IDocumentConverter inner, IConversionLogger logger)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public string Name => _inner.Name;

        public IReadOnlyCollection<string> SupportedInputExtensions => _inner.SupportedInputExtensions;

        public IReadOnlyCollection<TargetFormat> SupportedTargetFormats => _inner.SupportedTargetFormats;

        public bool CanConvert(string inputPath, TargetFormat targetFormat)
        {
            return _inner.CanConvert(inputPath, targetFormat);
        }

        public async Task<ConversionResult> ConvertAsync(
            ConversionRequest request,
            CancellationToken cancellationToken = default)
        {
            string fileName = request != null ? Path.GetFileName(request.InputPath) : "(null)";
            _logger.LogInfo($"Başladı: '{fileName}' -> {request?.TargetFormat} ({_inner.Name})");

            try
            {
                ConversionResult result = await _inner.ConvertAsync(request!, cancellationToken).ConfigureAwait(false);
                _logger.LogInfo(
                    $"Tamamlandı: '{Path.GetFileName(result.OutputPath)}' ({result.Elapsed.TotalMilliseconds:0} ms, {_inner.Name})");
                return result;
            }
            catch (OperationCanceledException)
            {
                _logger.LogInfo($"İptal edildi: '{fileName}' ({_inner.Name})");
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Başarısız: '{fileName}' ({_inner.Name})", ex);
                throw;
            }
        }
    }
}
