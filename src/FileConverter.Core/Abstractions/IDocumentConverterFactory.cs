using System.Collections.Generic;
using FileConverter.Core.Models;

namespace FileConverter.Core.Abstractions
{
    public interface IDocumentConverterFactory
    {
        IReadOnlyCollection<string> GetSupportedInputExtensions(TargetFormat targetFormat);

        bool TryResolve(string inputPath, TargetFormat targetFormat, out IDocumentConverter? converter);

        IDocumentConverter Resolve(string inputPath, TargetFormat targetFormat);
    }
}
