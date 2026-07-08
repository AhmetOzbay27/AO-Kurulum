using System.Text;
using System.Text.Json;
using AOKurulum.Theme;

int maxErrors = ParseThresholdArg(args, "--max-errors", 0);
int maxWarnings = ParseThresholdArg(args, "--max-warnings", 0);
string startPath = args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])
    ? Path.GetFullPath(args[0])
    : AppContext.BaseDirectory;
string root = FindProjectRoot(startPath);
string catalogPath = Path.Combine(root, "Themes", "theme-catalog.json");
string outputDir = Path.Combine(root, "docs", "theme");
Directory.CreateDirectory(outputDir);

ThemeManager manager = ThemeManager.Load(catalogPath);
List<AuditRow> rows = new List<AuditRow>();
foreach (string theme in manager.GetThemeNames())
{
    foreach (string mode in new[] { "Dark", "Light" })
    {
        RuntimeThemePalette palette = manager.ResolvePalette(theme, mode);
        List<ThemeAuditIssue> issues = ThemeAuditService.Analyze(palette);
        rows.Add(new AuditRow
        {
            Theme = theme,
            Mode = mode,
            SecondaryBackground = palette.SecondaryBackground,
            PrimaryBackground = palette.PrimaryBackground,
            InputBackground = palette.InputBackground,
            TextPrimary = palette.BodyForeground,
            TextMuted = palette.MutedForeground,
            Accent = palette.AccentForeground,
            Success = palette.SuccessAccent,
            Warning = palette.WarningAccent,
            Error = palette.ErrorAccent,
            ErrorCount = issues.Count(i => string.Equals(i.Severity, "Error", StringComparison.OrdinalIgnoreCase)),
            WarningCount = issues.Count(i => string.Equals(i.Severity, "Warning", StringComparison.OrdinalIgnoreCase)),
            Issues = issues.Select(i => $"{i.Severity}|{i.Component}|{i.Message}").ToList()
        });
    }
}

string jsonPath = Path.Combine(outputDir, "theme-audit-results.json");
File.WriteAllText(jsonPath, JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true }));

StringBuilder csv = new StringBuilder();
csv.AppendLine("Theme,Mode,SecondaryBackground,PrimaryBackground,InputBackground,TextPrimary,TextMuted,Accent,Success,Warning,Error,ErrorCount,WarningCount");
foreach (AuditRow row in rows)
{
    csv.AppendLine(string.Join(",",
        row.Theme,
        row.Mode,
        row.SecondaryBackground,
        row.PrimaryBackground,
        row.InputBackground,
        row.TextPrimary,
        row.TextMuted,
        row.Accent,
        row.Success,
        row.Warning,
        row.Error,
        row.ErrorCount,
        row.WarningCount));
}
File.WriteAllText(Path.Combine(outputDir, "theme-audit-matrix.csv"), csv.ToString());

Console.WriteLine($"Theme audit exported: {jsonPath}");
Console.WriteLine($"Theme count: {rows.Select(r => r.Theme).Distinct(StringComparer.OrdinalIgnoreCase).Count()}");
Console.WriteLine($"Variant count: {rows.Count}");
Console.WriteLine($"Total errors: {rows.Sum(r => r.ErrorCount)}");
Console.WriteLine($"Total warnings: {rows.Sum(r => r.WarningCount)}");
int totalErrors = rows.Sum(r => r.ErrorCount);
int totalWarnings = rows.Sum(r => r.WarningCount);
if (totalErrors > maxErrors || totalWarnings > maxWarnings)
{
    Console.Error.WriteLine($"Theme audit threshold failed. errors={totalErrors}/{maxErrors}, warnings={totalWarnings}/{maxWarnings}");
    Environment.Exit(2);
}

static string FindProjectRoot(string startPath)
{
    DirectoryInfo? current = new DirectoryInfo(startPath);
    while (current != null)
    {
        if (Directory.Exists(Path.Combine(current.FullName, "Themes")) &&
            File.Exists(Path.Combine(current.FullName, "AO Kurulum.csproj")))
            return current.FullName;
        current = current.Parent;
    }
    return Path.GetFullPath(startPath);
}

static int ParseThresholdArg(string[] arguments, string key, int fallback)
{
    for (int i = 0; i < arguments.Length - 1; i++)
    {
        if (!string.Equals(arguments[i], key, StringComparison.OrdinalIgnoreCase))
            continue;
        if (int.TryParse(arguments[i + 1], out int value) && value >= 0)
            return value;
    }
    return fallback;
}

internal sealed class AuditRow
{
    public string Theme { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
    public string SecondaryBackground { get; set; } = string.Empty;
    public string PrimaryBackground { get; set; } = string.Empty;
    public string InputBackground { get; set; } = string.Empty;
    public string TextPrimary { get; set; } = string.Empty;
    public string TextMuted { get; set; } = string.Empty;
    public string Accent { get; set; } = string.Empty;
    public string Success { get; set; } = string.Empty;
    public string Warning { get; set; } = string.Empty;
    public string Error { get; set; } = string.Empty;
    public int ErrorCount { get; set; }
    public int WarningCount { get; set; }
    public List<string> Issues { get; set; } = new List<string>();
}
