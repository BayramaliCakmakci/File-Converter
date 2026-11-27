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
                        if (rest.Length > 0)
                        {
                            throw new ArgumentException($"Unexpected argument(s) for 'formats': {string.Join(" ", rest)}");
                        }
                        PrintFormats();
                        return 0;
                    default:
                        Console.Error.WriteLine($"Unknown command: '{command}'. Run 'fileconverter --help' for usage.");
                        return 1;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Error: " + ex.Message);
                return 1;
            }
        }

        private async Task<int> HandleConvertAsync(string[] args)
        {
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args, "--to", "--out");
            if (inputs.Count == 0)
            {
                Console.Error.WriteLine("Usage: fileconverter convert <file1> [file2 ...] [--to pdf|docx|pptx|md|txt|png|jpg|webp] [--out <directory>]");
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
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args, "--out", "--name");
            if (inputs.Count < 2)
            {
                Console.Error.WriteLine("Usage: fileconverter merge <file1.pdf> <file2.pdf> [...] [--out <directory>] [--name <fileName>]");
                return 1;
            }

            string outputDir = GetOption(options, "--out") ?? _platformServices.GetDefaultOutputDirectory();
            string name = GetOption(options, "--name") ?? "MergedDocument";
            string merged = await _pdfOperationsService.MergePdfsAsync(inputs, outputDir, name).ConfigureAwait(false);
            Console.WriteLine($"[OK] Merged: {merged}");
            return 0;
        }

        private async Task<int> HandleSplitAsync(string[] args)
        {
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args, "--out");
            if (inputs.Count != 1)
            {
                Console.Error.WriteLine("Usage: fileconverter split <file.pdf> [--out <directory>]");
                return 1;
            }

            string outputDir = GetOption(options, "--out") ?? _platformServices.GetDefaultOutputDirectory();
            IReadOnlyList<string> pages = await _pdfOperationsService.SplitPdfAsync(inputs[0], outputDir).ConfigureAwait(false);
            Console.WriteLine($"[OK] Split into {pages.Count} pages -> {outputDir}");
            return 0;
        }

        private async Task<int> HandleExtractAsync(string[] args)
        {
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args, "--pages", "--out");
            string? pageRange = GetOption(options, "--pages");
            if (inputs.Count != 1 || string.IsNullOrWhiteSpace(pageRange))
            {
                Console.Error.WriteLine("Usage: fileconverter extract <file.pdf> --pages \"1-3,5\" [--out <directory>]");
                return 1;
            }

            string outputDir = GetOption(options, "--out") ?? _platformServices.GetDefaultOutputDirectory();
            string output = await _pdfOperationsService.ExtractPagesAsync(inputs[0], pageRange, outputDir).ConfigureAwait(false);
            Console.WriteLine($"[OK] Extracted pages: {output}");
            return 0;
        }

        private async Task<int> HandleRotateAsync(string[] args)
        {
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args, "--degrees", "--out");
            string? degreesStr = GetOption(options, "--degrees");
            if (inputs.Count != 1 || !int.TryParse(degreesStr, out int degrees))
            {
                Console.Error.WriteLine("Usage: fileconverter rotate <file.pdf> --degrees 90|180|270 [--out <directory>]");
                return 1;
            }

            string outputDir = GetOption(options, "--out") ?? _platformServices.GetDefaultOutputDirectory();
            string output = await _pdfOperationsService.RotatePdfPagesAsync(inputs[0], degrees, outputDir).ConfigureAwait(false);
            Console.WriteLine($"[OK] Rotated {degrees} degrees: {output}");
            return 0;
        }

        private async Task<int> HandleImagesToPdfAsync(string[] args)
        {
            (List<string> inputs, Dictionary<string, string> options) = ParseArguments(args, "--out", "--name");
            if (inputs.Count == 0)
            {
                Console.Error.WriteLine("Usage: fileconverter images-to-pdf <img1> [img2 ...] [--out <directory>] [--name <fileName>]");
                return 1;
            }

            string outputDir = GetOption(options, "--out") ?? _platformServices.GetDefaultOutputDirectory();
            string name = GetOption(options, "--name") ?? "ImageDocument";
            string output = await _pdfOperationsService.MergeImagesToPdfAsync(inputs, outputDir, name).ConfigureAwait(false);
            Console.WriteLine($"[OK] Combined {inputs.Count} image(s) into PDF: {output}");
            return 0;
        }

        private void PrintFormats()
        {
            Console.WriteLine($"Platform: {_platformServices.PlatformName}");
            Console.WriteLine($"Default output directory: {_platformServices.GetDefaultOutputDirectory()}");
            Console.WriteLine($"Log directory: {_platformServices.GetLogDirectory()}");
            Console.WriteLine("Supported PDF inputs: " + string.Join(", ", _conversionService.SupportedExtensions.OrderBy(e => e)));
            Console.WriteLine("Image converter inputs: .bmp, .gif, .jpeg, .jpg, .png, .webp");
            Console.WriteLine("Image converter outputs: png, jpg, webp");
            Console.WriteLine("PDF to document outputs: docx, pptx, md, txt");
        }

        private static void PrintHelp()
        {
            Console.WriteLine("FileConverter CLI (.NET 10 — Windows / Linux / macOS)");
            Console.WriteLine();
            Console.WriteLine("Commands:");
            Console.WriteLine("  convert <files...> [--to pdf|docx|pptx|md|txt|png|jpg|webp] [--out <directory>]");
            Console.WriteLine("  merge <pdf1> <pdf2...> [--out <directory>] [--name <fileName>]");
            Console.WriteLine("  split <file.pdf> [--out <directory>]");
            Console.WriteLine("  extract <file.pdf> --pages \"1-3,5\" [--out <directory>]");
            Console.WriteLine("  rotate <file.pdf> --degrees 90|180|270 [--out <directory>]");
            Console.WriteLine("  images-to-pdf <img1> [img2...] [--out <directory>] [--name <fileName>]");
            Console.WriteLine("  formats");
        }

        private static (List<string> Positionals, Dictionary<string, string> Options) ParseArguments(
            string[] args,
            params string[] allowedOptions)
        {
            var allowedSet = new HashSet<string>(allowedOptions, StringComparer.OrdinalIgnoreCase);
            var positionals = new List<string>();
            var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < args.Length; i++)
            {
                string current = args[i];
                if (current.StartsWith("-", StringComparison.Ordinal))
                {
                    if (!allowedSet.Contains(current))
                    {
                        string expected = allowedOptions.Length > 0
                            ? $" Allowed options: {string.Join(", ", allowedOptions)}"
                            : string.Empty;
                        throw new ArgumentException($"Unknown option: '{current}'.{expected}");
                    }

                    if (i + 1 >= args.Length || args[i + 1].StartsWith("-", StringComparison.Ordinal))
                    {
                        throw new ArgumentException($"Option '{current}' requires a value.");
                    }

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
                "md" or "markdown" => TargetFormat.Md,
                "docx" => TargetFormat.Docx,
                "pptx" => TargetFormat.Pptx,
                _ => throw new ArgumentException($"Unsupported target format: '{raw}'.")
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
