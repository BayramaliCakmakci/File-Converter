using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Models;

namespace FileConverter.Core.Services
{
    public sealed class DocumentConverterRegistry : IDocumentConverterFactory
    {
        private readonly List<IDocumentConverter> _converters;

        public DocumentConverterRegistry()
        {
            _converters = new List<IDocumentConverter>();
        }

        public DocumentConverterRegistry(IEnumerable<IDocumentConverter> converters)
        {
            if (converters == null)
            {
                throw new ArgumentNullException(nameof(converters));
            }

            _converters = converters.ToList();
        }

        public void Register(IDocumentConverter converter)
        {
            if (converter == null)
            {
                throw new ArgumentNullException(nameof(converter));
            }

            _converters.Add(converter);
        }

        public IReadOnlyCollection<string> GetSupportedInputExtensions(TargetFormat targetFormat)
        {
            return new HashSet<string>(
                _converters
                    .Where(c => c.SupportedTargetFormats.Contains(targetFormat))
                    .SelectMany(c => c.SupportedInputExtensions),
                StringComparer.OrdinalIgnoreCase);
        }

        public bool TryResolve(string inputPath, TargetFormat targetFormat, out IDocumentConverter? converter)
        {
            converter = null;
            if (string.IsNullOrWhiteSpace(inputPath))
            {
                return false;
            }

            converter = _converters.FirstOrDefault(c => c.CanConvert(inputPath, targetFormat));
            return converter != null;
        }

        public IDocumentConverter Resolve(string inputPath, TargetFormat targetFormat)
        {
            if (string.IsNullOrWhiteSpace(inputPath))
            {
                throw new ArgumentException("Input file path cannot be empty.", nameof(inputPath));
            }

            string extension = Path.GetExtension(inputPath).ToLowerInvariant();
            if (extension == ".doc" || extension == ".ppt")
            {
                throw new NotSupportedException(
                    $"Legacy binary Office format ({extension.ToUpperInvariant()}) is not supported without an external engine. " +
                    "Please save the file as .docx or .pptx and try again.");
            }

            if (TryResolve(inputPath, targetFormat, out IDocumentConverter? converter) && converter != null)
            {
                return converter;
            }

            IReadOnlyCollection<string> supported = GetSupportedInputExtensions(targetFormat);
            string supportedList = string.Join(", ", supported.OrderBy(ext => ext));
            throw new NotSupportedException(
                $"Conversion '{extension}' -> '{targetFormat}' is not supported. Supported extensions for this target: {supportedList}");
        }
    }
}
