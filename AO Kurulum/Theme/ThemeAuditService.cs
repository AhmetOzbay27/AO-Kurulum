using System;
using System.Collections.Generic;
using System.Globalization;

namespace AOKurulum.Theme
{
    public sealed class ThemeAuditIssue
    {
        public string Severity { get; set; } = "Info";
        public string Component { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string CurrentValue { get; set; } = string.Empty;
        public string SuggestedValue { get; set; } = string.Empty;
    }

    public static class ThemeAuditService
    {
        public static List<ThemeAuditIssue> Analyze(RuntimeThemePalette palette)
        {
            List<ThemeAuditIssue> issues = new List<ThemeAuditIssue>();
            if (palette == null)
                return issues;

            EvaluateContrast("Button Primary", palette.PrimaryBackground, palette.ButtonForeground, 4.5, issues);
            EvaluateContrast("Button Secondary", palette.SecondaryBackground, palette.ButtonForeground, 4.5, issues);
            EvaluateContrast("Input", palette.InputBackground, palette.InputForeground, 4.5, issues);
            EvaluateContrast("Body Text", palette.InputBackground, palette.BodyForeground, 4.5, issues);
            EvaluateContrast("Muted Text", palette.InputBackground, palette.MutedForeground, 3.0, issues);
            EvaluateContrast("Status Error", palette.InputBackground, palette.ErrorAccent, 3.0, issues);
            EvaluateContrast("Status Success", palette.InputBackground, palette.SuccessAccent, 3.0, issues);

            if (string.Equals(NormalizeHex(palette.PrimaryBackground), NormalizeHex(palette.SecondaryBackground), StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new ThemeAuditIssue
                {
                    Severity = "Warning",
                    Component = "Button Hierarchy",
                    Message = "Primary ve Secondary buton renkleri ayni; hiyerarsi algisi zayif.",
                    CurrentValue = palette.PrimaryBackground,
                    SuggestedValue = "Primary daha belirgin bir ton olmali."
                });
            }

            return issues;
        }

        public static double CalculateContrastRatio(string backgroundHex, string foregroundHex)
        {
            if (!TryParseColor(backgroundHex, out byte _, out byte br, out byte bg, out byte bb) ||
                !TryParseColor(foregroundHex, out byte _, out byte fr, out byte fg, out byte fb))
                return 1.0;

            double backgroundLum = RelativeLuminance(br, bg, bb);
            double foregroundLum = RelativeLuminance(fr, fg, fb);
            double bright = Math.Max(backgroundLum, foregroundLum);
            double dark = Math.Min(backgroundLum, foregroundLum);
            return (bright + 0.05) / (dark + 0.05);
        }

        private static void EvaluateContrast(string component, string backgroundHex, string foregroundHex, double minRatio, List<ThemeAuditIssue> issues)
        {
            double ratio = CalculateContrastRatio(backgroundHex, foregroundHex);
            if (ratio >= minRatio)
                return;
            issues.Add(new ThemeAuditIssue
            {
                Severity = ratio < 2.5 ? "Error" : "Warning",
                Component = component,
                Message = $"Kontrast yetersiz: {ratio:0.00}:1 (hedef >= {minRatio:0.0})",
                CurrentValue = $"BG={backgroundHex}, FG={foregroundHex}",
                SuggestedValue = "Daha acik/koyu kontrastli bir kombinasyon secin."
            });
        }

        private static double RelativeLuminance(byte r, byte g, byte b)
        {
            return (0.2126 * Linearize(r / 255.0)) + (0.7152 * Linearize(g / 255.0)) + (0.0722 * Linearize(b / 255.0));
        }

        private static double Linearize(double v)
        {
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        private static string NormalizeHex(string hex)
        {
            string value = (hex ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(value))
                return "#FFFFFFFF";
            if (!value.StartsWith("#", StringComparison.Ordinal))
                value = "#" + value;
            if (value.Length == 7)
                value = "#FF" + value.Substring(1);
            return value.ToUpperInvariant();
        }

        private static bool TryParseColor(string hex, out byte a, out byte r, out byte g, out byte b)
        {
            a = 255; r = 255; g = 255; b = 255;
            string normalized = NormalizeHex(hex).TrimStart('#');
            if (normalized.Length != 8)
                return false;
            if (!byte.TryParse(normalized.Substring(0, 2), NumberStyles.HexNumber, null, out a)) return false;
            if (!byte.TryParse(normalized.Substring(2, 2), NumberStyles.HexNumber, null, out r)) return false;
            if (!byte.TryParse(normalized.Substring(4, 2), NumberStyles.HexNumber, null, out g)) return false;
            if (!byte.TryParse(normalized.Substring(6, 2), NumberStyles.HexNumber, null, out b)) return false;
            return true;
        }
    }
}
