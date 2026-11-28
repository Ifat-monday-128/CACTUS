using System.Threading;
using System.IO;
using System.Windows;
using DownloadBackup.Core;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace DownloadBackup.App;

public partial class App : Application
{
    private Mutex? _singleInstanceMutex;
    private bool _ownsMutex;
    private MonitoringService? _monitor;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _singleInstanceMutex = new Mutex(true, @"Local\CACTUS_GAME_ISS.SingleInstance", out var created);
        _ownsMutex = created;
        if (!created)
        {
            MessageBox.Show("CACTUS_GAME_ISS is already running.", "CACTUS_GAME_ISS");
            Shutdown();
            return;
        }

        try
        {
            // Composition root: all dependencies are injected through constructors.
            var store = new JsonFileStore();
            var logger = new JsonLogService(store.DataDirectory);
            var validator = new PathValidator();
            var filter = new IncompleteFileFilter();
            var backup = new BackupService(store, validator, filter, logger);
            _monitor = new MonitoringService(backup, logger);
            var startup = new StartupService();
            var diagnostics = new DiagnosticService();
            var settings = await store.LoadSettingsAsync();
            var playerCode = new PlayerCodeService();
            if (playerCode.EnsureInitialized(settings))
                await store.SaveSettingsAsync(settings);

            var window = new MainWindow(
                settings, store, validator, backup, _monitor, startup, diagnostics,
                playerCode, logger);
            MainWindow = window;
            if (settings.MonitoringEnabled &&
                Directory.Exists(settings.SourceFolder))
            {
                _monitor.Start(settings);
            }

            var background = e.Args.Any(
                value => string.Equals(value, "--background", StringComparison.OrdinalIgnoreCase));
            if (!background) window.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"CACTUS_GAME_ISS could not start.\n\n{ex.Message}",
                "CACTUS_GAME_ISS", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_monitor is not null) await _monitor.DisposeAsync();
        if (_ownsMutex) _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
