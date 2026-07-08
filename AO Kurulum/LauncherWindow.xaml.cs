using System.Windows;

namespace AOKurulum
{
    public partial class LauncherWindow : Window
    {
        public LauncherWindow()
        {
            InitializeComponent();
            ApplyLocalizedText();
        }

        private void ApplyLocalizedText()
        {
            Title = LocalizationService.Get("launcher.windowTitle", "AO Kurulum Başlatıcı");
            launcherTitleText.Text = LocalizationService.Get("launcher.title", "AO Kurulum Başlatıcı");
            installerModeButton.Content = LocalizationService.Get("launcher.installerModeButton", "Kurulum Modu");
            creatorModeButton.Content = LocalizationService.Get("launcher.creatorModeButton", "Kurulum Oluşturucu Modu");
            exitButton.Content = LocalizationService.Get("launcher.exitButton", "Çıkış");
        }

        private void OpenInstaller_Click(object sender, RoutedEventArgs e)
        {
            MainWindow window = new MainWindow();
            Application.Current.MainWindow = window;
            window.Show();
            Close();
        }

        private void OpenCreator_Click(object sender, RoutedEventArgs e)
        {
            CreatorWindow window = new CreatorWindow();
            Application.Current.MainWindow = window;
            window.Show();
            Close();
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }
    }
}
