using System;
using System.Collections.Generic;
using System.Text.Json;

namespace BackupFoldersRAR
{
    /// <summary>
    /// Describes what is inside an archive so it can be restored without guessing.
    /// A copy is stored inside every archive as <see cref="FileName"/>.
    /// </summary>
    public sealed class RestoreManifest
    {
        public const string FileName = "_backup_manifest.json";

        public int Version { get; set; } = 1;
        public string SourceRoot { get; set; } = "";
        public string MachineName { get; set; } = "";
        public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
        public List<string> Items { get; set; } = new List<string>();

        public string ToJson()
        {
            return JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        }

        public static RestoreManifest FromJson(string json)
        {
            try
            {
                RestoreManifest manifest = JsonSerializer.Deserialize<RestoreManifest>(json);
                if (manifest == null)
                    return null;

                manifest.SourceRoot ??= "";
                manifest.MachineName ??= "";
                manifest.Items ??= new List<string>();
                return manifest;
            }
            catch
            {
                return null;
            }
        }
    }
}
