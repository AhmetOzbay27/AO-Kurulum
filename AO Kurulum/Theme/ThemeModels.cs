using System;
using System.Collections.Generic;

namespace AOKurulum.Theme
{
    public sealed class ThemeToken
    {
        public string Key { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
    }

    public sealed class ThemeVariant
    {
        public string Mode { get; set; } = "Dark";
        public Dictionary<string, string> Tokens { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class ThemeDefinition
    {
        public string Name { get; set; } = "Default";
        public string DisplayName { get; set; } = "Varsayilan";
        public string Description { get; set; } = string.Empty;
        public Dictionary<string, ThemeVariant> Variants { get; set; } = new Dictionary<string, ThemeVariant>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class ThemeCatalog
    {
        public int Version { get; set; } = 1;
        public Dictionary<string, ThemeDefinition> Themes { get; set; } = new Dictionary<string, ThemeDefinition>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class ThemeState
    {
        public string ActiveThemeName { get; set; } = "Default";
        public string ActiveMode { get; set; } = "Dark";
        public double Opacity { get; set; } = 1.0;
    }

    public sealed class RuntimeThemePalette
    {
        public string SecondaryBackground { get; init; } = "#CC1F2733";
        public string SecondaryBorder { get; init; } = "#6686A7C8";
        public string PrimaryBackground { get; init; } = "#E83E76D8";
        public string PrimaryBorder { get; init; } = "#FF65A0FF";
        public string InputBackground { get; init; } = "#CC111821";
        public string InputBorder { get; init; } = "#5D79A4D0";
        public string InputForeground { get; init; } = "#FFFFFFFF";
        public string AccentForeground { get; init; } = "#FFDDEBFF";
        public string BodyForeground { get; init; } = "#FFF2F8FF";
        public string MutedForeground { get; init; } = "#FFC6D5EA";
        public string ProgressForeground { get; init; } = "#FF52F38F";
        public string ButtonForeground { get; init; } = "#FFFFFFFF";
        public string ErrorAccent { get; init; } = "#FFFF6A00";
        public string WarningAccent { get; init; } = "#FFEAB308";
        public string SuccessAccent { get; init; } = "#FF52F38F";
    }
}
