using System.Text.Json;

namespace DownloadBackup.Core;

public interface IAppLogger
{
    event EventHandler<ActivityEntry>? EntryWritten;
    void Info(string message);
    void Warning(string message);
    void Error(string message, Exception? exception = null);
    IReadOnlyList<ActivityEntry> RecentEntries { get; }
    string LogDirectory { get; }
}

public sealed class JsonLogService : IAppLogger
{
    private readonly object _gate = new();
    private readonly List<ActivityEntry> _recent = [];
    private readonly long _maxBytes;
    private readonly int _retainedFiles;
    private readonly string _logPath;

    public event EventHandler<ActivityEntry>? EntryWritten;
    public IReadOnlyList<ActivityEntry> RecentEntries
    {
        get { lock (_gate) return _recent.ToArray(); }
    }
    public string LogDirectory { get; }

    public JsonLogService(string dataDirectory, long maxBytes = 1_000_000, int retainedFiles = 4)
    {
        LogDirectory = Path.Combine(dataDirectory, "logs");
        _logPath = Path.Combine(LogDirectory, "cactus-game-iss.jsonl");
        _maxBytes = maxBytes;
        _retainedFiles = retainedFiles;
    }

    public void Info(string message) => Write("Information", message);
    public void Warning(string message) => Write("Warning", message);
    public void Error(string message, Exception? exception = null) =>
        Write("Error", exception is null ? message : $"{message} ({exception.GetType().Name}: {exception.Message})");

    private void Write(string level, string message)
    {
        var entry = new ActivityEntry(DateTime.UtcNow, level, message);
        lock (_gate)
        {
            Directory.CreateDirectory(LogDirectory);
            RotateIfNeeded();
            var json = JsonSerializer.Serialize(entry);
            File.AppendAllText(_logPath, json + Environment.NewLine);
            _recent.Add(entry);
            if (_recent.Count > 100) _recent.RemoveAt(0);
        }
        EntryWritten?.Invoke(this, entry);
    }

    private void RotateIfNeeded()
    {
        if (!File.Exists(_logPath) || new FileInfo(_logPath).Length < _maxBytes) return;
        var oldest = $"{_logPath}.{_retainedFiles}";
        if (File.Exists(oldest)) File.Delete(oldest);
        for (var i = _retainedFiles - 1; i >= 1; i--)
        {
            var source = $"{_logPath}.{i}";
            if (File.Exists(source)) File.Move(source, $"{_logPath}.{i + 1}", true);
        }
        File.Move(_logPath, $"{_logPath}.1", true);
    }
}
