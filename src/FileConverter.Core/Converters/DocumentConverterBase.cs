using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Infrastructure;
using FileConverter.Core.Models;

namespace FileConverter.Core.Converters
{
    public abstract class DocumentConverterBase : IDocumentConverter
    {
        public abstract string Name { get; }

        public abstract IReadOnlyCollection<string> SupportedInputExtensions { get; }

        public abstract IReadOnlyCollection<TargetFormat> SupportedTargetFormats { get; }

        public virtual bool CanConvert(string inputPath, TargetFormat targetFormat)
        {
            if (string.IsNullOrWhiteSpace(inputPath))
            {
                return false;
            }

            string extension = Path.GetExtension(inputPath);
            if (string.IsNullOrEmpty(extension))
            {
                return false;
            }

            bool supportsInput = false;
            foreach (string supported in SupportedInputExtensions)
            {
                if (string.Equals(supported, extension, StringComparison.OrdinalIgnoreCase))
                {
                    supportsInput = true;
                    break;
                }
            }

            if (!supportsInput)
            {
                return false;
            }

            foreach (TargetFormat supportedTarget in SupportedTargetFormats)
            {
                if (supportedTarget == targetFormat)
                {
                    return true;
                }
            }

            return false;
        }

        public Task<ConversionResult> ConvertAsync(
            ConversionRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            return Task.Run(() => RunTemplate(request, cancellationToken), cancellationToken);
        }

        private ConversionResult RunTemplate(ConversionRequest request, CancellationToken cancellationToken)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            string validatedInput = PathValidationHelper.ValidateInputFile(request.InputPath);
            if (!CanConvert(validatedInput, request.TargetFormat))
            {
                throw new NotSupportedException(
                    $"'{Name}' dönüştürücüsü '{Path.GetExtension(validatedInput)}' -> '{request.TargetFormat}' dönüşümünü desteklemiyor.");
            }

            string validatedOutputDir = PathValidationHelper.EnsureOutputDirectory(request.OutputDirectory);
            string baseName = string.IsNullOrWhiteSpace(request.OutputBaseName)
                ? Path.GetFileNameWithoutExtension(validatedInput)
                : request.OutputBaseName;

            cancellationToken.ThrowIfCancellationRequested();

            string? reservedOutputPath = null;
            try
            {
                reservedOutputPath = PathValidationHelper.ReserveUniqueOutputPath(
                    validatedOutputDir,
                    baseName,
                    request.TargetFormat.ToFileExtension());

                OnBeforeConvert(request);
                ExecuteConversion(validatedInput, reservedOutputPath, request, cancellationToken);
                stopwatch.Stop();

                return new ConversionResult(
                    validatedInput,
                    reservedOutputPath,
                    request.TargetFormat,
                    Name,
                    stopwatch.Elapsed);
            }
            catch (OperationCanceledException)
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw;
            }
            catch (Exception ex) when (!(ex is FileNotFoundException || ex is NotSupportedException || ex is ArgumentException || ex is InvalidOperationException))
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw new InvalidOperationException($"'{Name}' dönüştürme sırasında hata oluştu: {ex.Message}", ex);
            }
            catch
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw;
            }
        }

        protected virtual void OnBeforeConvert(ConversionRequest request)
        {
        }

        protected abstract void ExecuteConversion(
            string validatedInputPath,
            string outputPath,
            ConversionRequest request,
            CancellationToken cancellationToken);
    }
}
