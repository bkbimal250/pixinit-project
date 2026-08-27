using System;
using System.Windows;
using PIXINIT.SsdUtility.Settings;

namespace PIXINIT.SsdUtility
{
    public partial class App : Application
    {
        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            AppPaths.EnsureUserDirectories();

            var settingsService = new UserSettingsService();
            UserSettings settings = await settingsService.LoadAsync();

            if (e.Args.Length == 1 && e.Args[0].Equals("--reset-first-run", StringComparison.OrdinalIgnoreCase))
            {
                settings.FirstRunCompleted = false;
                settings.TermsVersionAccepted = null;
                settings.AcceptedAt = null;
                await settingsService.SaveAsync(settings);
            }

            if (!settings.FirstRunCompleted)
            {
                var welcomeWindow = new FirstRunWindow(settingsService);
                bool? accepted = welcomeWindow.ShowDialog();

                if (accepted != true)
                {
                    Shutdown();
                    return;
                }
            }

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            mainWindow.Show();
        }
    }
}
