namespace BackupFolderRobo
{
    /// <summary>
    /// Maps an absolute source path to a path inside the backup folder and back.
    ///
    /// "C:\Users\me\Desktop" becomes "&lt;backup root&gt;\&lt;machine&gt;\C\Users\me\Desktop".
    /// Mirroring the original path means a backup can also be restored by hand
    /// with Explorer, even if this program is no longer available.
    /// </summary>
    public static class BackupPathMapper
    {
        public static string ToRelativeBackupPath(string sourcePath)
        {
            string fullPath = Path.GetFullPath(sourcePath);
            string root = Path.GetPathRoot(fullPath) ?? "";

            if (root.Length >= 2 && root[1] == ':')
            {
                string drive = char.ToUpperInvariant(root[0]).ToString();
                string rest = fullPath.Substring(root.Length)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return rest.Length == 0 ? drive : Path.Combine(drive, rest);
            }

            fullPath = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            // UNC paths and anything unusual: keep a readable, sanitized path.
            return Path.Combine("_external", Sanitize(fullPath.TrimStart('\\')));
        }

        public static string? ToOriginalPath(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return null;

            string[] parts = relativePath.Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0)
                return null;

            if (parts[0].Length == 1 && char.IsLetter(parts[0][0]))
            {
                string rest = string.Join(Path.DirectorySeparatorChar.ToString(), parts.Skip(1));
                return parts[0].ToUpperInvariant() + ":\\" + rest;
            }

            return null;
        }

        public static string ToAlternateRootPath(string alternateRoot, string sourcePath)
        {
            string fullPath = Path.GetFullPath(sourcePath);
            string root = Path.GetPathRoot(fullPath) ?? "";
            string drive = root.Length >= 2 && root[1] == ':'
                ? char.ToUpperInvariant(root[0]).ToString()
                : "external";
            string rest = fullPath.Substring(root.Length);

            return Path.Combine(alternateRoot, drive, rest);
        }

        /// <summary>True when <paramref name="path"/> is <paramref name="root"/> or inside it.</summary>
        public static bool IsSameOrInside(string path, string root)
        {
            string normalizedPath = Path.GetFullPath(path)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            string normalizedRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            return normalizedPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
        }

        private static string Sanitize(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            var builder = new System.Text.StringBuilder(name.Length);
            foreach (char c in name)
                builder.Append(invalid.Contains(c) ? '_' : c);

            return builder.ToString().Trim('_');
        }
    }
}
