using System;
using System.IO;

namespace PIXINIT.SsdUtility.Settings
{
    public static class AppPaths
    {
        public static string RootDirectory =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PIXINIT",
                "SsdUtility");

        public static string DataDirectory => Path.Combine(RootDirectory, "data");

        public static string LogsDirectory => Path.Combine(RootDirectory, "logs");

        public static string SettingsDirectory => Path.Combine(RootDirectory, "settings");

        public static string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

        public static void EnsureUserDirectories()
        {
            Directory.CreateDirectory(DataDirectory);
            Directory.CreateDirectory(LogsDirectory);
            Directory.CreateDirectory(SettingsDirectory);
        }
    }
}
