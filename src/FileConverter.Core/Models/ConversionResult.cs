using System;

namespace FileConverter.Core.Models
{
    public sealed class ConversionResult
    {
        public string InputPath { get; }
        public string OutputPath { get; }
        public TargetFormat TargetFormat { get; }
        public string ConverterName { get; }
        public TimeSpan Elapsed { get; }

        public ConversionResult(
            string inputPath,
            string outputPath,
            TargetFormat targetFormat,
            string converterName,
            TimeSpan elapsed)
        {
            InputPath = inputPath;
            OutputPath = outputPath;
            TargetFormat = targetFormat;
            ConverterName = converterName;
            Elapsed = elapsed;
        }
    }
}
