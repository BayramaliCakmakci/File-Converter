using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FileConverter.Core.Models;

namespace FileConverter.Core.Abstractions
{
    public interface IPdfOperationsService
    {
        Task<string> MergePdfsAsync(
            IEnumerable<string> inputPdfPaths,
            string outputDirectory,
            string outputFileName = "BirlestirilmisBelge",
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<string>> SplitPdfAsync(
            string inputPdfPath,
            string outputDirectory,
            CancellationToken cancellationToken = default);

        Task<string> MergeImagesToPdfAsync(
            IEnumerable<string> imagePaths,
            string outputDirectory,
            string outputFileName = "GorselBelgesi",
            CancellationToken cancellationToken = default);

        Task<string> MergeImagesToPdfAsync(
            IEnumerable<ImagePdfPageInput> pages,
            string outputDirectory,
            string outputFileName = "GorselBelgesi",
            ImagePdfLayoutMode layoutMode = ImagePdfLayoutMode.OriginalSize,
            CancellationToken cancellationToken = default);

        Task<string> ExtractPagesAsync(
            string inputPdfPath,
            string pageRangeExpression,
            string outputDirectory,
            CancellationToken cancellationToken = default);

        Task<string> RotatePdfPagesAsync(
            string inputPdfPath,
            int rotationDegrees,
            string outputDirectory,
            CancellationToken cancellationToken = default);
    }
}
