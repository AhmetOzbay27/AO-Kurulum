using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using AOKurulum.Theme;
using AOKurulum.ViewModels;

namespace AOKurulum
{
    public partial class CreatorWindow : Window
    {
        private const string AllLayoutsSelectionTag = "AllLayouts";
        private CancellationTokenSource buildCancellationTokenSource;
        private readonly string defaultProfilePath;
        private InstallerLayout editableLayout = InstallerLayout.CreateDefault();
        private InstallerLayout layoutResizeBaseline;
        private double baselineWindowWidth;
        private double baselineWindowHeight;
        private bool isApplyingWindowSizeChange;
        private FrameworkElement draggingElement;
        private Point dragStartPoint;
        private double dragStartLeft;
        private double dragStartTop;
        private double dragStartWidth;
        private double dragStartHeight;
        private bool isPendingDragStart;
        private Point pendingDragStartPoint;
        private const double DragStartThreshold = 4;
        private readonly List<string> selectedLayoutKeys = new List<string>();
        private bool isAllLayoutsSelection;
        private string resizingDirection = "SE";
        private bool isResizeDragActive;
        private bool isGroupResizeActive;
        private Rect groupResizeStartBounds;
        private readonly Dictionary<string, LayoutSnapshot> groupResizeStartLayouts = new Dictionary<string, LayoutSnapshot>();
        private bool isGroupMoveActive;
        private readonly Dictionary<string, LayoutSnapshot> groupMoveStartLayouts = new Dictionary<string, LayoutSnapshot>();
        private bool isDrawingCrop;
        private bool isCropModeEnabled;
        private Point cropStartPoint;
        private BitmapSource designBackgroundBitmap;
        private bool suppressLayoutEvents;
        private bool suppressLayoutTargetComboSelectionChanged;
        private bool suppressAnchorSelectionEvents;
        private readonly Stack<string> undoLayoutStates = new Stack<string>();
        private readonly Stack<string> redoLayoutStates = new Stack<string>();
        private readonly Stack<(string Key, string OldText, string NewText)> undoTextActions = new Stack<(string, string, string)>();
        private readonly Stack<(string Key, string OldText, string NewText)> redoTextActions = new Stack<(string, string, string)>();
        private readonly Stack<string> undoFormStates = new Stack<string>();
        private readonly Stack<string> redoFormStates = new Stack<string>();
        private bool suppressFormStateCapture;
        private bool isMarqueeSelecting;
        private Point marqueeStartPoint;
        private readonly List<string> buildVerificationLines = new List<string>();
        private readonly Dictionary<string, UiElementCustomization> designElementCustomizations = new Dictionary<string, UiElementCustomization>(StringComparer.OrdinalIgnoreCase);
        private bool suppressLayerSelectionEvents;
        private const double SmartSnapThreshold = 6;
        private readonly CreatorDesignerStatusViewModel designerStatusViewModel = new CreatorDesignerStatusViewModel();
        private DateTime? buildStartedAtUtc;
        private readonly ThemeManager creatorThemeManager = ThemeManager.Load(Path.Combine(AppContext.BaseDirectory, "Themes", "theme-catalog.json"));
        private readonly Dictionary<string, string> additionalThemeTokenOverrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public CreatorWindow()
        {
            InitializeComponent();
            DataContext = designerStatusViewModel;
            designerStatusViewModel.CenterSelectionRequested += () => CenterLayoutsToCanvas(GetEffectiveSelectionKeys(), true, true);
            designerStatusViewModel.SelectAllRequested += () => SelectAllElements_Click(this, new RoutedEventArgs());
            designerStatusViewModel.ClearSelectionRequested += () => ClearSelection_Click(this, new RoutedEventArgs());
            designerStatusViewModel.AlignLeftRequested += () => AlignLeft_Click(this, new RoutedEventArgs());
            designerStatusViewModel.AlignRightRequested += () => AlignRight_Click(this, new RoutedEventArgs());
            designerStatusViewModel.AlignTopRequested += () => AlignTop_Click(this, new RoutedEventArgs());
            designerStatusViewModel.AlignBottomRequested += () => AlignBottom_Click(this, new RoutedEventArgs());
            designerStatusViewModel.AlignCenterXRequested += () => AlignCenterX_Click(this, new RoutedEventArgs());
            designerStatusViewModel.AlignCenterYRequested += () => AlignCenterY_Click(this, new RoutedEventArgs());
            designerStatusViewModel.DistributeHorizontalRequested += () => DistributeHorizontal_Click(this, new RoutedEventArgs());
            designerStatusViewModel.DistributeVerticalRequested += () => DistributeVertical_Click(this, new RoutedEventArgs());
            designerStatusViewModel.PropertyChanged += DesignerStatusViewModel_PropertyChanged;
            defaultProfilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AOKurulum", "creator-profile.json");
            packageNameText.Text = "Fallout 3 Türkçe Yama Kurulum";
            gameExeText.Text = "Fallout3.exe";
            outputDirectoryText.Text = AppContext.BaseDirectory;
            profileNameText.Text = "Varsayılan Profil";
            productNameText.Text = "AO Kurulum";
            publisherNameText.Text = "AO";
            versionText.Text = "1.0.0.0";
            supportUrlText.Text = "https://example.com/support";
            welcomeTitleText.Text = "Kuruluma Hoş Geldiniz";
            welcomeDescriptionText.Text = "Kurulum sihirbazı uygulamayı bilgisayarınıza yükleyecek.";
            timestampUrlText.Text = "http://timestamp.digicert.com";
            splashDurationText.Text = "2000";
            slideIntervalText.Text = "4000";
            slideCustomWidthText.Text = "1280";
            slideCustomHeightText.Text = "720";
            themeNameText.Text = "Default";
            parallaxStrengthText.Text = "6";
            particleDensityText.Text = "60";
            minCpuCoresText.Text = "4";
            minRamGbText.Text = "8";
            minGpuMbText.Text = "2048";
            miniGameStartPercentText.Text = "10";
            miniGameEndPercentText.Text = "90";
            discordStatusTemplateText.Text = "{PackageName} kuruluyor (%{Progress})";
            layoutJsonText.Text = JsonSerializer.Serialize(InstallerLayout.CreateDefault(), new JsonSerializerOptions { WriteIndented = true });
            gameSourceText.TextChanged += InputChanged;
            documentsSourceText.TextChanged += InputChanged;
            backgroundImageText.TextChanged += InputChanged;
            musicFileText.TextChanged += InputChanged;
            packageNameText.TextChanged += InputChanged;
            gameExeText.TextChanged += InputChanged;
            outputDirectoryText.TextChanged += InputChanged;
            profileNameText.TextChanged += InputChanged;
            companyNameText.TextChanged += InputChanged;
            productNameText.TextChanged += InputChanged;
            fileDescriptionText.TextChanged += InputChanged;
            versionText.TextChanged += InputChanged;
            publisherNameText.TextChanged += InputChanged;
            supportUrlText.TextChanged += InputChanged;
            appIconPathText.TextChanged += InputChanged;
            welcomeTitleText.TextChanged += InputChanged;
            welcomeDescriptionText.TextChanged += InputChanged;
            eulaRtfPathText.TextChanged += InputChanged;
            readmePathText.TextChanged += InputChanged;
            externalCompressorPathText.TextChanged += InputChanged;
            iconPathText.TextChanged += InputChanged;
            rcEditPathText.TextChanged += InputChanged;
            signToolPathText.TextChanged += InputChanged;
            signPfxPathText.TextChanged += InputChanged;
            timestampUrlText.TextChanged += InputChanged;
            layoutJsonText.TextChanged += InputChanged;
            windowWidthText.TextChanged += InputChanged;
            windowHeightText.TextChanged += InputChanged;
            splashImagePathText.TextChanged += InputChanged;
            splashDurationText.TextChanged += InputChanged;
            slideIntervalText.TextChanged += InputChanged;
            slideCustomWidthText.TextChanged += InputChanged;
            slideCustomHeightText.TextChanged += InputChanged;
            themeNameText.TextChanged += InputChanged;
            themeNameText.TextChanged += ThemeNameText_TextChanged;
            themePackagePathText.TextChanged += InputChanged;
            effectPackagePathText.TextChanged += InputChanged;
            fontPackagePathText.TextChanged += InputChanged;
            backgroundVideoPathText.TextChanged += InputChanged;
            parallaxStrengthText.TextChanged += InputChanged;
            particleDensityText.TextChanged += InputChanged;
            hoverSoundPathText.TextChanged += InputChanged;
            clickSoundPathText.TextChanged += InputChanged;
            completeSoundPathText.TextChanged += InputChanged;
            customCssText.TextChanged += InputChanged;
            minCpuCoresText.TextChanged += InputChanged;
            minRamGbText.TextChanged += InputChanged;
            minGpuMbText.TextChanged += InputChanged;
            miniGameStartPercentText.TextChanged += InputChanged;
            miniGameEndPercentText.TextChanged += InputChanged;
            discordApplicationIdText.TextChanged += InputChanged;
            discordStatusTemplateText.TextChanged += InputChanged;
            cropXText.TextChanged += InputChanged;
            cropYText.TextChanged += InputChanged;
            cropWidthText.TextChanged += InputChanged;
            cropHeightText.TextChanged += InputChanged;
            cropRotateText.TextChanged += InputChanged;
            enableCropCheck.Checked += WarnExeMissingCheck_Changed;
            enableCropCheck.Unchecked += WarnExeMissingCheck_Changed;
            compressionModeCombo.SelectionChanged += CompressionModeCombo_SelectionChanged;
            slideDisplayModeCombo.SelectionChanged += CompressionModeCombo_SelectionChanged;
            warnExeMissingCheck.Checked += WarnExeMissingCheck_Changed;
            warnExeMissingCheck.Unchecked += WarnExeMissingCheck_Changed;
            selfContainedCheck.Checked += WarnExeMissingCheck_Changed;
            selfContainedCheck.Unchecked += WarnExeMissingCheck_Changed;
            signEnableCheck.Checked += WarnExeMissingCheck_Changed;
            signEnableCheck.Unchecked += WarnExeMissingCheck_Changed;
            snapToGridCheck.Checked += WarnExeMissingCheck_Changed;
            snapToGridCheck.Unchecked += WarnExeMissingCheck_Changed;
            showGuidesCheck.Checked += WarnExeMissingCheck_Changed;
            showGuidesCheck.Unchecked += WarnExeMissingCheck_Changed;
            clickToCenterModeCheck.Checked += WarnExeMissingCheck_Changed;
            clickToCenterModeCheck.Unchecked += WarnExeMissingCheck_Changed;
            enableSplashCheck.Checked += WarnExeMissingCheck_Changed;
            enableSplashCheck.Unchecked += WarnExeMissingCheck_Changed;
            enableSlidesCheck.Checked += WarnExeMissingCheck_Changed;
            enableSlidesCheck.Unchecked += WarnExeMissingCheck_Changed;
            enableVideoBackgroundCheck.Checked += WarnExeMissingCheck_Changed;
            enableVideoBackgroundCheck.Unchecked += WarnExeMissingCheck_Changed;
            enableParallaxCheck.Checked += WarnExeMissingCheck_Changed;
            enableParallaxCheck.Unchecked += WarnExeMissingCheck_Changed;
            enableParticleCheck.Checked += WarnExeMissingCheck_Changed;
            enableParticleCheck.Unchecked += WarnExeMissingCheck_Changed;
            enableUiSoundsCheck.Checked += WarnExeMissingCheck_Changed;
            enableUiSoundsCheck.Unchecked += WarnExeMissingCheck_Changed;
            enableHardwareCheckCheck.Checked += WarnExeMissingCheck_Changed;
            enableHardwareCheckCheck.Unchecked += WarnExeMissingCheck_Changed;
            enableMiniGameCheck.Checked += WarnExeMissingCheck_Changed;
            enableMiniGameCheck.Unchecked += WarnExeMissingCheck_Changed;
            enableDiscordPresenceCheck.Checked += WarnExeMissingCheck_Changed;
            enableDiscordPresenceCheck.Unchecked += WarnExeMissingCheck_Changed;
            enableCustomCssCheck.Checked += WarnExeMissingCheck_Changed;
            enableCustomCssCheck.Unchecked += WarnExeMissingCheck_Changed;
            signEnableCheck.Checked += ConditionalVisibilityChanged;
            signEnableCheck.Unchecked += ConditionalVisibilityChanged;
            enableCustomCssCheck.Checked += ConditionalVisibilityChanged;
            enableCustomCssCheck.Unchecked += ConditionalVisibilityChanged;
            enableSlidesCheck.Checked += SlidePreviewSettingsChanged;
            enableSlidesCheck.Unchecked += SlidePreviewSettingsChanged;
            proportionalWindowScaleCheck.Checked += WarnExeMissingCheck_Changed;
            proportionalWindowScaleCheck.Unchecked += WarnExeMissingCheck_Changed;
            preflightEnableCheck.Checked += WarnExeMissingCheck_Changed;
            preflightEnableCheck.Unchecked += WarnExeMissingCheck_Changed;
            preflightDiskCheck.Checked += WarnExeMissingCheck_Changed;
            preflightDiskCheck.Unchecked += WarnExeMissingCheck_Changed;
            preflightPermissionCheck.Checked += WarnExeMissingCheck_Changed;
            preflightPermissionCheck.Unchecked += WarnExeMissingCheck_Changed;
            preflightExeCheck.Checked += WarnExeMissingCheck_Changed;
            preflightExeCheck.Unchecked += WarnExeMissingCheck_Changed;
            preflightMinDiskMbText.TextChanged += InputChanged;
            includePatternsText.TextChanged += InputChanged;
            excludePatternsText.TextChanged += InputChanged;
            enablePatternFilterCheck.Checked += WarnExeMissingCheck_Changed;
            enablePatternFilterCheck.Unchecked += WarnExeMissingCheck_Changed;
            requireEulaCheck.Checked += WarnExeMissingCheck_Changed;
            requireEulaCheck.Unchecked += WarnExeMissingCheck_Changed;
            launchAfterInstallDefaultCheck.Checked += WarnExeMissingCheck_Changed;
            launchAfterInstallDefaultCheck.Unchecked += WarnExeMissingCheck_Changed;
            openReadmeDefaultCheck.Checked += WarnExeMissingCheck_Changed;
            openReadmeDefaultCheck.Unchecked += WarnExeMissingCheck_Changed;
            installerLanguageCombo.SelectionChanged += CompressionModeCombo_SelectionChanged;
            createDesktopShortcutCheck.Checked += WarnExeMissingCheck_Changed;
            createDesktopShortcutCheck.Unchecked += WarnExeMissingCheck_Changed;
            createStartMenuShortcutCheck.Checked += WarnExeMissingCheck_Changed;
            createStartMenuShortcutCheck.Unchecked += WarnExeMissingCheck_Changed;
            addToPathCheck.Checked += WarnExeMissingCheck_Changed;
            addToPathCheck.Unchecked += WarnExeMissingCheck_Changed;
            registerUninstallCheck.Checked += WarnExeMissingCheck_Changed;
            registerUninstallCheck.Unchecked += WarnExeMissingCheck_Changed;
            architectureCombo.SelectionChanged += CompressionModeCombo_SelectionChanged;
            compressionAlgorithmCombo.SelectionChanged += CompressionModeCombo_SelectionChanged;
            compressionPresetCombo.SelectionChanged += CompressionModeCombo_SelectionChanged;
            particlePresetCombo.SelectionChanged += CompressionModeCombo_SelectionChanged;
            miniGameTypeCombo.SelectionChanged += CompressionModeCombo_SelectionChanged;
            componentModeCombo.SelectionChanged += CompressionModeCombo_SelectionChanged;
            conflictPolicyCombo.SelectionChanged += CompressionModeCombo_SelectionChanged;
            slideImagesList.SelectionChanged += SlideImagesList_SelectionChanged;
            LoadProfileIfExists(defaultProfilePath);
            if (layoutTargetCombo.SelectedIndex < 0)
                layoutTargetCombo.SelectedIndex = 1;
            InitializeFontFamilyCombo();
            InitializeLayoutEditor();
            InitializeButtonTextEditor();
            ApplyThemeOpacityPreview();
            UpdateSummary();
            UpdateUndoRedoButtons();
            RefreshLayerPanel();
            UpdateCropModeUi();
            UpdateConditionalVisibility();
            InitializeFormStateHistory();
            mainTabControl.SelectedItem = tabDesigner;
            designerPanelTabControl.SelectedItem = tabDesignerBackgroundMedia;
        }

        private void InitializeFontFamilyCombo()
        {
            layoutFontFamilyCombo.ItemsSource = Fonts.SystemFontFamilies.OrderBy(ff => ff.Source);
            layoutFontFamilyCombo.SelectedItem = Fonts.SystemFontFamilies.FirstOrDefault(ff => ff.Source == "Segoe UI") ?? Fonts.SystemFontFamilies.FirstOrDefault();
        }

        private void InitializeButtonTextEditor()
        {
            if (buttonTextTargetCombo != null)
            {
                buttonTextTargetCombo.SelectionChanged += ButtonTextTargetCombo_SelectionChanged;
            }
            if (buttonTextTargetCombo != null && buttonTextTargetCombo.Items.Count > 0)
            {
                buttonTextTargetCombo.SelectedIndex = 0;
            }
        }

        private void BrowseGameSource_Click(object sender, RoutedEventArgs e)
        {
            string selectedPath = SelectFolder(gameSourceText.Text);
            if (!string.IsNullOrWhiteSpace(selectedPath))
            {
                gameSourceText.Text = selectedPath;
                UpdateSummary();
            }
        }

        private void BrowseDocumentsSource_Click(object sender, RoutedEventArgs e)
        {
            string selectedPath = SelectFolder(documentsSourceText.Text);
            if (!string.IsNullOrWhiteSpace(selectedPath))
            {
                documentsSourceText.Text = selectedPath;
                UpdateSummary();
            }
        }

        private void BrowseOutputDirectory_Click(object sender, RoutedEventArgs e)
        {
            string selectedPath = SelectFolder(outputDirectoryText.Text);
            if (!string.IsNullOrWhiteSpace(selectedPath))
                outputDirectoryText.Text = selectedPath;
        }

        private void BrowseBackgroundImage_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Görsel Dosyaları|*.png;*.jpg;*.jpeg;*.bmp|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() == true)
            {
                backgroundImageText.Text = dialog.FileName;
                UpdateSummary();
            }
        }

        private void BrowseMusicFile_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Ses Dosyaları|*.wav;*.mp3|WAV Dosyaları|*.wav|MP3 Dosyaları|*.mp3|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() == true)
            {
                musicFileText.Text = dialog.FileName;
                UpdateSummary();
            }
        }

        private void BrowseIconPath_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Simge/Görsel Dosyaları|*.ico;*.png;*.jpg;*.jpeg;*.bmp;*.webp|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() == true)
                iconPathText.Text = dialog.FileName;
        }

        private void BrowseRcEditPath_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Çalıştırılabilir Dosyalar|*.exe|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() == true)
                rcEditPathText.Text = dialog.FileName;
        }

        private void BrowseAppIconPath_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Simge/Görsel Dosyaları|*.ico;*.png;*.jpg;*.jpeg;*.bmp;*.webp|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() == true)
                appIconPathText.Text = dialog.FileName;
        }

        private void BrowseEulaPath_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "RTF Dosyaları|*.rtf|Metin Dosyaları|*.txt|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() == true)
                eulaRtfPathText.Text = dialog.FileName;
        }

        private void BrowseReadmePath_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Benioku Dosyaları|*.txt;*.md;*.rtf|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() == true)
                readmePathText.Text = dialog.FileName;
        }

        private void BrowseExternalCompressorPath_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Çalıştırılabilir Dosyalar|*.exe|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() == true)
                externalCompressorPathText.Text = dialog.FileName;
        }

        private void BrowseSignToolPath_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Çalıştırılabilir Dosyalar|*.exe|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() == true)
                signToolPathText.Text = dialog.FileName;
        }

        private void BrowsePfxPath_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Sertifika Dosyaları|*.pfx|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() == true)
                signPfxPathText.Text = dialog.FileName;
        }

        private void BrowseSplashImagePath_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Görsel Dosyaları|*.png;*.jpg;*.jpeg;*.bmp;*.webp|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() == true)
                splashImagePathText.Text = dialog.FileName;
        }

        private void BrowseThemePackagePath_Click(object sender, RoutedEventArgs e)
        {
            BrowseIntoTextBox(themePackagePathText, "Tema Paketi|*.nexustheme;*.zip|Tüm Dosyalar|*.*");
        }

        private void BrowseEffectPackagePath_Click(object sender, RoutedEventArgs e)
        {
            BrowseIntoTextBox(effectPackagePathText, "Efekt Paketi|*.zip;*.json|Tüm Dosyalar|*.*");
        }

        private void BrowseFontPackagePath_Click(object sender, RoutedEventArgs e)
        {
            BrowseIntoTextBox(fontPackagePathText, "Yazi Tipi Paketi|*.zip;*.ttf;*.otf|Tum Dosyalar|*.*");
        }

        private void BrowseBackgroundVideoPath_Click(object sender, RoutedEventArgs e)
        {
            BrowseIntoTextBox(backgroundVideoPathText, "Video Dosyaları|*.mp4;*.wmv;*.avi;*.webm|Tüm Dosyalar|*.*");
        }

        private void BrowseHoverSoundPath_Click(object sender, RoutedEventArgs e)
        {
            BrowseIntoTextBox(hoverSoundPathText, "Ses Dosyaları|*.wav;*.mp3|Tüm Dosyalar|*.*");
        }

        private void BrowseClickSoundPath_Click(object sender, RoutedEventArgs e)
        {
            BrowseIntoTextBox(clickSoundPathText, "Ses Dosyaları|*.wav;*.mp3|Tüm Dosyalar|*.*");
        }

        private void BrowseCompleteSoundPath_Click(object sender, RoutedEventArgs e)
        {
            BrowseIntoTextBox(completeSoundPathText, "Ses Dosyaları|*.wav;*.mp3|Tüm Dosyalar|*.*");
        }

        private void ApplyThemePreset_Click(object sender, RoutedEventArgs e)
        {
            string preset = GetComboTag(themePresetCombo, "Default");
            ApplyThemePreset(preset);
            ApplyDesignThemePreview();
            RefreshDesignOverlay();
            UpdateSummary();
            SaveProfileToPath(defaultProfilePath);
        }

        private void ApplyThemePreset(string preset)
        {
            string normalized = string.IsNullOrWhiteSpace(preset) ? "Default" : preset.Trim();
            if (TryApplyPresetTemplateFromFile(normalized))
                return;

            ResetThemeTokenOverrides();

            if (string.Equals(normalized, "Cyberpunk", StringComparison.OrdinalIgnoreCase))
            {
                themeNameText.Text = "Cyberpunk Neon";
                enableVideoBackgroundCheck.IsChecked = true;
                enableParallaxCheck.IsChecked = true;
                parallaxStrengthText.Text = "8";
                enableParticleCheck.IsChecked = true;
                SetComboTag(particlePresetCombo, "CyberCodeRain", "None");
                particleDensityText.Text = "90";
                enableUiSoundsCheck.IsChecked = true;
                enableHardwareCheckCheck.IsChecked = true;
                enableDiscordPresenceCheck.IsChecked = true;
                enableMiniGameCheck.IsChecked = true;
                SetComboTag(miniGameTypeCombo, "Flappy", "Flappy");
                SetSelectedSlideEffect("SlideLeft");
                themeOpacitySlider.Value = 0.95;
                return;
            }

            if (string.Equals(normalized, "EpicFantasy", StringComparison.OrdinalIgnoreCase))
            {
                themeNameText.Text = "Epic Fantasy";
                enableVideoBackgroundCheck.IsChecked = false;
                enableParallaxCheck.IsChecked = true;
                parallaxStrengthText.Text = "5";
                enableParticleCheck.IsChecked = true;
                SetComboTag(particlePresetCombo, "FantasyDust", "None");
                particleDensityText.Text = "70";
                enableUiSoundsCheck.IsChecked = true;
                enableHardwareCheckCheck.IsChecked = false;
                enableDiscordPresenceCheck.IsChecked = false;
                enableMiniGameCheck.IsChecked = false;
                SetSelectedSlideEffect("Fade");
                themeOpacitySlider.Value = 0.93;
                return;
            }

            if (string.Equals(normalized, "CleanTech", StringComparison.OrdinalIgnoreCase))
            {
                themeNameText.Text = "Clean Tech";
                enableVideoBackgroundCheck.IsChecked = false;
                enableParallaxCheck.IsChecked = false;
                parallaxStrengthText.Text = "1";
                enableParticleCheck.IsChecked = false;
                SetComboTag(particlePresetCombo, "None", "None");
                particleDensityText.Text = "0";
                enableUiSoundsCheck.IsChecked = false;
                enableHardwareCheckCheck.IsChecked = false;
                enableDiscordPresenceCheck.IsChecked = false;
                enableMiniGameCheck.IsChecked = false;
                SetSelectedSlideEffect("None");
                themeOpacitySlider.Value = 1.0;
                return;
            }

            if (string.Equals(normalized, "CrimsonPulse", StringComparison.OrdinalIgnoreCase))
            {
                themeNameText.Text = "Crimson Pulse";
                enableVideoBackgroundCheck.IsChecked = false;
                enableParallaxCheck.IsChecked = true;
                parallaxStrengthText.Text = "7";
                enableParticleCheck.IsChecked = true;
                SetComboTag(particlePresetCombo, "FantasyDust", "None");
                particleDensityText.Text = "65";
                enableUiSoundsCheck.IsChecked = true;
                enableHardwareCheckCheck.IsChecked = true;
                enableDiscordPresenceCheck.IsChecked = true;
                enableMiniGameCheck.IsChecked = false;
                SetSelectedSlideEffect("Fade");
                themeOpacitySlider.Value = 0.9;
                return;
            }

            if (string.Equals(normalized, "EmeraldDusk", StringComparison.OrdinalIgnoreCase))
            {
                themeNameText.Text = "Emerald Dusk";
                enableVideoBackgroundCheck.IsChecked = false;
                enableParallaxCheck.IsChecked = true;
                parallaxStrengthText.Text = "4";
                enableParticleCheck.IsChecked = true;
                SetComboTag(particlePresetCombo, "Snow", "None");
                particleDensityText.Text = "45";
                enableUiSoundsCheck.IsChecked = false;
                enableHardwareCheckCheck.IsChecked = false;
                enableDiscordPresenceCheck.IsChecked = false;
                enableMiniGameCheck.IsChecked = false;
                SetSelectedSlideEffect("Fade");
                themeOpacitySlider.Value = 0.88;
                return;
            }

            if (string.Equals(normalized, "MidnightGlass", StringComparison.OrdinalIgnoreCase))
            {
                themeNameText.Text = "Midnight Glass";
                enableVideoBackgroundCheck.IsChecked = true;
                enableParallaxCheck.IsChecked = true;
                parallaxStrengthText.Text = "3";
                enableParticleCheck.IsChecked = false;
                SetComboTag(particlePresetCombo, "None", "None");
                particleDensityText.Text = "10";
                enableUiSoundsCheck.IsChecked = false;
                enableHardwareCheckCheck.IsChecked = false;
                enableDiscordPresenceCheck.IsChecked = false;
                enableMiniGameCheck.IsChecked = false;
                SetSelectedSlideEffect("None");
                themeOpacitySlider.Value = 0.78;
                return;
            }

            themeNameText.Text = "Default";
            enableVideoBackgroundCheck.IsChecked = false;
            enableParallaxCheck.IsChecked = true;
            parallaxStrengthText.Text = "6";
            enableParticleCheck.IsChecked = false;
            SetComboTag(particlePresetCombo, "None", "None");
            particleDensityText.Text = "60";
            enableUiSoundsCheck.IsChecked = false;
            enableHardwareCheckCheck.IsChecked = false;
            enableDiscordPresenceCheck.IsChecked = false;
            enableMiniGameCheck.IsChecked = false;
            SetSelectedSlideEffect("Fade");
            themeOpacitySlider.Value = 1.0;
        }

        private bool TryApplyPresetTemplateFromFile(string preset)
        {
            string templatePath = ResolvePresetTemplatePath(preset);
            if (string.IsNullOrWhiteSpace(templatePath) || !File.Exists(templatePath))
                return false;
            try
            {
                string json = File.ReadAllText(templatePath);
                ThemeTemplate template = JsonSerializer.Deserialize<ThemeTemplate>(
                    json,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true,
                        ReadCommentHandling = JsonCommentHandling.Skip,
                        AllowTrailingCommas = true
                    });
                if (template?.Gaming == null)
                    return false;
                bool hasTemplatePayload =
                    !string.IsNullOrWhiteSpace(template.Name) ||
                    (!string.IsNullOrWhiteSpace(template.Gaming.ThemeName) && !string.Equals(template.Gaming.ThemeName, "Default", StringComparison.OrdinalIgnoreCase)) ||
                    (template.Gaming.ElementCustomizations?.Count > 0) ||
                    !string.IsNullOrWhiteSpace(template.SlideEffect) ||
                    !string.IsNullOrWhiteSpace(template.ComponentMode);
                if (!hasTemplatePayload)
                    return false;
                ApplyGamingPresetConfiguration(template.Gaming, templatePath);
                ApplyTemplateUiConfiguration(template, templatePath);
                if (!string.IsNullOrWhiteSpace(template.Name))
                    themeNameText.Text = template.Name;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private string ResolvePresetTemplatePath(string preset)
        {
            string fileName = string.Empty;
            if (string.Equals(preset, "Cyberpunk", StringComparison.OrdinalIgnoreCase))
                fileName = "CyberpunkNeon.nexustheme";
            else if (string.Equals(preset, "EpicFantasy", StringComparison.OrdinalIgnoreCase))
                fileName = "EpicFantasy.nexustheme";
            else if (string.Equals(preset, "CleanTech", StringComparison.OrdinalIgnoreCase))
                fileName = "CleanTech.nexustheme";
            else if (string.Equals(preset, "WastelandClassic", StringComparison.OrdinalIgnoreCase))
                fileName = "WastelandClassic.nexustheme";
            else if (string.Equals(preset, "RetroTerminal", StringComparison.OrdinalIgnoreCase))
                fileName = "RetroTerminal.nexustheme";
            else if (string.Equals(preset, "ObsidianGold", StringComparison.OrdinalIgnoreCase))
                fileName = "ObsidianGold.nexustheme";
            else if (string.Equals(preset, "FrostByte", StringComparison.OrdinalIgnoreCase))
                fileName = "FrostByte.nexustheme";
            else if (string.Equals(preset, "CrimsonPulse", StringComparison.OrdinalIgnoreCase))
                fileName = "CrimsonPulse.nexustheme";
            else if (string.Equals(preset, "EmeraldDusk", StringComparison.OrdinalIgnoreCase))
                fileName = "EmeraldDusk.nexustheme";
            else if (string.Equals(preset, "MidnightGlass", StringComparison.OrdinalIgnoreCase))
                fileName = "MidnightGlass.nexustheme";
            else
                return string.Empty;

            string[] roots =
            {
                AppContext.BaseDirectory,
                Directory.GetCurrentDirectory(),
                Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppContext.BaseDirectory
            };
            foreach (string root in roots.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string direct = Path.Combine(root, "Themes", fileName);
                if (File.Exists(direct))
                    return direct;
                string parent = Path.GetFullPath(Path.Combine(root, "..", "..", "..", "..", "Themes", fileName));
                if (File.Exists(parent))
                    return parent;
            }
            return string.Empty;
        }

        private void ApplyGamingPresetConfiguration(GamingExperienceConfiguration presetGaming, string templatePath)
        {
            if (presetGaming == null)
                return;
            themeNameText.Text = presetGaming.ThemeName ?? string.Empty;
            themeOpacitySlider.Value = presetGaming.ThemeOpacity <= 0 ? 1 : Math.Max(0.35, Math.Min(1, presetGaming.ThemeOpacity));
            enableVideoBackgroundCheck.IsChecked = presetGaming.DynamicBackground?.EnableVideoBackground == true;
            backgroundVideoPathText.Text = ResolveThemeAssetPath(templatePath, presetGaming.DynamicBackground?.VideoPath);
            enableParallaxCheck.IsChecked = presetGaming.DynamicBackground?.EnableParallax == true;
            parallaxStrengthText.Text = (presetGaming.DynamicBackground?.ParallaxStrength ?? 6).ToString("0.##");
            enableParticleCheck.IsChecked = presetGaming.Particles?.Enabled == true;
            SetComboTag(particlePresetCombo, presetGaming.Particles?.Preset, "None");
            particleDensityText.Text = (presetGaming.Particles?.Density ?? 60).ToString();
            enableUiSoundsCheck.IsChecked = presetGaming.Audio?.EnableUiSound == true;
            hoverSoundPathText.Text = ResolveThemeAssetPath(templatePath, presetGaming.Audio?.HoverSoundPath);
            clickSoundPathText.Text = ResolveThemeAssetPath(templatePath, presetGaming.Audio?.ClickSoundPath);
            completeSoundPathText.Text = ResolveThemeAssetPath(templatePath, presetGaming.Audio?.CompleteSoundPath);
            enableHardwareCheckCheck.IsChecked = presetGaming.HardwareRequirement?.Enabled == true;
            minCpuCoresText.Text = (presetGaming.HardwareRequirement?.MinCpuLogicalCores ?? 4).ToString();
            minRamGbText.Text = (presetGaming.HardwareRequirement?.MinRamGb ?? 8).ToString();
            minGpuMbText.Text = (presetGaming.HardwareRequirement?.MinGpuDedicatedMb ?? 2048).ToString();
            enableMiniGameCheck.IsChecked = presetGaming.MiniGame?.Enabled == true;
            SetComboTag(miniGameTypeCombo, presetGaming.MiniGame?.GameType, "Flappy");
            miniGameStartPercentText.Text = (presetGaming.MiniGame?.StartPercent ?? 10).ToString();
            miniGameEndPercentText.Text = (presetGaming.MiniGame?.EndPercent ?? 90).ToString();
            enableDiscordPresenceCheck.IsChecked = presetGaming.DiscordPresence?.Enabled == true;
            discordApplicationIdText.Text = presetGaming.DiscordPresence?.ApplicationId ?? string.Empty;
            discordStatusTemplateText.Text = string.IsNullOrWhiteSpace(presetGaming.DiscordPresence?.StatusTemplate)
                ? "{PackageName} kuruluyor (%{Progress})"
                : presetGaming.DiscordPresence.StatusTemplate;

            designElementCustomizations.Clear();
            foreach (UiElementCustomization customization in presetGaming.ElementCustomizations ?? new List<UiElementCustomization>())
            {
                if (customization == null || string.IsNullOrWhiteSpace(customization.ElementKey))
                    continue;
                UiElementCustomization resolved = new UiElementCustomization
                {
                    ElementKey = customization.ElementKey,
                    DisplayText = customization.DisplayText,
                    NormalVisualPath = ResolveThemeAssetPath(templatePath, customization.NormalVisualPath),
                    HoverVisualPath = ResolveThemeAssetPath(templatePath, customization.HoverVisualPath),
                    ClickVisualPath = ResolveThemeAssetPath(templatePath, customization.ClickVisualPath),
                    ActionType = customization.ActionType,
                    ActionPayload = customization.ActionPayload,
                    FontFamily = customization.FontFamily,
                    FontSize = customization.FontSize,
                    Foreground = customization.Foreground,
                    Shadow = customization.Shadow,
                    BackgroundOpacity = customization.BackgroundOpacity,
                    BorderOpacity = customization.BorderOpacity,
                    CornerRadius = customization.CornerRadius,
                    ButtonBackground = customization.ButtonBackground,
                    ButtonBorder = customization.ButtonBorder,
                    ButtonEffect = customization.ButtonEffect,
                    ButtonEffectAccent = customization.ButtonEffectAccent
                };
                designElementCustomizations[resolved.ElementKey] = resolved;
                ApplyElementCustomizationToDesign(resolved);
            }
        }

        private void ApplyElementCustomizationToDesign(UiElementCustomization customization)
        {
            if (customization == null || string.IsNullOrWhiteSpace(customization.ElementKey))
                return;
            if (!string.IsNullOrWhiteSpace(customization.DisplayText))
                ApplyElementTextToDesign(customization.ElementKey, customization.DisplayText);

            FrameworkElement element = GetDesignElementByKey(customization.ElementKey);
            if (element == null)
                return;

            if (element is Border buttonBorder && IsButtonElementKey(customization.ElementKey))
                ApplyButtonCustomizationVisual(buttonBorder, customization);

            if (!string.IsNullOrWhiteSpace(customization.Foreground))
            {
                BrushConverter converter = new BrushConverter();
                object brush = converter.ConvertFromString(customization.Foreground);
                if (brush is Brush parsed)
                {
                    if (element is Border border && border.Child is TextBlock textBlock)
                        textBlock.Foreground = parsed;
                }
            }

            if (element is Border borderElement && borderElement.Child is TextBlock borderTextBlock)
            {
                if (!string.IsNullOrWhiteSpace(customization.FontFamily))
                    borderTextBlock.FontFamily = new FontFamily(customization.FontFamily);
                if (customization.FontSize.HasValue && customization.FontSize.Value > 0)
                    borderTextBlock.FontSize = customization.FontSize.Value;
            }
        }

        private void ApplyTemplateUiConfiguration(ThemeTemplate template, string templatePath)
        {
            if (template == null)
                return;
            if (!string.IsNullOrWhiteSpace(template.BackgroundImagePath))
                backgroundImageText.Text = ResolveThemeAssetPath(templatePath, template.BackgroundImagePath);
            if (template.Ui != null)
            {
                if (!string.IsNullOrWhiteSpace(template.Ui.WelcomeTitle))
                    welcomeTitleText.Text = template.Ui.WelcomeTitle;
                if (!string.IsNullOrWhiteSpace(template.Ui.WelcomeDescription))
                    welcomeDescriptionText.Text = template.Ui.WelcomeDescription;
            }
            if (!string.IsNullOrWhiteSpace(template.SlideEffect))
                SetSelectedSlideEffect(template.SlideEffect);
            if (!string.IsNullOrWhiteSpace(template.ComponentMode))
                SetComboTag(componentModeCombo, template.ComponentMode, "Full");
            if (template.SlideImages != null && template.SlideImages.Count > 0)
            {
                slideImagesList.Items.Clear();
                foreach (string image in template.SlideImages)
                {
                    string path = ResolveThemeAssetPath(templatePath, image);
                    if (!string.IsNullOrWhiteSpace(path))
                        slideImagesList.Items.Add(path);
                }
            }
        }

        private string ResolveThemeAssetPath(string templatePath, string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath))
                return string.Empty;
            if (Path.IsPathRooted(assetPath))
                return assetPath;
            string templateDirectory = Path.GetDirectoryName(templatePath) ?? AppContext.BaseDirectory;
            string combined = Path.GetFullPath(Path.Combine(templateDirectory, assetPath));
            return combined;
        }

        private void BrowseIntoTextBox(System.Windows.Controls.TextBox target, string filter)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = filter
            };
            if (dialog.ShowDialog() == true)
                target.Text = dialog.FileName;
        }

        private void AddSlideImages_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Görsel Dosyaları|*.png;*.jpg;*.jpeg;*.bmp;*.webp|Tüm Dosyalar|*.*",
                Multiselect = true
            };
            if (dialog.ShowDialog() != true)
                return;
            foreach (string fileName in dialog.FileNames)
            {
                if (!slideImagesList.Items.Contains(fileName))
                    slideImagesList.Items.Add(fileName);
            }
            RefreshDesignBackground();
            SaveProfileToPath(defaultProfilePath);
        }

        private void ClearSlideImages_Click(object sender, RoutedEventArgs e)
        {
            slideImagesList.Items.Clear();
            RefreshDesignBackground();
            SaveProfileToPath(defaultProfilePath);
        }

        private void SlideImagesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            RefreshDesignBackground();
        }

        private void SlidePreviewSettingsChanged(object sender, RoutedEventArgs e)
        {
            RefreshDesignBackground();
        }

        private void InitializeLayoutEditor()
        {
            LoadLayoutFromJson(layoutJsonText.Text);
            if (selectedLayoutKeys.Count == 0)
                selectedLayoutKeys.Add("InstallPathText");
            windowWidthText.Text = editableLayout.WindowWidth.ToString("0.##");
            windowHeightText.Text = editableLayout.WindowHeight.ToString("0.##");
            designZoomSlider.Value = Math.Max(designZoomSlider.Minimum, Math.Min(designZoomSlider.Maximum, editableLayout.DesignZoom));
            RefreshDesignBackground();
            RefreshDesignOverlay();
            SyncPropertyEditorsFromSelection();
            UpdateSelectionInfo();
        }

        private void DesignZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (designScaleTransform != null)
            {
                designScaleTransform.ScaleX = designZoomSlider.Value;
                designScaleTransform.ScaleY = designZoomSlider.Value;
            }
            else
            {
                designCanvas.LayoutTransform = new ScaleTransform(designZoomSlider.Value, designZoomSlider.Value);
            }

            if (editableLayout != null)
            {
                editableLayout.DesignZoom = designZoomSlider.Value;
                SyncLayoutJsonFromEditor();
            }
        }

        private void DesignCanvas_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                return;

            double wheelFactor = e.Delta > 0 ? 1.05 : 0.95;
            List<string> effectiveSelectionKeys = GetEffectiveSelectionKeys();
            bool allSelected = effectiveSelectionKeys.Count == GetAllLayoutKeys().Count;

            if (allSelected)
            {
                CaptureUndoState();
                ScaleLayouts(effectiveSelectionKeys, wheelFactor);
            }
            else
            {
                designZoomSlider.Value = Math.Max(designZoomSlider.Minimum, Math.Min(designZoomSlider.Maximum, designZoomSlider.Value * wheelFactor));
            }
            e.Handled = true;
        }

        private void DesignCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (isCropModeEnabled)
                return;
            if (e.OriginalSource is FrameworkElement originalElement && originalElement.Tag != null)
                return;
            if (e.OriginalSource == designMarqueeSelection || e.OriginalSource == designCropSelection)
                return;
            if (e.LeftButton != MouseButtonState.Pressed)
                return;

            isMarqueeSelecting = true;
            marqueeStartPoint = e.GetPosition(designCanvas);
            Canvas.SetLeft(designMarqueeSelection, marqueeStartPoint.X);
            Canvas.SetTop(designMarqueeSelection, marqueeStartPoint.Y);
            designMarqueeSelection.Width = 0;
            designMarqueeSelection.Height = 0;
            designMarqueeSelection.Visibility = Visibility.Visible;
            designCanvas.CaptureMouse();
            e.Handled = true;
        }

        private void DesignCanvas_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!isMarqueeSelecting || e.LeftButton != MouseButtonState.Pressed)
                return;
            Point currentPoint = e.GetPosition(designCanvas);
            double left = Math.Min(marqueeStartPoint.X, currentPoint.X);
            double top = Math.Min(marqueeStartPoint.Y, currentPoint.Y);
            double width = Math.Abs(currentPoint.X - marqueeStartPoint.X);
            double height = Math.Abs(currentPoint.Y - marqueeStartPoint.Y);
            Canvas.SetLeft(designMarqueeSelection, left);
            Canvas.SetTop(designMarqueeSelection, top);
            designMarqueeSelection.Width = width;
            designMarqueeSelection.Height = height;
        }

        private void DesignCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!isMarqueeSelecting)
                return;
            isMarqueeSelecting = false;
            if (designCanvas.IsMouseCaptured)
                designCanvas.ReleaseMouseCapture();

            Rect selectionRect = new Rect(
                Canvas.GetLeft(designMarqueeSelection),
                Canvas.GetTop(designMarqueeSelection),
                designMarqueeSelection.Width,
                designMarqueeSelection.Height);
            designMarqueeSelection.Visibility = Visibility.Collapsed;
            if (selectionRect.Width < 2 || selectionRect.Height < 2)
                return;

            bool additive = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            if (!additive)
                selectedLayoutKeys.Clear();

            foreach (var pair in GetDesignElementMap())
            {
                ControlLayout layout = GetLayoutByKey(pair.Key);
                if (layout == null || !layout.IsVisible)
                    continue;
                Rect elementRect = new Rect(layout.Left, layout.Top, Math.Max(1, layout.Width), Math.Max(1, layout.Height));
                if (selectionRect.IntersectsWith(elementRect) && !selectedLayoutKeys.Contains(pair.Key))
                    selectedLayoutKeys.Add(pair.Key);
            }

            if (!selectedLayoutKeys.Any())
                selectedLayoutKeys.Add("BackgroundImage");
            isAllLayoutsSelection = selectedLayoutKeys.Count == GetAllLayoutKeys().Count;
            HighlightSelectedElement();
            RefreshResizeHandlePosition();
            UpdateSelectionInfo();
            SyncPropertyEditorsFromSelection();
            RefreshLayerPanel();
        }

        private void DesignCanvas_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!TryResolveDesignKeyFromSource(e.OriginalSource as DependencyObject, out string key))
                return;
            SelectLayoutTargetByKey(key, false);
            ContextMenu menu = BuildDesignContextMenu(key);
            menu.PlacementTarget = designCanvas;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private bool TryResolveDesignKeyFromSource(DependencyObject source, out string key)
        {
            key = string.Empty;
            DependencyObject current = source;
            while (current != null)
            {
                if (current is FrameworkElement element && element.Tag != null)
                {
                    string tag = Convert.ToString(element.Tag) ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(tag) && GetLayoutByKey(tag) != null)
                    {
                        key = tag;
                        return true;
                    }
                }
                current = VisualTreeHelper.GetParent(current);
            }
            return false;
        }

        private ContextMenu BuildDesignContextMenu(string key)
        {
            ContextMenu menu = new ContextMenu();
            ApplyDesignContextMenuStyle(menu);
            bool isButton = IsButtonElementKey(key);
            bool isText = IsTextElementKey(key);
            UiElementCustomization customization = GetOrCreateCustomization(key);

            if (isButton || isText)
            {
                MenuItem changeText = new MenuItem { Header = "Metni Değiştir" };
                changeText.Click += (_, _) => ChangeElementText(key, customization);
                menu.Items.Add(changeText);
            }

            if (isButton)
            {
                MenuItem normalVisual = new MenuItem { Header = "Normal Görseli Değiştir" };
                normalVisual.Click += (_, _) => AssignElementVisual(key, customization, "Normal");
                menu.Items.Add(normalVisual);

                MenuItem hoverVisual = new MenuItem { Header = "Hover Görseli Değiştir" };
                hoverVisual.Click += (_, _) => AssignElementVisual(key, customization, "Hover");
                menu.Items.Add(hoverVisual);

                MenuItem clickVisual = new MenuItem { Header = "Click Görseli Değiştir" };
                clickVisual.Click += (_, _) => AssignElementVisual(key, customization, "Click");
                menu.Items.Add(clickVisual);

                MenuItem actionAssign = new MenuItem { Header = "Aksiyon Ata" };
                actionAssign.Click += (_, _) => AssignElementAction(customization);
                menu.Items.Add(actionAssign);
            }

            if (isText)
            {
                MenuItem fontChange = new MenuItem { Header = "Font Değiştir" };
                fontChange.Click += (_, _) => ChangeElementFont(key, customization);
                menu.Items.Add(fontChange);

                MenuItem colorChange = new MenuItem { Header = "Renk Değiştir" };
                colorChange.Click += (_, _) => ChangeElementColor(key, customization);
                menu.Items.Add(colorChange);
            }

            if (!menu.Items.OfType<object>().Any())
            {
                MenuItem info = new MenuItem { Header = "Bu öğe için düzenleme yok", IsEnabled = false };
                menu.Items.Add(info);
            }

            return menu;
        }

        private void ApplyDesignContextMenuStyle(ContextMenu menu)
        {
            if (menu == null)
                return;
            menu.Background = new SolidColorBrush(Color.FromRgb(24, 30, 38));
            menu.BorderBrush = new SolidColorBrush(Color.FromRgb(90, 122, 156));
            menu.Foreground = new SolidColorBrush(Color.FromRgb(234, 243, 255));
            menu.Padding = new Thickness(2);
            Style menuItemStyle = new Style(typeof(MenuItem));
            menuItemStyle.Setters.Add(new Setter(MenuItem.BackgroundProperty, Brushes.Transparent));
            menuItemStyle.Setters.Add(new Setter(MenuItem.ForegroundProperty, new SolidColorBrush(Color.FromRgb(234, 243, 255))));
            menuItemStyle.Setters.Add(new Setter(MenuItem.PaddingProperty, new Thickness(10, 6, 10, 6)));
            menuItemStyle.Setters.Add(new Setter(MenuItem.BorderThicknessProperty, new Thickness(0)));
            Trigger trigger = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
            trigger.Setters.Add(new Setter(MenuItem.BackgroundProperty, new SolidColorBrush(Color.FromRgb(48, 66, 90))));
            trigger.Setters.Add(new Setter(MenuItem.ForegroundProperty, new SolidColorBrush(Color.FromRgb(255, 255, 255))));
            menuItemStyle.Triggers.Add(trigger);
            menu.ItemContainerStyle = menuItemStyle;
        }

        private bool IsButtonElementKey(string key)
        {
            return string.Equals(key, "BrowseButton", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "StartButton", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "CancelButton", StringComparison.OrdinalIgnoreCase);
        }

        private bool IsTextElementKey(string key)
        {
            return string.Equals(key, "InstallPathText", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "ProgressPercentText", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "CurrentFileText", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "BrowseButton", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "StartButton", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "CancelButton", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "ComponentModeCombo", StringComparison.OrdinalIgnoreCase);
        }

        private UiElementCustomization GetOrCreateCustomization(string key)
        {
            if (designElementCustomizations.TryGetValue(key, out UiElementCustomization existing))
                return existing;
            UiElementCustomization created = new UiElementCustomization
            {
                ElementKey = key
            };
            designElementCustomizations[key] = created;
            return created;
        }

        private void ChangeElementText(string key, UiElementCustomization customization)
        {
            string current = ExtractElementDisplayText(key);
            string updated = PromptText("Metni Değiştir", "Yeni metin", current);
            if (updated == null || string.Equals(current, updated, StringComparison.Ordinal))
                return;

            customization.DisplayText = updated;
            ApplyElementTextToDesign(key, updated);
            CaptureTextUndoAction(key, current, updated);
            SaveProfileToPath(defaultProfilePath);
        }

        private string ExtractElementDisplayText(string key)
        {
            FrameworkElement element = GetDesignElementByKey(key);
            if (element is Border border && border.Child is TextBlock textBlock)
                return textBlock.Text;
            return string.Empty;
        }

        private void ApplyElementTextToDesign(string key, string text)
        {
            FrameworkElement element = GetDesignElementByKey(key);
            if (element is Border border && border.Child is TextBlock textBlock)
                textBlock.Text = text;
        }

        private void CaptureTextUndoAction(string key, string oldText, string newText)
        {
            undoTextActions.Push((key, oldText, newText));
            redoTextActions.Clear();
            UpdateUndoRedoButtons();
        }

        private void ButtonTextTargetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (buttonTextTargetCombo?.SelectedItem is ComboBoxItem item)
            {
                string key = Convert.ToString(item.Tag) ?? string.Empty;
                buttonTextValueText.Text = ExtractElementDisplayText(key);
            }
        }

        private void UpdateButtonTextEditorSelection(string key)
        {
            if (buttonTextTargetCombo == null || string.IsNullOrWhiteSpace(key))
                return;
            foreach (ComboBoxItem item in buttonTextTargetCombo.Items)
            {
                if (string.Equals(Convert.ToString(item.Tag), key, StringComparison.OrdinalIgnoreCase))
                {
                    buttonTextTargetCombo.SelectedItem = item;
                    buttonTextValueText.Text = ExtractElementDisplayText(key);
                    return;
                }
            }
            buttonTextTargetCombo.SelectedIndex = -1;
            buttonTextValueText.Text = string.Empty;
        }

        private void DeveloperChangeTextForSelectedElement(string key)
        {
            string current = ExtractElementDisplayText(key);
            string result = PromptText("Metni Değiştir", "Yeni buton metnini girin:", current);
            if (result == null || string.Equals(current, result, StringComparison.Ordinal))
                return;
            UiElementCustomization customization = GetOrCreateCustomization(key);
            customization.DisplayText = result;
            ApplyElementTextToDesign(key, result);
            CaptureTextUndoAction(key, current, result);
            designElementCustomizations[key] = customization;
            SaveProfileToPath(defaultProfilePath);
            UpdateButtonTextEditorSelection(key);
        }

        private void ButtonTextEditorSave_Click(object sender, RoutedEventArgs e)
        {
            if (buttonTextTargetCombo?.SelectedItem is ComboBoxItem item)
            {
                string key = Convert.ToString(item.Tag) ?? string.Empty;
                string newText = buttonTextValueText.Text.Trim();
                string oldText = ExtractElementDisplayText(key);
                if (string.Equals(oldText, newText, StringComparison.Ordinal))
                    return;

                UiElementCustomization customization = GetOrCreateCustomization(key);
                customization.DisplayText = newText;
                ApplyElementTextToDesign(key, newText);
                CaptureTextUndoAction(key, oldText, newText);
                SaveProfileToPath(defaultProfilePath);

                // Force Full save state in CPI + config object
                designElementCustomizations[key] = customization;
            }
        }

        private void ButtonTextEditorReset_Click(object sender, RoutedEventArgs e)
        {
            if (buttonTextTargetCombo?.SelectedItem is ComboBoxItem item)
            {
                string key = Convert.ToString(item.Tag) ?? string.Empty;
                string defaultText = GetDefaultElementText(key);
                buttonTextValueText.Text = defaultText;
            }
        }

        private string GetDefaultElementText(string key)
        {
            return key switch
            {
                "BrowseButton" => "Gözat",
                "StartButton" => "Başlat",
                "CancelButton" => "İptal",
                "InstallPathText" => @"D:\Seçilen\Kurulum\Yolu",
                "ComponentModeCombo" => "Tam Kurulum",
                "ProgressPercentText" => "100%",
                "CurrentFileText" => "Geçerli dosya",
                _ => string.Empty,
            };
        }

        private IEnumerable<string> GetSelectedButtonKeysForStyling()
        {
            return GetEffectiveSelectionKeys()
                .Where(IsButtonElementKey)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private IEnumerable<string> GetAllButtonKeys()
        {
            return new[] { "BrowseButton", "StartButton", "CancelButton" };
        }

        private double GetSelectedCornerRadiusValue()
        {
            if (themeButtonShapeCombo?.SelectedItem is ComboBoxItem item)
                return ParseDouble(Convert.ToString(item.Tag), 10);
            return 10;
        }

        private double ResolveCornerRadiusForElement(double requestedCornerRadius, FrameworkElement element)
        {
            if (requestedCornerRadius >= 999)
            {
                double width = element?.Width ?? 0;
                double height = element?.Height ?? 0;
                if (element != null)
                {
                    if (width <= 0 || double.IsNaN(width))
                        width = element.ActualWidth;
                    if (height <= 0 || double.IsNaN(height))
                        height = element.ActualHeight;
                }
                double baseSize = Math.Min(width, height);
                if (baseSize <= 0)
                    return 999;
                return Math.Round(baseSize / 2.0, 2);
            }
            return Math.Max(0, requestedCornerRadius);
        }

        private Brush ApplyOpacityToBrush(Brush source, double opacity)
        {
            double clampedOpacity = Math.Max(0, Math.Min(1, opacity));
            if (source is SolidColorBrush solidColorBrush)
            {
                Color color = solidColorBrush.Color;
                byte alpha = (byte)Math.Round(255 * clampedOpacity);
                return new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
            }
            Brush clone = source?.CloneCurrentValue();
            if (clone != null)
                clone.Opacity = clampedOpacity;
            return clone ?? new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * clampedOpacity), 0, 0, 0));
        }

        private string GetSelectedThemeButtonEffectTag()
        {
            if (themeButtonEffectCombo?.SelectedItem is ComboBoxItem item)
                return Convert.ToString(item.Tag) ?? "None";
            return "None";
        }

        private string NormalizeHexColor(string colorText, string fallback)
        {
            string candidate = string.IsNullOrWhiteSpace(colorText) ? fallback : colorText.Trim();
            if (string.IsNullOrWhiteSpace(candidate))
                candidate = "#FFFFFFFF";
            BrushConverter converter = new BrushConverter();
            try
            {
                object converted = converter.ConvertFromString(candidate);
                if (converted is SolidColorBrush solid)
                    return $"#{solid.Color.A:X2}{solid.Color.R:X2}{solid.Color.G:X2}{solid.Color.B:X2}";
            }
            catch
            {
            }
            return fallback;
        }

        private SolidColorBrush CreateSolidBrushFromHex(string colorText, string fallback)
        {
            string normalized = NormalizeHexColor(colorText, fallback);
            BrushConverter converter = new BrushConverter();
            try
            {
                object converted = converter.ConvertFromString(normalized);
                if (converted is SolidColorBrush solid)
                    return new SolidColorBrush(solid.Color);
            }
            catch
            {
            }
            object fallbackConverted = converter.ConvertFromString(fallback);
            if (fallbackConverted is SolidColorBrush fallbackSolid)
                return new SolidColorBrush(fallbackSolid.Color);
            return new SolidColorBrush(Colors.White);
        }

        private string ConvertBrushToHex(Brush brush, string fallback)
        {
            if (brush is SolidColorBrush solid)
                return $"#{solid.Color.A:X2}{solid.Color.R:X2}{solid.Color.G:X2}{solid.Color.B:X2}";
            return fallback;
        }

        private IEnumerable<string> ResolveColorTargetKeys()
        {
            string targetTag = themeButtonColorTargetCombo?.SelectedItem is ComboBoxItem item
                ? (Convert.ToString(item.Tag) ?? "Selected")
                : "Selected";
            if (string.Equals(targetTag, "Selected", StringComparison.OrdinalIgnoreCase))
            {
                List<string> selected = GetEffectiveSelectionKeys()
                    .Where(layoutKey => GetLayoutByKey(layoutKey) != null)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (selected.Count > 0)
                    return selected;
                return GetAllButtonKeys();
            }
            if (string.Equals(targetTag, "AllLayouts", StringComparison.OrdinalIgnoreCase))
                return GetAllLayoutKeys();
            if (GetLayoutByKey(targetTag) != null)
                return new[] { targetTag };
            return GetAllButtonKeys();
        }

        private string GetSelectedColorLayerTag()
        {
            if (themeButtonColorLayerCombo?.SelectedItem is ComboBoxItem item)
                return Convert.ToString(item.Tag) ?? "Background";
            return "Background";
        }

        private Color BlendColor(Color baseColor, Color target, double amount)
        {
            double t = Math.Max(0, Math.Min(1, amount));
            return Color.FromArgb(
                baseColor.A,
                (byte)Math.Round(baseColor.R + ((target.R - baseColor.R) * t)),
                (byte)Math.Round(baseColor.G + ((target.G - baseColor.G) * t)),
                (byte)Math.Round(baseColor.B + ((target.B - baseColor.B) * t)));
        }

        private void ApplyButtonCustomizationVisual(Border border, UiElementCustomization customization)
        {
            if (border == null || customization == null)
                return;

            string currentBackgroundHex = ConvertBrushToHex(border.Background, "#CC1F2733");
            string currentBorderHex = ConvertBrushToHex(border.BorderBrush, "#FF86A7C8");
            string backgroundHex = NormalizeHexColor(customization.ButtonBackground, currentBackgroundHex);
            string borderHex = NormalizeHexColor(customization.ButtonBorder, currentBorderHex);
            string accentHex = NormalizeHexColor(customization.ButtonEffectAccent, "#FF67D4FF");
            string effectTag = string.IsNullOrWhiteSpace(customization.ButtonEffect) ? "None" : customization.ButtonEffect;

            SolidColorBrush backgroundBrush = CreateSolidBrushFromHex(backgroundHex, "#CC1F2733");
            SolidColorBrush borderBrush = CreateSolidBrushFromHex(borderHex, "#FF86A7C8");
            SolidColorBrush accentBrush = CreateSolidBrushFromHex(accentHex, "#FF67D4FF");

            border.Background = backgroundBrush;
            border.BorderBrush = borderBrush;

            if (string.Equals(effectTag, "Gradient", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(effectTag, "Glass", StringComparison.OrdinalIgnoreCase))
            {
                Color top = string.Equals(effectTag, "Glass", StringComparison.OrdinalIgnoreCase)
                    ? BlendColor(backgroundBrush.Color, Colors.White, 0.45)
                    : BlendColor(backgroundBrush.Color, accentBrush.Color, 0.6);
                Color bottom = BlendColor(backgroundBrush.Color, Colors.Black, 0.25);
                border.Background = new LinearGradientBrush(top, bottom, 90);
            }

            if (border.Child is TextBlock textBlock && !string.IsNullOrWhiteSpace(customization.Foreground))
                textBlock.Foreground = ParsePreviewBrushOrDefault(customization.Foreground, textBlock.Foreground);

            if (customization.BackgroundOpacity.HasValue)
                border.Background = ApplyOpacityToBrush(border.Background, customization.BackgroundOpacity.Value);
            if (customization.BorderOpacity.HasValue)
                border.BorderBrush = ApplyOpacityToBrush(border.BorderBrush, customization.BorderOpacity.Value);
            if (customization.CornerRadius.HasValue)
                border.CornerRadius = new CornerRadius(customization.CornerRadius.Value);

            border.Effect = null;
            if (string.Equals(effectTag, "SoftGlow", StringComparison.OrdinalIgnoreCase))
            {
                border.Effect = new DropShadowEffect
                {
                    Color = accentBrush.Color,
                    BlurRadius = 14,
                    ShadowDepth = 0,
                    Opacity = 0.65
                };
            }
            else if (string.Equals(effectTag, "Neon", StringComparison.OrdinalIgnoreCase))
            {
                border.Effect = new DropShadowEffect
                {
                    Color = accentBrush.Color,
                    BlurRadius = 24,
                    ShadowDepth = 0,
                    Opacity = 0.9
                };
            }
        }

        private void ApplyThemeButtonColorToKeys(IEnumerable<string> keys, string colorText)
        {
            if (keys == null)
                return;
            List<string> targetKeys = keys
                .Where(layoutKey => GetLayoutByKey(layoutKey) != null)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (targetKeys.Count == 0)
                return;

            string layer = GetSelectedColorLayerTag();
            string normalized = NormalizeHexColor(colorText, "#FFFFFFFF");
            themeButtonCustomColorText.Text = normalized;

            foreach (string key in targetKeys)
            {
                if (GetDesignElementByKey(key) is not Border border)
                    continue;
                UiElementCustomization customization = GetOrCreateCustomization(key);
                if (string.Equals(layer, "Border", StringComparison.OrdinalIgnoreCase))
                    customization.ButtonBorder = normalized;
                else if (string.Equals(layer, "Text", StringComparison.OrdinalIgnoreCase))
                    customization.Foreground = normalized;
                else
                    customization.ButtonBackground = normalized;
                if (string.IsNullOrWhiteSpace(customization.ButtonEffect))
                    customization.ButtonEffect = GetSelectedThemeButtonEffectTag();
                if (string.IsNullOrWhiteSpace(customization.ButtonEffectAccent))
                    customization.ButtonEffectAccent = NormalizeHexColor(themeButtonEffectAccentText?.Text, "#FF67D4FF");
                designElementCustomizations[key] = customization;
                ApplyButtonCustomizationVisual(border, customization);
            }
            SaveProfileToPath(defaultProfilePath);
            ApplyDesignThemePreview();
            SyncLayoutJsonFromEditor();
        }

        private void ApplyThemeButtonStyleToKeys(IEnumerable<string> keys)
        {
            if (keys == null)
                return;
            List<string> targetKeys = keys.Where(IsButtonElementKey).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (targetKeys.Count == 0)
                return;

            double backgroundOpacity = Math.Max(0, Math.Min(1, themeButtonBackgroundOpacitySlider?.Value ?? 0.85));
            double borderOpacity = Math.Max(0, Math.Min(1, themeButtonBorderOpacitySlider?.Value ?? 1));
            double requestedCornerRadius = GetSelectedCornerRadiusValue();
            string effectTag = GetSelectedThemeButtonEffectTag();
            string effectAccent = NormalizeHexColor(themeButtonEffectAccentText?.Text, "#FF67D4FF");
            themeButtonEffectAccentText.Text = effectAccent;

            foreach (string key in targetKeys)
            {
                if (GetDesignElementByKey(key) is not Border designBorder)
                    continue;
                UiElementCustomization customization = GetOrCreateCustomization(key);
                customization.BackgroundOpacity = backgroundOpacity;
                customization.BorderOpacity = borderOpacity;
                customization.CornerRadius = ResolveCornerRadiusForElement(requestedCornerRadius, designBorder);
                customization.ButtonEffect = effectTag;
                customization.ButtonEffectAccent = effectAccent;
                if (string.IsNullOrWhiteSpace(customization.ButtonBackground))
                    customization.ButtonBackground = ConvertBrushToHex(designBorder.Background, "#CC1F2733");
                if (string.IsNullOrWhiteSpace(customization.ButtonBorder))
                    customization.ButtonBorder = ConvertBrushToHex(designBorder.BorderBrush, "#FF86A7C8");
                designElementCustomizations[key] = customization;
                ApplyButtonCustomizationVisual(designBorder, customization);
            }

            SaveProfileToPath(defaultProfilePath);
            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
        }

        private void ApplyThemeButtonStyleToSelection_Click(object sender, RoutedEventArgs e)
        {
            ApplyThemeButtonStyleToKeys(GetSelectedButtonKeysForStyling());
        }

        private void ApplyThemeButtonStyleToAll_Click(object sender, RoutedEventArgs e)
        {
            ApplyThemeButtonStyleToKeys(GetAllButtonKeys());
        }

        private void ResetColorMode_Click(object sender, RoutedEventArgs e)
        {
            string targetMode = GetComboTag(cleanModeTargetCombo, "Selected");
            List<string> keysToReset = string.Equals(targetMode, "AllLayouts", StringComparison.OrdinalIgnoreCase)
                ? GetAllLayoutKeys()
                : GetEffectiveSelectionKeys();

            if (keysToReset.Count == 0)
            {
                System.Windows.MessageBox.Show("Temizlenecek seçili öğe yok.", "Temizleme Modu", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            CaptureUndoState();
            ResetColorsForKeys(keysToReset);
            RefreshDesignOverlay();
            UpdateSelectionInfo();
            SaveProfileToPath(defaultProfilePath);
            System.Windows.MessageBox.Show($"{keysToReset.Count} öğenin renkleri ve stilleri sıfırlandı.", "Temizleme Başarılı", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ResetColorsForKeys(List<string> keys)
        {
            Brush resetBackground = new SolidColorBrush(Color.FromArgb(255, 31, 39, 51));
            Brush resetBorder = new SolidColorBrush(Color.FromArgb(255, 102, 153, 204));
            Brush resetForeground = new SolidColorBrush(Colors.White);

            foreach (string key in keys)
            {
                if (GetDesignElementByKey(key) is not Border border)
                    continue;

                designElementCustomizations.Remove(key);
                if (string.Equals(key, "BackgroundImage", StringComparison.OrdinalIgnoreCase))
                {
                    border.BorderBrush = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255));
                    border.BorderThickness = new Thickness(1);
                    border.Background = Brushes.Transparent;
                    border.CornerRadius = new CornerRadius(0);
                    border.Effect = null;
                    border.Opacity = 1;
                    continue;
                }

                border.Background = resetBackground;
                border.BorderBrush = resetBorder;
                border.BorderThickness = new Thickness(2);
                border.CornerRadius = new CornerRadius(0);
                border.Effect = null;
                border.Opacity = 1;
                if (border.Child is TextBlock textBlock)
                {
                    textBlock.Foreground = resetForeground;
                    textBlock.FontWeight = FontWeights.Normal;
                    textBlock.FontStyle = FontStyles.Normal;
                    textBlock.Opacity = 1;
                }
            }

            SyncLayoutJsonFromEditor();
        }

        private void RestoreDefaultButtonStyle(Border border, string backgroundHex, string borderHex, Brush textBrush)
        {
            border.Background = (Brush)new BrushConverter().ConvertFromString(backgroundHex);
            border.BorderBrush = (Brush)new BrushConverter().ConvertFromString(borderHex);
            if (border.Child is TextBlock textBlock)
                textBlock.Foreground = textBrush;
        }

        private void ThemeButtonPaletteColor_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not System.Windows.Controls.Button paletteButton)
                return;
            string colorHex = Convert.ToString(paletteButton.Tag) ?? "#FFFFFFFF";
            ApplyThemeButtonColorToKeys(ResolveColorTargetKeys(), colorHex);
        }

        private void ThemeButtonCustomColorApply_Click(object sender, RoutedEventArgs e)
        {
            string colorHex = themeButtonCustomColorText?.Text;
            ApplyThemeButtonColorToKeys(ResolveColorTargetKeys(), colorHex);
        }

        private void ThemeButtonColorWheel_Click(object sender, RoutedEventArgs e)
        {
            string initialHex = NormalizeHexColor(themeButtonCustomColorText?.Text, "#FF3B82F6");
            string selectedHex = ShowCircularColorPicker(initialHex);
            if (string.IsNullOrWhiteSpace(selectedHex))
                return;
            themeButtonCustomColorText.Text = selectedHex;
            ApplyThemeButtonColorToKeys(ResolveColorTargetKeys(), selectedHex);
        }

        private void ApplyThemeTokenBatch_Click(object sender, RoutedEventArgs e)
        {
            string group = GetComboTag(themeTokenBatchGroupCombo, "ButtonBackgrounds");
            RuntimeThemePalette basePalette = creatorThemeManager.ResolvePalette(themeNameText?.Text, GetSelectedThemeMode());
            string color = NormalizeHexColor(themeTokenBatchColorText?.Text, basePalette.PrimaryBackground);
            themeTokenBatchColorText.Text = color;

            IReadOnlyList<string> tokens = ResolveTokenGroup(group);
            foreach (string token in tokens)
                additionalThemeTokenOverrides[token] = color;

            if (group.Equals("ButtonBackgrounds", StringComparison.OrdinalIgnoreCase))
                themeButtonCustomColorText.Text = color;
            if (group.Equals("AccentSet", StringComparison.OrdinalIgnoreCase))
                themeButtonEffectAccentText.Text = color;

            ApplyDesignThemePreview();
            SaveProfileToPath(defaultProfilePath);
            SetThemeQualityStatus("INFO", $"Token grubu guncellendi: {group} ({tokens.Count} token)");
        }

        private static IReadOnlyList<string> ResolveTokenGroup(string group)
        {
            if (string.Equals(group, "ButtonBorders", StringComparison.OrdinalIgnoreCase))
                return new[] { "button.primary.border", "button.secondary.border" };
            if (string.Equals(group, "TextSet", StringComparison.OrdinalIgnoreCase))
                return new[] { "text.primary", "text.muted", "text.input" };
            if (string.Equals(group, "InputSurface", StringComparison.OrdinalIgnoreCase))
                return new[] { "surface.input.background", "surface.input.border" };
            if (string.Equals(group, "StatusSet", StringComparison.OrdinalIgnoreCase))
                return new[] { "status.success", "status.warning", "status.error" };
            if (string.Equals(group, "AccentSet", StringComparison.OrdinalIgnoreCase))
                return new[] { "text.accent", "button.primary.border" };
            return new[] { "button.primary.background", "button.secondary.background" };
        }

        private void ApplyThemeOpacityPreview()
        {
            double opacity = Math.Max(0.35, Math.Min(1, themeOpacitySlider?.Value ?? 1));
            if (designBackgroundImage != null)
                designBackgroundImage.Opacity = opacity;
            if (designSlidePreviewImage != null)
                designSlidePreviewImage.Opacity = opacity;
            ApplyDesignThemePreview();
            HighlightSelectedElement();
        }

        private sealed class PreviewThemePalette
        {
            public string SecondaryBackground { get; init; }
            public string SecondaryBorder { get; init; }
            public string PrimaryBackground { get; init; }
            public string PrimaryBorder { get; init; }
            public string InputBackground { get; init; }
            public string InputBorder { get; init; }
            public string InputForeground { get; init; }
            public string AccentForeground { get; init; }
            public string BodyForeground { get; init; }
            public string MutedForeground { get; init; }
            public string ProgressForeground { get; init; }
            public string ButtonForeground { get; init; }
            public string ErrorAccent { get; init; }
            public string WarningAccent { get; init; }
            public string SuccessAccent { get; init; }
        }

        private RuntimeThemePalette ResolveCreatorThemePalette(string themeName, string themeMode)
        {
            RuntimeThemePalette palette = creatorThemeManager.ResolvePalette(themeName, themeMode);
            Dictionary<string, string> overrides = BuildThemeTokenOverridesFromUi();
            if (overrides == null || overrides.Count == 0)
                return palette;

            string Resolve(string tokenKey, string fallback)
            {
                if (overrides.TryGetValue(tokenKey, out string value) && !string.IsNullOrWhiteSpace(value))
                    return value;
                return fallback;
            }

            return new RuntimeThemePalette
            {
                SecondaryBackground = Resolve("button.secondary.background", palette.SecondaryBackground),
                SecondaryBorder = Resolve("button.secondary.border", palette.SecondaryBorder),
                PrimaryBackground = Resolve("button.primary.background", palette.PrimaryBackground),
                PrimaryBorder = Resolve("button.primary.border", palette.PrimaryBorder),
                InputBackground = Resolve("surface.input.background", palette.InputBackground),
                InputBorder = Resolve("surface.input.border", palette.InputBorder),
                InputForeground = Resolve("text.input", palette.InputForeground),
                AccentForeground = Resolve("text.accent", palette.AccentForeground),
                BodyForeground = Resolve("text.primary", palette.BodyForeground),
                MutedForeground = Resolve("text.muted", palette.MutedForeground),
                ProgressForeground = Resolve("status.success", palette.ProgressForeground),
                ButtonForeground = Resolve("button.common.foreground", palette.ButtonForeground),
                ErrorAccent = Resolve("status.error", palette.ErrorAccent),
                WarningAccent = Resolve("status.warning", palette.WarningAccent),
                SuccessAccent = Resolve("status.success", palette.SuccessAccent)
            };
        }

        private PreviewThemePalette ResolvePreviewThemePalette(string themeName, string themeMode)
        {
            RuntimeThemePalette runtimePalette = ResolveCreatorThemePalette(themeName, themeMode);
            return new PreviewThemePalette
            {
                SecondaryBackground = runtimePalette.SecondaryBackground,
                SecondaryBorder = runtimePalette.SecondaryBorder,
                PrimaryBackground = runtimePalette.PrimaryBackground,
                PrimaryBorder = runtimePalette.PrimaryBorder,
                InputBackground = runtimePalette.InputBackground,
                InputBorder = runtimePalette.InputBorder,
                InputForeground = runtimePalette.InputForeground,
                AccentForeground = runtimePalette.AccentForeground,
                BodyForeground = runtimePalette.BodyForeground,
                MutedForeground = runtimePalette.MutedForeground,
                ProgressForeground = runtimePalette.ProgressForeground,
                ButtonForeground = runtimePalette.ButtonForeground,
                ErrorAccent = runtimePalette.ErrorAccent,
                WarningAccent = runtimePalette.WarningAccent,
                SuccessAccent = runtimePalette.SuccessAccent
            };
        }

        private Brush ParsePreviewBrushOrDefault(string colorText, Brush fallback)
        {
            if (string.IsNullOrWhiteSpace(colorText))
                return fallback;
            try
            {
                BrushConverter converter = new BrushConverter();
                object converted = converter.ConvertFromString(colorText);
                if (converted is Brush brush)
                    return brush;
            }
            catch
            {
            }
            return fallback;
        }

        private void ApplyPreviewBorderStyle(Border border, string backgroundHex, string borderHex, string foregroundHex, double themeOpacity)
        {
            if (border == null)
                return;
            border.Background = ApplyOpacityToBrush(ParsePreviewBrushOrDefault(backgroundHex, border.Background), themeOpacity);
            border.BorderBrush = ApplyOpacityToBrush(ParsePreviewBrushOrDefault(borderHex, border.BorderBrush), themeOpacity);
            if (border.Child is TextBlock textBlock)
                textBlock.Foreground = ParsePreviewBrushOrDefault(foregroundHex, textBlock.Foreground);
        }

        private void ApplyDesignThemePreview()
        {
            PreviewThemePalette palette = ResolvePreviewThemePalette(themeNameText?.Text, GetSelectedThemeMode());
            double themeOpacity = Math.Max(0.35, Math.Min(1, themeOpacitySlider?.Value ?? 1));

            ApplyPreviewBorderStyle(designInstallPathBox, palette.InputBackground, palette.InputBorder, palette.InputForeground, themeOpacity);
            ApplyPreviewBorderStyle(designComponentModeCombo, palette.InputBackground, palette.InputBorder, palette.InputForeground, themeOpacity);
            ApplyPreviewBorderStyle(designBrowseButton, palette.SecondaryBackground, palette.SecondaryBorder, palette.ButtonForeground, themeOpacity);
            ApplyPreviewBorderStyle(designCancelButton, palette.SecondaryBackground, palette.SecondaryBorder, palette.ButtonForeground, themeOpacity);
            ApplyPreviewBorderStyle(designStartButton, palette.PrimaryBackground, palette.PrimaryBorder, palette.ButtonForeground, themeOpacity);
            ApplyPreviewBorderStyle(designProgressBar, palette.InputBackground, palette.InputBorder, palette.ProgressForeground, themeOpacity);
            ApplyPreviewBorderStyle(designPercentText, palette.InputBackground, palette.InputBorder, palette.AccentForeground, themeOpacity);
            ApplyPreviewBorderStyle(designCurrentFileText, palette.InputBackground, palette.InputBorder, palette.BodyForeground, themeOpacity);

            foreach ((string key, FrameworkElement element) in GetDesignElementMap())
            {
                if (element is not Border border || !designElementCustomizations.TryGetValue(key, out UiElementCustomization customization))
                    continue;
                if (IsButtonElementKey(key))
                {
                    if (HasButtonStyleCustomization(customization))
                        ApplyButtonCustomizationVisual(border, customization);
                    continue;
                }
                if (!string.IsNullOrWhiteSpace(customization.Foreground) && border.Child is TextBlock textBlock)
                    textBlock.Foreground = ParsePreviewBrushOrDefault(customization.Foreground, textBlock.Foreground);
                if (customization.BackgroundOpacity.HasValue)
                    border.Background = ApplyOpacityToBrush(border.Background, customization.BackgroundOpacity.Value);
                if (customization.BorderOpacity.HasValue)
                    border.BorderBrush = ApplyOpacityToBrush(border.BorderBrush, customization.BorderOpacity.Value);
                if (customization.CornerRadius.HasValue)
                    border.CornerRadius = new CornerRadius(customization.CornerRadius.Value);
            }
        }

        private static bool HasButtonStyleCustomization(UiElementCustomization customization)
        {
            if (customization == null)
                return false;
            if (!string.IsNullOrWhiteSpace(customization.ButtonBackground))
                return true;
            if (!string.IsNullOrWhiteSpace(customization.ButtonBorder))
                return true;
            if (!string.IsNullOrWhiteSpace(customization.ButtonEffect) && !string.Equals(customization.ButtonEffect, "None", StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.IsNullOrWhiteSpace(customization.ButtonEffectAccent))
                return true;
            if (!string.IsNullOrWhiteSpace(customization.Foreground))
                return true;
            if (customization.BackgroundOpacity.HasValue || customization.BorderOpacity.HasValue || customization.CornerRadius.HasValue)
                return true;
            return false;
        }

        private void ThemeUiSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsLoaded)
                return;
            if (sender == themeOpacitySlider)
                ApplyThemeOpacityPreview();
            SaveProfileToPath(defaultProfilePath);
        }

        private void ThemeNameText_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded)
                return;
            ApplyDesignThemePreview();
        }

        private void ThemeModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded)
                return;
            ApplyDesignThemePreview();
            SaveProfileToPath(defaultProfilePath);
        }

        private void ThemeButtonShapeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded)
                return;
            SaveProfileToPath(defaultProfilePath);
        }

        private void AssignElementVisual(string key, UiElementCustomization customization, string state)
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Görsel Dosyaları|*.png;*.jpg;*.jpeg;*.bmp;*.webp|Tüm Dosyalar|*.*"
            };
            if (dialog.ShowDialog() != true)
                return;
            if (string.Equals(state, "Normal", StringComparison.OrdinalIgnoreCase))
                customization.NormalVisualPath = dialog.FileName;
            else if (string.Equals(state, "Hover", StringComparison.OrdinalIgnoreCase))
                customization.HoverVisualPath = dialog.FileName;
            else
                customization.ClickVisualPath = dialog.FileName;
            SaveProfileToPath(defaultProfilePath);
        }

        private void AssignElementAction(UiElementCustomization customization)
        {
            string current = string.IsNullOrWhiteSpace(customization.ActionType)
                ? "NextPage:Install"
                : customization.ActionType + ":" + customization.ActionPayload;
            string updated = PromptText("Aksiyon Ata", "Format: NextPage:Install veya OpenUrl:https://...", current);
            if (updated == null)
                return;
            string[] parts = updated.Split(':', 2);
            customization.ActionType = parts.Length > 0 ? parts[0].Trim() : "None";
            customization.ActionPayload = parts.Length > 1 ? parts[1].Trim() : string.Empty;
            SaveProfileToPath(defaultProfilePath);
        }

        private void ChangeElementFont(string key, UiElementCustomization customization)
        {
            string fontName = PromptText("Font", "Font adı", string.IsNullOrWhiteSpace(customization.FontFamily) ? "Segoe UI" : customization.FontFamily);
            if (fontName == null)
                return;
            string fontSizeText = PromptText("Font Boyutu", "Boyut", (customization.FontSize ?? 12).ToString("0.##"));
            if (fontSizeText == null)
                return;
            customization.FontFamily = fontName;
            customization.FontSize = ParseDouble(fontSizeText, 12);
            ControlLayout layout = GetLayoutByKey(key);
            if (layout != null)
            {
                layout.FontFamily = customization.FontFamily;
                layout.FontSize = customization.FontSize ?? layout.FontSize;
                RefreshDesignOverlay();
                SyncLayoutJsonFromEditor();
            }
            SaveProfileToPath(defaultProfilePath);
        }

        private void ChangeElementColor(string key, UiElementCustomization customization)
        {
            string current = string.IsNullOrWhiteSpace(customization.Foreground) ? "#FFFFFFFF" : customization.Foreground;
            string updated = PromptText("Renk", "Hex renk (#RRGGBB veya #AARRGGBB)", current);
            if (updated == null)
                return;
            customization.Foreground = updated;
            FrameworkElement element = GetDesignElementByKey(key);
            if (element is Border border && border.Child is TextBlock textBlock)
            {
                BrushConverter converter = new BrushConverter();
                object brush = converter.ConvertFromString(updated);
                if (brush is Brush parsed)
                    textBlock.Foreground = parsed;
            }
            SaveProfileToPath(defaultProfilePath);
        }

        private string PromptText(string title, string label, string defaultValue)
        {
            Window window = new Window
            {
                Title = title,
                Width = 420,
                Height = 170,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize
            };
            Grid grid = new Grid { Margin = new Thickness(12) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            TextBlock textBlock = new TextBlock { Text = label };
            System.Windows.Controls.TextBox textBox = new System.Windows.Controls.TextBox { Margin = new Thickness(0, 8, 0, 0), Text = defaultValue ?? string.Empty };
            DockPanel buttons = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            System.Windows.Controls.Button ok = new System.Windows.Controls.Button { Content = "Uygula", Width = 100, Margin = new Thickness(0, 0, 8, 0) };
            System.Windows.Controls.Button cancel = new System.Windows.Controls.Button { Content = "İptal", Width = 100 };
            ok.Click += (_, _) => { window.DialogResult = true; window.Close(); };
            cancel.Click += (_, _) => { window.DialogResult = false; window.Close(); };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            Grid.SetRow(textBlock, 0);
            Grid.SetRow(textBox, 1);
            Grid.SetRow(buttons, 2);
            grid.Children.Add(textBlock);
            grid.Children.Add(textBox);
            grid.Children.Add(buttons);
            window.Content = grid;
            bool? result = window.ShowDialog();
            return result == true ? textBox.Text : null;
        }

        private string ShowCircularColorPicker(string initialHex)
        {
            Color initial = CreateSolidBrushFromHex(initialHex, "#FF3B82F6").Color;
            RgbToHsv(initial, out double hue, out double saturation, out double value);
            const int wheelSize = 280;
            const double wheelRadius = wheelSize / 2.0;
            const double wheelInner = wheelRadius - 2;
            string pickedHex = null;

            Window window = new Window
            {
                Title = "Dairesel Renk Seçici",
                Width = 380,
                Height = 450,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize
            };

            Grid root = new Grid { Margin = new Thickness(12) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Canvas wheelCanvas = new Canvas { Width = wheelSize, Height = wheelSize };
            Image wheelImage = new Image
            {
                Width = wheelSize,
                Height = wheelSize,
                Source = BuildColorWheelBitmap(wheelSize)
            };
            System.Windows.Shapes.Ellipse marker = new System.Windows.Shapes.Ellipse
            {
                Width = 12,
                Height = 12,
                Stroke = Brushes.White,
                StrokeThickness = 2,
                Fill = Brushes.Transparent,
                IsHitTestVisible = false
            };
            wheelCanvas.Children.Add(wheelImage);
            wheelCanvas.Children.Add(marker);
            Grid.SetRow(wheelCanvas, 0);

            DockPanel valueRow = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            TextBlock valueLabel = new TextBlock { Text = "Parlaklık", Width = 80, VerticalAlignment = VerticalAlignment.Center };
            Slider valueSlider = new Slider { Minimum = 0, Maximum = 1, Value = value, TickFrequency = 0.01, IsSnapToTickEnabled = false };
            valueRow.Children.Add(valueLabel);
            valueRow.Children.Add(valueSlider);
            Grid.SetRow(valueRow, 1);

            DockPanel hexRow = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            Border preview = new Border
            {
                Width = 42,
                Height = 26,
                BorderBrush = new SolidColorBrush(Color.FromRgb(124, 142, 164)),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(initial),
                Margin = new Thickness(0, 0, 8, 0)
            };
            System.Windows.Controls.TextBox hexText = new System.Windows.Controls.TextBox { Text = NormalizeHexColor(initialHex, "#FF3B82F6"), Width = 170, Margin = new Thickness(0, 0, 8, 0) };
            System.Windows.Controls.Button hexApply = new System.Windows.Controls.Button { Content = "Hex Oku", Width = 90 };
            hexRow.Children.Add(preview);
            hexRow.Children.Add(hexText);
            hexRow.Children.Add(hexApply);
            Grid.SetRow(hexRow, 2);

            DockPanel buttons = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            System.Windows.Controls.Button ok = new System.Windows.Controls.Button { Content = "Uygula", Width = 110, Margin = new Thickness(0, 0, 8, 0) };
            System.Windows.Controls.Button cancel = new System.Windows.Controls.Button { Content = "İptal", Width = 110 };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            Grid.SetRow(buttons, 3);

            void updateMarker()
            {
                double r = saturation * wheelInner;
                double rad = hue * Math.PI / 180.0;
                double x = wheelRadius + (Math.Cos(rad) * r);
                double y = wheelRadius - (Math.Sin(rad) * r);
                Canvas.SetLeft(marker, x - marker.Width / 2);
                Canvas.SetTop(marker, y - marker.Height / 2);
            }

            void updatePreview()
            {
                Color c = HsvToColor(hue, saturation, valueSlider.Value);
                preview.Background = new SolidColorBrush(c);
                hexText.Text = $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
                pickedHex = hexText.Text;
            }

            bool captureWheel = false;
            void updateFromPoint(Point p)
            {
                double dx = p.X - wheelRadius;
                double dy = wheelRadius - p.Y;
                double r = Math.Sqrt((dx * dx) + (dy * dy));
                saturation = Math.Max(0, Math.Min(1, r / wheelInner));
                double raw = Math.Atan2(dy, dx) * 180.0 / Math.PI;
                if (raw < 0)
                    raw += 360;
                hue = raw;
                updateMarker();
                updatePreview();
            }

            wheelCanvas.MouseLeftButtonDown += (_, e) =>
            {
                captureWheel = true;
                wheelCanvas.CaptureMouse();
                updateFromPoint(e.GetPosition(wheelCanvas));
            };
            wheelCanvas.MouseMove += (_, e) =>
            {
                if (!captureWheel || e.LeftButton != MouseButtonState.Pressed)
                    return;
                updateFromPoint(e.GetPosition(wheelCanvas));
            };
            wheelCanvas.MouseLeftButtonUp += (_, _) =>
            {
                captureWheel = false;
                if (wheelCanvas.IsMouseCaptured)
                    wheelCanvas.ReleaseMouseCapture();
            };

            valueSlider.ValueChanged += (_, _) => updatePreview();
            hexApply.Click += (_, _) =>
            {
                Color parsed = CreateSolidBrushFromHex(hexText.Text, pickedHex ?? "#FF3B82F6").Color;
                RgbToHsv(parsed, out hue, out saturation, out double parsedValue);
                valueSlider.Value = parsedValue;
                updateMarker();
                updatePreview();
            };
            ok.Click += (_, _) =>
            {
                pickedHex = NormalizeHexColor(hexText.Text, pickedHex ?? "#FF3B82F6");
                window.DialogResult = true;
                window.Close();
            };
            cancel.Click += (_, _) =>
            {
                window.DialogResult = false;
                window.Close();
            };

            root.Children.Add(wheelCanvas);
            root.Children.Add(valueRow);
            root.Children.Add(hexRow);
            root.Children.Add(buttons);
            window.Content = root;

            updateMarker();
            updatePreview();
            bool? result = window.ShowDialog();
            return result == true ? NormalizeHexColor(pickedHex, "#FF3B82F6") : null;
        }

        private BitmapSource BuildColorWheelBitmap(int size)
        {
            int width = Math.Max(64, size);
            int height = width;
            int stride = width * 4;
            byte[] pixels = new byte[height * stride];
            double cx = width / 2.0;
            double cy = height / 2.0;
            double radius = width / 2.0 - 1;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    double dx = x - cx;
                    double dy = cy - y;
                    double dist = Math.Sqrt((dx * dx) + (dy * dy));
                    int index = (y * stride) + (x * 4);
                    if (dist > radius)
                    {
                        pixels[index + 3] = 0;
                        continue;
                    }
                    double sat = Math.Max(0, Math.Min(1, dist / radius));
                    double hue = Math.Atan2(dy, dx) * 180.0 / Math.PI;
                    if (hue < 0)
                        hue += 360;
                    Color c = HsvToColor(hue, sat, 1.0);
                    pixels[index] = c.B;
                    pixels[index + 1] = c.G;
                    pixels[index + 2] = c.R;
                    pixels[index + 3] = 255;
                }
            }

            return BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        }

        private Color HsvToColor(double hue, double saturation, double value)
        {
            double h = ((hue % 360) + 360) % 360;
            double s = Math.Max(0, Math.Min(1, saturation));
            double v = Math.Max(0, Math.Min(1, value));
            double c = v * s;
            double x = c * (1 - Math.Abs(((h / 60.0) % 2) - 1));
            double m = v - c;

            double r = 0;
            double g = 0;
            double b = 0;

            if (h < 60) { r = c; g = x; b = 0; }
            else if (h < 120) { r = x; g = c; b = 0; }
            else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; }
            else if (h < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }

            byte rb = (byte)Math.Round((r + m) * 255);
            byte gb = (byte)Math.Round((g + m) * 255);
            byte bb = (byte)Math.Round((b + m) * 255);
            return Color.FromArgb(255, rb, gb, bb);
        }

        private void RgbToHsv(Color color, out double hue, out double saturation, out double value)
        {
            double r = color.R / 255.0;
            double g = color.G / 255.0;
            double b = color.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;

            hue = 0;
            if (delta > 0)
            {
                if (Math.Abs(max - r) < double.Epsilon)
                    hue = 60 * (((g - b) / delta) % 6);
                else if (Math.Abs(max - g) < double.Epsilon)
                    hue = 60 * (((b - r) / delta) + 2);
                else
                    hue = 60 * (((r - g) / delta) + 4);
            }
            if (hue < 0)
                hue += 360;

            saturation = max <= 0 ? 0 : delta / max;
            value = max;
        }

        private void CreatorWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (Keyboard.FocusedElement is System.Windows.Controls.TextBox || Keyboard.FocusedElement is PasswordBox)
                return;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key == Key.Z)
            {
                Undo();
                e.Handled = true;
                return;
            }
            if ((Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key == Key.Y) ||
                (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && e.Key == Key.Z))
            {
                Redo();
                e.Handled = true;
                return;
            }
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key == Key.A)
            {
                SelectAllElements_Click(sender, new RoutedEventArgs());
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Up || e.Key == Key.Down || e.Key == Key.Left || e.Key == Key.Right)
            {
                double amount = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1;
                if (NudgeSelection(e.Key, amount))
                    e.Handled = true;
            }
        }

        private void Undo_Click(object sender, RoutedEventArgs e)
        {
            Undo();
        }

        private void Redo_Click(object sender, RoutedEventArgs e)
        {
            Redo();
        }

        private void CaptureUndoState()
        {
            string current = JsonSerializer.Serialize(editableLayout);
            if (undoLayoutStates.Count == 0 || undoLayoutStates.Peek() != current)
                undoLayoutStates.Push(current);
            redoLayoutStates.Clear();
            UpdateUndoRedoButtons();
        }

        private void Undo()
        {
            if (undoTextActions.Count > 0)
            {
                var action = undoTextActions.Pop();
                redoTextActions.Push(action);
                UiElementCustomization customization = GetOrCreateCustomization(action.Key);
                customization.DisplayText = action.OldText;
                ApplyElementTextToDesign(action.Key, action.OldText);
                if (buttonTextTargetCombo?.SelectedItem is ComboBoxItem selected && Convert.ToString(selected.Tag) == action.Key)
                    buttonTextValueText.Text = action.OldText;
                SaveProfileToPath(defaultProfilePath);
                UpdateUndoRedoButtons();
                return;
            }

            if (undoLayoutStates.Count == 0)
            {
                UndoFormState();
                return;
            }
            string current = JsonSerializer.Serialize(editableLayout);
            redoLayoutStates.Push(current);
            string previous = undoLayoutStates.Pop();
            LoadLayoutFromJson(previous);
            RefreshDesignOverlay();
            RefreshDesignBackground();
            SyncLayoutJsonFromEditor();
            SyncPropertyEditorsFromSelection();
            UpdateSummary();
            UpdateUndoRedoButtons();
        }

        private void Redo()
        {
            if (redoTextActions.Count > 0)
            {
                var action = redoTextActions.Pop();
                undoTextActions.Push(action);
                UiElementCustomization customization = GetOrCreateCustomization(action.Key);
                customization.DisplayText = action.NewText;
                ApplyElementTextToDesign(action.Key, action.NewText);
                if (buttonTextTargetCombo?.SelectedItem is ComboBoxItem selected && Convert.ToString(selected.Tag) == action.Key)
                    buttonTextValueText.Text = action.NewText;
                SaveProfileToPath(defaultProfilePath);
                UpdateUndoRedoButtons();
                return;
            }

            if (redoLayoutStates.Count == 0)
            {
                RedoFormState();
                return;
            }
            string current = JsonSerializer.Serialize(editableLayout);
            undoLayoutStates.Push(current);
            string next = redoLayoutStates.Pop();
            LoadLayoutFromJson(next);
            RefreshDesignOverlay();
            RefreshDesignBackground();
            SyncLayoutJsonFromEditor();
            SyncPropertyEditorsFromSelection();
            UpdateSummary();
            UpdateUndoRedoButtons();
        }

        private void UpdateUndoRedoButtons()
        {
            if (undoButton != null)
                undoButton.IsEnabled = undoLayoutStates.Count > 0 || undoTextActions.Count > 0 || undoFormStates.Count > 1;
            if (redoButton != null)
                redoButton.IsEnabled = redoLayoutStates.Count > 0 || redoTextActions.Count > 0 || redoFormStates.Count > 0;
        }

        private void InitializeFormStateHistory()
        {
            undoFormStates.Clear();
            redoFormStates.Clear();
            undoFormStates.Push(SerializeCurrentFormState());
            UpdateUndoRedoButtons();
        }

        private void CaptureFormStateSnapshot()
        {
            if (suppressFormStateCapture)
                return;
            string snapshot = SerializeCurrentFormState();
            if (undoFormStates.Count == 0 || !string.Equals(undoFormStates.Peek(), snapshot, StringComparison.Ordinal))
                undoFormStates.Push(snapshot);
            redoFormStates.Clear();
            UpdateUndoRedoButtons();
        }

        private string SerializeCurrentFormState()
        {
            CreatorProfile profile = BuildProfileFromUi();
            return JsonSerializer.Serialize(profile);
        }

        private void UndoFormState()
        {
            if (undoFormStates.Count <= 1)
                return;
            string current = undoFormStates.Pop();
            redoFormStates.Push(current);
            string previous = undoFormStates.Peek();
            ApplySerializedFormState(previous);
            UpdateUndoRedoButtons();
        }

        private void RedoFormState()
        {
            if (redoFormStates.Count == 0)
                return;
            string next = redoFormStates.Pop();
            if (undoFormStates.Count == 0 || !string.Equals(undoFormStates.Peek(), next, StringComparison.Ordinal))
                undoFormStates.Push(next);
            ApplySerializedFormState(next);
            UpdateUndoRedoButtons();
        }

        private void ApplySerializedFormState(string serializedState)
        {
            if (string.IsNullOrWhiteSpace(serializedState))
                return;
            CreatorProfile profile = JsonSerializer.Deserialize<CreatorProfile>(serializedState);
            if (profile == null)
                return;
            suppressFormStateCapture = true;
            try
            {
                ApplyProfile(profile);
            }
            finally
            {
                suppressFormStateCapture = false;
            }
        }

        private void LayoutTargetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressLayoutTargetComboSelectionChanged)
                return;
            string key = GetSelectedLayoutKey();
            if (string.Equals(key, AllLayoutsSelectionTag, StringComparison.OrdinalIgnoreCase))
            {
                selectedLayoutKeys.Clear();
                selectedLayoutKeys.AddRange(GetAllLayoutKeys());
                isAllLayoutsSelection = true;
            }
            else if (!string.IsNullOrWhiteSpace(key))
            {
                selectedLayoutKeys.Clear();
                selectedLayoutKeys.Add(key);
                isAllLayoutsSelection = false;
            }
            SyncPropertyEditorsFromSelection();
            HighlightSelectedElement();
            UpdateSelectionInfo();
        }

        private void ApplyLayoutValues_Click(object sender, RoutedEventArgs e)
        {
            CaptureUndoState();
            string key = GetSelectedLayoutKey();
            if (string.IsNullOrWhiteSpace(key))
                return;
            ControlLayout target = GetLayoutByKey(key);
            if (target == null)
                return;

            double vW = Math.Max(1.0, editableLayout?.WindowWidth ?? 1.0);
            double vH = Math.Max(1.0, editableLayout?.WindowHeight ?? 1.0);
            if (double.TryParse(layoutLeftText.Text, out double left))
                target.Left = Math.Max(0.0, Math.Min(1.0, left / vW));
            if (double.TryParse(layoutTopText.Text, out double top))
                target.Top = Math.Max(0.0, Math.Min(1.0, top / vH));
            if (double.TryParse(layoutWidthText.Text, out double width))
                target.Width = Math.Max(0.01, Math.Min(1.0, width / vW));
            if (double.TryParse(layoutHeightText.Text, out double height))
                target.Height = Math.Max(0.01, Math.Min(1.0, height / vH));
            if (double.TryParse(layoutFontText.Text, out double fontSize))
                target.FontSize = fontSize;

            if (layoutFontFamilyCombo.SelectedItem is FontFamily selectedFontFamily)
                target.FontFamily = selectedFontFamily.Source;
            if (anchorPresetCombo?.SelectedItem is ComboBoxItem selectedAnchor)
                target.AnchorPreset = Convert.ToString(selectedAnchor.Tag) ?? target.AnchorPreset;

            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
            UpdateSummary();
        }

        private void LayoutFontText_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (suppressLayoutEvents)
                return;
            ApplySelectedFontSettings();
        }

        private void LayoutFontText_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (sender is not System.Windows.Controls.TextBox fontTextBox)
                return;

            if (!double.TryParse(fontTextBox.Text, out double value))
                value = 10;

            value += e.Delta > 0 ? 1 : -1;
            value = Math.Max(1, value);
            fontTextBox.Text = value.ToString("0");
            e.Handled = true;
        }

        private void DesignCanvas_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (designScaleTransform == null)
                return;

            const double zoomStep = 0.1;
            const double minScale = 0.2;
            const double maxScale = 4.0;

            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                List<string> selectionKeys = GetEffectiveSelectionKeys()
                    .Where(layoutKey => GetLayoutByKey(layoutKey) != null)
                    .Distinct()
                    .ToList();

                if (selectionKeys.Count > 0)
                {
                    CaptureUndoState();
                    double factor = e.Delta > 0 ? 1.05 : 0.95;
                    ScaleLayouts(selectionKeys, factor);
                    e.Handled = true;
                    return;
                }
            }

            double newScale = designScaleTransform.ScaleX + (e.Delta > 0 ? zoomStep : -zoomStep);
            newScale = Math.Max(minScale, Math.Min(maxScale, newScale));
            if (Math.Abs(newScale - designScaleTransform.ScaleX) > double.Epsilon)
            {
                designScaleTransform.ScaleX = newScale;
                designScaleTransform.ScaleY = newScale;
                e.Handled = true;
            }
        }

        private void LayoutFontFamilyCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressLayoutEvents)
                return;
            ApplySelectedFontSettings();
        }

        private void ApplySelectedFontSettings()
        {
            if (selectedLayoutKeys.Count == 0)
                return;

            if (!double.TryParse(layoutFontText.Text, out double fontSize))
                fontSize = 12;

            string fontFamily = "Segoe UI";
            if (layoutFontFamilyCombo.SelectedItem is FontFamily selectedFontFamily)
                fontFamily = selectedFontFamily.Source;

            bool changed = false;
            foreach (string key in selectedLayoutKeys.Where(k => !string.Equals(k, AllLayoutsSelectionTag, StringComparison.OrdinalIgnoreCase)))
            {
                ControlLayout target = GetLayoutByKey(key);
                if (target == null)
                    continue;
                target.FontSize = fontSize;
                target.FontFamily = fontFamily;
                changed = true;
            }

            if (!changed)
                return;

            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
            UpdateSummary();
        }

        private void ApplyWindowSize_Click(object sender, RoutedEventArgs e)
        {
            CaptureUndoState();
            double oldWidth = Math.Max(1, editableLayout.WindowWidth);
            double oldHeight = Math.Max(1, editableLayout.WindowHeight);
            double newWidth = Math.Max(320, ParseDouble(windowWidthText.Text, editableLayout.WindowWidth));
            double newHeight = Math.Max(320, ParseDouble(windowHeightText.Text, editableLayout.WindowHeight));

            isApplyingWindowSizeChange = true;
            if (proportionalWindowScaleCheck.IsChecked == true)
                ApplyWindowSizeScaling(oldWidth, oldHeight, newWidth, newHeight);

            editableLayout.WindowWidth = newWidth;
            editableLayout.WindowHeight = newHeight;
            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
            UpdateSummary();
            isApplyingWindowSizeChange = false;
        }

        private void ResetLayoutToDefault_Click(object sender, RoutedEventArgs e)
        {
            CaptureUndoState();
            editableLayout = InstallerLayout.CreateDefault();
            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
            SyncPropertyEditorsFromSelection();
            CaptureLayoutBaseline();
        }

        private void DesignElement_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not FrameworkElement element)
                return;
            if (IsResizeHandle(element))
                return;
            string key = Convert.ToString(element.Tag) ?? string.Empty;

            if (e.ClickCount == 2)
            {
                // Çift tıklama: doğrudan metin düzenleyici aç
                SelectLayoutTargetByKey(key, false);
                DeveloperChangeTextForSelectedElement(key);
                e.Handled = true;
                return;
            }
            ControlLayout selectedLayout = GetLayoutByKey(key);
            if (selectedLayout == null || selectedLayout.IsLocked || !selectedLayout.IsVisible)
                return;
            if (isDrawingCrop && key == "BackgroundImage")
            {
                cropStartPoint = e.GetPosition(designCanvas);
                Canvas.SetLeft(designCropSelection, cropStartPoint.X);
                Canvas.SetTop(designCropSelection, cropStartPoint.Y);
                designCropSelection.Width = 0;
                designCropSelection.Height = 0;
                designCropSelection.Visibility = Visibility.Visible;
                element.CaptureMouse();
                return;
            }
            if (key == "BackgroundImage" && TryGetResizeDirectionFromElementEdge(element, e.GetPosition(element), out string edgeDirection))
            {
                BeginResizeOperation(edgeDirection, e, element);
                return;
            }
            isPendingDragStart = false;

            // Ana canvas üzerinde drag için mouse capture
            if (!element.IsMouseCaptured)
                element.CaptureMouse();
            if (!designCanvas.IsMouseCaptured)
                designCanvas.CaptureMouse();

            bool multiSelect = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            if (multiSelect)
            {
                SelectLayoutTargetByKey(key, true, false);
                if (element.IsMouseCaptured)
                    element.ReleaseMouseCapture();
                if (designCanvas.IsMouseCaptured)
                    designCanvas.ReleaseMouseCapture();
                draggingElement = null;
                isPendingDragStart = false;
                isGroupMoveActive = false;
                groupMoveStartLayouts.Clear();
                HideGuides();
                RefreshLayerPanel();
                e.Handled = true;
                return;
            }
            if (isAllLayoutsSelection)
            {
                // Ctrl+A sonrası tüm öğeler seçildiyse, tek tıklamayla seçimi daraltma; tüm seçili halde üstte sürükleme yapabilmek için
                // mevcut multi seçimi koru (group move modu aktif olur).
                // isAllLayoutsSelection halini koru.
            }
            else
            {
                if (!selectedLayoutKeys.Contains(key))
                {
                    selectedLayoutKeys.Clear();
                    selectedLayoutKeys.Add(key);
                }
                isAllLayoutsSelection = false;
            }
            List<string> effectiveKeys = GetEffectiveSelectionKeys().Where(layoutKey => GetLayoutByKey(layoutKey) != null).Distinct().ToList();
            if (effectiveKeys.Count > 1)
            {
                isGroupMoveActive = true;
                groupMoveStartLayouts.Clear();
                foreach (string selectedKey in effectiveKeys)
                {
                    ControlLayout layout = GetLayoutByKey(selectedKey);
                    FrameworkElement designElement = GetDesignElementByKey(selectedKey);
                    if (layout == null)
                        continue;

                    double startLeft = 0.0;
                    double startTop = 0.0;
                    double startWidth = layout.Width;
                    double startHeight = layout.Height;

                    if (designElement != null)
                    {
                        startLeft = Canvas.GetLeft(designElement);
                        if (double.IsNaN(startLeft)) startLeft = 0.0;
                        startTop = Canvas.GetTop(designElement);
                        if (double.IsNaN(startTop)) startTop = 0.0;
                        startWidth = designElement.Width;
                        startHeight = designElement.Height;
                    }

                    groupMoveStartLayouts[selectedKey] = new LayoutSnapshot
                    {
                        Left = startLeft,
                        Top = startTop,
                        Width = startWidth,
                        Height = startHeight,
                        FontSize = layout.FontSize
                    };
                }
            }
            else
            {
                isGroupMoveActive = false;
                groupMoveStartLayouts.Clear();
            }

            SelectLayoutTargetByKey(key, multiSelect);
            if (designerStatusViewModel.ClickToCenterMode && !multiSelect)
            {
                CenterLayoutsToCanvas(new[] { key }, true, true);
                e.Handled = true;
                return;
            }
            draggingElement = null;
            isPendingDragStart = true;
            pendingDragStartPoint = e.GetPosition(designCanvas);
            dragStartPoint = pendingDragStartPoint;
            dragStartLeft = Canvas.GetLeft(element);
            dragStartTop = Canvas.GetTop(element);
            if (double.IsNaN(dragStartLeft))
                dragStartLeft = 0;
            if (double.IsNaN(dragStartTop))
                dragStartTop = 0;
            element.CaptureMouse();
            RefreshLayerPanel();
            e.Handled = true;
        }

        private void DesignElement_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (isDrawingCrop && sender is FrameworkElement cropElement && cropElement.IsMouseCaptured && draggingElement == null)
            {
                Point currentPoint = e.GetPosition(designCanvas);
                double cropLeft = Math.Min(cropStartPoint.X, currentPoint.X);
                double cropTop = Math.Min(cropStartPoint.Y, currentPoint.Y);
                double width = Math.Abs(currentPoint.X - cropStartPoint.X);
                double height = Math.Abs(currentPoint.Y - cropStartPoint.Y);
                Canvas.SetLeft(designCropSelection, cropLeft);
                Canvas.SetTop(designCropSelection, cropTop);
                designCropSelection.Width = width;
                designCropSelection.Height = height;
                return;
            }
            if (isResizeDragActive && sender is FrameworkElement resizeElement && resizeElement.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
            {
                ProcessResizeDrag(e.GetPosition(designCanvas));
                return;
            }
            if (isPendingDragStart && sender is FrameworkElement pendingElement && pendingElement.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
            {
                Point pendingCurrent = e.GetPosition(designCanvas);
                double pendingDx = pendingCurrent.X - pendingDragStartPoint.X;
                double pendingDy = pendingCurrent.Y - pendingDragStartPoint.Y;
                if (Math.Abs(pendingDx) < DragStartThreshold && Math.Abs(pendingDy) < DragStartThreshold)
                    return;
                isPendingDragStart = false;
                draggingElement = pendingElement;
                dragStartPoint = pendingDragStartPoint;
                dragStartLeft = Canvas.GetLeft(pendingElement);
                dragStartTop = Canvas.GetTop(pendingElement);
                if (double.IsNaN(dragStartLeft))
                    dragStartLeft = 0;
                if (double.IsNaN(dragStartTop))
                    dragStartTop = 0;
                CaptureUndoState();
            }
            if (isGroupMoveActive && !isPendingDragStart && sender is FrameworkElement moveElement && moveElement.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
            {
                ProcessGroupMoveDrag(e.GetPosition(designCanvas));
                return;
            }
            if (draggingElement == null || e.LeftButton != MouseButtonState.Pressed)
                return;

            Point current = e.GetPosition(designCanvas);
            double dx = current.X - dragStartPoint.X;
            double dy = current.Y - dragStartPoint.Y;

            if (isGroupMoveActive && groupMoveStartLayouts.Count > 0)
            {
                double canvasW = Math.Max(1.0, designCanvas.ActualWidth > 0 ? designCanvas.ActualWidth : designCanvas.Width);
                double canvasH = Math.Max(1.0, designCanvas.ActualHeight > 0 ? designCanvas.ActualHeight : designCanvas.Height);

                foreach (var pair in groupMoveStartLayouts)
                {
                    ControlLayout layout = GetLayoutByKey(pair.Key);
                    if (layout == null)
                        continue;

                    double newLeftPx = SnapValue(pair.Value.Left + dx);
                    double newTopPx = SnapValue(pair.Value.Top + dy);

                    layout.Left = Math.Max(0.0, Math.Min(1.0, newLeftPx / canvasW));
                    layout.Top = Math.Max(0.0, Math.Min(1.0, newTopPx / canvasH));
                }
                RefreshDesignOverlay();
                SyncPropertyEditorsFromSelection();
                return;
            }

            double left = SnapValue(dragStartLeft + dx);
            double top = SnapValue(dragStartTop + dy);
            double currentWidth = draggingElement.Width;
            double currentHeight = draggingElement.Height;
            string activeKey = Convert.ToString(draggingElement.Tag) ?? string.Empty;
            
            if (TryApplySmartSnap(activeKey, currentWidth, currentHeight, left, top, out double snappedLeft, out double snappedTop, out double snappedWidth, out double snappedHeight, out double? guideX, out double? guideY, out double? guideWidth, out double? guideHeight))
            {
                left = snappedLeft;
                top = snappedTop;
                currentWidth = snappedWidth;
                currentHeight = snappedHeight;
                UpdateGuides(guideX, guideY, guideWidth, guideHeight, left, top, currentWidth, currentHeight);
            }
            else
            {
                // Snap yok ama yine de elemanın kılavuzlarını gösterelim
                UpdateGuides(null, null, null, null, left, top, currentWidth, currentHeight);
            }

            Canvas.SetLeft(draggingElement, left);
            Canvas.SetTop(draggingElement, top);
            UpdateLayoutFromDesignElement(draggingElement);
            SyncPropertyEditorsFromSelection();
            e.Handled = true;
        }

        private void DesignElement_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (isDrawingCrop && sender is FrameworkElement cropElement && cropElement.IsMouseCaptured && draggingElement == null)
            {
                cropElement.ReleaseMouseCapture();
                ApplyCropSelectionFromCanvas();
                isDrawingCrop = false;
                drawCropButton.Content = "Canvas'ta Kırp Çiz";
                return;
            }
            if (isResizeDragActive && sender is FrameworkElement resizeElement && resizeElement.IsMouseCaptured)
            {
                resizeElement.ReleaseMouseCapture();
                EndResizeOperation();
                e.Handled = true;
                return;
            }
            if (isGroupMoveActive && sender is FrameworkElement moveElement && moveElement.IsMouseCaptured)
            {
                moveElement.ReleaseMouseCapture();
                if (!isPendingDragStart)
                    EndGroupMoveOperation();
                e.Handled = true;
                return;
            }
            if (isPendingDragStart && sender is FrameworkElement pendingElementRelease)
            {
                pendingElementRelease.ReleaseMouseCapture();
                if (designCanvas.IsMouseCaptured)
                    designCanvas.ReleaseMouseCapture();
                isPendingDragStart = false;
                draggingElement = null;
                HideGuides();
                e.Handled = true;
                return;
            }
            if (draggingElement == null)
            {
                if (designCanvas.IsMouseCaptured)
                    designCanvas.ReleaseMouseCapture();
                e.Handled = true;
                return;
            }
            draggingElement.ReleaseMouseCapture();
            if (designCanvas.IsMouseCaptured)
                designCanvas.ReleaseMouseCapture();
            UpdateLayoutFromDesignElement(draggingElement);
            draggingElement = null;
            HideGuides();
            SyncLayoutJsonFromEditor();
            UpdateSummary();
            e.Handled = true;
        }

        private void ResizeHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not FrameworkElement handle)
                return;
            string direction = Convert.ToString(handle.Tag) ?? "SE";
            BeginResizeOperation(direction, e, handle);
        }

        private void BeginResizeOperation(string direction, MouseButtonEventArgs e, FrameworkElement captureElement)
        {
            string selectedKey = GetSelectedLayoutKey();
            ControlLayout selectedLayout = GetLayoutByKey(selectedKey);
            if (selectedLayout != null && selectedLayout.IsLocked)
                return;
            CaptureUndoState();
            resizingDirection = string.IsNullOrWhiteSpace(direction) ? "SE" : direction;
            isResizeDragActive = true;
            dragStartPoint = e.GetPosition(designCanvas);

            List<string> resizeKeys = GetEffectiveSelectionKeys().Where(layoutKey => GetLayoutByKey(layoutKey) != null).Distinct().ToList();
            string activeSelectionKey = GetSelectedLayoutKey();
            // Arka plan seçiliyken toplu boyutlandırma davranışı kaldırıldı. Sadece arka plan boyutlandırılır.
            // Eğer başka bir nesne seçiliyse ve Shift ile toplu seçim yapılmışsa, toplu boyutlandırma devam eder.
            if (resizeKeys.Count > 1 && TryGetSelectionBounds(resizeKeys, out Rect bounds))
            {
                isGroupResizeActive = true;
                groupResizeStartBounds = bounds;
                groupResizeStartLayouts.Clear();
                foreach (string resizeKey in resizeKeys)
                {
                    FrameworkElement layoutElement = GetDesignElementByKey(resizeKey);
                    if (layoutElement == null)
                        continue;
                    double startLeft = Canvas.GetLeft(layoutElement);
                    if (double.IsNaN(startLeft)) startLeft = 0.0;
                    double startTop = Canvas.GetTop(layoutElement);
                    if (double.IsNaN(startTop)) startTop = 0.0;
                    groupResizeStartLayouts[resizeKey] = new LayoutSnapshot
                    {
                        Left = startLeft,
                        Top = startTop,
                        Width = layoutElement.Width,
                        Height = layoutElement.Height,
                        FontSize = GetLayoutByKey(resizeKey)?.FontSize ?? 0
                    };
                }
                draggingElement = null;
                captureElement.CaptureMouse();
                e.Handled = true;
                return;
            }

            string key = GetSelectedLayoutKey();
            FrameworkElement targetElement = GetDesignElementByKey(key);
            if (targetElement == null)
                return;
            draggingElement = targetElement;
            dragStartLeft = Canvas.GetLeft(targetElement);
            dragStartTop = Canvas.GetTop(targetElement);
            dragStartWidth = targetElement.Width;
            dragStartHeight = targetElement.Height;
            captureElement.CaptureMouse();
            e.Handled = true;
        }

        private void ResizeHandle_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (sender is not FrameworkElement handle || !handle.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed)
                return;
            ProcessResizeDrag(e.GetPosition(designCanvas));
        }

        private void ResizeHandle_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is not FrameworkElement handle || !handle.IsMouseCaptured)
                return;
            handle.ReleaseMouseCapture();
            EndResizeOperation();
            e.Handled = true;
        }

        private void ProcessResizeDrag(Point currentPoint)
        {
            double dx = currentPoint.X - dragStartPoint.X;
            double dy = currentPoint.Y - dragStartPoint.Y;

            if (isGroupResizeActive && groupResizeStartLayouts.Count > 1)
            {
                Rect newBounds = ComputeResizedBounds(groupResizeStartBounds, resizingDirection, dx, dy);
                ApplyGroupResize(newBounds);
                RefreshDesignOverlay();
                SyncPropertyEditorsFromSelection();
                return;
            }

            if (draggingElement == null)
                return;
            double newLeft = dragStartLeft;
            double newTop = dragStartTop;
            double newWidth = dragStartWidth;
            double newHeight = dragStartHeight;

            if (resizingDirection.Contains("E"))
                newWidth = Math.Max(10, SnapValue(dragStartWidth + dx));
            if (resizingDirection.Contains("S"))
                newHeight = Math.Max(10, SnapValue(dragStartHeight + dy));
            if (resizingDirection.Contains("W"))
            {
                newWidth = Math.Max(10, SnapValue(dragStartWidth - dx));
                newLeft = SnapValue(dragStartLeft + (dragStartWidth - newWidth));
            }
            if (resizingDirection.Contains("N"))
            {
                newHeight = Math.Max(10, SnapValue(dragStartHeight - dy));
                newTop = SnapValue(dragStartTop + (dragStartHeight - newHeight));
            }

            string activeKey = Convert.ToString(draggingElement.Tag) ?? string.Empty;
            if (TryApplySmartSnap(activeKey, newWidth, newHeight, newLeft, newTop, out double snappedLeft, out double snappedTop, out double snappedWidth, out double snappedHeight, out double? guideX, out double? guideY, out double? guideWidth, out double? guideHeight))
            {
                newLeft = snappedLeft;
                newTop = snappedTop;
                newWidth = snappedWidth;
                newHeight = snappedHeight;
                UpdateGuides(guideX, guideY, guideWidth, guideHeight, newLeft, newTop, newWidth, newHeight);
            }
            else
            {
                // Snap yok ama yine de elemanın kılavuzlarını gösterelim
                UpdateGuides(null, null, null, null, newLeft, newTop, newWidth, newHeight);
            }

            draggingElement.Width = newWidth;
            draggingElement.Height = newHeight;
            Canvas.SetLeft(draggingElement, newLeft);
            Canvas.SetTop(draggingElement, newTop);
            UpdateLayoutFromDesignElement(draggingElement);
            RefreshResizeHandlePosition();
            SyncPropertyEditorsFromSelection();
        }

        private void EndResizeOperation()
        {
            isResizeDragActive = false;
            isGroupResizeActive = false;
            groupResizeStartLayouts.Clear();
            draggingElement = null;
            SyncLayoutJsonFromEditor();
            UpdateSummary();
        }

        private void ProcessGroupMoveDrag(Point currentPoint)
        {
            if (groupMoveStartLayouts.Count == 0)
                return;

            double dx = currentPoint.X - dragStartPoint.X;
            double dy = currentPoint.Y - dragStartPoint.Y;
            double adjustedDx = dx;
            double adjustedDy = dy;
            if (snapToGridCheck.IsChecked == true)
            {
                adjustedDx = dx; // grid snapping is optional for group; keep exact (or adapt by individual snap)
                adjustedDy = dy;
            }

            double canvasW = Math.Max(1.0, designCanvas.Width);
            double canvasH = Math.Max(1.0, designCanvas.Height);

            foreach (var pair in groupMoveStartLayouts)
            {
                ControlLayout layout = GetLayoutByKey(pair.Key);
                if (layout == null)
                    continue;

                double startLeftPx = pair.Value.Left;
                double startTopPx = pair.Value.Top;

                double newLeftPx = startLeftPx + adjustedDx;
                double newTopPx = startTopPx + adjustedDy;

                layout.Left = Math.Max(0.0, Math.Min(1.0, newLeftPx / canvasW));
                layout.Top = Math.Max(0.0, Math.Min(1.0, newTopPx / canvasH));

                // Width / Height stay as normalized values to preserve face
                if (layout.Width == 0 || layout.Width > 1)
                    layout.Width = Math.Max(0.01, pair.Value.Width / canvasW);
                if (layout.Height == 0 || layout.Height > 1)
                    layout.Height = Math.Max(0.01, pair.Value.Height / canvasH);
            }

            RefreshDesignOverlay();
            SyncPropertyEditorsFromSelection();
        }

        private void EndGroupMoveOperation()
        {
            isGroupMoveActive = false;
            groupMoveStartLayouts.Clear();
            draggingElement = null;
            HideGuides();
            SyncLayoutJsonFromEditor();
            UpdateSummary();
        }

        private bool TryGetResizeDirectionFromElementEdge(FrameworkElement element, Point point, out string direction)
        {
            direction = string.Empty;
            if (element == null || element.Width <= 0 || element.Height <= 0)
                return false;

            const double edgeThreshold = 12;
            bool nearLeft = point.X <= edgeThreshold;
            bool nearRight = point.X >= element.Width - edgeThreshold;
            bool nearTop = point.Y <= edgeThreshold;
            bool nearBottom = point.Y >= element.Height - edgeThreshold;

            if (!nearLeft && !nearRight && !nearTop && !nearBottom)
                return false;

            if (nearTop)
                direction += "N";
            else if (nearBottom)
                direction += "S";
            if (nearRight)
                direction += "E";
            else if (nearLeft)
                direction += "W";

            if (string.IsNullOrWhiteSpace(direction))
                direction = "SE";
            return true;
        }

        private void RefreshDesignBackground()
        {
            string path = backgroundImageText.Text.Trim();
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.EndInit();
                designBackgroundBitmap = bitmap;
                designBackgroundImage.Source = bitmap;
                designBackgroundImage.Stretch = UiLayoutMath.ResolveBackgroundStretchMode(editableLayout?.BackgroundStretchMode);
                ApplyDesignBackgroundCropClip();
            }
            else
            {
                designBackgroundBitmap = null;
                designBackgroundImage.Source = null;
                designBackgroundImage.Clip = null;
            }
            designBackgroundImage.RenderTransformOrigin = new Point(0.5, 0.5);
            designBackgroundImage.RenderTransform = new RotateTransform(editableLayout?.BackgroundCrop?.RotationAngle ?? 0);
            RefreshSlidePreviewBackground();
        }

        private void RefreshSlidePreviewBackground()
        {
            if (enableSlidesCheck.IsChecked != true)
            {
                designSlidePreviewImage.Source = null;
                designSlidePreviewImage.Visibility = Visibility.Collapsed;
                return;
            }

            string selectedSlidePath = Convert.ToString(slideImagesList.SelectedItem) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(selectedSlidePath) || !File.Exists(selectedSlidePath))
            {
                selectedSlidePath = slideImagesList.Items.Cast<object>()
                    .Select(item => Convert.ToString(item) ?? string.Empty)
                    .FirstOrDefault(item => !string.IsNullOrWhiteSpace(item) && File.Exists(item)) ?? string.Empty;
            }

            if (string.IsNullOrWhiteSpace(selectedSlidePath) || !File.Exists(selectedSlidePath))
            {
                designSlidePreviewImage.Source = null;
                designSlidePreviewImage.Visibility = Visibility.Collapsed;
                return;
            }

            BitmapImage bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(selectedSlidePath, UriKind.Absolute);
            bitmap.EndInit();
            designSlidePreviewImage.Source = bitmap;
            designSlidePreviewImage.Visibility = Visibility.Visible;
        }

        private void RefreshDesignOverlay()
        {
            RefreshDesignCanvasSize();
            ApplyLayoutToElement(designBackgroundHandle, editableLayout.BackgroundImage);
            // Place the background image using normalized layout -> pixel rect
            ApplyLayoutToElement(designBackgroundImage, editableLayout.BackgroundImage);
            designBackgroundImage.Stretch = UiLayoutMath.ResolveBackgroundStretchMode(editableLayout?.BackgroundStretchMode);
            ApplyDesignBackgroundCropClip();
            designBackgroundImage.Visibility = editableLayout.BackgroundImage.IsVisible ? Visibility.Visible : Visibility.Collapsed;
            Canvas.SetZIndex(designBackgroundImage, editableLayout.BackgroundImage.ZIndex);
            Canvas.SetZIndex(designBackgroundHandle, editableLayout.BackgroundImage.ZIndex + 1);

            ApplyLayoutToElement(designInstallPathBox, editableLayout.InstallPathText);
            ApplyLayoutToElement(designComponentModeCombo, editableLayout.ComponentModeCombo);
            ApplyLayoutToElement(designBrowseButton, editableLayout.BrowseButton);
            ApplyLayoutToElement(designStartButton, editableLayout.StartButton);
            ApplyLayoutToElement(designCancelButton, editableLayout.CancelButton);
            ApplyLayoutToElement(designProgressBar, editableLayout.ProgressBar);
            ApplyLayoutToElement(designPercentText, editableLayout.ProgressPercentText);
            ApplyLayoutToElement(designCurrentFileText, editableLayout.CurrentFileText);
            HighlightSelectedElement();
            RefreshSelectionFrame();
            RefreshResizeHandlePosition();
            RefreshLayerPanel();
        }

        private void RefreshSelectionFrame()
        {
            // Seçim çerçevesini (beyaz kesikli çizgiyi) hiçbir zaman gösterme
            designSelectionFrame.Visibility = Visibility.Collapsed;
        }

        private void RefreshDesignCanvasSize()
        {
            designCanvas.Width = Math.Max(320, editableLayout.WindowWidth);
            designCanvas.Height = Math.Max(320, editableLayout.WindowHeight);
            designSlidePreviewImage.Width = designCanvas.Width;
            designSlidePreviewImage.Height = designCanvas.Height;
            Canvas.SetLeft(designSlidePreviewImage, 0);
            Canvas.SetTop(designSlidePreviewImage, 0);
            UpdateCanvasCenterGuides();
            DrawCanvasRulers();
        }

        private void UpdateCanvasCenterGuides()
        {
            bool visible = designerStatusViewModel.ShowCanvasCenterGuides;
            if (!visible)
            {
                designCenterVerticalGuide.Visibility = Visibility.Collapsed;
                designCenterHorizontalGuide.Visibility = Visibility.Collapsed;
                return;
            }

            double centerX = designCanvas.Width * 0.5;
            double centerY = designCanvas.Height * 0.5;

            designCenterVerticalGuide.X1 = centerX;
            designCenterVerticalGuide.X2 = centerX;
            designCenterVerticalGuide.Y1 = 0;
            designCenterVerticalGuide.Y2 = designCanvas.Height;
            designCenterVerticalGuide.Visibility = Visibility.Visible;

            designCenterHorizontalGuide.X1 = 0;
            designCenterHorizontalGuide.X2 = designCanvas.Width;
            designCenterHorizontalGuide.Y1 = centerY;
            designCenterHorizontalGuide.Y2 = centerY;
            designCenterHorizontalGuide.Visibility = Visibility.Visible;
        }

        private void DesignerStatusViewModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (string.Equals(e.PropertyName, nameof(CreatorDesignerStatusViewModel.ShowCanvasCenterGuides), StringComparison.Ordinal))
            {
                UpdateCanvasCenterGuides();
                SaveProfileToPath(defaultProfilePath);
                return;
            }

            if (string.Equals(e.PropertyName, nameof(CreatorDesignerStatusViewModel.ClickToCenterMode), StringComparison.Ordinal))
                SaveProfileToPath(defaultProfilePath);
        }

        private void ApplyLayoutToElement(FrameworkElement element, ControlLayout layout)
        {
            if (element == null || layout == null)
                return;

            // compute pixel rect from virtual (layout) values using design canvas as actual viewport
            double virtualW = Math.Max(1.0, editableLayout?.WindowWidth ?? element.Width);
            double virtualH = Math.Max(1.0, editableLayout?.WindowHeight ?? element.Height);
            double actualW = Math.Max(1.0, designCanvas.Width);
            double actualH = Math.Max(1.0, designCanvas.Height);
            Rect rect = UiLayoutMath.ComputeElementPixelRect(layout, virtualW, virtualH, actualW, actualH);

            element.Width = Math.Max(rect.Width, 1);
            element.Height = Math.Max(rect.Height, 1);
            Canvas.SetLeft(element, rect.Left);
            Canvas.SetTop(element, rect.Top);
            Canvas.SetZIndex(element, layout.ZIndex);
            element.Visibility = layout.IsVisible ? Visibility.Visible : Visibility.Collapsed;

            ApplyFontToElement(element, layout);
        }

        private void ApplyFontToElement(FrameworkElement element, ControlLayout layout)
        {
            if (layout.FontSize <= 0 && string.IsNullOrWhiteSpace(layout.FontFamily))
                return;

            var textBlocks = new List<TextBlock>();
            if (element is TextBlock directText)
                textBlocks.Add(directText);
            else if (element is Border border && border.Child is TextBlock borderText)
                textBlocks.Add(borderText);
            else
            {
                textBlocks.AddRange(FindVisualChildren<TextBlock>(element));
            }

            foreach (var tb in textBlocks)
            {
                if (layout.FontSize > 0)
                    tb.FontSize = layout.FontSize;
                if (!string.IsNullOrWhiteSpace(layout.FontFamily))
                    tb.FontFamily = new FontFamily(layout.FontFamily);
            }
        }

        private IEnumerable<T> FindVisualChildren<T>(DependencyObject depObj) where T : DependencyObject
        {
            if (depObj == null)
                yield break;

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(depObj); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(depObj, i);
                if (child is T t)
                    yield return t;

                foreach (T childOfChild in FindVisualChildren<T>(child))
                    yield return childOfChild;
            }
        }

        private void UpdateLayoutFromDesignElement(FrameworkElement element)
        {
            string key = Convert.ToString(element.Tag) ?? string.Empty;
            ControlLayout target = GetLayoutByKey(key);
            if (target == null)
                return;
            double canvasW = Math.Max(1.0, designCanvas.Width);
            double canvasH = Math.Max(1.0, designCanvas.Height);
            double left = Canvas.GetLeft(element);
            double top = Canvas.GetTop(element);
            double w = element.Width;
            double h = element.Height;

            // store normalized coordinates [0..1] relative to design canvas
            target.Left = Math.Max(0.0, Math.Min(1.0, left / canvasW));
            target.Top = Math.Max(0.0, Math.Min(1.0, top / canvasH));
            target.Width = Math.Max(0.01, Math.Min(1.0, w / canvasW));
            target.Height = Math.Max(0.01, Math.Min(1.0, h / canvasH));
            if (key == "BackgroundImage")
            {
                // ensure background image visual updated from normalized values
                ApplyLayoutToElement(designBackgroundImage, target);
                ApplyDesignBackgroundCropClip();
            }
        }

        private void SyncPropertyEditorsFromSelection()
        {
            if (suppressLayoutEvents)
                return;
            string key = GetSelectedLayoutKey();
            ControlLayout target = GetLayoutByKey(key);
            if (target == null)
                return;
            double vW = Math.Max(1.0, editableLayout?.WindowWidth ?? 1.0);
            double vH = Math.Max(1.0, editableLayout?.WindowHeight ?? 1.0);
            layoutLeftText.Text = (target.Left * vW).ToString("0.##");
            layoutTopText.Text = (target.Top * vH).ToString("0.##");
            layoutWidthText.Text = (target.Width * vW).ToString("0.##");
            layoutHeightText.Text = (target.Height * vH).ToString("0.##");
            layoutFontText.Text = target.FontSize.ToString("0.##");
            if (!string.IsNullOrWhiteSpace(target.FontFamily))
            {
                // değişen ItemSource türüyle uyumlu hale getir
                var selectedFont = layoutFontFamilyCombo.Items.Cast<object>()
                    .OfType<FontFamily>()
                    .FirstOrDefault(ff => string.Equals(ff.Source, target.FontFamily, StringComparison.OrdinalIgnoreCase));
                if (selectedFont != null)
                    layoutFontFamilyCombo.SelectedItem = selectedFont;
                else
                    layoutFontFamilyCombo.SelectedIndex = 0;
            }
            else
            {
                layoutFontFamilyCombo.SelectedIndex = 0;
            }
            windowWidthText.Text = editableLayout.WindowWidth.ToString("0.##");
            windowHeightText.Text = editableLayout.WindowHeight.ToString("0.##");
            cropXText.Text = editableLayout.BackgroundCrop.X.ToString("0.##");
            cropYText.Text = editableLayout.BackgroundCrop.Y.ToString("0.##");
            cropWidthText.Text = editableLayout.BackgroundCrop.Width.ToString("0.##");
            cropHeightText.Text = editableLayout.BackgroundCrop.Height.ToString("0.##");
            enableCropCheck.IsChecked = editableLayout.BackgroundCrop.Enabled;
            cropRotateText.Text = editableLayout.BackgroundCrop.RotationAngle.ToString("0.##");
            cropRotateSlider.Value = editableLayout.BackgroundCrop.RotationAngle;
            SyncBackgroundStretchSelectionFromLayout();
            SyncAnchorSelectionFromLayout(target);
            RefreshResizeHandlePosition();
        }

        private void HighlightSelectedElement()
        {
            ApplyDesignThemePreview();
            Dictionary<string, FrameworkElement> map = GetDesignElementMap();
            foreach (var pair in map)
            {
                if (pair.Value is Border border)
                {
                    bool selected = selectedLayoutKeys.Contains(pair.Key) || (isAllLayoutsSelection && GetAllLayoutKeys().Contains(pair.Key));
                    if (selected)
                    {
                        border.BorderThickness = new Thickness(3);
                        border.BorderBrush = new SolidColorBrush(Color.FromRgb(130, 157, 186));
                    }
                    else
                    {
                        border.BorderThickness = new Thickness(2);
                    }
                }
            }
        }


        private void SelectLayoutTargetByKey(string key, bool multiSelect, bool updateComboSelection = true)
        {
            if (string.IsNullOrWhiteSpace(key))
                return;
            isAllLayoutsSelection = false;
            bool exists = selectedLayoutKeys.Contains(key);
            if (!multiSelect)
            {
                selectedLayoutKeys.Clear();
                selectedLayoutKeys.Add(key);
            }
            else if (exists && selectedLayoutKeys.Count > 1)
            {
                selectedLayoutKeys.Remove(key);
            }
            else if (!exists)
            {
                selectedLayoutKeys.Add(key);
            }
            if (!selectedLayoutKeys.Any())
                selectedLayoutKeys.Add(key);
            isAllLayoutsSelection = selectedLayoutKeys.Count == GetAllLayoutKeys().Count;
            if (updateComboSelection)
            {
                foreach (ComboBoxItem item in layoutTargetCombo.Items)
                {
                    if (string.Equals(Convert.ToString(item.Tag), key, StringComparison.OrdinalIgnoreCase))
                    {
                        suppressLayoutTargetComboSelectionChanged = true;
                        layoutTargetCombo.SelectedItem = item;
                        suppressLayoutTargetComboSelectionChanged = false;
                        break;
                    }
                }
            }
            HighlightSelectedElement();
            UpdateSelectionInfo();
            SyncPropertyEditorsFromSelection();
            UpdateButtonTextEditorSelection(key);
            RefreshLayerPanel();
        }

        private string GetSelectedLayoutKey()
        {
            if (layoutTargetCombo.SelectedItem is ComboBoxItem item)
            {
                string selectedTag = Convert.ToString(item.Tag) ?? string.Empty;
                if (string.Equals(selectedTag, AllLayoutsSelectionTag, StringComparison.OrdinalIgnoreCase))
                    return selectedLayoutKeys.FirstOrDefault() ?? "BackgroundImage";
                return selectedTag;
            }
            return string.Empty;
        }

        private string GetSelectedLayoutTag()
        {
            if (layoutTargetCombo.SelectedItem is ComboBoxItem item)
                return Convert.ToString(item.Tag) ?? string.Empty;
            return string.Empty;
        }

        private void SetLayoutTargetComboByTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
                return;
            foreach (ComboBoxItem item in layoutTargetCombo.Items)
            {
                if (string.Equals(Convert.ToString(item.Tag), tag, StringComparison.OrdinalIgnoreCase))
                {
                    layoutTargetCombo.SelectedItem = item;
                    return;
                }
            }
        }

        private void SyncLayoutJsonFromEditor()
        {
            if (editableLayout == null || layoutJsonText == null)
                return;

            suppressLayoutEvents = true;
            layoutJsonText.Text = JsonSerializer.Serialize(editableLayout, new JsonSerializerOptions { WriteIndented = true });
            suppressLayoutEvents = false;
            SaveProfileToPath(defaultProfilePath);
            if (!isApplyingWindowSizeChange)
                CaptureLayoutBaseline();
        }

        private void LoadLayoutFromJson(string json)
        {
            InstallerLayout parsed = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(json))
                    parsed = JsonSerializer.Deserialize<InstallerLayout>(json);
            }
            catch
            {
            }
            editableLayout = parsed ?? InstallerLayout.CreateDefault();
            if (editableLayout.WindowWidth <= 0) editableLayout.WindowWidth = InstallerLayout.CreateDefault().WindowWidth;
            if (editableLayout.WindowHeight <= 0) editableLayout.WindowHeight = InstallerLayout.CreateDefault().WindowHeight;
            if (editableLayout.BackgroundImage == null) editableLayout.BackgroundImage = InstallerLayout.CreateDefault().BackgroundImage;
            if (editableLayout.BackgroundCrop == null) editableLayout.BackgroundCrop = new CropLayout();
            if (string.IsNullOrWhiteSpace(editableLayout.BackgroundStretchMode))
                editableLayout.BackgroundStretchMode = BackgroundStretchModes.Uniform;
            else if (!string.Equals(editableLayout.BackgroundStretchMode, BackgroundStretchModes.Fill, StringComparison.OrdinalIgnoreCase) &&
                     !string.Equals(editableLayout.BackgroundStretchMode, BackgroundStretchModes.Uniform, StringComparison.OrdinalIgnoreCase))
                editableLayout.BackgroundStretchMode = BackgroundStretchModes.Uniform;
            if (editableLayout.InstallPathText == null) editableLayout.InstallPathText = InstallerLayout.CreateDefault().InstallPathText;
            if (editableLayout.BrowseButton == null) editableLayout.BrowseButton = InstallerLayout.CreateDefault().BrowseButton;
            if (editableLayout.StartButton == null) editableLayout.StartButton = InstallerLayout.CreateDefault().StartButton;
            if (editableLayout.CancelButton == null) editableLayout.CancelButton = InstallerLayout.CreateDefault().CancelButton;
            if (editableLayout.ProgressBar == null) editableLayout.ProgressBar = InstallerLayout.CreateDefault().ProgressBar;
            if (editableLayout.ProgressPercentText == null) editableLayout.ProgressPercentText = InstallerLayout.CreateDefault().ProgressPercentText;
            if (editableLayout.CurrentFileText == null) editableLayout.CurrentFileText = InstallerLayout.CreateDefault().CurrentFileText;
            if (editableLayout.DesignZoom < 0.1 || editableLayout.DesignZoom > 10) editableLayout.DesignZoom = InstallerLayout.CreateDefault().DesignZoom;
            NormalizeLayoutDefaults();
            CaptureLayoutBaseline();
        }

        private void NormalizeLayoutDefaults()
        {
            var defaults = GetAllLayoutKeys().Select((key, index) => new { key, index }).ToDictionary(x => x.key, x => x.index + 1);
            double virtualW = Math.Max(1.0, editableLayout?.WindowWidth ?? 1.0);
            double virtualH = Math.Max(1.0, editableLayout?.WindowHeight ?? 1.0);

            foreach (string key in GetAllLayoutKeys())
            {
                ControlLayout layout = GetLayoutByKey(key);
                if (layout == null)
                    continue;

                if (layout.ZIndex == 0 && defaults.TryGetValue(key, out int z))
                    layout.ZIndex = z;
                if (key == "BackgroundImage" && layout.ZIndex >= 50)
                    layout.ZIndex = 1;
                if (string.IsNullOrWhiteSpace(layout.AnchorPreset))
                    layout.AnchorPreset = "TopLeft";

                // Compatibility: old layout values may be stored as absolute pixels, convert to normalized [0..1].
                if (layout.Width > 1.0 || layout.Height > 1.0 || layout.Left > 1.0 || layout.Top > 1.0)
                {
                    layout.Left = Math.Max(0.0, Math.Min(1.0, layout.Left / virtualW));
                    layout.Top = Math.Max(0.0, Math.Min(1.0, layout.Top / virtualH));
                    layout.Width = Math.Max(0.01, Math.Min(1.0, layout.Width / virtualW));
                    layout.Height = Math.Max(0.01, Math.Min(1.0, layout.Height / virtualH));
                }

                if (!layout.IsVisible)
                    continue;
            }
        }

        private void ApplyWindowSizeScaling(double oldWidth, double oldHeight, double newWidth, double newHeight)
        {
            if (layoutResizeBaseline == null)
            {
                ScaleAllLayoutByWindowRatio(oldWidth, oldHeight, newWidth, newHeight);
                return;
            }

            double scaleX = newWidth / Math.Max(1.0, baselineWindowWidth);
            double scaleY = newHeight / Math.Max(1.0, baselineWindowHeight);

            foreach (string key in GetAllLayoutKeys())
            {
                ControlLayout baselineLayout = GetLayoutByKey(layoutResizeBaseline, key);
                ControlLayout currentLayout = GetLayoutByKey(key);
                if (baselineLayout == null || currentLayout == null)
                    continue;

                if (IsLayoutNormalized(baselineLayout))
                {
                    currentLayout.Left = baselineLayout.Left;
                    currentLayout.Top = baselineLayout.Top;
                    currentLayout.Width = baselineLayout.Width;
                    currentLayout.Height = baselineLayout.Height;
                }
                else
                {
                    currentLayout.Left = baselineLayout.Left * scaleX;
                    currentLayout.Top = baselineLayout.Top * scaleY;
                    currentLayout.Width = Math.Max(0.01, baselineLayout.Width * scaleX);
                    currentLayout.Height = Math.Max(0.01, baselineLayout.Height * scaleY);
                }

                if (baselineLayout.FontSize > 0)
                    currentLayout.FontSize = Math.Max(6, baselineLayout.FontSize * Math.Min(scaleX, scaleY));

                currentLayout.FontFamily = baselineLayout.FontFamily;
                currentLayout.AnchorPreset = baselineLayout.AnchorPreset;
                currentLayout.ZIndex = baselineLayout.ZIndex;
                currentLayout.IsLocked = baselineLayout.IsLocked;
                currentLayout.IsVisible = baselineLayout.IsVisible;
            }
        }

        private static bool IsLayoutNormalized(ControlLayout layout)
        {
            if (layout == null)
                return false;

            return layout.Left >= 0.0 && layout.Left <= 1.0
                && layout.Top >= 0.0 && layout.Top <= 1.0
                && layout.Width > 0.0 && layout.Width <= 1.0
                && layout.Height > 0.0 && layout.Height <= 1.0;
        }

        private void CaptureLayoutBaseline()
        {
            if (editableLayout == null)
                return;

            layoutResizeBaseline = CloneLayout(editableLayout);
            baselineWindowWidth = editableLayout.WindowWidth;
            baselineWindowHeight = editableLayout.WindowHeight;
        }

        private static InstallerLayout CloneLayout(InstallerLayout source)
        {
            if (source == null)
                return null;

            return new InstallerLayout
            {
                WindowWidth = source.WindowWidth,
                WindowHeight = source.WindowHeight,
                DesignZoom = source.DesignZoom,
                BackgroundStretchMode = source.BackgroundStretchMode,
                BackgroundCrop = CloneCropLayout(source.BackgroundCrop),
                BackgroundImage = CloneControlLayout(source.BackgroundImage),
                InstallPathText = CloneControlLayout(source.InstallPathText),
                ComponentModeCombo = CloneControlLayout(source.ComponentModeCombo),
                BrowseButton = CloneControlLayout(source.BrowseButton),
                StartButton = CloneControlLayout(source.StartButton),
                CancelButton = CloneControlLayout(source.CancelButton),
                ProgressBar = CloneControlLayout(source.ProgressBar),
                ProgressPercentText = CloneControlLayout(source.ProgressPercentText),
                CurrentFileText = CloneControlLayout(source.CurrentFileText)
            };
        }

        private static ControlLayout CloneControlLayout(ControlLayout source)
        {
            if (source == null)
                return null;

            return new ControlLayout
            {
                Left = source.Left,
                Top = source.Top,
                Width = source.Width,
                Height = source.Height,
                FontSize = source.FontSize,
                FontFamily = source.FontFamily,
                AnchorPreset = source.AnchorPreset,
                ZIndex = source.ZIndex,
                IsLocked = source.IsLocked,
                IsVisible = source.IsVisible
            };
        }

        private static CropLayout CloneCropLayout(CropLayout source)
        {
            if (source == null)
                return null;

            return new CropLayout
            {
                Enabled = source.Enabled,
                X = source.X,
                Y = source.Y,
                Width = source.Width,
                Height = source.Height,
                RotationAngle = source.RotationAngle
            };
        }

        private ControlLayout GetLayoutByKey(string key)
        {
            return key switch
            {
                "BackgroundImage" => editableLayout.BackgroundImage,
                "InstallPathText" => editableLayout.InstallPathText,
                "ComponentModeCombo" => editableLayout.ComponentModeCombo,
                "BrowseButton" => editableLayout.BrowseButton,
                "StartButton" => editableLayout.StartButton,
                "CancelButton" => editableLayout.CancelButton,
                "ProgressBar" => editableLayout.ProgressBar,
                "ProgressPercentText" => editableLayout.ProgressPercentText,
                "CurrentFileText" => editableLayout.CurrentFileText,
                _ => null
            };
        }

        private static ControlLayout GetLayoutByKey(InstallerLayout layout, string key)
        {
            if (layout == null)
                return null;

            return key switch
            {
                "BackgroundImage" => layout.BackgroundImage,
                "InstallPathText" => layout.InstallPathText,
                "ComponentModeCombo" => layout.ComponentModeCombo,
                "BrowseButton" => layout.BrowseButton,
                "StartButton" => layout.StartButton,
                "CancelButton" => layout.CancelButton,
                "ProgressBar" => layout.ProgressBar,
                "ProgressPercentText" => layout.ProgressPercentText,
                "CurrentFileText" => layout.CurrentFileText,
                _ => null
            };
        }

        private Dictionary<string, FrameworkElement> GetDesignElementMap()
        {
            return new Dictionary<string, FrameworkElement>
            {
                ["BackgroundImage"] = designBackgroundHandle,
                ["InstallPathText"] = designInstallPathBox,
                ["ComponentModeCombo"] = designComponentModeCombo,
                ["BrowseButton"] = designBrowseButton,
                ["StartButton"] = designStartButton,
                ["CancelButton"] = designCancelButton,
                ["ProgressBar"] = designProgressBar,
                ["ProgressPercentText"] = designPercentText,
                ["CurrentFileText"] = designCurrentFileText
            };
        }

        private List<string> GetAllLayoutKeys()
        {
            return new List<string>
            {
                "BackgroundImage",
                "InstallPathText",
                "ComponentModeCombo",
                "BrowseButton",
                "StartButton",
                "CancelButton",
                "ProgressBar",
                "ProgressPercentText",
                "CurrentFileText"
            };
        }

        private void RefreshLayerPanel()
        {
            if (layerListBox == null)
                return;
            string selectedKey = layerListBox.SelectedItem is LayerListItem selectedLayer ? selectedLayer.Key : selectedLayoutKeys.FirstOrDefault() ?? string.Empty;
            List<LayerListItem> items = GetAllLayoutKeys()
                .Select(key =>
                {
                    ControlLayout layout = GetLayoutByKey(key);
                    if (layout == null)
                        return null;
                    return new LayerListItem
                    {
                        Key = key,
                        Name = key,
                        ZIndex = layout.ZIndex,
                        IsLocked = layout.IsLocked,
                        IsVisible = layout.IsVisible
                    };
                })
                .Where(item => item != null)
                .OrderByDescending(item => item.ZIndex)
                .ToList();
            suppressLayerSelectionEvents = true;
            try
            {
                layerListBox.ItemsSource = items;
                LayerListItem matched = items.FirstOrDefault(item => string.Equals(item.Key, selectedKey, StringComparison.OrdinalIgnoreCase));
                if (matched != null)
                    layerListBox.SelectedItem = matched;
            }
            finally
            {
                suppressLayerSelectionEvents = false;
            }
        }

        private void LayerListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressLayerSelectionEvents)
                return;
            if (layerListBox.SelectedItem is not LayerListItem item)
                return;
            SelectLayoutTargetByKey(item.Key, false);
        }

        private void LayerMoveUp_Click(object sender, RoutedEventArgs e)
        {
            if (layerListBox.SelectedItem is not LayerListItem selected)
                return;
            var ordered = GetAllLayoutKeys().Select(key => new { Key = key, Layout = GetLayoutByKey(key) }).Where(x => x.Layout != null).OrderBy(x => x.Layout.ZIndex).ToList();
            int index = ordered.FindIndex(x => string.Equals(x.Key, selected.Key, StringComparison.OrdinalIgnoreCase));
            if (index < 0 || index >= ordered.Count - 1)
                return;
            CaptureUndoState();
            int z = ordered[index].Layout.ZIndex;
            ordered[index].Layout.ZIndex = ordered[index + 1].Layout.ZIndex;
            ordered[index + 1].Layout.ZIndex = z;
            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
        }

        private void LayerMoveDown_Click(object sender, RoutedEventArgs e)
        {
            if (layerListBox.SelectedItem is not LayerListItem selected)
                return;
            var ordered = GetAllLayoutKeys().Select(key => new { Key = key, Layout = GetLayoutByKey(key) }).Where(x => x.Layout != null).OrderBy(x => x.Layout.ZIndex).ToList();
            int index = ordered.FindIndex(x => string.Equals(x.Key, selected.Key, StringComparison.OrdinalIgnoreCase));
            if (index <= 0)
                return;
            CaptureUndoState();
            int z = ordered[index].Layout.ZIndex;
            ordered[index].Layout.ZIndex = ordered[index - 1].Layout.ZIndex;
            ordered[index - 1].Layout.ZIndex = z;
            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
        }

        private void LayerToggleLock_Click(object sender, RoutedEventArgs e)
        {
            if (layerListBox.SelectedItem is not LayerListItem selected)
                return;
            ControlLayout layout = GetLayoutByKey(selected.Key);
            if (layout == null)
                return;
            CaptureUndoState();
            layout.IsLocked = !layout.IsLocked;
            RefreshLayerPanel();
            SyncLayoutJsonFromEditor();
        }

        private void LayerToggleVisibility_Click(object sender, RoutedEventArgs e)
        {
            if (layerListBox.SelectedItem is not LayerListItem selected)
                return;
            ControlLayout layout = GetLayoutByKey(selected.Key);
            if (layout == null)
                return;
            CaptureUndoState();
            layout.IsVisible = !layout.IsVisible;
            if (!layout.IsVisible)
                selectedLayoutKeys.Remove(selected.Key);
            if (!selectedLayoutKeys.Any())
                selectedLayoutKeys.Add("BackgroundImage");
            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
        }

        private FrameworkElement GetDesignElementByKey(string key)
        {
            Dictionary<string, FrameworkElement> map = GetDesignElementMap();
            return map.TryGetValue(key, out FrameworkElement element) ? element : null;
        }

        private void SetResizeHandlesVisibility(bool visible)
        {
            Visibility v = visible ? Visibility.Visible : Visibility.Collapsed;
            designResizeHandleN.Visibility = v;
            designResizeHandleNE.Visibility = v;
            designResizeHandleE.Visibility = v;
            designResizeHandleSE.Visibility = v;
            designResizeHandleS.Visibility = v;
            designResizeHandleSW.Visibility = v;
            designResizeHandleW.Visibility = v;
            designResizeHandleNW.Visibility = v;
        }

        private void SetResizeHandlesZIndex(int z)
        {
            Canvas.SetZIndex(designResizeHandleN, z);
            Canvas.SetZIndex(designResizeHandleNE, z);
            Canvas.SetZIndex(designResizeHandleE, z);
            Canvas.SetZIndex(designResizeHandleSE, z);
            Canvas.SetZIndex(designResizeHandleS, z);
            Canvas.SetZIndex(designResizeHandleSW, z);
            Canvas.SetZIndex(designResizeHandleW, z);
            Canvas.SetZIndex(designResizeHandleNW, z);
        }

        private void RefreshResizeHandlePosition()
        {
            List<string> effectiveSelectionKeys = GetEffectiveSelectionKeys();
            if (effectiveSelectionKeys.Count == 0)
            {
                SetResizeHandlesVisibility(false);
                return;
            }

            SetResizeHandlesVisibility(true);
            SetResizeHandlesZIndex(1000);
            if (effectiveSelectionKeys.Count > 1 && TryGetSelectionBounds(effectiveSelectionKeys, out Rect selectedBounds))
            {
                SetResizeHandlePosition(designResizeHandleN, selectedBounds.Left + selectedBounds.Width / 2, selectedBounds.Top);
                SetResizeHandlePosition(designResizeHandleNE, selectedBounds.Right, selectedBounds.Top);
                SetResizeHandlePosition(designResizeHandleE, selectedBounds.Right, selectedBounds.Top + selectedBounds.Height / 2);
                SetResizeHandlePosition(designResizeHandleSE, selectedBounds.Right, selectedBounds.Bottom);
                SetResizeHandlePosition(designResizeHandleS, selectedBounds.Left + selectedBounds.Width / 2, selectedBounds.Bottom);
                SetResizeHandlePosition(designResizeHandleSW, selectedBounds.Left, selectedBounds.Bottom);
                SetResizeHandlePosition(designResizeHandleW, selectedBounds.Left, selectedBounds.Top + selectedBounds.Height / 2);
                SetResizeHandlePosition(designResizeHandleNW, selectedBounds.Left, selectedBounds.Top);
                return;
            }

            string key = GetSelectedLayoutKey();
            FrameworkElement target = GetDesignElementByKey(key);
            if (target == null)
            {
                SetResizeHandlesVisibility(false);
                return;
            }
            double left = Canvas.GetLeft(target);
            double top = Canvas.GetTop(target);
            SetResizeHandlePosition(designResizeHandleN, left + target.Width / 2, top);
            SetResizeHandlePosition(designResizeHandleNE, left + target.Width, top);
            SetResizeHandlePosition(designResizeHandleE, left + target.Width, top + target.Height / 2);
            SetResizeHandlePosition(designResizeHandleSE, left + target.Width, top + target.Height);
            SetResizeHandlePosition(designResizeHandleS, left + target.Width / 2, top + target.Height);
            SetResizeHandlePosition(designResizeHandleSW, left, top + target.Height);
            SetResizeHandlePosition(designResizeHandleW, left, top + target.Height / 2);
            SetResizeHandlePosition(designResizeHandleNW, left, top);
        }

        private void UpdateCropModeUi()
        {
            if (designBackgroundHandle != null)
            {
                designBackgroundHandle.Visibility = isCropModeEnabled ? Visibility.Visible : Visibility.Collapsed;
                designBackgroundHandle.IsHitTestVisible = isCropModeEnabled;
                designBackgroundHandle.Cursor = isCropModeEnabled ? System.Windows.Input.Cursors.Cross : System.Windows.Input.Cursors.Arrow;
            }

            if (!isCropModeEnabled)
            {
                if (isDrawingCrop)
                {
                    isDrawingCrop = false;
                    if (drawCropButton != null)
                        drawCropButton.Content = "Canvas'ta Kırp Çiz";
                }

                if (designCropSelection != null)
                    designCropSelection.Visibility = Visibility.Collapsed;
            }
        }

        private void CropModeToggleButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Primitives.ToggleButton toggleButton)
            {
                isCropModeEnabled = toggleButton.IsChecked == true;
                UpdateCropModeUi();
            }
        }

        private void SetResizeHandlePosition(FrameworkElement handle, double x, double y)
        {
            Canvas.SetLeft(handle, x - handle.Width / 2);
            Canvas.SetTop(handle, y - handle.Height / 2);
        }

        private bool TryGetSelectionBounds(IEnumerable<string> keys, out Rect bounds)
        {
            bounds = Rect.Empty;
            List<ControlLayout> layouts = keys.Select(GetLayoutByKey).Where(layout => layout != null).ToList();
            if (layouts.Count == 0)
                return false;
            // layouts store normalized coordinates; compute pixel bounds relative to design canvas
            double minLeft = layouts.Min(layout => layout.Left);
            double minTop = layouts.Min(layout => layout.Top);
            double maxRight = layouts.Max(layout => layout.Left + layout.Width);
            double maxBottom = layouts.Max(layout => layout.Top + layout.Height);

            double canvasW = Math.Max(1.0, designCanvas.Width);
            double canvasH = Math.Max(1.0, designCanvas.Height);

            double leftPx = minLeft * canvasW;
            double topPx = minTop * canvasH;
            double rightPx = maxRight * canvasW;
            double bottomPx = maxBottom * canvasH;

            bounds = new Rect(leftPx, topPx, Math.Max(10, rightPx - leftPx), Math.Max(10, bottomPx - topPx));
            return true;
        }

        private Rect ComputeResizedBounds(Rect startBounds, string direction, double dx, double dy)
        {
            double left = startBounds.Left;
            double top = startBounds.Top;
            double right = startBounds.Right;
            double bottom = startBounds.Bottom;

            if (direction.Contains("E"))
                right = SnapValue(startBounds.Right + dx);
            if (direction.Contains("S"))
                bottom = SnapValue(startBounds.Bottom + dy);
            if (direction.Contains("W"))
                left = SnapValue(startBounds.Left + dx);
            if (direction.Contains("N"))
                top = SnapValue(startBounds.Top + dy);

            if (right - left < 10)
            {
                if (direction.Contains("W"))
                    left = right - 10;
                else
                    right = left + 10;
            }
            if (bottom - top < 10)
            {
                if (direction.Contains("N"))
                    top = bottom - 10;
                else
                    bottom = top + 10;
            }

            return new Rect(left, top, right - left, bottom - top);
        }

        private void ApplyGroupResize(Rect newBounds)
        {
            double originalWidth = Math.Max(1, groupResizeStartBounds.Width);
            double originalHeight = Math.Max(1, groupResizeStartBounds.Height);
            double scaleX = newBounds.Width / originalWidth;
            double scaleY = newBounds.Height / originalHeight;
            double fontScale = Math.Min(scaleX, scaleY);

            double canvasW = Math.Max(1.0, designCanvas.Width);
            double canvasH = Math.Max(1.0, designCanvas.Height);
            foreach (var pair in groupResizeStartLayouts)
            {
                ControlLayout layout = GetLayoutByKey(pair.Key);
                if (layout == null)
                    continue;

                LayoutSnapshot source = pair.Value;
                double relativeLeft = (source.Left - groupResizeStartBounds.Left) / originalWidth;
                double relativeTop = (source.Top - groupResizeStartBounds.Top) / originalHeight;
                double relativeRight = (source.Left + source.Width - groupResizeStartBounds.Left) / originalWidth;
                double relativeBottom = (source.Top + source.Height - groupResizeStartBounds.Top) / originalHeight;

                double resizedLeft = newBounds.Left + (relativeLeft * newBounds.Width);
                double resizedTop = newBounds.Top + (relativeTop * newBounds.Height);
                double resizedRight = newBounds.Left + (relativeRight * newBounds.Width);
                double resizedBottom = newBounds.Top + (relativeBottom * newBounds.Height);

                layout.Left = Math.Max(0.0, Math.Min(1.0, resizedLeft / canvasW));
                layout.Top = Math.Max(0.0, Math.Min(1.0, resizedTop / canvasH));
                layout.Width = Math.Max(0.01, Math.Min(1.0, (resizedRight - resizedLeft) / canvasW));
                layout.Height = Math.Max(0.01, Math.Min(1.0, (resizedBottom - resizedTop) / canvasH));
                if (source.FontSize > 0)
                    layout.FontSize = Math.Max(6, source.FontSize * fontScale);
            }
        }

        private void UpdateSelectionInfo()
        {
            List<string> keys = GetEffectiveSelectionKeys();
            designerStatusViewModel.SelectionText = $"Seçim: {keys.Count} bileşen";
            UpdateCenterCounterInfo(keys);
        }

        private void UpdateCenterCounterInfo(List<string> keys)
        {
            if (keys == null || keys.Count == 0 || !TryGetSelectionBounds(keys, out Rect selectedBounds))
            {
                designerStatusViewModel.CenterCounterText = "Merkez Sayaç | Sol: 0  Sağ: 0  Üst: 0  Alt: 0";
                return;
            }

            double centerX = selectedBounds.Left + selectedBounds.Width * 0.5;
            double centerY = selectedBounds.Top + selectedBounds.Height * 0.5;
            double canvasCenterX = designCanvas.Width * 0.5;
            double canvasCenterY = designCanvas.Height * 0.5;

            double deltaX = centerX - canvasCenterX;
            double deltaY = centerY - canvasCenterY;

            double left = deltaX < 0 ? Math.Abs(deltaX) : 0;
            double right = deltaX > 0 ? deltaX : 0;
            double up = deltaY < 0 ? Math.Abs(deltaY) : 0;
            double down = deltaY > 0 ? deltaY : 0;

            designerStatusViewModel.CenterCounterText = $"Merkez Sayaç | Sol: {Math.Round(left, 1):0.#}  Sağ: {Math.Round(right, 1):0.#}  Üst: {Math.Round(up, 1):0.#}  Alt: {Math.Round(down, 1):0.#}";
        }

        private List<string> GetEffectiveSelectionKeys()
        {
            if (isAllLayoutsSelection)
                return GetAllLayoutKeys();
            return selectedLayoutKeys.Where(layoutKey => !string.IsNullOrWhiteSpace(layoutKey)).Distinct().ToList();
        }

        private bool NudgeSelection(Key directionKey, double amount)
        {
            List<string> keys = GetEffectiveSelectionKeys();
            if (keys.Count == 0)
                return false;

            double dx = 0;
            double dy = 0;
            if (directionKey == Key.Left) dx = -amount;
            if (directionKey == Key.Right) dx = amount;
            if (directionKey == Key.Up) dy = -amount;
            if (directionKey == Key.Down) dy = amount;
            if (Math.Abs(dx) < double.Epsilon && Math.Abs(dy) < double.Epsilon)
                return false;

            CaptureUndoState();
            bool changed = false;
            foreach (string key in keys)
            {
                ControlLayout layout = GetLayoutByKey(key);
                if (layout == null || layout.IsLocked || !layout.IsVisible)
                    continue;
                layout.Left = SnapValue(layout.Left + dx);
                layout.Top = SnapValue(layout.Top + dy);
                changed = true;
            }
            if (!changed)
                return false;
            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
            SyncPropertyEditorsFromSelection();
            UpdateSummary();
            return true;
        }

        private bool IsResizeHandle(FrameworkElement element)
        {
            return element == designResizeHandleN ||
                   element == designResizeHandleNE ||
                   element == designResizeHandleE ||
                   element == designResizeHandleSE ||
                   element == designResizeHandleS ||
                   element == designResizeHandleSW ||
                   element == designResizeHandleW ||
                   element == designResizeHandleNW;
        }

        private double SnapValue(double value)
        {
            if (snapToGridCheck.IsChecked != true)
                return value;
            if (!double.TryParse(gridSizeText.Text, out double gridSize) || gridSize <= 0)
                gridSize = 10;
            return Math.Round(value / gridSize) * gridSize;
        }

        // Boyutlar için ayrı kılavuz çizgileri (out parametreleri olarak genişletelim)
        private bool TryApplySmartSnap(string activeKey, double width, double height, double proposedLeft, double proposedTop, out double snappedLeft, out double snappedTop, out double snappedWidth, out double snappedHeight, out double? guideX, out double? guideY, out double? guideWidth, out double? guideHeight)
        {
            snappedLeft = proposedLeft;
            snappedTop = proposedTop;
            snappedWidth = width;
            snappedHeight = height;
            guideX = null;
            guideY = null;
            guideWidth = null;
            guideHeight = null;
            if (showGuidesCheck.IsChecked != true)
                return false;

            double proposedRight = proposedLeft + width;
            double proposedBottom = proposedTop + height;
            double proposedCenterX = proposedLeft + width / 2;
            double proposedCenterY = proposedTop + height / 2;

            double? bestDx = null;
            double? bestDy = null;
            double? bestWidthDelta = null;
            double? bestHeightDelta = null;
            foreach (string key in GetAllLayoutKeys().Where(layoutKey => !string.Equals(layoutKey, activeKey, StringComparison.OrdinalIgnoreCase)))
            {
                ControlLayout other = GetLayoutByKey(key);
                if (other == null || !other.IsVisible)
                    continue;
                double[] otherX = { other.Left, other.Left + other.Width / 2, other.Left + other.Width };
                double[] otherY = { other.Top, other.Top + other.Height / 2, other.Top + other.Height };
                double[] currentX = { proposedLeft, proposedCenterX, proposedRight };
                double[] currentY = { proposedTop, proposedCenterY, proposedBottom };

                foreach (double cx in currentX)
                {
                    foreach (double ox in otherX)
                    {
                        double delta = ox - cx;
                        if (Math.Abs(delta) > SmartSnapThreshold)
                            continue;
                        if (!bestDx.HasValue || Math.Abs(delta) < Math.Abs(bestDx.Value))
                        {
                            bestDx = delta;
                            guideX = ox;
                        }
                    }
                }

                foreach (double cy in currentY)
                {
                    foreach (double oy in otherY)
                    {
                        double delta = oy - cy;
                        if (Math.Abs(delta) > SmartSnapThreshold)
                            continue;
                        if (!bestDy.HasValue || Math.Abs(delta) < Math.Abs(bestDy.Value))
                        {
                            bestDy = delta;
                            guideY = oy;
                        }
                    }
                }

                // Boyut eşitleme (genişlik ve yükseklik)
                double widthDelta = other.Width - width;
                if (Math.Abs(widthDelta) <= SmartSnapThreshold)
                {
                    if (!bestWidthDelta.HasValue || Math.Abs(widthDelta) < Math.Abs(bestWidthDelta.Value))
                    {
                        bestWidthDelta = widthDelta;
                        guideWidth = other.Width;
                    }
                }

                double heightDelta = other.Height - height;
                if (Math.Abs(heightDelta) <= SmartSnapThreshold)
                {
                    if (!bestHeightDelta.HasValue || Math.Abs(heightDelta) < Math.Abs(bestHeightDelta.Value))
                    {
                        bestHeightDelta = heightDelta;
                        guideHeight = other.Height;
                    }
                }
            }

            double[] canvasX = { 0, designCanvas.Width / 2, designCanvas.Width };
            double[] canvasY = { 0, designCanvas.Height / 2, designCanvas.Height };
            double[] currentCanvasX = { proposedLeft, proposedCenterX, proposedRight };
            double[] currentCanvasY = { proposedTop, proposedCenterY, proposedBottom };
            foreach (double cx in currentCanvasX)
            {
                foreach (double ox in canvasX)
                {
                    double delta = ox - cx;
                    if (Math.Abs(delta) > SmartSnapThreshold)
                        continue;
                    if (!bestDx.HasValue || Math.Abs(delta) < Math.Abs(bestDx.Value))
                    {
                        bestDx = delta;
                        guideX = ox;
                    }
                }
            }
            foreach (double cy in currentCanvasY)
            {
                foreach (double oy in canvasY)
                {
                    double delta = oy - cy;
                    if (Math.Abs(delta) > SmartSnapThreshold)
                        continue;
                    if (!bestDy.HasValue || Math.Abs(delta) < Math.Abs(bestDy.Value))
                    {
                        bestDy = delta;
                        guideY = oy;
                    }
                }
            }

            if (bestDx.HasValue)
                snappedLeft += bestDx.Value;
            if (bestDy.HasValue)
                snappedTop += bestDy.Value;
            if (bestWidthDelta.HasValue)
                snappedWidth += bestWidthDelta.Value;
            if (bestHeightDelta.HasValue)
                snappedHeight += bestHeightDelta.Value;
            return bestDx.HasValue || bestDy.HasValue || bestWidthDelta.HasValue || bestHeightDelta.HasValue;
        }

        private void UpdateGuides(double? guideSnapX, double? guideSnapY, double? guideWidth, double? guideHeight, double elementLeft, double elementTop, double elementWidth, double elementHeight)
        {
            if (showGuidesCheck.IsChecked != true)
            {
                HideGuides();
                return;
            }

            // Sürüklediğimiz elemanın temel kılavuzlarını her zaman gösterelim
            double elementRight = elementLeft + elementWidth;
            double elementBottom = elementTop + elementHeight;
            double elementCenterX = elementLeft + elementWidth / 2;
            double elementCenterY = elementTop + elementHeight / 2;

            // Sol kenar
            guideDragLeft.Visibility = Visibility.Visible;
            guideDragLeft.X1 = elementLeft;
            guideDragLeft.X2 = elementLeft;
            guideDragLeft.Y1 = 0;
            guideDragLeft.Y2 = designCanvas.Height;

            // Sağ kenar
            guideDragRight.Visibility = Visibility.Visible;
            guideDragRight.X1 = elementRight;
            guideDragRight.X2 = elementRight;
            guideDragRight.Y1 = 0;
            guideDragRight.Y2 = designCanvas.Height;

            // Üst kenar
            guideDragTop.Visibility = Visibility.Visible;
            guideDragTop.X1 = 0;
            guideDragTop.X2 = designCanvas.Width;
            guideDragTop.Y1 = elementTop;
            guideDragTop.Y2 = elementTop;

            // Alt kenar
            guideDragBottom.Visibility = Visibility.Visible;
            guideDragBottom.X1 = 0;
            guideDragBottom.X2 = designCanvas.Width;
            guideDragBottom.Y1 = elementBottom;
            guideDragBottom.Y2 = elementBottom;

            // Merkez X
            guideDragCenterX.Visibility = Visibility.Visible;
            guideDragCenterX.X1 = elementCenterX;
            guideDragCenterX.X2 = elementCenterX;
            guideDragCenterX.Y1 = 0;
            guideDragCenterX.Y2 = designCanvas.Height;

            // Merkez Y
            guideDragCenterY.Visibility = Visibility.Visible;
            guideDragCenterY.X1 = 0;
            guideDragCenterY.X2 = designCanvas.Width;
            guideDragCenterY.Y1 = elementCenterY;
            guideDragCenterY.Y2 = elementCenterY;

            // Eğer snap (yapıştırma) olduysa, ilgili kılavuzu daha kalın ve parlak yapalım
            if (guideSnapX.HasValue)
            {
                // Hangi kenarın snap olduğunu bulalım ve onu vurgulayalım
                if (Math.Abs(guideSnapX.Value - elementLeft) < 1)
                {
                    guideDragLeft.StrokeThickness = 4;
                    guideDragLeft.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
                }
                else if (Math.Abs(guideSnapX.Value - elementRight) < 1)
                {
                    guideDragRight.StrokeThickness = 4;
                    guideDragRight.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
                }
                else if (Math.Abs(guideSnapX.Value - elementCenterX) < 1)
                {
                    guideDragCenterX.StrokeThickness = 4;
                    guideDragCenterX.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
                }
            }

            if (guideSnapY.HasValue)
            {
                if (Math.Abs(guideSnapY.Value - elementTop) < 1)
                {
                    guideDragTop.StrokeThickness = 4;
                    guideDragTop.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
                }
                else if (Math.Abs(guideSnapY.Value - elementBottom) < 1)
                {
                    guideDragBottom.StrokeThickness = 4;
                    guideDragBottom.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
                }
                else if (Math.Abs(guideSnapY.Value - elementCenterY) < 1)
                {
                    guideDragCenterY.StrokeThickness = 4;
                    guideDragCenterY.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
                }
            }
        }

        private void HideGuides()
        {
            guideDragLeft.Visibility = Visibility.Collapsed;
            guideDragRight.Visibility = Visibility.Collapsed;
            guideDragTop.Visibility = Visibility.Collapsed;
            guideDragBottom.Visibility = Visibility.Collapsed;
            guideDragCenterX.Visibility = Visibility.Collapsed;
            guideDragCenterY.Visibility = Visibility.Collapsed;
            
            // Kalınlıkları ve renkleri varsayılana sıfırla
            guideDragLeft.StrokeThickness = 2;
            guideDragLeft.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
            guideDragRight.StrokeThickness = 2;
            guideDragRight.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
            guideDragTop.StrokeThickness = 2;
            guideDragTop.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
            guideDragBottom.StrokeThickness = 2;
            guideDragBottom.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
            guideDragCenterX.StrokeThickness = 2;
            guideDragCenterX.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
            guideDragCenterY.StrokeThickness = 2;
            guideDragCenterY.Stroke = new SolidColorBrush(Color.FromRgb(0, 255, 136));
        }

        private void DrawCropOnCanvas_Click(object sender, RoutedEventArgs e)
        {
            if (!isCropModeEnabled)
            {
                isCropModeEnabled = true;
                UpdateCropModeUi();
            }
            isDrawingCrop = !isDrawingCrop;
            drawCropButton.Content = isDrawingCrop ? "Kırpma Çiziliyor..." : "Canvas'ta Kırp Çiz";
            if (!isDrawingCrop)
                designCropSelection.Visibility = Visibility.Collapsed;
        }

        private void ApplyCropSelectionFromCanvas()
        {
            if (designCropSelection.Visibility != Visibility.Visible)
                return;

            Rect selectionOnCanvas = new Rect(
                Canvas.GetLeft(designCropSelection),
                Canvas.GetTop(designCropSelection),
                Math.Max(0, designCropSelection.Width),
                Math.Max(0, designCropSelection.Height));

            if (selectionOnCanvas.Width <= 1 || selectionOnCanvas.Height <= 1)
                return;

            Rect backgroundCanvasRect = new Rect(
                editableLayout.BackgroundImage.Left,
                editableLayout.BackgroundImage.Top,
                Math.Max(1, editableLayout.BackgroundImage.Width),
                Math.Max(1, editableLayout.BackgroundImage.Height));

            Rect localSelection = Rect.Intersect(selectionOnCanvas, backgroundCanvasRect);
            if (localSelection.IsEmpty || localSelection.Width <= 1 || localSelection.Height <= 1)
                return;

            localSelection = new Rect(
                localSelection.X - backgroundCanvasRect.X,
                localSelection.Y - backgroundCanvasRect.Y,
                localSelection.Width,
                localSelection.Height);

            if (!TryMapDisplayCropToSourceCrop(localSelection, out Rect sourceCropRect))
                return;

            editableLayout.BackgroundCrop.Enabled = true;
            editableLayout.BackgroundCrop.X = sourceCropRect.X;
            editableLayout.BackgroundCrop.Y = sourceCropRect.Y;
            editableLayout.BackgroundCrop.Width = sourceCropRect.Width;
            editableLayout.BackgroundCrop.Height = sourceCropRect.Height;
            enableCropCheck.IsChecked = true;
            cropXText.Text = editableLayout.BackgroundCrop.X.ToString("0.##");
            cropYText.Text = editableLayout.BackgroundCrop.Y.ToString("0.##");
            cropWidthText.Text = editableLayout.BackgroundCrop.Width.ToString("0.##");
            cropHeightText.Text = editableLayout.BackgroundCrop.Height.ToString("0.##");
            designCropSelection.Visibility = Visibility.Collapsed;
            RefreshDesignBackground();
            SyncLayoutJsonFromEditor();
        }

        private void AlignLeft_Click(object sender, RoutedEventArgs e) => AlignSelection(AlignMode.Left);
        private void AlignRight_Click(object sender, RoutedEventArgs e) => AlignSelection(AlignMode.Right);
        private void AlignTop_Click(object sender, RoutedEventArgs e) => AlignSelection(AlignMode.Top);
        private void AlignBottom_Click(object sender, RoutedEventArgs e) => AlignSelection(AlignMode.Bottom);
        private void AlignCenterX_Click(object sender, RoutedEventArgs e) => AlignSelection(AlignMode.CenterX);
        private void AlignCenterY_Click(object sender, RoutedEventArgs e) => AlignSelection(AlignMode.CenterY);
        private void DistributeHorizontal_Click(object sender, RoutedEventArgs e) => DistributeSelection(true);
        private void DistributeVertical_Click(object sender, RoutedEventArgs e) => DistributeSelection(false);
        private void MatchWidth_Click(object sender, RoutedEventArgs e) => MatchSelectionSize(true);
        private void MatchHeight_Click(object sender, RoutedEventArgs e) => MatchSelectionSize(false);
        private void CenterLayoutsToCanvas(IEnumerable<string> keys, bool centerHorizontally, bool centerVertically)
        {
            var targetLayouts = keys
                .Select(layoutKey => new { Key = layoutKey, Layout = GetLayoutByKey(layoutKey) })
                .Where(item => item.Layout != null && item.Layout.IsVisible && !item.Layout.IsLocked)
                .ToList();
            if (targetLayouts.Count == 0)
                return;

            CaptureUndoState();
            double canvasWidth = Math.Max(1.0, designCanvas.Width);
            double canvasHeight = Math.Max(1.0, designCanvas.Height);
            double virtualWidth = Math.Max(1.0, editableLayout?.WindowWidth ?? canvasWidth);
            double virtualHeight = Math.Max(1.0, editableLayout?.WindowHeight ?? canvasHeight);

            foreach (var item in targetLayouts)
            {
                Rect rect = UiLayoutMath.ComputeElementPixelRect(item.Layout, virtualWidth, virtualHeight, canvasWidth, canvasHeight);
                double centeredLeft = centerHorizontally ? Math.Max(0.0, (canvasWidth - Math.Max(1.0, rect.Width)) * 0.5) : rect.Left;
                double centeredTop = centerVertically ? Math.Max(0.0, (canvasHeight - Math.Max(1.0, rect.Height)) * 0.5) : rect.Top;
                item.Layout.Left = Math.Max(0.0, Math.Min(1.0, centeredLeft / canvasWidth));
                item.Layout.Top = Math.Max(0.0, Math.Min(1.0, centeredTop / canvasHeight));
            }

            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
            SyncPropertyEditorsFromSelection();
            UpdateSummary();
        }

        private void SelectAllElements_Click(object sender, RoutedEventArgs e)
        {
            SetLayoutTargetComboByTag(AllLayoutsSelectionTag);
            selectedLayoutKeys.Clear();
            selectedLayoutKeys.AddRange(GetAllLayoutKeys());
            isAllLayoutsSelection = true;
            HighlightSelectedElement();
            UpdateSelectionInfo();
            SyncPropertyEditorsFromSelection();
            RefreshResizeHandlePosition();
            RefreshLayerPanel();
        }

        private void ClearSelection_Click(object sender, RoutedEventArgs e)
        {
            selectedLayoutKeys.Clear();
            isAllLayoutsSelection = false;
            if (string.Equals(GetSelectedLayoutTag(), AllLayoutsSelectionTag, StringComparison.OrdinalIgnoreCase))
                SetLayoutTargetComboByTag("BackgroundImage");
            string key = GetSelectedLayoutKey();
            if (!string.IsNullOrWhiteSpace(key))
                selectedLayoutKeys.Add(key);
            HighlightSelectedElement();
            UpdateSelectionInfo();
            SyncPropertyEditorsFromSelection();
        }

        private void ScaleSelection_Click(object sender, RoutedEventArgs e)
        {
            double factor = ParseDouble(selectionScalePercentText.Text, 100) / 100.0;
            if (factor <= 0)
                return;
            ScaleLayouts(GetEffectiveSelectionKeys(), factor);
        }

        private void ScaleAllElements_Click(object sender, RoutedEventArgs e)
        {
            double factor = ParseDouble(selectionScalePercentText.Text, 100) / 100.0;
            if (factor <= 0)
                return;
            ScaleLayouts(GetAllLayoutKeys(), factor);
        }

        private void AlignSelection(AlignMode mode)
        {
            var selected = selectedLayoutKeys.Select(GetLayoutByKey).Where(x => x != null).ToList();
            if (selected.Count < 2)
                return;
            CaptureUndoState();
            ControlLayout anchor = selected.First();
            foreach (ControlLayout item in selected.Skip(1))
            {
                switch (mode)
                {
                    case AlignMode.Left:
                        item.Left = anchor.Left;
                        break;
                    case AlignMode.Right:
                        item.Left = anchor.Left + anchor.Width - item.Width;
                        break;
                    case AlignMode.Top:
                        item.Top = anchor.Top;
                        break;
                    case AlignMode.Bottom:
                        item.Top = anchor.Top + anchor.Height - item.Height;
                        break;
                    case AlignMode.CenterX:
                        {
                            double anchorCenterX = anchor.Left + anchor.Width * 0.5;
                            double itemCenterY = item.Top + item.Height * 0.5;
                            anchorCenterX = Math.Max(0.0, Math.Min(1.0, anchorCenterX));
                            itemCenterY = Math.Max(0.0, Math.Min(1.0, itemCenterY));
                            AnchorManager.SetAnchorsAndPivot(item, anchorCenterX, itemCenterY, editableLayout.WindowWidth, editableLayout.WindowHeight);
                        }
                        break;
                    case AlignMode.CenterY:
                        {
                            double anchorCenterY = anchor.Top + anchor.Height * 0.5;
                            double itemCenterX = item.Left + item.Width * 0.5;
                            anchorCenterY = Math.Max(0.0, Math.Min(1.0, anchorCenterY));
                            itemCenterX = Math.Max(0.0, Math.Min(1.0, itemCenterX));
                            AnchorManager.SetAnchorsAndPivot(item, itemCenterX, anchorCenterY, editableLayout.WindowWidth, editableLayout.WindowHeight);
                        }
                        break;
                }
            }
            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
            UpdateSummary();
        }

        private void DistributeSelection(bool horizontal)
        {
            var selected = selectedLayoutKeys
                .Select(key => new { Key = key, Layout = GetLayoutByKey(key) })
                .Where(x => x.Layout != null)
                .ToList();
            if (selected.Count < 3)
                return;
            CaptureUndoState();

            var sorted = horizontal
                ? selected.OrderBy(x => x.Layout.Left).ToList()
                : selected.OrderBy(x => x.Layout.Top).ToList();

            ControlLayout first = sorted.First().Layout;
            ControlLayout last = sorted.Last().Layout;
            double totalSpan = horizontal ? (last.Left - first.Left) : (last.Top - first.Top);
            if (totalSpan <= 0)
                return;
            double step = totalSpan / (sorted.Count - 1);

            for (int i = 1; i < sorted.Count - 1; i++)
            {
                if (horizontal)
                    sorted[i].Layout.Left = first.Left + step * i;
                else
                    sorted[i].Layout.Top = first.Top + step * i;
            }

            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
            UpdateSummary();
        }

        private void MatchSelectionSize(bool matchWidth)
        {
            var selected = selectedLayoutKeys
                .Select(GetLayoutByKey)
                .Where(layout => layout != null)
                .ToList();
            if (selected.Count < 2)
                return;

            CaptureUndoState();
            ControlLayout anchor = selected.First();
            double value = matchWidth ? Math.Max(10, anchor.Width) : Math.Max(10, anchor.Height);
            foreach (ControlLayout item in selected.Skip(1))
            {
                if (matchWidth)
                    item.Width = value;
                else
                    item.Height = value;
            }

            RefreshDesignOverlay();
            SyncLayoutJsonFromEditor();
            UpdateSummary();
        }

        private void ScaleLayouts(IEnumerable<string> keys, double factor)
        {
            var layouts = keys.Select(GetLayoutByKey).Where(x => x != null).ToList();
            if (layouts.Count == 0)
                return;

            // Determine if we're working with normalized (0..1) or absolute coordinates
            bool isNormalized = layouts.All(x => x.Left >= 0 && x.Left <= 1 && x.Top >= 0 && x.Top <= 1 &&
                                                  x.Width > 0 && x.Width <= 1 && x.Height > 0 && x.Height <= 1);

            if (isNormalized)
            {
                // For normalized coordinates: clamp factor to prevent extreme values
                double clampedFactor = Math.Max(0.5, Math.Min(1.5, factor));
                
                foreach (ControlLayout layout in layouts)
                {
                    // Simple uniform scaling with bounds checking for normalized space
                    double newWidth = Math.Max(0.01, Math.Min(1.0, layout.Width * clampedFactor));
                    double newHeight = Math.Max(0.01, Math.Min(1.0, layout.Height * clampedFactor));
                    
                    // Scale from center of each element individually
                    double centerX = layout.Left + layout.Width * 0.5;
                    double centerY = layout.Top + layout.Height * 0.5;
                    
                    layout.Left = Math.Max(0, Math.Min(1.0, centerX - newWidth * 0.5));
                    layout.Top = Math.Max(0, Math.Min(1.0, centerY - newHeight * 0.5));
                    layout.Width = newWidth;
                    layout.Height = newHeight;
                    
                    if (layout.FontSize > 0)
                        layout.FontSize = Math.Max(6, layout.FontSize * clampedFactor);
                }
            }
            else
            {
                // For absolute pixel coordinates: use group center scaling
                double minLeft = layouts.Min(x => x.Left);
                double minTop = layouts.Min(x => x.Top);
                double maxRight = layouts.Max(x => x.Left + x.Width);
                double maxBottom = layouts.Max(x => x.Top + x.Height);
                double groupCenterX = (minLeft + maxRight) * 0.5;
                double groupCenterY = (minTop + maxBottom) * 0.5;

                foreach (ControlLayout layout in layouts)
                {
                    double itemCenterX = layout.Left + layout.Width * 0.5;
                    double itemCenterY = layout.Top + layout.Height * 0.5;

                    double newItemCenterX = groupCenterX + (itemCenterX - groupCenterX) * factor;
                    double newItemCenterY = groupCenterY + (itemCenterY - groupCenterY) * factor;
                    double newWidth = Math.Max(1, layout.Width * factor);
                    double newHeight = Math.Max(1, layout.Height * factor);

                    layout.Left = newItemCenterX - newWidth * 0.5;
                    layout.Top = newItemCenterY - newHeight * 0.5;
                    layout.Width = newWidth;
                    layout.Height = newHeight;
                    
                    if (layout.FontSize > 0)
                        layout.FontSize = Math.Max(6, layout.FontSize * factor);
                }
            }

            RefreshDesignOverlay();
            RefreshDesignBackground();
            SyncLayoutJsonFromEditor();
            SyncPropertyEditorsFromSelection();
            UpdateSummary();
        }

        private void ScaleAllLayoutByWindowRatio(double oldWidth, double oldHeight, double newWidth, double newHeight)
        {
            double scaleX = newWidth / Math.Max(1, oldWidth);
            double scaleY = newHeight / Math.Max(1, oldHeight);
            foreach (string key in GetAllLayoutKeys())
            {
                ControlLayout layout = GetLayoutByKey(key);
                if (layout == null)
                    continue;

                bool leftIsNormalized = layout.Left >= 0.0 && layout.Left <= 1.0;
                bool topIsNormalized = layout.Top >= 0.0 && layout.Top <= 1.0;
                bool widthIsNormalized = layout.Width > 0.0 && layout.Width <= 1.0;
                bool heightIsNormalized = layout.Height > 0.0 && layout.Height <= 1.0;

                if (!leftIsNormalized)
                    layout.Left *= scaleX;
                if (!topIsNormalized)
                    layout.Top *= scaleY;
                if (!widthIsNormalized)
                    layout.Width = Math.Max(10, layout.Width * scaleX);
                if (!heightIsNormalized)
                    layout.Height = Math.Max(10, layout.Height * scaleY);

                if (layout.FontSize > 0)
                    layout.FontSize = Math.Max(6, layout.FontSize * Math.Min(scaleX, scaleY));
            }
        }

        private void ApplyCrop_Click(object sender, RoutedEventArgs e)
        {
            CaptureUndoState();
            editableLayout.BackgroundCrop.Enabled = enableCropCheck.IsChecked == true;
            editableLayout.BackgroundCrop.X = ParseDouble(cropXText.Text, 0);
            editableLayout.BackgroundCrop.Y = ParseDouble(cropYText.Text, 0);
            editableLayout.BackgroundCrop.Width = ParseDouble(cropWidthText.Text, 0);
            editableLayout.BackgroundCrop.Height = ParseDouble(cropHeightText.Text, 0);
            editableLayout.BackgroundCrop.RotationAngle = ParseDouble(cropRotateText.Text, 0);
            RefreshDesignBackground();
            SyncLayoutJsonFromEditor();
        }

        private void BackgroundStretchModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (editableLayout == null || backgroundStretchModeCombo.SelectedItem is not ComboBoxItem selectedItem)
                return;
            string selectedMode = Convert.ToString(selectedItem.Tag) ?? BackgroundStretchModes.Uniform;
            editableLayout.BackgroundStretchMode = selectedMode;
            RefreshDesignBackground();
            SyncLayoutJsonFromEditor();
            UpdateSummary();
            SaveProfileToPath(defaultProfilePath);
        }

        private void AnchorPresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressAnchorSelectionEvents)
                return;
            if (anchorPresetCombo?.SelectedItem is not ComboBoxItem selectedItem)
                return;
            string key = GetSelectedLayoutKey();
            ControlLayout target = GetLayoutByKey(key);
            if (target == null)
                return;
            target.AnchorPreset = Convert.ToString(selectedItem.Tag) ?? "TopLeft";
            SyncLayoutJsonFromEditor();
            UpdateSummary();
            SaveProfileToPath(defaultProfilePath);
        }

        private void SyncBackgroundStretchSelectionFromLayout()
        {
            if (backgroundStretchModeCombo == null)
                return;
            string mode = editableLayout?.BackgroundStretchMode;
            if (string.IsNullOrWhiteSpace(mode))
                mode = BackgroundStretchModes.Uniform;
            ComboBoxItem selectedItem = backgroundStretchModeCombo.Items
                .OfType<ComboBoxItem>()
                .FirstOrDefault(item => string.Equals(Convert.ToString(item.Tag), mode, StringComparison.OrdinalIgnoreCase));
            backgroundStretchModeCombo.SelectedItem = selectedItem ?? backgroundStretchModeCombo.Items.OfType<ComboBoxItem>().FirstOrDefault();
        }

        private void ApplyDesignBackgroundCropClip()
        {
            if (designBackgroundBitmap == null || editableLayout?.BackgroundCrop == null)
            {
                designBackgroundImage.Clip = null;
                return;
            }

            CropLayout crop = editableLayout.BackgroundCrop;
            if (!crop.Enabled || crop.Width <= 0 || crop.Height <= 0)
            {
                designBackgroundImage.Clip = null;
                return;
            }

            if (!UiLayoutMath.TryClampSourceCrop(crop, designBackgroundBitmap.PixelWidth, designBackgroundBitmap.PixelHeight, out Rect sourceCropRect))
            {
                designBackgroundImage.Clip = null;
                return;
            }

            Stretch stretch = UiLayoutMath.ResolveBackgroundStretchMode(editableLayout?.BackgroundStretchMode);
            if (!UiLayoutMath.TryMapSourceCropToDisplayRect(
                sourceCropRect,
                designBackgroundBitmap.PixelWidth,
                designBackgroundBitmap.PixelHeight,
                Math.Max(1, designBackgroundImage.Width),
                Math.Max(1, designBackgroundImage.Height),
                stretch,
                out Rect displayCropRect))
            {
                designBackgroundImage.Clip = null;
                return;
            }

            designBackgroundImage.Clip = new RectangleGeometry(displayCropRect);
        }

        private bool TryMapDisplayCropToSourceCrop(Rect displayCropRect, out Rect sourceCropRect)
        {
            sourceCropRect = Rect.Empty;
            if (designBackgroundBitmap == null)
                return false;
            Stretch stretch = UiLayoutMath.ResolveBackgroundStretchMode(editableLayout?.BackgroundStretchMode);
            return UiLayoutMath.TryMapDisplayCropToSourceRect(
                displayCropRect,
                designBackgroundBitmap.PixelWidth,
                designBackgroundBitmap.PixelHeight,
                Math.Max(1, designBackgroundImage.Width),
                Math.Max(1, designBackgroundImage.Height),
                stretch,
                out sourceCropRect);
        }

        private void SyncAnchorSelectionFromLayout(ControlLayout target)
        {
            if (anchorPresetCombo == null || target == null)
                return;
            string mode = string.IsNullOrWhiteSpace(target.AnchorPreset) ? "TopLeft" : target.AnchorPreset;
            suppressAnchorSelectionEvents = true;
            try
            {
                ComboBoxItem selected = anchorPresetCombo.Items.OfType<ComboBoxItem>()
                    .FirstOrDefault(item => string.Equals(Convert.ToString(item.Tag), mode, StringComparison.OrdinalIgnoreCase));
                anchorPresetCombo.SelectedItem = selected ?? anchorPresetCombo.Items.OfType<ComboBoxItem>().FirstOrDefault();
            }
            finally
            {
                suppressAnchorSelectionEvents = false;
            }
        }

        private void DrawCanvasRulers()
        {
            if (designTopRulerCanvas == null || designLeftRulerCanvas == null)
                return;
            DrawTopRuler();
            DrawLeftRuler();
        }

        private void DrawTopRuler()
        {
            designTopRulerCanvas.Children.Clear();
            designTopRulerCanvas.Width = Math.Max(1, designCanvas.Width);
            int max = (int)Math.Round(designCanvas.Width);
            for (int x = 0; x <= max; x += 10)
            {
                bool major = x % 50 == 0;
                double tickHeight = major ? 14 : 7;
                System.Windows.Shapes.Line tick = new System.Windows.Shapes.Line
                {
                    X1 = x,
                    X2 = x,
                    Y1 = 24 - tickHeight,
                    Y2 = 24,
                    Stroke = new SolidColorBrush(Color.FromRgb(154, 171, 188)),
                    StrokeThickness = major ? 1.2 : 0.8
                };
                designTopRulerCanvas.Children.Add(tick);
                if (major)
                {
                    TextBlock label = new TextBlock
                    {
                        Text = x.ToString(),
                        Foreground = new SolidColorBrush(Color.FromRgb(193, 206, 219)),
                        FontSize = 9
                    };
                    Canvas.SetLeft(label, x + 2);
                    Canvas.SetTop(label, 1);
                    designTopRulerCanvas.Children.Add(label);
                }
            }
        }

        private void DrawLeftRuler()
        {
            designLeftRulerCanvas.Children.Clear();
            designLeftRulerCanvas.Height = Math.Max(1, designCanvas.Height);
            int max = (int)Math.Round(designCanvas.Height);
            for (int y = 0; y <= max; y += 10)
            {
                bool major = y % 50 == 0;
                double tickWidth = major ? 14 : 7;
                System.Windows.Shapes.Line tick = new System.Windows.Shapes.Line
                {
                    X1 = 24 - tickWidth,
                    X2 = 24,
                    Y1 = y,
                    Y2 = y,
                    Stroke = new SolidColorBrush(Color.FromRgb(154, 171, 188)),
                    StrokeThickness = major ? 1.2 : 0.8
                };
                designLeftRulerCanvas.Children.Add(tick);
                if (major)
                {
                    TextBlock label = new TextBlock
                    {
                        Text = y.ToString(),
                        Foreground = new SolidColorBrush(Color.FromRgb(193, 206, 219)),
                        FontSize = 9,
                        LayoutTransform = new RotateTransform(-90)
                    };
                    Canvas.SetLeft(label, 2);
                    Canvas.SetTop(label, y + 2);
                    designLeftRulerCanvas.Children.Add(label);
                }
            }
        }

        private void CropRotateSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (cropRotateText == null)
                return;
            cropRotateText.Text = e.NewValue.ToString("0.##");
        }

        private double ParseDouble(string text, double fallback)
        {
            return double.TryParse(text, out double result) ? result : fallback;
        }

        private void SettingsSearchButton_Click(object sender, RoutedEventArgs e)
        {
            NavigateToSettingBySearch(settingsSearchText.Text);
        }

        private void SettingsSearchText_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != System.Windows.Input.Key.Enter)
                return;
            NavigateToSettingBySearch(settingsSearchText.Text);
            e.Handled = true;
        }

        private void NavigateToSettingBySearch(string query)
        {
            string q = (query ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(q))
            {
                settingsSearchResultText.Text = "Arama ifadesi girin.";
                return;
            }

            if (ContainsAny(q, "tema", "renk", "font", "ikon", "css", "arka plan", "splash", "slayt", "medya"))
            {
                QuickNavDesignAppearance_Click(this, new RoutedEventArgs());
                if (ContainsAny(q, "splash", "slayt"))
                {
                    designerPanelTabControl.SelectedItem = tabDesignerBackgroundMedia;
                    splashImagePathText.Focus();
                    settingsSearchResultText.Text = "Bulundu: Tasarım ve Görünüm > Splash ve Slaytlar";
                }
                else if (ContainsAny(q, "arka plan", "medya"))
                {
                    designerPanelTabControl.SelectedItem = tabDesignerBackgroundMedia;
                    backgroundImageText.Focus();
                    settingsSearchResultText.Text = "Bulundu: Tasarım ve Görünüm > Arka Plan Galerisi";
                }
                else if (ContainsAny(q, "css"))
                {
                    designerPanelTabControl.SelectedItem = tabDesignerTheme;
                    customCssText.Focus();
                    settingsSearchResultText.Text = "Bulundu: Tasarım ve Görünüm > Ozel CSS Duzenleyicisi";
                }
                else
                {
                    designerPanelTabControl.SelectedItem = tabDesignerTheme;
                    themeNameText.Focus();
                    settingsSearchResultText.Text = "Bulundu: Tasarım ve Görünüm > Tema Düzenleyicisi";
                }
                return;
            }

            if (ContainsAny(q, "yerleşim", "hizala", "ızgara", "json", "bileşen", "katman"))
            {
                mainTabControl.SelectedItem = tabDesigner;
                if (ContainsAny(q, "json"))
                {
                    designerPanelTabControl.SelectedItem = tabDesignerJson;
                    layoutJsonText.Focus();
                    settingsSearchResultText.Text = "Bulundu: Tasarım ve Görünüm > JSON";
                }
                else if (ContainsAny(q, "ızgara", "kilavuz"))
                {
                    designerPanelTabControl.SelectedItem = tabDesignerGrid;
                    gridSizeText.Focus();
                    settingsSearchResultText.Text = "Bulundu: Tasarım ve Görünüm > Izgara ve Kılavuz";
                }
                else if (ContainsAny(q, "bileşen", "font", "yazı tipi"))
                {
                    designerPanelTabControl.SelectedItem = tabDesignerComponent;
                    layoutFontFamilyCombo.Focus();
                    settingsSearchResultText.Text = "Bulundu: Tasarım ve Görünüm > Bileşen ve Yazı Tipi";
                }
                else
                {
                    designerPanelTabControl.SelectedItem = tabDesignerLayoutTools;
                    layerListBox.Focus();
                    settingsSearchResultText.Text = "Bulundu: Tasarım ve Görünüm > Yerleşim ve Hizalama";
                }
                return;
            }

            if (ContainsAny(q, "imza", "güvenlik", "sertifika", "pfx", "timestamp", "lisans", "readme", "discord", "donanım", "mini oyun", "entegrasyon"))
            {
                mainTabControl.SelectedItem = tabAdvanced;
                if (ContainsAny(q, "imza", "sertifika", "pfx", "timestamp"))
                {
                    advancedSettingsTabControl.SelectedItem = tabAdvancedSecurity;
                    signEnableCheck.Focus();
                    settingsSearchResultText.Text = "Bulundu: Teknik ve Güvenlik > Güvenlik ve Sistem";
                }
                else if (ContainsAny(q, "discord", "entegrasyon"))
                {
                    advancedSettingsTabControl.SelectedItem = tabAdvancedDiscord;
                    discordApplicationIdText.Focus();
                    settingsSearchResultText.Text = "Bulundu: Teknik ve Güvenlik > Entegrasyonlar";
                }
                else if (ContainsAny(q, "donanım", "mini oyun", "cpu", "gpu", "ram"))
                {
                    advancedSettingsTabControl.SelectedItem = tabAdvancedExperience;
                    minCpuCoresText.Focus();
                    settingsSearchResultText.Text = "Bulundu: Teknik ve Güvenlik > Deneyim";
                }
                else
                {
                    advancedSettingsTabControl.SelectedItem = tabAdvancedInfo;
                    installerLanguageCombo.Focus();
                    settingsSearchResultText.Text = "Bulundu: Teknik ve Güvenlik > Kimlik ve Arayüz";
                }
                return;
            }

            if (ContainsAny(q, "paket", "çıktı", "kaynak", "profil", "disk", "sıkıştırma"))
            {
                QuickNavPackaging_Click(this, new RoutedEventArgs());
                packageNameText.Focus();
                settingsSearchResultText.Text = "Bulundu: Kurulum Paketi";
                return;
            }

            settingsSearchResultText.Text = "Sonuc bulunamadi. Farkli bir anahtar kelime deneyin.";
        }

        private static bool ContainsAny(string value, params string[] tokens)
        {
            if (string.IsNullOrWhiteSpace(value) || tokens == null || tokens.Length == 0)
                return false;
            foreach (string token in tokens)
            {
                if (!string.IsNullOrWhiteSpace(token) && value.Contains(token, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private void RunPreBuildValidation_Click(object sender, RoutedEventArgs e)
        {
            RunPreBuildValidation();
        }

        private bool RunPreBuildValidation()
        {
            ResetValidationVisuals();
            validationIssuesList.Items.Clear();
            List<string> blockingErrors = new List<string>();
            List<string> warnings = new List<string>();

            string gameSource = gameSourceText.Text.Trim();
            string docsSource = documentsSourceText.Text.Trim();
            string outputDirectory = outputDirectoryText.Text.Trim();

            if (!Directory.Exists(gameSource))
            {
                blockingErrors.Add("Oyun dosya klasoru bulunamadi.");
                MarkValidationError(gameSourceText);
            }
            if (!Directory.Exists(docsSource))
            {
                blockingErrors.Add("Belgeler klasoru bulunamadi.");
                MarkValidationError(documentsSourceText);
            }
            if (string.IsNullOrWhiteSpace(outputDirectory))
            {
                blockingErrors.Add("Cikti klasoru bos olamaz.");
                MarkValidationError(outputDirectoryText);
            }
            if (signEnableCheck.IsChecked == true)
            {
                if (string.IsNullOrWhiteSpace(signToolPathText.Text) || !File.Exists(signToolPathText.Text.Trim()))
                {
                    blockingErrors.Add("Imzalama aktifken imzalama araci yolu gecerli olmali.");
                    MarkValidationError(signToolPathText);
                }
                if (string.IsNullOrWhiteSpace(signPfxPathText.Text) || !File.Exists(signPfxPathText.Text.Trim()))
                {
                    blockingErrors.Add("Imzalama aktifken PFX dosyasi gecerli olmali.");
                    MarkValidationError(signPfxPathText);
                }
            }

            if (enableCustomCssCheck.IsChecked == true && string.IsNullOrWhiteSpace(customCssText.Text))
            {
                warnings.Add("Ozel CSS etkin, ancak CSS icerigi bos.");
                MarkValidationError(customCssText);
            }

            if (string.IsNullOrWhiteSpace(packageNameText.Text))
            {
                warnings.Add("Paket adi bos. Varsayilan ad kullanilacak.");
                MarkValidationError(packageNameText);
            }

            foreach (string item in blockingErrors)
                validationIssuesList.Items.Add("[HATA] " + item);
            foreach (string item in warnings)
                validationIssuesList.Items.Add("[UYARI] " + item);

            if (blockingErrors.Count == 0 && warnings.Count == 0)
            {
                validationIssuesList.Items.Add("Dogrulama basarili. Build icin hazir.");
                validationStatusText.Text = "Dogrulama basarili.";
                statusText.Text = "Build oncesi dogrulama basarili.";
                return true;
            }

            if (blockingErrors.Count == 0)
            {
                validationStatusText.Text = $"Dogrulama tamamlandi: {warnings.Count} uyari.";
                statusText.Text = "Uyarilar var, build devam edebilir.";
                return true;
            }

            validationStatusText.Text = $"Dogrulama basarisiz: {blockingErrors.Count} hata.";
            statusText.Text = "Build once dogrulama hatalari giderilmeli.";
            return false;
        }

        private void ResetValidationVisuals()
        {
            foreach (System.Windows.Controls.Control control in GetValidationControls())
            {
                control.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
                control.ClearValue(System.Windows.Controls.Control.BorderThicknessProperty);
            }
        }

        private IEnumerable<System.Windows.Controls.Control> GetValidationControls()
        {
            yield return gameSourceText;
            yield return documentsSourceText;
            yield return outputDirectoryText;
            yield return packageNameText;
            yield return signToolPathText;
            yield return signPfxPathText;
            yield return customCssText;
        }

        private static void MarkValidationError(System.Windows.Controls.Control control)
        {
            control.BorderBrush = Brushes.OrangeRed;
            control.BorderThickness = new Thickness(2);
        }

        private void UpdateLastBuildSummary(string result, string outputPath)
        {
            TimeSpan elapsed = buildStartedAtUtc.HasValue ? DateTime.UtcNow - buildStartedAtUtc.Value : TimeSpan.Zero;
            string elapsedText = elapsed.TotalSeconds <= 0 ? "-" : elapsed.ToString(@"mm\:ss");
            lastBuildResultText.Text = "Sonuc: " + result;
            lastBuildDurationText.Text = "Sure: " + elapsedText;
            lastBuildOutputText.Text = "Cikti: " + (string.IsNullOrWhiteSpace(outputPath) ? "-" : outputPath);
        }

        private async void BuildPackage_Click(object sender, RoutedEventArgs e)
        {
            if (!RunPreBuildValidation())
            {
                System.Windows.MessageBox.Show("Build oncesi dogrulama hatalari var. Lutfen listelenen hatalari duzeltin.", "Dogrulama", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            BuildRequest request;
            try
            {
                request = BuildRequestFromUi();
            }
            catch (Exception ex)
            {
                statusText.Text = "Hata: " + ex.Message;
                System.Windows.MessageBox.Show("Paketleme başlatılamadı: " + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                buildStartedAtUtc = DateTime.UtcNow;
                SetBuildState(true);
                logList.Items.Clear();
                verificationReportList.Items.Clear();
                buildVerificationLines.Clear();
                AddLog("Paketleme başladı.");
                progressDetailText.Text = "Hazırlanıyor...";
                statusText.Text = "Paketleme sürüyor...";
                buildProgressBar.Value = 0;

                buildCancellationTokenSource = new CancellationTokenSource();
                IProgress<BuildProgressInfo> progress = new Progress<BuildProgressInfo>(UpdateBuildProgress);

                await Task.Run(() => BuildPackageInternal(request, progress, buildCancellationTokenSource.Token));
                WriteVerificationReportJson(request.OutputExePath);

                statusText.Text = "Paket oluşturuldu: " + request.OutputExePath;
                progressDetailText.Text = "Tamamlandı";
                buildProgressBar.Value = 100;
                AddLog("Paketleme başarıyla tamamlandı.");
                foreach (string line in buildVerificationLines)
                    verificationReportList.Items.Add(line);
                UpdateLastBuildSummary("Basarili", request.OutputExePath);
                System.Windows.MessageBox.Show("Kurulum paketi başarıyla oluşturuldu.", "Başarılı", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                statusText.Text = "Paketleme iptal edildi.";
                progressDetailText.Text = "İptal edildi";
                AddLog("Paketleme kullanıcı tarafından iptal edildi.");
                UpdateLastBuildSummary("Iptal edildi", string.Empty);
            }
            catch (Exception ex)
            {
                statusText.Text = "Hata: " + ex.Message;
                AddLog("Hata: " + ex.Message);
                UpdateLastBuildSummary("Hata", string.Empty);
                System.Windows.MessageBox.Show("Paket oluşturma hatası: " + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                buildCancellationTokenSource?.Dispose();
                buildCancellationTokenSource = null;
                SetBuildState(false);
                buildStartedAtUtc = null;
            }
        }

        private void BackToLauncher_Click(object sender, RoutedEventArgs e)
        {
            SaveProfileToPath(defaultProfilePath);
            LauncherWindow window = new LauncherWindow();
            window.Show();
            Close();
        }

        private void QuickNavPackaging_Click(object sender, RoutedEventArgs e)
        {
            mainTabControl.SelectedItem = tabPackaging;
        }

        private void QuickNavDesignAppearance_Click(object sender, RoutedEventArgs e)
        {
            mainTabControl.SelectedItem = tabDesigner;
            designerPanelTabControl.SelectedItem = tabDesignerBackgroundMedia;
        }

        private void QuickNavSecurity_Click(object sender, RoutedEventArgs e)
        {
            mainTabControl.SelectedItem = tabAdvanced;
            advancedSettingsTabControl.SelectedItem = tabAdvancedSecurity;
        }

        private void QuickNavBuild_Click(object sender, RoutedEventArgs e)
        {
            mainTabControl.SelectedItem = tabPackaging;
            buildButton.Focus();
        }

        private void FavoriteBackground_Click(object sender, RoutedEventArgs e)
        {
            QuickNavDesignAppearance_Click(sender, e);
            designerPanelTabControl.SelectedItem = tabDesignerBackgroundMedia;
            backgroundImageText.Focus();
        }

        private void FavoriteTheme_Click(object sender, RoutedEventArgs e)
        {
            QuickNavDesignAppearance_Click(sender, e);
            designerPanelTabControl.SelectedItem = tabDesignerTheme;
            themeNameText.Focus();
        }

        private void FavoriteSigning_Click(object sender, RoutedEventArgs e)
        {
            QuickNavSecurity_Click(sender, e);
            signEnableCheck.Focus();
        }

        private void FavoriteOutput_Click(object sender, RoutedEventArgs e)
        {
            QuickNavPackaging_Click(sender, e);
            outputDirectoryText.Focus();
        }

        private void FormUndo_Click(object sender, RoutedEventArgs e)
        {
            UndoFormState();
        }

        private void FormRedo_Click(object sender, RoutedEventArgs e)
        {
            RedoFormState();
        }

        private void ConditionalVisibilityChanged(object sender, RoutedEventArgs e)
        {
            UpdateConditionalVisibility();
        }

        private void UpdateConditionalVisibility()
        {
            if (signingOptionsPanel != null)
                signingOptionsPanel.Visibility = signEnableCheck.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            if (customCssOptionsPanel != null)
                customCssOptionsPanel.Visibility = enableCustomCssCheck.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        }

        private void PreviewInstaller_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                InstallerConfiguration previewConfig = BuildPreviewConfiguration();
                MainWindow window = new MainWindow(previewConfig, true, AppContext.BaseDirectory);
                window.Show();
                AddLog("Kurulum önizleme penceresi açıldı.");
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show("Önizleme açılamadı: " + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CancelBuild_Click(object sender, RoutedEventArgs e)
        {
            buildCancellationTokenSource?.Cancel();
        }

        private void SaveProfile_Click(object sender, RoutedEventArgs e)
        {
            SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "Oluşturucu Profili|*.json",
                FileName = MakeSafeFileName(profileNameText.Text.Trim()) + ".json",
                InitialDirectory = Path.GetDirectoryName(defaultProfilePath)
            };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                SaveProfileToPath(dialog.FileName);
                statusText.Text = "Profil kaydedildi: " + dialog.FileName;
                AddLog("Profil kaydedildi: " + dialog.FileName);
            }
        }

        private void LoadProfile_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Filter = "Oluşturucu Profili|*.json"
            };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                LoadProfileIfExists(dialog.FileName);
                statusText.Text = "Profil yüklendi: " + dialog.FileName;
                AddLog("Profil yüklendi: " + dialog.FileName);
            }
        }

        private void CompareProfile_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Filter = "Oluşturucu Profili|*.json"
            };
            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                return;

            try
            {
                string json = File.ReadAllText(dialog.FileName);
                CreatorProfile target = JsonSerializer.Deserialize<CreatorProfile>(json);
                if (target == null)
                    throw new InvalidOperationException("Profil dosyası okunamadı.");

                CreatorProfile current = BuildProfileFromUi();
                List<string> differences = BuildProfileDifferences(current, target);
                if (differences.Count == 0)
                {
                    statusText.Text = "Profil kıyas: Fark bulunmadı.";
                    AddLog("Profil kıyas tamamlandı: fark yok.");
                    System.Windows.MessageBox.Show("Seçilen profil ile mevcut ayarlar birebir aynı.", "Profil Kıyas", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                statusText.Text = $"Profil kıyas: {differences.Count} fark bulundu.";
                AddLog($"Profil kıyas tamamlandı: {differences.Count} fark.");
                ShowReportWindow("Profil Kıyas Raporu", differences);
            }
            catch (Exception ex)
            {
                statusText.Text = "Profil kıyas hatası: " + ex.Message;
                System.Windows.MessageBox.Show("Profil kıyaslanamadı: " + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static List<string> BuildProfileDifferences(CreatorProfile left, CreatorProfile right)
        {
            Dictionary<string, string> leftMap = FlattenJson(JsonDocument.Parse(JsonSerializer.Serialize(left)).RootElement);
            Dictionary<string, string> rightMap = FlattenJson(JsonDocument.Parse(JsonSerializer.Serialize(right)).RootElement);
            SortedSet<string> keys = new SortedSet<string>(leftMap.Keys, StringComparer.OrdinalIgnoreCase);
            keys.UnionWith(rightMap.Keys);

            List<string> differences = new List<string>();
            foreach (string key in keys)
            {
                leftMap.TryGetValue(key, out string leftValue);
                rightMap.TryGetValue(key, out string rightValue);
                if (string.Equals(leftValue ?? string.Empty, rightValue ?? string.Empty, StringComparison.Ordinal))
                    continue;
                differences.Add($"{key} | Mevcut: {leftValue ?? "(boş)"} | Seçili: {rightValue ?? "(boş)"}");
            }
            return differences;
        }

        private static Dictionary<string, string> FlattenJson(JsonElement root)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            FlattenJsonRecursive(root, string.Empty, result);
            return result;
        }

        private static void FlattenJsonRecursive(JsonElement element, string path, Dictionary<string, string> output)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (JsonProperty property in element.EnumerateObject())
                    {
                        string childPath = string.IsNullOrWhiteSpace(path) ? property.Name : $"{path}.{property.Name}";
                        FlattenJsonRecursive(property.Value, childPath, output);
                    }
                    break;
                case JsonValueKind.Array:
                    int index = 0;
                    foreach (JsonElement item in element.EnumerateArray())
                    {
                        FlattenJsonRecursive(item, $"{path}[{index}]", output);
                        index++;
                    }
                    if (index == 0 && !string.IsNullOrWhiteSpace(path))
                        output[path] = "[]";
                    break;
                case JsonValueKind.Null:
                    if (!string.IsNullOrWhiteSpace(path))
                        output[path] = "(null)";
                    break;
                case JsonValueKind.String:
                    if (!string.IsNullOrWhiteSpace(path))
                        output[path] = element.GetString() ?? string.Empty;
                    break;
                default:
                    if (!string.IsNullOrWhiteSpace(path))
                        output[path] = element.ToString();
                    break;
            }
        }

        private void ValidateThemePackage_Click(object sender, RoutedEventArgs e)
        {
            List<string> report = new List<string>();
            bool hasError = false;

            ValidateThemePackageFile("Tema paketi", themePackagePathText.Text.Trim(), new[] { ".nexustheme", ".zip" }, report, ref hasError, requireArchiveAssets: true);
            ValidateThemePackageFile("Efekt paketi", effectPackagePathText.Text.Trim(), new[] { ".zip", ".json" }, report, ref hasError, requireArchiveAssets: false);
            ValidateThemePackageFile("Yazı tipi paketi", fontPackagePathText.Text.Trim(), new[] { ".zip", ".ttf", ".otf" }, report, ref hasError, requireArchiveAssets: false, requireFontAsset: true);

            if (report.Count == 0)
                report.Add("Kontrol edilecek paket yolu girilmedi.");

            SetThemeQualityStatus(hasError ? "ERROR" : "INFO", hasError ? "Tema dogrulama: Hata var." : "Tema dogrulama: Basarili.");
            ShowReportWindow("Tema Paket Doğrulama", report);
        }

        private void ValidateThemePackageFile(string label, string path, string[] allowedExtensions, List<string> report, ref bool hasError, bool requireArchiveAssets, bool requireFontAsset = false)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                report.Add($"[UYARI] {label}: Yol boş.");
                return;
            }

            if (!File.Exists(path))
            {
                report.Add($"[HATA] {label}: Dosya bulunamadı -> {path}");
                hasError = true;
                return;
            }

            string extension = Path.GetExtension(path) ?? string.Empty;
            if (!allowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            {
                report.Add($"[HATA] {label}: Desteklenmeyen uzantı -> {extension}");
                hasError = true;
                return;
            }

            FileInfo file = new FileInfo(path);
            if (file.Length <= 0)
            {
                report.Add($"[HATA] {label}: Dosya boş.");
                hasError = true;
                return;
            }

            if (string.Equals(extension, ".json", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    JsonDocument.Parse(File.ReadAllText(path)).Dispose();
                    report.Add($"[OK] {label}: JSON geçerli.");
                }
                catch (Exception ex)
                {
                    report.Add($"[HATA] {label}: JSON bozuk -> {ex.Message}");
                    hasError = true;
                }
                return;
            }

            if (!string.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".nexustheme", StringComparison.OrdinalIgnoreCase))
            {
                report.Add($"[OK] {label}: Dosya bulundu ({file.Length / 1024} KB).");
                return;
            }

            try
            {
                using ZipArchive archive = ZipFile.OpenRead(path);
                int entryCount = archive.Entries.Count;
                bool hasVisualAsset = archive.Entries.Any(entry =>
                    entry.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                    entry.FullName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                    entry.FullName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                    entry.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                    entry.FullName.EndsWith(".css", StringComparison.OrdinalIgnoreCase));
                bool hasFontAsset = archive.Entries.Any(entry =>
                    entry.FullName.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) ||
                    entry.FullName.EndsWith(".otf", StringComparison.OrdinalIgnoreCase));

                if (entryCount == 0)
                {
                    report.Add($"[HATA] {label}: Arşiv boş.");
                    hasError = true;
                    return;
                }
                if (requireArchiveAssets && !hasVisualAsset)
                {
                    report.Add($"[HATA] {label}: Arşivde görsel/tema varlığı bulunamadı.");
                    hasError = true;
                    return;
                }
                if (requireFontAsset && !hasFontAsset)
                {
                    report.Add($"[HATA] {label}: Arşivde yazı tipi dosyası yok (.ttf/.otf).");
                    hasError = true;
                    return;
                }
                report.Add($"[OK] {label}: Arşiv doğrulandı ({entryCount} dosya).");
            }
            catch (Exception ex)
            {
                report.Add($"[HATA] {label}: Arşiv açılamadı -> {ex.Message}");
                hasError = true;
            }
        }

        private void RunContrastCheck_Click(object sender, RoutedEventArgs e)
        {
            RuntimeThemePalette palette = ResolveCreatorThemePalette(themeNameText?.Text, GetSelectedThemeMode());
            List<ThemeAuditIssue> issues = ThemeAuditService.Analyze(palette);
            if (issues.Count == 0)
            {
                SetThemeQualityStatus("PASS", "Kontrast kontrolu: Tum kontroller AA/AAA seviyesinde.");
                System.Windows.MessageBox.Show("Tema kontrast taramasi tamamlandi.\nKritik veya uyari bulunmadi.",
                    "Kontrast Kontrolü",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            int errorCount = issues.Count(i => string.Equals(i.Severity, "Error", StringComparison.OrdinalIgnoreCase));
            int warningCount = issues.Count(i => string.Equals(i.Severity, "Warning", StringComparison.OrdinalIgnoreCase));
            SetThemeQualityStatus(errorCount > 0 ? "ERROR" : "WARN", $"Kontrast kontrolu: {errorCount} hata, {warningCount} uyari");
            string detail = string.Join(Environment.NewLine, issues.Select(i => $"- [{i.Severity}] {i.Component}: {i.Message}"));
            System.Windows.MessageBox.Show($"Tema: {themeNameText?.Text} ({GetSelectedThemeMode()})\n{themeQualitySeverityText?.Text}: {themeQualityStatusText.Text}\n\n{detail}",
                "Kontrast Kontrolü",
                MessageBoxButton.OK,
                errorCount > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
        }

        private void SetThemeQualityStatus(string severity, string message)
        {
            string normalized = (severity ?? string.Empty).Trim().ToUpperInvariant();
            string label = normalized switch
            {
                "PASS" => "GECTI",
                "WARN" => "UYARI",
                "ERROR" => "HATA",
                _ => "BILGI"
            };

            Color fallbackColor = normalized switch
            {
                "PASS" => Color.FromRgb(22, 163, 74),
                "WARN" => Color.FromRgb(202, 138, 4),
                "ERROR" => Color.FromRgb(220, 38, 38),
                _ => Color.FromRgb(148, 163, 184)
            };

            SolidColorBrush statusBrush = new SolidColorBrush(fallbackColor);
            statusBrush.Freeze();
            if (themeQualitySeverityText != null)
            {
                themeQualitySeverityText.Text = label;
                themeQualitySeverityText.Foreground = statusBrush;
            }

            if (themeQualityStatusText != null)
            {
                themeQualityStatusText.Text = message;
                themeQualityStatusText.Foreground = statusBrush;
            }
            AddLog($"Tema kalite [{label}]: {message}");
        }

        private static bool TryParseSolidColor(string colorText, out Color color)
        {
            color = Colors.Transparent;
            try
            {
                object value = new BrushConverter().ConvertFromString(colorText);
                if (value is SolidColorBrush solid)
                {
                    color = solid.Color;
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private static double CalculateContrastRatio(Color colorA, Color colorB)
        {
            double lumA = CalculateRelativeLuminance(colorA);
            double lumB = CalculateRelativeLuminance(colorB);
            double bright = Math.Max(lumA, lumB);
            double dark = Math.Min(lumA, lumB);
            return (bright + 0.05) / (dark + 0.05);
        }

        private static double CalculateRelativeLuminance(Color color)
        {
            double r = NormalizeSrgb(color.R / 255.0);
            double g = NormalizeSrgb(color.G / 255.0);
            double b = NormalizeSrgb(color.B / 255.0);
            return (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
        }

        private static double NormalizeSrgb(double channel)
        {
            return channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }

        private void ShowReportWindow(string title, List<string> lines)
        {
            Window reportWindow = new Window
            {
                Title = title,
                Width = 980,
                Height = 640,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                Background = (Brush)FindResource("AppPanelBrush")
            };

            StringBuilder builder = new StringBuilder();
            foreach (string line in lines)
                builder.AppendLine(line);

            System.Windows.Controls.TextBox reportText = new System.Windows.Controls.TextBox
            {
                Text = builder.ToString(),
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(12),
                Background = (Brush)FindResource("AppControlBgBrush"),
                Foreground = (Brush)FindResource("AppTextBrush"),
                BorderBrush = (Brush)FindResource("AppBorderBrush")
            };

            reportWindow.Content = reportText;
            reportWindow.ShowDialog();
        }

        private string SelectFolder(string selectedPath)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                if (!string.IsNullOrWhiteSpace(selectedPath) && Directory.Exists(selectedPath))
                    dialog.SelectedPath = selectedPath;
                return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dialog.SelectedPath : string.Empty;
            }
        }

        private string CopyAssetIfExists(string sourcePath, string resourcesDirectory)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
                return string.Empty;

            if (!File.Exists(sourcePath))
            {
                AddLog($"Uyarı: Kaynak dosya bulunamadı, atlandı: {sourcePath}");
                return string.Empty;
            }

            try
            {
                string fileName = Path.GetFileName(sourcePath);
                string targetPath = Path.Combine(resourcesDirectory, fileName);
                File.Copy(sourcePath, targetPath, true);
                return fileName;
            }
            catch (Exception ex)
            {
                AddLog($"Hata: Dosya kopyalanamadı '{sourcePath}' => {ex.Message}");
                return string.Empty;
            }
        }

        private void BuildPackageInternal(BuildRequest request, IProgress<BuildProgressInfo> progress, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!Directory.Exists(request.OutputDirectory))
                Directory.CreateDirectory(request.OutputDirectory);

            string stagingDirectory = Path.Combine(Path.GetTempPath(), "AO_PackageStaging_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stagingDirectory);
            string resourcesDirectory = Path.Combine(stagingDirectory, "Resources");
            Directory.CreateDirectory(resourcesDirectory);
            string temporaryTemplateDirectory = string.Empty;

            try
            {
                bool useLzma2External = string.Equals(request.Product?.CompressionAlgorithm, "LZMA2", StringComparison.OrdinalIgnoreCase)
                                        && !string.IsNullOrWhiteSpace(request.Product?.ExternalCompressorPath)
                                        && File.Exists(request.Product.ExternalCompressorPath);
                string gameArchiveName = useLzma2External ? "GameFiles.7z" : "GameFiles.zip";
                string documentsArchiveName = useLzma2External ? "DocumentsFiles.7z" : "DocumentsFiles.zip";
                string gameArchivePath = Path.Combine(resourcesDirectory, gameArchiveName);
                string documentsArchivePath = Path.Combine(resourcesDirectory, documentsArchiveName);
                DeleteFileIfExists(gameArchivePath);
                DeleteFileIfExists(documentsArchivePath);

                List<string> gameFiles = Directory.GetFiles(request.GameSourceDirectory, "*", SearchOption.AllDirectories).ToList();
                List<string> documentFiles = Directory.GetFiles(request.DocumentsSourceDirectory, "*", SearchOption.AllDirectories).ToList();
                gameFiles = ApplyFileFilters(gameFiles, request.GameSourceDirectory, request.FileFilters);
                documentFiles = ApplyFileFilters(documentFiles, request.DocumentsSourceDirectory, request.FileFilters);
                long totalBytes = SumFileSizes(gameFiles) + SumFileSizes(documentFiles);
                totalBytes += GetFileLengthOrZero(request.BackgroundImagePath) + GetFileLengthOrZero(request.MusicFilePath);
                totalBytes += GetFileLengthOrZero(request.Splash.ImagePath);
                totalBytes += request.Slides.ImagePaths.Select(GetFileLengthOrZero).Sum();
                totalBytes += GetFileLengthOrZero(request.TemplateExePath);
                if (totalBytes <= 0)
                    totalBytes = 1;

                long processedBytes = 0;
                progress.Report(new BuildProgressInfo("Oyun dosyaları sıkıştırılıyor", 0, totalBytes, gameArchiveName));
                CreateArchiveWithProgress(request, request.GameSourceDirectory, gameFiles, gameArchivePath, ref processedBytes, totalBytes, progress, cancellationToken);

                progress.Report(new BuildProgressInfo("Belgeler dosyaları sıkıştırılıyor", processedBytes, totalBytes, documentsArchiveName));
                CreateArchiveWithProgress(request, request.DocumentsSourceDirectory, documentFiles, documentsArchivePath, ref processedBytes, totalBytes, progress, cancellationToken);

                string backgroundFileName = CopyAssetWithProgress(request.BackgroundImagePath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
                string musicFileName = CopyAssetWithProgress(request.MusicFilePath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
                string splashFileName = CopyAssetWithProgress(request.Splash.ImagePath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
                List<string> slideFileNames = CopyAssetsWithProgress(request.Slides.ImagePaths, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
                GamingExperienceConfiguration packagedGaming = PrepareGamingAssetsForPackage(request.Gaming, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);

                ProductConfiguration productConfiguration = request.Product ?? new ProductConfiguration();
                if (useLzma2External)
                {
                    string compressorFileName = Path.GetFileName(productConfiguration.ExternalCompressorPath);
                    string targetCompressorPath = Path.Combine(resourcesDirectory, compressorFileName);
                    File.Copy(productConfiguration.ExternalCompressorPath, targetCompressorPath, true);
                    productConfiguration.ExternalCompressorPath = @"Resources\" + compressorFileName;
                }
                else
                {
                    productConfiguration.ExternalCompressorPath = string.Empty;
                }

                InstallerConfiguration configuration = new InstallerConfiguration
                {
                    PackageName = request.PackageName,
                    GameExecutableName = request.GameExecutableName,
                    WarnWhenExecutableMissing = request.WarnWhenExecutableMissing,
                    PreferredInstallPath = string.Empty,
                    GameSourceDirectory = string.Empty,
                    DocumentsSourceDirectory = string.Empty,
                    GamePayloadZipPath = @"Resources\" + gameArchiveName,
                    DocumentsPayloadZipPath = @"Resources\" + documentsArchiveName,
                    BackgroundImagePath = string.IsNullOrWhiteSpace(backgroundFileName) ? string.Empty : @"Resources\" + backgroundFileName,
                    MusicFilePath = string.IsNullOrWhiteSpace(musicFileName) ? string.Empty : @"Resources\" + musicFileName,
                    Layout = request.Layout,
                    Branding = request.Branding,
                    Signing = request.Signing,
                    FileFilters = request.FileFilters,
                    Preflight = request.Preflight,
                    Product = productConfiguration,
                    Ui = request.Ui,
                    InstallBehavior = request.InstallBehavior,
                    Integration = request.Integration,
                    Outputs = request.Outputs,
                    Scripting = request.Scripting,
                    Services = request.Services,
                    Cloud = request.Cloud,
                    Updater = request.Updater,
                    CiCd = request.CiCd,
                    Plugins = request.Plugins,
                    Localization = request.Localization,
                    Gaming = packagedGaming,
                    Splash = new SplashSettings
                    {
                        Enabled = request.Splash.Enabled,
                        DurationMs = request.Splash.DurationMs,
                        ImagePath = string.IsNullOrWhiteSpace(splashFileName) ? string.Empty : @"Resources\" + splashFileName
                    },
                    Slides = new SlideSettings
                    {
                        Enabled = request.Slides.Enabled,
                        IntervalMs = request.Slides.IntervalMs,
                        Opacity = request.Slides.Opacity,
                        DisplayMode = request.Slides.DisplayMode,
                        CustomWidth = request.Slides.CustomWidth,
                        CustomHeight = request.Slides.CustomHeight,
                        Effect = request.Slides.Effect,
                        ImagePaths = slideFileNames.Select(name => @"Resources\" + name).ToList()
                    }
                };

                cancellationToken.ThrowIfCancellationRequested();
                configuration.Save(stagingDirectory);
                processedBytes += GetFileLengthOrZero(Path.Combine(stagingDirectory, "installer-config.json"));
                progress.Report(new BuildProgressInfo("Konfigürasyon yazılıyor", processedBytes, totalBytes, "installer-config.json"));

                cancellationToken.ThrowIfCancellationRequested();
                string templateForBuildPath = request.TemplateExePath;
                if (request.SelfContainedSingleFile)
                    templateForBuildPath = PublishSelfContainedTemplate(request.TemplateExePath, progress, processedBytes, totalBytes, out temporaryTemplateDirectory);

                string brandedTemplatePath = PrepareTemplateForBuild(request, templateForBuildPath, progress, processedBytes, totalBytes);
                try
                {
                    if (string.Equals(request.Product?.CompressionAlgorithm, "LZMA2", StringComparison.OrdinalIgnoreCase) && !useLzma2External)
                        AddVerificationReportLine("LZMA2 için external 7z bulunamadı, Deflate fallback kullanıldı.");
                    EmbeddedPackageService.BuildSingleFileInstaller(brandedTemplatePath, stagingDirectory, request.OutputExePath, request.CompressionLevel, !request.SelfContainedSingleFile, request.TemplateExePath);
                }
                finally
                {
                    if (!string.Equals(brandedTemplatePath, templateForBuildPath, StringComparison.OrdinalIgnoreCase) && File.Exists(brandedTemplatePath))
                        File.Delete(brandedTemplatePath);
                }
                processedBytes += GetFileLengthOrZero(templateForBuildPath);
                progress.Report(new BuildProgressInfo("Tek dosya setup oluşturuluyor", processedBytes, totalBytes, Path.GetFileName(request.OutputExePath)));

                cancellationToken.ThrowIfCancellationRequested();
                ApplySigningToOutput(request, progress, processedBytes, totalBytes);
                ValidateBuildOutput(request, progress, processedBytes, totalBytes);
                GenerateHashManifest(request, progress, processedBytes, totalBytes);
                GenerateProjectDefinition(request, configuration, progress, processedBytes, totalBytes);
                GenerateCiFilesIfEnabled(request, progress, processedBytes, totalBytes);
            }
            finally
            {
                if (Directory.Exists(stagingDirectory))
                    Directory.Delete(stagingDirectory, true);
                if (!string.IsNullOrWhiteSpace(temporaryTemplateDirectory) && Directory.Exists(temporaryTemplateDirectory))
                    Directory.Delete(temporaryTemplateDirectory, true);
            }
        }

        private string PublishSelfContainedTemplate(string templateExePath, IProgress<BuildProgressInfo> progress, long processedBytes, long totalBytes, out string publishDirectory)
        {
            publishDirectory = Path.Combine(Path.GetTempPath(), "AO_Publish_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(publishDirectory);

            string projectFilePath = ResolveProjectFilePath();
            string[] publishArgs =
            {
                "publish",
                projectFilePath,
                "-c", "Release",
                "-r", "win-x64",
                "--self-contained", "true",
                "-p:PublishSingleFile=true",
                "-p:IncludeNativeLibrariesForSelfExtract=true",
                "-p:EnableCompressionInSingleFile=true",
                "-o", publishDirectory
            };
            RunExternalProcess("dotnet", publishArgs, "Tek dosya şablonu yayımlanıyor", progress, processedBytes, totalBytes);

            string expectedFileName = Path.GetFileName(templateExePath);
            string publishedTemplatePath = Path.Combine(publishDirectory, expectedFileName);
            if (File.Exists(publishedTemplatePath))
                return publishedTemplatePath;

            string fallbackExePath = Directory.GetFiles(publishDirectory, "*.exe", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(fallbackExePath))
                return fallbackExePath;

            throw new FileNotFoundException("Yayımlama sonrası şablon EXE bulunamadı.");
        }

        private string ResolveProjectFilePath()
        {
            string currentDirectory = AppContext.BaseDirectory;
            for (int i = 0; i < 8; i++)
            {
                if (string.IsNullOrWhiteSpace(currentDirectory))
                    break;
                string candidate = Directory.GetFiles(currentDirectory, "*.csproj", SearchOption.TopDirectoryOnly).FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(candidate))
                    return candidate;
                DirectoryInfo parent = Directory.GetParent(currentDirectory);
                currentDirectory = parent?.FullName ?? string.Empty;
            }
            throw new FileNotFoundException("Proje dosyası bulunamadı (csproj).");
        }

        private string PrepareTemplateForBuild(BuildRequest request, string templateInputPath, IProgress<BuildProgressInfo> progress, long processedBytes, long totalBytes)
        {
            string preparedTemplatePath = templateInputPath;
            string generatedIconPath = string.Empty;
            try
            {
                bool hasBrandingInput = !string.IsNullOrWhiteSpace(request.Branding.IconPath) ||
                                        !string.IsNullOrWhiteSpace(request.Branding.ProductName) ||
                                        !string.IsNullOrWhiteSpace(request.Branding.CompanyName) ||
                                        !string.IsNullOrWhiteSpace(request.Branding.FileDescription) ||
                                        !string.IsNullOrWhiteSpace(request.Branding.Version);
                if (string.IsNullOrWhiteSpace(request.Branding.RcEditPath) || !File.Exists(request.Branding.RcEditPath))
                {
                    if (hasBrandingInput)
                        progress.Report(new BuildProgressInfo("Uyarı", processedBytes, totalBytes, "RcEdit bulunamadı, ikon/metadata adımı atlandı"));
                    return preparedTemplatePath;
                }

                preparedTemplatePath = Path.Combine(Path.GetTempPath(), "AO_Template_" + Guid.NewGuid().ToString("N") + ".exe");
                File.Copy(templateInputPath, preparedTemplatePath, true);

                List<string> args = new List<string>();
                string iconPath = request.Branding.IconPath;
                if (string.IsNullOrWhiteSpace(iconPath))
                    iconPath = request.Product?.ApplicationIconPath ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath))
                {
                    if (!string.Equals(Path.GetExtension(iconPath), ".ico", StringComparison.OrdinalIgnoreCase))
                    {
                        generatedIconPath = ConvertImageToIco(iconPath);
                        progress.Report(new BuildProgressInfo("Üst Veri", processedBytes, totalBytes, "Simge dönüştürüldü: " + Path.GetFileName(generatedIconPath)));
                        iconPath = generatedIconPath;
                    }
                    args.Add("--set-icon");
                    args.Add(iconPath);
                }
                else if (!string.IsNullOrWhiteSpace(iconPath))
                {
                    progress.Report(new BuildProgressInfo("Uyarı", processedBytes, totalBytes, "İkon dosyası bulunamadı, ikon adımı atlandı"));
                }
                if (!string.IsNullOrWhiteSpace(request.Branding.ProductName))
                {
                    args.Add("--set-version-string");
                    args.Add("ProductName");
                    args.Add(request.Branding.ProductName);
                }
                if (!string.IsNullOrWhiteSpace(request.Branding.CompanyName))
                {
                    args.Add("--set-version-string");
                    args.Add("CompanyName");
                    args.Add(request.Branding.CompanyName);
                }
                if (!string.IsNullOrWhiteSpace(request.Branding.FileDescription))
                {
                    args.Add("--set-version-string");
                    args.Add("FileDescription");
                    args.Add(request.Branding.FileDescription);
                }
                if (!string.IsNullOrWhiteSpace(request.Branding.Version))
                {
                    args.Add("--set-file-version");
                    args.Add(request.Branding.Version);
                    args.Add("--set-product-version");
                    args.Add(request.Branding.Version);
                }

                if (args.Count > 0)
                {
                    args.Insert(0, preparedTemplatePath);
                    RunExternalProcess(request.Branding.RcEditPath, args.ToArray(), "Üst veri uygulanıyor", progress, processedBytes, totalBytes);
                }
            }
            finally
            {
                if (!string.IsNullOrWhiteSpace(generatedIconPath) && File.Exists(generatedIconPath))
                    File.Delete(generatedIconPath);
            }
            return preparedTemplatePath;
        }

        private void ApplySigningToOutput(BuildRequest request, IProgress<BuildProgressInfo> progress, long processedBytes, long totalBytes)
        {
            if (!request.Signing.EnableSigning)
                return;
            if (string.IsNullOrWhiteSpace(request.Signing.SignToolPath) || !File.Exists(request.Signing.SignToolPath))
                throw new FileNotFoundException("İmzalama aracı bulunamadı.");
            if (string.IsNullOrWhiteSpace(request.Signing.CertificatePfxPath) || !File.Exists(request.Signing.CertificatePfxPath))
                throw new FileNotFoundException("PFX sertifikası bulunamadı.");

            string timestampUrl = string.IsNullOrWhiteSpace(request.Signing.TimestampUrl) ? "http://timestamp.digicert.com" : request.Signing.TimestampUrl;
            List<string> signArgs = new List<string>
            {
                "sign",
                "/fd", "SHA256",
                "/f", request.Signing.CertificatePfxPath,
                "/p", request.Signing.CertificatePassword ?? string.Empty,
                "/tr", timestampUrl,
                "/td", "SHA256",
                request.OutputExePath
            };
            try
            {
                RunExternalProcess(request.Signing.SignToolPath, signArgs.ToArray(), "Dijital imza uygulanıyor", progress, processedBytes, totalBytes);
                AddVerificationReportLine("İmzalama /tr timestamp ile başarılı.");
            }
            catch
            {
                List<string> fallbackArgs = new List<string>
                {
                    "sign",
                    "/fd", "SHA256",
                    "/f", request.Signing.CertificatePfxPath,
                    "/p", request.Signing.CertificatePassword ?? string.Empty,
                    "/t", timestampUrl,
                    request.OutputExePath
                };
                RunExternalProcess(request.Signing.SignToolPath, fallbackArgs.ToArray(), "Dijital imza uygulanıyor (fallback)", progress, processedBytes, totalBytes);
                AddVerificationReportLine("İmzalama /t timestamp fallback ile başarılı.");
            }
        }

        private void ValidateBuildOutput(BuildRequest request, IProgress<BuildProgressInfo> progress, long processedBytes, long totalBytes)
        {
            if (!File.Exists(request.OutputExePath))
                throw new FileNotFoundException("Üretilen kurulum EXE dosyası bulunamadı: " + request.OutputExePath);

            FileInfo outputInfo = new FileInfo(request.OutputExePath);
            if (outputInfo.Length < 1024 * 100)
                throw new InvalidOperationException("Üretilen kurulum EXE dosyası boyutu beklenenden küçük görünüyor.");
            progress.Report(new BuildProgressInfo("Doğrulama", processedBytes, totalBytes, $"EXE doğrulandı: {outputInfo.Name} ({FormatSize(outputInfo.Length)})"));

            string outputDirectory = Path.GetDirectoryName(request.OutputExePath) ?? string.Empty;
            string outputBaseName = Path.GetFileNameWithoutExtension(request.OutputExePath);

            if (!request.SelfContainedSingleFile)
            {
                string runtimeBaseName = Path.GetFileNameWithoutExtension(request.TemplateExePath);
                string[] companions = BuildRuntimeCompanionPaths(outputDirectory, runtimeBaseName);
                foreach (string companion in companions)
                {
                    if (!File.Exists(companion))
                        throw new FileNotFoundException("Gerekli runtime dosyası bulunamadı: " + companion);
                }
                string companionSummary = string.Join(", ", companions.Select(Path.GetFileName));
                progress.Report(new BuildProgressInfo("Doğrulama", processedBytes, totalBytes, "Runtime companion dosyaları doğrulandı: " + companionSummary));
            }
            else
            {
                string[] companionsForOutputBase = BuildRuntimeCompanionPaths(outputDirectory, outputBaseName);
                string[] unexpectedCompanions = companionsForOutputBase.Where(File.Exists).ToArray();
                if (unexpectedCompanions.Length > 0)
                {
                    string unexpectedSummary = string.Join(", ", unexpectedCompanions.Select(Path.GetFileName));
                    progress.Report(new BuildProgressInfo("Uyarı", processedBytes, totalBytes, "Tek dosya çıktı yanında ek yardımcı dosyalar bulundu: " + unexpectedSummary));
                }
                else
                {
                    progress.Report(new BuildProgressInfo("Doğrulama", processedBytes, totalBytes, "Tek dosya çıktısı doğrulandı (ek yardımcı dosya gerekmiyor)"));
                }
            }

            if (!string.IsNullOrWhiteSpace(request.Branding.IconPath))
            {
                string iconSourcePath = request.Branding.IconPath;
                string iconVerificationDetail = string.Empty;
                if (File.Exists(iconSourcePath) && TryVerifyOutputIcon(request.OutputExePath, iconSourcePath, out iconVerificationDetail))
                {
                    progress.Report(new BuildProgressInfo("Doğrulama", processedBytes, totalBytes, "Kurulum simgesi doğrulandı"));
                }
                else
                {
                    string detail = string.IsNullOrWhiteSpace(iconVerificationDetail) ? "Bilinmeyen neden" : iconVerificationDetail;
                    progress.Report(new BuildProgressInfo("Uyarı", processedBytes, totalBytes, "Kurulum simge doğrulaması başarısız: " + detail));
                    if (!string.IsNullOrWhiteSpace(request.Branding.RcEditPath) && File.Exists(request.Branding.RcEditPath) && File.Exists(iconSourcePath))
                        throw new InvalidOperationException("İkon doğrulaması başarısız: " + detail);
                }
            }

            if (request.Signing.EnableSigning && File.Exists(request.Signing.SignToolPath))
            {
                string[] verifyArgs =
                {
                    "verify",
                    "/pa",
                    request.OutputExePath
                };
                RunExternalProcess(request.Signing.SignToolPath, verifyArgs, "İmza doğrulaması", progress, processedBytes, totalBytes);
                AddVerificationReportLine("İmza doğrulama raporu başarılı.");
            }
        }

        private void GenerateHashManifest(BuildRequest request, IProgress<BuildProgressInfo> progress, long processedBytes, long totalBytes)
        {
            string outputDirectory = Path.GetDirectoryName(request.OutputExePath) ?? request.OutputDirectory;
            List<string> targets = new List<string> { request.OutputExePath };
            if (!request.SelfContainedSingleFile)
            {
                string runtimeBaseName = Path.GetFileNameWithoutExtension(request.TemplateExePath);
                targets.AddRange(BuildRuntimeCompanionPaths(outputDirectory, runtimeBaseName).Where(File.Exists));
            }
            string manifestPath = Path.Combine(outputDirectory, Path.GetFileNameWithoutExtension(request.OutputExePath) + ".sha256");
            List<string> lines = new List<string>();
            foreach (string filePath in targets.Where(File.Exists))
            {
                using FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                string hash = Convert.ToHexString(SHA256.HashData(fs));
                lines.Add($"{hash} *{Path.GetFileName(filePath)}");
            }
            File.WriteAllLines(manifestPath, lines);
            progress.Report(new BuildProgressInfo("Doğrulama", processedBytes, totalBytes, Path.GetFileName(manifestPath)));
            AddVerificationReportLine("SHA256 hash manifest oluşturuldu: " + manifestPath);
        }

        private void GenerateProjectDefinition(BuildRequest request, InstallerConfiguration configuration, IProgress<BuildProgressInfo> progress, long processedBytes, long totalBytes)
        {
            string outputDirectory = Path.GetDirectoryName(request.OutputExePath) ?? request.OutputDirectory;
            string projectName = MakeSafeFileName(request.PackageName);
            if (string.IsNullOrWhiteSpace(projectName))
                projectName = "setup-project";
            string projectPath = Path.Combine(outputDirectory, projectName + ".project.json");
            string json = JsonSerializer.Serialize(configuration, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(projectPath, json);
            progress.Report(new BuildProgressInfo("Proje", processedBytes, totalBytes, Path.GetFileName(projectPath)));
            AddVerificationReportLine("Proje dosyası oluşturuldu: " + projectPath);
        }

        private void GenerateCiFilesIfEnabled(BuildRequest request, IProgress<BuildProgressInfo> progress, long processedBytes, long totalBytes)
        {
            CiCdConfiguration ci = request.CiCd ?? new CiCdConfiguration();
            if (!ci.EnableGitHubActions && !ci.EnableJenkins && !ci.EnableAzureDevOps)
                return;
            string outputDirectory = Path.GetDirectoryName(request.OutputExePath) ?? request.OutputDirectory;
            string scriptDirectory = Path.Combine(outputDirectory, "ci");
            Directory.CreateDirectory(scriptDirectory);

            if (ci.EnableGitHubActions)
            {
                string githubScript = "name: build-setup\non: [push]\njobs:\n  build:\n    runs-on: windows-latest\n    steps:\n      - uses: actions/checkout@v4\n      - uses: actions/setup-dotnet@v4\n        with:\n          dotnet-version: '8.0.x'\n      - run: dotnet restore\n      - run: dotnet build -c Release\n";
                File.WriteAllText(Path.Combine(scriptDirectory, "github-actions.yml"), githubScript);
            }

            if (ci.EnableJenkins)
            {
                string jenkinsScript = "pipeline {\n  agent any\n  stages {\n    stage('Build') {\n      steps {\n        bat 'dotnet restore'\n        bat 'dotnet build -c Release'\n      }\n    }\n  }\n}\n";
                File.WriteAllText(Path.Combine(scriptDirectory, "Jenkinsfile"), jenkinsScript);
            }

            if (ci.EnableAzureDevOps)
            {
                string azureScript = "trigger:\n- main\npool:\n  vmImage: windows-latest\nsteps:\n- task: UseDotNet@2\n  inputs:\n    packageType: sdk\n    version: 8.0.x\n- script: dotnet restore\n- script: dotnet build -c Release\n";
                File.WriteAllText(Path.Combine(scriptDirectory, "azure-pipelines.yml"), azureScript);
            }

            progress.Report(new BuildProgressInfo("CI/CD", processedBytes, totalBytes, "ci"));
            AddVerificationReportLine("CI/CD şablonları oluşturuldu: " + scriptDirectory);
        }

        private string[] BuildRuntimeCompanionPaths(string outputDirectory, string baseName)
        {
            return new[]
            {
                Path.Combine(outputDirectory, baseName + ".dll"),
                Path.Combine(outputDirectory, baseName + ".deps.json"),
                Path.Combine(outputDirectory, baseName + ".runtimeconfig.json")
            };
        }

        private bool TryVerifyOutputIcon(string exePath, string sourceImageOrIconPath, out string detail)
        {
            detail = string.Empty;
            if (!TryLoadBitmapSource(sourceImageOrIconPath, out BitmapSource sourceBitmap, out string sourceError))
            {
                detail = "Kaynak ikon okunamadı: " + sourceError;
                return false;
            }

            if (!TryLoadExecutableIconBitmapSource(exePath, out BitmapSource outputBitmap, out string outputError))
            {
                detail = "Çıktı ikon okunamadı: " + outputError;
                return false;
            }

            try
            {
                string sourceHash = ComputeBitmapHash(sourceBitmap, 64);
                string outputHash = ComputeBitmapHash(outputBitmap, 64);
                if (string.Equals(sourceHash, outputHash, StringComparison.OrdinalIgnoreCase))
                    return true;
                detail = "Kaynak ve çıktı ikon pikselleri eşleşmiyor.";
                return false;
            }
            catch (Exception ex)
            {
                detail = ex.Message;
                return false;
            }
        }

        private string ConvertImageToIco(string imagePath)
        {
            if (!File.Exists(imagePath))
                throw new FileNotFoundException("İkon kaynağı bulunamadı: " + imagePath);

            string extension = Path.GetExtension(imagePath);
            string[] supportedExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".webp" };
            if (!supportedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("İkon dönüşümü için desteklenmeyen format: " + extension);

            if (!TryLoadBitmapSource(imagePath, out BitmapSource image, out string loadError))
                throw new InvalidOperationException("İkon kaynağı okunamadı: " + loadError);

            int[] sizes = { 256, 128, 64, 48, 32, 16 };
            List<byte[]> imageBytes = new List<byte[]>();

            foreach (int size in sizes)
            {
                DrawingVisual visual = new DrawingVisual();
                using (DrawingContext dc = visual.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, size, size));
                    double scale = Math.Min((double)size / image.PixelWidth, (double)size / image.PixelHeight);
                    double drawWidth = image.PixelWidth * scale;
                    double drawHeight = image.PixelHeight * scale;
                    double offsetX = (size - drawWidth) / 2;
                    double offsetY = (size - drawHeight) / 2;
                    dc.DrawImage(image, new Rect(offsetX, offsetY, drawWidth, drawHeight));
                }
                RenderTargetBitmap rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(visual);
                PngBitmapEncoder encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(rtb));
                using MemoryStream ms = new MemoryStream();
                encoder.Save(ms);
                imageBytes.Add(ms.ToArray());
            }

            string icoPath = Path.Combine(Path.GetTempPath(), "AO_Icon_" + Guid.NewGuid().ToString("N") + ".ico");
            using FileStream fs = new FileStream(icoPath, FileMode.Create, FileAccess.Write);
            using BinaryWriter writer = new BinaryWriter(fs);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)imageBytes.Count);

            int offset = 6 + (16 * imageBytes.Count);
            for (int i = 0; i < imageBytes.Count; i++)
            {
                int size = sizes[i];
                byte width = (byte)(size == 256 ? 0 : size);
                byte height = (byte)(size == 256 ? 0 : size);
                writer.Write(width);
                writer.Write(height);
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write(imageBytes[i].Length);
                writer.Write(offset);
                offset += imageBytes[i].Length;
            }

            foreach (byte[] data in imageBytes)
                writer.Write(data);

            if (!TryLoadBitmapSource(icoPath, out _, out string icoValidationError))
                throw new InvalidOperationException("Üretilen ICO doğrulanamadı: " + icoValidationError);

            return icoPath;
        }

        private bool TryLoadBitmapSource(string imagePath, out BitmapSource bitmapSource, out string error)
        {
            bitmapSource = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(imagePath))
            {
                error = "Dosya yolu boş.";
                return false;
            }
            if (!File.Exists(imagePath))
            {
                error = "Dosya bulunamadı: " + imagePath;
                return false;
            }

            try
            {
                string extension = Path.GetExtension(imagePath);
                if (string.Equals(extension, ".ico", StringComparison.OrdinalIgnoreCase))
                {
                    using FileStream stream = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    IconBitmapDecoder decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    if (decoder.Frames.Count == 0)
                    {
                        error = "ICO içinde frame bulunamadı.";
                        return false;
                    }
                    bitmapSource = decoder.Frames.OrderByDescending(frame => frame.PixelWidth * frame.PixelHeight).First();
                    bitmapSource.Freeze();
                    return true;
                }

                using FileStream imageStream = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                BitmapDecoder decoderFromFile = BitmapDecoder.Create(imageStream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                if (decoderFromFile.Frames.Count == 0)
                {
                    error = "Görsel decode edilemedi.";
                    return false;
                }
                bitmapSource = decoderFromFile.Frames[0];
                bitmapSource.Freeze();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private bool TryLoadExecutableIconBitmapSource(string exePath, out BitmapSource bitmapSource, out string error)
        {
            bitmapSource = null;
            error = string.Empty;
            try
            {
                using System.Drawing.Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                if (icon == null)
                {
                    error = "EXE içinde ikon bulunamadı.";
                    return false;
                }

                using System.Drawing.Bitmap bitmap = icon.ToBitmap();
                using MemoryStream stream = new MemoryStream();
                bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                stream.Position = 0;

                BitmapImage image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                bitmapSource = image;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private string ComputeBitmapHash(BitmapSource source, int targetSize)
        {
            DrawingVisual visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, targetSize, targetSize));
                double scale = Math.Min((double)targetSize / Math.Max(1, source.PixelWidth), (double)targetSize / Math.Max(1, source.PixelHeight));
                double width = source.PixelWidth * scale;
                double height = source.PixelHeight * scale;
                double left = (targetSize - width) / 2;
                double top = (targetSize - height) / 2;
                dc.DrawImage(source, new Rect(left, top, width, height));
            }

            RenderTargetBitmap rendered = new RenderTargetBitmap(targetSize, targetSize, 96, 96, PixelFormats.Pbgra32);
            rendered.Render(visual);
            int stride = targetSize * 4;
            byte[] pixels = new byte[stride * targetSize];
            rendered.CopyPixels(pixels, stride, 0);
            byte[] hash = SHA256.HashData(pixels);
            return Convert.ToHexString(hash);
        }

        private void RunExternalProcess(string executablePath, string[] arguments, string stageName, IProgress<BuildProgressInfo> progress, long processedBytes, long totalBytes, string workingDirectory = "")
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                Arguments = string.Join(" ", arguments.Select(arg => arg.Contains(' ') ? $"\"{arg}\"" : arg)),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            if (!string.IsNullOrWhiteSpace(workingDirectory))
                startInfo.WorkingDirectory = workingDirectory;

            using Process process = Process.Start(startInfo);
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                string error = process.StandardError.ReadToEnd();
                if (string.IsNullOrWhiteSpace(error))
                    error = process.StandardOutput.ReadToEnd();
                throw new InvalidOperationException(stageName + " başarısız: " + error);
            }

            progress.Report(new BuildProgressInfo(stageName, processedBytes, totalBytes, Path.GetFileName(executablePath)));
        }

        private void CreateArchiveWithProgress(
            BuildRequest request,
            string sourceRoot,
            List<string> files,
            string outputArchivePath,
            ref long processedBytes,
            long totalBytes,
            IProgress<BuildProgressInfo> progress,
            CancellationToken cancellationToken)
        {
            bool useExternalLzma = string.Equals(request.Product?.CompressionAlgorithm, "LZMA2", StringComparison.OrdinalIgnoreCase)
                                   && !string.IsNullOrWhiteSpace(request.Product?.ExternalCompressorPath)
                                   && File.Exists(request.Product.ExternalCompressorPath);
            if (useExternalLzma)
            {
                Create7zWithProgress(request.Product.ExternalCompressorPath, sourceRoot, files, outputArchivePath, ref processedBytes, totalBytes, progress, cancellationToken);
                AddVerificationReportLine("LZMA2 arşivi oluşturuldu: " + Path.GetFileName(outputArchivePath));
                return;
            }
            CreateZipWithProgress(sourceRoot, files, outputArchivePath, request.CompressionLevel, ref processedBytes, totalBytes, progress, cancellationToken);
        }

        private void Create7zWithProgress(
            string compressorPath,
            string sourceRoot,
            List<string> files,
            string outputArchivePath,
            ref long processedBytes,
            long totalBytes,
            IProgress<BuildProgressInfo> progress,
            CancellationToken cancellationToken)
        {
            string stagingRoot = Path.Combine(Path.GetTempPath(), "AO_7z_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stagingRoot);
            try
            {
                foreach (string sourcePath in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string relativePath = Path.GetRelativePath(sourceRoot, sourcePath);
                    string targetPath = Path.Combine(stagingRoot, relativePath);
                    string targetDirectory = Path.GetDirectoryName(targetPath) ?? stagingRoot;
                    Directory.CreateDirectory(targetDirectory);
                    File.Copy(sourcePath, targetPath, true);
                    processedBytes += GetFileLengthOrZero(sourcePath);
                    progress.Report(new BuildProgressInfo("LZMA2 hazırlık", processedBytes, totalBytes, relativePath));
                }

                string[] arguments =
                {
                    "a",
                    "-t7z",
                    "-mx=9",
                    outputArchivePath,
                    "."
                };
                RunExternalProcess(compressorPath, arguments, "LZMA2 sıkıştırma", progress, processedBytes, totalBytes, stagingRoot);
            }
            finally
            {
                if (Directory.Exists(stagingRoot))
                    Directory.Delete(stagingRoot, true);
            }
        }

        private void CreateZipWithProgress(
            string sourceRoot,
            List<string> files,
            string outputZipPath,
            CompressionLevel compressionLevel,
            ref long processedBytes,
            long totalBytes,
            IProgress<BuildProgressInfo> progress,
            CancellationToken cancellationToken)
        {
            using FileStream fileStream = new FileStream(outputZipPath, FileMode.Create, FileAccess.Write, FileShare.None);
            using ZipArchive archive = new ZipArchive(fileStream, ZipArchiveMode.Create);

            foreach (string filePath in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string relativePath = Path.GetRelativePath(sourceRoot, filePath);
                ZipArchiveEntry entry = archive.CreateEntry(relativePath, compressionLevel);
                using Stream input = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using Stream output = entry.Open();
                byte[] buffer = new byte[81920];
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    int bytesRead = input.Read(buffer, 0, buffer.Length);
                    if (bytesRead <= 0)
                        break;
                    output.Write(buffer, 0, bytesRead);
                    processedBytes += bytesRead;
                    progress.Report(new BuildProgressInfo("Sıkıştırılıyor", processedBytes, totalBytes, relativePath));
                }
            }
        }

        private string CopyAssetWithProgress(
            string sourcePath,
            string resourcesDirectory,
            ref long processedBytes,
            long totalBytes,
            IProgress<BuildProgressInfo> progress,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
                return string.Empty;
            cancellationToken.ThrowIfCancellationRequested();

            string fileName = CopyAssetIfExists(sourcePath, resourcesDirectory);
            processedBytes += GetFileLengthOrZero(sourcePath);
            progress.Report(new BuildProgressInfo("Tema varlığı kopyalanıyor", processedBytes, totalBytes, fileName));
            return fileName;
        }

        private List<string> CopyAssetsWithProgress(
            IEnumerable<string> sourcePaths,
            string resourcesDirectory,
            ref long processedBytes,
            long totalBytes,
            IProgress<BuildProgressInfo> progress,
            CancellationToken cancellationToken)
        {
            List<string> copied = new List<string>();
            foreach (string sourcePath in sourcePaths ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(sourcePath))
                    continue;
                string fileName = CopyAssetWithProgress(sourcePath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
                if (!string.IsNullOrWhiteSpace(fileName))
                    copied.Add(fileName);
            }
            return copied;
        }

        private GamingExperienceConfiguration PrepareGamingAssetsForPackage(
            GamingExperienceConfiguration source,
            string resourcesDirectory,
            ref long processedBytes,
            long totalBytes,
            IProgress<BuildProgressInfo> progress,
            CancellationToken cancellationToken)
        {
            if (source == null)
                return new GamingExperienceConfiguration();
            string json = JsonSerializer.Serialize(source);
            GamingExperienceConfiguration cloned = JsonSerializer.Deserialize<GamingExperienceConfiguration>(json) ?? new GamingExperienceConfiguration();

            cloned.ThemeAssets ??= new ThemeAssetConfiguration();
            cloned.DynamicBackground ??= new DynamicBackgroundConfiguration();
            cloned.Audio ??= new ThemedAudioConfiguration();
            cloned.ElementCustomizations ??= new List<UiElementCustomization>();

            cloned.ThemeAssets.ThemePackagePath = CopyAssetToResourcePath(cloned.ThemeAssets.ThemePackagePath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
            cloned.ThemeAssets.EffectPackagePath = CopyAssetToResourcePath(cloned.ThemeAssets.EffectPackagePath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
            cloned.ThemeAssets.FontPackagePath = CopyAssetToResourcePath(cloned.ThemeAssets.FontPackagePath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
            cloned.ThemeAssets.SkinPackagePath = CopyAssetToResourcePath(cloned.ThemeAssets.SkinPackagePath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
            cloned.ThemeAssets.AudioPackagePath = CopyAssetToResourcePath(cloned.ThemeAssets.AudioPackagePath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);

            cloned.DynamicBackground.VideoPath = CopyAssetToResourcePath(cloned.DynamicBackground.VideoPath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
            cloned.Audio.HoverSoundPath = CopyAssetToResourcePath(cloned.Audio.HoverSoundPath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
            cloned.Audio.ClickSoundPath = CopyAssetToResourcePath(cloned.Audio.ClickSoundPath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
            cloned.Audio.CompleteSoundPath = CopyAssetToResourcePath(cloned.Audio.CompleteSoundPath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);

            foreach (UiElementCustomization customization in cloned.ElementCustomizations)
            {
                if (customization == null)
                    continue;
                customization.NormalVisualPath = CopyAssetToResourcePath(customization.NormalVisualPath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
                customization.HoverVisualPath = CopyAssetToResourcePath(customization.HoverVisualPath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
                customization.ClickVisualPath = CopyAssetToResourcePath(customization.ClickVisualPath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
            }

            return cloned;
        }

        private string CopyAssetToResourcePath(
            string sourcePath,
            string resourcesDirectory,
            ref long processedBytes,
            long totalBytes,
            IProgress<BuildProgressInfo> progress,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
                return string.Empty;
            string fileName = CopyAssetWithProgress(sourcePath, resourcesDirectory, ref processedBytes, totalBytes, progress, cancellationToken);
            return string.IsNullOrWhiteSpace(fileName) ? string.Empty : @"Resources\" + fileName;
        }

        private List<string> ApplyFileFilters(List<string> files, string sourceRoot, FileFilterSettings filters)
        {
            if (filters == null || !filters.Enabled || files == null || files.Count == 0)
                return files ?? new List<string>();
            List<string> includes = filters.IncludePatterns ?? new List<string>();
            List<string> excludes = filters.ExcludePatterns ?? new List<string>();
            return files.Where(filePath =>
            {
                string relative = Path.GetRelativePath(sourceRoot, filePath).Replace('/', '\\');
                bool includeMatch = includes.Count == 0 || includes.Any(pattern => IsPatternMatch(relative, pattern));
                if (!includeMatch)
                    return false;
                bool excludeMatch = excludes.Any(pattern => IsPatternMatch(relative, pattern));
                return !excludeMatch;
            }).ToList();
        }

        private bool IsPatternMatch(string relativePath, string wildcardPattern)
        {
            if (string.IsNullOrWhiteSpace(wildcardPattern))
                return false;
            string escaped = Regex.Escape(wildcardPattern.Trim().Replace('/', '\\'))
                .Replace(@"\*\*", ".*")
                .Replace(@"\*", @"[^\\]*")
                .Replace(@"\?", ".");
            return Regex.IsMatch(relativePath, "^" + escaped + "$", RegexOptions.IgnoreCase);
        }

        private BuildRequest BuildRequestFromUi()
        {
            string gameSource = gameSourceText.Text.Trim();
            string documentsSource = documentsSourceText.Text.Trim();
            string outputDirectory = outputDirectoryText.Text.Trim();
            string packageName = packageNameText.Text.Trim();
            string gameExecutable = gameExeText.Text.Trim();

            if (!Directory.Exists(gameSource))
                throw new DirectoryNotFoundException("Oyun dosya klasörü bulunamadı.");
            if (!Directory.Exists(documentsSource))
                throw new DirectoryNotFoundException("Belgeler klasörü bulunamadı.");
            if (string.IsNullOrWhiteSpace(outputDirectory))
                throw new InvalidOperationException("Çıktı klasörü boş olamaz.");
            if (string.IsNullOrWhiteSpace(packageName))
                packageName = "Kurulum Paketi";
            if (string.IsNullOrWhiteSpace(gameExecutable))
                gameExecutable = "Fallout3.exe";

            string templateExePath = Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
            if (string.IsNullOrWhiteSpace(templateExePath) || !File.Exists(templateExePath))
                throw new FileNotFoundException("Çalışan launcher exe bulunamadı.");
            InstallerLayout layout = ParseLayoutFromUi();
            string safePackageName = MakeSafeFileName(packageName);
            if (string.IsNullOrWhiteSpace(safePackageName))
                safePackageName = "KurulumPaketi";
            string outputExePath = Path.Combine(outputDirectory, safePackageName + "_Kurulum.exe");

            return new BuildRequest
            {
                PackageName = packageName,
                GameExecutableName = gameExecutable,
                GameSourceDirectory = gameSource,
                DocumentsSourceDirectory = documentsSource,
                OutputDirectory = outputDirectory,
                BackgroundImagePath = backgroundImageText.Text.Trim(),
                MusicFilePath = musicFileText.Text.Trim(),
                WarnWhenExecutableMissing = warnExeMissingCheck.IsChecked == true,
                SelfContainedSingleFile = selfContainedCheck.IsChecked != false,
                CompressionLevel = GetSelectedCompressionLevel(),
                TemplateExePath = templateExePath,
                OutputExePath = outputExePath,
                Layout = layout,
                Branding = BuildBrandingFromUi(),
                Signing = BuildSigningFromUi(),
                Splash = BuildSplashFromUi(),
                Slides = BuildSlidesFromUi(),
                FileFilters = BuildFileFiltersFromUi(),
                Preflight = BuildPreflightFromUi(),
                Product = BuildProductFromUi(),
                Ui = BuildUiFromCreator(),
                InstallBehavior = BuildInstallBehaviorFromUi(),
                Integration = BuildIntegrationFromUi(),
                Outputs = BuildOutputSettings(),
                Scripting = BuildScriptingConfiguration(),
                Services = BuildServiceIntegrationConfiguration(),
                Cloud = BuildCloudIntegrationConfiguration(),
                Updater = BuildUpdaterConfiguration(),
                CiCd = BuildCiCdConfiguration(),
                Plugins = BuildPluginConfiguration(),
                Localization = BuildLocalizationConfiguration(),
                Gaming = BuildGamingConfigurationFromUi()
            };
        }

        private CreatorProfile BuildProfileFromUi()
        {
            return new CreatorProfile
            {
                ProfileName = profileNameText.Text.Trim(),
                PackageName = packageNameText.Text.Trim(),
                GameExecutableName = gameExeText.Text.Trim(),
                GameSourceDirectory = gameSourceText.Text.Trim(),
                DocumentsSourceDirectory = documentsSourceText.Text.Trim(),
                BackgroundImagePath = backgroundImageText.Text.Trim(),
                MusicFilePath = musicFileText.Text.Trim(),
                OutputDirectory = outputDirectoryText.Text.Trim(),
                WarnWhenExecutableMissing = warnExeMissingCheck.IsChecked == true,
                SelfContainedSingleFile = selfContainedCheck.IsChecked != false,
                CompressionMode = GetSelectedCompressionMode(),
                LayoutJson = layoutJsonText.Text,
                CompanyName = companyNameText.Text.Trim(),
                PublisherName = publisherNameText.Text.Trim(),
                SupportUrl = supportUrlText.Text.Trim(),
                AppIconPath = appIconPathText.Text.Trim(),
                Architecture = GetComboContent(architectureCombo, "x64"),
                CompressionAlgorithm = GetComboContent(compressionAlgorithmCombo, "Deflate"),
                CompressionPreset = GetComboContent(compressionPresetCombo, "Normal"),
                ExternalCompressorPath = externalCompressorPathText.Text.Trim(),
                WelcomeTitle = welcomeTitleText.Text.Trim(),
                WelcomeDescription = welcomeDescriptionText.Text.Trim(),
                InstallerLanguage = GetComboTag(installerLanguageCombo, "tr"),
                EulaRtfPath = eulaRtfPathText.Text.Trim(),
                RequireEulaAcceptance = requireEulaCheck.IsChecked == true,
                ComponentMode = GetComboTag(componentModeCombo, "Full"),
                FileConflictPolicy = GetComboTag(conflictPolicyCombo, "Overwrite"),
                LaunchAfterInstallDefault = launchAfterInstallDefaultCheck.IsChecked == true,
                OpenReadmeDefault = openReadmeDefaultCheck.IsChecked == true,
                ReadmePath = readmePathText.Text.Trim(),
                CreateDesktopShortcut = createDesktopShortcutCheck.IsChecked == true,
                CreateStartMenuShortcut = createStartMenuShortcutCheck.IsChecked == true,
                AddToPath = addToPathCheck.IsChecked == true,
                RegisterUninstallEntry = registerUninstallCheck.IsChecked == true,
                ProductName = productNameText.Text.Trim(),
                FileDescription = fileDescriptionText.Text.Trim(),
                Version = versionText.Text.Trim(),
                IconPath = iconPathText.Text.Trim(),
                RcEditPath = rcEditPathText.Text.Trim(),
                EnableSigning = signEnableCheck.IsChecked == true,
                SignToolPath = signToolPathText.Text.Trim(),
                CertificatePfxPath = signPfxPathText.Text.Trim(),
                CertificatePassword = signPasswordText.Password,
                TimestampUrl = timestampUrlText.Text.Trim(),
                SplashEnabled = enableSplashCheck.IsChecked == true,
                SplashImagePath = splashImagePathText.Text.Trim(),
                SplashDurationMs = ParseInt(splashDurationText.Text, 2000),
                SlidesEnabled = enableSlidesCheck.IsChecked == true,
                SlideIntervalMs = ParseInt(slideIntervalText.Text, 4000),
                SlideImagePaths = slideImagesList.Items.Cast<object>().Select(x => Convert.ToString(x) ?? string.Empty).Where(x => !string.IsNullOrWhiteSpace(x)).ToList(),
                SlideDisplayMode = GetSelectedSlideDisplayMode(),
                SlideCustomWidth = ParseDouble(slideCustomWidthText.Text, 1280),
                SlideCustomHeight = ParseDouble(slideCustomHeightText.Text, 720),
                ProportionalWindowScale = proportionalWindowScaleCheck.IsChecked == true,
                EnablePatternFilter = enablePatternFilterCheck.IsChecked == true,
                IncludePatterns = ParsePatterns(includePatternsText.Text),
                ExcludePatterns = ParsePatterns(excludePatternsText.Text),
                PreflightEnabled = preflightEnableCheck.IsChecked == true,
                PreflightDiskCheck = preflightDiskCheck.IsChecked == true,
                PreflightPermissionCheck = preflightPermissionCheck.IsChecked == true,
                PreflightExeCheck = preflightExeCheck.IsChecked == true,
                PreflightMinDiskMb = ParseLong(preflightMinDiskMbText.Text, 2048),
                Gaming = BuildGamingConfigurationFromUi()
            };
        }

        private void ApplyProfile(CreatorProfile profile)
        {
            if (profile == null)
                return;
            profileNameText.Text = string.IsNullOrWhiteSpace(profile.ProfileName) ? "Varsayılan Profil" : profile.ProfileName;
            packageNameText.Text = profile.PackageName ?? string.Empty;
            gameExeText.Text = profile.GameExecutableName ?? string.Empty;
            gameSourceText.Text = profile.GameSourceDirectory ?? string.Empty;
            documentsSourceText.Text = profile.DocumentsSourceDirectory ?? string.Empty;
            backgroundImageText.Text = profile.BackgroundImagePath ?? string.Empty;
            musicFileText.Text = profile.MusicFilePath ?? string.Empty;
            outputDirectoryText.Text = string.IsNullOrWhiteSpace(profile.OutputDirectory) ? AppContext.BaseDirectory : profile.OutputDirectory;
            warnExeMissingCheck.IsChecked = profile.WarnWhenExecutableMissing;
            selfContainedCheck.IsChecked = profile.SelfContainedSingleFile;
            SetCompressionMode(profile.CompressionMode);
            layoutJsonText.Text = string.IsNullOrWhiteSpace(profile.LayoutJson) ? JsonSerializer.Serialize(InstallerLayout.CreateDefault(), new JsonSerializerOptions { WriteIndented = true }) : profile.LayoutJson;
            companyNameText.Text = profile.CompanyName ?? string.Empty;
            publisherNameText.Text = profile.PublisherName ?? string.Empty;
            supportUrlText.Text = profile.SupportUrl ?? string.Empty;
            appIconPathText.Text = profile.AppIconPath ?? string.Empty;
            externalCompressorPathText.Text = profile.ExternalCompressorPath ?? string.Empty;
            SetComboContent(architectureCombo, profile.Architecture, "x64");
            SetComboContent(compressionAlgorithmCombo, profile.CompressionAlgorithm, "Deflate");
            SetComboContent(compressionPresetCombo, profile.CompressionPreset, "Normal");
            welcomeTitleText.Text = string.IsNullOrWhiteSpace(profile.WelcomeTitle) ? "Kuruluma Hoş Geldiniz" : profile.WelcomeTitle;
            welcomeDescriptionText.Text = profile.WelcomeDescription ?? string.Empty;
            SetComboTag(installerLanguageCombo, profile.InstallerLanguage, "tr");
            eulaRtfPathText.Text = profile.EulaRtfPath ?? string.Empty;
            requireEulaCheck.IsChecked = profile.RequireEulaAcceptance;
            SetComboTag(componentModeCombo, profile.ComponentMode, "Full");
            SetComboTag(conflictPolicyCombo, profile.FileConflictPolicy, "Overwrite");
            launchAfterInstallDefaultCheck.IsChecked = profile.LaunchAfterInstallDefault;
            openReadmeDefaultCheck.IsChecked = profile.OpenReadmeDefault;
            readmePathText.Text = profile.ReadmePath ?? string.Empty;
            createDesktopShortcutCheck.IsChecked = profile.CreateDesktopShortcut;
            createStartMenuShortcutCheck.IsChecked = profile.CreateStartMenuShortcut;
            addToPathCheck.IsChecked = profile.AddToPath;
            registerUninstallCheck.IsChecked = profile.RegisterUninstallEntry;
            productNameText.Text = profile.ProductName ?? string.Empty;
            fileDescriptionText.Text = profile.FileDescription ?? string.Empty;
            versionText.Text = profile.Version ?? "1.0.0.0";
            iconPathText.Text = profile.IconPath ?? string.Empty;
            rcEditPathText.Text = profile.RcEditPath ?? string.Empty;
            signEnableCheck.IsChecked = profile.EnableSigning;
            signToolPathText.Text = profile.SignToolPath ?? string.Empty;
            signPfxPathText.Text = profile.CertificatePfxPath ?? string.Empty;
            signPasswordText.Password = profile.CertificatePassword ?? string.Empty;
            timestampUrlText.Text = string.IsNullOrWhiteSpace(profile.TimestampUrl) ? "http://timestamp.digicert.com" : profile.TimestampUrl;
            enableSplashCheck.IsChecked = profile.SplashEnabled;
            splashImagePathText.Text = profile.SplashImagePath ?? string.Empty;
            splashDurationText.Text = profile.SplashDurationMs > 0 ? profile.SplashDurationMs.ToString() : "2000";
            enableSlidesCheck.IsChecked = profile.SlidesEnabled;
            slideIntervalText.Text = profile.SlideIntervalMs > 0 ? profile.SlideIntervalMs.ToString() : "4000";
            slideOpacityText.Text = profile.SlideOpacity.ToString("0.##");
            SetSelectedSlideDisplayMode(profile.SlideDisplayMode);
            SetSelectedSlideEffect(profile.SlideEffect);
            slideCustomWidthText.Text = profile.SlideCustomWidth > 0 ? profile.SlideCustomWidth.ToString("0.##") : "1280";
            slideCustomHeightText.Text = profile.SlideCustomHeight > 0 ? profile.SlideCustomHeight.ToString("0.##") : "720";
            enablePatternFilterCheck.IsChecked = profile.EnablePatternFilter;
            includePatternsText.Text = string.Join(";", profile.IncludePatterns ?? new List<string>());
            excludePatternsText.Text = string.Join(";", profile.ExcludePatterns ?? new List<string>());
            preflightEnableCheck.IsChecked = profile.PreflightEnabled;
            preflightDiskCheck.IsChecked = profile.PreflightDiskCheck;
            preflightPermissionCheck.IsChecked = profile.PreflightPermissionCheck;
            preflightExeCheck.IsChecked = profile.PreflightExeCheck;
            preflightMinDiskMbText.Text = profile.PreflightMinDiskMb > 0 ? profile.PreflightMinDiskMb.ToString() : "2048";
            ApplyGamingProfile(profile.Gaming);
            slideImagesList.Items.Clear();
            foreach (string item in profile.SlideImagePaths ?? new List<string>())
                slideImagesList.Items.Add(item);
            proportionalWindowScaleCheck.IsChecked = profile.ProportionalWindowScale;
            InitializeLayoutEditor();
            ApplyThemeOpacityPreview();
            UpdateSummary();
        }

        private void ApplyGamingProfile(GamingExperienceConfiguration gaming)
        {
            GamingExperienceConfiguration safe = gaming ?? new GamingExperienceConfiguration();
            themeNameText.Text = string.IsNullOrWhiteSpace(safe.ThemeName) ? "Default" : safe.ThemeName;
            SetSelectedThemeMode(safe.ThemeMode);
            themeOpacitySlider.Value = safe.ThemeOpacity <= 0 ? 1 : Math.Max(0.35, Math.Min(1, safe.ThemeOpacity));
            themePackagePathText.Text = safe.ThemeAssets?.ThemePackagePath ?? string.Empty;
            effectPackagePathText.Text = safe.ThemeAssets?.EffectPackagePath ?? string.Empty;
            fontPackagePathText.Text = safe.ThemeAssets?.FontPackagePath ?? string.Empty;
            enableVideoBackgroundCheck.IsChecked = safe.DynamicBackground?.EnableVideoBackground == true;
            backgroundVideoPathText.Text = safe.DynamicBackground?.VideoPath ?? string.Empty;
            enableParallaxCheck.IsChecked = safe.DynamicBackground?.EnableParallax == true;
            parallaxStrengthText.Text = (safe.DynamicBackground?.ParallaxStrength ?? 6).ToString("0.##");
            enableParticleCheck.IsChecked = safe.Particles?.Enabled == true;
            SetComboTag(particlePresetCombo, safe.Particles?.Preset, "None");
            particleDensityText.Text = (safe.Particles?.Density ?? 60).ToString();
            enableUiSoundsCheck.IsChecked = safe.Audio?.EnableUiSound == true;
            hoverSoundPathText.Text = safe.Audio?.HoverSoundPath ?? string.Empty;
            clickSoundPathText.Text = safe.Audio?.ClickSoundPath ?? string.Empty;
            completeSoundPathText.Text = safe.Audio?.CompleteSoundPath ?? string.Empty;
            enableHardwareCheckCheck.IsChecked = safe.HardwareRequirement?.Enabled == true;
            minCpuCoresText.Text = (safe.HardwareRequirement?.MinCpuLogicalCores ?? 4).ToString();
            minRamGbText.Text = (safe.HardwareRequirement?.MinRamGb ?? 8).ToString();
            minGpuMbText.Text = (safe.HardwareRequirement?.MinGpuDedicatedMb ?? 2048).ToString();
            enableMiniGameCheck.IsChecked = safe.MiniGame?.Enabled == true;
            SetComboTag(miniGameTypeCombo, safe.MiniGame?.GameType, "Flappy");
            miniGameStartPercentText.Text = (safe.MiniGame?.StartPercent ?? 10).ToString();
            miniGameEndPercentText.Text = (safe.MiniGame?.EndPercent ?? 90).ToString();
            enableDiscordPresenceCheck.IsChecked = safe.DiscordPresence?.Enabled == true;
            discordApplicationIdText.Text = safe.DiscordPresence?.ApplicationId ?? string.Empty;
            discordStatusTemplateText.Text = string.IsNullOrWhiteSpace(safe.DiscordPresence?.StatusTemplate) ? "{PackageName} kuruluyor (%{Progress})" : safe.DiscordPresence.StatusTemplate;
            enableCustomCssCheck.IsChecked = safe.EnableCustomCss;
            customCssText.Text = safe.CustomCss ?? string.Empty;
            additionalThemeTokenOverrides.Clear();
            if (safe.ThemeTokenOverrides != null)
            {
                foreach ((string tokenKey, string tokenValue) in safe.ThemeTokenOverrides)
                {
                    if (!string.IsNullOrWhiteSpace(tokenKey) && !string.IsNullOrWhiteSpace(tokenValue))
                        additionalThemeTokenOverrides[tokenKey] = NormalizeHexColor(tokenValue, tokenValue);
                }
                if (safe.ThemeTokenOverrides.TryGetValue("button.primary.background", out string primaryBackground))
                    themeButtonCustomColorText.Text = NormalizeHexColor(primaryBackground, themeButtonCustomColorText.Text);
                if (safe.ThemeTokenOverrides.TryGetValue("text.accent", out string accent))
                    themeButtonEffectAccentText.Text = NormalizeHexColor(accent, themeButtonEffectAccentText.Text);
                if (safe.ThemeTokenOverrides.TryGetValue("status.success", out string statusSuccess))
                    themeTokenBatchColorText.Text = NormalizeHexColor(statusSuccess, themeTokenBatchColorText.Text);
            }

            designElementCustomizations.Clear();
            foreach (UiElementCustomization customization in safe.ElementCustomizations ?? new List<UiElementCustomization>())
            {
                if (customization == null || string.IsNullOrWhiteSpace(customization.ElementKey))
                    continue;
                designElementCustomizations[customization.ElementKey] = customization;
                if (!string.IsNullOrWhiteSpace(customization.DisplayText))
                    ApplyElementTextToDesign(customization.ElementKey, customization.DisplayText);
                if (IsButtonElementKey(customization.ElementKey) && GetDesignElementByKey(customization.ElementKey) is Border buttonBorder)
                    ApplyButtonCustomizationVisual(buttonBorder, customization);
            }
            ApplyThemeOpacityPreview();
        }

        private InstallerConfiguration BuildPreviewConfiguration()
        {
            string outputDirectory = outputDirectoryText.Text.Trim();
            string packageName = packageNameText.Text.Trim();
            string gameExecutable = gameExeText.Text.Trim();
            if (string.IsNullOrWhiteSpace(packageName))
                packageName = "Kurulum Paketi";
            if (string.IsNullOrWhiteSpace(gameExecutable))
                gameExecutable = "Fallout3.exe";

            string backgroundPath = backgroundImageText.Text.Trim();
            string musicPath = musicFileText.Text.Trim();

            if (!string.IsNullOrWhiteSpace(backgroundPath) && !File.Exists(backgroundPath))
                throw new FileNotFoundException("Arka plan görseli bulunamadı: " + backgroundPath);
            if (!string.IsNullOrWhiteSpace(musicPath) && !File.Exists(musicPath))
                throw new FileNotFoundException("Müzik dosyası bulunamadı: " + musicPath);

            return new InstallerConfiguration
            {
                PackageName = packageName,
                GameExecutableName = gameExecutable,
                WarnWhenExecutableMissing = warnExeMissingCheck.IsChecked == true,
                PreferredInstallPath = outputDirectory,
                GameSourceDirectory = gameSourceText.Text.Trim(),
                DocumentsSourceDirectory = documentsSourceText.Text.Trim(),
                GamePayloadZipPath = @"Resources\GameFiles.zip",
                DocumentsPayloadZipPath = @"Resources\DocumentsFiles.zip",
                BackgroundImagePath = backgroundPath,
                MusicFilePath = musicPath,
                Layout = editableLayout ?? ParseLayoutFromUi(),
                Branding = BuildBrandingFromUi(),
                Signing = BuildSigningFromUi(),
                Splash = BuildSplashFromUi(),
                Slides = BuildSlidesFromUi(),
                FileFilters = BuildFileFiltersFromUi(),
                Preflight = BuildPreflightFromUi(),
                Product = BuildProductFromUi(),
                Ui = BuildUiFromCreator(),
                InstallBehavior = BuildInstallBehaviorFromUi(),
                Integration = BuildIntegrationFromUi(),
                Outputs = BuildOutputSettings(),
                Scripting = BuildScriptingConfiguration(),
                Services = BuildServiceIntegrationConfiguration(),
                Cloud = BuildCloudIntegrationConfiguration(),
                Updater = BuildUpdaterConfiguration(),
                CiCd = BuildCiCdConfiguration(),
                Plugins = BuildPluginConfiguration(),
                Localization = BuildLocalizationConfiguration(),
                Gaming = BuildGamingConfigurationFromUi()
            };
        }

        private FileFilterSettings BuildFileFiltersFromUi()
        {
            return new FileFilterSettings
            {
                Enabled = enablePatternFilterCheck.IsChecked == true,
                IncludePatterns = ParsePatterns(includePatternsText.Text),
                ExcludePatterns = ParsePatterns(excludePatternsText.Text)
            };
        }

        private PreflightSettings BuildPreflightFromUi()
        {
            return new PreflightSettings
            {
                Enabled = preflightEnableCheck.IsChecked == true,
                CheckDiskSpace = preflightDiskCheck.IsChecked == true,
                CheckWritePermission = preflightPermissionCheck.IsChecked == true,
                CheckTargetExecutable = preflightExeCheck.IsChecked == true,
                MinFreeDiskBytes = Math.Max(1, ParseLong(preflightMinDiskMbText.Text, 2048)) * 1024 * 1024
            };
        }

        private SplashSettings BuildSplashFromUi()
        {
            return new SplashSettings
            {
                Enabled = enableSplashCheck.IsChecked == true,
                ImagePath = splashImagePathText.Text.Trim(),
                DurationMs = ParseInt(splashDurationText.Text, 2000)
            };
        }

        private SlideSettings BuildSlidesFromUi()
        {
            return new SlideSettings
            {
                Enabled = enableSlidesCheck.IsChecked == true,
                IntervalMs = ParseInt(slideIntervalText.Text, 4000),
                Opacity = ParseDouble(slideOpacityText.Text, 1.0),
                DisplayMode = GetSelectedSlideDisplayMode(),
                CustomWidth = ParseDouble(slideCustomWidthText.Text, 1280),
                CustomHeight = ParseDouble(slideCustomHeightText.Text, 720),
                Effect = GetSelectedSlideEffect(),
                ImagePaths = slideImagesList.Items.Cast<object>().Select(x => Convert.ToString(x) ?? string.Empty).Where(x => !string.IsNullOrWhiteSpace(x)).ToList()
            };
        }

        private SetupBranding BuildBrandingFromUi()
        {
            return new SetupBranding
            {
                CompanyName = companyNameText.Text.Trim(),
                ProductName = productNameText.Text.Trim(),
                FileDescription = fileDescriptionText.Text.Trim(),
                Version = versionText.Text.Trim(),
                IconPath = iconPathText.Text.Trim(),
                RcEditPath = rcEditPathText.Text.Trim()
            };
        }

        private ProductConfiguration BuildProductFromUi()
        {
            return new ProductConfiguration
            {
                PublisherName = publisherNameText.Text.Trim(),
                SupportUrl = supportUrlText.Text.Trim(),
                ApplicationIconPath = appIconPathText.Text.Trim(),
                Architecture = GetComboContent(architectureCombo, "x64"),
                CompressionAlgorithm = GetComboContent(compressionAlgorithmCombo, "Deflate"),
                CompressionPreset = GetComboContent(compressionPresetCombo, "Normal"),
                ExternalCompressorPath = externalCompressorPathText.Text.Trim(),
                ZstdCompressorPath = externalCompressorPathText.Text.Trim(),
                SplitPartSizeMb = 0
            };
        }

        private UiConfiguration BuildUiFromCreator()
        {
            return new UiConfiguration
            {
                Language = GetComboTag(installerLanguageCombo, "tr"),
                WelcomeTitle = welcomeTitleText.Text.Trim(),
                WelcomeDescription = welcomeDescriptionText.Text.Trim(),
                EulaRtfPath = eulaRtfPathText.Text.Trim(),
                RequireEulaAcceptance = requireEulaCheck.IsChecked == true,
                LaunchAppAfterInstallDefault = launchAfterInstallDefaultCheck.IsChecked == true,
                OpenReadmeAfterInstallDefault = openReadmeDefaultCheck.IsChecked == true,
                ReadmePath = readmePathText.Text.Trim()
            };
        }

        private InstallBehaviorConfiguration BuildInstallBehaviorFromUi()
        {
            return new InstallBehaviorConfiguration
            {
                ComponentMode = GetComboTag(componentModeCombo, "Full"),
                FileConflictPolicy = GetComboTag(conflictPolicyCombo, "Overwrite")
            };
        }

        private IntegrationConfiguration BuildIntegrationFromUi()
        {
            return new IntegrationConfiguration
            {
                CreateDesktopShortcut = createDesktopShortcutCheck.IsChecked == true,
                CreateStartMenuShortcut = createStartMenuShortcutCheck.IsChecked == true,
                AddToPath = addToPathCheck.IsChecked == true,
                RegisterUninstallEntry = registerUninstallCheck.IsChecked == true
            };
        }

        private ProjectOutputSettings BuildOutputSettings()
        {
            return ProjectOutputSettings.CreateDefault();
        }

        private ScriptingConfiguration BuildScriptingConfiguration()
        {
            return new ScriptingConfiguration
            {
                Engine = "CSharp",
                RuntimePath = "dotnet"
            };
        }

        private ServiceIntegrationConfiguration BuildServiceIntegrationConfiguration()
        {
            return new ServiceIntegrationConfiguration();
        }

        private CloudIntegrationConfiguration BuildCloudIntegrationConfiguration()
        {
            return new CloudIntegrationConfiguration();
        }

        private UpdaterConfiguration BuildUpdaterConfiguration()
        {
            return new UpdaterConfiguration
            {
                Enabled = false,
                CheckOnStartup = true
            };
        }

        private CiCdConfiguration BuildCiCdConfiguration()
        {
            return new CiCdConfiguration();
        }

        private PluginConfiguration BuildPluginConfiguration()
        {
            return new PluginConfiguration();
        }

        private LocalizationConfiguration BuildLocalizationConfiguration()
        {
            return LocalizationConfiguration.CreateDefault();
        }

        private GamingExperienceConfiguration BuildGamingConfigurationFromUi()
        {
            return new GamingExperienceConfiguration
            {
                ThemeName = themeNameText.Text.Trim(),
                ThemeMode = GetSelectedThemeMode(),
                ThemeOpacity = Math.Max(0.35, Math.Min(1, themeOpacitySlider?.Value ?? 1)),
                ThemeAssets = new ThemeAssetConfiguration
                {
                    ThemePackagePath = themePackagePathText.Text.Trim(),
                    EffectPackagePath = effectPackagePathText.Text.Trim(),
                    FontPackagePath = fontPackagePathText.Text.Trim()
                },
                DynamicBackground = new DynamicBackgroundConfiguration
                {
                    EnableVideoBackground = enableVideoBackgroundCheck.IsChecked == true,
                    VideoPath = backgroundVideoPathText.Text.Trim(),
                    EnableParallax = enableParallaxCheck.IsChecked == true,
                    ParallaxStrength = ParseDouble(parallaxStrengthText.Text, 6)
                },
                Particles = new ParticleEffectConfiguration
                {
                    Enabled = enableParticleCheck.IsChecked == true,
                    Preset = GetComboTag(particlePresetCombo, "None"),
                    Density = ParseInt(particleDensityText.Text, 60)
                },
                Audio = new ThemedAudioConfiguration
                {
                    EnableUiSound = enableUiSoundsCheck.IsChecked == true,
                    HoverSoundPath = hoverSoundPathText.Text.Trim(),
                    ClickSoundPath = clickSoundPathText.Text.Trim(),
                    CompleteSoundPath = completeSoundPathText.Text.Trim()
                },
                RightClickDesigner = new RightClickDesignerConfiguration
                {
                    Enabled = true,
                    AllowButtonVisualSwap = true,
                    AllowActionAssign = true,
                    AllowLabelStyleEdit = true
                },
                HardwareRequirement = new HardwareRequirementConfiguration
                {
                    Enabled = enableHardwareCheckCheck.IsChecked == true,
                    MinCpuLogicalCores = ParseInt(minCpuCoresText.Text, 4),
                    MinRamGb = ParseInt(minRamGbText.Text, 8),
                    MinGpuDedicatedMb = ParseInt(minGpuMbText.Text, 2048)
                },
                MiniGame = new MiniGameConfiguration
                {
                    Enabled = enableMiniGameCheck.IsChecked == true,
                    GameType = GetComboTag(miniGameTypeCombo, "Flappy"),
                    StartPercent = ParseInt(miniGameStartPercentText.Text, 10),
                    EndPercent = ParseInt(miniGameEndPercentText.Text, 90)
                },
                DiscordPresence = new DiscordPresenceConfiguration
                {
                    Enabled = enableDiscordPresenceCheck.IsChecked == true,
                    ApplicationId = discordApplicationIdText.Text.Trim(),
                    StatusTemplate = discordStatusTemplateText.Text.Trim()
                },
                EnableCustomCss = enableCustomCssCheck.IsChecked == true,
                CustomCss = customCssText.Text ?? string.Empty,
                ThemeTokenOverrides = BuildThemeTokenOverridesFromUi(),
                ElementCustomizations = designElementCustomizations.Values
                    .Select(c => new UiElementCustomization { ElementKey = c.ElementKey, DisplayText = c.DisplayText, NormalVisualPath = c.NormalVisualPath, HoverVisualPath = c.HoverVisualPath, ClickVisualPath = c.ClickVisualPath, ActionType = c.ActionType, ActionPayload = c.ActionPayload, FontFamily = c.FontFamily, FontSize = c.FontSize, Foreground = c.Foreground, Shadow = c.Shadow, BackgroundOpacity = c.BackgroundOpacity, BorderOpacity = c.BorderOpacity, CornerRadius = c.CornerRadius, ButtonBackground = c.ButtonBackground, ButtonBorder = c.ButtonBorder, ButtonEffect = c.ButtonEffect, ButtonEffectAccent = c.ButtonEffectAccent })
                    .ToList()
            };
        }

        private void ResetThemeTokenOverrides()
        {
            additionalThemeTokenOverrides.Remove("button.secondary.background");
            additionalThemeTokenOverrides.Remove("button.secondary.border");
            additionalThemeTokenOverrides.Remove("button.primary.background");
            additionalThemeTokenOverrides.Remove("button.primary.border");
            additionalThemeTokenOverrides.Remove("button.common.foreground");
            additionalThemeTokenOverrides.Remove("text.accent");
            additionalThemeTokenOverrides.Remove("status.success");

            if (themeButtonCustomColorText != null)
                themeButtonCustomColorText.Text = string.Empty;
            if (themeButtonEffectAccentText != null)
                themeButtonEffectAccentText.Text = string.Empty;
            if (themeTokenBatchColorText != null)
                themeTokenBatchColorText.Text = string.Empty;
        }

        private Dictionary<string, string> BuildThemeTokenOverridesFromUi()
        {
            Dictionary<string, string> overrides = new Dictionary<string, string>(additionalThemeTokenOverrides, StringComparer.OrdinalIgnoreCase);
            RuntimeThemePalette basePalette = creatorThemeManager.ResolvePalette(themeNameText?.Text, GetSelectedThemeMode());

            string desiredPrimary = NormalizeHexColor(themeButtonCustomColorText?.Text, basePalette.PrimaryBackground);
            if (!string.Equals(desiredPrimary, basePalette.PrimaryBackground, StringComparison.OrdinalIgnoreCase))
                overrides["button.primary.background"] = desiredPrimary;
            else
                overrides.Remove("button.primary.background");

            string desiredAccent = NormalizeHexColor(themeButtonEffectAccentText?.Text, basePalette.AccentForeground);
            if (!string.Equals(desiredAccent, basePalette.AccentForeground, StringComparison.OrdinalIgnoreCase))
            {
                overrides["text.accent"] = desiredAccent;
                overrides["button.primary.border"] = desiredAccent;
            }
            else
            {
                overrides.Remove("text.accent");
                if (additionalThemeTokenOverrides.TryGetValue("button.primary.border", out string borderValue) &&
                    !string.Equals(borderValue, desiredAccent, StringComparison.OrdinalIgnoreCase))
                {
                    overrides["button.primary.border"] = borderValue;
                }
                else
                {
                    overrides.Remove("button.primary.border");
                }
            }

            return overrides;
        }

        private SigningSettings BuildSigningFromUi()
        {
            return new SigningSettings
            {
                EnableSigning = signEnableCheck.IsChecked == true,
                SignToolPath = signToolPathText.Text.Trim(),
                CertificatePfxPath = signPfxPathText.Text.Trim(),
                CertificatePassword = signPasswordText.Password,
                TimestampUrl = timestampUrlText.Text.Trim()
            };
        }

        private InstallerLayout ParseLayoutFromUi()
        {
            string json = layoutJsonText.Text.Trim();
            if (string.IsNullOrWhiteSpace(json))
                editableLayout = InstallerLayout.CreateDefault();
            else
                LoadLayoutFromJson(json);
            return editableLayout ?? InstallerLayout.CreateDefault();
        }

        private void UpdateBuildProgress(BuildProgressInfo progressInfo)
        {
            double percent = progressInfo.TotalBytes <= 0 ? 0 : (double)progressInfo.ProcessedBytes / progressInfo.TotalBytes * 100;
            buildProgressBar.Value = Math.Max(0, Math.Min(100, percent));
            progressDetailText.Text = $"{progressInfo.Stage}: {progressInfo.CurrentItem}";
            statusText.Text = $"{percent:0.0}%";
            AddLog($"{progressInfo.Stage} - {progressInfo.CurrentItem}");
        }

        private void AddLog(string message)
        {
            string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => AddLog(message));
                return;
            }
            logList.Items.Add(line);
            logList.ScrollIntoView(line);
        }

        private void AddVerificationReportLine(string message)
        {
            string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
            lock (buildVerificationLines)
            {
                buildVerificationLines.Add(line);
            }
            if (!Dispatcher.CheckAccess())
                return;
            verificationReportList.Items.Add(line);
            verificationReportList.ScrollIntoView(line);
        }

        private void WriteVerificationReportJson(string outputExePath)
        {
            string outputDirectory = Path.GetDirectoryName(outputExePath) ?? AppContext.BaseDirectory;
            string reportFileName = Path.GetFileNameWithoutExtension(outputExePath) + ".verification.json";
            string reportPath = Path.Combine(outputDirectory, reportFileName);
            List<string> snapshot;
            lock (buildVerificationLines)
            {
                snapshot = buildVerificationLines.ToList();
            }
            var payload = new
            {
                GeneratedAt = DateTime.Now.ToString("O"),
                OutputExe = outputExePath,
                VerificationLines = snapshot
            };
            string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(reportPath, json);
            AddVerificationReportLine("JSON doğrulama raporu yazıldı: " + reportPath);
        }

        private void UpdateSummary()
        {
            long gameBytes = GetDirectorySize(gameSourceText.Text.Trim());
            long documentsBytes = GetDirectorySize(documentsSourceText.Text.Trim());
            long assetsBytes = GetFileLengthOrZero(backgroundImageText.Text.Trim()) + GetFileLengthOrZero(musicFileText.Text.Trim());
            assetsBytes += GetFileLengthOrZero(splashImagePathText.Text.Trim());
            assetsBytes += slideImagesList.Items.Cast<object>().Select(x => GetFileLengthOrZero(Convert.ToString(x) ?? string.Empty)).Sum();
            long totalBytes = gameBytes + documentsBytes + assetsBytes;
            string packageName = string.IsNullOrWhiteSpace(packageNameText.Text.Trim()) ? "KurulumPaketi" : MakeSafeFileName(packageNameText.Text.Trim());
            string outputDirectory = string.IsNullOrWhiteSpace(outputDirectoryText.Text.Trim()) ? AppContext.BaseDirectory : outputDirectoryText.Text.Trim();
            string outputExePath = Path.Combine(outputDirectory, packageName + "_Setup.exe");
            summaryText.Text = $"Özet: Oyun {FormatSize(gameBytes)} | Belgeler {FormatSize(documentsBytes)} | Tema {FormatSize(assetsBytes)} | Toplam {FormatSize(totalBytes)} | Çıktı: {outputExePath}";
        }

        private CompressionLevel GetSelectedCompressionLevel()
        {
            string preset = GetComboContent(compressionPresetCombo, "Normal");
            return preset switch
            {
                "Hızlı" => CompressionLevel.Fastest,
                "Ultra" => CompressionLevel.Optimal,
                _ => CompressionLevel.Optimal
            };
        }

        private string GetSelectedCompressionMode()
        {
            if (compressionModeCombo.SelectedItem is System.Windows.Controls.ComboBoxItem selectedItem)
                return Convert.ToString(selectedItem.Content) ?? "Optimal";
            return "Optimal";
        }

        private string GetSelectedThemeMode()
        {
            return GetComboTag(themeModeCombo, "Dark");
        }

        private void SetSelectedThemeMode(string mode)
        {
            SetComboTag(themeModeCombo, mode, "Dark");
        }

        private string GetComboContent(System.Windows.Controls.ComboBox combo, string fallback)
        {
            if (combo?.SelectedItem is System.Windows.Controls.ComboBoxItem selectedItem)
                return Convert.ToString(selectedItem.Content) ?? fallback;
            return fallback;
        }

        private string GetComboTag(System.Windows.Controls.ComboBox combo, string fallback)
        {
            if (combo?.SelectedItem is System.Windows.Controls.ComboBoxItem selectedItem)
            {
                string tag = Convert.ToString(selectedItem.Tag) ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(tag))
                    return tag;
                return Convert.ToString(selectedItem.Content) ?? fallback;
            }
            return fallback;
        }

        private void SetComboContent(System.Windows.Controls.ComboBox combo, string value, string fallback)
        {
            string expected = string.IsNullOrWhiteSpace(value) ? fallback : value;
            foreach (object item in combo.Items)
            {
                if (item is System.Windows.Controls.ComboBoxItem comboItem && string.Equals(Convert.ToString(comboItem.Content), expected, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedItem = comboItem;
                    return;
                }
            }
            combo.SelectedIndex = 0;
        }

        private void SetComboTag(System.Windows.Controls.ComboBox combo, string value, string fallback)
        {
            string expected = string.IsNullOrWhiteSpace(value) ? fallback : value;
            foreach (object item in combo.Items)
            {
                if (item is System.Windows.Controls.ComboBoxItem comboItem)
                {
                    string tag = Convert.ToString(comboItem.Tag) ?? string.Empty;
                    if (string.Equals(tag, expected, StringComparison.OrdinalIgnoreCase))
                    {
                        combo.SelectedItem = comboItem;
                        return;
                    }
                }
            }
            combo.SelectedIndex = 0;
        }

        private string GetSelectedSlideDisplayMode()
        {
            if (slideDisplayModeCombo.SelectedItem is System.Windows.Controls.ComboBoxItem selectedItem)
            {
                string selectedTag = Convert.ToString(selectedItem.Tag) ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(selectedTag))
                    return selectedTag;
            }
            return SlideDisplayModes.Fullscreen;
        }

        private string GetSelectedSlideEffect()
        {
            if (slideEffectCombo.SelectedItem is System.Windows.Controls.ComboBoxItem selectedItem)
            {
                string selectedTag = Convert.ToString(selectedItem.Tag) ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(selectedTag))
                    return selectedTag;
            }
            return "None";
        }

        private void SetSelectedSlideDisplayMode(string mode)
        {
            string expectedMode = string.IsNullOrWhiteSpace(mode) ? SlideDisplayModes.Fullscreen : mode;
            foreach (object item in slideDisplayModeCombo.Items)
            {
                if (item is System.Windows.Controls.ComboBoxItem comboItem)
                {
                    string comboTag = Convert.ToString(comboItem.Tag) ?? string.Empty;
                    if (string.Equals(comboTag, expectedMode, StringComparison.OrdinalIgnoreCase))
                    {
                        slideDisplayModeCombo.SelectedItem = comboItem;
                        return;
                    }
                }
            }
            slideDisplayModeCombo.SelectedIndex = 0;
        }

        private void SetSelectedSlideEffect(string effect)
        {
            string expectedEffect = string.IsNullOrWhiteSpace(effect) ? "None" : effect;
            foreach (object item in slideEffectCombo.Items)
            {
                if (item is System.Windows.Controls.ComboBoxItem comboItem)
                {
                    string comboTag = Convert.ToString(comboItem.Tag) ?? string.Empty;
                    if (string.Equals(comboTag, expectedEffect, StringComparison.OrdinalIgnoreCase))
                    {
                        slideEffectCombo.SelectedItem = comboItem;
                        return;
                    }
                }
            }
            slideEffectCombo.SelectedIndex = 0;
        }

        private void SetCompressionMode(string compressionMode)
        {
            string mode = string.IsNullOrWhiteSpace(compressionMode) ? "Optimal" : compressionMode;
            foreach (object item in compressionModeCombo.Items)
            {
                if (item is System.Windows.Controls.ComboBoxItem comboItem && string.Equals(Convert.ToString(comboItem.Content), mode, StringComparison.OrdinalIgnoreCase))
                {
                    compressionModeCombo.SelectedItem = comboItem;
                    return;
                }
            }
            compressionModeCombo.SelectedIndex = 0;
        }

        private void SetBuildState(bool isBuilding)
        {
            buildButton.IsEnabled = !isBuilding;
            previewButton.IsEnabled = !isBuilding;
            cancelBuildButton.IsEnabled = isBuilding;
        }

        private long GetDirectorySize(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
                return 0;
            if (!Directory.Exists(directoryPath))
                return 0;
            return Directory.GetFiles(directoryPath, "*", SearchOption.AllDirectories)
                .Select(path => new FileInfo(path).Length)
                .Sum();
        }

        private long GetFileLengthOrZero(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return 0;
            return File.Exists(filePath) ? new FileInfo(filePath).Length : 0;
        }

        private long SumFileSizes(IEnumerable<string> files)
        {
            return files.Select(path => new FileInfo(path).Length).Sum();
        }

        private string FormatSize(long bytes)
        {
            double value = bytes;
            string[] units = { "B", "KB", "MB", "GB" };
            int unitIndex = 0;
            while (value >= 1024 && unitIndex < units.Length - 1)
            {
                value /= 1024;
                unitIndex++;
            }
            return $"{value:0.##} {units[unitIndex]}";
        }

        private void DeleteFileIfExists(string path)
        {
            if (File.Exists(path))
                File.Delete(path);
        }

        private string MakeSafeFileName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;
            foreach (char invalidChar in Path.GetInvalidFileNameChars())
                value = value.Replace(invalidChar, '_');
            return value.Trim();
        }

        private int ParseInt(string text, int fallback)
        {
            return int.TryParse(text, out int value) ? value : fallback;
        }

        private long ParseLong(string text, long fallback)
        {
            return long.TryParse(text, out long value) ? value : fallback;
        }

        private List<string> ParsePatterns(string patternText)
        {
            return (patternText ?? string.Empty)
                .Split(new[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.Trim())
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private void OpenPatternWizard_Click(object sender, RoutedEventArgs e)
        {
            Window wizard = new Window
            {
                Title = "Desen Sihirbazı",
                Width = 460,
                Height = 360,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this
            };
            StackPanel panel = new StackPanel { Margin = new Thickness(12) };
            wizard.Content = panel;
            panel.Children.Add(new TextBlock { Text = "Dahil/Hariç hazır desenleri seçin", Margin = new Thickness(0, 0, 0, 8), FontWeight = FontWeights.SemiBold });
            var includeGameData = new System.Windows.Controls.CheckBox { Content = "Dahil: Data/**" };
            var includeTextures = new System.Windows.Controls.CheckBox { Content = "Dahil: Textures/**" };
            var excludeDebug = new System.Windows.Controls.CheckBox { Content = "Hariç: *.pdb;*.xml;*.log", IsChecked = true };
            var excludeTemp = new System.Windows.Controls.CheckBox { Content = "Hariç: Temp/**;Cache/**", IsChecked = true };
            panel.Children.Add(includeGameData);
            panel.Children.Add(includeTextures);
            panel.Children.Add(excludeDebug);
            panel.Children.Add(excludeTemp);
            DockPanel buttons = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            System.Windows.Controls.Button apply = new System.Windows.Controls.Button { Content = "Uygula", Width = 100, Margin = new Thickness(0, 0, 8, 0) };
            System.Windows.Controls.Button cancel = new System.Windows.Controls.Button { Content = "İptal", Width = 100 };
            buttons.Children.Add(apply);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            apply.Click += (_, __) =>
            {
                List<string> includes = ParsePatterns(includePatternsText.Text);
                List<string> excludes = ParsePatterns(excludePatternsText.Text);
                if (includeGameData.IsChecked == true) includes.Add(@"Data\**");
                if (includeTextures.IsChecked == true) includes.Add(@"Textures\**");
                if (excludeDebug.IsChecked == true) excludes.AddRange(new[] { "*.pdb", "*.xml", "*.log" });
                if (excludeTemp.IsChecked == true) excludes.AddRange(new[] { @"Temp\**", @"Cache\**" });
                includePatternsText.Text = string.Join(";", includes.Distinct(StringComparer.OrdinalIgnoreCase));
                excludePatternsText.Text = string.Join(";", excludes.Distinct(StringComparer.OrdinalIgnoreCase));
                enablePatternFilterCheck.IsChecked = true;
                wizard.DialogResult = true;
                wizard.Close();
            };
            cancel.Click += (_, __) => wizard.Close();
            wizard.ShowDialog();
        }

        private void InputChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (sender == layoutJsonText && !suppressLayoutEvents)
            {
                LoadLayoutFromJson(layoutJsonText.Text);
                RefreshDesignOverlay();
                SyncPropertyEditorsFromSelection();
            }
            if (sender == backgroundImageText)
                RefreshDesignBackground();
            UpdateSummary();
            CaptureFormStateSnapshot();
            SaveProfileToPath(defaultProfilePath);
        }

        private void CompressionModeCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            UpdateSummary();
            CaptureFormStateSnapshot();
            SaveProfileToPath(defaultProfilePath);
        }

        private void WarnExeMissingCheck_Changed(object sender, RoutedEventArgs e)
        {
            CaptureFormStateSnapshot();
            SaveProfileToPath(defaultProfilePath);
        }

        private void SaveProfileToPath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return;
            string directory = Path.GetDirectoryName(filePath) ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);
            CreatorProfile profile = BuildProfileFromUi();
            string json = JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
            SaveLiveNexusProjectSnapshot();
        }

        private void SaveLiveNexusProjectSnapshot()
        {
            try
            {
                InstallerConfiguration snapshot = BuildPreviewConfiguration();
                string targetDirectory = outputDirectoryText.Text.Trim();
                if (string.IsNullOrWhiteSpace(targetDirectory))
                    targetDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                Directory.CreateDirectory(targetDirectory);
                string path = Path.Combine(targetDirectory, "live-preview.nexusproject.json");
                File.WriteAllText(path, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch
            {
            }
        }

        private void LoadProfileIfExists(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return;
            if (!File.Exists(filePath))
                return;
            string json = File.ReadAllText(filePath);
            CreatorProfile profile = JsonSerializer.Deserialize<CreatorProfile>(json);
            if (profile != null)
                ApplyProfile(profile);
        }

        private enum AlignMode
        {
            Left,
            Right,
            Top,
            Bottom,
            CenterX,
            CenterY
        }

        private class ThemeTemplate
        {
            public string Name { get; set; } = string.Empty;
            public string Description { get; set; } = string.Empty;
            public string Version { get; set; } = "1.0";
            public string BackgroundImagePath { get; set; } = string.Empty;
            public string SlideEffect { get; set; } = string.Empty;
            public string ComponentMode { get; set; } = string.Empty;
            public List<string> SlideImages { get; set; } = new List<string>();
            public UiConfiguration Ui { get; set; } = new UiConfiguration();
            public GamingExperienceConfiguration Gaming { get; set; } = new GamingExperienceConfiguration();
        }

        private class BuildRequest
        {
            public string PackageName { get; set; } = string.Empty;
            public string GameExecutableName { get; set; } = string.Empty;
            public string GameSourceDirectory { get; set; } = string.Empty;
            public string DocumentsSourceDirectory { get; set; } = string.Empty;
            public string OutputDirectory { get; set; } = string.Empty;
            public string BackgroundImagePath { get; set; } = string.Empty;
            public string MusicFilePath { get; set; } = string.Empty;
            public bool WarnWhenExecutableMissing { get; set; }
            public bool SelfContainedSingleFile { get; set; } = true;
            public CompressionLevel CompressionLevel { get; set; }
            public string TemplateExePath { get; set; } = string.Empty;
            public string OutputExePath { get; set; } = string.Empty;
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
        }

        private class CreatorProfile
        {
            public string ProfileName { get; set; } = string.Empty;
            public string PackageName { get; set; } = string.Empty;
            public string GameExecutableName { get; set; } = string.Empty;
            public string GameSourceDirectory { get; set; } = string.Empty;
            public string DocumentsSourceDirectory { get; set; } = string.Empty;
            public string BackgroundImagePath { get; set; } = string.Empty;
            public string MusicFilePath { get; set; } = string.Empty;
            public string OutputDirectory { get; set; } = string.Empty;
            public bool WarnWhenExecutableMissing { get; set; }
            public bool SelfContainedSingleFile { get; set; } = true;
            public string CompressionMode { get; set; } = "Optimal";
            public string LayoutJson { get; set; } = string.Empty;
            public string CompanyName { get; set; } = string.Empty;
            public string PublisherName { get; set; } = string.Empty;
            public string SupportUrl { get; set; } = string.Empty;
            public string AppIconPath { get; set; } = string.Empty;
            public string Architecture { get; set; } = "x64";
            public string CompressionAlgorithm { get; set; } = "Deflate";
            public string CompressionPreset { get; set; } = "Normal";
            public string ExternalCompressorPath { get; set; } = string.Empty;
            public string WelcomeTitle { get; set; } = string.Empty;
            public string WelcomeDescription { get; set; } = string.Empty;
            public string InstallerLanguage { get; set; } = "tr";
            public string EulaRtfPath { get; set; } = string.Empty;
            public bool RequireEulaAcceptance { get; set; }
            public string ComponentMode { get; set; } = "Full";
            public string FileConflictPolicy { get; set; } = "Overwrite";
            public bool LaunchAfterInstallDefault { get; set; } = true;
            public bool OpenReadmeDefault { get; set; }
            public string ReadmePath { get; set; } = string.Empty;
            public bool CreateDesktopShortcut { get; set; } = true;
            public bool CreateStartMenuShortcut { get; set; } = true;
            public bool AddToPath { get; set; }
            public bool RegisterUninstallEntry { get; set; } = true;
            public string ProductName { get; set; } = string.Empty;
            public string FileDescription { get; set; } = string.Empty;
            public string Version { get; set; } = "1.0.0.0";
            public string IconPath { get; set; } = string.Empty;
            public string RcEditPath { get; set; } = string.Empty;
            public bool EnableSigning { get; set; }
            public string SignToolPath { get; set; } = string.Empty;
            public string CertificatePfxPath { get; set; } = string.Empty;
            public string CertificatePassword { get; set; } = string.Empty;
            public string TimestampUrl { get; set; } = "http://timestamp.digicert.com";
            public bool SplashEnabled { get; set; }
            public string SplashImagePath { get; set; } = string.Empty;
            public int SplashDurationMs { get; set; } = 2000;
            public bool SlidesEnabled { get; set; }
            public int SlideIntervalMs { get; set; } = 4000;
            public double SlideOpacity { get; set; } = 1.0;
            public string SlideEffect { get; set; } = "None";
            public List<string> SlideImagePaths { get; set; } = new List<string>();
            public string SlideDisplayMode { get; set; } = SlideDisplayModes.Fullscreen;
            public double SlideCustomWidth { get; set; } = 1280;
            public double SlideCustomHeight { get; set; } = 720;
            public bool ProportionalWindowScale { get; set; } = true;
            public bool EnablePatternFilter { get; set; }
            public List<string> IncludePatterns { get; set; } = new List<string>();
            public List<string> ExcludePatterns { get; set; } = new List<string>();
            public bool PreflightEnabled { get; set; } = true;
            public bool PreflightDiskCheck { get; set; } = true;
            public bool PreflightPermissionCheck { get; set; } = true;
            public bool PreflightExeCheck { get; set; } = true;
            public long PreflightMinDiskMb { get; set; } = 2048;
            public GamingExperienceConfiguration Gaming { get; set; } = new GamingExperienceConfiguration();
        }

        private class LayerListItem
        {
            public string Key { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public int ZIndex { get; set; }
            public bool IsLocked { get; set; }
            public bool IsVisible { get; set; } = true;
            public override string ToString() => $"{Name} | Z:{ZIndex} | {(IsLocked ? "Kilitli" : "Açık")} | {(IsVisible ? "Görünür" : "Gizli")}";
        }

        private class LayoutSnapshot
        {
            public double Left { get; set; }
            public double Top { get; set; }
            public double Width { get; set; }
            public double Height { get; set; }
            public double FontSize { get; set; }
        }

        private class BuildProgressInfo
        {
            public BuildProgressInfo(string stage, long processedBytes, long totalBytes, string currentItem)
            {
                Stage = stage;
                ProcessedBytes = processedBytes;
                TotalBytes = totalBytes;
                CurrentItem = currentItem;
            }

            public string Stage { get; }
            public long ProcessedBytes { get; }
            public long TotalBytes { get; }
            public string CurrentItem { get; }
        }
    }
}
