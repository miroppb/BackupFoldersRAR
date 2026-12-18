using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BackupFoldersRAR
{
    /// <summary>
    /// Locates and runs the WinRAR command line tools.
    /// </summary>
    public static class RarTool
    {
        public const string RarExecutableName = "Rar.exe";

        /// <summary>
        /// Finds Rar.exe using (in order): an explicitly supplied path, the application
        /// folder, the WinRAR installation folders and the PATH environment variable.
        /// </summary>
        public static string FindRar(string preferredPath = null)
        {
            var candidates = new List<string>();

            if (!string.IsNullOrWhiteSpace(preferredPath))
            {
                string preferred = preferredPath.Trim('"');
                candidates.Add(Directory.Exists(preferred)
                    ? Path.Combine(preferred, RarExecutableName)
                    : preferred);
            }

            candidates.Add(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, RarExecutableName));

            foreach (string programFiles in GetProgramFilesFolders())
            {
                candidates.Add(Path.Combine(programFiles, "WinRAR", RarExecutableName));
                candidates.Add(Path.Combine(programFiles, "WinRAR", "UnRAR.exe"));
            }

            string pathVariable = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string folder in pathVariable.Split(Path.PathSeparator))
            {
                if (!string.IsNullOrWhiteSpace(folder))
                    candidates.Add(Path.Combine(folder.Trim(), RarExecutableName));
            }

            return candidates.FirstOrDefault(File.Exists);
        }

        private static IEnumerable<string> GetProgramFilesFolders()
        {
            var folders = new List<string>();

            string programW6432 = Environment.GetEnvironmentVariable("ProgramW6432");
            if (!string.IsNullOrWhiteSpace(programW6432))
                folders.Add(programW6432);

            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrWhiteSpace(programFiles))
                folders.Add(programFiles);

            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrWhiteSpace(programFilesX86))
                folders.Add(programFilesX86);

            return folders.Distinct(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Runs Rar.exe and streams its output. Arguments are passed through
        /// <see cref="ProcessStartInfo.ArgumentList"/>, so paths are quoted correctly.
        /// </summary>
        public static async Task<int> RunAsync(
            string rarPath,
            string workingDirectory,
            IEnumerable<string> arguments,
            Action<string> onOutput,
            CancellationToken cancellationToken)
        {
            var startInfo = new ProcessStartInfo(rarPath)
            {
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            foreach (string argument in arguments)
                startInfo.ArgumentList.Add(argument);

            using (var process = new Process { StartInfo = startInfo })
            {
                process.OutputDataReceived += (sender, e) =>
                {
                    if (e.Data != null && onOutput != null)
                        onOutput(e.Data);
                };
                process.ErrorDataReceived += (sender, e) =>
                {
                    if (e.Data != null && onOutput != null)
                        onOutput(e.Data);
                };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                using (cancellationToken.Register(() =>
                {
                    try
                    {
                        if (!process.HasExited)
                            process.Kill(true);
                    }
                    catch
                    {
                        // The process may have exited between the check and the kill.
                    }
                }))
                {
                    await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
                }

                // Drains the asynchronous output handlers before returning.
                process.WaitForExit();
                return process.ExitCode;
            }
        }
    }
}
