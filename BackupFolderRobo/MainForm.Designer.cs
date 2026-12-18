namespace BackupFolderRobo
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.checkedListBoxFiles = new System.Windows.Forms.CheckedListBox();
            this.btnScanDefaults = new System.Windows.Forms.Button();
            this.chkSelectAll = new System.Windows.Forms.CheckBox();
            this.btnAddFolder = new System.Windows.Forms.Button();
            this.chkRetry = new System.Windows.Forms.CheckBox();
            this.chkCopyAcls = new System.Windows.Forms.CheckBox();
            this.btnCopy = new System.Windows.Forms.Button();
            this.btnResumeFailed = new System.Windows.Forms.Button();
            this.btnRestore = new System.Windows.Forms.Button();
            this.btnCancel = new System.Windows.Forms.Button();
            this.lstLog = new System.Windows.Forms.ListBox();
            this.progressBar = new System.Windows.Forms.ProgressBar();
            this.SuspendLayout();

            // checkedListBoxFiles
            this.checkedListBoxFiles.FormattingEnabled = true;
            this.checkedListBoxFiles.HorizontalScrollbar = true;
            this.checkedListBoxFiles.Location = new System.Drawing.Point(12, 12);
            this.checkedListBoxFiles.Size = new System.Drawing.Size(400, 200);

            // btnScanDefaults
            this.btnScanDefaults.Location = new System.Drawing.Point(420, 12);
            this.btnScanDefaults.Size = new System.Drawing.Size(150, 23);
            this.btnScanDefaults.Text = "Scan Default Folders";
            this.btnScanDefaults.Click += new System.EventHandler(this.btnScanDefaults_Click);

            // chkSelectAll
            this.chkSelectAll.Location = new System.Drawing.Point(420, 41);
            this.chkSelectAll.Text = "Select All";
            this.chkSelectAll.CheckedChanged += new System.EventHandler(this.chkSelectAll_CheckedChanged);

            // btnAddFolder
            this.btnAddFolder.Location = new System.Drawing.Point(420, 70);
            this.btnAddFolder.Size = new System.Drawing.Size(150, 23);
            this.btnAddFolder.Text = "Add Folder...";
            this.btnAddFolder.Click += new System.EventHandler(this.btnAddFolder_Click);

            // chkRetry
            this.chkRetry.Location = new System.Drawing.Point(420, 100);
            this.chkRetry.Text = "Retry on Error (/R:1 /W:1)";

            // chkCopyAcls
            this.chkCopyAcls.Location = new System.Drawing.Point(420, 124);
            this.chkCopyAcls.Text = "Copy permissions (/SEC)";

            // btnCopy
            this.btnCopy.Location = new System.Drawing.Point(420, 152);
            this.btnCopy.Size = new System.Drawing.Size(150, 30);
            this.btnCopy.Text = "Copy to Destination";
            this.btnCopy.Click += new System.EventHandler(this.btnCopy_Click);

            // btnResumeFailed
            this.btnResumeFailed.Location = new System.Drawing.Point(420, 192);
            this.btnResumeFailed.Size = new System.Drawing.Size(150, 30);
            this.btnResumeFailed.Text = "Resume Failed Copies";
            this.btnResumeFailed.Click += new System.EventHandler(this.btnResumeFailed_Click);

            // btnRestore
            this.btnRestore.Location = new System.Drawing.Point(420, 232);
            this.btnRestore.Size = new System.Drawing.Size(150, 30);
            this.btnRestore.Text = "Restore Backup...";
            this.btnRestore.Click += new System.EventHandler(this.btnRestore_Click);

            // btnCancel
            this.btnCancel.Enabled = false;
            this.btnCancel.Location = new System.Drawing.Point(420, 272);
            this.btnCancel.Size = new System.Drawing.Size(150, 30);
            this.btnCancel.Text = "Cancel";
            this.btnCancel.Click += new System.EventHandler(this.btnCancel_Click);

            // lstLog
            this.lstLog.FormattingEnabled = true;
            this.lstLog.HorizontalScrollbar = true;
            this.lstLog.Location = new System.Drawing.Point(12, 312);
            this.lstLog.Size = new System.Drawing.Size(558, 120);

            // progressBar
            this.progressBar.Location = new System.Drawing.Point(12, 442);
            this.progressBar.Size = new System.Drawing.Size(558, 23);

            // MainForm
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(584, 478);
            this.Controls.Add(this.progressBar);
            this.Controls.Add(this.lstLog);
            this.Controls.Add(this.btnCancel);
            this.Controls.Add(this.btnRestore);
            this.Controls.Add(this.btnResumeFailed);
            this.Controls.Add(this.btnCopy);
            this.Controls.Add(this.chkCopyAcls);
            this.Controls.Add(this.chkRetry);
            this.Controls.Add(this.btnAddFolder);
            this.Controls.Add(this.chkSelectAll);
            this.Controls.Add(this.btnScanDefaults);
            this.Controls.Add(this.checkedListBoxFiles);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.Name = "MainForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Robocopy Backup Tool";
            this.ResumeLayout(false);
        }

        private System.Windows.Forms.CheckedListBox checkedListBoxFiles;
        private System.Windows.Forms.Button btnScanDefaults;
        private System.Windows.Forms.CheckBox chkSelectAll;
        private System.Windows.Forms.Button btnAddFolder;
        private System.Windows.Forms.CheckBox chkRetry;
        private System.Windows.Forms.CheckBox chkCopyAcls;
        private System.Windows.Forms.Button btnCopy;
        private System.Windows.Forms.Button btnResumeFailed;
        private System.Windows.Forms.Button btnRestore;
        private System.Windows.Forms.Button btnCancel;
        private System.Windows.Forms.ListBox lstLog;
        private System.Windows.Forms.ProgressBar progressBar;
    }
}
