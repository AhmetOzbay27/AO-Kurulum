using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AOKurulum.Theme
{
    public static class ThemeCatalogValidator
    {
        private static readonly Regex HexColorRegex = new Regex("^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$", RegexOptions.Compiled);
        private static readonly string[] RequiredTokens =
        {
            "button.secondary.background",
            "button.secondary.border",
            "button.primary.background",
            "button.primary.border",
            "button.common.foreground",
            "surface.input.background",
            "surface.input.border",
            "text.input",
            "text.primary",
            "text.muted",
            "text.accent",
            "status.success",
            "status.warning",
            "status.error"
        };

        public static bool TryValidate(ThemeCatalog catalog, out IReadOnlyList<string> issues)
        {
            List<string> list = new List<string>();
            if (catalog?.Themes == null || catalog.Themes.Count == 0)
            {
                list.Add("Theme catalog has no themes.");
                issues = list;
                return false;
            }

            foreach ((string themeKey, ThemeDefinition definition) in catalog.Themes)
            {
                if (definition == null)
                {
                    list.Add($"Theme '{themeKey}' is null.");
                    continue;
                }

                if (definition.Variants == null || definition.Variants.Count == 0)
                {
                    list.Add($"Theme '{themeKey}' has no variants.");
                    continue;
                }

                foreach ((string variantKey, ThemeVariant variant) in definition.Variants)
                {
                    if (variant?.Tokens == null)
                    {
                        list.Add($"Theme '{themeKey}' variant '{variantKey}' has no tokens.");
                        continue;
                    }

                    foreach (string requiredToken in RequiredTokens)
                    {
                        if (!variant.Tokens.TryGetValue(requiredToken, out string tokenValue) || string.IsNullOrWhiteSpace(tokenValue))
                        {
                            list.Add($"Theme '{themeKey}' variant '{variantKey}' missing token '{requiredToken}'.");
                            continue;
                        }

                        if (!HexColorRegex.IsMatch(tokenValue))
                            list.Add($"Theme '{themeKey}' variant '{variantKey}' token '{requiredToken}' is not a valid hex color: {tokenValue}");
                    }
                }

                if (!definition.Variants.Keys.Any(mode => string.Equals(mode, "Dark", StringComparison.OrdinalIgnoreCase)))
                    list.Add($"Theme '{themeKey}' has no Dark variant.");
                if (!definition.Variants.Keys.Any(mode => string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase)))
                    list.Add($"Theme '{themeKey}' has no Light variant.");
            }

            issues = list;
            return issues.Count == 0;
        }
    }
}
