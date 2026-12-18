using Newtonsoft.Json;

namespace BackupFolderRobo
{
    /// <summary>
    /// Remembers the last backup folder so the next backup/restore starts there.
    /// </summary>
    public sealed class RoboSettings
    {
        public string LastDestinationRoot { get; set; } = "";

        private static string SettingsDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BackupFolderRobo");

        private static string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

        public static RoboSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    return JsonConvert.DeserializeObject<RoboSettings>(File.ReadAllText(SettingsPath))
                           ?? new RoboSettings();
                }
            }
            catch
            {
                // Ignore damaged settings.
            }

            return new RoboSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(SettingsDirectory);
                File.WriteAllText(SettingsPath, JsonConvert.SerializeObject(this, Formatting.Indented));
            }
            catch
            {
                // Settings are a convenience only.
            }
        }
    }
}
