using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Models;

namespace FileConverter.Cli
{
    public sealed class CliApplication
    {
        private readonly IDocumentConversionService _conversionService;
        private readonly IPdfOperationsService _pdfOperationsService;
        private readonly IPlatformServices _platformServices;

        public CliApplication(
            IDocumentConversionService conversionService,
            IPdfOperationsService pdfOperationsService,
            IPlatformServices platformServices)
        {
            _conversionService = conversionService ?? throw new ArgumentNullException(nameof(conversionService));
            _pdfOperationsService = pdfOperationsService ?? throw new ArgumentNullException(nameof(pdfOperationsService));
            _platformServices = platformServices ?? throw new ArgumentNullException(nameof(platformServices));
        }

        public async Task<int> RunAsync(string[] args)
        {
            if (args == null || args.Length == 0 || IsHelpFlag(args[0]))
            {
                PrintHelp();
                return 0;
            }

            string command = args[0].Trim().ToLowerInvariant();
            string[] rest = args.Skip(1).ToArray();

            try
            {
                switch (command)
                {
                    case "convert":
                        return await HandleConvertAsync(rest).ConfigureAwait(false);
                    case "merge":
                        return await HandleMergeAsync(rest).ConfigureAwait(false);
                    case "split":
                        return await HandleSplitAsync(rest).ConfigureAwait(false);
                    case "extract":
                        return await HandleExtractAsync(rest).ConfigureAwait(false);
                    case "rotate":
                        return await HandleRotateAsync(rest).ConfigureAwait(false);
                    case "images-to-pdf":
                        return await HandleImagesToPdfAsync(rest).ConfigureAwait(false);
                    case "formats":
                        PrintFormats();
                        return 0;
                    default:
                        Console.Error.WriteLine($"Bilinmeyen komut: '{command}'. Yardım için 'fileconverter --help' çalıştırın.");
                        return 1;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Hata: " + ex.Message);
                return 1;
            }
        }

        private async Task<int> HandleConvertAsync(string[] args)
        {
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args);
            if (inputs.Count == 0)
            {
                Console.Error.WriteLine("Kullanım: fileconverter convert <dosya1> [dosya2 ...] [--to pdf|txt|docx|png|jpg|webp] [--out <klasör>]");
                return 1;
            }

            TargetFormat target = ParseTargetFormat(GetOption(options, "--to") ?? "pdf");
            string outputDir = GetOption(options, "--out") ?? _platformServices.GetDefaultOutputDirectory();

            foreach (string input in inputs)
            {
                var request = new ConversionRequest(input, outputDir, target);
                ConversionResult result = await _conversionService.ConvertAsync(request).ConfigureAwait(false);
                Console.WriteLine($"[OK] {Path.GetFileName(result.InputPath)} -> {result.OutputPath} ({result.Elapsed.TotalMilliseconds:0} ms)");
            }

            return 0;
        }

        private async Task<int> HandleMergeAsync(string[] args)
        {
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args);
            if (inputs.Count < 2)
            {
                Console.Error.WriteLine("Kullanım: fileconverter merge <pdf1> <pdf2> [...] [--out <klasör>] [--name <dosyaAdi>]");
                return 1;
            }

            string outputDir = GetOption(options, "--out") ?? _platformServices.GetDefaultOutputDirectory();
            string name = GetOption(options, "--name") ?? "BirlestirilmisBelge";
            string merged = await _pdfOperationsService.MergePdfsAsync(inputs, outputDir, name).ConfigureAwait(false);
            Console.WriteLine($"[OK] Birleştirildi: {merged}");
            return 0;
        }

        private async Task<int> HandleSplitAsync(string[] args)
        {
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args);
            if (inputs.Count != 1)
            {
                Console.Error.WriteLine("Kullanım: fileconverter split <dosya.pdf> [--out <klasör>]");
                return 1;
            }

            string outputDir = GetOption(options, "--out") ?? _platformServices.GetDefaultOutputDirectory();
            IReadOnlyList<string> pages = await _pdfOperationsService.SplitPdfAsync(inputs[0], outputDir).ConfigureAwait(false);
            Console.WriteLine($"[OK] {pages.Count} sayfa oluşturuldu -> {outputDir}");
            return 0;
        }

        private async Task<int> HandleExtractAsync(string[] args)
        {
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args);
            string? pageRange = GetOption(options, "--pages");
            if (inputs.Count != 1 || string.IsNullOrWhiteSpace(pageRange))
            {
                Console.Error.WriteLine("Kullanım: fileconverter extract <dosya.pdf> --pages \"1-3,5\" [--out <klasör>]");
                return 1;
            }

            string outputDir = GetOption(options, "--out") ?? _platformServices.GetDefaultOutputDirectory();
            string output = await _pdfOperationsService.ExtractPagesAsync(inputs[0], pageRange, outputDir).ConfigureAwait(false);
            Console.WriteLine($"[OK] Seçili sayfalar çıkarıldı: {output}");
            return 0;
        }

        private async Task<int> HandleRotateAsync(string[] args)
        {
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args);
            string? degreesStr = GetOption(options, "--degrees");
            if (inputs.Count != 1 || !int.TryParse(degreesStr, out int degrees))
            {
                Console.Error.WriteLine("Kullanım: fileconverter rotate <dosya.pdf> --degrees 90|180|270 [--out <klasör>]");
                return 1;
            }

            string outputDir = GetOption(options, "--out") ?? _platformServices.GetDefaultOutputDirectory();
            string output = await _pdfOperationsService.RotatePdfPagesAsync(inputs[0], degrees, outputDir).ConfigureAwait(false);
            Console.WriteLine($"[OK] {degrees} derece döndürüldü: {output}");
            return 0;
        }

        private async Task<int> HandleImagesToPdfAsync(string[] args)
        {
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args);
            if (inputs.Count == 0)
            {
                Console.Error.WriteLine("Kullanım: fileconverter images-to-pdf <img1> [img2 ...] [--out <klasör>] [--name <dosyaAdi>]");
                return 1;
            }

            string outputDir = GetOption(options, "--out") ?? _platformServices.GetDefaultOutputDirectory();
            string name = GetOption(options, "--name") ?? "GorselBelgesi";
            string output = await _pdfOperationsService.MergeImagesToPdfAsync(inputs, outputDir, name).ConfigureAwait(false);
            Console.WriteLine($"[OK] {inputs.Count} görsel tek PDF'de birleştirildi: {output}");
            return 0;
        }

        private void PrintFormats()
        {
            Console.WriteLine($"Platform: {_platformServices.PlatformName}");
            Console.WriteLine($"Varsayılan çıktı klasörü: {_platformServices.GetDefaultOutputDirectory()}");
            Console.WriteLine($"Log klasörü: {_platformServices.GetLogDirectory()}");
            Console.WriteLine("PDF'ye dönüştürülebilen girdiler: " + string.Join(", ", _conversionService.SupportedExtensions.OrderBy(e => e)));
            Console.WriteLine("Görsel hedefleri: png, jpg, webp");
            Console.WriteLine("PDF metin/belge hedefleri: txt, docx");
        }

        private static void PrintHelp()
        {
            Console.WriteLine("FileConverter CLI (.NET 10 — Windows / Ubuntu / macOS)");
            Console.WriteLine();
            Console.WriteLine("Komutlar:");
            Console.WriteLine("  convert <dosya...> [--to pdf|txt|docx|png|jpg|webp] [--out <klasör>]");
            Console.WriteLine("  merge <pdf1> <pdf2...> [--out <klasör>] [--name <ad>]");
            Console.WriteLine("  split <dosya.pdf> [--out <klasör>]");
            Console.WriteLine("  extract <dosya.pdf> --pages \"1-3,5\" [--out <klasör>]");
            Console.WriteLine("  rotate <dosya.pdf> --degrees 90|180|270 [--out <klasör>]");
            Console.WriteLine("  images-to-pdf <img1> [img2...] [--out <klasör>] [--name <ad>]");
            Console.WriteLine("  formats");
        }

        private static (List<string> Positionals, Dictionary<string, string> Options) ParseArguments(string[] args)
        {
            var positionals = new List<string>();
            var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < args.Length; i++)
            {
                string current = args[i];
                if (current.StartsWith("--", StringComparison.Ordinal) && i + 1 < args.Length)
                {
                    options[current] = args[++i];
                }
                else
                {
                    positionals.Add(current);
                }
            }

            return (positionals, options);
        }

        private static string? GetOption(Dictionary<string, string> options, string key)
        {
            return options.TryGetValue(key, out string? value) ? value : null;
        }

        private static TargetFormat ParseTargetFormat(string raw)
        {
            return raw.Trim().ToLowerInvariant() switch
            {
                "pdf" => TargetFormat.Pdf,
                "png" => TargetFormat.Png,
                "jpg" or "jpeg" => TargetFormat.Jpg,
                "webp" => TargetFormat.Webp,
                "txt" => TargetFormat.Txt,
                "docx" => TargetFormat.Docx,
                _ => throw new ArgumentException($"Desteklenmeyen hedef biçim: '{raw}'.")
            };
        }

        private static bool IsHelpFlag(string arg)
        {
            return arg.Equals("-h", StringComparison.OrdinalIgnoreCase)
                   || arg.Equals("--help", StringComparison.OrdinalIgnoreCase)
                   || arg.Equals("help", StringComparison.OrdinalIgnoreCase);
        }
    }
}
