using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AOKurulum
{
    public class InstallerConfiguration
    {
        public string PackageName { get; set; } = "Fallout 3 Türkçe Yama Setup";
        public string GameExecutableName { get; set; } = "Fallout3.exe";
        public string PreferredInstallPath { get; set; } = string.Empty;
        public bool WarnWhenExecutableMissing { get; set; } = true;
        public string GameSourceDirectory { get; set; } = @"D:\Çeviri Dosyaları\Fallout 3 Türkçe Yama\Oyun Klasörüne Atınız";
        public string DocumentsSourceDirectory { get; set; } = @"D:\Çeviri Dosyaları\Belgelerime Atınız";
        public string GamePayloadZipPath { get; set; } = @"Resources\GameFiles.zip";
        public string DocumentsPayloadZipPath { get; set; } = @"Resources\DocumentsFiles.zip";
        public string BackgroundImagePath { get; set; } = string.Empty;
        public string MusicFilePath { get; set; } = string.Empty;
        public InstallerLayout Layout { get; set; } = InstallerLayout.CreateDefault();
        public SetupBranding Branding { get; set; } = new SetupBranding();
        public SigningSettings Signing { get; set; } = new SigningSettings();
        public SplashSettings Splash { get; set; } = new SplashSettings();
        public SlideSettings Slides { get; set; } = new SlideSettings();
        public FileFilterSettings FileFilters { get; set; } = new FileFilterSettings();
        public PreflightSettings Preflight { get; set; } = new PreflightSettings();
        public ProductConfiguration Product { get; set; } = new ProductConfiguration();
        public UiConfiguration Ui { get; set; } = new UiConfiguration();
        public InstallBehaviorConfiguration InstallBehavior { get; set; } = new InstallBehaviorConfiguration();
        public IntegrationConfiguration Integration { get; set; } = new IntegrationConfiguration();
        public ProjectOutputSettings Outputs { get; set; } = ProjectOutputSettings.CreateDefault();
        public ScriptingConfiguration Scripting { get; set; } = new ScriptingConfiguration();
        public ServiceIntegrationConfiguration Services { get; set; } = new ServiceIntegrationConfiguration();
        public CloudIntegrationConfiguration Cloud { get; set; } = new CloudIntegrationConfiguration();
        public UpdaterConfiguration Updater { get; set; } = new UpdaterConfiguration();
        public CiCdConfiguration CiCd { get; set; } = new CiCdConfiguration();
        public PluginConfiguration Plugins { get; set; } = new PluginConfiguration();
        public LocalizationConfiguration Localization { get; set; } = LocalizationConfiguration.CreateDefault();
        public GamingExperienceConfiguration Gaming { get; set; } = new GamingExperienceConfiguration();

        public static InstallerConfiguration Load(string baseDirectory)
        {
            string configPath = Path.Combine(baseDirectory, "installer-config.json");
            if (!File.Exists(configPath))
                return new InstallerConfiguration();

            string json = File.ReadAllText(configPath);
            InstallerConfiguration configuration = JsonSerializer.Deserialize<InstallerConfiguration>(json);
            return configuration ?? new InstallerConfiguration();
        }

        public void Save(string outputDirectory)
        {
            string configPath = Path.Combine(outputDirectory, "installer-config.json");
            JsonSerializerOptions options = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(this, options);
            File.WriteAllText(configPath, json);
        }
    }

    public class SetupBranding
    {
        public string ProductName { get; set; } = "AO Kurulum";
        public string CompanyName { get; set; } = string.Empty;
        public string FileDescription { get; set; } = "Game Setup";
        public string Version { get; set; } = "1.0.0.0";
        public string IconPath { get; set; } = string.Empty;
        public string RcEditPath { get; set; } = string.Empty;
    }

    public class SigningSettings
    {
        public bool EnableSigning { get; set; }
        public string SignToolPath { get; set; } = string.Empty;
        public string CertificatePfxPath { get; set; } = string.Empty;
        public string CertificatePassword { get; set; } = string.Empty;
        public string TimestampUrl { get; set; } = "http://timestamp.digicert.com";
    }

    public class InstallerLayout
    {
        public double WindowWidth { get; set; } = 860;
        public double WindowHeight { get; set; } = 560;
        public ControlLayout BackgroundImage { get; set; } = new ControlLayout { Left = 0, Top = 0, Width = 860, Height = 560, ZIndex = 1 };
        public string BackgroundStretchMode { get; set; } = BackgroundStretchModes.Uniform;
        public CropLayout BackgroundCrop { get; set; } = new CropLayout();
        public ControlLayout InstallPathText { get; set; } = new ControlLayout { Left = 258, Top = 385, Width = 266, Height = 43, FontSize = 14, FontFamily = "Segoe UI", ZIndex = 2 };
        public ControlLayout ComponentModeCombo { get; set; } = new ControlLayout { Left = 258, Top = 352, Width = 170, Height = 28, FontSize = 12, FontFamily = "Segoe UI", ZIndex = 2 };
        public ControlLayout BrowseButton { get; set; } = new ControlLayout { Left = 372, Top = 420, Width = 50, Height = 32, FontSize = 8, FontFamily = "Segoe UI", ZIndex = 3 };
        public ControlLayout StartButton { get; set; } = new ControlLayout { Left = 529, Top = 379, Width = 143, Height = 55, FontSize = 9, FontFamily = "Segoe UI", ZIndex = 4 };
        public ControlLayout CancelButton { get; set; } = new ControlLayout { Left = 102, Top = 379, Width = 151, Height = 55, FontSize = 9, FontFamily = "Segoe UI", ZIndex = 5 };
        public ControlLayout ProgressBar { get; set; } = new ControlLayout { Left = 150, Top = 470, Width = 500, Height = 14, ZIndex = 6 };
        public ControlLayout ProgressPercentText { get; set; } = new ControlLayout { Left = 365, Top = 454, Width = 100, Height = 20, FontSize = 12, FontFamily = "Segoe UI", ZIndex = 7 };
        public ControlLayout CurrentFileText { get; set; } = new ControlLayout { Left = 200, Top = 490, Width = 400, Height = 20, FontSize = 12, FontFamily = "Segoe UI", ZIndex = 8 };
        public double DesignZoom { get; set; } = 1.0;

        public static InstallerLayout CreateDefault()
        {
            return new InstallerLayout();
        }
    }

    public class ControlLayout
    {
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public double FontSize { get; set; }
        public string FontFamily { get; set; } = "Segoe UI";
        public string AnchorPreset { get; set; } = "TopLeft";
        public int ZIndex { get; set; }
        public bool IsLocked { get; set; }
        public bool IsVisible { get; set; } = true;
    }

    public class CropLayout
    {
        public bool Enabled { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public double RotationAngle { get; set; }
    }

    public static class BackgroundStretchModes
    {
        public const string Uniform = "Uniform";
        public const string Fill = "Fill";
    }

    public class SplashSettings
    {
        public bool Enabled { get; set; }
        public string ImagePath { get; set; } = string.Empty;
        public int DurationMs { get; set; } = 2000;
    }

    public class SlideSettings
    {
        public bool Enabled { get; set; }
        public int IntervalMs { get; set; } = 4000;
        public List<string> ImagePaths { get; set; } = new List<string>();
        public double Opacity { get; set; } = 1.0;
        public string DisplayMode { get; set; } = SlideDisplayModes.Fullscreen;
        public double CustomWidth { get; set; } = 1280;
        public double CustomHeight { get; set; } = 720;
        public string Effect { get; set; } = "None";
    }

    public static class SlideDisplayModes
    {
        public const string Fullscreen = "Fullscreen";
        public const string CustomSize = "CustomSize";
    }

    public class FileFilterSettings
    {
        public bool Enabled { get; set; }
        public List<string> IncludePatterns { get; set; } = new List<string>();
        public List<string> ExcludePatterns { get; set; } = new List<string>();
    }

    public class PreflightSettings
    {
        public bool Enabled { get; set; } = true;
        public bool CheckWritePermission { get; set; } = true;
        public bool CheckDiskSpace { get; set; } = true;
        public long MinFreeDiskBytes { get; set; } = 2L * 1024 * 1024 * 1024;
        public bool CheckTargetExecutable { get; set; } = true;
        public bool CheckDependencies { get; set; } = true;
        public List<DependencyRequirement> Dependencies { get; set; } = DependencyRequirement.CreateDefault();
    }

    public class ProductConfiguration
    {
        public string PublisherName { get; set; } = string.Empty;
        public string SupportUrl { get; set; } = string.Empty;
        public string ApplicationIconPath { get; set; } = string.Empty;
        public string Architecture { get; set; } = "x64";
        public string CompressionAlgorithm { get; set; } = "Deflate";
        public string CompressionPreset { get; set; } = "Normal";
        public string ExternalCompressorPath { get; set; } = string.Empty;
        public string ZstdCompressorPath { get; set; } = string.Empty;
        public int SplitPartSizeMb { get; set; } = 0;
        public string WixToolsetBinPath { get; set; } = string.Empty;
        public string MsixToolPath { get; set; } = string.Empty;
        public string AppVToolPath { get; set; } = string.Empty;
    }

    public class UiConfiguration
    {
        public string Language { get; set; } = "tr";
        public string WelcomeTitle { get; set; } = "Hoş Geldiniz";
        public string WelcomeDescription { get; set; } = "Kurulum sihirbazına hoş geldiniz.";
        public string EulaRtfPath { get; set; } = string.Empty;
        public bool RequireEulaAcceptance { get; set; } = false;
        public bool LaunchAppAfterInstallDefault { get; set; } = true;
        public bool OpenReadmeAfterInstallDefault { get; set; } = false;
        public string ReadmePath { get; set; } = string.Empty;
        public Dictionary<string, string> ButtonTextOverrides { get; set; } = new Dictionary<string, string>();
    }

    public class InstallBehaviorConfiguration
    {
        public string ComponentMode { get; set; } = "Full";
        public string FileConflictPolicy { get; set; } = "Overwrite";
    }

    public class IntegrationConfiguration
    {
        public bool CreateDesktopShortcut { get; set; } = true;
        public bool CreateStartMenuShortcut { get; set; } = true;
        public bool AddToPath { get; set; } = false;
        public bool RegisterUninstallEntry { get; set; } = true;
        public List<RegistryWriteEntry> RegistryEntries { get; set; } = new List<RegistryWriteEntry>();
        public List<EnvironmentVariableEntry> EnvironmentVariables { get; set; } = new List<EnvironmentVariableEntry>();
    }

    public class DependencyRequirement
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = "RegistryValueExists";
        public string RegistryPath { get; set; } = string.Empty;
        public string RegistryValueName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string MinVersion { get; set; } = string.Empty;
        public string DownloadUrl { get; set; } = string.Empty;
        public bool AutoInstall { get; set; }
        public string InstallerPath { get; set; } = string.Empty;
        public string InstallerArguments { get; set; } = "/quiet /norestart";
        public bool IsRequired { get; set; } = true;

        public static List<DependencyRequirement> CreateDefault()
        {
            return new List<DependencyRequirement>
            {
                new DependencyRequirement
                {
                    Name = ".NET Runtime 8",
                    Type = "RegistryValueExists",
                    RegistryPath = @"SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App",
                    RegistryValueName = "8.0.0",
                    DownloadUrl = "https://dotnet.microsoft.com/download",
                    AutoInstall = false
                },
                new DependencyRequirement
                {
                    Name = "Visual C++ Redistributable",
                    Type = "RegistryKeyExists",
                    RegistryPath = @"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64",
                    DownloadUrl = "https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist",
                    AutoInstall = false
                },
                new DependencyRequirement
                {
                    Name = "Java Runtime",
                    Type = "RegistryKeyExists",
                    RegistryPath = @"SOFTWARE\JavaSoft\Java Runtime Environment",
                    DownloadUrl = "https://www.java.com/download",
                    AutoInstall = false
                }
            };
        }
    }

    public class RegistryWriteEntry
    {
        public string Hive { get; set; } = "HKCU";
        public string KeyPath { get; set; } = string.Empty;
        public string ValueName { get; set; } = string.Empty;
        public string ValueType { get; set; } = "String";
        public string ValueData { get; set; } = string.Empty;
    }

    public class EnvironmentVariableEntry
    {
        public string Name { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string Target { get; set; } = "User";
        public string Operation { get; set; } = "Set";
    }

    public class ServiceIntegrationConfiguration
    {
        public List<ServiceActionEntry> Actions { get; set; } = new List<ServiceActionEntry>();
    }

    public class ServiceActionEntry
    {
        public string ServiceName { get; set; } = string.Empty;
        public string Action { get; set; } = "Start";
        public string BinaryPath { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
    }

    public class ScriptingConfiguration
    {
        public string Engine { get; set; } = "CSharp";
        public string RuntimePath { get; set; } = string.Empty;
        public List<SetupScriptHook> Hooks { get; set; } = new List<SetupScriptHook>();
    }

    public class SetupScriptHook
    {
        public string Stage { get; set; } = "BeforeInstall";
        public string ScriptPath { get; set; } = string.Empty;
        public string InlineCode { get; set; } = string.Empty;
        public string Arguments { get; set; } = string.Empty;
    }

    public class CloudIntegrationConfiguration
    {
        public bool Enabled { get; set; }
        public string Provider { get; set; } = "AWS";
        public List<CloudPayloadEntry> Files { get; set; } = new List<CloudPayloadEntry>();
    }

    public class CloudPayloadEntry
    {
        public string TargetRoot { get; set; } = "InstallDir";
        public string RelativePath { get; set; } = string.Empty;
        public string DownloadUrl { get; set; } = string.Empty;
        public string Sha256 { get; set; } = string.Empty;
        public bool DownloadOnDemand { get; set; } = true;
    }

    public class ProjectOutputSettings
    {
        public List<OutputTargetConfiguration> Targets { get; set; } = new List<OutputTargetConfiguration>();

        public static ProjectOutputSettings CreateDefault()
        {
            return new ProjectOutputSettings
            {
                Targets = new List<OutputTargetConfiguration>
                {
                    new OutputTargetConfiguration { Type = "EXE", Enabled = true },
                    new OutputTargetConfiguration { Type = "MSI", Enabled = false },
                    new OutputTargetConfiguration { Type = "MSIX", Enabled = false },
                    new OutputTargetConfiguration { Type = "APPV", Enabled = false }
                }
            };
        }
    }

    public class OutputTargetConfiguration
    {
        public string Type { get; set; } = "EXE";
        public bool Enabled { get; set; } = true;
    }

    public class UpdaterConfiguration
    {
        public bool Enabled { get; set; }
        public string FeedUrl { get; set; } = string.Empty;
        public bool CheckOnStartup { get; set; } = true;
    }

    public class CiCdConfiguration
    {
        public bool EnableGitHubActions { get; set; }
        public bool EnableJenkins { get; set; }
        public bool EnableAzureDevOps { get; set; }
    }

    public class PluginConfiguration
    {
        public bool Enabled { get; set; }
        public List<string> PluginPaths { get; set; } = new List<string>();
    }

    public class LocalizationConfiguration
    {
        public bool EnableMultiLanguage { get; set; } = true;
        public List<string> SupportedLanguages { get; set; } = new List<string>();

        public static LocalizationConfiguration CreateDefault()
        {
            return new LocalizationConfiguration
            {
                SupportedLanguages = new List<string>
                {
                    "tr","en","de","fr","es","it","pt","nl","pl","cs","sk","sl","hu","ro","bg","hr","sr","bs","mk","el",
                    "ru","uk","be","lt","lv","et","fi","sv","no","da","is","ga","mt","sq","hy","ka","az","kk","uz","ky",
                    "zh-CN","zh-TW","ja","ko","vi","th","id","ms","hi","bn","ur","fa","ar"
                }
            };
        }
    }

    public class GamingExperienceConfiguration
    {
        public string ThemeName { get; set; } = "Default";
        public string ThemeMode { get; set; } = "Dark";
        public double ThemeOpacity { get; set; } = 1.0;
        public bool EnableCustomCss { get; set; }
        public string CustomCss { get; set; } = string.Empty;
        public ThemeAssetConfiguration ThemeAssets { get; set; } = new ThemeAssetConfiguration();
        public DynamicBackgroundConfiguration DynamicBackground { get; set; } = new DynamicBackgroundConfiguration();
        public ParticleEffectConfiguration Particles { get; set; } = new ParticleEffectConfiguration();
        public ThemedAudioConfiguration Audio { get; set; } = new ThemedAudioConfiguration();
        public RightClickDesignerConfiguration RightClickDesigner { get; set; } = new RightClickDesignerConfiguration();
        public HardwareRequirementConfiguration HardwareRequirement { get; set; } = new HardwareRequirementConfiguration();
        public MiniGameConfiguration MiniGame { get; set; } = new MiniGameConfiguration();
        public DiscordPresenceConfiguration DiscordPresence { get; set; } = new DiscordPresenceConfiguration();
        public Dictionary<string, string> ThemeTokenOverrides { get; set; } = new Dictionary<string, string>();
        public List<UiElementCustomization> ElementCustomizations { get; set; } = new List<UiElementCustomization>();
    }

    public class ThemeAssetConfiguration
    {
        public string ThemePackagePath { get; set; } = string.Empty;
        public string FontPackagePath { get; set; } = string.Empty;
        public string SkinPackagePath { get; set; } = string.Empty;
        public string EffectPackagePath { get; set; } = string.Empty;
        public string AudioPackagePath { get; set; } = string.Empty;
    }

    public class DynamicBackgroundConfiguration
    {
        public bool EnableVideoBackground { get; set; }
        public string VideoPath { get; set; } = string.Empty;
        public bool EnableParallax { get; set; }
        public double ParallaxStrength { get; set; } = 6;
    }

    public class ParticleEffectConfiguration
    {
        public bool Enabled { get; set; }
        public string Preset { get; set; } = "None";
        public int Density { get; set; } = 60;
    }

    public class ThemedAudioConfiguration
    {
        public bool EnableUiSound { get; set; }
        public string HoverSoundPath { get; set; } = string.Empty;
        public string ClickSoundPath { get; set; } = string.Empty;
        public string CompleteSoundPath { get; set; } = string.Empty;
    }

    public class RightClickDesignerConfiguration
    {
        public bool Enabled { get; set; } = true;
        public bool AllowButtonVisualSwap { get; set; } = true;
        public bool AllowActionAssign { get; set; } = true;
        public bool AllowLabelStyleEdit { get; set; } = true;
    }

    public class HardwareRequirementConfiguration
    {
        public bool Enabled { get; set; }
        public int MinCpuLogicalCores { get; set; } = 4;
        public int MinRamGb { get; set; } = 8;
        public int MinGpuDedicatedMb { get; set; } = 2048;
    }

    public class MiniGameConfiguration
    {
        public bool Enabled { get; set; }
        public int StartPercent { get; set; } = 10;
        public int EndPercent { get; set; } = 90;
        public string GameType { get; set; } = "Flappy";
    }

    public class DiscordPresenceConfiguration
    {
        public bool Enabled { get; set; }
        public string ApplicationId { get; set; } = string.Empty;
        public string PluginPath { get; set; } = string.Empty;
        public string StatusTemplate { get; set; } = "{PackageName} kuruluyor (%{Progress})";
    }

    public class UiElementCustomization
    {
        public string ElementKey { get; set; } = string.Empty;
        public string DisplayText { get; set; } = string.Empty;
        public string NormalVisualPath { get; set; } = string.Empty;
        public string HoverVisualPath { get; set; } = string.Empty;
        public string ClickVisualPath { get; set; } = string.Empty;
        public string ActionType { get; set; } = "None";
        public string ActionPayload { get; set; } = string.Empty;
        public string FontFamily { get; set; } = string.Empty;
        public double? FontSize { get; set; }
        public string Foreground { get; set; } = string.Empty;
        public string Shadow { get; set; } = string.Empty;
        public double? BackgroundOpacity { get; set; }
        public double? BorderOpacity { get; set; }
        public double? CornerRadius { get; set; }
        public string ButtonBackground { get; set; } = string.Empty;
        public string ButtonBorder { get; set; } = string.Empty;
        public string ButtonEffect { get; set; } = "None";
        public string ButtonEffectAccent { get; set; } = string.Empty;
    }
}
