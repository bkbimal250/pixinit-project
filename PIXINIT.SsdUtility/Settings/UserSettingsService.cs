using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace PIXINIT.SsdUtility.Settings
{
    public sealed class UserSettingsService
    {
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true
        };

        public async Task<UserSettings> LoadAsync()
        {
            try
            {
                AppPaths.EnsureUserDirectories();

                if (!File.Exists(AppPaths.SettingsPath))
                {
                    return new UserSettings();
                }

                await using FileStream stream = File.OpenRead(AppPaths.SettingsPath);
                return await JsonSerializer.DeserializeAsync<UserSettings>(stream) ?? new UserSettings();
            }
            catch
            {
                return new UserSettings();
            }
        }

        public async Task SaveAsync(UserSettings settings)
        {
            AppPaths.EnsureUserDirectories();
            string tempPath = $"{AppPaths.SettingsPath}.tmp";

            await using (FileStream stream = File.Create(tempPath))
            {
                await JsonSerializer.SerializeAsync(stream, settings, SerializerOptions);
            }

            if (File.Exists(AppPaths.SettingsPath))
            {
                File.Replace(tempPath, AppPaths.SettingsPath, null);
            }
            else
            {
                File.Move(tempPath, AppPaths.SettingsPath);
            }
        }

        public async Task MarkFirstRunCompletedAsync(string? termsVersion = null)
        {
            UserSettings settings = await LoadAsync();
            settings.FirstRunCompleted = true;

            if (!string.IsNullOrWhiteSpace(termsVersion))
            {
                settings.TermsVersionAccepted = termsVersion;
                settings.AcceptedAt = DateTimeOffset.UtcNow;
            }

            await SaveAsync(settings);
        }
    }
}
