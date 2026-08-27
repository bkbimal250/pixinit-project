using System.Windows;
using PIXINIT.SsdUtility.Settings;

namespace PIXINIT.SsdUtility
{
    public partial class FirstRunWindow : Window
    {
        private readonly UserSettingsService _settingsService;

        public FirstRunWindow(UserSettingsService settingsService)
        {
            InitializeComponent();
            _settingsService = settingsService;
        }

        private async void GetStartedButton_Click(object sender, RoutedEventArgs e)
        {
            GetStartedButton.IsEnabled = false;
            await _settingsService.MarkFirstRunCompletedAsync();
            DialogResult = true;
        }
    }
}
