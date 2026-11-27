using System;
using System.Collections.Generic;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Converters;
using FileConverter.Core.Infrastructure;
using FileConverter.Core.Platform;

namespace FileConverter.Core.Services
{
    public sealed class DocumentConversionServiceBuilder
    {
        private readonly List<IDocumentConverter> _customConverters = new List<IDocumentConverter>();
        private IPlatformServices? _platformServices;
        private IConversionLogger? _logger;
        private bool _includeDefaultConverters;
        private bool _useDefaultFileLogger;

        public DocumentConversionServiceBuilder WithPlatformServices(IPlatformServices platformServices)
        {
            _platformServices = platformServices ?? throw new ArgumentNullException(nameof(platformServices));
            return this;
        }

        public DocumentConversionServiceBuilder WithDefaultConverters()
        {
            _includeDefaultConverters = true;
            return this;
        }

        public DocumentConversionServiceBuilder WithLogger(IConversionLogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _useDefaultFileLogger = false;
            return this;
        }

        public DocumentConversionServiceBuilder WithDefaultFileLogging()
        {
            _useDefaultFileLogger = true;
            return this;
        }

        public DocumentConversionServiceBuilder AddConverter(IDocumentConverter converter)
        {
            if (converter == null)
            {
                throw new ArgumentNullException(nameof(converter));
            }

            _customConverters.Add(converter);
            return this;
        }

        public IDocumentConversionService Build()
        {
            IPlatformServices platform = _platformServices ?? PlatformServicesFactory.CreateForCurrentOS();
            IConversionLogger? resolvedLogger = _logger ?? (_useDefaultFileLogger ? new FileConversionLogger(platform) : null);

            var registry = new DocumentConverterRegistry();

            if (_includeDefaultConverters)
            {
                RegisterConverter(registry, new DocxToPdfConverter(platform), resolvedLogger);
                RegisterConverter(registry, new PptxToPdfConverter(platform), resolvedLogger);
                RegisterConverter(registry, new ImageToPdfConverter(), resolvedLogger);
                RegisterConverter(registry, new TextToPdfConverter(platform), resolvedLogger);
                RegisterConverter(registry, new ImageFormatConverter(), resolvedLogger);
                RegisterConverter(registry, new PdfToTextConverter(), resolvedLogger);
            }

            foreach (IDocumentConverter customConverter in _customConverters)
            {
                RegisterConverter(registry, customConverter, resolvedLogger);
            }

            return new DocumentConversionService(registry);
        }

        private static void RegisterConverter(
            DocumentConverterRegistry registry,
            IDocumentConverter converter,
            IConversionLogger? logger)
        {
            IDocumentConverter finalConverter = logger != null
                ? new LoggingDocumentConverter(converter, logger)
                : converter;
            registry.Register(finalConverter);
        }
    }
}
