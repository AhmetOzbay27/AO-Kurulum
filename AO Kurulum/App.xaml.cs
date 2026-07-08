using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AOKurulum {
    public partial class App : Application {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            LocalizationService.Initialize("tr-TR");
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            string executablePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
            bool extracted = EmbeddedPackageService.TryExtractPackage(executablePath, out string extractedDirectory, out string failureReason);
            if (extracted)
            {
                InstallerConfiguration config = InstallerConfiguration.Load(extractedDirectory);
                ShowSplashBeforeInstaller(config, extractedDirectory);
                MainWindow installerWindow = new MainWindow(config, false, extractedDirectory);
                MainWindow = installerWindow;
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                installerWindow.Show();
                return;
            }

            bool isCreatorHost = string.Equals(Path.GetFileName(executablePath), "AO.exe", StringComparison.OrdinalIgnoreCase);
            if (!isCreatorHost)
            {
                string message = LocalizationService.Get("app.packageReadError", "Kurulum paketi açılırken gömülü içerik okunamadı.") + Environment.NewLine +
                                 LocalizationService.Get("app.reasonPrefix", "Neden: ") + (string.IsNullOrWhiteSpace(failureReason) ? LocalizationService.Get("app.unknownError", "Bilinmeyen hata") : failureReason) + Environment.NewLine + Environment.NewLine +
                                 LocalizationService.Get("app.solutionHeader", "Çözüm önerileri:") + Environment.NewLine +
                                 LocalizationService.Get("app.solution1", "- Dosyanın indirimi/kopyası bozuksa setup dosyasını yeniden oluşturun.") + Environment.NewLine +
                                 LocalizationService.Get("app.solution2", "- Setup dosyasını tek başına taşımak yerine aynı klasördeki gerekli dosyalarla birlikte kullanın.") + Environment.NewLine +
                                 LocalizationService.Get("app.solution3", "- Yönetici izniyle çalıştırmayı deneyin.");
                System.Windows.MessageBox.Show(message, LocalizationService.Get("app.packageErrorTitle", "AO Kurulum - Paket Hatası"), MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
                return;
            }

            LauncherWindow launcherWindow = new LauncherWindow();
            MainWindow = launcherWindow;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            launcherWindow.Show();
        }

        private void ShowSplashBeforeInstaller(InstallerConfiguration config, string baseDirectory)
        {
            if (config?.Splash == null || !config.Splash.Enabled)
                return;
            if (string.IsNullOrWhiteSpace(config.Splash.ImagePath))
                return;

            string splashPath = ResolveSplashPath(config.Splash.ImagePath, baseDirectory);
            if (string.IsNullOrWhiteSpace(splashPath))
                return;

            if (!TryLoadSplashBitmap(splashPath, out BitmapImage bitmap))
                return;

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

        private string ResolveSplashPath(string configuredPath, string baseDirectory)
        {
            if (string.IsNullOrWhiteSpace(configuredPath))
                return string.Empty;

            if (Path.IsPathRooted(configuredPath) && File.Exists(configuredPath))
                return configuredPath;

            string[] candidates =
            {
                Path.GetFullPath(Path.Combine(baseDirectory, configuredPath)),
                Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, configuredPath)),
                Path.GetFullPath(Path.Combine(Path.GetDirectoryName(System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty) ?? AppContext.BaseDirectory, configuredPath))
            };

            return candidates.FirstOrDefault(File.Exists) ?? string.Empty;
        }

        private bool TryLoadSplashBitmap(string splashPath, out BitmapImage bitmap)
        {
            bitmap = null;
            try
            {
                BitmapImage image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = new Uri(splashPath, UriKind.Absolute);
                image.EndInit();
                image.Freeze();
                bitmap = image;
                return true;
            }
            catch
            {
                return false;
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
    }
}
