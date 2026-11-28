namespace DownloadBackup.Core;

public sealed class BackupService
{
    private readonly JsonFileStore _store;
    private readonly PathValidator _pathValidator;
    private readonly IncompleteFileFilter _filter;
    private readonly IAppLogger _logger;
    private readonly SemaphoreSlim _runLock = new(1, 1);
    private BackupIndex? _index;

    public event EventHandler<BackupProgress>? ProgressChanged;
    public DateTime? LastSuccessfulBackupUtc { get; private set; }
    public int ErrorCount { get; private set; }

    public BackupService(
        JsonFileStore store,
        PathValidator pathValidator,
        IncompleteFileFilter filter,
        IAppLogger logger)
    {
        _store = store;
        _pathValidator = pathValidator;
        _filter = filter;
        _logger = logger;
    }

    public async Task<BackupRunResult> RunAsync(
        AppSettings settings,
        bool includeExisting,
        CancellationToken cancellationToken = default)
    {
        if (!await _runLock.WaitAsync(0, cancellationToken))
        {
            _logger.Info("A backup scan is already running.");
            return new BackupRunResult(0, 0, 0);
        }

        try
        {
            var validation = _pathValidator.Validate(settings.SourceFolder, settings.DestinationFolder);
            if (!validation.IsValid) throw new InvalidOperationException(validation.Message);
            if (!Directory.Exists(settings.SourceFolder))
                throw new DirectoryNotFoundException("The source folder is unavailable.");
            if (!Directory.Exists(settings.DestinationFolder))
                throw new DirectoryNotFoundException("The destination folder is unavailable. It will be retried later.");

            _index ??= await _store.LoadIndexAsync(cancellationToken);
            if (LastSuccessfulBackupUtc is null && _index.Files.Count > 0)
                LastSuccessfulBackupUtc = _index.Files.Values.Max(entry => entry.BackedUpAtUtc);
            var files = EnumerateFilesSafely(settings.SourceFolder).ToList();
            var copied = 0;
            var skipped = 0;
            var failed = 0;
            ErrorCount = 0;
            RaiseProgress("Scanning", null, files.Count, 0);

            foreach (var sourcePath in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var relativePath = Path.GetRelativePath(settings.SourceFolder, sourcePath);
                RaiseProgress("Backing up", relativePath, files.Count - copied - skipped - failed, failed);

                try
                {
                    if (_filter.ShouldIgnore(sourcePath))
                    {
                        skipped++;
                        _logger.Info($"Skipped unfinished download: {relativePath}");
                        continue;
                    }

                    var info = new FileInfo(sourcePath);
                    if (!info.Exists) continue;
                    if (_index.Files.TryGetValue(relativePath, out var prior) &&
                        prior.Size == info.Length &&
                        prior.LastWriteTimeUtc == info.LastWriteTimeUtc)
                    {
                        skipped++;
                        continue;
                    }

                    // Starting or resuming monitoring is always a no-copy baseline.
                    // Record every completed file currently present, including files
                    // that changed while monitoring was paused.
                    if (!includeExisting)
                    {
                        _index.Files[relativePath] = CreateEntry(
                            relativePath, relativePath, info, "Baseline skipped");
                        skipped++;
                        continue;
                    }

                    if (!await IsStableAsync(sourcePath, cancellationToken))
                    {
                        skipped++;
                        _logger.Info($"Deferred file that is still changing: {relativePath}");
                        continue;
                    }

                    var result = await CopyWithRetryAsync(
                        settings, sourcePath, relativePath, cancellationToken);
                    if (result is null)
                    {
                        skipped++;
                        continue;
                    }

                    info.Refresh();
                    _index.Files[relativePath] = CreateEntry(
                        relativePath, Path.GetRelativePath(settings.DestinationFolder, result), info, "Copied");
                    // Persist after each completed item so a crash does not cause a needless duplicate.
                    await _store.SaveIndexAsync(_index, cancellationToken);
                    copied++;
                    LastSuccessfulBackupUtc = DateTime.UtcNow;
                    _logger.Info($"Backed up: {relativePath}");
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    failed++;
                    ErrorCount = failed;
                    _logger.Error($"Could not back up '{relativePath}'. It will be retried.", ex);
                }
            }

            await _store.SaveIndexAsync(_index, cancellationToken);
            RaiseProgress("Idle", null, 0, failed);
            return new BackupRunResult(copied, skipped, failed);
        }
        finally
        {
            _runLock.Release();
        }
    }

    private async Task<string?> CopyWithRetryAsync(
        AppSettings settings,
        string sourcePath,
        string relativePath,
        CancellationToken cancellationToken)
    {
        Exception? lastError = null;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                return await CopyOnceAsync(settings, sourcePath, relativePath, cancellationToken);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                lastError = ex;
                if (attempt == 4) break;
                var delay = TimeSpan.FromMilliseconds(250 * Math.Pow(2, attempt));
                _logger.Warning($"File is busy or unavailable; retry {attempt + 1} for: {relativePath}");
                await Task.Delay(delay, cancellationToken);
            }
        }
        throw new IOException("The file remained locked or unavailable after five attempts.", lastError);
    }

    private async Task<string?> CopyOnceAsync(
        AppSettings settings,
        string sourcePath,
        string relativePath,
        CancellationToken cancellationToken)
    {
        var desiredPath = _pathValidator.GetSafeDestinationPath(
            settings.DestinationFolder, relativePath);
        var destinationPath = ResolveConflict(sourcePath, desiredPath, settings.ConflictPolicy);
        if (destinationPath is null)
        {
            _logger.Info($"Skipped due to conflict policy: {relativePath}");
            return null;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        var temporaryPath = destinationPath + $".downloadbackup-{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var source = new FileStream(
                sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 128,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            await using (var destination = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 128,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await source.CopyToAsync(destination, 1024 * 128, cancellationToken);
                await destination.FlushAsync(cancellationToken);
            }

            File.SetLastWriteTimeUtc(temporaryPath, File.GetLastWriteTimeUtc(sourcePath));
            File.Move(temporaryPath, destinationPath, settings.ConflictPolicy == ConflictPolicy.OverwriteIfSourceNewer);
            return destinationPath;
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                try { File.Delete(temporaryPath); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    private static string? ResolveConflict(
        string sourcePath, string destinationPath, ConflictPolicy policy)
    {
        if (!File.Exists(destinationPath)) return destinationPath;
        return policy switch
        {
            ConflictPolicy.Skip => null,
            ConflictPolicy.OverwriteIfSourceNewer =>
                File.GetLastWriteTimeUtc(sourcePath) > File.GetLastWriteTimeUtc(destinationPath)
                    ? destinationPath : null,
            ConflictPolicy.KeepBoth => GetUniquePath(destinationPath),
            _ => throw new ArgumentOutOfRangeException(nameof(policy))
        };
    }

    public static string GetUniquePath(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var number = 2; number < int.MaxValue; number++)
        {
            var candidate = Path.Combine(directory, $"{name} ({number}){extension}");
            if (!File.Exists(candidate)) return candidate;
        }
        throw new IOException("No available conflict filename could be generated.");
    }

    private static async Task<bool> IsStableAsync(string path, CancellationToken cancellationToken)
    {
        var before = new FileInfo(path);
        if (!before.Exists) return false;
        var length = before.Length;
        var writeTime = before.LastWriteTimeUtc;
        await Task.Delay(750, cancellationToken);
        var after = new FileInfo(path);
        return after.Exists && after.Length == length && after.LastWriteTimeUtc == writeTime;
    }

    private IEnumerable<string> EnumerateFilesSafely(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            string[] files;
            string[] directories;
            try
            {
                files = Directory.GetFiles(directory);
                directories = Directory.GetDirectories(directory);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Error($"Could not read folder '{directory}'.", ex);
                continue;
            }
            foreach (var file in files) yield return file;
            foreach (var child in directories) pending.Push(child);
        }
    }

    private static BackupIndexEntry CreateEntry(
        string relativePath, string destinationRelativePath, FileInfo info, string result) =>
        new()
        {
            RelativePath = relativePath,
            DestinationRelativePath = destinationRelativePath,
            Size = info.Length,
            LastWriteTimeUtc = info.LastWriteTimeUtc,
            BackedUpAtUtc = DateTime.UtcNow,
            Result = result
        };

    private void RaiseProgress(string status, string? file, int pending, int errors) =>
        ProgressChanged?.Invoke(this, new BackupProgress(
            status, file, Math.Max(0, pending), errors, LastSuccessfulBackupUtc));
}
