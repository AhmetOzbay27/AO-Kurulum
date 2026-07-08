using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AOKurulum.Theme
{
    public sealed class ThemeManager
    {
        private readonly ThemeCatalog catalog;

        private ThemeManager(ThemeCatalog themeCatalog)
        {
            catalog = themeCatalog ?? CreateBuiltInCatalog();
        }

        public static ThemeManager Load(string catalogPath)
        {
            ThemeCatalog builtInCatalog = CreateBuiltInCatalog();
            try
            {
                if (!string.IsNullOrWhiteSpace(catalogPath) && File.Exists(catalogPath))
                {
                    string json = File.ReadAllText(catalogPath);
                    ThemeCatalog parsed = JsonSerializer.Deserialize<ThemeCatalog>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });

                    if (ThemeCatalogValidator.TryValidate(parsed, out IReadOnlyList<string> validationIssues))
                    {
                        ThemeCatalog merged = MergeWithBuiltIns(parsed, builtInCatalog);
                        return new ThemeManager(merged);
                    }

                    Debug.WriteLine("Theme catalog validation failed. Falling back to built-in catalog.");
                    foreach (string issue in validationIssues)
                        Debug.WriteLine("Theme catalog issue: " + issue);
                }
            }
            catch
            {
            }
            return new ThemeManager(builtInCatalog);
        }

        public RuntimeThemePalette ResolvePalette(string requestedThemeName, string requestedMode)
        {
            string themeKey = ResolveThemeAlias(requestedThemeName);
            string mode = NormalizeMode(requestedMode);
            ThemeDefinition definition = ResolveThemeDefinition(themeKey);
            ThemeVariant variant = ResolveVariant(definition, mode);

            string Resolve(string token, string fallback)
            {
                if (variant.Tokens.TryGetValue(token, out string value) && !string.IsNullOrWhiteSpace(value))
                    return value;
                if (definition.Variants.TryGetValue("Dark", out ThemeVariant darkVariant) &&
                    darkVariant?.Tokens != null &&
                    darkVariant.Tokens.TryGetValue(token, out string darkValue) &&
                    !string.IsNullOrWhiteSpace(darkValue))
                    return darkValue;
                return fallback;
            }

            return new RuntimeThemePalette
            {
                SecondaryBackground = Resolve("button.secondary.background", "#CC1F2733"),
                SecondaryBorder = Resolve("button.secondary.border", "#6686A7C8"),
                PrimaryBackground = Resolve("button.primary.background", "#E83E76D8"),
                PrimaryBorder = Resolve("button.primary.border", "#FF65A0FF"),
                InputBackground = Resolve("surface.input.background", "#CC111821"),
                InputBorder = Resolve("surface.input.border", "#5D79A4D0"),
                InputForeground = Resolve("text.input", "#FFFFFFFF"),
                AccentForeground = Resolve("text.accent", "#FFDDEBFF"),
                BodyForeground = Resolve("text.primary", "#FFF2F8FF"),
                MutedForeground = Resolve("text.muted", "#FFC6D5EA"),
                ProgressForeground = Resolve("status.success", "#FF52F38F"),
                ButtonForeground = Resolve("button.common.foreground", "#FFFFFFFF"),
                ErrorAccent = Resolve("status.error", "#FFFF6A00"),
                WarningAccent = Resolve("status.warning", "#FFEAB308"),
                SuccessAccent = Resolve("status.success", "#FF52F38F")
            };
        }

        public IReadOnlyList<string> GetThemeNames()
        {
            return catalog.Themes.Keys.OrderBy(key => key, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static ThemeCatalog MergeWithBuiltIns(ThemeCatalog externalCatalog, ThemeCatalog builtInCatalog)
        {
            ThemeCatalog merged = CloneCatalog(builtInCatalog);
            if (externalCatalog?.Themes == null)
                return merged;

            foreach ((string key, ThemeDefinition externalTheme) in externalCatalog.Themes)
            {
                if (externalTheme == null)
                    continue;

                if (!merged.Themes.TryGetValue(key, out ThemeDefinition mergedTheme) || mergedTheme == null)
                {
                    merged.Themes[key] = CloneTheme(externalTheme);
                    continue;
                }

                MergeThemeDefinition(mergedTheme, externalTheme);
            }

            return merged;
        }

        private static void MergeThemeDefinition(ThemeDefinition target, ThemeDefinition source)
        {
            if (!string.IsNullOrWhiteSpace(source.Name))
                target.Name = source.Name;
            if (!string.IsNullOrWhiteSpace(source.DisplayName))
                target.DisplayName = source.DisplayName;
            if (!string.IsNullOrWhiteSpace(source.Description))
                target.Description = source.Description;

            if (source.Variants == null)
                return;

            foreach ((string mode, ThemeVariant sourceVariant) in source.Variants)
            {
                if (sourceVariant == null)
                    continue;
                if (!target.Variants.TryGetValue(mode, out ThemeVariant targetVariant) || targetVariant == null)
                {
                    target.Variants[mode] = CloneVariant(sourceVariant);
                    continue;
                }

                foreach ((string tokenKey, string tokenValue) in sourceVariant.Tokens)
                {
                    if (string.IsNullOrWhiteSpace(tokenKey) || string.IsNullOrWhiteSpace(tokenValue))
                        continue;
                    targetVariant.Tokens[tokenKey] = tokenValue;
                }
            }
        }

        private static ThemeCatalog CloneCatalog(ThemeCatalog source)
        {
            ThemeCatalog cloned = new ThemeCatalog
            {
                Version = source?.Version ?? 1
            };

            if (source?.Themes == null)
                return cloned;

            foreach ((string key, ThemeDefinition theme) in source.Themes)
                cloned.Themes[key] = CloneTheme(theme);
            return cloned;
        }

        private static ThemeDefinition CloneTheme(ThemeDefinition source)
        {
            ThemeDefinition cloned = new ThemeDefinition
            {
                Name = source?.Name ?? "Default",
                DisplayName = source?.DisplayName ?? "Varsayilan",
                Description = source?.Description ?? string.Empty
            };

            if (source?.Variants == null)
                return cloned;

            foreach ((string mode, ThemeVariant variant) in source.Variants)
                cloned.Variants[mode] = CloneVariant(variant);
            return cloned;
        }

        private static ThemeVariant CloneVariant(ThemeVariant source)
        {
            ThemeVariant cloned = new ThemeVariant
            {
                Mode = source?.Mode ?? "Dark"
            };
            if (source?.Tokens == null)
                return cloned;
            foreach ((string key, string value) in source.Tokens)
            {
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
                    continue;
                cloned.Tokens[key] = value;
            }
            return cloned;
        }

        private ThemeDefinition ResolveThemeDefinition(string key)
        {
            if (!string.IsNullOrWhiteSpace(key) &&
                catalog.Themes.TryGetValue(key, out ThemeDefinition definition) &&
                definition != null)
                return definition;
            if (catalog.Themes.TryGetValue("Default", out ThemeDefinition fallback))
                return fallback;
            return catalog.Themes.Values.FirstOrDefault() ?? new ThemeDefinition();
        }

        private static ThemeVariant ResolveVariant(ThemeDefinition definition, string mode)
        {
            if (definition?.Variants == null || definition.Variants.Count == 0)
                return new ThemeVariant();
            if (definition.Variants.TryGetValue(mode, out ThemeVariant variant) && variant != null)
                return variant;
            if (definition.Variants.TryGetValue("Dark", out ThemeVariant darkVariant) && darkVariant != null)
                return darkVariant;
            return definition.Variants.Values.FirstOrDefault() ?? new ThemeVariant();
        }

        private static string NormalizeMode(string mode)
        {
            return string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase) ? "Light" : "Dark";
        }

        public static string ResolveThemeAlias(string themeName)
        {
            string value = (themeName ?? string.Empty).Trim();
            if (value.IndexOf("Cyberpunk", StringComparison.OrdinalIgnoreCase) >= 0) return "Cyberpunk";
            if (value.IndexOf("Fantasy", StringComparison.OrdinalIgnoreCase) >= 0) return "Fantasy";
            if (value.IndexOf("Wasteland", StringComparison.OrdinalIgnoreCase) >= 0) return "Wasteland";
            if (value.IndexOf("Retro", StringComparison.OrdinalIgnoreCase) >= 0 || value.IndexOf("Terminal", StringComparison.OrdinalIgnoreCase) >= 0) return "Retro";
            if (value.IndexOf("Obsidian", StringComparison.OrdinalIgnoreCase) >= 0 || value.IndexOf("Gold", StringComparison.OrdinalIgnoreCase) >= 0) return "Obsidian";
            if (value.IndexOf("Frost", StringComparison.OrdinalIgnoreCase) >= 0 || value.IndexOf("Byte", StringComparison.OrdinalIgnoreCase) >= 0) return "Frost";
            if (value.IndexOf("Crimson", StringComparison.OrdinalIgnoreCase) >= 0 || value.IndexOf("Pulse", StringComparison.OrdinalIgnoreCase) >= 0) return "Crimson";
            if (value.IndexOf("Emerald", StringComparison.OrdinalIgnoreCase) >= 0 || value.IndexOf("Dusk", StringComparison.OrdinalIgnoreCase) >= 0) return "Emerald";
            if (value.IndexOf("Midnight", StringComparison.OrdinalIgnoreCase) >= 0 || value.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0) return "Midnight";
            if (value.IndexOf("Clean", StringComparison.OrdinalIgnoreCase) >= 0 || value.IndexOf("Tech", StringComparison.OrdinalIgnoreCase) >= 0) return "Clean";
            if (value.IndexOf("Mono", StringComparison.OrdinalIgnoreCase) >= 0) return "Mono";
            return string.IsNullOrWhiteSpace(value) ? "Default" : value;
        }

        private static ThemeCatalog CreateBuiltInCatalog()
        {
            ThemeCatalog catalog = new ThemeCatalog();
            catalog.Themes["Default"] = CreateTheme("Default", "Varsayilan", "#CC1F2733", "#E83262B8", "#CC111821", "#FFF2F8FF", "#FFC6D5EA", "#FF52F38F", "#FFFF6A00");
            catalog.Themes["Cyberpunk"] = CreateTheme("Cyberpunk", "Cyberpunk Neon", "#66101830", "#CC004A6D", "#AA0A111F", "#FFEBFBFF", "#FFA1C6D8", "#FF33F3A5", "#FF00E5FF");
            catalog.Themes["Fantasy"] = CreateTheme("Fantasy", "Epic Fantasy", "#66513731", "#CC6F4DBA", "#AA2B1F3A", "#FFF7EEFF", "#FFC9B8DD", "#FFD8A6FF", "#FFBD98FF");
            catalog.Themes["Wasteland"] = CreateTheme("Wasteland", "Wasteland Classic", "#66514231", "#CC7A6136", "#AA26211A", "#FFF2E5CC", "#FFB8AA95", "#FFE3C170", "#FFC7AE6A");
            catalog.Themes["Retro"] = CreateTheme("Retro", "Retro Terminal", "#66101910", "#CC183F18", "#AA0A120A", "#FFD8FFD6", "#FF95C895", "#FF58FF58", "#FF65FF5A");
            catalog.Themes["Obsidian"] = CreateTheme("Obsidian", "Obsidian Gold", "#66262010", "#CC6B5222", "#AA15110A", "#FFFFE8C0", "#FFC6B28D", "#FFF2C369", "#FFE0B96E");
            catalog.Themes["Frost"] = CreateTheme("Frost", "Frost Byte", "#66152134", "#CC2F72A3", "#AA101A29", "#FFEAF8FF", "#FFA8C5D6", "#FF84E2FF", "#FF8FD7FF");
            catalog.Themes["Crimson"] = CreateTheme("Crimson", "Crimson Pulse", "#66401A2A", "#CC8F1E4D", "#AA27121B", "#FFFFE2EC", "#FFD4A9BB", "#FFFF6E9F", "#FFFF6E9F");
            catalog.Themes["Emerald"] = CreateTheme("Emerald", "Emerald Dusk", "#6622342B", "#CC1E6E4A", "#AA14251D", "#FFE3FCEB", "#FFAACCB8", "#FF6FE4A4", "#FF7CE6A8");
            catalog.Themes["Midnight"] = CreateTheme("Midnight", "Midnight Glass", "#6630425B", "#CC3F5E8F", "#AA182436", "#FFEAF3FF", "#FFAAC0DE", "#FF8EC2FF", "#FF9FC6FF");
            catalog.Themes["Clean"] = CreateTheme("Clean", "Clean Tech", "#6626303A", "#CC385A7A", "#AA151E28", "#FFF2F7FF", "#FFB2C4D8", "#FF75C2FA", "#FF8AA0B8");
            catalog.Themes["Mono"] = CreateTheme("Mono", "Mono Minimal", "#FF2A2A2A", "#FF4A4A4A", "#FF1A1A1A", "#FFF0F0F0", "#FFB4B4B4", "#FF9CD67A", "#FFDD5555");
            return catalog;
        }

        private static ThemeDefinition CreateTheme(string name, string displayName, string secondaryBackground, string primaryBackground, string inputBackground, string textPrimary, string textMuted, string statusSuccess, string statusError)
        {
            ThemeDefinition theme = new ThemeDefinition
            {
                Name = name,
                DisplayName = displayName,
                Description = displayName
            };

            ThemeVariant dark = new ThemeVariant { Mode = "Dark" };
            dark.Tokens["button.secondary.background"] = secondaryBackground;
            dark.Tokens["button.secondary.border"] = LightenColor(secondaryBackground, 0.45);
            dark.Tokens["button.primary.background"] = primaryBackground;
            dark.Tokens["button.primary.border"] = LightenColor(primaryBackground, 0.38);
            dark.Tokens["button.common.foreground"] = "#FFFFFFFF";
            dark.Tokens["surface.input.background"] = inputBackground;
            dark.Tokens["surface.input.border"] = LightenColor(inputBackground, 0.5);
            dark.Tokens["text.input"] = "#FFFFFFFF";
            dark.Tokens["text.primary"] = textPrimary;
            dark.Tokens["text.muted"] = textMuted;
            dark.Tokens["text.accent"] = LightenColor(primaryBackground, 0.52);
            dark.Tokens["status.success"] = statusSuccess;
            dark.Tokens["status.warning"] = "#FFEAB308";
            dark.Tokens["status.error"] = statusError;

            ThemeVariant light = new ThemeVariant { Mode = "Light" };
            light.Tokens["button.secondary.background"] = "#FFF3F6FA";
            light.Tokens["button.secondary.border"] = "#FFB8C7D8";
            light.Tokens["button.primary.background"] = LightenColor(primaryBackground, 0.62);
            light.Tokens["button.primary.border"] = LightenColor(primaryBackground, 0.45);
            light.Tokens["button.common.foreground"] = "#FF102030";
            light.Tokens["surface.input.background"] = "#FFF8FBFF";
            light.Tokens["surface.input.border"] = "#FFB8C7D8";
            light.Tokens["text.input"] = "#FF13212F";
            light.Tokens["text.primary"] = "#FF1B2633";
            light.Tokens["text.muted"] = "#FF4C6278";
            light.Tokens["text.accent"] = primaryBackground;
            light.Tokens["status.success"] = "#FF1A9A5F";
            light.Tokens["status.warning"] = "#FFA77700";
            light.Tokens["status.error"] = "#FFBE2D2D";

            theme.Variants["Dark"] = dark;
            theme.Variants["Light"] = light;
            return theme;
        }

        private static string LightenColor(string hex, double amount)
        {
            if (!TryParseHex(hex, out byte a, out byte r, out byte g, out byte b))
                return "#FFFFFFFF";
            byte Mix(byte source, byte target, double t) => (byte)Math.Round(source + ((target - source) * t));
            return $"#{a:X2}{Mix(r, 255, amount):X2}{Mix(g, 255, amount):X2}{Mix(b, 255, amount):X2}";
        }

        private static bool TryParseHex(string hex, out byte a, out byte r, out byte g, out byte b)
        {
            a = 255; r = 255; g = 255; b = 255;
            string value = (hex ?? string.Empty).Trim().TrimStart('#');
            if (value.Length == 6)
                value = "FF" + value;
            if (value.Length != 8)
                return false;
            if (!byte.TryParse(value.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, null, out a)) return false;
            if (!byte.TryParse(value.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, null, out r)) return false;
            if (!byte.TryParse(value.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, null, out g)) return false;
            if (!byte.TryParse(value.Substring(6, 2), System.Globalization.NumberStyles.HexNumber, null, out b)) return false;
            return true;
        }
    }
}
