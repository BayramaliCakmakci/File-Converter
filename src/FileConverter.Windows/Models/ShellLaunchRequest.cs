using System.Collections.Generic;
using FileConverter.Core.Models;

namespace FileConverter.Windows.Models
{
    public enum ShellActionKind
    {
        None,
        OpenInApp,
        PhotosToPdf,
        MergePdfs,
        QuickConvert
    }

    public sealed class ShellLaunchRequest
    {
        public ShellActionKind Action { get; }
        public TargetFormat? QuickTargetFormat { get; }
        public IReadOnlyList<string> Files { get; }

        public bool HasFiles => Files.Count > 0;

        public ShellLaunchRequest(
            ShellActionKind action,
            TargetFormat? quickTargetFormat,
            IReadOnlyList<string> files)
        {
            Action = action;
            QuickTargetFormat = quickTargetFormat;
            Files = files;
        }
    }
}
