using System;

namespace FileConverter.Core.Models
{
    public sealed class ConversionRequest
    {
        public string InputPath { get; }
        public string OutputDirectory { get; }
        public TargetFormat TargetFormat { get; }
        public string? OutputBaseName { get; }

        public ConversionRequest(
            string inputPath,
            string outputDirectory,
            TargetFormat targetFormat = TargetFormat.Pdf,
            string? outputBaseName = null)
        {
            if (string.IsNullOrWhiteSpace(inputPath))
            {
                throw new ArgumentException("Input file path cannot be empty.", nameof(inputPath));
            }

            if (string.IsNullOrWhiteSpace(outputDirectory))
            {
                throw new ArgumentException("Output directory cannot be empty.", nameof(outputDirectory));
            }

            InputPath = inputPath;
            OutputDirectory = outputDirectory;
            TargetFormat = targetFormat;
            OutputBaseName = outputBaseName;
        }
    }
}
