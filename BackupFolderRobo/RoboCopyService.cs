using System.Diagnostics;

namespace BackupFolderRobo
{
    public static class RoboCopyService
    {
        /// <summary>
        /// Runs robocopy and streams its output. Robocopy exit codes below 8
        /// mean success (bit flags describing what changed).
        /// </summary>
        public static async Task<int> RunAsync(
            string source,
            string destination,
            string workingDirectory,
            IReadOnlyList<string> options,
            Action<string>? onOutput,
            CancellationToken cancellationToken)
        {
            var startInfo = new ProcessStartInfo(FindRobocopy())
            {
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            startInfo.ArgumentList.Add(source);
            startInfo.ArgumentList.Add(destination);
            foreach (string option in options)
                startInfo.ArgumentList.Add(option);

            using var process = new Process { StartInfo = startInfo };
            process.OutputDataReceived += (sender, e) =>
            {
                if (e.Data != null)
                    onOutput?.Invoke(e.Data);
            };
            process.ErrorDataReceived += (sender, e) =>
            {
                if (e.Data != null)
                    onOutput?.Invoke(e.Data);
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

            process.WaitForExit();
            return process.ExitCode;
        }

        public static bool IsFailure(int exitCode)
        {
            return exitCode >= 8;
        }

        public static string DescribeExitCode(int exitCode)
        {
            if (exitCode == 0)
                return "No changes were needed.";
            if (exitCode < 8)
                return "Success (" + exitCode + ").";
            if (exitCode == 8)
                return "Some files or folders could not be copied (8).";
            if (exitCode >= 16)
                return "Serious error, nothing usable was copied (" + exitCode + ").";

            return "Copy finished with errors (" + exitCode + ").";
        }

        public static string FindRobocopy()
        {
            string systemFolder = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string candidate = Path.Combine(systemFolder, "Robocopy.exe");
            return File.Exists(candidate) ? candidate : "robocopy";
        }
    }
}
