using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FileConverter.Core.Models;

namespace FileConverter.Core.Abstractions
{
    public interface IDocumentConverter
    {
        string Name { get; }

        IReadOnlyCollection<string> SupportedInputExtensions { get; }

        IReadOnlyCollection<TargetFormat> SupportedTargetFormats { get; }

        bool CanConvert(string inputPath, TargetFormat targetFormat);

        Task<ConversionResult> ConvertAsync(
            ConversionRequest request,
            CancellationToken cancellationToken = default);
    }
}
