using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FileConverter.Core.Abstractions;
using FileConverter.Core.Platform;
using PdfSharp.Fonts;

namespace FileConverter.Core.Infrastructure
{
    public sealed class SystemFontResolver : IFontResolver
    {
        private static readonly object SyncLock = new object();
        private static bool _isRegistered;
        private readonly IPlatformServices _platformServices;

        public string DefaultFontName => _platformServices.GetPreferredFontFamilies().FirstOrDefault() ?? "Arial";

        public SystemFontResolver(IPlatformServices platformServices)
        {
            _platformServices = platformServices ?? throw new ArgumentNullException(nameof(platformServices));
        }

        public static void EnsureRegistered(IPlatformServices? platformServices = null)
        {
            if (_isRegistered)
            {
                return;
            }

            lock (SyncLock)
            {
                if (_isRegistered)
                {
                    return;
                }

                IPlatformServices resolvedPlatform = platformServices ?? PlatformServicesFactory.CreateForCurrentOS();
                if (GlobalFontSettings.FontResolver == null ||
                    GlobalFontSettings.FontResolver.GetType() != typeof(SystemFontResolver))
                {
                    GlobalFontSettings.FontResolver = new SystemFontResolver(resolvedPlatform);
                }

                _isRegistered = true;
            }
        }

        public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic)
        {
            string normalized = (familyName ?? DefaultFontName).Trim().ToLowerInvariant();
            string styleSuffix = (bold, italic) switch
            {
                (true, true) => "#bi",
                (true, false) => "#b",
                (false, true) => "#i",
                _ => "#r"
            };

            return new FontResolverInfo(normalized + styleSuffix);
        }

        public byte[]? GetFont(string faceName)
        {
            string[] parts = faceName.Split('#');
            string requestedFamily = parts.Length > 0 ? parts[0] : DefaultFontName.ToLowerInvariant();
            string style = parts.Length > 1 ? parts[1] : "r";

            IReadOnlyList<string> fontDirectories = _platformServices.GetSystemFontDirectories();

            string? fontPath = FindFontInDirectories(fontDirectories, requestedFamily, style);
            if (fontPath == null)
            {
                foreach (string preferredFamily in _platformServices.GetPreferredFontFamilies())
                {
                    fontPath = FindFontInDirectories(fontDirectories, preferredFamily, style);
                    if (fontPath != null)
                    {
                        break;
                    }
                }
            }

            fontPath ??= FindAnyTrueTypeFont(fontDirectories);

            if (string.IsNullOrEmpty(fontPath) || !File.Exists(fontPath))
            {
                throw new FileNotFoundException(
                    $"PDF oluşturma için '{_platformServices.PlatformName}' sisteminde uygun TrueType yazı tipi bulunamadı: '{faceName}'.");
            }

            return File.ReadAllBytes(fontPath);
        }

        private static string? FindFontInDirectories(
            IReadOnlyList<string> directories,
            string family,
            string style)
        {
            IEnumerable<string> candidates = GetCandidateFileNames(family, style);
            foreach (string directory in directories)
            {
                if (!Directory.Exists(directory))
                {
                    continue;
                }

                foreach (string fileName in candidates)
                {
                    string directPath = Path.Combine(directory, fileName);
                    if (File.Exists(directPath))
                    {
                        return directPath;
                    }
                }

                try
                {
                    foreach (string fileName in candidates)
                    {
                        string? nested = Directory.EnumerateFiles(directory, fileName, SearchOption.AllDirectories)
                            .FirstOrDefault();
                        if (!string.IsNullOrEmpty(nested))
                        {
                            return nested;
                        }
                    }
                }
                catch (UnauthorizedAccessException)
                {
                }
                catch (IOException)
                {
                }
            }

            return null;
        }

        private static IEnumerable<string> GetCandidateFileNames(string family, string style)
        {
            if (family.Contains("segoe"))
            {
                return style switch
                {
                    "bi" => new[] { "segoeuiz.ttf", "segoeuib.ttf", "segoeui.ttf" },
                    "b" => new[] { "segoeuib.ttf", "segoeui.ttf" },
                    "i" => new[] { "segoeuii.ttf", "segoeui.ttf" },
                    _ => new[] { "segoeui.ttf" }
                };
            }

            if (family.Contains("arial"))
            {
                return style switch
                {
                    "bi" => new[] { "arialbi.ttf", "Arial Bold Italic.ttf", "arialbd.ttf", "arial.ttf", "Arial.ttf" },
                    "b" => new[] { "arialbd.ttf", "Arial Bold.ttf", "arial.ttf", "Arial.ttf" },
                    "i" => new[] { "ariali.ttf", "Arial Italic.ttf", "arial.ttf", "Arial.ttf" },
                    _ => new[] { "arial.ttf", "Arial.ttf" }
                };
            }

            if (family.Contains("calibri"))
            {
                return style switch
                {
                    "bi" => new[] { "calibriz.ttf", "calibrib.ttf", "calibri.ttf" },
                    "b" => new[] { "calibrib.ttf", "calibri.ttf" },
                    "i" => new[] { "calibrii.ttf", "calibri.ttf" },
                    _ => new[] { "calibri.ttf" }
                };
            }

            if (family.Contains("dejavu"))
            {
                return style switch
                {
                    "bi" => new[] { "DejaVuSans-BoldOblique.ttf", "DejaVuSans-Bold.ttf", "DejaVuSans.ttf" },
                    "b" => new[] { "DejaVuSans-Bold.ttf", "DejaVuSans.ttf" },
                    "i" => new[] { "DejaVuSans-Oblique.ttf", "DejaVuSans.ttf" },
                    _ => new[] { "DejaVuSans.ttf" }
                };
            }

            if (family.Contains("liberation"))
            {
                return style switch
                {
                    "bi" => new[] { "LiberationSans-BoldItalic.ttf", "LiberationSans-Bold.ttf", "LiberationSans-Regular.ttf" },
                    "b" => new[] { "LiberationSans-Bold.ttf", "LiberationSans-Regular.ttf" },
                    "i" => new[] { "LiberationSans-Italic.ttf", "LiberationSans-Regular.ttf" },
                    _ => new[] { "LiberationSans-Regular.ttf" }
                };
            }

            if (family.Contains("ubuntu"))
            {
                return style switch
                {
                    "bi" => new[] { "Ubuntu-BI.ttf", "Ubuntu-B.ttf", "Ubuntu-R.ttf" },
                    "b" => new[] { "Ubuntu-B.ttf", "Ubuntu-R.ttf" },
                    "i" => new[] { "Ubuntu-I.ttf", "Ubuntu-R.ttf" },
                    _ => new[] { "Ubuntu-R.ttf" }
                };
            }

            if (family.Contains("noto"))
            {
                return style switch
                {
                    "bi" => new[] { "NotoSans-BoldItalic.ttf", "NotoSans-Bold.ttf", "NotoSans-Regular.ttf" },
                    "b" => new[] { "NotoSans-Bold.ttf", "NotoSans-Regular.ttf" },
                    "i" => new[] { "NotoSans-Italic.ttf", "NotoSans-Regular.ttf" },
                    _ => new[] { "NotoSans-Regular.ttf" }
                };
            }

            return new[] { "segoeui.ttf", "arial.ttf", "Arial.ttf", "DejaVuSans.ttf", "LiberationSans-Regular.ttf" };
        }

        private static string? FindAnyTrueTypeFont(IReadOnlyList<string> directories)
        {
            foreach (string directory in directories)
            {
                if (!Directory.Exists(directory))
                {
                    continue;
                }

                try
                {
                    string? ttf = Directory.EnumerateFiles(directory, "*.ttf", SearchOption.AllDirectories)
                        .FirstOrDefault();
                    if (!string.IsNullOrEmpty(ttf))
                    {
                        return ttf;
                    }
                }
                catch (UnauthorizedAccessException)
                {
                }
                catch (IOException)
                {
                }
            }

            return null;
        }
    }
}
