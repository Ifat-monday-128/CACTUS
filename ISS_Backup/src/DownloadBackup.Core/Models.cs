namespace DownloadBackup.Core;

public enum ConflictPolicy
{
    KeepBoth,
    OverwriteIfSourceNewer,
    Skip
}

public sealed class AppSettings
{
    public string SourceFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    public string DestinationFolder { get; set; } = "";
    public bool MonitoringEnabled { get; set; }
    public bool StartWithWindows { get; set; }
    public int ScanIntervalSeconds { get; set; } = 60;
    public int AutoLockMinutes { get; set; } = 1;
    public int AutoExitMinutes { get; set; }
    public ConflictPolicy ConflictPolicy { get; set; } = ConflictPolicy.KeepBoth;
    public string PlayerCodeSalt { get; set; } = "";
    public string PlayerCodeHash { get; set; } = "";
}

public sealed class BackupIndexEntry
{
    public required string RelativePath { get; init; }
    public long Size { get; init; }
    public DateTime LastWriteTimeUtc { get; init; }
    public required string DestinationRelativePath { get; init; }
    public DateTime BackedUpAtUtc { get; init; }
    public required string Result { get; init; }
}

public sealed class BackupIndex
{
    public Dictionary<string, BackupIndexEntry> Files { get; init; } =
        new(StringComparer.OrdinalIgnoreCase);
}

public sealed record BackupProgress(
    string Status,
    string? CurrentFile,
    int PendingCount,
    int ErrorCount,
    DateTime? LastSuccessfulBackupUtc);

public sealed record ActivityEntry(DateTime TimestampUtc, string Level, string Message);

public sealed record BackupRunResult(int Copied, int Skipped, int Failed);
