using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using PIXINIT.SsdUtility.Services;

namespace PIXINIT.SsdUtility
{
    public partial class AboutWindow : Window
    {
        public AboutWindow()
        {
            InitializeComponent();
            ProductNameText.Text = ApplicationInfo.ProductName;
            VersionText.Text = $"Version {ApplicationInfo.Version}";
            TaglineText.Text = ApplicationInfo.ProductTagline;
            TermsText.Text = $"Terms Version {ApplicationInfo.TermsVersion}";
        }

        private void TermsButton_Click(object sender, RoutedEventArgs e) =>
            OpenBundledDocument("PIXINIT-Terms-v1.0.txt");

        private void PrivacyButton_Click(object sender, RoutedEventArgs e) =>
            OpenBundledDocument("PIXINIT-Privacy-v1.0.txt");

        private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

        private static void OpenBundledDocument(string fileName)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Legal", fileName);

            if (!File.Exists(path))
            {
                MessageBox.Show(
                    "The document is not available in this installation.",
                    ApplicationInfo.ProductName,
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
    }
}
