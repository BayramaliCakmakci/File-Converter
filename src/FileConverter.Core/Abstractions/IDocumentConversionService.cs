using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FileConverter.Core.Models;

namespace FileConverter.Core.Abstractions
{
    public interface IDocumentConversionService
    {
        IReadOnlyCollection<string> SupportedExtensions { get; }

        bool IsSupported(string inputPath, TargetFormat targetFormat = TargetFormat.Pdf);

        Task<ConversionResult> ConvertAsync(
            ConversionRequest request,
            CancellationToken cancellationToken = default);

        Task<ConversionResult> ConvertToPdfAsync(
            string inputPath,
            string outputDirectory,
            CancellationToken cancellationToken = default);
    }
}
