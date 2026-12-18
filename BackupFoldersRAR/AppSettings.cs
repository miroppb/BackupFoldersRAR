using System;
using System.IO;
using System.Text.Json;

namespace BackupFoldersRAR
{
    /// <summary>
    /// Small user settings file stored in %LOCALAPPDATA%\BackupFoldersRAR.
    /// </summary>
    public sealed class AppSettings
    {
        public string RarPath { get; set; } = "";
        public string LastSourceFolder { get; set; } = "";
        public string LastBackupFolder { get; set; } = "";

        private static string SettingsDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "BackupFoldersRAR");
            }
        }

        public static string SettingsPath
        {
            get { return Path.Combine(SettingsDirectory, "settings.json"); }
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    AppSettings settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath));
                    if (settings != null)
                        return settings;
                }
            }
            catch
            {
                // Corrupt or unreadable settings are simply ignored.
            }

            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(SettingsDirectory);
                string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsPath, json);
            }
            catch
            {
                // Settings are a convenience; never fail an operation because of them.
            }
        }
    }
}
