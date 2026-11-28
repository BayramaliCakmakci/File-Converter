using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FileConverter.Core.Models;
using FileConverter.Windows.Models;

namespace FileConverter.Windows.Services
{
    public static class ShellLaunchParser
    {
        public static ShellLaunchRequest Parse(string[]? args)
        {
            if (args == null || args.Length == 0)
            {
                return new ShellLaunchRequest(ShellActionKind.None, null, Array.Empty<string>());
            }

            string? rawAction = null;
            string? rawTo = null;
            string? selectionFile = null;
            var files = new List<string>();

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (arg.Equals("--shell-action", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    rawAction = args[++i];
                }
                else if (arg.Equals("--to", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    rawTo = args[++i];
                }
                else if (arg.Equals("--selection-file", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    selectionFile = args[++i];
                }
                else if (!arg.StartsWith("-", StringComparison.Ordinal))
                {
                    files.Add(arg);
                }
            }

            if (!string.IsNullOrWhiteSpace(selectionFile) && File.Exists(selectionFile))
            {
                try
                {
                    foreach (string line in File.ReadAllLines(selectionFile))
                    {
                        if (!string.IsNullOrWhiteSpace(line))
                        {
                            files.Add(line.Trim());
                        }
                    }
                }
                finally
                {
                    try
                    {
                        File.Delete(selectionFile);
                    }
                    catch (IOException)
                    {
                    }
                }
            }

            List<string> existingFiles = files
                .Where(File.Exists)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            ShellActionKind action = ParseAction(rawAction, existingFiles.Count > 0);
            TargetFormat? targetFormat = TryParseTarget(rawTo);

            return new ShellLaunchRequest(action, targetFormat, existingFiles);
        }

        private static ShellActionKind ParseAction(string? rawAction, bool hasFiles)
        {
            if (string.IsNullOrWhiteSpace(rawAction))
            {
                return hasFiles ? ShellActionKind.OpenInApp : ShellActionKind.None;
            }

            return rawAction.Trim().ToLowerInvariant() switch
            {
                "photos-to-pdf" => ShellActionKind.PhotosToPdf,
                "merge-pdfs" => ShellActionKind.MergePdfs,
                "quick-convert" => ShellActionKind.QuickConvert,
                _ => ShellActionKind.OpenInApp
            };
        }

        private static TargetFormat? TryParseTarget(string? rawTo)
        {
            if (string.IsNullOrWhiteSpace(rawTo))
            {
                return null;
            }

            return rawTo.Trim().ToLowerInvariant() switch
            {
                "pdf" => TargetFormat.Pdf,
                "png" => TargetFormat.Png,
                "jpg" or "jpeg" => TargetFormat.Jpg,
                "webp" => TargetFormat.Webp,
                "docx" => TargetFormat.Docx,
                "pptx" => TargetFormat.Pptx,
                "md" or "markdown" => TargetFormat.Md,
                "txt" => TargetFormat.Txt,
                _ => null
            };
        }
    }
}
