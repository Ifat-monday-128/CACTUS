namespace DownloadBackup.Core;

public sealed class IncompleteFileFilter
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".crdownload", ".part", ".partial", ".tmp", ".download"
    };

    public bool ShouldIgnore(string path) => Extensions.Contains(Path.GetExtension(path));
}
