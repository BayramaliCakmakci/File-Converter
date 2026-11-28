using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace FileConverter.ShellExtension
{
    internal enum CommandKind
    {
        Root = 0,
        CombinePhotosToPdf = 1,
        ConvertToPdf = 2,
        ImageToPng = 3,
        ImageToJpg = 4,
        ImageToWebp = 5,
        PdfToDocx = 6,
        PdfToPptx = 7,
        PdfToMd = 8,
        PdfToTxt = 9,
        MergePdfs = 10,
        OpenInApp = 11
    }

    internal static class ShellMenuCommands
    {
        public const uint EcsEnabled = 0x0;
        public const uint EcsHidden = 0x2;

        public const uint EcfDefault = 0x0;
        public const uint EcfHasSubCommands = 0x1;
        public const uint EcfSeparatorBefore = 0x20;

        public static readonly CommandKind[] SubCommands =
        {
            CommandKind.CombinePhotosToPdf,
            CommandKind.ConvertToPdf,
            CommandKind.ImageToPng,
            CommandKind.ImageToJpg,
            CommandKind.ImageToWebp,
            CommandKind.PdfToDocx,
            CommandKind.PdfToPptx,
            CommandKind.PdfToMd,
            CommandKind.PdfToTxt,
            CommandKind.MergePdfs,
            CommandKind.OpenInApp
        };

        public static string GetTitle(CommandKind kind)
        {
            return kind switch
            {
                CommandKind.Root => "FileConverter",
                CommandKind.CombinePhotosToPdf => "Combine Photos to Single PDF…",
                CommandKind.ConvertToPdf => "Convert to PDF",
                CommandKind.ImageToPng => "Convert Image → PNG",
                CommandKind.ImageToJpg => "Convert Image → JPG",
                CommandKind.ImageToWebp => "Convert Image → WEBP",
                CommandKind.PdfToDocx => "Convert PDF → Word (DOCX)",
                CommandKind.PdfToPptx => "Convert PDF → PowerPoint (PPTX)",
                CommandKind.PdfToMd => "Convert PDF → Markdown (MD)",
                CommandKind.PdfToTxt => "Convert PDF → Text (TXT)",
                CommandKind.MergePdfs => "Merge Selected PDFs…",
                CommandKind.OpenInApp => "Open in FileConverter",
                _ => "FileConverter"
            };
        }

        public static uint GetFlags(CommandKind kind)
        {
            return kind switch
            {
                CommandKind.Root => EcfHasSubCommands,
                CommandKind.OpenInApp => EcfSeparatorBefore,
                _ => EcfDefault
            };
        }

        public static Guid GetCanonicalGuid(CommandKind kind)
        {
            return new Guid(
                0x8F4E7C92U,
                0x3B6A,
                0x4D51,
                0x9E,
                0x2C,
                0x7A,
                0x1B,
                0x5F,
                0x8D,
                0x4C,
                (byte)(0x30 + (int)kind));
        }

        public static uint GetState(CommandKind kind, SelectionSummary summary)
        {
            if (summary.TotalCount <= 0 || !summary.AnySupported)
            {
                return EcsHidden;
            }

            return kind switch
            {
                CommandKind.Root => EcsEnabled,
                CommandKind.CombinePhotosToPdf => summary.AllImages ? EcsEnabled : EcsHidden,
                CommandKind.ConvertToPdf => summary.AllConvertibleToPdf ? EcsEnabled : EcsHidden,
                CommandKind.ImageToPng => summary.AllImages ? EcsEnabled : EcsHidden,
                CommandKind.ImageToJpg => summary.AllImages ? EcsEnabled : EcsHidden,
                CommandKind.ImageToWebp => summary.AllImages ? EcsEnabled : EcsHidden,
                CommandKind.PdfToDocx => summary.AllPdfs ? EcsEnabled : EcsHidden,
                CommandKind.PdfToPptx => summary.AllPdfs ? EcsEnabled : EcsHidden,
                CommandKind.PdfToMd => summary.AllPdfs ? EcsEnabled : EcsHidden,
                CommandKind.PdfToTxt => summary.AllPdfs ? EcsEnabled : EcsHidden,
                CommandKind.MergePdfs => summary.AllPdfs && summary.TotalCount >= 2 ? EcsEnabled : EcsHidden,
                CommandKind.OpenInApp => EcsEnabled,
                _ => EcsHidden
            };
        }

        public static void LaunchAction(CommandKind kind, IReadOnlyList<string> selectedPaths, string moduleDirectory)
        {
            if (selectedPaths.Count == 0 || string.IsNullOrWhiteSpace(moduleDirectory))
            {
                return;
            }

            string exePath = Path.Combine(moduleDirectory, "FileConverter.Windows.exe");
            if (!File.Exists(exePath))
            {
                return;
            }

            string selectionFile = Path.Combine(
                Path.GetTempPath(),
                $"fileconverter_sel_{Guid.NewGuid():N}.txt");

            File.WriteAllLines(selectionFile, selectedPaths, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = moduleDirectory,
                UseShellExecute = false
            };

            switch (kind)
            {
                case CommandKind.CombinePhotosToPdf:
                    startInfo.ArgumentList.Add("--shell-action");
                    startInfo.ArgumentList.Add("photos-to-pdf");
                    break;
                case CommandKind.MergePdfs:
                    startInfo.ArgumentList.Add("--shell-action");
                    startInfo.ArgumentList.Add("merge-pdfs");
                    break;
                case CommandKind.ConvertToPdf:
                    AddQuickConvertArgs(startInfo, "pdf");
                    break;
                case CommandKind.ImageToPng:
                    AddQuickConvertArgs(startInfo, "png");
                    break;
                case CommandKind.ImageToJpg:
                    AddQuickConvertArgs(startInfo, "jpg");
                    break;
                case CommandKind.ImageToWebp:
                    AddQuickConvertArgs(startInfo, "webp");
                    break;
                case CommandKind.PdfToDocx:
                    AddQuickConvertArgs(startInfo, "docx");
                    break;
                case CommandKind.PdfToPptx:
                    AddQuickConvertArgs(startInfo, "pptx");
                    break;
                case CommandKind.PdfToMd:
                    AddQuickConvertArgs(startInfo, "md");
                    break;
                case CommandKind.PdfToTxt:
                    AddQuickConvertArgs(startInfo, "txt");
                    break;
                default:
                    startInfo.ArgumentList.Add("--shell-action");
                    startInfo.ArgumentList.Add("open");
                    break;
            }

            startInfo.ArgumentList.Add("--selection-file");
            startInfo.ArgumentList.Add(selectionFile);

            Process.Start(startInfo);
        }

        private static void AddQuickConvertArgs(ProcessStartInfo startInfo, string targetFormat)
        {
            startInfo.ArgumentList.Add("--shell-action");
            startInfo.ArgumentList.Add("quick-convert");
            startInfo.ArgumentList.Add("--to");
            startInfo.ArgumentList.Add(targetFormat);
        }
    }
}
