using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Infrastructure;
using FileConverter.Core.Models;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace FileConverter.Core.Services
{
    public sealed class PdfSharpOperationsService : IPdfOperationsService
    {
        private static readonly HashSet<string> SupportedImageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp"
        };

        public Task<string> MergePdfsAsync(
            IEnumerable<string> inputPdfPaths,
            string outputDirectory,
            string outputFileName = "MergedDocument",
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() => MergeInternal(inputPdfPaths, outputDirectory, outputFileName, cancellationToken), cancellationToken);
        }

        public Task<IReadOnlyList<string>> SplitPdfAsync(
            string inputPdfPath,
            string outputDirectory,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() => SplitInternal(inputPdfPath, outputDirectory, cancellationToken), cancellationToken);
        }

        public Task<string> MergeImagesToPdfAsync(
            IEnumerable<string> imagePaths,
            string outputDirectory,
            string outputFileName = "ImageDocument",
            CancellationToken cancellationToken = default)
        {
            if (imagePaths == null)
            {
                throw new ArgumentNullException(nameof(imagePaths));
            }

            IEnumerable<ImagePdfPageInput> pageInputs = imagePaths.Select(p => new ImagePdfPageInput(p, 0));
            return MergeImagesToPdfAsync(pageInputs, outputDirectory, outputFileName, ImagePdfLayoutMode.OriginalSize, cancellationToken);
        }

        public Task<string> MergeImagesToPdfAsync(
            IEnumerable<ImagePdfPageInput> pages,
            string outputDirectory,
            string outputFileName = "ImageDocument",
            ImagePdfLayoutMode layoutMode = ImagePdfLayoutMode.OriginalSize,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(
                () => MergeImagesInternal(pages, outputDirectory, outputFileName, layoutMode, cancellationToken),
                cancellationToken);
        }

        public Task<string> ExtractPagesAsync(
            string inputPdfPath,
            string pageRangeExpression,
            string outputDirectory,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() => ExtractPagesInternal(inputPdfPath, pageRangeExpression, outputDirectory, cancellationToken), cancellationToken);
        }

        public Task<string> RotatePdfPagesAsync(
            string inputPdfPath,
            int rotationDegrees,
            string outputDirectory,
            CancellationToken cancellationToken = default)
        {
            return Task.Run(() => RotateInternal(inputPdfPath, rotationDegrees, outputDirectory, cancellationToken), cancellationToken);
        }

        private static string MergeInternal(
            IEnumerable<string> inputPdfPaths,
            string outputDirectory,
            string outputFileName,
            CancellationToken cancellationToken)
        {
            if (inputPdfPaths == null)
            {
                throw new ArgumentNullException(nameof(inputPdfPaths));
            }

            List<string> paths = inputPdfPaths.Select(PathValidationHelper.ValidateInputFile).ToList();
            if (paths.Count < 2)
            {
                throw new ArgumentException("At least two PDF files must be selected to merge.", nameof(inputPdfPaths));
            }

            foreach (string pdfPath in paths)
            {
                if (!string.Equals(Path.GetExtension(pdfPath), ".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    throw new NotSupportedException($"Only PDF files can be merged: '{Path.GetFileName(pdfPath)}'.");
                }
            }

            string validatedOutputDir = PathValidationHelper.EnsureOutputDirectory(outputDirectory);
            cancellationToken.ThrowIfCancellationRequested();

            string? reservedOutputPath = null;
            try
            {
                reservedOutputPath = PathValidationHelper.ReserveUniquePdfPath(validatedOutputDir, outputFileName);

                using (var outputDocument = new PdfDocument())
                {
                    outputDocument.Info.Title = outputFileName;
                    outputDocument.Info.Creator = "FileConverter (.NET)";

                    foreach (string pdfPath in paths)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        using (PdfDocument inputDocument = PdfReader.Open(pdfPath, PdfDocumentOpenMode.Import))
                        {
                            for (int pageIndex = 0; pageIndex < inputDocument.PageCount; pageIndex++)
                            {
                                cancellationToken.ThrowIfCancellationRequested();
                                outputDocument.AddPage(inputDocument.Pages[pageIndex]);
                            }
                        }
                    }

                    outputDocument.Save(reservedOutputPath);
                }

                return reservedOutputPath;
            }
            catch (OperationCanceledException)
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw;
            }
            catch (Exception ex) when (!(ex is FileNotFoundException || ex is NotSupportedException || ex is ArgumentException))
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw new InvalidOperationException($"Failed to merge PDF files: {ex.Message}", ex);
            }
            catch
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw;
            }
        }

        private static IReadOnlyList<string> SplitInternal(
            string inputPdfPath,
            string outputDirectory,
            CancellationToken cancellationToken)
        {
            string validatedInput = PathValidationHelper.ValidateInputFile(inputPdfPath);
            if (!string.Equals(Path.GetExtension(validatedInput), ".pdf", StringComparison.OrdinalIgnoreCase))
            {
                throw new NotSupportedException("Splitting is only supported for PDF files.");
            }

            string validatedOutputDir = PathValidationHelper.EnsureOutputDirectory(outputDirectory);
            string baseName = Path.GetFileNameWithoutExtension(validatedInput);
            var reservedFiles = new List<string>();

            try
            {
                using (PdfDocument inputDocument = PdfReader.Open(validatedInput, PdfDocumentOpenMode.Import))
                {
                    for (int pageIndex = 0; pageIndex < inputDocument.PageCount; pageIndex++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        string pageOutputPath = PathValidationHelper.ReserveUniquePdfPath(
                            validatedOutputDir,
                            $"{baseName}_Page_{pageIndex + 1}");
                        reservedFiles.Add(pageOutputPath);

                        using (var singlePageDoc = new PdfDocument())
                        {
                            singlePageDoc.AddPage(inputDocument.Pages[pageIndex]);
                            singlePageDoc.Save(pageOutputPath);
                        }
                    }
                }

                return reservedFiles;
            }
            catch (OperationCanceledException)
            {
                DeleteAll(reservedFiles);
                throw;
            }
            catch (Exception ex) when (!(ex is FileNotFoundException || ex is NotSupportedException || ex is ArgumentException))
            {
                DeleteAll(reservedFiles);
                throw new InvalidOperationException($"Failed to split PDF file: {ex.Message}", ex);
            }
            catch
            {
                DeleteAll(reservedFiles);
                throw;
            }
        }

        private static string MergeImagesInternal(
            IEnumerable<ImagePdfPageInput> pages,
            string outputDirectory,
            string outputFileName,
            ImagePdfLayoutMode layoutMode,
            CancellationToken cancellationToken)
        {
            if (pages == null)
            {
                throw new ArgumentNullException(nameof(pages));
            }

            List<ImagePdfPageInput> validatedPages = pages
                .Select(p => new ImagePdfPageInput(PathValidationHelper.ValidateInputFile(p.ImagePath), p.RotationDegrees))
                .ToList();

            if (validatedPages.Count == 0)
            {
                throw new ArgumentException("At least one image must be selected to create a PDF.", nameof(pages));
            }

            foreach (ImagePdfPageInput item in validatedPages)
            {
                string ext = Path.GetExtension(item.ImagePath);
                if (!SupportedImageExtensions.Contains(ext))
                {
                    throw new NotSupportedException($"Unsupported image format: '{Path.GetFileName(item.ImagePath)}'.");
                }
            }

            string validatedOutputDir = PathValidationHelper.EnsureOutputDirectory(outputDirectory);
            cancellationToken.ThrowIfCancellationRequested();

            string? reservedOutputPath = null;
            try
            {
                reservedOutputPath = PathValidationHelper.ReserveUniquePdfPath(validatedOutputDir, outputFileName);

                using (var document = new PdfDocument())
                {
                    document.Info.Title = outputFileName;
                    document.Info.Creator = "FileConverter (.NET)";

                    foreach (ImagePdfPageInput pageInput in validatedPages)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        byte[] pngBytes = SkiaImageHelper.NormalizeToPngBytes(pageInput.ImagePath, pageInput.RotationDegrees);

                        PdfPage page = document.AddPage();
                        using (var imageStream = new MemoryStream(pngBytes))
                        using (XImage pdfImage = XImage.FromStream(imageStream))
                        {
                            if (layoutMode == ImagePdfLayoutMode.OriginalSize)
                            {
                                page.Width = XUnit.FromPoint(pdfImage.PointWidth);
                                page.Height = XUnit.FromPoint(pdfImage.PointHeight);

                                using (XGraphics graphics = XGraphics.FromPdfPage(page))
                                {
                                    graphics.DrawImage(pdfImage, 0, 0, page.Width.Point, page.Height.Point);
                                }
                            }
                            else
                            {
                                page.Size = PageSize.A4;
                                page.Orientation = layoutMode == ImagePdfLayoutMode.FitToA4Landscape
                                    ? PageOrientation.Landscape
                                    : PageOrientation.Portrait;

                                const double margin = 24.0;
                                double maxWidth = page.Width.Point - (margin * 2.0);
                                double maxHeight = page.Height.Point - (margin * 2.0);
                                double scale = Math.Min(maxWidth / pdfImage.PointWidth, maxHeight / pdfImage.PointHeight);
                                double drawWidth = pdfImage.PointWidth * scale;
                                double drawHeight = pdfImage.PointHeight * scale;
                                double x = (page.Width.Point - drawWidth) / 2.0;
                                double y = (page.Height.Point - drawHeight) / 2.0;

                                using (XGraphics graphics = XGraphics.FromPdfPage(page))
                                {
                                    graphics.DrawRectangle(XBrushes.White, new XRect(0, 0, page.Width.Point, page.Height.Point));
                                    graphics.DrawImage(pdfImage, x, y, drawWidth, drawHeight);
                                }
                            }
                        }
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    document.Save(reservedOutputPath);
                }

                return reservedOutputPath;
            }
            catch (OperationCanceledException)
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw;
            }
            catch (Exception ex) when (!(ex is FileNotFoundException || ex is NotSupportedException || ex is ArgumentException))
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw new InvalidOperationException($"Failed to combine images into PDF: {ex.Message}", ex);
            }
            catch
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw;
            }
        }

        private static string ExtractPagesInternal(
            string inputPdfPath,
            string pageRangeExpression,
            string outputDirectory,
            CancellationToken cancellationToken)
        {
            string validatedInput = PathValidationHelper.ValidateInputFile(inputPdfPath);
            if (!string.Equals(Path.GetExtension(validatedInput), ".pdf", StringComparison.OrdinalIgnoreCase))
            {
                throw new NotSupportedException("Page extraction is only supported for PDF files.");
            }

            if (string.IsNullOrWhiteSpace(pageRangeExpression))
            {
                throw new ArgumentException("Page range cannot be empty (example: 1-3, 5).", nameof(pageRangeExpression));
            }

            string validatedOutputDir = PathValidationHelper.EnsureOutputDirectory(outputDirectory);
            string baseName = Path.GetFileNameWithoutExtension(validatedInput);
            cancellationToken.ThrowIfCancellationRequested();

            string? reservedOutputPath = null;
            try
            {
                using (PdfDocument inputDocument = PdfReader.Open(validatedInput, PdfDocumentOpenMode.Import))
                {
                    List<int> pageIndices = ParsePageRanges(pageRangeExpression, inputDocument.PageCount);
                    reservedOutputPath = PathValidationHelper.ReserveUniquePdfPath(
                        validatedOutputDir,
                        $"{baseName}_ExtractedPages");

                    using (var outputDocument = new PdfDocument())
                    {
                        outputDocument.Info.Title = baseName;
                        outputDocument.Info.Creator = "FileConverter (.NET)";

                        foreach (int zeroBasedIndex in pageIndices)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            outputDocument.AddPage(inputDocument.Pages[zeroBasedIndex]);
                        }

                        outputDocument.Save(reservedOutputPath);
                    }
                }

                return reservedOutputPath;
            }
            catch (OperationCanceledException)
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw;
            }
            catch (Exception ex) when (!(ex is FileNotFoundException || ex is NotSupportedException || ex is ArgumentException))
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw new InvalidOperationException($"Failed to extract PDF pages: {ex.Message}", ex);
            }
            catch
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw;
            }
        }

        private static string RotateInternal(
            string inputPdfPath,
            int rotationDegrees,
            string outputDirectory,
            CancellationToken cancellationToken)
        {
            string validatedInput = PathValidationHelper.ValidateInputFile(inputPdfPath);
            if (!string.Equals(Path.GetExtension(validatedInput), ".pdf", StringComparison.OrdinalIgnoreCase))
            {
                throw new NotSupportedException("Rotation is only supported for PDF files.");
            }

            int normalizedDegrees = ((rotationDegrees % 360) + 360) % 360;
            if (normalizedDegrees != 90 && normalizedDegrees != 180 && normalizedDegrees != 270)
            {
                throw new ArgumentException("Rotation angle must be 90, 180, or 270 degrees.", nameof(rotationDegrees));
            }

            string validatedOutputDir = PathValidationHelper.EnsureOutputDirectory(outputDirectory);
            string baseName = Path.GetFileNameWithoutExtension(validatedInput);
            cancellationToken.ThrowIfCancellationRequested();

            string? reservedOutputPath = null;
            try
            {
                reservedOutputPath = PathValidationHelper.ReserveUniquePdfPath(
                    validatedOutputDir,
                    $"{baseName}_{normalizedDegrees}Deg");

                using (PdfDocument inputDocument = PdfReader.Open(validatedInput, PdfDocumentOpenMode.Import))
                using (var outputDocument = new PdfDocument())
                {
                    outputDocument.Info.Title = baseName;
                    outputDocument.Info.Creator = "FileConverter (.NET)";

                    for (int i = 0; i < inputDocument.PageCount; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        PdfPage addedPage = outputDocument.AddPage(inputDocument.Pages[i]);
                        addedPage.Rotate = (addedPage.Rotate + normalizedDegrees) % 360;
                    }

                    outputDocument.Save(reservedOutputPath);
                }

                return reservedOutputPath;
            }
            catch (OperationCanceledException)
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw;
            }
            catch (Exception ex) when (!(ex is FileNotFoundException || ex is NotSupportedException || ex is ArgumentException))
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw new InvalidOperationException($"Failed to rotate PDF pages: {ex.Message}", ex);
            }
            catch
            {
                PathValidationHelper.TryDeleteFile(reservedOutputPath);
                throw;
            }
        }

        internal static List<int> ParsePageRanges(string expression, int totalPages)
        {
            var indices = new List<int>();
            string[] tokens = expression.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (string rawToken in tokens)
            {
                string token = rawToken.Trim();
                if (token.Contains('-'))
                {
                    string[] parts = token.Split('-');
                    if (parts.Length != 2 ||
                        !int.TryParse(parts[0].Trim(), out int start) ||
                        !int.TryParse(parts[1].Trim(), out int end))
                    {
                        throw new ArgumentException($"Invalid page range expression: '{token}'. Example: 1-3, 5.");
                    }

                    if (start < 1 || end < start || end > totalPages)
                    {
                        throw new ArgumentException($"Page range ({start}-{end}) is out of bounds. Document has {totalPages} pages.");
                    }

                    for (int page = start; page <= end; page++)
                    {
                        indices.Add(page - 1);
                    }
                }
                else
                {
                    if (!int.TryParse(token, out int page) || page < 1 || page > totalPages)
                    {
                        throw new ArgumentException($"Invalid page number: '{token}'. Document has {totalPages} pages.");
                    }

                    indices.Add(page - 1);
                }
            }

            if (indices.Count == 0)
            {
                throw new ArgumentException("At least one valid page number must be specified.", nameof(expression));
            }

            return indices;
        }

        private static void DeleteAll(IEnumerable<string> filePaths)
        {
            foreach (string filePath in filePaths)
            {
                PathValidationHelper.TryDeleteFile(filePath);
            }
        }
    }
}
