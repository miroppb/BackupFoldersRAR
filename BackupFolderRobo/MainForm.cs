using Newtonsoft.Json;

namespace BackupFolderRobo
{
    public partial class MainForm : Form
    {
        private readonly List<string> defaultFolders = new List<string>
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            Environment.GetFolderPath(Environment.SpecialFolder.Favorites)
        };

        private readonly List<FailedCopy> failedCopies = new List<FailedCopy>();
        private CancellationTokenSource? cancellation;
        private bool busy;

        private static string DataDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BackupFolderRobo");

        private static string FailedCopiesPath => Path.Combine(DataDirectory, "failed-copies.json");

        public MainForm()
        {
            InitializeComponent();
            LoadFailedCopies();
            UpdateFailedButton();
            AppendLog("Select folders, then click Copy to Destination.");
        }

        private void btnScanDefaults_Click(object sender, EventArgs e)
        {
            checkedListBoxFiles.Items.Clear();
            foreach (string folder in defaultFolders.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (Directory.Exists(folder))
                    checkedListBoxFiles.Items.Add(folder, true);
            }
        }

        private void chkSelectAll_CheckedChanged(object sender, EventArgs e)
        {
            for (int i = 0; i < checkedListBoxFiles.Items.Count; i++)
                checkedListBoxFiles.SetItemChecked(i, chkSelectAll.Checked);
        }

        private void btnAddFolder_Click(object sender, EventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select a folder to back up";
                dialog.ShowNewFolderButton = false;

                if (dialog.ShowDialog(this) == DialogResult.OK &&
                    !checkedListBoxFiles.Items.Contains(dialog.SelectedPath))
                {
                    checkedListBoxFiles.Items.Add(dialog.SelectedPath, true);
                }
            }
        }

        private async void btnCopy_Click(object sender, EventArgs e)
        {
            if (busy)
                return;

            List<string> selectedItems = checkedListBoxFiles.CheckedItems.Cast<string>().ToList();
            if (selectedItems.Count == 0)
            {
                MessageBox.Show(this, "Select at least one folder to back up.",
                    "Backup", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string destinationRoot;
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select the backup destination folder";
                dialog.UseDescriptionForTitle = true;
                dialog.ShowNewFolderButton = true;

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                destinationRoot = dialog.SelectedPath;
            }

            RoboSettings settings = RoboSettings.Load();
            settings.LastDestinationRoot = destinationRoot;
            settings.Save();

            string machineRoot = Path.Combine(destinationRoot, Environment.MachineName);

            foreach (string source in selectedItems)
            {
                if (BackupPathMapper.IsSameOrInside(machineRoot, source))
                {
                    MessageBox.Show(this,
                        "The backup destination would be inside the source folder:\n\n" + source,
                        "Backup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            List<string> sources = RemoveNestedSelections(selectedItems);
            if (sources.Count != selectedItems.Count)
                AppendLog("Skipped " + (selectedItems.Count - sources.Count) + " folder(s) that are inside another selected folder.");

            await RunOperationAsync(async cancellationToken =>
            {
                Directory.CreateDirectory(machineRoot);
                BackupManifest manifest = BackupManifest.Load(machineRoot);

                progressBar.Minimum = 0;
                progressBar.Maximum = sources.Count;
                progressBar.Value = 0;

                int succeeded = 0;
                int failed = 0;

                foreach (string source in sources)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!Directory.Exists(source))
                    {
                        AppendLog("Skipped (does not exist): " + source);
                        progressBar.Value++;
                        continue;
                    }

                    string relativePath = BackupPathMapper.ToRelativeBackupPath(source);
                    string destinationPath = Path.Combine(machineRoot, relativePath);

                    AppendLog("Copying " + source);
                    int exitCode = await RoboCopyService.RunAsync(
                        source,
                        destinationPath,
                        machineRoot,
                        BuildCopyOptions(),
                        AppendLog,
                        cancellationToken);

                    if (RoboCopyService.IsFailure(exitCode))
                    {
                        failed++;
                        RecordFailure(source, destinationPath, machineRoot, relativePath,
                            RoboCopyService.DescribeExitCode(exitCode));
                        AppendLog("FAILED: " + source + " - " + RoboCopyService.DescribeExitCode(exitCode));
                    }
                    else
                    {
                        succeeded++;
                        manifest.Upsert(source, relativePath);
                        manifest.Save(machineRoot);
                        AppendLog("OK: " + source);
                    }

                    SaveFailedCopies();
                    progressBar.Value++;
                }

                UpdateFailedButton();

                MessageBox.Show(this,
                    "Backup finished.\n\nSucceeded: " + succeeded + "\nFailed: " + failed +
                    (failed > 0 ? "\n\nUse \"Resume Failed Copies\" to retry." : ""),
                    "Backup", MessageBoxButtons.OK,
                    failed > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            });
        }

        private List<string> BuildCopyOptions()
        {
            var options = new List<string>
            {
                "/E",          // include empty folders
                "/ZB",         // restartable mode, fall back to backup mode
                "/COPY:DAT",   // data, attributes, timestamps
                "/DCOPY:DAT",  // the same for folders
                "/XJ",         // skip junction points (avoids loops)
                "/NP", "/NFL", "/NDL",
                "/LOG+:robocopy.log"
            };

            if (chkCopyAcls.Checked)
                options.Add("/SEC");

            options.Add(chkRetry.Checked ? "/R:1" : "/R:0");
            options.Add(chkRetry.Checked ? "/W:1" : "/W:0");
            return options;
        }

        private static List<string> RemoveNestedSelections(IEnumerable<string> paths)
        {
            var result = new List<string>();
            foreach (string path in paths
                         .Select(Path.GetFullPath)
                         .Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(p => p.Length))
            {
                if (!result.Any(parent => BackupPathMapper.IsSameOrInside(path, parent)))
                    result.Add(path);
            }

            return result;
        }

        private async void btnResumeFailed_Click(object sender, EventArgs e)
        {
            if (busy)
                return;

            if (failedCopies.Count == 0)
            {
                MessageBox.Show(this, "There are no failed copies to retry.",
                    "Resume", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string? fallbackDestinationRoot = null;
            if (failedCopies.Any(f => string.IsNullOrEmpty(f.DestinationPath) || string.IsNullOrEmpty(f.MachineRoot)))
            {
                using (var dialog = new FolderBrowserDialog())
                {
                    dialog.Description = "Select the backup destination for the older failed entries";
                    dialog.UseDescriptionForTitle = true;

                    if (dialog.ShowDialog(this) != DialogResult.OK)
                        return;

                    fallbackDestinationRoot = dialog.SelectedPath;
                }
            }

            List<FailedCopy> toRetry = failedCopies.ToList();

            await RunOperationAsync(async cancellationToken =>
            {
                progressBar.Minimum = 0;
                progressBar.Maximum = toRetry.Count;
                progressBar.Value = 0;

                int remaining = 0;

                foreach (FailedCopy failed in toRetry)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!Directory.Exists(failed.SourcePath))
                    {
                        AppendLog("Removed (source no longer exists): " + failed.SourcePath);
                        failedCopies.Remove(failed);
                        SaveFailedCopies();
                        progressBar.Value++;
                        continue;
                    }

                    string machineRoot = failed.MachineRoot;
                    string relativePath = failed.RelativePath;
                    string destinationPath = failed.DestinationPath;

                    if (string.IsNullOrEmpty(machineRoot) || string.IsNullOrEmpty(destinationPath))
                    {
                        machineRoot = Path.Combine(fallbackDestinationRoot!, Environment.MachineName);
                        relativePath = BackupPathMapper.ToRelativeBackupPath(failed.SourcePath);
                        destinationPath = Path.Combine(machineRoot, relativePath);
                    }

                    AppendLog("Retrying " + failed.SourcePath);
                    int exitCode = await RoboCopyService.RunAsync(
                        failed.SourcePath,
                        destinationPath,
                        machineRoot,
                        BuildCopyOptions(),
                        AppendLog,
                        cancellationToken);

                    if (RoboCopyService.IsFailure(exitCode))
                    {
                        remaining++;
                        failed.Reason = RoboCopyService.DescribeExitCode(exitCode);
                        failed.WhenUtc = DateTimeOffset.UtcNow;
                        AppendLog("Still failing: " + failed.SourcePath);
                    }
                    else
                    {
                        failedCopies.Remove(failed);
                        BackupManifest manifest = BackupManifest.Load(machineRoot);
                        manifest.Upsert(failed.SourcePath, relativePath);
                        manifest.Save(machineRoot);
                        AppendLog("OK: " + failed.SourcePath);
                    }

                    SaveFailedCopies();
                    progressBar.Value++;
                }

                UpdateFailedButton();

                MessageBox.Show(this,
                    remaining == 0
                        ? "All failed copies were retried successfully."
                        : remaining + " folder(s) still fail. See the log for details.",
                    "Resume", MessageBoxButtons.OK,
                    remaining == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            });
        }

        private void btnRestore_Click(object sender, EventArgs e)
        {
            if (busy)
                return;

            using (var form = new RestoreForm())
                form.ShowDialog(this);
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            try
            {
                cancellation?.Cancel();
            }
            catch
            {
                // The operation may already be finished.
            }
        }

        private async Task RunOperationAsync(Func<CancellationToken, Task> operation)
        {
            busy = true;
            cancellation = new CancellationTokenSource();
            SetBusy(true);

            try
            {
                await operation(cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                AppendLog("Cancelled.");
            }
            catch (Exception ex)
            {
                AppendLog("Error: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                cancellation.Dispose();
                cancellation = null;
                busy = false;
                SetBusy(false);
            }
        }

        private void SetBusy(bool isBusy)
        {
            btnScanDefaults.Enabled = !isBusy;
            chkSelectAll.Enabled = !isBusy;
            btnAddFolder.Enabled = !isBusy;
            chkRetry.Enabled = !isBusy;
            chkCopyAcls.Enabled = !isBusy;
            btnCopy.Enabled = !isBusy;
            btnRestore.Enabled = !isBusy;
            checkedListBoxFiles.Enabled = !isBusy;
            btnCancel.Enabled = isBusy;
            UpdateFailedButton();
            UseWaitCursor = isBusy;
        }

        private void UpdateFailedButton()
        {
            btnResumeFailed.Enabled = !busy && failedCopies.Count > 0;
            btnResumeFailed.Text = failedCopies.Count > 0
                ? "Resume Failed Copies (" + failedCopies.Count + ")"
                : "Resume Failed Copies";
        }

        private void RecordFailure(string source, string destination, string machineRoot, string relativePath, string reason)
        {
            FailedCopy? existing = failedCopies.FirstOrDefault(f =>
                string.Equals(f.SourcePath, source, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(f.DestinationPath, destination, StringComparison.OrdinalIgnoreCase));

            if (existing == null)
            {
                existing = new FailedCopy
                {
                    SourcePath = source,
                    DestinationPath = destination,
                    MachineRoot = machineRoot,
                    RelativePath = relativePath
                };
                failedCopies.Add(existing);
            }

            existing.Reason = reason;
            existing.WhenUtc = DateTimeOffset.UtcNow;
        }

        private void LoadFailedCopies()
        {
            failedCopies.Clear();

            try
            {
                if (File.Exists(FailedCopiesPath))
                {
                    List<FailedCopy>? list = JsonConvert.DeserializeObject<List<FailedCopy>>(File.ReadAllText(FailedCopiesPath));
                    if (list != null)
                        failedCopies.AddRange(list.Where(f => !string.IsNullOrWhiteSpace(f.SourcePath)));
                }
                else
                {
                    // Migrate the old FailedFiles.json (a plain list of paths).
                    string oldPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FailedFiles.json");
                    if (File.Exists(oldPath))
                    {
                        List<string>? oldList = JsonConvert.DeserializeObject<List<string>>(File.ReadAllText(oldPath));
                        if (oldList != null)
                        {
                            foreach (string source in oldList.Where(s => !string.IsNullOrWhiteSpace(s)))
                                failedCopies.Add(new FailedCopy { SourcePath = source, Reason = "Imported from FailedFiles.json" });
                        }
                    }
                }
            }
            catch
            {
                failedCopies.Clear();
            }
        }

        private void SaveFailedCopies()
        {
            try
            {
                Directory.CreateDirectory(DataDirectory);
                File.WriteAllText(FailedCopiesPath, JsonConvert.SerializeObject(failedCopies, Formatting.Indented));
            }
            catch (Exception ex)
            {
                AppendLog("Could not save the failed copy list: " + ex.Message);
            }
        }

        private void AppendLog(string line)
        {
            if (string.IsNullOrWhiteSpace(line) || IsDisposed)
                return;

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke((Action<string>)AppendLog, line);
                }
                catch
                {
                    // The form may be closing.
                }
                return;
            }

            lstLog.Items.Add(line);
            while (lstLog.Items.Count > 5000)
                lstLog.Items.RemoveAt(0);

            lstLog.TopIndex = lstLog.Items.Count - 1;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (busy)
            {
                DialogResult answer = MessageBox.Show(this,
                    "An operation is still running. Cancel it and close?",
                    "Backup", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (answer != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }

                btnCancel_Click(this, EventArgs.Empty);

                // Keep the form open until the cancelled operation has finished.
                e.Cancel = true;
            }

            base.OnFormClosing(e);
        }
    }
}
