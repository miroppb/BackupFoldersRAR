using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BackupFoldersRAR
{
    public sealed class BackupResult
    {
        public bool Success { get; set; }
        public int ExitCode { get; set; }
        public string Message { get; set; } = "";
        public int ItemCount { get; set; }
    }

    public sealed class RestoreResult
    {
        public bool Success { get; set; }
        public bool Warning { get; set; }
        public int ExitCode { get; set; }
        public string Message { get; set; } = "";
    }

    /// <summary>
    /// Creates and restores RAR archives.
    ///
    /// Archive layout: paths are stored relative to the folder that was being
    /// browsed, e.g. backing up "C:\Users\me\Documents\a.txt" from
    /// "C:\Users\me\Documents" stores "a.txt". Restoring into the same folder
    /// therefore puts everything back exactly where it came from.
    /// </summary>
    public sealed class BackupService
    {
        public string RarPath { get; }

        public BackupService(string rarPath)
        {
            RarPath = rarPath;
        }

        public static bool IsSuccessExitCode(int exitCode)
        {
            return exitCode == 0 || exitCode == 1;
        }

        public static string DescribeExitCode(int exitCode)
        {
            switch (exitCode)
            {
                case 0: return "Success.";
                case 1: return "Success with warnings (some files may have been skipped).";
                case 2: return "A fatal error occurred.";
                case 3: return "Checksum (CRC) error - the archive or an extracted file is damaged.";
                case 4: return "Attempted to modify a locked archive.";
                case 5: return "Could not write to the destination (disk full or access denied).";
                case 6: return "Could not open a file.";
                case 7: return "Invalid command line.";
                case 8: return "Not enough memory.";
                case 9: return "Could not create the archive.";
                case 10: return "No matching files were found in the archive.";
                case 11: return "Wrong password.";
                default: return "Unknown RAR error (" + exitCode + ").";
            }
        }

        public async Task<BackupResult> CreateArchiveAsync(
            string sourceRoot,
            IReadOnlyCollection<string> items,
            string archivePath,
            Action<string> log,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(RarPath) || !File.Exists(RarPath))
                return new BackupResult { Message = "Rar.exe was not found." };

            if (items == null || items.Count == 0)
                return new BackupResult { Message = "Nothing was selected." };

            string root = Path.GetFullPath(sourceRoot);
            if (!Directory.Exists(root))
                return new BackupResult { Message = "The source folder does not exist: " + root };

            var fullItems = items.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var relativeItems = new List<string>();
            foreach (string item in fullItems)
            {
                if (!IsUnder(item, root) || string.Equals(
                        item.TrimEnd(Path.DirectorySeparatorChar),
                        root.TrimEnd(Path.DirectorySeparatorChar),
                        StringComparison.OrdinalIgnoreCase))
                {
                    return new BackupResult
                    {
                        Message = "The selected item is not inside the source folder:\n" + item
                    };
                }

                relativeItems.Add(Path.GetRelativePath(root, item));
            }

            string archiveFullPath = Path.GetFullPath(archivePath);
            string archiveFolder = Path.GetDirectoryName(archiveFullPath);
            if (string.IsNullOrEmpty(archiveFolder))
                return new BackupResult { Message = "The archive location is invalid." };

            if (IsUnder(archiveFullPath, root))
                return new BackupResult { Message = "Save the archive outside the folder that is being backed up." };

            Directory.CreateDirectory(archiveFolder);

            if (File.Exists(archiveFullPath))
            {
                try
                {
                    File.Delete(archiveFullPath);
                }
                catch (Exception ex)
                {
                    return new BackupResult { Message = "Could not overwrite the existing archive: " + ex.Message };
                }
            }

            string temporaryFolder = CreateTemporaryFolder();
            try
            {
                string listPath = Path.Combine(temporaryFolder, "files.txt");
                File.WriteAllLines(listPath, relativeItems, new UTF8Encoding(false));

                var manifest = new RestoreManifest
                {
                    SourceRoot = root,
                    MachineName = Environment.MachineName,
                    CreatedUtc = DateTimeOffset.UtcNow,
                    Items = relativeItems
                };
                string manifestPath = Path.Combine(temporaryFolder, RestoreManifest.FileName);
                File.WriteAllText(manifestPath, manifest.ToJson(), new UTF8Encoding(false));

                log?.Invoke("Archiving " + relativeItems.Count + " item(s) from " + root);
                int exitCode = await RarTool.RunAsync(
                    RarPath,
                    root,
                    new[] { "a", "-m0", archiveFullPath, "@" + listPath },
                    log,
                    cancellationToken).ConfigureAwait(false);

                if (!IsSuccessExitCode(exitCode))
                {
                    return new BackupResult
                    {
                        ExitCode = exitCode,
                        Message = DescribeExitCode(exitCode)
                    };
                }

                // Store the restore information inside the archive itself, so a
                // restore after a Windows reinstall still knows where things belong.
                int manifestExitCode = await RarTool.RunAsync(
                    RarPath,
                    temporaryFolder,
                    new[] { "a", "-m0", archiveFullPath, RestoreManifest.FileName },
                    log,
                    cancellationToken).ConfigureAwait(false);

                if (!IsSuccessExitCode(manifestExitCode))
                {
                    return new BackupResult
                    {
                        ExitCode = manifestExitCode,
                        Message = "The archive was created, but the restore information could not be added: "
                                  + DescribeExitCode(manifestExitCode)
                    };
                }

                return new BackupResult
                {
                    Success = true,
                    ExitCode = exitCode,
                    ItemCount = relativeItems.Count,
                    Message = exitCode == 1
                        ? "Archive created with warnings."
                        : "Archive created successfully."
                };
            }
            finally
            {
                TryDeleteDirectory(temporaryFolder);
            }
        }

        /// <summary>
        /// Reads the restore manifest embedded in an archive, or returns null when
        /// the archive does not contain one (for example an older backup).
        /// </summary>
        public async Task<RestoreManifest> ReadManifestAsync(
            string archivePath,
            Action<string> log,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(RarPath) || !File.Exists(RarPath))
                return null;

            if (!File.Exists(archivePath))
                return null;

            string temporaryFolder = CreateTemporaryFolder();
            try
            {
                int exitCode = await RarTool.RunAsync(
                    RarPath,
                    temporaryFolder,
                    new[] { "x", "-y", "-inul", archivePath, RestoreManifest.FileName },
                    log,
                    cancellationToken).ConfigureAwait(false);

                if (exitCode != 0 && exitCode != 1)
                    return null;

                string manifestPath = Path.Combine(temporaryFolder, RestoreManifest.FileName);
                if (!File.Exists(manifestPath))
                    return null;

                return RestoreManifest.FromJson(File.ReadAllText(manifestPath));
            }
            finally
            {
                TryDeleteDirectory(temporaryFolder);
            }
        }

        public async Task<RestoreResult> RestoreAsync(
            string archivePath,
            string destinationRoot,
            bool overwrite,
            Action<string> log,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(RarPath) || !File.Exists(RarPath))
                return new RestoreResult { Message = "Rar.exe was not found." };

            if (!File.Exists(archivePath))
                return new RestoreResult { Message = "The archive does not exist: " + archivePath };

            string destination = Path.GetFullPath(destinationRoot);
            Directory.CreateDirectory(destination);

            var arguments = new List<string>
            {
                "x",
                "-y",
                "-kb",
                overwrite ? "-o+" : "-o-",
                "-x" + RestoreManifest.FileName,
                archivePath,
                destination.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar
            };

            log?.Invoke("Extracting to " + destination);
            int exitCode = await RarTool.RunAsync(
                RarPath,
                destination,
                arguments,
                log,
                cancellationToken).ConfigureAwait(false);

            return new RestoreResult
            {
                Success = exitCode == 0,
                Warning = exitCode == 1 || exitCode == 3,
                ExitCode = exitCode,
                Message = DescribeExitCode(exitCode)
            };
        }

        public static bool IsUnder(string path, string root)
        {
            string normalizedPath = Path.GetFullPath(path)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            string normalizedRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            return normalizedPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
        }

        private static string CreateTemporaryFolder()
        {
            string folder = Path.Combine(
                Path.GetTempPath(),
                "BackupFoldersRAR",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static void TryDeleteDirectory(string folder)
        {
            try
            {
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
            catch
            {
                // A leftover temp folder is harmless.
            }
        }
    }
}
