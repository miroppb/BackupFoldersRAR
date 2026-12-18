namespace BackupFolderRobo
{
    /// <summary>
    /// Restores folders that were copied by this tool. Entries come from the
    /// backup-manifest.json files written during a backup, so the original
    /// locations are known even after a Windows reinstall.
    /// </summary>
    public sealed class RestoreForm : Form
    {
        private sealed class RestoreEntry
        {
            public string MachineRoot { get; init; } = "";
            public string SourcePath { get; init; } = "";
            public string RelativePath { get; init; } = "";
            public DateTimeOffset LastBackupUtc { get; init; }

            public string BackupPath => Path.Combine(MachineRoot, RelativePath);

            public override string ToString()
            {
                string source = string.IsNullOrWhiteSpace(SourcePath) ? "(unknown original path)" : SourcePath;
                string machine = Path.GetFileName(
                    MachineRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                return source + "   [" + machine + ", " + LastBackupUtc.ToLocalTime().ToString("g") + "]";
            }
        }

        private readonly TextBox txtBackupFolder = new TextBox();
        private readonly Button btnBrowseBackup = new Button();
        private readonly CheckedListBox checkedListBoxEntries = new CheckedListBox();
        private readonly CheckBox chkSelectAll = new CheckBox();
        private readonly GroupBox groupRestore = new GroupBox();
        private readonly RadioButton rbOriginalLocation = new RadioButton();
        private readonly RadioButton rbAlternateLocation = new RadioButton();
        private readonly TextBox txtAlternateRoot = new TextBox();
        private readonly Button btnBrowseAlternate = new Button();
        private readonly CheckBox chkRestoreAcls = new CheckBox();
        private readonly Button btnRestore = new Button();
        private readonly Button btnManualRestore = new Button();
        private readonly Button btnCancel = new Button();
        private readonly ProgressBar progressBar = new ProgressBar();
        private readonly ListBox lstLog = new ListBox();

        private readonly List<RestoreEntry> entries = new List<RestoreEntry>();
        private CancellationTokenSource? cancellation;
        private bool busy;

        public RestoreForm()
        {
            Text = "Restore Backup";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(760, 620);
            MinimumSize = new Size(640, 560);
            Font = SystemFonts.MessageBoxFont;

            BuildLayout();
            UpdateAlternateControls();

            string lastDestination = RoboSettings.Load().LastDestinationRoot;
            if (Directory.Exists(lastDestination))
            {
                txtBackupFolder.Text = lastDestination;
                LoadEntries(lastDestination);
            }
        }

        private void BuildLayout()
        {
            var labelBackup = new Label
            {
                Text = "Backup folder:",
                Location = new Point(12, 15),
                AutoSize = true
            };

            txtBackupFolder.Location = new Point(110, 12);
            txtBackupFolder.Size = new Size(560, 23);
            txtBackupFolder.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            txtBackupFolder.KeyDown += (sender, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    LoadEntries(txtBackupFolder.Text.Trim());
                }
            };

            btnBrowseBackup.Text = "Browse...";
            btnBrowseBackup.Location = new Point(680, 11);
            btnBrowseBackup.Size = new Size(68, 25);
            btnBrowseBackup.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBrowseBackup.Click += btnBrowseBackup_Click;

            checkedListBoxEntries.Location = new Point(12, 45);
            checkedListBoxEntries.Size = new Size(736, 280);
            checkedListBoxEntries.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            checkedListBoxEntries.HorizontalScrollbar = true;

            chkSelectAll.Text = "Select all";
            chkSelectAll.Location = new Point(12, 331);
            chkSelectAll.AutoSize = true;
            chkSelectAll.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            chkSelectAll.CheckedChanged += (sender, e) =>
            {
                for (int i = 0; i < checkedListBoxEntries.Items.Count; i++)
                    checkedListBoxEntries.SetItemChecked(i, chkSelectAll.Checked);
            };

            groupRestore.Text = "Restore to";
            groupRestore.Location = new Point(12, 355);
            groupRestore.Size = new Size(736, 105);
            groupRestore.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            rbOriginalLocation.Text = "Original locations";
            rbOriginalLocation.Location = new Point(18, 25);
            rbOriginalLocation.Size = new Size(320, 22);
            rbOriginalLocation.Checked = true;
            rbOriginalLocation.CheckedChanged += (sender, e) => UpdateAlternateControls();

            rbAlternateLocation.Text = "Folder:";
            rbAlternateLocation.Location = new Point(18, 58);
            rbAlternateLocation.Size = new Size(65, 22);
            rbAlternateLocation.CheckedChanged += (sender, e) => UpdateAlternateControls();

            txtAlternateRoot.Location = new Point(88, 56);
            txtAlternateRoot.Size = new Size(545, 23);
            txtAlternateRoot.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            btnBrowseAlternate.Text = "Browse...";
            btnBrowseAlternate.Location = new Point(640, 54);
            btnBrowseAlternate.Size = new Size(78, 25);
            btnBrowseAlternate.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBrowseAlternate.Click += btnBrowseAlternate_Click;

            groupRestore.Controls.Add(rbOriginalLocation);
            groupRestore.Controls.Add(rbAlternateLocation);
            groupRestore.Controls.Add(txtAlternateRoot);
            groupRestore.Controls.Add(btnBrowseAlternate);

            chkRestoreAcls.Text = "Copy permissions (/SEC, needs administrator)";
            chkRestoreAcls.Location = new Point(12, 470);
            chkRestoreAcls.AutoSize = true;
            chkRestoreAcls.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

            btnRestore.Text = "Restore Selected";
            btnRestore.Location = new Point(12, 498);
            btnRestore.Size = new Size(150, 30);
            btnRestore.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnRestore.Click += btnRestore_Click;

            btnManualRestore.Text = "Restore Folder Manually...";
            btnManualRestore.Location = new Point(170, 498);
            btnManualRestore.Size = new Size(150, 30);
            btnManualRestore.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnManualRestore.Click += btnManualRestore_Click;

            btnCancel.Text = "Cancel";
            btnCancel.Location = new Point(330, 498);
            btnCancel.Size = new Size(90, 30);
            btnCancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnCancel.Enabled = false;
            btnCancel.Click += (sender, e) =>
            {
                try
                {
                    cancellation?.Cancel();
                }
                catch
                {
                    // The operation may already be finished.
                }
            };

            progressBar.Location = new Point(430, 502);
            progressBar.Size = new Size(318, 20);
            progressBar.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            lstLog.Location = new Point(12, 538);
            lstLog.Size = new Size(736, 70);
            lstLog.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            lstLog.HorizontalScrollbar = true;

            Controls.Add(labelBackup);
            Controls.Add(txtBackupFolder);
            Controls.Add(btnBrowseBackup);
            Controls.Add(checkedListBoxEntries);
            Controls.Add(chkSelectAll);
            Controls.Add(groupRestore);
            Controls.Add(chkRestoreAcls);
            Controls.Add(btnRestore);
            Controls.Add(btnManualRestore);
            Controls.Add(btnCancel);
            Controls.Add(progressBar);
            Controls.Add(lstLog);
        }

        private void UpdateAlternateControls()
        {
            bool enabled = rbAlternateLocation.Checked;
            txtAlternateRoot.Enabled = enabled;
            btnBrowseAlternate.Enabled = enabled;
        }

        private void btnBrowseBackup_Click(object? sender, EventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select the backup drive or the machine folder";
                dialog.UseDescriptionForTitle = true;
                if (Directory.Exists(txtBackupFolder.Text))
                    dialog.SelectedPath = txtBackupFolder.Text;

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                txtBackupFolder.Text = dialog.SelectedPath;
                LoadEntries(dialog.SelectedPath);
            }
        }

        private void btnBrowseAlternate_Click(object? sender, EventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select where the backup should be restored";
                dialog.UseDescriptionForTitle = true;
                dialog.ShowNewFolderButton = true;
                if (Directory.Exists(txtAlternateRoot.Text))
                    dialog.SelectedPath = txtAlternateRoot.Text;

                if (dialog.ShowDialog(this) == DialogResult.OK)
                    txtAlternateRoot.Text = dialog.SelectedPath;
            }
        }

        private void LoadEntries(string root)
        {
            entries.Clear();
            checkedListBoxEntries.Items.Clear();

            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                AppendLog("Select an existing backup folder.");
                return;
            }

            RoboSettings settings = RoboSettings.Load();
            settings.LastDestinationRoot = root;
            settings.Save();

            try
            {
                var manifestPaths = new List<string>();
                string directManifest = Path.Combine(root, BackupManifest.FileName);
                if (File.Exists(directManifest))
                    manifestPaths.Add(directManifest);

                foreach (string subFolder in Directory.GetDirectories(root))
                {
                    string manifestPath = Path.Combine(subFolder, BackupManifest.FileName);
                    if (File.Exists(manifestPath))
                        manifestPaths.Add(manifestPath);
                }

                foreach (string manifestPath in manifestPaths.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    string machineRoot = Path.GetDirectoryName(manifestPath)!;
                    BackupManifest manifest = BackupManifest.Load(machineRoot);

                    foreach (BackupEntry entry in manifest.Entries)
                    {
                        string sourcePath = entry.SourcePath;
                        if (string.IsNullOrWhiteSpace(sourcePath))
                            sourcePath = BackupPathMapper.ToOriginalPath(entry.RelativePath) ?? "";

                        var restoreEntry = new RestoreEntry
                        {
                            MachineRoot = machineRoot,
                            SourcePath = sourcePath,
                            RelativePath = entry.RelativePath,
                            LastBackupUtc = entry.LastBackupUtc
                        };

                        if (entries.Any(existing =>
                                string.Equals(existing.BackupPath, restoreEntry.BackupPath, StringComparison.OrdinalIgnoreCase)))
                        {
                            continue;
                        }

                        entries.Add(restoreEntry);
                        checkedListBoxEntries.Items.Add(restoreEntry, Directory.Exists(restoreEntry.BackupPath));
                    }
                }

                AppendLog(entries.Count == 0
                    ? "No backup-manifest.json found under " + root
                    : entries.Count + " backup(s) found under " + root);
            }
            catch (Exception ex)
            {
                AppendLog("Could not read the backup folder: " + ex.Message);
            }
        }

        private List<string> BuildRestoreOptions()
        {
            var options = new List<string>
            {
                "/E",
                "/COPY:DAT",
                "/DCOPY:DAT",
                "/XJ",
                "/NP", "/NFL", "/NDL",
                "/R:1", "/W:1"
            };

            if (chkRestoreAcls.Checked)
                options.Add("/SEC");

            return options;
        }

        private async void btnRestore_Click(object? sender, EventArgs e)
        {
            if (busy)
                return;

            List<RestoreEntry> selected = checkedListBoxEntries.CheckedItems.Cast<RestoreEntry>().ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show(this, "Select at least one backup to restore.",
                    "Restore", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string? alternateRoot = null;
            if (rbAlternateLocation.Checked)
            {
                alternateRoot = txtAlternateRoot.Text.Trim();
                if (!Directory.Exists(alternateRoot))
                {
                    MessageBox.Show(this, "Select an existing folder to restore into.",
                        "Restore", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }

            foreach (RestoreEntry entry in selected)
            {
                if (!Directory.Exists(entry.BackupPath))
                {
                    MessageBox.Show(this, "This backup folder is missing:\n\n" + entry.BackupPath,
                        "Restore", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (alternateRoot == null && string.IsNullOrWhiteSpace(entry.SourcePath))
                {
                    MessageBox.Show(this,
                        "The original location of this backup is unknown:\n\n" + entry.BackupPath +
                        "\n\nChoose \"Folder:\" and restore it somewhere else, or use the manual restore.",
                        "Restore", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            if (MessageBox.Show(this,
                    "Restore " + selected.Count + " folder(s)?\n\nExisting files will be updated.",
                    "Restore", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            string? alternate = alternateRoot;

            await RunOperationAsync(async cancellationToken =>
            {
                progressBar.Minimum = 0;
                progressBar.Maximum = selected.Count;
                progressBar.Value = 0;

                int succeeded = 0;
                int failed = 0;

                foreach (RestoreEntry entry in selected)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string destination;
                    if (alternate != null)
                    {
                        destination = string.IsNullOrWhiteSpace(entry.SourcePath)
                            ? Path.Combine(alternate, entry.RelativePath)
                            : BackupPathMapper.ToAlternateRootPath(alternate, entry.SourcePath);
                    }
                    else
                    {
                        destination = entry.SourcePath;
                    }

                    try
                    {
                        Directory.CreateDirectory(destination);
                        AppendLog("Restoring " + entry.BackupPath + " -> " + destination);

                        int exitCode = await RoboCopyService.RunAsync(
                            entry.BackupPath,
                            destination,
                            entry.MachineRoot,
                            BuildRestoreOptions(),
                            AppendLog,
                            cancellationToken);

                        if (RoboCopyService.IsFailure(exitCode))
                        {
                            failed++;
                            AppendLog("FAILED: " + destination + " - " + RoboCopyService.DescribeExitCode(exitCode));
                        }
                        else
                        {
                            succeeded++;
                            AppendLog("OK: " + destination);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        AppendLog("FAILED: " + destination + " - " + ex.Message);
                    }

                    progressBar.Value++;
                }

                MessageBox.Show(this,
                    "Restore finished.\n\nRestored: " + succeeded + "\nFailed: " + failed,
                    "Restore", MessageBoxButtons.OK,
                    failed > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            });
        }

        private async void btnManualRestore_Click(object? sender, EventArgs e)
        {
            if (busy)
                return;

            string sourceFolder;
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select the backup folder to restore";
                dialog.UseDescriptionForTitle = true;
                if (Directory.Exists(txtBackupFolder.Text))
                    dialog.SelectedPath = txtBackupFolder.Text;

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                sourceFolder = dialog.SelectedPath;
            }

            string destinationFolder;
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select where to restore the folder";
                dialog.UseDescriptionForTitle = true;
                dialog.ShowNewFolderButton = true;

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                destinationFolder = dialog.SelectedPath;
            }

            if (MessageBox.Show(this,
                    "Copy the contents of:\n" + sourceFolder + "\n\ninto:\n" + destinationFolder + "?",
                    "Restore", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            await RunOperationAsync(async cancellationToken =>
            {
                progressBar.Style = ProgressBarStyle.Marquee;
                try
                {
                    AppendLog("Restoring " + sourceFolder + " -> " + destinationFolder);
                    int exitCode = await RoboCopyService.RunAsync(
                        sourceFolder,
                        destinationFolder,
                        Environment.CurrentDirectory,
                        BuildRestoreOptions(),
                        AppendLog,
                        cancellationToken);

                    MessageBox.Show(this,
                        RoboCopyService.IsFailure(exitCode)
                            ? "Restore finished with errors: " + RoboCopyService.DescribeExitCode(exitCode)
                            : "Restore finished.",
                        "Restore", MessageBoxButtons.OK,
                        RoboCopyService.IsFailure(exitCode) ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                }
                finally
                {
                    progressBar.Style = ProgressBarStyle.Blocks;
                }
            });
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
                MessageBox.Show(this, ex.Message, "Restore",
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
            txtBackupFolder.Enabled = !isBusy;
            btnBrowseBackup.Enabled = !isBusy;
            checkedListBoxEntries.Enabled = !isBusy;
            chkSelectAll.Enabled = !isBusy;
            groupRestore.Enabled = !isBusy;
            chkRestoreAcls.Enabled = !isBusy;
            btnRestore.Enabled = !isBusy;
            btnManualRestore.Enabled = !isBusy;
            btnCancel.Enabled = isBusy;
            UseWaitCursor = isBusy;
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
                    "Restore", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (answer != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }

                try
                {
                    cancellation?.Cancel();
                }
                catch
                {
                    // Ignore.
                }

                // Keep the form open until the cancelled operation has finished.
                e.Cancel = true;
            }

            base.OnFormClosing(e);
        }
    }
}
