namespace DownloadBackup.Core;

public sealed class MonitoringService : IAsyncDisposable
{
    private readonly BackupService _backupService;
    private readonly IAppLogger _logger;
    private readonly object _gate = new();
    private readonly SemaphoreSlim _wakeSignal = new(0, 1);
    private FileSystemWatcher? _watcher;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private AppSettings? _settings;
    private int _scanRequested;

    public bool IsRunning => _cts is not null;

    public MonitoringService(BackupService backupService, IAppLogger logger)
    {
        _backupService = backupService;
        _logger = logger;
    }

    public void Start(AppSettings settings)
    {
        lock (_gate)
        {
            StopInternal();
            _settings = settings;
            _cts = new CancellationTokenSource();
            _watcher = new FileSystemWatcher(settings.SourceFolder)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName |
                               NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            _watcher.Created += OnChanged;
            _watcher.Changed += OnChanged;
            _watcher.Renamed += OnRenamed;
            _watcher.Error += OnWatcherError;
            _scanRequested = 1;
            while (_wakeSignal.Wait(0)) { }
            _loopTask = RunLoopAsync(_cts.Token);
            _logger.Info("Monitoring started.");
        }
    }

    public async Task RunNowAsync(CancellationToken cancellationToken = default)
    {
        var settings = _settings ?? throw new InvalidOperationException("Save valid folders before running a backup.");
        await _backupService.RunAsync(settings, includeExisting: true, cancellationToken);
    }

    public async Task StopAsync()
    {
        Task? task;
        lock (_gate)
        {
            task = _loopTask;
            StopInternal();
        }
        if (task is not null)
        {
            try { await task; }
            catch (OperationCanceledException) { }
        }
        _logger.Info("Monitoring paused.");
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        var firstRun = true;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var interval = TimeSpan.FromSeconds(Math.Clamp(_settings!.ScanIntervalSeconds, 10, 86400));
                if (Interlocked.Exchange(ref _scanRequested, 0) == 1 || !firstRun)
                    await _backupService.RunAsync(
                        _settings, includeExisting: !firstRun, cancellationToken);
                firstRun = false;
                if (await _wakeSignal.WaitAsync(interval, cancellationToken))
                    Interlocked.Exchange(ref _scanRequested, 1);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.Error("The backup scan could not complete. Monitoring will continue.", ex);
                await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
            }
        }
    }

    private void OnChanged(object sender, FileSystemEventArgs e) => RequestScan();
    private void OnRenamed(object sender, RenamedEventArgs e) => RequestScan();
    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        _logger.Warning("Windows missed one or more folder events; the periodic scan will reconcile them.");
        RequestScan();
    }

    private void RequestScan()
    {
        Interlocked.Exchange(ref _scanRequested, 1);
        try { _wakeSignal.Release(); }
        catch (SemaphoreFullException) { }
    }

    private void StopInternal()
    {
        _watcher?.Dispose();
        _watcher = null;
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _loopTask = null;
    }

    public async ValueTask DisposeAsync() => await StopAsync();
}
