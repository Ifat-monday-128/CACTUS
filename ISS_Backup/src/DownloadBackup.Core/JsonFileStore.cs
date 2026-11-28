using System.Text.Json;

namespace DownloadBackup.Core;

public sealed class JsonFileStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string DataDirectory { get; }
    public string SettingsPath => Path.Combine(DataDirectory, "settings.json");
    public string IndexPath => Path.Combine(DataDirectory, "index.json");

    public JsonFileStore(string? dataDirectory = null)
    {
        DataDirectory = dataDirectory ?? GetDefaultDataDirectory();
        if (dataDirectory is null) MigrateLegacyData(DataDirectory);
    }

    private static string GetDefaultDataDirectory() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CACTUS_GAME_ISS");

    private static void MigrateLegacyData(string newDirectory)
    {
        if (Directory.Exists(newDirectory)) return;
        var legacyDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DownloadBackup");
        if (!Directory.Exists(legacyDirectory)) return;

        try
        {
            Directory.CreateDirectory(newDirectory);
            foreach (var fileName in new[] { "settings.json", "index.json" })
            {
                var source = Path.Combine(legacyDirectory, fileName);
                var destination = Path.Combine(newDirectory, fileName);
                if (File.Exists(source)) File.Copy(source, destination, overwrite: false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Migration is best-effort; defaults are safe if legacy data is unavailable.
        }
    }

    public async Task<AppSettings> LoadSettingsAsync(CancellationToken cancellationToken = default)
    {
        var settings = await ReadAsync<AppSettings>(SettingsPath, cancellationToken);
        return settings ?? new AppSettings();
    }

    public Task SaveSettingsAsync(AppSettings settings, CancellationToken cancellationToken = default) =>
        WriteAtomicAsync(SettingsPath, settings, cancellationToken);

    public async Task<BackupIndex> LoadIndexAsync(CancellationToken cancellationToken = default)
    {
        var index = await ReadAsync<BackupIndex>(IndexPath, cancellationToken);
        if (index is null) return new BackupIndex();
        return new BackupIndex
        {
            Files = new Dictionary<string, BackupIndexEntry>(index.Files, StringComparer.OrdinalIgnoreCase)
        };
    }

    public Task SaveIndexAsync(BackupIndex index, CancellationToken cancellationToken = default) =>
        WriteAtomicAsync(IndexPath, index, cancellationToken);

    private static async Task<T?> ReadAsync<T>(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path)) return default;
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return await JsonSerializer.DeserializeAsync<T>(stream, Options, cancellationToken);
        }
        catch (JsonException)
        {
            var corruptPath = path + $".corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}";
            File.Move(path, corruptPath, true);
            return default;
        }
    }

    private static async Task WriteAtomicAsync<T>(
        string path, T value, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + ".new";
        await using (var stream = new FileStream(
            temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920,
            FileOptions.Asynchronous | FileOptions.WriteThrough))
        {
            await JsonSerializer.SerializeAsync(stream, value, Options, cancellationToken);
        }
        File.Move(temporaryPath, path, true);
    }
}
