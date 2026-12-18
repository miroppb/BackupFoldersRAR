using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BackupFoldersRAR
{
    /// <summary>
    /// The text mode that is started when the program is launched with an argument.
    /// Useful on a fresh Windows install where WinForms may not be available yet.
    /// </summary>
    public static class ConsoleMenu
    {
        public static int Run()
        {
            AppSettings settings = AppSettings.Load();
            string rarPath = RarTool.FindRar(settings.RarPath);
            string currentFolder = Directory.Exists(settings.LastSourceFolder)
                ? settings.LastSourceFolder
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string backupRoot = Directory.Exists(settings.LastBackupFolder)
                ? settings.LastBackupFolder
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups");

            while (true)
            {
                Console.WriteLine();
                Console.WriteLine("Backup console");
                Console.WriteLine("  Current folder : " + currentFolder);
                Console.WriteLine("  Backup folder  : " + backupRoot);
                Console.WriteLine("  WinRAR         : " + (string.IsNullOrEmpty(rarPath) ? "not found" : rarPath));
                Console.WriteLine();
                Console.WriteLine("  1. Change folder");
                Console.WriteLine("  2. List folder contents");
                Console.WriteLine("  3. Backup folder to the backup folder");
                Console.WriteLine("  4. Restore a backup");
                Console.WriteLine("  5. Change backup folder");
                Console.WriteLine("  0. Exit");
                Console.Write("Choice: ");

                string choice = Console.ReadLine();
                if (choice == null)
                    return 0;

                switch (choice.Trim())
                {
                    case "1":
                        currentFolder = AskForFolder("Folder to work with", currentFolder);
                        settings.LastSourceFolder = currentFolder;
                        settings.Save();
                        break;

                    case "2":
                        ListFolder(currentFolder);
                        break;

                    case "3":
                        rarPath = EnsureRar(rarPath, settings);
                        if (!string.IsNullOrEmpty(rarPath))
                            BackupFolder(rarPath, currentFolder, backupRoot, settings);
                        break;

                    case "4":
                        rarPath = EnsureRar(rarPath, settings);
                        if (!string.IsNullOrEmpty(rarPath))
                            RestoreBackup(rarPath, backupRoot);
                        break;

                    case "5":
                        backupRoot = AskForFolder("Backup folder", backupRoot);
                        settings.LastBackupFolder = backupRoot;
                        settings.Save();
                        break;

                    case "0":
                        return 0;

                    default:
                        Console.WriteLine("Unknown choice.");
                        break;
                }
            }
        }

        private static string EnsureRar(string rarPath, AppSettings settings)
        {
            if (!string.IsNullOrEmpty(rarPath) && File.Exists(rarPath))
                return rarPath;

            Console.Write("Rar.exe was not found. Enter its full path (or leave empty to cancel): ");
            string entered = (Console.ReadLine() ?? "").Trim().Trim('"');
            if (entered.Length > 0 && File.Exists(entered))
            {
                settings.RarPath = entered;
                settings.Save();
                return entered;
            }

            Console.WriteLine("No Rar.exe available.");
            return null;
        }

        private static string AskForFolder(string prompt, string current)
        {
            Console.Write(prompt + " [" + current + "]: ");
            string entered = (Console.ReadLine() ?? "").Trim().Trim('"');
            if (entered.Length == 0)
                return current;

            if (!Directory.Exists(entered))
                Console.WriteLine("That folder does not exist, keeping " + current);

            return Directory.Exists(entered) ? Path.GetFullPath(entered) : current;
        }

        private static void ListFolder(string folder)
        {
            if (!Directory.Exists(folder))
            {
                Console.WriteLine("Folder does not exist: " + folder);
                return;
            }

            Console.WriteLine("Contents of " + folder);
            foreach (string directory in Directory.GetDirectories(folder).OrderBy(d => d))
                Console.WriteLine("  [DIR]  " + Path.GetFileName(directory));

            foreach (string file in Directory.GetFiles(folder).OrderBy(f => f))
            {
                var info = new FileInfo(file);
                Console.WriteLine("  " + FormatSize(info.Length).PadLeft(9) + "  " + info.Name);
            }
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024L * 1024 * 1024)
                return (bytes / 1024.0 / 1024.0 / 1024.0).ToString("0.0") + " GB";
            if (bytes >= 1024L * 1024)
                return (bytes / 1024.0 / 1024.0).ToString("0.0") + " MB";
            if (bytes >= 1024)
                return (bytes / 1024.0).ToString("0.0") + " KB";
            return bytes + " B";
        }

        private static void BackupFolder(string rarPath, string folder, string backupRoot, AppSettings settings)
        {
            if (!Directory.Exists(folder))
            {
                Console.WriteLine("Folder does not exist: " + folder);
                return;
            }

            string trimmedFolder = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string parent = Path.GetDirectoryName(trimmedFolder);

            string sourceRoot;
            List<string> items;
            if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
            {
                sourceRoot = parent;
                items = new List<string> { trimmedFolder };
            }
            else
            {
                // Drive root (or similar): back up the entries inside it.
                sourceRoot = folder;
                items = Directory.GetFileSystemEntries(folder).ToList();
            }

            if (items.Count == 0)
            {
                Console.WriteLine("The folder is empty; nothing to back up.");
                return;
            }

            string name = Path.GetFileName(trimmedFolder);
            if (string.IsNullOrEmpty(name))
                name = trimmedFolder.Replace(":", "").Replace("\\", "").Replace("/", "");

            Directory.CreateDirectory(backupRoot);
            string archivePath = Path.Combine(
                backupRoot,
                name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".rar");

            Console.WriteLine("Backing up " + folder + " to " + archivePath);
            Console.Write("Continue? y/n: ");
            if ((Console.ReadLine() ?? "").Trim().ToLowerInvariant() != "y")
                return;

            try
            {
                var service = new BackupService(rarPath);
                BackupResult result = service
                    .CreateArchiveAsync(sourceRoot, items, archivePath, Console.WriteLine, System.Threading.CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();

                Console.WriteLine(result.Success
                    ? result.Message + " Archive: " + archivePath
                    : "Backup failed: " + result.Message);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Backup failed: " + ex.Message);
            }
        }

        private static void RestoreBackup(string rarPath, string backupRoot)
        {
            if (!Directory.Exists(backupRoot))
            {
                Console.WriteLine("Backup folder does not exist: " + backupRoot);
                return;
            }

            var archives = new DirectoryInfo(backupRoot)
                .GetFiles("*.rar")
                .OrderByDescending(f => f.LastWriteTime)
                .ToList();

            if (archives.Count == 0)
            {
                Console.WriteLine("No .rar backups found in " + backupRoot);
                return;
            }

            Console.WriteLine("Available backups:");
            for (int i = 0; i < archives.Count; i++)
            {
                Console.WriteLine(
                    "  " + (i + 1) + ". " + archives[i].Name
                    + "  (" + FormatSize(archives[i].Length) + ", "
                    + archives[i].LastWriteTime.ToString("g") + ")");
            }

            Console.Write("Number to restore (0 to cancel): ");
            if (!int.TryParse((Console.ReadLine() ?? "").Trim(), out int index)
                || index <= 0 || index > archives.Count)
            {
                return;
            }

            string archivePath = archives[index - 1].FullName;
            var service = new BackupService(rarPath);

            Console.WriteLine("Reading archive information...");
            RestoreManifest manifest = service
                .ReadManifestAsync(archivePath, null, System.Threading.CancellationToken.None)
                .GetAwaiter()
                .GetResult();

            string suggestedDestination = "";
            if (manifest != null && !string.IsNullOrWhiteSpace(manifest.SourceRoot))
            {
                suggestedDestination = manifest.SourceRoot;
                Console.WriteLine("  Original location : " + manifest.SourceRoot);
                Console.WriteLine("  Archived items    : " + manifest.Items.Count);
                Console.WriteLine("  Created           : " + manifest.CreatedUtc.ToLocalTime().ToString("g"));
            }
            else
            {
                Console.WriteLine("  This archive has no restore information (created by an older version).");
            }

            Console.Write("Destination folder [" + suggestedDestination + "]: ");
            string entered = (Console.ReadLine() ?? "").Trim().Trim('"');
            string destination = entered.Length > 0 ? entered : suggestedDestination;
            if (string.IsNullOrWhiteSpace(destination))
            {
                Console.WriteLine("A destination folder is required.");
                return;
            }

            Console.Write("Overwrite existing files? y/N: ");
            bool overwrite = (Console.ReadLine() ?? "").Trim().ToLowerInvariant() == "y";

            try
            {
                RestoreResult result = service
                    .RestoreAsync(archivePath, destination, overwrite, Console.WriteLine, System.Threading.CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();

                Console.WriteLine(result.Success || result.Warning
                    ? "Restore finished: " + result.Message
                    : "Restore failed: " + result.Message);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Restore failed: " + ex.Message);
            }
        }
    }
}
