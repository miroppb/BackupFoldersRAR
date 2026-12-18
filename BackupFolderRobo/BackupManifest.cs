using Newtonsoft.Json;

namespace BackupFolderRobo
{
    public sealed class BackupEntry
    {
        public string SourcePath { get; set; } = "";
        public string RelativePath { get; set; } = "";
        public DateTimeOffset LastBackupUtc { get; set; }
    }

    /// <summary>
    /// Stored next to the copied folders so they can be restored to their
    /// original locations later.
    /// </summary>
    public sealed class BackupManifest
    {
        public const string FileName = "backup-manifest.json";

        public int Version { get; set; } = 1;
        public string MachineName { get; set; } = Environment.MachineName;
        public DateTimeOffset UpdatedUtc { get; set; }
        public List<BackupEntry> Entries { get; set; } = new List<BackupEntry>();

        public static string GetPath(string machineRoot)
        {
            return Path.Combine(machineRoot, FileName);
        }

        public static BackupManifest Load(string machineRoot)
        {
            try
            {
                string path = GetPath(machineRoot);
                if (File.Exists(path))
                {
                    BackupManifest? manifest = JsonConvert.DeserializeObject<BackupManifest>(File.ReadAllText(path));
                    if (manifest != null)
                    {
                        if (manifest.Entries == null)
                            manifest.Entries = new List<BackupEntry>();
                        return manifest;
                    }
                }
            }
            catch
            {
                // A damaged manifest is replaced by a fresh one.
            }

            return new BackupManifest
            {
                MachineName = Path.GetFileName(
                    machineRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            };
        }

        public void Save(string machineRoot)
        {
            UpdatedUtc = DateTimeOffset.UtcNow;
            Directory.CreateDirectory(machineRoot);
            File.WriteAllText(GetPath(machineRoot), JsonConvert.SerializeObject(this, Formatting.Indented));
        }

        public BackupEntry Upsert(string sourcePath, string relativePath)
        {
            BackupEntry? entry = Entries.FirstOrDefault(e =>
                string.Equals(e.SourcePath, sourcePath, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(e.RelativePath, relativePath, StringComparison.OrdinalIgnoreCase));

            if (entry == null)
            {
                entry = new BackupEntry { SourcePath = sourcePath, RelativePath = relativePath };
                Entries.Add(entry);
            }

            entry.LastBackupUtc = DateTimeOffset.UtcNow;
            return entry;
        }
    }
}
