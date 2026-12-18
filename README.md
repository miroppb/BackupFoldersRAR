# BackupFoldersRAR

Two small Windows backup tools in one solution (`BackupFoldersRAR.sln`):

| Project | What it does |
| --- | --- |
| **BackupFoldersRAR** | Archives selected files/folders into a `.rar` file and restores them. |
| **BackupFolderRobo** | Mirrors selected folders with Robocopy and restores them. |

Build everything with:

```powershell
dotnet build BackupFoldersRAR.sln
```

## BackupFoldersRAR (RAR archives)

- Browse to a folder, tick the files/folders and click **Backup Selected...**.
- WinRAR's `Rar.exe` is detected automatically (or you can pick it once; the path is remembered).
- Every archive contains `_backup_manifest.json` with the original folder, machine name,
  creation time and the list of items. **Restore Archive...** reads it and offers to put
  everything back in the original location, or into a folder you choose.
- Archives store paths relative to the browsed folder, so a restore recreates the exact
  folder structure.
- Text mode: start the program with any argument (for example `BackupFoldersRAR.exe --console`)
  for a menu with backup, restore and a WinRAR path fallback. Handy on a fresh Windows
  installation.
- Settings and the operation log live in `%LOCALAPPDATA%\BackupFoldersRAR`.
- `Rar.exe`/`UnRAR.exe` can also be copied next to the executable for a portable setup.

## BackupFolderRobo (Robocopy)

- Tick folders (or use **Scan Default Folders**) and click **Copy to Destination**.
- Backups are mirrored under `<destination>\<machine name>\C\Users\...`, so they can also be
  restored by hand with Explorer if this program is no longer available.
- Each machine backup folder gets a `backup-manifest.json`.
- **Restore Backup...** finds the manifests on a backup drive and restores selected folders to
  their original locations, or to another folder when the user name has changed.
- Failed folders are remembered in `%LOCALAPPDATA%\BackupFolderRobo\failed-copies.json` and can
  be retried with **Resume Failed Copies** without choosing the destination again.
- Permissions (`/SEC`) are optional and require administrator rights.

## Restoring after reinstalling Windows

1. Install .NET 8 (or use the self-contained Robocopy tool) and WinRAR for the RAR tool.
2. Start the tool and choose the restore option.
3. Point it at the backup drive.
4. The RAR tool restores into the recorded source folder. The Robocopy tool restores each
   mirrored folder to its original path, or under an alternate root if the account changed.
