using System.Text;

namespace DownloadBackup.Core;

public sealed class DiagnosticService
{
    public string Create(AppSettings settings, BackupService backupService, MonitoringService monitor)
    {
        var text = new StringBuilder();
        text.AppendLine("CACTUS_GAME_ISS diagnostics");
        text.AppendLine($"Generated UTC: {DateTime.UtcNow:O}");
        text.AppendLine($"OS: {Environment.OSVersion}");
        text.AppendLine($".NET: {Environment.Version}");
        text.AppendLine($"Monitoring: {monitor.IsRunning}");
        text.AppendLine($"Scan interval: {settings.ScanIntervalSeconds} seconds");
        text.AppendLine($"Conflict policy: {settings.ConflictPolicy}");
        text.AppendLine($"Source configured: {!string.IsNullOrWhiteSpace(settings.SourceFolder)}");
        text.AppendLine($"Destination configured: {!string.IsNullOrWhiteSpace(settings.DestinationFolder)}");
        text.AppendLine($"Last success UTC: {backupService.LastSuccessfulBackupUtc:O}");
        text.AppendLine($"Current error count: {backupService.ErrorCount}");
        text.AppendLine("Folder paths and file contents are intentionally excluded.");
        return text.ToString();
    }
}
