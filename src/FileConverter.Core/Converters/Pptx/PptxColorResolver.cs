using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Drawing;
using DocumentFormat.OpenXml.Packaging;
using PdfSharp.Drawing;

namespace FileConverter.Core.Converters.Pptx
{
    internal sealed class PptxColorResolver
    {
        private readonly Dictionary<string, XColor> _themeColors;

        public PptxColorResolver(ThemePart? themePart)
        {
            _themeColors = new Dictionary<string, XColor>(StringComparer.OrdinalIgnoreCase)
            {
                ["dk1"] = XColors.Black,
                ["tx1"] = XColors.Black,
                ["lt1"] = XColors.White,
                ["bg1"] = XColors.White,
                ["dk2"] = XColor.FromArgb(31, 73, 125),
                ["tx2"] = XColor.FromArgb(31, 73, 125),
                ["lt2"] = XColor.FromArgb(238, 236, 225),
                ["bg2"] = XColor.FromArgb(238, 236, 225),
                ["accent1"] = XColor.FromArgb(79, 129, 189),
                ["accent2"] = XColor.FromArgb(192, 80, 77),
                ["accent3"] = XColor.FromArgb(155, 187, 89),
                ["accent4"] = XColor.FromArgb(128, 100, 162),
                ["accent5"] = XColor.FromArgb(75, 172, 198),
                ["accent6"] = XColor.FromArgb(247, 150, 70),
                ["hlink"] = XColor.FromArgb(0, 0, 255),
                ["folHlink"] = XColor.FromArgb(128, 0, 128)
            };

            ColorScheme? colorScheme = themePart?.Theme?.ThemeElements?.ColorScheme;
            if (colorScheme == null)
            {
                return;
            }

            TryLoadThemeSlot("dk1", colorScheme.Dark1Color);
            TryLoadThemeSlot("lt1", colorScheme.Light1Color);
            TryLoadThemeSlot("dk2", colorScheme.Dark2Color);
            TryLoadThemeSlot("lt2", colorScheme.Light2Color);
            TryLoadThemeSlot("accent1", colorScheme.Accent1Color);
            TryLoadThemeSlot("accent2", colorScheme.Accent2Color);
            TryLoadThemeSlot("accent3", colorScheme.Accent3Color);
            TryLoadThemeSlot("accent4", colorScheme.Accent4Color);
            TryLoadThemeSlot("accent5", colorScheme.Accent5Color);
            TryLoadThemeSlot("accent6", colorScheme.Accent6Color);
            TryLoadThemeSlot("hlink", colorScheme.Hyperlink);
            TryLoadThemeSlot("folHlink", colorScheme.FollowedHyperlinkColor);

            _themeColors["tx1"] = _themeColors["dk1"];
            _themeColors["bg1"] = _themeColors["lt1"];
            _themeColors["tx2"] = _themeColors["dk2"];
            _themeColors["bg2"] = _themeColors["lt2"];
        }

        public XColor? ResolveSolidFill(SolidFill? solidFill)
        {
            if (solidFill == null)
            {
                return null;
            }

            if (solidFill.RgbColorModelHex != null)
            {
                XColor? hexColor = ParseHex(solidFill.RgbColorModelHex.Val?.Value);
                return hexColor.HasValue ? ApplyColorModifiers(hexColor.Value, solidFill.RgbColorModelHex) : null;
            }

            if (solidFill.SchemeColor != null)
            {
                string? schemeName = solidFill.SchemeColor.Val?.InnerText;
                if (!string.IsNullOrEmpty(schemeName) && _themeColors.TryGetValue(schemeName, out XColor baseColor))
                {
                    return ApplyColorModifiers(baseColor, solidFill.SchemeColor);
                }
            }

            if (solidFill.SystemColor != null)
            {
                string? lastHex = solidFill.SystemColor.LastColor?.Value;
                XColor? sysColor = ParseHex(lastHex);
                return sysColor.HasValue ? ApplyColorModifiers(sysColor.Value, solidFill.SystemColor) : null;
            }

            if (solidFill.PresetColor != null)
            {
                string? presetName = solidFill.PresetColor.Val?.InnerText;
                XColor? preset = ResolvePresetColor(presetName);
                return preset.HasValue ? ApplyColorModifiers(preset.Value, solidFill.PresetColor) : null;
            }

            return null;
        }

        public XColor? ResolveGradientPrimaryColor(GradientFill? gradientFill)
        {
            GradientStop? firstStop = gradientFill?.GradientStopList?.Elements<GradientStop>().FirstOrDefault();
            if (firstStop == null)
            {
                return null;
            }

            if (firstStop.RgbColorModelHex != null)
            {
                XColor? hex = ParseHex(firstStop.RgbColorModelHex.Val?.Value);
                return hex.HasValue ? ApplyColorModifiers(hex.Value, firstStop.RgbColorModelHex) : null;
            }

            if (firstStop.SchemeColor != null)
            {
                string? schemeName = firstStop.SchemeColor.Val?.InnerText;
                if (!string.IsNullOrEmpty(schemeName) && _themeColors.TryGetValue(schemeName, out XColor baseColor))
                {
                    return ApplyColorModifiers(baseColor, firstStop.SchemeColor);
                }
            }

            return null;
        }

        private void TryLoadThemeSlot(string key, Color2Type? slot)
        {
            if (slot == null)
            {
                return;
            }

            XColor? color = null;
            if (slot.RgbColorModelHex != null)
            {
                color = ParseHex(slot.RgbColorModelHex.Val?.Value);
            }
            else if (slot.SystemColor != null)
            {
                color = ParseHex(slot.SystemColor.LastColor?.Value);
            }

            if (color.HasValue)
            {
                _themeColors[key] = color.Value;
            }
        }

        private static XColor? ParseHex(string? hex)
        {
            if (string.IsNullOrWhiteSpace(hex) || hex.Length < 6)
            {
                return null;
            }

            string clean = hex.TrimStart('#');
            if (clean.Length == 6 &&
                byte.TryParse(clean.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r) &&
                byte.TryParse(clean.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g) &&
                byte.TryParse(clean.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
            {
                return XColor.FromArgb(255, r, g, b);
            }

            return null;
        }

        private static XColor ApplyColorModifiers(XColor color, OpenXmlElement colorNode)
        {
            int r = color.R;
            int g = color.G;
            int b = color.B;
            int a = ClampByte((int)Math.Round(color.A * 255.0));

            foreach (OpenXmlElement child in colorNode.ChildElements)
            {
                if (child is Alpha alpha && alpha.Val != null)
                {
                    a = ClampByte((int)Math.Round(255.0 * (alpha.Val.Value / 100000.0)));
                }
                else if (child is Tint tint && tint.Val != null)
                {
                    double factor = tint.Val.Value / 100000.0;
                    r = ClampByte((int)Math.Round(r * factor + 255.0 * (1.0 - factor)));
                    g = ClampByte((int)Math.Round(g * factor + 255.0 * (1.0 - factor)));
                    b = ClampByte((int)Math.Round(b * factor + 255.0 * (1.0 - factor)));
                }
                else if (child is Shade shade && shade.Val != null)
                {
                    double factor = shade.Val.Value / 100000.0;
                    r = ClampByte((int)Math.Round(r * factor));
                    g = ClampByte((int)Math.Round(g * factor));
                    b = ClampByte((int)Math.Round(b * factor));
                }
                else if (child is LuminanceModulation lumMod && lumMod.Val != null)
                {
                    double factor = lumMod.Val.Value / 100000.0;
                    r = ClampByte((int)Math.Round(r * factor));
                    g = ClampByte((int)Math.Round(g * factor));
                    b = ClampByte((int)Math.Round(b * factor));
                }
                else if (child is LuminanceOffset lumOff && lumOff.Val != null)
                {
                    double offset = 255.0 * (lumOff.Val.Value / 100000.0);
                    r = ClampByte((int)Math.Round(r + offset));
                    g = ClampByte((int)Math.Round(g + offset));
                    b = ClampByte((int)Math.Round(b + offset));
                }
            }

            return XColor.FromArgb(a, r, g, b);
        }

        private static XColor? ResolvePresetColor(string? preset)
        {
            if (string.IsNullOrWhiteSpace(preset))
            {
                return null;
            }

            return preset.ToLowerInvariant() switch
            {
                "black" => XColors.Black,
                "white" => XColors.White,
                "red" => XColors.Red,
                "green" => XColors.Green,
                "blue" => XColors.Blue,
                "yellow" => XColors.Yellow,
                "gray" or "grey" => XColors.Gray,
                "lightgray" or "ltgray" => XColors.LightGray,
                "darkgray" or "dkgray" => XColors.DarkGray,
                "orange" => XColors.Orange,
                _ => null
            };
        }

        private static int ClampByte(int value)
        {
            if (value < 0) return 0;
            if (value > 255) return 255;
            return value;
        }
    }
}
