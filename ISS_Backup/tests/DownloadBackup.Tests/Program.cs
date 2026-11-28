using DownloadBackup.Core;

var tests = new (string Name, Func<Task> Run)[]
{
    ("Path validation rejects same folder", PathValidationRejectsSame),
    ("Path validation rejects nested destination", PathValidationRejectsNested),
    ("Path traversal is contained", PathTraversalIsContained),
    ("Player code is initialized and verified securely", PlayerCodeWorks),
    ("Automatic lock setting is persisted", AutoLockSettingIsPersisted),
    ("Incomplete download extensions are filtered", IncompleteDownloadsAreFiltered),
    ("Conflict naming keeps both", ConflictNamingKeepsBoth),
    ("Starting monitoring skips existing files", StartingMonitoringSkipsExisting),
    ("Files created after the baseline are copied", FilesAfterBaselineAreCopied),
    ("Resuming monitoring skips files added while paused", ResumeSkipsPausedFiles),
    ("Index comparison prevents duplicate copies", IndexPreventsDuplicateCopies),
    ("Source deletion never deletes destination", SourceDeletionNeverDeletesDestination),
    ("Subfolder structure is preserved", SubfolderStructureIsPreserved),
    ("Disconnected destination reports failure safely", DisconnectedDestinationIsSafe)
};

var failures = 0;
foreach (var test in tests)
{
    try
    {
        await test.Run();
        Console.WriteLine($"PASS  {test.Name}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine($"FAIL  {test.Name}");
        Console.WriteLine($"      {ex.Message}");
    }
}

Console.WriteLine();
Console.WriteLine($"{tests.Length - failures}/{tests.Length} tests passed.");
return failures == 0 ? 0 : 1;

static Task PathValidationRejectsSame()
{
    using var scope = new TempScope();
    var result = new PathValidator().Validate(scope.Source, scope.Source);
    Assert.False(result.IsValid);
    return Task.CompletedTask;
}

static Task PathValidationRejectsNested()
{
    using var scope = new TempScope();
    var nested = Path.Combine(scope.Source, "backup");
    var result = new PathValidator().Validate(scope.Source, nested);
    Assert.False(result.IsValid);
    return Task.CompletedTask;
}

static Task PathTraversalIsContained()
{
    using var scope = new TempScope();
    Assert.Throws<InvalidOperationException>(() =>
        new PathValidator().GetSafeDestinationPath(scope.Destination, @"..\escaped.txt"));
    return Task.CompletedTask;
}

static Task PlayerCodeWorks()
{
    var settings = new AppSettings();
    var service = new PlayerCodeService();
    Assert.True(service.EnsureInitialized(settings));
    Assert.True(service.Verify(settings, "1245"));
    Assert.False(service.Verify(settings, "wrong"));
    Assert.False(settings.PlayerCodeHash.Contains("1245", StringComparison.Ordinal));
    Assert.False(service.EnsureInitialized(settings));
    return Task.CompletedTask;
}

static async Task AutoLockSettingIsPersisted()
{
    using var scope = new TempScope();
    var store = new JsonFileStore(scope.Data);
    var settings = new AppSettings { AutoLockMinutes = 10, AutoExitMinutes = 30 };
    await store.SaveSettingsAsync(settings);
    var loaded = await store.LoadSettingsAsync();
    Assert.Equal(10, loaded.AutoLockMinutes);
    Assert.Equal(30, loaded.AutoExitMinutes);
}

static Task IncompleteDownloadsAreFiltered()
{
    var filter = new IncompleteFileFilter();
    foreach (var extension in new[] { ".crdownload", ".part", ".partial", ".tmp", ".download" })
        Assert.True(filter.ShouldIgnore("file" + extension));
    Assert.False(filter.ShouldIgnore("complete.zip"));
    return Task.CompletedTask;
}

static Task ConflictNamingKeepsBoth()
{
    using var scope = new TempScope();
    var original = Path.Combine(scope.Destination, "report.pdf");
    File.WriteAllText(original, "one");
    var unique = BackupService.GetUniquePath(original);
    Assert.Equal(Path.Combine(scope.Destination, "report (2).pdf"), unique);
    return Task.CompletedTask;
}

static async Task StartingMonitoringSkipsExisting()
{
    using var scope = new TempScope();
    File.WriteAllText(Path.Combine(scope.Source, "already-here.txt"), "old");
    var result = await scope.CreateBackupService().RunAsync(scope.Settings, includeExisting: false);
    Assert.Equal(0, result.Copied);
    Assert.False(File.Exists(Path.Combine(scope.Destination, "already-here.txt")));
}

static async Task FilesAfterBaselineAreCopied()
{
    using var scope = new TempScope();
    var service = scope.CreateBackupService();
    await service.RunAsync(scope.Settings, includeExisting: false);
    File.WriteAllText(Path.Combine(scope.Source, "new-download.zip"), "new");
    var result = await service.RunAsync(scope.Settings, includeExisting: true);
    Assert.Equal(1, result.Copied);
    Assert.True(File.Exists(Path.Combine(scope.Destination, "new-download.zip")));
}

static async Task ResumeSkipsPausedFiles()
{
    using var scope = new TempScope();
    var service = scope.CreateBackupService();
    await service.RunAsync(scope.Settings, includeExisting: false);
    File.WriteAllText(Path.Combine(scope.Source, "arrived-while-paused.txt"), "paused");
    await service.RunAsync(scope.Settings, includeExisting: false);
    var result = await service.RunAsync(scope.Settings, includeExisting: true);
    Assert.Equal(0, result.Copied);
    Assert.False(File.Exists(Path.Combine(scope.Destination, "arrived-while-paused.txt")));
}

static async Task IndexPreventsDuplicateCopies()
{
    using var scope = new TempScope();
    File.WriteAllText(Path.Combine(scope.Source, "data.txt"), "content");
    var first = await scope.CreateBackupService().RunAsync(scope.Settings, true);
    var second = await scope.CreateBackupService().RunAsync(scope.Settings, true);
    Assert.Equal(1, first.Copied);
    Assert.Equal(0, second.Copied);
    Assert.Equal(1, Directory.GetFiles(scope.Destination).Length);
}

static async Task SourceDeletionNeverDeletesDestination()
{
    using var scope = new TempScope();
    var sourceFile = Path.Combine(scope.Source, "keep-me.txt");
    var destinationFile = Path.Combine(scope.Destination, "keep-me.txt");
    File.WriteAllText(sourceFile, "backup");
    await scope.CreateBackupService().RunAsync(scope.Settings, true);
    File.Delete(sourceFile);
    await scope.CreateBackupService().RunAsync(scope.Settings, true);
    Assert.True(File.Exists(destinationFile));
    Assert.Equal("backup", File.ReadAllText(destinationFile));
}

static async Task SubfolderStructureIsPreserved()
{
    using var scope = new TempScope();
    var nested = Path.Combine(scope.Source, "projects", "game");
    Directory.CreateDirectory(nested);
    File.WriteAllText(Path.Combine(nested, "build.zip"), "data");
    await scope.CreateBackupService().RunAsync(scope.Settings, true);
    Assert.True(File.Exists(Path.Combine(scope.Destination, "projects", "game", "build.zip")));
}

static async Task DisconnectedDestinationIsSafe()
{
    using var scope = new TempScope();
    File.WriteAllText(Path.Combine(scope.Source, "later.txt"), "data");
    Directory.Delete(scope.Destination, true);
    await Assert.ThrowsAsync<DirectoryNotFoundException>(
        () => scope.CreateBackupService().RunAsync(scope.Settings, true));
    Assert.True(File.Exists(Path.Combine(scope.Source, "later.txt")));
}

file sealed class TempScope : IDisposable
{
    private readonly string _root =
        Path.Combine(Path.GetTempPath(), "DownloadBackupTests", Guid.NewGuid().ToString("N"));
    public string Source { get; }
    public string Destination { get; }
    public string Data { get; }
    public AppSettings Settings { get; }

    public TempScope()
    {
        Source = Path.Combine(_root, "source");
        Destination = Path.Combine(_root, "destination");
        Data = Path.Combine(_root, "appdata");
        Directory.CreateDirectory(Source);
        Directory.CreateDirectory(Destination);
        Settings = new AppSettings
        {
            SourceFolder = Source,
            DestinationFolder = Destination,
            ConflictPolicy = ConflictPolicy.KeepBoth,
            ScanIntervalSeconds = 10
        };
    }

    public BackupService CreateBackupService()
    {
        var store = new JsonFileStore(Data);
        return new BackupService(
            store, new PathValidator(), new IncompleteFileFilter(), new TestLogger());
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

file sealed class TestLogger : IAppLogger
{
    private readonly List<ActivityEntry> _entries = [];
    public event EventHandler<ActivityEntry>? EntryWritten;
    public IReadOnlyList<ActivityEntry> RecentEntries => _entries;
    public string LogDirectory => "";
    public void Info(string message) => Add("Information", message);
    public void Warning(string message) => Add("Warning", message);
    public void Error(string message, Exception? exception = null) =>
        Add("Error", exception is null ? message : $"{message}: {exception.Message}");
    private void Add(string level, string message)
    {
        var entry = new ActivityEntry(DateTime.UtcNow, level, message);
        _entries.Add(entry);
        EntryWritten?.Invoke(this, entry);
    }
}

file static class Assert
{
    public static void True(bool value)
    {
        if (!value) throw new InvalidOperationException("Expected true, but was false.");
    }

    public static void False(bool value) => True(!value);

    public static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"Expected '{expected}', but got '{actual}'.");
    }

    public static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected exception {typeof(T).Name}.");
    }

    public static async Task ThrowsAsync<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected exception {typeof(T).Name}.");
    }
}
