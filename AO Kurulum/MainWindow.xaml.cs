using Microsoft.Win32;
using Microsoft.VisualBasic.Devices;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Media;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Globalization;
using System.Windows.Data;
using AOKurulum.Theme;

namespace AOKurulum
{
    public partial class MainWindow : Window
    {
        private readonly SoundPlayer musicPlayer = new SoundPlayer();
        private readonly MediaPlayer mediaPlayer = new MediaPlayer();
        private readonly InstallerConfiguration config;
        private readonly string runtimeBaseDirectory;
        private BitmapSource backgroundBitmapSource;
        private MemoryStream musicStream;
        private string installPath;
        private DispatcherTimer slideTimer;
        private List<string> slideImagePaths = new List<string>();
        private int currentSlideIndex;
        private readonly bool isPreviewMode;
        private readonly string uiLanguageCode;

        private WindowState originalWindowState;
        private WindowStyle originalWindowStyle;
        private ResizeMode originalResizeMode;
        private bool isSlideFullscreenMode;
        private bool preflightApproved;
        private List<InstallOperation> pendingOperations = new List<InstallOperation>();
        private bool eulaApproved;
        private DateTime installStartTime;
        private readonly List<string> installedTargetPaths = new List<string>();
        private readonly List<string> createdRegistryValueSignatures = new List<string>();
        private readonly List<string> addedUserPathEntries = new List<string>();
        private readonly IDiscordService discordService;
        private readonly ThemeManager themeManager;
        private RuntimeThemePalette activeThemePalette = new RuntimeThemePalette();
        private int miniGamePseudoScore;
        private readonly Dictionary<System.Windows.Controls.Button, ThemeButtonVisualState> themedButtonVisualStates = new Dictionary<System.Windows.Controls.Button, ThemeButtonVisualState>();

        private record ButtonTextUndoAction(string ButtonName, string OldText, string NewText);
        private readonly Stack<ButtonTextUndoAction> buttonTextUndoStack = new Stack<ButtonTextUndoAction>();
        private sealed class ThemeButtonVisualState
        {
            public Brush NormalBackground { get; init; }
            public Brush HoverBackground { get; init; }
            public Brush PressedBackground { get; init; }
        }

        private class ButtonEditorItem
        {
            public string ButtonName { get; set; } = string.Empty;
            public System.Windows.Controls.Button Button { get; set; }
            public override string ToString() => $"{ButtonName} - '{Button?.Content?.ToString() ?? ""}'";
        }

        public MainWindow()
            : this(InstallerConfiguration.Load(AppContext.BaseDirectory), false, AppContext.BaseDirectory)
        {
        }

        public MainWindow(InstallerConfiguration installerConfiguration, bool isPreviewMode, string baseDirectory)
        {
            InitializeComponent();
            config = installerConfiguration ?? new InstallerConfiguration();
            this.isPreviewMode = isPreviewMode;
            uiLanguageCode = NormalizeLanguageCode(config.Ui?.Language);
            runtimeBaseDirectory = string.IsNullOrWhiteSpace(baseDirectory) ? AppContext.BaseDirectory : baseDirectory;
            themeManager = ThemeManager.Load(Path.Combine(runtimeBaseDirectory, "Themes", "theme-catalog.json"));
            discordService = DiscordServiceFactory.Create(config, runtimeBaseDirectory);
            Title = string.IsNullOrWhiteSpace(config.PackageName) ? Title : config.PackageName;
            ApplyLocalizedUiText();

            originalWindowState = this.WindowState;
            originalWindowStyle = this.WindowStyle;
            originalResizeMode = this.ResizeMode;
            isSlideFullscreenMode = false;
            ApplyWindowSizeFromLayout();
            ApplyControlLayoutsFromConfiguration();
            if (this.isPreviewMode)
            {
                previewCloseButton.Visibility = Visibility.Visible;
                if (openButtonEditorPanelButton != null)
                    openButtonEditorPanelButton.Visibility = Visibility.Collapsed;
                if (buttonEditorPanel != null)
                    buttonEditorPanel.Visibility = Visibility.Collapsed;
                ShowSplashIfConfigured();
            }
            installPath = DetectGameInstallPath();
            if (string.IsNullOrWhiteSpace(installPath))
                installPath = GetDefaultGamePath();
            installPathText.Text = installPath;
            InitializeWizardUiFromConfiguration();
            ApplyThemeVisualStylePack();
            ApplyThemeAssets();
            RenderOptions.SetBitmapScalingMode(backgroundImage, BitmapScalingMode.HighQuality);
            RenderOptions.SetBitmapScalingMode(slideBackgroundImage, BitmapScalingMode.HighQuality);
            try
            {
                StartSlideShow();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Slide show hata: " + ex.Message);
                slideBackgroundImage.Visibility = Visibility.Collapsed;
            }

            PlayConfiguredMusic();
            Closed += MainWindow_Closed;
            this.PreviewKeyDown += MainWindow_PreviewKeyDown;
        }

        private void MainWindow_Closed(object sender, EventArgs e)
        {
            slideTimer?.Stop();
            musicPlayer.Stop();
            mediaPlayer.Stop();
            mediaPlayer.Close();
            musicStream?.Dispose();
            discordService?.Dispose();
        }

        private void WindowRootGrid_PreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ClickCount != 1)
                return;
            if (e.OriginalSource is not DependencyObject source)
                return;
            if (FindInteractiveParent(source) != null)
                return;
            try
            {
                DragMove();
            }
            catch
            {
            }
        }

        private DependencyObject FindInteractiveParent(DependencyObject current)
        {
            while (current != null)
            {
                if (current is System.Windows.Controls.TextBox ||
                    current is PasswordBox ||
                    current is System.Windows.Controls.ComboBox ||
                    current is System.Windows.Controls.CheckBox ||
                    current is System.Windows.Controls.Button ||
                    current is System.Windows.Controls.ListBox ||
                    current is System.Windows.Controls.RichTextBox ||
                    current is System.Windows.Controls.Slider ||
                    current is System.Windows.Controls.Primitives.ScrollBar)
                    return current;

                current = VisualTreeHelper.GetParent(current);
            }

            return null;
        }

        private string NormalizeLanguageCode(string language)
        {
            string value = (language ?? string.Empty).Trim().ToLowerInvariant();
            if (value.StartsWith("en") || value == "english")
                return "en";
            if (value.StartsWith("fr") || value.Contains("fran"))
                return "fr";
            if (value.StartsWith("de") || value.Contains("ger") || value.Contains("deut"))
                return "de";
            return "tr";
        }

        private string L(string tr, string en, string fr, string de)
        {
            if (string.Equals(uiLanguageCode, "en", StringComparison.OrdinalIgnoreCase))
                return en;
            if (string.Equals(uiLanguageCode, "fr", StringComparison.OrdinalIgnoreCase))
                return fr;
            if (string.Equals(uiLanguageCode, "de", StringComparison.OrdinalIgnoreCase))
                return de;
            return tr;
        }

        private void ApplyLocalizedUiText()
        {
            browseButton.Content = L("Gözat", "Browse", "Parcourir", "Durchsuchen");
            startButton.Content = L("Başlat", "Start", "Démarrer", "Starten");
            cancelButton.Content = L("İptal", "Cancel", "Annuler", "Abbrechen");
            preflightTitleText.Text = L("Kurulum Öncesi Kontroller", "Pre-Installation Checks", "Vérifications pré-installation", "Vorinstallationsprüfungen");
            preflightCancelButton.Content = L("İptal", "Cancel", "Annuler", "Abbrechen");
            preflightContinueButton.Content = L("Devam Et", "Continue", "Continuer", "Weiter");
            eulaTitleText.Text = L("Lisans Sözleşmesi", "License Agreement", "Contrat de licence", "Lizenzvereinbarung");
            eulaAcceptCheck.Content = L("Lisans sözleşmesini kabul ediyorum", "I accept the license agreement", "J'accepte le contrat de licence", "Ich akzeptiere die Lizenzvereinbarung");
            eulaCancelButton.Content = L("İptal", "Cancel", "Annuler", "Abbrechen");
            eulaContinueButton.Content = L("Devam Et", "Continue", "Continuer", "Weiter");
            completeMessage.Text = L("Kurulum başarıyla tamamlandı.", "Installation completed successfully.", "Installation terminée avec succès.", "Installation erfolgreich abgeschlossen.");
            launchAfterInstallCheck.Content = L("Uygulamayı çalıştır", "Launch application", "Lancer l'application", "Anwendung starten");
            openReadmeCheck.Content = L("Benioku dosyasını aç", "Open readme file", "Ouvrir le fichier README", "Readme-Datei öffnen");
            discordPresenceCheck.Content = L("Discord durumunu paylaş", "Share Discord status", "Partager le statut Discord", "Discord-Status teilen");
            finishButton.Content = L("Bitir", "Finish", "Terminer", "Fertig");
            closeButton.Content = L("Kapat", "Close", "Fermer", "Schließen");

            foreach (object item in componentModeCombo.Items)
            {
                if (item is not ComboBoxItem comboItem)
                    continue;
                string tag = Convert.ToString(comboItem.Tag) ?? string.Empty;
                if (string.Equals(tag, "Full", StringComparison.OrdinalIgnoreCase))
                    comboItem.Content = L("Tam Kurulum", "Full Installation", "Installation complète", "Vollständige Installation");
                else if (string.Equals(tag, "Minimum", StringComparison.OrdinalIgnoreCase))
                    comboItem.Content = L("Minimum Kurulum", "Minimum Installation", "Installation minimale", "Minimale Installation");
                else if (string.Equals(tag, "Custom", StringComparison.OrdinalIgnoreCase))
                    comboItem.Content = L("Özel Kurulum", "Custom Installation", "Installation personnalisée", "Benutzerdefinierte Installation");
            }

            ApplyButtonTextOverrides();
            PopulateButtonEditorList();
        }

        private void InitializeWizardUiFromConfiguration()
        {
            string componentMode = config.InstallBehavior?.ComponentMode ?? "Full";
            foreach (object item in componentModeCombo.Items)
            {
                if (item is ComboBoxItem comboItem && string.Equals(Convert.ToString(comboItem.Tag), componentMode, StringComparison.OrdinalIgnoreCase))
                {
                    componentModeCombo.SelectedItem = comboItem;
                    break;
                }
            }
            if (componentModeCombo.SelectedIndex < 0)
                componentModeCombo.SelectedIndex = 0;

            launchAfterInstallCheck.IsChecked = config.Ui?.LaunchAppAfterInstallDefault != false;
            openReadmeCheck.IsChecked = config.Ui?.OpenReadmeAfterInstallDefault == true;
            bool discordEnabled = config.Gaming?.DiscordPresence?.Enabled == true;
            enableDiscordPresenceCheck.IsChecked = discordEnabled;
            discordPresenceCheck.IsChecked = discordEnabled;
            discordPresenceCheck.IsEnabled = discordEnabled;

            if (!string.IsNullOrWhiteSpace(config.Ui?.WelcomeTitle))
                Title = config.Ui.WelcomeTitle;
        }

        private void ApplyButtonTextOverrides()
        {
            if (config.Ui?.ButtonTextOverrides == null)
                return;

            foreach (var overrideEntry in config.Ui.ButtonTextOverrides)
            {
                if (string.IsNullOrWhiteSpace(overrideEntry.Key))
                    continue;

                if (FindName(overrideEntry.Key) is System.Windows.Controls.Button button)
                {
                    button.Content = overrideEntry.Value;
                }
            }
        }

        private void ApplyThemeVisualStylePack()
        {
            RuntimeThemePalette palette = ResolveThemePalette(config?.Gaming?.ThemeName, config?.Gaming?.ThemeMode);
            activeThemePalette = palette;
            double themeOpacity = Math.Max(0.35, Math.Min(1, config?.Gaming?.ThemeOpacity ?? 1));
            ApplyThemeOpacity(themeOpacity);
            ApplyButtonPalette(browseButton, palette.SecondaryBackground, palette.SecondaryBorder, palette.ButtonForeground, themeOpacity);
            ApplyButtonPalette(cancelButton, palette.SecondaryBackground, palette.SecondaryBorder, palette.ButtonForeground, themeOpacity);
            ApplyButtonPalette(startButton, palette.PrimaryBackground, palette.PrimaryBorder, palette.ButtonForeground, themeOpacity);
            installPathText.Background = ApplyOpacityToBrush(ParseBrushOrDefault(palette.InputBackground, installPathText.Background), themeOpacity);
            installPathText.BorderBrush = ApplyOpacityToBrush(ParseBrushOrDefault(palette.InputBorder, installPathText.BorderBrush), themeOpacity);
            installPathText.Foreground = ParseBrushOrDefault(palette.InputForeground, installPathText.Foreground);
            componentModeCombo.Background = ApplyOpacityToBrush(ParseBrushOrDefault(palette.InputBackground, componentModeCombo.Background), themeOpacity);
            componentModeCombo.BorderBrush = ApplyOpacityToBrush(ParseBrushOrDefault(palette.InputBorder, componentModeCombo.BorderBrush), themeOpacity);
            componentModeCombo.Foreground = ParseBrushOrDefault(palette.InputForeground, componentModeCombo.Foreground);
            progressBar.Background = ApplyOpacityToBrush(ParseBrushOrDefault(palette.InputBackground, progressBar.Background), themeOpacity);
            progressBar.BorderBrush = ApplyOpacityToBrush(ParseBrushOrDefault(palette.InputBorder, progressBar.BorderBrush), themeOpacity);
            progressBar.Foreground = ParseBrushOrDefault(palette.ProgressForeground, progressBar.Foreground);
            progressPercentageText.Foreground = ParseBrushOrDefault(palette.AccentForeground, progressPercentageText.Foreground);
            currentFileName.Foreground = ParseBrushOrDefault(palette.BodyForeground, currentFileName.Foreground);
            remainingTimeText.Foreground = ParseBrushOrDefault(palette.MutedForeground, remainingTimeText.Foreground);
            ApplyThemeToRuntimeChrome(palette, themeOpacity);
            ApplyElementCustomizationsFromTheme();
        }

        private void ApplyThemeToRuntimeChrome(RuntimeThemePalette palette, double themeOpacity)
        {
            Brush panelBackground = ApplyOpacityToBrush(ParseBrushOrDefault(palette.InputBackground, new SolidColorBrush(Color.FromArgb(210, 16, 24, 33))), themeOpacity);
            Brush panelBorder = ApplyOpacityToBrush(ParseBrushOrDefault(palette.InputBorder, new SolidColorBrush(Color.FromArgb(180, 121, 164, 208))), themeOpacity);
            Brush secondaryButtonBackground = ApplyOpacityToBrush(ParseBrushOrDefault(palette.SecondaryBackground, new SolidColorBrush(Color.FromArgb(204, 31, 39, 51))), themeOpacity);
            Brush secondaryButtonBorder = ApplyOpacityToBrush(ParseBrushOrDefault(palette.SecondaryBorder, new SolidColorBrush(Color.FromArgb(170, 134, 167, 200))), themeOpacity);
            Brush baseForeground = ParseBrushOrDefault(palette.BodyForeground, new SolidColorBrush(Color.FromRgb(242, 248, 255)));

            foreach (System.Windows.Controls.Button button in FindVisualChildren<System.Windows.Controls.Button>(windowRootGrid))
            {
                if (button == startButton)
                    continue;
                ApplyButtonPalette(button, palette.SecondaryBackground, palette.SecondaryBorder, palette.ButtonForeground, themeOpacity);
            }

            foreach (TextBlock textBlock in FindVisualChildren<TextBlock>(windowRootGrid))
                textBlock.Foreground = baseForeground;

            foreach (CheckBox checkBox in FindVisualChildren<CheckBox>(windowRootGrid))
                checkBox.Foreground = baseForeground;

            foreach (Border border in FindVisualChildren<Border>(windowRootGrid))
            {
                border.Background = panelBackground;
                border.BorderBrush = panelBorder;
            }

            foreach (System.Windows.Controls.TextBox textBox in FindVisualChildren<System.Windows.Controls.TextBox>(windowRootGrid))
            {
                textBox.Background = panelBackground;
                textBox.BorderBrush = panelBorder;
                textBox.Foreground = ParseBrushOrDefault(palette.InputForeground, textBox.Foreground);
            }

            foreach (ComboBox comboBox in FindVisualChildren<ComboBox>(windowRootGrid))
            {
                comboBox.Background = panelBackground;
                comboBox.BorderBrush = panelBorder;
                comboBox.Foreground = ParseBrushOrDefault(palette.InputForeground, comboBox.Foreground);
            }

            foreach (ListBox listBox in FindVisualChildren<ListBox>(windowRootGrid))
            {
                listBox.Background = panelBackground;
                listBox.BorderBrush = panelBorder;
                listBox.Foreground = baseForeground;
            }

            foreach (RichTextBox richTextBox in FindVisualChildren<RichTextBox>(windowRootGrid))
            {
                richTextBox.Background = panelBackground;
                richTextBox.BorderBrush = panelBorder;
                richTextBox.Foreground = baseForeground;
            }

            eulaAcceptCheck.Foreground = baseForeground;
            launchAfterInstallCheck.Foreground = baseForeground;
            openReadmeCheck.Foreground = baseForeground;
            progressBar.Background = ApplyOpacityToBrush(ParseBrushOrDefault(palette.InputBackground, progressBar.Background), themeOpacity);
            progressBar.BorderBrush = ApplyOpacityToBrush(ParseBrushOrDefault(palette.InputBorder, progressBar.BorderBrush), themeOpacity);
            progressBar.Foreground = ParseBrushOrDefault(palette.ProgressForeground, progressBar.Foreground);
            installPathLabel.Foreground = ParseBrushOrDefault(palette.MutedForeground, installPathLabel.Foreground);
            backgroundImage.Effect = null;
            slideBackgroundImage.Effect = null;

            if (config?.Gaming?.ThemeName?.IndexOf("Neon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                config?.Gaming?.ThemeName?.IndexOf("Cyberpunk", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Color glow = (ParseBrushOrDefault(palette.AccentForeground, Brushes.Cyan) as SolidColorBrush)?.Color ?? Color.FromRgb(0, 229, 255);
                DropShadowEffect effect = new DropShadowEffect
                {
                    Color = glow,
                    BlurRadius = 22,
                    ShadowDepth = 0,
                    Opacity = 0.3
                };
                backgroundImage.Effect = effect;
                slideBackgroundImage.Effect = effect;
            }
        }

        private RuntimeThemePalette ResolveThemePalette(string themeName, string themeMode)
        {
            RuntimeThemePalette palette = themeManager.ResolvePalette(themeName, themeMode);
            Dictionary<string, string> overrides = config?.Gaming?.ThemeTokenOverrides;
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

        private void ApplyButtonPalette(System.Windows.Controls.Button button, string backgroundHex, string borderHex, string foregroundHex, double themeOpacity)
        {
            if (button == null)
                return;
            Brush background = ApplyOpacityToBrush(ParseBrushOrDefault(backgroundHex, button.Background), themeOpacity);
            Brush border = ApplyOpacityToBrush(ParseBrushOrDefault(borderHex, button.BorderBrush), themeOpacity);
            Brush foreground = ParseBrushOrDefault(foregroundHex, button.Foreground);
            button.Background = background;
            button.BorderBrush = border;
            button.Foreground = foreground;
            RegisterThemedButtonState(button, background, BuildLighterBrush(background, 1.15), BuildLighterBrush(background, 0.85));
        }

        private void ApplyElementCustomizationsFromTheme()
        {
            List<UiElementCustomization> customizations = config?.Gaming?.ElementCustomizations;
            if (customizations == null || customizations.Count == 0)
                return;

            foreach (UiElementCustomization customization in customizations)
            {
                if (customization == null || string.IsNullOrWhiteSpace(customization.ElementKey))
                    continue;
                FrameworkElement element = GetRuntimeElementByKey(customization.ElementKey);
                if (element == null)
                    continue;

                if (element is System.Windows.Controls.Button button)
                {
                    if (!string.IsNullOrWhiteSpace(customization.DisplayText))
                        button.Content = customization.DisplayText;
                    if (!string.IsNullOrWhiteSpace(customization.Foreground))
                        button.Foreground = ParseBrushOrDefault(customization.Foreground, button.Foreground);
                    ApplyTypographyCustomization(button, customization);
                    ApplyButtonVisualAssets(button, customization);
                    continue;
                }

                if (element is TextBlock textBlock)
                {
                    if (!string.IsNullOrWhiteSpace(customization.DisplayText))
                        textBlock.Text = customization.DisplayText;
                    if (!string.IsNullOrWhiteSpace(customization.Foreground))
                        textBlock.Foreground = ParseBrushOrDefault(customization.Foreground, textBlock.Foreground);
                    ApplyTypographyCustomization(textBlock, customization);
                    continue;
                }

                if (element is System.Windows.Controls.TextBox textBox)
                {
                    bool isInstallPathText = string.Equals(customization.ElementKey, "InstallPathText", StringComparison.OrdinalIgnoreCase);
                    if (!string.IsNullOrWhiteSpace(customization.DisplayText) && !isInstallPathText)
                        textBox.Text = customization.DisplayText;
                    if (!string.IsNullOrWhiteSpace(customization.Foreground))
                        textBox.Foreground = ParseBrushOrDefault(customization.Foreground, textBox.Foreground);
                    if (!string.IsNullOrWhiteSpace(customization.ButtonBackground))
                        textBox.Background = ParseBrushOrDefault(customization.ButtonBackground, textBox.Background);
                    if (!string.IsNullOrWhiteSpace(customization.ButtonBorder))
                        textBox.BorderBrush = ParseBrushOrDefault(customization.ButtonBorder, textBox.BorderBrush);
                    ApplyTypographyCustomization(textBox, customization);
                    continue;
                }

                if (element is System.Windows.Controls.ComboBox comboBox)
                {
                    if (!string.IsNullOrWhiteSpace(customization.Foreground))
                        comboBox.Foreground = ParseBrushOrDefault(customization.Foreground, comboBox.Foreground);
                    if (!string.IsNullOrWhiteSpace(customization.ButtonBackground))
                        comboBox.Background = ParseBrushOrDefault(customization.ButtonBackground, comboBox.Background);
                    if (!string.IsNullOrWhiteSpace(customization.ButtonBorder))
                        comboBox.BorderBrush = ParseBrushOrDefault(customization.ButtonBorder, comboBox.BorderBrush);
                    ApplyTypographyCustomization(comboBox, customization);
                    continue;
                }

                if (element is ProgressBar runtimeProgressBar)
                {
                    if (!string.IsNullOrWhiteSpace(customization.ButtonBackground))
                        runtimeProgressBar.Background = ParseBrushOrDefault(customization.ButtonBackground, runtimeProgressBar.Background);
                    if (!string.IsNullOrWhiteSpace(customization.ButtonBorder))
                        runtimeProgressBar.BorderBrush = ParseBrushOrDefault(customization.ButtonBorder, runtimeProgressBar.BorderBrush);
                    if (!string.IsNullOrWhiteSpace(customization.Foreground))
                        runtimeProgressBar.Foreground = ParseBrushOrDefault(customization.Foreground, runtimeProgressBar.Foreground);
                    continue;
                }

                if (element is Image imageElement)
                {
                    if (!string.IsNullOrWhiteSpace(customization.ButtonEffect) &&
                        (string.Equals(customization.ButtonEffect, "SoftGlow", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(customization.ButtonEffect, "Neon", StringComparison.OrdinalIgnoreCase)))
                    {
                        Color glow = (ParseBrushOrDefault(customization.ButtonEffectAccent, Brushes.Cyan) as SolidColorBrush)?.Color ?? Color.FromRgb(0, 229, 255);
                        imageElement.Effect = new DropShadowEffect
                        {
                            Color = glow,
                            ShadowDepth = 0,
                            BlurRadius = string.Equals(customization.ButtonEffect, "Neon", StringComparison.OrdinalIgnoreCase) ? 28 : 14,
                            Opacity = string.Equals(customization.ButtonEffect, "Neon", StringComparison.OrdinalIgnoreCase) ? 0.85 : 0.55
                        };
                    }
                }
            }
        }

        private void ApplyButtonVisualAssets(System.Windows.Controls.Button button, UiElementCustomization customization)
        {
            Brush normal = ResolveButtonVisualBrush(customization.NormalVisualPath) ?? button.Background;
            if (customization.BackgroundOpacity.HasValue)
                normal = ApplyOpacityToBrush(normal, customization.BackgroundOpacity.Value);
            Brush borderBrush = button.BorderBrush;
            if (customization.BorderOpacity.HasValue)
                borderBrush = ApplyOpacityToBrush(borderBrush, customization.BorderOpacity.Value);
            button.BorderBrush = borderBrush;
            if (customization.CornerRadius.HasValue)
                ApplyButtonCornerTemplate(button, customization.CornerRadius.Value);
            Brush hover = ResolveButtonVisualBrush(customization.HoverVisualPath) ?? BuildLighterBrush(normal, 1.1);
            Brush click = ResolveButtonVisualBrush(customization.ClickVisualPath) ?? BuildLighterBrush(normal, 0.85);
            RegisterThemedButtonState(button, normal, hover, click);

            if (!string.IsNullOrWhiteSpace(customization.ButtonBackground))
                button.Background = ParseBrushOrDefault(customization.ButtonBackground, button.Background);
            if (!string.IsNullOrWhiteSpace(customization.ButtonBorder))
                button.BorderBrush = ParseBrushOrDefault(customization.ButtonBorder, button.BorderBrush);
            ApplyButtonThemeEffect(button, customization);
        }

        private void ApplyButtonThemeEffect(System.Windows.Controls.Button button, UiElementCustomization customization)
        {
            if (button == null || customization == null)
                return;
            string effectTag = customization.ButtonEffect ?? "None";
            Color accent = (ParseBrushOrDefault(customization.ButtonEffectAccent, Brushes.Cyan) as SolidColorBrush)?.Color ?? Color.FromRgb(103, 212, 255);
            button.Effect = null;

            if (string.Equals(effectTag, "SoftGlow", StringComparison.OrdinalIgnoreCase))
            {
                button.Effect = new DropShadowEffect
                {
                    Color = accent,
                    BlurRadius = 14,
                    ShadowDepth = 0,
                    Opacity = 0.65
                };
            }
            else if (string.Equals(effectTag, "Neon", StringComparison.OrdinalIgnoreCase))
            {
                button.Effect = new DropShadowEffect
                {
                    Color = accent,
                    BlurRadius = 24,
                    ShadowDepth = 0,
                    Opacity = 0.9
                };
            }
            else if (string.Equals(effectTag, "Gradient", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(effectTag, "Glass", StringComparison.OrdinalIgnoreCase))
            {
                if (button.Background is SolidColorBrush solidBackground)
                {
                    Color top = string.Equals(effectTag, "Glass", StringComparison.OrdinalIgnoreCase)
                        ? BlendColor(solidBackground.Color, Colors.White, 0.45)
                        : BlendColor(solidBackground.Color, accent, 0.6);
                    Color bottom = BlendColor(solidBackground.Color, Colors.Black, 0.25);
                    button.Background = new LinearGradientBrush(top, bottom, 90);
                }
            }
        }

        private Color BlendColor(Color baseColor, Color targetColor, double amount)
        {
            double t = Math.Max(0, Math.Min(1, amount));
            return Color.FromArgb(
                baseColor.A,
                (byte)Math.Round(baseColor.R + ((targetColor.R - baseColor.R) * t)),
                (byte)Math.Round(baseColor.G + ((targetColor.G - baseColor.G) * t)),
                (byte)Math.Round(baseColor.B + ((targetColor.B - baseColor.B) * t)));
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
            return clone ?? new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * clampedOpacity), 255, 255, 255));
        }

        private void ApplyButtonCornerTemplate(System.Windows.Controls.Button button, double cornerRadiusValue)
        {
            double cornerRadius = Math.Max(0, cornerRadiusValue);
            if (cornerRadius >= 999)
                cornerRadius = Math.Max(8, button.ActualHeight > 0 ? button.ActualHeight / 2.0 : button.Height / 2.0);
            FrameworkElementFactory borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(System.Windows.Controls.Control.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(System.Windows.Controls.Control.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(System.Windows.Controls.Control.BorderThicknessProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
            borderFactory.SetValue(Border.SnapsToDevicePixelsProperty, true);
            FrameworkElementFactory contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
            contentPresenter.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(System.Windows.Controls.ContentControl.ContentProperty));
            contentPresenter.SetValue(ContentPresenter.ContentTemplateProperty, new TemplateBindingExtension(System.Windows.Controls.ContentControl.ContentTemplateProperty));
            contentPresenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, new TemplateBindingExtension(System.Windows.Controls.Control.HorizontalContentAlignmentProperty));
            contentPresenter.SetValue(ContentPresenter.VerticalAlignmentProperty, new TemplateBindingExtension(System.Windows.Controls.Control.VerticalContentAlignmentProperty));
            contentPresenter.SetValue(ContentPresenter.MarginProperty, new TemplateBindingExtension(System.Windows.Controls.Control.PaddingProperty));
            borderFactory.AppendChild(contentPresenter);
            System.Windows.Controls.ControlTemplate template = new System.Windows.Controls.ControlTemplate(typeof(System.Windows.Controls.Button))
            {
                VisualTree = borderFactory
            };
            button.Template = template;
        }

        private void ApplyThemeOpacity(double opacity)
        {
            double clampedOpacity = Math.Max(0.35, Math.Min(1, opacity));
            layoutCanvas.Opacity = clampedOpacity;
            completionPanel.Opacity = clampedOpacity;
            preflightPanel.Opacity = clampedOpacity;
            eulaPanel.Opacity = clampedOpacity;
        }

        private Brush ResolveButtonVisualBrush(string configuredPath)
        {
            string resolvedPath = ResolveConfiguredPath(configuredPath);
            if (string.IsNullOrWhiteSpace(resolvedPath) || !File.Exists(resolvedPath))
                return null;
            try
            {
                return new ImageBrush(LoadBitmapFromPath(resolvedPath))
                {
                    Stretch = Stretch.Fill
                };
            }
            catch
            {
                return null;
            }
        }

        private void ApplyTypographyCustomization(FrameworkElement element, UiElementCustomization customization)
        {
            if (element == null || customization == null)
                return;
            if (element is System.Windows.Controls.Control control)
            {
                if (!string.IsNullOrWhiteSpace(customization.FontFamily))
                    control.FontFamily = new FontFamily(customization.FontFamily);
                if (customization.FontSize.HasValue && customization.FontSize.Value > 0)
                    control.FontSize = customization.FontSize.Value;
                return;
            }

            if (element is TextBlock textBlock)
            {
                if (!string.IsNullOrWhiteSpace(customization.FontFamily))
                    textBlock.FontFamily = new FontFamily(customization.FontFamily);
                if (customization.FontSize.HasValue && customization.FontSize.Value > 0)
                    textBlock.FontSize = customization.FontSize.Value;
            }
        }

        private FrameworkElement GetRuntimeElementByKey(string key)
        {
            if (string.Equals(key, "BackgroundImage", StringComparison.OrdinalIgnoreCase))
                return backgroundImage;
            if (string.Equals(key, "InstallPathText", StringComparison.OrdinalIgnoreCase))
                return installPathText;
            if (string.Equals(key, "ComponentModeCombo", StringComparison.OrdinalIgnoreCase))
                return componentModeCombo;
            if (string.Equals(key, "BrowseButton", StringComparison.OrdinalIgnoreCase))
                return browseButton;
            if (string.Equals(key, "StartButton", StringComparison.OrdinalIgnoreCase))
                return startButton;
            if (string.Equals(key, "CancelButton", StringComparison.OrdinalIgnoreCase))
                return cancelButton;
            if (string.Equals(key, "ProgressBar", StringComparison.OrdinalIgnoreCase))
                return progressBar;
            if (string.Equals(key, "ProgressPercentText", StringComparison.OrdinalIgnoreCase))
                return progressPercentageText;
            if (string.Equals(key, "CurrentFileText", StringComparison.OrdinalIgnoreCase))
                return currentFileName;
            return null;
        }

        private Brush ParseBrushOrDefault(string colorText, Brush fallback)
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

        private Brush BuildLighterBrush(Brush source, double factor)
        {
            if (source is not SolidColorBrush solid)
                return source;
            byte r = (byte)Math.Max(0, Math.Min(255, solid.Color.R * factor));
            byte g = (byte)Math.Max(0, Math.Min(255, solid.Color.G * factor));
            byte b = (byte)Math.Max(0, Math.Min(255, solid.Color.B * factor));
            return new SolidColorBrush(Color.FromArgb(solid.Color.A, r, g, b));
        }

        private void RegisterThemedButtonState(System.Windows.Controls.Button button, Brush normal, Brush hover, Brush pressed)
        {
            if (button == null)
                return;
            themedButtonVisualStates[button] = new ThemeButtonVisualState
            {
                NormalBackground = normal,
                HoverBackground = hover,
                PressedBackground = pressed
            };
            button.Background = normal;
            button.MouseEnter -= ThemedButton_MouseEnter;
            button.MouseLeave -= ThemedButton_MouseLeave;
            button.PreviewMouseLeftButtonDown -= ThemedButton_PreviewMouseLeftButtonDown;
            button.PreviewMouseLeftButtonUp -= ThemedButton_PreviewMouseLeftButtonUp;
            button.MouseEnter += ThemedButton_MouseEnter;
            button.MouseLeave += ThemedButton_MouseLeave;
            button.PreviewMouseLeftButtonDown += ThemedButton_PreviewMouseLeftButtonDown;
            button.PreviewMouseLeftButtonUp += ThemedButton_PreviewMouseLeftButtonUp;
        }

        private void ThemedButton_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (sender is not System.Windows.Controls.Button button)
                return;
            if (!themedButtonVisualStates.TryGetValue(button, out ThemeButtonVisualState state))
                return;
            button.Background = state.HoverBackground ?? state.NormalBackground;
        }

        private void ThemedButton_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (sender is not System.Windows.Controls.Button button)
                return;
            if (!themedButtonVisualStates.TryGetValue(button, out ThemeButtonVisualState state))
                return;
            button.Background = state.NormalBackground;
        }

        private void ThemedButton_PreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is not System.Windows.Controls.Button button)
                return;
            if (!themedButtonVisualStates.TryGetValue(button, out ThemeButtonVisualState state))
                return;
            button.Background = state.PressedBackground ?? state.HoverBackground ?? state.NormalBackground;
        }

        private void ThemedButton_PreviewMouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is not System.Windows.Controls.Button button)
                return;
            if (!themedButtonVisualStates.TryGetValue(button, out ThemeButtonVisualState state))
                return;
            button.Background = button.IsMouseOver ? (state.HoverBackground ?? state.NormalBackground) : state.NormalBackground;
        }

        private void MainWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.KeyboardDevice.Modifiers == System.Windows.Input.ModifierKeys.Control && e.Key == System.Windows.Input.Key.Z)
            {
                UndoLastButtonTextChange();
                e.Handled = true;
            }
        }

        private void UndoLastButtonTextChange()
        {
            if (!buttonTextUndoStack.Any())
                return;

            var action = buttonTextUndoStack.Pop();
            if (FindName(action.ButtonName) is System.Windows.Controls.Button button)
            {
                button.Content = action.OldText;
                if (config.Ui?.ButtonTextOverrides == null)
                    config.Ui.ButtonTextOverrides = new Dictionary<string, string>();

                config.Ui.ButtonTextOverrides[action.ButtonName] = action.OldText;
                SaveInstallerConfiguration();

                // Reflect in editor controls when open
                if (buttonListBox?.SelectedItem is ButtonEditorItem selected && selected.ButtonName == action.ButtonName)
                {
                    buttonTextEdit.Text = action.OldText;
                }
                PopulateButtonEditorList();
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

        private void PopulateButtonEditorList()
        {
            if (buttonListBox == null)
                return;

            buttonListBox.Items.Clear();
            foreach (var button in FindVisualChildren<System.Windows.Controls.Button>(windowRootGrid))
            {
                if (button.Name is null || string.IsNullOrWhiteSpace(button.Name))
                    continue;
                if (button.Name.StartsWith("buttonEditor", StringComparison.OrdinalIgnoreCase) ||
                    button.Name.StartsWith("openButtonEditorPanel", StringComparison.OrdinalIgnoreCase))
                    continue;

                var item = new ButtonEditorItem
                {
                    ButtonName = button.Name,
                    Button = button
                };
                buttonListBox.Items.Add(item);
            }
        }

        private void SaveInstallerConfiguration()
        {
            try
            {
                config.Save(AppContext.BaseDirectory);
            }
            catch
            {
                // Ignore, persistence is best-effort.
            }
        }

        private void OpenButtonEditorPanel_Click(object sender, RoutedEventArgs e)
        {
            if (buttonEditorPanel == null)
                return;

            buttonEditorPanel.Visibility = buttonEditorPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

            if (buttonEditorPanel.Visibility == Visibility.Visible)
                PopulateButtonEditorList();
        }

        private void ApplySelectedButtonText()
        {
            if (buttonListBox?.SelectedItem is not ButtonEditorItem selectedItem || selectedItem.Button == null)
                return;

            string newText = buttonTextEdit.Text.Trim();
            if (string.IsNullOrEmpty(newText))
                return;

            string oldText = selectedItem.Button.Content?.ToString() ?? string.Empty;
            if (oldText != newText)
            {
                buttonTextUndoStack.Push(new ButtonTextUndoAction(selectedItem.ButtonName, oldText, newText));
            }

            selectedItem.Button.Content = newText;
            if (config.Ui?.ButtonTextOverrides == null)
                config.Ui.ButtonTextOverrides = new Dictionary<string, string>();

            config.Ui.ButtonTextOverrides[selectedItem.ButtonName] = newText;
            SaveInstallerConfiguration();
            PopulateButtonEditorList();
        }

        private void ButtonListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (buttonListBox?.SelectedItem is not ButtonEditorItem selectedItem)
                return;
            buttonTextEdit.Text = selectedItem.Button?.Content?.ToString() ?? string.Empty;
        }

        private void ButtonListBox_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            ApplySelectedButtonText();
        }

        private void ButtonTextSaveButton_Click(object sender, RoutedEventArgs e)
        {
            ApplySelectedButtonText();
        }

        private void SaveButtonTextProfile_Click(object sender, RoutedEventArgs e)
        {
            ApplySelectedButtonText();
            SaveInstallerConfiguration();
            System.Windows.MessageBox.Show("Buton yazılandırma profili kaydedildi.", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void EnableDiscordPresenceCheck_Changed(object sender, RoutedEventArgs e)
        {
            bool enabled = enableDiscordPresenceCheck.IsChecked == true;
            discordPresenceCheck.IsEnabled = enabled;

            if (!enabled)
                discordPresenceCheck.IsChecked = false;

            if (config.Ui != null)
                SaveInstallerConfiguration();
        }

        private void DiscordPresenceCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (config.Ui != null)
                SaveInstallerConfiguration();
        }

        private void StartInstall_Click(object sender, RoutedEventArgs e)
        {
            if (config.Gaming?.DiscordPresence != null)
            {
                config.Gaming.DiscordPresence.Enabled = enableDiscordPresenceCheck.IsChecked == true && discordPresenceCheck.IsChecked == true;
            }

            ContinueInstallPipeline();
        }

        private void ContinueInstallPipeline()
        {
            try
            {
                startButton.IsEnabled = false;
                ResetProgressUi();
                if (!isPreviewMode && config.Ui?.RequireEulaAcceptance == true && !eulaApproved)
                {
                    ShowEulaPanel();
                    return;
                }

                installPath = installPathText.Text.Trim();
                if (string.IsNullOrWhiteSpace(installPath))
                    throw new InvalidOperationException(L("Kurulum yolu boş olamaz.", "Installation path cannot be empty.", "Le chemin d'installation ne peut pas être vide.", "Der Installationspfad darf nicht leer sein."));
                if (!Directory.Exists(installPath))
                    Directory.CreateDirectory(installPath);

                if (config.WarnWhenExecutableMissing)
                {
                    string gameExePath = Path.Combine(installPath, config.GameExecutableName);
                    if (!File.Exists(gameExePath))
                    {
                        System.Windows.MessageBox.Show(
                            L($"Seçilen klasörde {config.GameExecutableName} bulunamadı. Kurulum yine de devam edecek.", $"Could not find {config.GameExecutableName} in the selected folder. Installation will continue.", $"Impossible de trouver {config.GameExecutableName} dans le dossier sélectionné. L'installation va continuer.", $"{config.GameExecutableName} wurde im ausgewählten Ordner nicht gefunden. Die Installation wird fortgesetzt."),
                            L("Uyarı", "Warning", "Avertissement", "Warnung"),
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                    }
                }

                string documentsTargetPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                List<InstallOperation> operations = new List<InstallOperation>();
                string selectedComponentMode = GetSelectedComponentMode();
                operations.AddRange(GetOperationsForLocation(config.GameSourceDirectory, config.GamePayloadZipPath, installPath));
                if (!string.Equals(selectedComponentMode, "Minimum", StringComparison.OrdinalIgnoreCase))
                    operations.AddRange(GetOperationsForLocation(config.DocumentsSourceDirectory, config.DocumentsPayloadZipPath, documentsTargetPath));
                operations.AddRange(BuildCloudOperations(installPath, documentsTargetPath));

                if (operations.Count == 0)
                    throw new InvalidOperationException(L("Kurulum paketi içinde kopyalanacak dosya bulunamadı.", "No files were found to copy in the installation package.", "Aucun fichier à copier n'a été trouvé dans le paquet d'installation.", "Im Installationspaket wurden keine zu kopierenden Dateien gefunden."));

                if (!isPreviewMode && !preflightApproved && !RunPreflightChecks(operations))
                    return;

                installStartTime = DateTime.Now;
                installedTargetPaths.Clear();
                miniGamePseudoScore = 0;
                UpdateDiscordInstallPresence(0, "Start");
                RunScriptHooks("BeforeInstall");
                ExecuteOperations(operations, installPath);
                ApplySystemIntegration();
                RunScriptHooks("AfterInstall");
                UpdateDiscordInstallPresence(100, "Completed");

                progressBar.Visibility = Visibility.Collapsed;
                progressPercentageText.Visibility = Visibility.Collapsed;
                currentFileName.Visibility = Visibility.Collapsed;
                remainingTimeText.Visibility = Visibility.Collapsed;
                completeMessage.Visibility = Visibility.Visible;
                completionPanel.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                UpdateDiscordInstallPresence((int)Math.Round(progressBar.Value), "Failed");
                AppendCrashLog(ex);
                ShowThemedError(L("Kurulum hatası: ", "Installation error: ", "Erreur d'installation : ", "Installationsfehler: ") + ex.Message);
            }
            finally
            {
                startButton.IsEnabled = true;
            }
        }

        private void ExecuteOperations(List<InstallOperation> operations, string defaultDirectory)
        {
            progressBar.Visibility = Visibility.Visible;
            progressBar.Minimum = 0;
            progressBar.Maximum = operations.Count;
            progressBar.Value = 0;
            progressPercentageText.Visibility = Visibility.Visible;
            currentFileName.Visibility = Visibility.Visible;
            remainingTimeText.Visibility = Visibility.Visible;

            Dictionary<string, ZipArchive> openArchives = new Dictionary<string, ZipArchive>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, FileStream> openStreams = new Dictionary<string, FileStream>(StringComparer.OrdinalIgnoreCase);

            try
            {
                for (int index = 0; index < operations.Count; index++)
                {
                    InstallOperation operation = operations[index];
                    if (operation.IsArchiveExtraction)
                    {
                        ExtractArchivePayload(operation.SourceArchivePath, defaultDirectory);
                        int completedExtraction = index + 1;
                        progressBar.Value = completedExtraction;
                        progressPercentageText.Text = $"{(double)completedExtraction / operations.Count * 100:0}%";
                        currentFileName.Text = operation.DisplayName;
                        DoEvents();
                        continue;
                    }
                    string targetDirectory = Path.GetDirectoryName(operation.TargetPath) ?? defaultDirectory;
                    Directory.CreateDirectory(targetDirectory);
                    if (!ShouldProcessTargetFile(operation.TargetPath))
                        continue;

                    if (!string.IsNullOrWhiteSpace(operation.SourceFilePath))
                    {
                        File.Copy(operation.SourceFilePath, operation.TargetPath, true);
                    }
                    else if (!string.IsNullOrWhiteSpace(operation.SourceCloudUrl))
                    {
                        DownloadCloudPayload(operation.SourceCloudUrl, operation.TargetPath, operation.CloudSha256);
                    }
                    else if (!string.IsNullOrWhiteSpace(operation.SourceArchivePath))
                    {
                        ZipArchive archive = GetArchive(operation.SourceArchivePath, openArchives, openStreams);
                        ZipArchiveEntry entry = archive.GetEntry(operation.ArchiveEntryPath);
                        if (entry == null)
                            throw new FileNotFoundException(L("Arşiv girdisi bulunamadı: ", "Archive entry not found: ", "Entrée d'archive introuvable : ", "Archiv-Eintrag nicht gefunden: ") + operation.ArchiveEntryPath);
                        entry.ExtractToFile(operation.TargetPath, true);
                    }
                    installedTargetPaths.Add(operation.TargetPath);

                    int completed = index + 1;
                    progressBar.Value = completed;
                    double percent = (double)completed / operations.Count * 100;
                    progressPercentageText.Text = $"{percent:0}%";
                    currentFileName.Text = operation.DisplayName;
                    TimeSpan elapsed = DateTime.Now - installStartTime;
                    double secondsPerItem = completed > 0 ? elapsed.TotalSeconds / completed : 0;
                    int remainingItems = Math.Max(0, operations.Count - completed);
                    TimeSpan remaining = TimeSpan.FromSeconds(secondsPerItem * remainingItems);
                    remainingTimeText.Text = L($"Kalan süre tahmini: {remaining:mm\\:ss}", $"Estimated remaining time: {remaining:mm\\:ss}", $"Temps restant estimé : {remaining:mm\\:ss}", $"Geschätzte verbleibende Zeit: {remaining:mm\\:ss}");
                    int progressPercent = (int)Math.Round(percent);
                    UpdateDiscordInstallPresence(progressPercent, "Installing");
                    UpdateMiniGameOverlay(progressPercent);
                    DoEvents();
                }
            }
            finally
            {
                foreach (ZipArchive archive in openArchives.Values)
                    archive.Dispose();
                foreach (FileStream stream in openStreams.Values)
                    stream.Dispose();
            }
        }

        private ZipArchive GetArchive(string archivePath, Dictionary<string, ZipArchive> openArchives, Dictionary<string, FileStream> openStreams)
        {
            if (openArchives.TryGetValue(archivePath, out ZipArchive archive))
                return archive;

            FileStream stream = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            archive = new ZipArchive(stream, ZipArchiveMode.Read);
            openStreams[archivePath] = stream;
            openArchives[archivePath] = archive;
            return archive;
        }

        private void UpdateMiniGameOverlay(int progressPercent)
        {
            MiniGameConfiguration mini = config.Gaming?.MiniGame ?? new MiniGameConfiguration();
            if (!mini.Enabled)
                return;
            int start = Math.Max(0, mini.StartPercent);
            int end = Math.Max(start, mini.EndPercent);
            if (progressPercent < start || progressPercent > end)
                return;
            miniGamePseudoScore += 3;
            string gameName = string.IsNullOrWhiteSpace(mini.GameType) ? "Flappy" : mini.GameType;
            currentFileName.Text = currentFileName.Text + "  |  " + gameName + " Score: " + miniGamePseudoScore;
        }

        private void UpdateDiscordInstallPresence(int progressPercent, string stage)
        {
            DiscordPresenceConfiguration discord = config.Gaming?.DiscordPresence ?? new DiscordPresenceConfiguration();
            if (!discord.Enabled || enableDiscordPresenceCheck?.IsChecked != true || discordPresenceCheck?.IsChecked != true)
                return;
            try
            {
                discordService.UpdateStatus(config.PackageName ?? "Setup", discord.StatusTemplate, progressPercent, stage ?? "Installing");
            }
            catch
            {
            }
        }

        private void ShowThemedError(string message)
        {
            string accent = activeThemePalette?.ErrorAccent ?? "#FFFF6A00";
            Window popup = new Window
            {
                Width = 560,
                Height = 270,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize
            };
            Border container = new Border
            {
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EE101010")),
                BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(accent)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14)
            };
            StackPanel panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = L("Kritik Hata", "Critical Error", "Erreur critique", "Kritischer Fehler"),
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            });
            panel.Children.Add(new TextBlock
            {
                Text = message,
                Margin = new Thickness(0, 10, 0, 14),
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brushes.White
            });
            System.Windows.Controls.Button ok = new System.Windows.Controls.Button
            {
                Content = L("Kapat", "Close", "Fermer", "Schließen"),
                Width = 120,
                Height = 34,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right
            };
            ok.Click += (_, _) => popup.Close();
            panel.Children.Add(ok);
            container.Child = panel;
            popup.Content = container;
            popup.ShowDialog();
        }

        private void AppendCrashLog(Exception ex)
        {
            try
            {
                string basePath = string.IsNullOrWhiteSpace(installPath) ? AppContext.BaseDirectory : installPath;
                Directory.CreateDirectory(basePath);
                string logPath = Path.Combine(basePath, "crash-log.txt");
                string content = DateTime.Now.ToString("O") + Environment.NewLine
                    + (ex?.ToString() ?? "Unknown error")
                    + Environment.NewLine + "------------------------------" + Environment.NewLine;
                File.AppendAllText(logPath, content);
            }
            catch
            {
            }
        }

        private IEnumerable<InstallOperation> GetOperationsForLocation(string sourceDirectory, string payloadZipPath, string targetRoot)
        {
            string normalizedTargetRoot = Path.GetFullPath(targetRoot);
            string resolvedSourceDirectory = ResolveConfiguredPath(sourceDirectory);
            if (!string.IsNullOrWhiteSpace(resolvedSourceDirectory) && Directory.Exists(resolvedSourceDirectory))
                return BuildDirectoryOperations(resolvedSourceDirectory, normalizedTargetRoot);

            string resolvedZipPath = ResolveConfiguredPath(payloadZipPath);
            if (!string.IsNullOrWhiteSpace(resolvedZipPath) && File.Exists(resolvedZipPath))
            {
                if (string.Equals(Path.GetExtension(resolvedZipPath), ".7z", StringComparison.OrdinalIgnoreCase))
                {
                    return new List<InstallOperation>
                    {
                        new InstallOperation
                        {
                            SourceArchivePath = resolvedZipPath,
                            TargetPath = normalizedTargetRoot,
                            DisplayName = Path.GetFileName(resolvedZipPath),
                            IsArchiveExtraction = true
                        }
                    };
                }
                return BuildZipOperations(resolvedZipPath, normalizedTargetRoot);
            }

            return Enumerable.Empty<InstallOperation>();
        }

        private IEnumerable<InstallOperation> BuildCloudOperations(string installRoot, string documentsRoot)
        {
            CloudIntegrationConfiguration cloud = config.Cloud ?? new CloudIntegrationConfiguration();
            if (!cloud.Enabled || cloud.Files == null || cloud.Files.Count == 0)
                return Enumerable.Empty<InstallOperation>();
            List<InstallOperation> operations = new List<InstallOperation>();
            foreach (CloudPayloadEntry entry in cloud.Files)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.RelativePath) || string.IsNullOrWhiteSpace(entry.DownloadUrl))
                    continue;
                string root = string.Equals(entry.TargetRoot, "Documents", StringComparison.OrdinalIgnoreCase) ? documentsRoot : installRoot;
                string targetPath = Path.Combine(root, entry.RelativePath.Replace('/', Path.DirectorySeparatorChar));
                operations.Add(new InstallOperation
                {
                    SourceCloudUrl = entry.DownloadUrl,
                    CloudSha256 = entry.Sha256 ?? string.Empty,
                    TargetPath = targetPath,
                    DisplayName = Path.GetFileName(targetPath)
                });
            }
            return operations;
        }

        private void DownloadCloudPayload(string downloadUrl, string targetPath, string expectedSha256)
        {
            using HttpClient client = new HttpClient();
            byte[] payload = client.GetByteArrayAsync(downloadUrl).GetAwaiter().GetResult();
            if (!string.IsNullOrWhiteSpace(expectedSha256))
            {
                string hash = Convert.ToHexString(SHA256.HashData(payload));
                if (!string.Equals(hash, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Bulut dosyası hash doğrulaması başarısız: " + targetPath);
            }
            string directory = Path.GetDirectoryName(targetPath) ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);
            File.WriteAllBytes(targetPath, payload);
        }

        private void RunScriptHooks(string stage)
        {
            ScriptingConfiguration scripting = config.Scripting ?? new ScriptingConfiguration();
            if (scripting.Hooks == null || scripting.Hooks.Count == 0)
                return;
            foreach (SetupScriptHook hook in scripting.Hooks)
            {
                if (hook == null || !string.Equals(hook.Stage, stage, StringComparison.OrdinalIgnoreCase))
                    continue;
                ExecuteScriptHook(scripting, hook);
            }
        }

        private void ExecuteScriptHook(ScriptingConfiguration scripting, SetupScriptHook hook)
        {
            string engine = scripting.Engine ?? "CSharp";
            string runtimePath = ResolveConfiguredPath(scripting.RuntimePath);
            if (string.IsNullOrWhiteSpace(runtimePath))
                runtimePath = string.Equals(engine, "Python", StringComparison.OrdinalIgnoreCase) ? "python" : "dotnet";
            string scriptPath = ResolveConfiguredPath(hook.ScriptPath);
            if (string.IsNullOrWhiteSpace(scriptPath))
            {
                string extension = string.Equals(engine, "Python", StringComparison.OrdinalIgnoreCase) ? ".py" : ".csx";
                scriptPath = Path.Combine(Path.GetTempPath(), "AO_Hook_" + Guid.NewGuid().ToString("N") + extension);
                File.WriteAllText(scriptPath, hook.InlineCode ?? string.Empty);
            }
            if (!File.Exists(scriptPath))
                throw new FileNotFoundException("Script dosyası bulunamadı: " + scriptPath);

            string arguments = string.Empty;
            if (string.Equals(engine, "Python", StringComparison.OrdinalIgnoreCase))
            {
                arguments = $"\"{scriptPath}\" {hook.Arguments}";
            }
            else
            {
                arguments = $"script \"{scriptPath}\" {hook.Arguments}";
            }
            using Process process = Process.Start(new ProcessStartInfo(runtimePath, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
            process?.WaitForExit();
            if (process != null && process.ExitCode != 0)
                throw new InvalidOperationException("Script çalıştırma başarısız: " + scriptPath);
        }

        private List<InstallOperation> BuildDirectoryOperations(string sourceRoot, string targetRoot)
        {
            string normalizedSource = Path.GetFullPath(sourceRoot);
            string normalizedTarget = Path.GetFullPath(targetRoot);
            string normalizedTargetPrefix = normalizedTarget.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

            return Directory.GetFiles(normalizedSource, "*", SearchOption.AllDirectories)
                .Select(sourcePath =>
                {
                    string relativePath = Path.GetRelativePath(normalizedSource, sourcePath);
                    string targetPath = Path.GetFullPath(Path.Combine(normalizedTarget, relativePath));
                    if (!targetPath.StartsWith(normalizedTargetPrefix, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(L("Geçersiz hedef yol: ", "Invalid target path: ", "Chemin de destination invalide : ", "Ungültiger Zielpfad: ") + relativePath);
                    return new InstallOperation
                    {
                        SourceFilePath = sourcePath,
                        TargetPath = targetPath,
                        DisplayName = relativePath
                    };
                })
                .ToList();
        }

        private List<InstallOperation> BuildZipOperations(string zipPath, string targetRoot)
        {
            string normalizedTarget = Path.GetFullPath(targetRoot);
            string normalizedTargetPrefix = normalizedTarget.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            List<InstallOperation> operations = new List<InstallOperation>();

            using (FileStream zipStream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (ZipArchive archive = new ZipArchive(zipStream, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries.Where(item => !string.IsNullOrEmpty(item.Name)))
                {
                    string targetPath = Path.GetFullPath(Path.Combine(normalizedTarget, entry.FullName));
                    if (!targetPath.StartsWith(normalizedTargetPrefix, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(L("Geçersiz arşiv yolu: ", "Invalid archive path: ", "Chemin d'archive invalide : ", "Ungültiger Archivpfad: ") + entry.FullName);
                    operations.Add(new InstallOperation
                    {
                        SourceArchivePath = zipPath,
                        ArchiveEntryPath = entry.FullName,
                        TargetPath = targetPath,
                        DisplayName = entry.FullName
                    });
                }
            }

            return operations;
        }

        private string ResolveConfiguredPath(string configuredPath)
        {
            if (string.IsNullOrWhiteSpace(configuredPath))
                return string.Empty;
            string expanded = Environment.ExpandEnvironmentVariables(configuredPath.Trim());
            if (Path.IsPathRooted(expanded))
                return expanded;
            return Path.GetFullPath(Path.Combine(runtimeBaseDirectory, expanded));
        }

        private string GetSelectedComponentMode()
        {
            if (componentModeCombo.SelectedItem is ComboBoxItem selectedItem)
                return Convert.ToString(selectedItem.Tag) ?? "Full";
            return "Full";
        }

        private bool ShouldProcessTargetFile(string targetPath)
        {
            if (!File.Exists(targetPath))
                return true;
            string policy = config.InstallBehavior?.FileConflictPolicy ?? "Overwrite";
            if (string.Equals(policy, "Skip", StringComparison.OrdinalIgnoreCase))
                return false;
            if (string.Equals(policy, "Ask", StringComparison.OrdinalIgnoreCase))
            {
                MessageBoxResult result = System.Windows.MessageBox.Show(
                    L($"Dosya zaten var:\n{targetPath}\n\nÜzerine yazılsın mı?", $"File already exists:\n{targetPath}\n\nDo you want to overwrite it?", $"Le fichier existe déjà :\n{targetPath}\n\nVoulez-vous l'écraser ?", $"Datei existiert bereits:\n{targetPath}\n\nMöchten Sie sie überschreiben?"),
                    L("Dosya Çakışması", "File Conflict", "Conflit de fichier", "Dateikonflikt"),
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);
                if (result == MessageBoxResult.Cancel)
                    throw new OperationCanceledException(L("Kullanıcı kurulum işlemini iptal etti.", "The user canceled the installation.", "L'utilisateur a annulé l'installation.", "Der Benutzer hat die Installation abgebrochen."));
                return result == MessageBoxResult.Yes;
            }
            return true;
        }

        private void ExtractArchivePayload(string archivePath, string targetDirectory)
        {
            string compressorPath = ResolveConfiguredPath(config.Product?.ExternalCompressorPath);
            if (string.IsNullOrWhiteSpace(compressorPath) || !File.Exists(compressorPath))
                throw new FileNotFoundException(L("7z arşivi için external compressor bulunamadı.", "External compressor for 7z archive was not found.", "Le compresseur externe pour l'archive 7z est introuvable.", "Externer Kompressor für das 7z-Archiv wurde nicht gefunden."));
            Directory.CreateDirectory(targetDirectory);
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = compressorPath,
                Arguments = $"x \"{archivePath}\" -o\"{targetDirectory}\" -y",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using Process process = Process.Start(startInfo);
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                string error = process.StandardError.ReadToEnd();
                if (string.IsNullOrWhiteSpace(error))
                    error = process.StandardOutput.ReadToEnd();
                throw new InvalidOperationException(L("7z arşiv çıkarma başarısız: ", "7z archive extraction failed: ", "L'extraction de l'archive 7z a échoué : ", "7z-Archiv-Entpacken fehlgeschlagen: ") + error);
            }
        }

        private string DetectGameInstallPath()
        {
            string executableName = string.IsNullOrWhiteSpace(config.GameExecutableName) ? "Fallout3.exe" : config.GameExecutableName;
            List<string> candidates = new List<string>();
            candidates.AddRange(GetRegistryInstallPaths());
            candidates.AddRange(GetSteamInstallPaths());
            candidates.AddRange(GetKnownInstallPaths());

            foreach (string candidate in candidates.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (File.Exists(Path.Combine(candidate, executableName)))
                    return candidate;
            }

            return candidates.FirstOrDefault(path => Directory.Exists(path));
        }

        private void ApplyThemeAssets()
        {
            string backgroundPath = ResolveConfiguredPath(config.BackgroundImagePath);
            if (string.IsNullOrWhiteSpace(backgroundPath) || !File.Exists(backgroundPath))
            {
                if (config?.Splash?.Enabled == true && !string.IsNullOrWhiteSpace(config.Splash.ImagePath))
                {
                    string splashPath = ResolveConfiguredPath(config.Splash.ImagePath);
                    if (!string.IsNullOrWhiteSpace(splashPath) && File.Exists(splashPath))
                        backgroundPath = splashPath;
                }
            }

            if (string.IsNullOrWhiteSpace(backgroundPath) || !File.Exists(backgroundPath))
            {
                return;
            }

            BitmapImage bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(backgroundPath, UriKind.Absolute);
            bitmap.EndInit();
            backgroundBitmapSource = bitmap;
            backgroundImage.Source = bitmap;
            backgroundImage.Stretch = UiLayoutMath.ResolveBackgroundStretchMode(config.Layout?.BackgroundStretchMode);
            ApplyMainBackgroundCropClip();
            backgroundImage.RenderTransformOrigin = new Point(0.5, 0.5);
            backgroundImage.RenderTransform = new RotateTransform(config.Layout?.BackgroundCrop?.RotationAngle ?? 0);
        }

        private void ApplyWindowSizeFromLayout()
        {
            if (config.Layout == null)
                return;
            if (config.Layout.WindowWidth > 0)
                Width = Math.Max(320, config.Layout.WindowWidth);
            if (config.Layout.WindowHeight > 0)
                Height = Math.Max(320, config.Layout.WindowHeight);
        }

        private void ApplyControlLayoutsFromConfiguration()
        {
            if (config.Layout == null)
                return;

            ApplyElementLayout(backgroundImage, config.Layout.BackgroundImage, false);
            backgroundImage.Stretch = UiLayoutMath.ResolveBackgroundStretchMode(config.Layout.BackgroundStretchMode);
            ApplyMainBackgroundCropClip();
            ApplyElementLayout(installPathText, config.Layout.InstallPathText, true);
            ApplyElementLayout(componentModeCombo, config.Layout.ComponentModeCombo, true);
            ApplyElementLayout(browseButton, config.Layout.BrowseButton, true);
            ApplyElementLayout(startButton, config.Layout.StartButton, true);
            ApplyElementLayout(cancelButton, config.Layout.CancelButton, true);
            ApplyElementLayout(progressBar, config.Layout.ProgressBar, false);
            ApplyElementLayout(progressPercentageText, config.Layout.ProgressPercentText, true);
            ApplyElementLayout(currentFileName, config.Layout.CurrentFileText, true);
        }

        private void ApplyElementLayout(FrameworkElement element, ControlLayout layout, bool applyFont)
        {
            if (element == null || layout == null)
                return;
            double virtualW = Math.Max(1.0, config?.Layout?.WindowWidth > 0 ? config.Layout.WindowWidth : element.Width);
            double virtualH = Math.Max(1.0, config?.Layout?.WindowHeight > 0 ? config.Layout.WindowHeight : element.Height);
            double actualW = this.ActualWidth > 0 ? this.ActualWidth : virtualW;
            double actualH = this.ActualHeight > 0 ? this.ActualHeight : virtualH;

            Rect rect = UiLayoutMath.ComputeElementPixelRect(layout, virtualW, virtualH, actualW, actualH);
            element.Width = Math.Max(1.0, rect.Width);
            element.Height = Math.Max(1.0, rect.Height);
            if (element.Parent is Canvas)
            {
                Canvas.SetLeft(element, rect.Left);
                Canvas.SetTop(element, rect.Top);
                element.Margin = new Thickness(0);
            }
            else
            {
                element.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
                element.VerticalAlignment = System.Windows.VerticalAlignment.Top;
                element.Margin = new Thickness(rect.Left, rect.Top, 0, 0);
            }
            element.Visibility = layout.IsVisible ? Visibility.Visible : Visibility.Collapsed;
            System.Windows.Controls.Panel.SetZIndex(element, layout.ZIndex);

            if (!applyFont || layout.FontSize <= 0)
                return;

            if (element is System.Windows.Controls.Control control)
            {
                control.FontSize = layout.FontSize;
                if (!string.IsNullOrWhiteSpace(layout.FontFamily))
                    control.FontFamily = new System.Windows.Media.FontFamily(layout.FontFamily);
            }
            else if (element is System.Windows.Controls.TextBlock textBlock)
            {
                textBlock.FontSize = layout.FontSize;
                if (!string.IsNullOrWhiteSpace(layout.FontFamily))
                    textBlock.FontFamily = new System.Windows.Media.FontFamily(layout.FontFamily);
            }
        }

        private void ApplyMainBackgroundCropClip()
        {
            if (backgroundBitmapSource == null || config?.Layout?.BackgroundCrop == null)
            {
                backgroundImage.Clip = null;
                return;
            }

            CropLayout crop = config.Layout.BackgroundCrop;
            if (!crop.Enabled || crop.Width <= 0 || crop.Height <= 0)
            {
                backgroundImage.Clip = null;
                return;
            }

            if (!UiLayoutMath.TryClampSourceCrop(crop, backgroundBitmapSource.PixelWidth, backgroundBitmapSource.PixelHeight, out Rect sourceCropRect))
            {
                backgroundImage.Clip = null;
                return;
            }

            Stretch stretch = UiLayoutMath.ResolveBackgroundStretchMode(config.Layout?.BackgroundStretchMode);
            if (!UiLayoutMath.TryMapSourceCropToDisplayRect(
                sourceCropRect,
                backgroundBitmapSource.PixelWidth,
                backgroundBitmapSource.PixelHeight,
                Math.Max(1, backgroundImage.Width),
                Math.Max(1, backgroundImage.Height),
                stretch,
                out Rect clipRect))
            {
                backgroundImage.Clip = null;
                return;
            }

            backgroundImage.Clip = new RectangleGeometry(clipRect);
        }

        private void StartSlideShow()
        {
            slideTimer?.Stop();
            slideBackgroundImage.Source = null;
            slideBackgroundImage.Visibility = Visibility.Collapsed;

            slideImagePaths = (config.Slides?.ImagePaths ?? new List<string>())
                .Select(ResolveConfiguredPath)
                .Where(path => !string.IsNullOrWhiteSpace(path) && File.Exists(path))
                .ToList();
            if (config.Slides == null || !config.Slides.Enabled)
            {
                slideBackgroundImage.Visibility = Visibility.Collapsed;
                return;
            }

            if (slideImagePaths.Count == 0)
            {
                Debug.WriteLine("Slide show: geçerli resim yok veya bulunamadı. Splash fallback deneniyor.");

                if (config?.Splash?.Enabled == true && !string.IsNullOrWhiteSpace(config.Splash.ImagePath))
                {
                    string splashPath = ResolveConfiguredPath(config.Splash.ImagePath);
                    if (!string.IsNullOrWhiteSpace(splashPath) && File.Exists(splashPath))
                    {
                        slideImagePaths.Add(splashPath);
                        Debug.WriteLine("Slide show fallback: splash resmi eklendi -> " + splashPath);
                    }
                }
            }

            if (slideImagePaths.Count == 0)
            {
                Debug.WriteLine("Slide show: slayt için resim bulunamadı, geri dönülüyor.");
                slideBackgroundImage.Visibility = Visibility.Collapsed;
                backgroundImage.Visibility = Visibility.Visible;
                return;
            }

            Debug.WriteLine("Slide show: " + slideImagePaths.Count + " resim bulundu.");
            foreach (string path in slideImagePaths)
                Debug.WriteLine("Slide resim: " + path);

            ApplySlideDisplayMode();
            slideBackgroundImage.Visibility = Visibility.Visible;
            // backgroundImage görünür kalır ve arka planda ana tema işini yapar
            slideBackgroundImage.Opacity = 0; // geçiş animasyonu için 0 başla
            currentSlideIndex = 0;
            SetSlideImageWithTransition(currentSlideIndex);

            slideTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(Math.Max(500, config.Slides.IntervalMs))
            };
            slideTimer.Tick += (_, __) =>
            {
                if (slideImagePaths.Count == 0)
                    return;
                currentSlideIndex = (currentSlideIndex + 1) % slideImagePaths.Count;
                SetSlideImageWithTransition(currentSlideIndex);
            };
            slideTimer.Start();
        }

        private void ApplySlideDisplayMode()
        {
            string mode = config.Slides?.DisplayMode ?? SlideDisplayModes.Fullscreen;
            if (string.Equals(mode, SlideDisplayModes.CustomSize, StringComparison.OrdinalIgnoreCase))
            {
                if (isSlideFullscreenMode)
                {
                    WindowState = originalWindowState;
                    WindowStyle = originalWindowStyle;
                    ResizeMode = originalResizeMode;
                    isSlideFullscreenMode = false;
                }

                double customWidth = config.Slides?.CustomWidth > 0 ? config.Slides.CustomWidth : Width;
                double customHeight = config.Slides?.CustomHeight > 0 ? config.Slides.CustomHeight : Height;
                slideBackgroundImage.Width = customWidth;
                slideBackgroundImage.Height = customHeight;
                slideBackgroundImage.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
                slideBackgroundImage.VerticalAlignment = System.Windows.VerticalAlignment.Center;
                slideBackgroundImage.Stretch = Stretch.Uniform;
                return;
            }

            // Fullscreen: slayt penceresini tam alan olarak doldursun.
            slideBackgroundImage.Width = double.NaN;
            slideBackgroundImage.Height = double.NaN;
            slideBackgroundImage.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
            slideBackgroundImage.VerticalAlignment = System.Windows.VerticalAlignment.Stretch;
            slideBackgroundImage.Stretch = Stretch.UniformToFill;

            if (!isSlideFullscreenMode)
            {
                originalWindowState = WindowState;
                originalWindowStyle = WindowStyle;
                originalResizeMode = ResizeMode;

                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Maximized;

                isSlideFullscreenMode = true;
            }
        }

        private void ApplySlideEffect(string effect)
        {
            // Buradaki 'effect' artık yalnızca geçiş tipi olarak kullanılır.
            // "None": anında değişim.
            // "Fade": yumuşak soluklama geçişi.
            // "SlideLeft"/"SlideRight": yatay kayma geçişi.

            slideBackgroundImage.Effect = null;
            slideBackgroundImage.RenderTransform = null;
            slideBackgroundImage.Opacity = 1.0;
        }

        private void SetSlideImage(int index)
        {
            if (index < 0 || index >= slideImagePaths.Count)
                return;
            slideBackgroundImage.Source = LoadBitmapFromPath(slideImagePaths[index]);
        }

        private void SetSlideImageWithTransition(int index)
        {
            if (index < 0 || index >= slideImagePaths.Count)
                return;

            string effect = config.Slides?.Effect ?? "None";
            BitmapImage nextImage = LoadBitmapFromPath(slideImagePaths[index]);
            double targetOpacity = 1.0;

            if (string.Equals(effect, "Fade", StringComparison.OrdinalIgnoreCase))
            {
                var fadeOut = new System.Windows.Media.Animation.DoubleAnimation(
                    1.0,
                    0.0,
                    TimeSpan.FromMilliseconds(300));

                fadeOut.Completed += (s, e) =>
                {
                    slideBackgroundImage.Source = nextImage;
                    var fadeIn = new System.Windows.Media.Animation.DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(400));
                    slideBackgroundImage.BeginAnimation(UIElement.OpacityProperty, fadeIn);
                };

                slideBackgroundImage.BeginAnimation(UIElement.OpacityProperty, fadeOut);
                return;
            }

            if (string.Equals(effect, "SlideLeft", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(effect, "SlideRight", StringComparison.OrdinalIgnoreCase))
            {
                double direction = string.Equals(effect, "SlideLeft", StringComparison.OrdinalIgnoreCase) ? -ActualWidth : ActualWidth;
                var transform = new TranslateTransform(direction, 0);
                slideBackgroundImage.RenderTransform = transform;
                slideBackgroundImage.Source = nextImage;
                slideBackgroundImage.Opacity = targetOpacity;

                var anim = new System.Windows.Media.Animation.DoubleAnimation(direction, 0, TimeSpan.FromMilliseconds(450));
                transform.BeginAnimation(TranslateTransform.XProperty, anim);
                return;
            }

            // yoksa hemen değişim
            slideBackgroundImage.Source = nextImage;
            slideBackgroundImage.Opacity = targetOpacity;
            slideBackgroundImage.RenderTransform = null;
        }

        private BitmapImage LoadBitmapFromPath(string path)
        {
            BitmapImage bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }

        private void ShowSplashIfConfigured()
        {
            if (config?.Splash == null || !config.Splash.Enabled)
                return;
            if (string.IsNullOrWhiteSpace(config.Splash.ImagePath))
                return;

            string splashPath = ResolveConfiguredPath(config.Splash.ImagePath);
            if (string.IsNullOrWhiteSpace(splashPath) || !File.Exists(splashPath))
                return;

            try
            {
                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(splashPath, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();

                (double splashWidth, double splashHeight) = CalculateSplashSize(bitmap);

                Window splashWindow = new Window
                {
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false,
                    Topmost = true,
                    AllowsTransparency = true,
                    Background = Brushes.Transparent,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Width = splashWidth,
                    Height = splashHeight,
                    Content = new Image
                    {
                        Source = bitmap,
                        Stretch = Stretch.Uniform
                    }
                };

                DispatcherTimer timer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(Math.Max(500, config.Splash.DurationMs))
                };
                timer.Tick += (_, __) =>
                {
                    timer.Stop();
                    splashWindow.Close();
                };
                splashWindow.Closed += (_, __) => timer.Stop();
                splashWindow.Loaded += (_, __) => timer.Start();
                splashWindow.ShowDialog();
            }
            catch
            {
                // Preview splash errors are non-fatal.
            }
        }

        private (double Width, double Height) CalculateSplashSize(BitmapImage bitmap)
        {
            double originalWidth = bitmap.PixelWidth > 0 ? bitmap.PixelWidth : 800;
            double originalHeight = bitmap.PixelHeight > 0 ? bitmap.PixelHeight : 450;
            double maxWidth = Math.Max(640, SystemParameters.WorkArea.Width * 0.9);
            double maxHeight = Math.Max(360, SystemParameters.WorkArea.Height * 0.9);
            double ratio = Math.Min(maxWidth / Math.Max(1, originalWidth), maxHeight / Math.Max(1, originalHeight));
            if (ratio > 1.0)
                ratio = 1.0;
            return (Math.Max(320, originalWidth * ratio), Math.Max(200, originalHeight * ratio));
        }

        private void PlayConfiguredMusic()
        {
            try
            {
                musicPlayer.Stop();
                mediaPlayer.Stop();
                mediaPlayer.Close();
                string configuredMusicPath = ResolveConfiguredPath(config.MusicFilePath);
                if (!string.IsNullOrWhiteSpace(configuredMusicPath) && File.Exists(configuredMusicPath))
                {
                    string extension = Path.GetExtension(configuredMusicPath);
                    if (string.Equals(extension, ".wav", StringComparison.OrdinalIgnoreCase))
                    {
                        musicPlayer.SoundLocation = configuredMusicPath;
                        musicPlayer.Load();
                        musicPlayer.PlayLooping();
                        return;
                    }

                    mediaPlayer.Open(new Uri(configuredMusicPath, UriKind.Absolute));
                    mediaPlayer.MediaEnded -= MediaPlayer_MediaEnded;
                    mediaPlayer.MediaEnded += MediaPlayer_MediaEnded;
                    mediaPlayer.Play();
                    return;
                }

                var assembly = Assembly.GetExecutingAssembly();
                using (Stream stream = assembly.GetManifestResourceStream("AOKurulum.MuTheme.wav"))
                {
                    if (stream != null)
                    {
                        musicStream = new MemoryStream();
                        stream.CopyTo(musicStream);
                        musicStream.Position = 0;
                        musicPlayer.Stream = musicStream;
                        musicPlayer.PlayLooping();
                    }
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(L("Müzik çalınırken hata: ", "Error while playing music: ", "Erreur lors de la lecture de la musique : ", "Fehler beim Abspielen der Musik: ") + ex.Message);
            }
        }

        private void MediaPlayer_MediaEnded(object sender, EventArgs e)
        {
            mediaPlayer.Position = TimeSpan.Zero;
            mediaPlayer.Play();
        }

        private void ResetProgressUi()
        {
            completionPanel.Visibility = Visibility.Collapsed;
            completeMessage.Visibility = Visibility.Collapsed;
            eulaPanel.Visibility = Visibility.Collapsed;
            progressBar.Visibility = Visibility.Collapsed;
            progressPercentageText.Visibility = Visibility.Collapsed;
            currentFileName.Visibility = Visibility.Collapsed;
            remainingTimeText.Visibility = Visibility.Collapsed;
            progressPercentageText.Text = string.Empty;
            currentFileName.Text = string.Empty;
            remainingTimeText.Text = string.Empty;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            if (isPreviewMode)
            {
                Close();
                return;
            }
            System.Windows.Application.Current.Shutdown();
        }

        private void PreviewClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void DoEvents()
        {
            DispatcherFrame frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,
                new DispatcherOperationCallback(delegate (object f)
                {
                    ((DispatcherFrame)f).Continue = false;
                    return null;
                }), frame);
            Dispatcher.PushFrame(frame);
        }

        private void LaunchGame_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string executableName = string.IsNullOrWhiteSpace(config.GameExecutableName) ? "Fallout3.exe" : config.GameExecutableName;
                string exePath = Path.Combine(installPathText.Text.Trim(), executableName);
                if (File.Exists(exePath))
                {
                    Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
                    System.Windows.Application.Current.Shutdown();
                }
                else
                {
                    System.Windows.MessageBox.Show(L(executableName + " bulunamadı.", executableName + " not found.", executableName + " introuvable.", executableName + " wurde nicht gefunden."), L("Hata", "Error", "Erreur", "Fehler"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(L("Uygulama başlatılırken hata: ", "Error while launching application: ", "Erreur lors du lancement de l'application : ", "Fehler beim Starten der Anwendung: ") + ex.Message);
            }
        }

        private void FinishInstall_Click(object sender, RoutedEventArgs e)
        {
            if (launchAfterInstallCheck.IsChecked == true)
            {
                LaunchGame_Click(sender, e);
                return;
            }

            if (openReadmeCheck.IsChecked == true)
            {
                string readmePath = ResolveConfiguredPath(config.Ui?.ReadmePath);
                if (File.Exists(readmePath))
                    Process.Start(new ProcessStartInfo(readmePath) { UseShellExecute = true });
            }
            System.Windows.Application.Current.Shutdown();
        }

        private void ShowEulaPanel()
        {
            eulaApproved = false;
            eulaAcceptCheck.IsChecked = false;
            eulaContinueButton.IsEnabled = false;
            eulaPanel.Visibility = Visibility.Visible;
            eulaRichText.Document.Blocks.Clear();
            string eulaPath = ResolveConfiguredPath(config.Ui?.EulaRtfPath);
            if (!File.Exists(eulaPath))
            {
                eulaRichText.Document.Blocks.Add(new Paragraph(new Run(L("Lisans dosyası bulunamadı.", "License file not found.", "Fichier de licence introuvable.", "Lizenzdatei nicht gefunden."))));
                return;
            }

            TextRange range = new TextRange(eulaRichText.Document.ContentStart, eulaRichText.Document.ContentEnd);
            using FileStream stream = new FileStream(eulaPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            string extension = Path.GetExtension(eulaPath);
            if (string.Equals(extension, ".rtf", StringComparison.OrdinalIgnoreCase))
                range.Load(stream, System.Windows.DataFormats.Rtf);
            else
                range.Load(stream, System.Windows.DataFormats.Text);
        }

        private void EulaAcceptCheck_Changed(object sender, RoutedEventArgs e)
        {
            eulaContinueButton.IsEnabled = eulaAcceptCheck.IsChecked == true;
        }

        private void EulaContinueButton_Click(object sender, RoutedEventArgs e)
        {
            if (eulaAcceptCheck.IsChecked != true)
                return;
            eulaApproved = true;
            eulaPanel.Visibility = Visibility.Collapsed;
            ContinueInstallPipeline();
        }

        private void EulaCancelButton_Click(object sender, RoutedEventArgs e)
        {
            eulaApproved = false;
            eulaPanel.Visibility = Visibility.Collapsed;
            startButton.IsEnabled = true;
        }

        private void ComponentModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string mode = GetSelectedComponentMode();
            if (string.Equals(mode, "Minimum", StringComparison.OrdinalIgnoreCase))
                openReadmeCheck.IsChecked = false;

            if (config.InstallBehavior != null)
            {
                config.InstallBehavior.ComponentMode = mode;
                SaveInstallerConfiguration();
            }
        }

        private void CloseApp_Click(object sender, RoutedEventArgs e)
        {
            System.Windows.Application.Current.Shutdown();
        }

        private void BrowseInstallPath_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = L("Oyun klasörünü seçin", "Select the game folder", "Sélectionnez le dossier du jeu", "Wählen Sie den Spielordner aus");
                dialog.SelectedPath = installPath;
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    installPath = dialog.SelectedPath;
                    installPathText.Text = installPath;
                    if (config != null)
                    {
                        config.PreferredInstallPath = installPath;
                        SaveInstallerConfiguration();
                    }
                }
            }
        }

        private void ApplySystemIntegration()
        {
            IntegrationConfiguration integration = config.Integration ?? new IntegrationConfiguration();
            if (integration.CreateDesktopShortcut)
                CreateShortcut(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), config.PackageName, Path.Combine(installPath, config.GameExecutableName));
            if (integration.CreateStartMenuShortcut)
                CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs"), config.PackageName, Path.Combine(installPath, config.GameExecutableName));
            if (integration.AddToPath)
                AddInstallDirectoryToUserPath(installPath);
            ApplyRegistryWrites(integration.RegistryEntries);
            ApplyEnvironmentVariables(integration.EnvironmentVariables);
            ApplyServiceActions(config.Services?.Actions);
            if (integration.RegisterUninstallEntry)
                RegisterUninstallEntry();
            WriteInstallLog();
        }

        private void ApplyEnvironmentVariables(List<EnvironmentVariableEntry> entries)
        {
            if (entries == null || entries.Count == 0)
                return;
            foreach (EnvironmentVariableEntry entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Name))
                    continue;
                EnvironmentVariableTarget target = string.Equals(entry.Target, "Machine", StringComparison.OrdinalIgnoreCase)
                    ? EnvironmentVariableTarget.Machine
                    : EnvironmentVariableTarget.User;
                string existing = Environment.GetEnvironmentVariable(entry.Name, target) ?? string.Empty;
                string operation = entry.Operation ?? "Set";
                if (string.Equals(operation, "Append", StringComparison.OrdinalIgnoreCase))
                {
                    string updated = string.IsNullOrWhiteSpace(existing) ? entry.Value : existing + ";" + entry.Value;
                    Environment.SetEnvironmentVariable(entry.Name, updated, target);
                }
                else if (string.Equals(operation, "Delete", StringComparison.OrdinalIgnoreCase))
                {
                    Environment.SetEnvironmentVariable(entry.Name, null, target);
                }
                else
                {
                    Environment.SetEnvironmentVariable(entry.Name, entry.Value ?? string.Empty, target);
                }
            }
        }

        private void ApplyServiceActions(List<ServiceActionEntry> actions)
        {
            if (actions == null || actions.Count == 0)
                return;
            foreach (ServiceActionEntry action in actions)
            {
                if (action == null || string.IsNullOrWhiteSpace(action.ServiceName))
                    continue;
                string normalizedAction = action.Action ?? "Start";
                try
                {
                    if (string.Equals(normalizedAction, "Create", StringComparison.OrdinalIgnoreCase))
                    {
                        string binaryPath = ResolveConfiguredPath(action.BinaryPath);
                        if (!string.IsNullOrWhiteSpace(binaryPath) && File.Exists(binaryPath))
                        {
                            string displayName = string.IsNullOrWhiteSpace(action.DisplayName) ? action.ServiceName : action.DisplayName;
                            Process.Start(new ProcessStartInfo("sc.exe", $"create \"{action.ServiceName}\" binPath= \"{binaryPath}\" DisplayName= \"{displayName}\" start= auto")
                            {
                                UseShellExecute = true,
                                Verb = "runas"
                            })?.WaitForExit();
                        }
                    }
                    else if (string.Equals(normalizedAction, "Stop", StringComparison.OrdinalIgnoreCase))
                    {
                        Process.Start(new ProcessStartInfo("sc.exe", $"stop \"{action.ServiceName}\"")
                        {
                            UseShellExecute = true,
                            Verb = "runas"
                        })?.WaitForExit();
                    }
                    else
                    {
                        Process.Start(new ProcessStartInfo("sc.exe", $"start \"{action.ServiceName}\"")
                        {
                            UseShellExecute = true,
                            Verb = "runas"
                        })?.WaitForExit();
                    }
                }
                catch
                {
                }
            }
        }

        private void CreateShortcut(string folderPath, string shortcutName, string targetPath)
        {
            if (!File.Exists(targetPath))
                return;
            Directory.CreateDirectory(folderPath);
            string shortcutPath = Path.Combine(folderPath, MakeSafeFileName(shortcutName) + ".lnk");
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
                return;
            dynamic shell = Activator.CreateInstance(shellType);
            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            shortcut.TargetPath = targetPath;
            shortcut.WorkingDirectory = Path.GetDirectoryName(targetPath);
            shortcut.IconLocation = !string.IsNullOrWhiteSpace(config.Product?.ApplicationIconPath) && File.Exists(ResolveConfiguredPath(config.Product.ApplicationIconPath))
                ? ResolveConfiguredPath(config.Product.ApplicationIconPath)
                : targetPath;
            shortcut.Save();
            installedTargetPaths.Add(shortcutPath);
        }

        private void AddInstallDirectoryToUserPath(string pathToAdd)
        {
            string currentPath = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? string.Empty;
            string normalized = currentPath.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).FirstOrDefault(p => string.Equals(p, pathToAdd, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(normalized))
                return;
            string updatedPath = string.IsNullOrWhiteSpace(currentPath) ? pathToAdd : currentPath + ";" + pathToAdd;
            Environment.SetEnvironmentVariable("Path", updatedPath, EnvironmentVariableTarget.User);
            if (!addedUserPathEntries.Contains(pathToAdd, StringComparer.OrdinalIgnoreCase))
                addedUserPathEntries.Add(pathToAdd);
        }

        private void RegisterUninstallEntry()
        {
            string uninstallScriptPath = Path.Combine(installPath, "uninstall.ps1");
            string logPath = Path.Combine(installPath, "install-log.txt");
            string rollbackPathAddedEntriesFile = Path.Combine(installPath, "path-added-entries.txt");
            string rollbackRegistryFile = Path.Combine(installPath, "registry-rollback.txt");
            string script = "$log = Get-Content -LiteralPath '" + logPath.Replace("'", "''") + "' -ErrorAction SilentlyContinue\n" +
                            "$pathEntriesToRemove = Get-Content -LiteralPath '" + rollbackPathAddedEntriesFile.Replace("'", "''") + "' -ErrorAction SilentlyContinue\n" +
                            "if ($pathEntriesToRemove) { $currentPath = [Environment]::GetEnvironmentVariable('Path', 'User'); $segments = @(); if ($currentPath) { $segments = $currentPath -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_ -ne '' } }; foreach ($entry in $pathEntriesToRemove) { $segments = $segments | Where-Object { $_ -and ($_ -ine $entry.Trim()) } }; [Environment]::SetEnvironmentVariable('Path', ($segments -join ';'), 'User') }\n" +
                            "$rollback = Get-Content -LiteralPath '" + rollbackRegistryFile.Replace("'", "''") + "' -ErrorAction SilentlyContinue\n" +
                            "if ($rollback) { foreach ($line in $rollback) { $parts = $line -split '\\|',4; if ($parts.Length -ge 3) { $hive = $parts[0]; $keyPath = $parts[1]; $valueName = $parts[2]; if ($hive -eq 'HKCU') { Remove-ItemProperty -Path ('HKCU:\\' + $keyPath) -Name $valueName -ErrorAction SilentlyContinue } elseif ($hive -eq 'HKLM') { Remove-ItemProperty -Path ('HKLM:\\' + $keyPath) -Name $valueName -ErrorAction SilentlyContinue } } } }\n" +
                            "if ($log) { foreach ($line in $log) { if (Test-Path -LiteralPath $line) { Remove-Item -LiteralPath $line -Force -Recurse -ErrorAction SilentlyContinue } } }\n" +
                            "Remove-Item -LiteralPath 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\" + MakeSafeFileName(config.PackageName).Replace("'", "''") + "' -Recurse -Force -ErrorAction SilentlyContinue\n" +
                            "if (Test-Path -LiteralPath '" + installPath.Replace("'", "''") + "') { Remove-Item -LiteralPath '" + installPath.Replace("'", "''") + "' -Recurse -Force -ErrorAction SilentlyContinue }";
            File.WriteAllText(uninstallScriptPath, script);
            if (addedUserPathEntries.Any())
                File.WriteAllLines(rollbackPathAddedEntriesFile, addedUserPathEntries.Distinct(StringComparer.OrdinalIgnoreCase));
            if (createdRegistryValueSignatures.Any())
                File.WriteAllLines(rollbackRegistryFile, createdRegistryValueSignatures.Distinct(StringComparer.OrdinalIgnoreCase));
            string uninstallThemePath = Path.Combine(installPath, "uninstall-theme.json");
            string uninstallThemeJson = System.Text.Json.JsonSerializer.Serialize(new
            {
                PackageName = config.PackageName,
                Ui = config.Ui,
                Gaming = config.Gaming,
                Splash = config.Splash,
                Slides = config.Slides
            }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(uninstallThemePath, uninstallThemeJson);

            using RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + MakeSafeFileName(config.PackageName));
            if (key == null)
                return;
            key.SetValue("DisplayName", config.PackageName);
            key.SetValue("Publisher", config.Product?.PublisherName ?? config.Branding?.CompanyName ?? string.Empty);
            key.SetValue("DisplayVersion", config.Branding?.Version ?? string.Empty);
            key.SetValue("InstallLocation", installPath);
            key.SetValue("DisplayIcon", Path.Combine(installPath, config.GameExecutableName));
            key.SetValue("UninstallString", "powershell.exe -ExecutionPolicy Bypass -File \"" + uninstallScriptPath + "\"");
        }

        private void WriteInstallLog()
        {
            string logPath = Path.Combine(installPath, "install-log.txt");
            List<string> lines = installedTargetPaths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            File.WriteAllLines(logPath, lines);
        }

        private string MakeSafeFileName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "AOKurulum";
            foreach (char invalid in Path.GetInvalidFileNameChars())
                value = value.Replace(invalid, '_');
            return value.Trim();
        }

        private bool RunPreflightChecks(List<InstallOperation> operations)
        {
            PreflightSettings settings = config.Preflight ?? new PreflightSettings();
            if (!settings.Enabled)
                return true;
            preflightResultList.Items.Clear();
            bool hasBlockingIssue = false;

            if (settings.CheckWritePermission)
            {
                bool permissionOk = TryCheckWritePermission(installPath, out string permissionMessage);
                preflightResultList.Items.Add(permissionOk ? "✅ " + permissionMessage : "❌ " + permissionMessage);
                if (!permissionOk)
                    hasBlockingIssue = true;
            }

            if (settings.CheckDiskSpace)
            {
                bool diskOk = TryCheckDiskSpace(operations, settings.MinFreeDiskBytes, out string diskMessage);
                preflightResultList.Items.Add(diskOk ? "✅ " + diskMessage : "❌ " + diskMessage);
                if (!diskOk)
                    hasBlockingIssue = true;
            }

            if (settings.CheckTargetExecutable)
            {
                string exePath = Path.Combine(installPath, config.GameExecutableName);
                bool exists = File.Exists(exePath);
                preflightResultList.Items.Add(exists
                    ? "✅ " + L("Hedef exe bulundu: ", "Target exe found: ", "Exécutable cible trouvé : ", "Ziel-Exe gefunden: ") + config.GameExecutableName
                    : "⚠️ " + L("Hedef exe bulunamadı: ", "Target exe not found: ", "Exécutable cible introuvable : ", "Ziel-Exe nicht gefunden: ") + config.GameExecutableName);
            }
            if (settings.CheckDependencies)
            {
                foreach (DependencyRequirement dependency in settings.Dependencies ?? new List<DependencyRequirement>())
                {
                    bool ok = EvaluateDependency(dependency);
                    if (!ok && dependency.AutoInstall)
                    {
                        bool installed = TryAutoInstallDependency(dependency, out string installMessage);
                        preflightResultList.Items.Add(installed ? "✅ " + installMessage : "⚠️ " + installMessage);
                        ok = EvaluateDependency(dependency);
                    }
                    string downloadInfo = string.IsNullOrWhiteSpace(dependency.DownloadUrl) ? string.Empty : " | " + dependency.DownloadUrl;
                    preflightResultList.Items.Add(ok
                        ? "✅ " + L("Bağımlılık OK: ", "Dependency OK: ", "Dépendance OK : ", "Abhängigkeit OK: ") + dependency.Name
                        : "⚠️ " + L("Bağımlılık eksik: ", "Missing dependency: ", "Dépendance manquante : ", "Fehlende Abhängigkeit: ") + dependency.Name + downloadInfo);
                    if (!ok && dependency.IsRequired)
                        hasBlockingIssue = true;
                }
            }

            HardwareRequirementConfiguration hardware = config.Gaming?.HardwareRequirement ?? new HardwareRequirementConfiguration();
            if (hardware.Enabled)
            {
                bool hardwareOk = TryCheckHardwareRequirements(hardware, out string hardwareMessage);
                preflightResultList.Items.Add(hardwareOk ? "✅ " + hardwareMessage : "⚠️ " + hardwareMessage);
                if (!hardwareOk)
                    hasBlockingIssue = true;
            }

            preflightContinueButton.IsEnabled = !hasBlockingIssue;
            pendingOperations = operations;
            preflightPanel.Visibility = Visibility.Visible;
            return false;
        }

        private bool TryCheckHardwareRequirements(HardwareRequirementConfiguration requirement, out string message)
        {
            int cores = Environment.ProcessorCount;
            int ramGb = 0;
            try
            {
                ComputerInfo info = new ComputerInfo();
                ramGb = (int)Math.Round(info.TotalPhysicalMemory / 1024d / 1024d / 1024d);
            }
            catch
            {
                ramGb = 0;
            }

            bool cpuOk = cores >= Math.Max(1, requirement.MinCpuLogicalCores);
            bool ramOk = ramGb >= Math.Max(1, requirement.MinRamGb);
            bool gpuSkipped = requirement.MinGpuDedicatedMb > 0;

            string cpuText = cpuOk ? "CPU OK" : L("CPU yetersiz", "CPU insufficient", "CPU insuffisant", "CPU unzureichend");
            string ramText = ramOk ? "RAM OK" : L("RAM yetersiz", "RAM insufficient", "RAM insuffisante", "RAM unzureichend");
            string gpuText = gpuSkipped
                ? L("GPU kontrolü bilgi modunda", "GPU check in info mode", "Vérification GPU en mode info", "GPU-Prüfung im Infomodus")
                : "GPU OK";

            int score = 0;
            if (cpuOk) score += 50;
            if (ramOk) score += 40;
            score += 10;
            message = L($"Donanım Güç Barı: %{score} | Çekirdek: {cores} | RAM: {ramGb} GB | {cpuText}, {ramText}, {gpuText}",
                $"Hardware Power Bar: %{score} | Cores: {cores} | RAM: {ramGb} GB | {cpuText}, {ramText}, {gpuText}",
                $"Barre matérielle: %{score} | Cœurs: {cores} | RAM: {ramGb} Go | {cpuText}, {ramText}, {gpuText}",
                $"Hardware-Leiste: %{score} | Kerne: {cores} | RAM: {ramGb} GB | {cpuText}, {ramText}, {gpuText}");
            return cpuOk && ramOk;
        }

        private bool EvaluateDependency(DependencyRequirement requirement)
        {
            if (requirement == null || string.IsNullOrWhiteSpace(requirement.Name))
                return true;
            string type = requirement.Type ?? string.Empty;
            if (string.Equals(type, "FileExists", StringComparison.OrdinalIgnoreCase))
                return File.Exists(ResolveConfiguredPath(requirement.FilePath));

            if (string.Equals(type, "RegistryKeyExists", StringComparison.OrdinalIgnoreCase))
                return OpenRegistryKey(requirement.RegistryPath) != null;

            if (string.Equals(type, "RegistryValueExists", StringComparison.OrdinalIgnoreCase))
            {
                using RegistryKey key = OpenRegistryKey(requirement.RegistryPath);
                if (key == null)
                    return false;
                object value = key.GetValue(requirement.RegistryValueName ?? string.Empty);
                return value != null;
            }

            return true;
        }

        private bool TryAutoInstallDependency(DependencyRequirement requirement, out string message)
        {
            message = L("Bağımlılık otomatik kurulumu atlandı.", "Automatic dependency install was skipped.", "L'installation automatique de la dépendance a été ignorée.", "Automatische Abhängigkeitsinstallation wurde übersprungen.");
            try
            {
                string installerPath = ResolveConfiguredPath(requirement.InstallerPath);
                if (!string.IsNullOrWhiteSpace(installerPath) && File.Exists(installerPath))
                {
                    RunDependencyInstaller(installerPath, requirement.InstallerArguments);
                    message = L($"Bağımlılık kurulum komutu çalıştırıldı: {requirement.Name}", $"Dependency installer command executed: {requirement.Name}", $"Commande d'installation de dépendance exécutée : {requirement.Name}", $"Abhängigkeits-Installationsbefehl ausgeführt: {requirement.Name}");
                    return true;
                }

                if (!string.IsNullOrWhiteSpace(requirement.DownloadUrl))
                {
                    string downloadedPath = DownloadDependencyInstaller(requirement.DownloadUrl);
                    if (!string.IsNullOrWhiteSpace(downloadedPath) && File.Exists(downloadedPath))
                    {
                        RunDependencyInstaller(downloadedPath, requirement.InstallerArguments);
                        message = L($"Bağımlılık indirildi ve kurulum başlatıldı: {requirement.Name}", $"Dependency downloaded and installation started: {requirement.Name}", $"Dépendance téléchargée et installation lancée : {requirement.Name}", $"Abhängigkeit heruntergeladen und Installation gestartet: {requirement.Name}");
                        return true;
                    }

                    Process.Start(new ProcessStartInfo(requirement.DownloadUrl) { UseShellExecute = true });
                    message = L($"Bağımlılık indirme sayfası açıldı: {requirement.Name}", $"Dependency download page opened: {requirement.Name}", $"Page de téléchargement de dépendance ouverte : {requirement.Name}", $"Download-Seite für Abhängigkeit geöffnet: {requirement.Name}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                message = L($"Bağımlılık otomatik kurulum hatası ({requirement.Name}): {ex.Message}", $"Automatic dependency install error ({requirement.Name}): {ex.Message}", $"Erreur d'installation automatique de dépendance ({requirement.Name}) : {ex.Message}", $"Fehler bei automatischer Abhängigkeitsinstallation ({requirement.Name}): {ex.Message}");
                return false;
            }
            return false;
        }

        private void RunDependencyInstaller(string installerPath, string installerArguments)
        {
            string extension = Path.GetExtension(installerPath);
            ProcessStartInfo startInfo;
            if (string.Equals(extension, ".msi", StringComparison.OrdinalIgnoreCase))
            {
                string args = "/i \"" + installerPath + "\" " + (installerArguments ?? "/quiet /norestart");
                startInfo = new ProcessStartInfo("msiexec.exe", args) { UseShellExecute = true };
            }
            else
            {
                startInfo = new ProcessStartInfo(installerPath, installerArguments ?? "/quiet /norestart") { UseShellExecute = true };
            }
            using Process process = Process.Start(startInfo);
            process?.WaitForExit();
        }

        private string DownloadDependencyInstaller(string downloadUrl)
        {
            if (string.IsNullOrWhiteSpace(downloadUrl))
                return string.Empty;
            Uri uri = new Uri(downloadUrl);
            string fileName = Path.GetFileName(uri.LocalPath);
            if (string.IsNullOrWhiteSpace(fileName))
                return string.Empty;
            string extension = Path.GetExtension(fileName);
            if (!string.Equals(extension, ".exe", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".msi", StringComparison.OrdinalIgnoreCase))
                return string.Empty;

            string targetPath = Path.Combine(Path.GetTempPath(), "AO_Dep_" + Guid.NewGuid().ToString("N") + extension);
            using HttpClient client = new HttpClient();
            byte[] bytes = client.GetByteArrayAsync(uri).GetAwaiter().GetResult();
            File.WriteAllBytes(targetPath, bytes);
            return targetPath;
        }

        private RegistryKey OpenRegistryKey(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;
            string normalized = path.Replace('/', '\\').Trim();
            RegistryHive hive = normalized.StartsWith("HKEY_LOCAL_MACHINE\\", StringComparison.OrdinalIgnoreCase) || normalized.StartsWith("HKLM\\", StringComparison.OrdinalIgnoreCase)
                ? RegistryHive.LocalMachine
                : RegistryHive.CurrentUser;
            string subPath = normalized
                .Replace("HKEY_LOCAL_MACHINE\\", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Replace("HKLM\\", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Replace("HKEY_CURRENT_USER\\", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Replace("HKCU\\", string.Empty, StringComparison.OrdinalIgnoreCase);
            RegistryKey base64 = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            RegistryKey key64 = base64.OpenSubKey(subPath);
            base64.Dispose();
            if (key64 != null)
                return key64;
            RegistryKey base32 = RegistryKey.OpenBaseKey(hive, RegistryView.Registry32);
            RegistryKey key32 = base32.OpenSubKey(subPath);
            base32.Dispose();
            return key32;
        }

        private void ApplyRegistryWrites(List<RegistryWriteEntry> entries)
        {
            if (entries == null || entries.Count == 0)
                return;
            foreach (RegistryWriteEntry entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.KeyPath))
                    continue;
                RegistryHive hive = string.Equals(entry.Hive, "HKLM", StringComparison.OrdinalIgnoreCase) ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
                using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                using RegistryKey key = baseKey.CreateSubKey(entry.KeyPath);
                if (key == null)
                    continue;
                RegistryValueKind kind = string.Equals(entry.ValueType, "Dword", StringComparison.OrdinalIgnoreCase) ? RegistryValueKind.DWord : RegistryValueKind.String;
                object value = kind == RegistryValueKind.DWord ? (object)(int.TryParse(entry.ValueData, out int i) ? i : 0) : (entry.ValueData ?? string.Empty);
                key.SetValue(entry.ValueName ?? string.Empty, value, kind);
                createdRegistryValueSignatures.Add($"{(hive == RegistryHive.LocalMachine ? "HKLM" : "HKCU")}|{entry.KeyPath}|{entry.ValueName}");
            }
        }

        private bool TryCheckWritePermission(string directoryPath, out string message)
        {
            message = L("Yazma izni doğrulandı.", "Write permission verified.", "Permission d'écriture vérifiée.", "Schreibberechtigung überprüft.");
            try
            {
                Directory.CreateDirectory(directoryPath);
                string testFile = Path.Combine(directoryPath, ".ao_preflight.tmp");
                File.WriteAllText(testFile, DateTime.Now.ToString("O"));
                File.Delete(testFile);
                return true;
            }
            catch (Exception ex)
            {
                message = L("Yazma izni doğrulanamadı: ", "Write permission could not be verified: ", "La permission d'écriture n'a pas pu être vérifiée : ", "Schreibberechtigung konnte nicht überprüft werden: ") + ex.Message;
                return false;
            }
        }

        private bool TryCheckDiskSpace(List<InstallOperation> operations, long minFreeBytes, out string message)
        {
            message = L("Disk alanı yeterli.", "Disk space is sufficient.", "L'espace disque est suffisant.", "Der Speicherplatz ist ausreichend.");
            try
            {
                string root = Path.GetPathRoot(installPath) ?? installPath;
                DriveInfo driveInfo = new DriveInfo(root);
                long required = Math.Max(EstimateRequiredBytes(operations), minFreeBytes);
                if (driveInfo.AvailableFreeSpace < required)
                {
                    message = L($"Yetersiz disk alanı. Gereken: {FormatSize(required)} | Boş: {FormatSize(driveInfo.AvailableFreeSpace)}", $"Insufficient disk space. Required: {FormatSize(required)} | Free: {FormatSize(driveInfo.AvailableFreeSpace)}", $"Espace disque insuffisant. Requis : {FormatSize(required)} | Libre : {FormatSize(driveInfo.AvailableFreeSpace)}", $"Nicht genügend Speicherplatz. Benötigt: {FormatSize(required)} | Frei: {FormatSize(driveInfo.AvailableFreeSpace)}");
                    return false;
                }
                message = L($"Disk alanı yeterli. Gereken: {FormatSize(required)} | Boş: {FormatSize(driveInfo.AvailableFreeSpace)}", $"Disk space is sufficient. Required: {FormatSize(required)} | Free: {FormatSize(driveInfo.AvailableFreeSpace)}", $"Espace disque suffisant. Requis : {FormatSize(required)} | Libre : {FormatSize(driveInfo.AvailableFreeSpace)}", $"Speicherplatz ausreichend. Benötigt: {FormatSize(required)} | Frei: {FormatSize(driveInfo.AvailableFreeSpace)}");
                return true;
            }
            catch (Exception ex)
            {
                message = L("Disk alanı kontrolü başarısız: ", "Disk space check failed: ", "Échec de la vérification de l'espace disque : ", "Speicherplatzprüfung fehlgeschlagen: ") + ex.Message;
                return false;
            }
        }

        private long EstimateRequiredBytes(List<InstallOperation> operations)
        {
            Dictionary<string, long> zipEntrySizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (string zipPath in operations.Select(op => op.SourceArchivePath).Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(zipPath))
                    continue;
                using FileStream stream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read);
                foreach (ZipArchiveEntry entry in archive.Entries.Where(item => !string.IsNullOrEmpty(item.Name)))
                    zipEntrySizes[$"{zipPath}|{entry.FullName}"] = entry.Length;
            }

            long total = 0;
            foreach (InstallOperation operation in operations)
            {
                if (!string.IsNullOrWhiteSpace(operation.SourceFilePath) && File.Exists(operation.SourceFilePath))
                    total += new FileInfo(operation.SourceFilePath).Length;
                if (!string.IsNullOrWhiteSpace(operation.SourceArchivePath))
                {
                    string key = $"{operation.SourceArchivePath}|{operation.ArchiveEntryPath}";
                    if (zipEntrySizes.TryGetValue(key, out long size))
                        total += size;
                }
            }
            return (long)(total * 1.1);
        }

        private void PreflightContinue_Click(object sender, RoutedEventArgs e)
        {
            preflightApproved = true;
            preflightPanel.Visibility = Visibility.Collapsed;
            ContinueInstallPipeline();
        }

        private void PreflightCancel_Click(object sender, RoutedEventArgs e)
        {
            preflightApproved = false;
            pendingOperations.Clear();
            preflightPanel.Visibility = Visibility.Collapsed;
            startButton.IsEnabled = true;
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

        private IEnumerable<string> GetKnownInstallPaths()
        {
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string[] roots = { programFiles, programFilesX86, @"C:\GOG Games", @"D:\GOG Games", @"C:\Program Files\WindowsApps", @"C:\XboxGames", @"D:\XboxGames" };

            return roots
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .SelectMany(path => new[]
                {
                    Path.Combine(path, "Steam", "steamapps", "common", "Fallout 3 goty"),
                    Path.Combine(path, "Steam", "steamapps", "common", "Fallout 3"),
                    Path.Combine(path, "GOG Galaxy", "Games", "Fallout 3"),
                    Path.Combine(path, "Epic Games", "Fallout3"),
                    Path.Combine(path, "XboxGames", "Fallout 3", "Content")
                })
                .Distinct(StringComparer.OrdinalIgnoreCase);
        }

        private IEnumerable<string> GetSteamInstallPaths()
        {
            string steamRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
            string libraryFilePath = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(libraryFilePath))
                return Array.Empty<string>();

            List<string> libraries = new List<string> { steamRoot };
            foreach (string rawLine in File.ReadAllLines(libraryFilePath))
            {
                string line = rawLine.Trim();
                if (!line.Contains("\"path\""))
                    continue;
                int firstQuote = line.IndexOf('"', line.IndexOf("\"path\"") + 6);
                int lastQuote = line.LastIndexOf('"');
                if (firstQuote < 0 || lastQuote <= firstQuote)
                    continue;
                string pathValue = line.Substring(firstQuote + 1, lastQuote - firstQuote - 1).Replace(@"\\", @"\");
                if (!string.IsNullOrWhiteSpace(pathValue))
                    libraries.Add(pathValue);
            }

            return libraries
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .SelectMany(library => new[]
                {
                    Path.Combine(library, "steamapps", "common", "Fallout 3 goty"),
                    Path.Combine(library, "steamapps", "common", "Fallout 3")
                });
        }

        private IEnumerable<string> GetRegistryInstallPaths()
        {
            List<string> paths = new List<string>();
            RegistryView[] views = { RegistryView.Registry64, RegistryView.Registry32 };
            string[] uninstallKeys =
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };

            foreach (RegistryView view in views)
            {
                using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                foreach (string uninstallKey in uninstallKeys)
                {
                    using RegistryKey key = baseKey.OpenSubKey(uninstallKey);
                    if (key == null)
                        continue;
                    foreach (string subKeyName in key.GetSubKeyNames())
                    {
                        using RegistryKey subKey = key.OpenSubKey(subKeyName);
                        if (subKey == null)
                            continue;
                        string displayName = Convert.ToString(subKey.GetValue("DisplayName")) ?? string.Empty;
                        if (!displayName.Contains("Fallout", StringComparison.OrdinalIgnoreCase) || !displayName.Contains("3", StringComparison.OrdinalIgnoreCase))
                            continue;

                        string installLocation = Convert.ToString(subKey.GetValue("InstallLocation")) ?? string.Empty;
                        if (!string.IsNullOrWhiteSpace(installLocation))
                            paths.Add(installLocation);

                        string displayIcon = Convert.ToString(subKey.GetValue("DisplayIcon")) ?? string.Empty;
                        if (!string.IsNullOrWhiteSpace(displayIcon))
                        {
                            string cleanedIcon = displayIcon.Split(',')[0].Trim().Trim('"');
                            string iconDirectory = Path.GetDirectoryName(cleanedIcon);
                            if (!string.IsNullOrWhiteSpace(iconDirectory))
                                paths.Add(iconDirectory);
                        }
                    }
                }
            }

            return paths;
        }

        private string GetDefaultGamePath()
        {
            if (!string.IsNullOrWhiteSpace(config.PreferredInstallPath))
                return config.PreferredInstallPath;

            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (string.IsNullOrWhiteSpace(programFilesX86))
                programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (string.IsNullOrWhiteSpace(programFilesX86))
                programFilesX86 = @"C:\";
            return Path.Combine(programFilesX86, "Steam", "steamapps", "common", "Fallout 3 goty");
        }

        private class InstallOperation
        {
            public string SourceFilePath { get; set; } = string.Empty;
            public string SourceArchivePath { get; set; } = string.Empty;
            public string ArchiveEntryPath { get; set; } = string.Empty;
            public string SourceCloudUrl { get; set; } = string.Empty;
            public string CloudSha256 { get; set; } = string.Empty;
            public string TargetPath { get; set; } = string.Empty;
            public string DisplayName { get; set; } = string.Empty;
            public bool IsArchiveExtraction { get; set; }
        }
    }

    public class BooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
            {
                return boolValue ? Visibility.Visible : Visibility.Collapsed;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class ComponentModeVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string mode && mode == "Full")
            {
                return Visibility.Visible;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
