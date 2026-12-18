using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BackupFoldersRAR
{
    public partial class frmMain : Form
    {
        private readonly AppSettings settings;
        private readonly StringBuilder operationLog = new StringBuilder();

        private string rarPath;
        private bool busy;
        private CancellationTokenSource cancellation;

        public frmMain()
        {
            InitializeComponent();

            settings = AppSettings.Load();
            rarPath = RarTool.FindRar(settings.RarPath);

            if (Directory.Exists(settings.LastSourceFolder))
                LoadFolder(settings.LastSourceFolder);

            UpdateReadyStatus();
        }

        private void UpdateReadyStatus()
        {
            if (string.IsNullOrEmpty(rarPath))
                LblStatus.Text = "WinRAR (Rar.exe) was not found. You will be asked for it when needed.";
            else
                LblStatus.Text = "Ready. WinRAR: " + rarPath;
        }

        private void LoadFolder(string folder)
        {
            try
            {
                var entries = new List<string>();
                entries.AddRange(Directory.GetDirectories(folder)
                    .OrderBy(entry => Path.GetFileName(entry), StringComparer.OrdinalIgnoreCase));
                entries.AddRange(Directory.GetFiles(folder)
                    .OrderBy(entry => Path.GetFileName(entry), StringComparer.OrdinalIgnoreCase));

                LstFiles.BeginUpdate();
                try
                {
                    LstFiles.Items.Clear();
                    foreach (string entry in entries)
                        LstFiles.Items.Add(entry);
                }
                finally
                {
                    LstFiles.EndUpdate();
                }

                TxtLocation.Text = folder;
                settings.LastSourceFolder = folder;
                settings.Save();
                LblStatus.Text = entries.Count + " item(s) in " + folder;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Could not read the folder:\n" + ex.Message,
                    "Folder", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BrowseForFolder()
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select the folder to back up";
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(TxtLocation.Text))
                    dialog.SelectedPath = TxtLocation.Text;

                if (dialog.ShowDialog(this) == DialogResult.OK)
                    LoadFolder(dialog.SelectedPath);
            }
        }

        private void TxtLocation_Click(object sender, EventArgs e)
        {
            BrowseForFolder();
        }

        private void BtnBrowse_Click(object sender, EventArgs e)
        {
            BrowseForFolder();
        }

        private void LstFiles_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.A)
            {
                for (int i = 0; i < LstFiles.Items.Count; i++)
                    LstFiles.SetItemChecked(i, true);

                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private bool EnsureRar()
        {
            if (!string.IsNullOrEmpty(rarPath) && File.Exists(rarPath))
                return true;

            rarPath = RarTool.FindRar(settings.RarPath);
            if (!string.IsNullOrEmpty(rarPath) && File.Exists(rarPath))
            {
                settings.RarPath = rarPath;
                settings.Save();
                UpdateReadyStatus();
                return true;
            }

            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Locate Rar.exe (part of WinRAR)";
                dialog.Filter = "Rar.exe|Rar.exe|Executable files|*.exe";
                dialog.CheckFileExists = true;

                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    rarPath = dialog.FileName;
                    settings.RarPath = rarPath;
                    settings.Save();
                    UpdateReadyStatus();
                    return true;
                }
            }

            MessageBox.Show(this,
                "Rar.exe is required for this operation. Install WinRAR or copy Rar.exe next to this program.",
                "WinRAR not found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        private async void BtnBackup_Click(object sender, EventArgs e)
        {
            if (busy)
                return;

            List<string> items = LstFiles.CheckedItems.Cast<string>().ToList();
            if (items.Count == 0)
            {
                MessageBox.Show(this, "Select at least one file or folder first.",
                    "Backup", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (string.IsNullOrWhiteSpace(TxtLocation.Text) || !Directory.Exists(TxtLocation.Text))
            {
                MessageBox.Show(this, "Select a valid source folder first.",
                    "Backup", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!EnsureRar())
                return;

            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "Save backup archive";
                dialog.Filter = "RAR archive|*.rar";
                dialog.DefaultExt = "rar";
                dialog.AddExtension = true;
                dialog.FileName = GetSuggestedArchiveName();
                if (Directory.Exists(settings.LastBackupFolder))
                    dialog.InitialDirectory = settings.LastBackupFolder;

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                string archivePath = dialog.FileName;
                settings.LastBackupFolder = Path.GetDirectoryName(archivePath);
                settings.Save();

                string sourceRoot = TxtLocation.Text;

                await RunOperationAsync(async cancellationToken =>
                {
                    var service = new BackupService(rarPath);
                    BackupResult result = await service.CreateArchiveAsync(
                        sourceRoot, items, archivePath, AppendLog, cancellationToken);

                    if (result.Success)
                    {
                        LblStatus.Text = result.Message;
                        MessageBox.Show(this,
                            result.Message + "\n\n" + archivePath,
                            "Backup", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        LblStatus.Text = "Backup failed: " + result.Message;
                        MessageBox.Show(this,
                            "Backup failed:\n\n" + result.Message,
                            "Backup", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }, "Creating archive...");
            }
        }

        private string GetSuggestedArchiveName()
        {
            string folder = TxtLocation.Text.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string name = Path.GetFileName(folder);
            if (string.IsNullOrEmpty(name))
                name = "backup";

            return name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".rar";
        }

        private async void BtnRestore_Click(object sender, EventArgs e)
        {
            if (busy)
                return;

            if (!EnsureRar())
                return;

            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Select a backup archive";
                dialog.Filter = "RAR archive|*.rar|All files|*.*";
                dialog.CheckFileExists = true;
                if (Directory.Exists(settings.LastBackupFolder))
                    dialog.InitialDirectory = settings.LastBackupFolder;

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                string archivePath = dialog.FileName;
                settings.LastBackupFolder = Path.GetDirectoryName(archivePath);
                settings.Save();

                RestoreManifest manifest = null;

                SetBusy(true, "Reading archive information...");
                try
                {
                    var service = new BackupService(rarPath);
                    manifest = await service.ReadManifestAsync(archivePath, AppendLog, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Could not read the archive:\n" + ex.Message,
                        "Restore", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                finally
                {
                    SetBusy(false, "Ready.");
                }

                string destination = ChooseRestoreDestination(manifest);
                if (destination == null)
                {
                    LblStatus.Text = "Restore cancelled.";
                    return;
                }

                DialogResult overwriteAnswer = MessageBox.Show(this,
                    "Restoring into:\n" + destination + "\n\n" +
                    "Yes: overwrite existing files\n" +
                    "No: keep existing files\n" +
                    "Cancel: abort",
                    "Restore", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

                if (overwriteAnswer == DialogResult.Cancel)
                    return;

                bool overwrite = overwriteAnswer == DialogResult.Yes;

                await RunOperationAsync(async cancellationToken =>
                {
                    var service = new BackupService(rarPath);
                    RestoreResult result = await service.RestoreAsync(
                        archivePath, destination, overwrite, AppendLog, cancellationToken);

                    if (result.Success || result.Warning)
                    {
                        LblStatus.Text = result.Message;
                        MessageBox.Show(this,
                            result.Message + "\n\nRestored into:\n" + destination,
                            "Restore", MessageBoxButtons.OK,
                            result.Warning ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                    }
                    else
                    {
                        LblStatus.Text = "Restore failed: " + result.Message;
                        MessageBox.Show(this,
                            "Restore failed:\n\n" + result.Message,
                            "Restore", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }, "Restoring archive...");
            }
        }

        private string ChooseRestoreDestination(RestoreManifest manifest)
        {
            string suggested = manifest == null ? "" : manifest.SourceRoot;

            if (!string.IsNullOrWhiteSpace(suggested))
            {
                string details = "Archive created: " + manifest.CreatedUtc.ToLocalTime().ToString("g")
                                 + "\nItems: " + manifest.Items.Count
                                 + "\n\nRestore to the original location?\n" + suggested
                                 + "\n\nSelect No to choose a different folder.";

                DialogResult answer = MessageBox.Show(this, details,
                    "Restore", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

                if (answer == DialogResult.Cancel)
                    return null;
                if (answer == DialogResult.Yes)
                    return suggested;
            }

            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Select the folder to restore into";
                dialog.ShowNewFolderButton = true;
                if (Directory.Exists(suggested))
                    dialog.SelectedPath = suggested;

                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.SelectedPath : null;
            }
        }

        private void BtnCancel_Click(object sender, EventArgs e)
        {
            if (cancellation != null)
            {
                try
                {
                    cancellation.Cancel();
                }
                catch
                {
                    // Ignore; the operation may already be finished.
                }
            }
        }

        private async Task RunOperationAsync(Func<CancellationToken, Task> operation, string status)
        {
            SetBusy(true, status);
            operationLog.Clear();
            cancellation = new CancellationTokenSource();

            try
            {
                await operation(cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                LblStatus.Text = "Cancelled.";
            }
            catch (Exception ex)
            {
                LblStatus.Text = "Operation failed.";
                MessageBox.Show(this, "The operation failed:\n\n" + ex.Message,
                    "Backup", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SaveOperationLog();
                cancellation.Dispose();
                cancellation = null;
                SetBusy(false, LblStatus.Text);
            }
        }

        private void SetBusy(bool isBusy, string status)
        {
            busy = isBusy;

            BtnBackup.Enabled = !isBusy;
            BtnRestore.Enabled = !isBusy;
            BtnBrowse.Enabled = !isBusy;
            TxtLocation.Enabled = !isBusy;
            LstFiles.Enabled = !isBusy;
            BtnCancel.Enabled = isBusy;

            Progress.Style = isBusy ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
            Progress.MarqueeAnimationSpeed = isBusy ? 30 : 0;
            if (!isBusy)
                Progress.Value = 0;

            UseWaitCursor = isBusy;
            LblStatus.Text = status;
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

            operationLog.AppendLine(line);
            LblStatus.Text = line;
        }

        private void SaveOperationLog()
        {
            if (operationLog.Length == 0)
                return;

            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "BackupFoldersRAR");
                Directory.CreateDirectory(folder);
                File.AppendAllText(
                    Path.Combine(folder, "backup.log"),
                    "----- " + DateTime.Now.ToString("g") + " -----" + Environment.NewLine
                    + operationLog + Environment.NewLine);
            }
            catch
            {
                // Logging must never break the operation.
            }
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

                BtnCancel_Click(this, EventArgs.Empty);

                // Keep the form open until the cancelled operation has finished,
                // otherwise its continuation could touch disposed controls.
                e.Cancel = true;
            }

            base.OnFormClosing(e);
        }
    }
}
