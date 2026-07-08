using System.Text.Json;
using AOKurulum;
using AOKurulum.Theme;

string startPath = args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]) ? Path.GetFullPath(args[0]) : AppContext.BaseDirectory;
string root = FindProjectRoot(startPath);
string catalogPath = Path.Combine(root, "Themes", "theme-catalog.json");
string outputDir = Path.Combine(root, "docs", "theme");
Directory.CreateDirectory(outputDir);

int failures = 0;
List<string> report = new List<string>();
ThemeManager manager = ThemeManager.Load(catalogPath);

string legacyProfilePath = Path.Combine(outputDir, "legacy-theme-profile.json");
string legacyJson = """
{
  "ThemeName": "Default",
  "EnableCustomCss": true,
  "CustomCss": ".btn{}",
  "ThemeTokenOverrides": {
    "text.accent": "#FF4B8BFF"
  }
}
""";
File.WriteAllText(legacyProfilePath, legacyJson);
GamingExperienceConfiguration? migrated = JsonSerializer.Deserialize<GamingExperienceConfiguration>(legacyJson);
if (migrated == null)
{
    report.Add("[FAIL] Legacy profile deserialize returned null.");
    failures++;
}
else
{
    if (!string.Equals(migrated.ThemeMode, "Dark", StringComparison.OrdinalIgnoreCase))
    {
        report.Add($"[FAIL] Legacy ThemeMode fallback expected 'Dark', got '{migrated.ThemeMode}'.");
        failures++;
    }
    else
    {
        report.Add("[PASS] Legacy ThemeMode fallback is Dark.");
    }

    if (!migrated.ThemeTokenOverrides.ContainsKey("text.accent"))
    {
        report.Add("[FAIL] Legacy ThemeTokenOverrides missing expected key text.accent.");
        failures++;
    }
    else
    {
        report.Add("[PASS] Legacy ThemeTokenOverrides preserved.");
    }
}

RuntimeThemePalette dark = manager.ResolvePalette("Default", "Dark");
RuntimeThemePalette light = manager.ResolvePalette("Default", "Light");
if (string.Equals(dark.PrimaryBackground, light.PrimaryBackground, StringComparison.OrdinalIgnoreCase))
{
    report.Add("[FAIL] Default Dark/Light primary background should differ.");
    failures++;
}
else
{
    report.Add("[PASS] Default Dark/Light variant separation verified.");
}

string regressionPath = Path.Combine(outputDir, "theme-regression-results.txt");
File.WriteAllLines(regressionPath, report);
foreach (string line in report)
    Console.WriteLine(line);
Console.WriteLine($"Regression report: {regressionPath}");

if (failures > 0)
{
    Console.Error.WriteLine($"Theme regression failed with {failures} issue(s).");
    Environment.Exit(3);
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
