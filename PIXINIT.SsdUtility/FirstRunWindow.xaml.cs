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
            Loaded += FirstRunWindow_Loaded;
        }

        private void FirstRunWindow_Loaded(object sender, RoutedEventArgs e)
        {
            MaxHeight = SystemParameters.WorkArea.Height - 32;
            MaxWidth = SystemParameters.WorkArea.Width - 32;

            if (Height > MaxHeight)
            {
                Height = MaxHeight;
            }

            if (Width > MaxWidth)
            {
                Width = MaxWidth;
            }
        }

        private async void GetStartedButton_Click(object sender, RoutedEventArgs e)
        {
            GetStartedButton.IsEnabled = false;
            await _settingsService.MarkFirstRunCompletedAsync();
            DialogResult = true;
        }
    }
}
