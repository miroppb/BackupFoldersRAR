namespace BackupFolderRobo
{
    /// <summary>
    /// One folder that could not be copied, together with everything needed to
    /// retry it later without asking for the destination again.
    /// </summary>
    public sealed class FailedCopy
    {
        public string SourcePath { get; set; } = "";
        public string DestinationPath { get; set; } = "";
        public string MachineRoot { get; set; } = "";
        public string RelativePath { get; set; } = "";
        public string Reason { get; set; } = "";
        public DateTimeOffset WhenUtc { get; set; } = DateTimeOffset.UtcNow;

        public string Key => SourcePath + "|" + DestinationPath;
    }
}
