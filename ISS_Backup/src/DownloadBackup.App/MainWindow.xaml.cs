using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using DownloadBackup.Core;
using Application = System.Windows.Application;
using Canvas = System.Windows.Controls.Canvas;
using Clipboard = System.Windows.Clipboard;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;

namespace DownloadBackup.App;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly JsonFileStore _store;
    private readonly PathValidator _validator;
    private readonly BackupService _backup;
    private readonly MonitoringService _monitor;
    private readonly StartupService _startup;
    private readonly DiagnosticService _diagnostics;
    private readonly PlayerCodeService _playerCode;
    private readonly IAppLogger _logger;
    private readonly System.Windows.Forms.NotifyIcon _trayIcon;
    private readonly DispatcherTimer _gameTimer;
    private readonly DispatcherTimer _autoLockTimer;
    private readonly CancellationTokenSource _windowLifetimeCts = new();
    private readonly Random _random = new();
    private bool _reallyExit;
    private bool _isJumping;
    private double _jumpVelocity;
    private double _runnerBottom = 73;
    private double _obstacleLeft = 700;
    private double _obstacleLeftTwo = 1120;
    private double _cloudOneLeft = 520;
    private double _cloudTwoLeft = 160;
    private double _gameSpeed = 7;
    private int _gameScore;
    private int _highScore;
    private int _animationFrame;
    private bool _gameOver;
    private DateTime _lastDashboardActivityUtc = DateTime.UtcNow;
    private Task<BackupRunResult>? _manualBackupTask;
    private bool _exitInProgress;

    public MainWindow(
        AppSettings settings,
        JsonFileStore store,
        PathValidator validator,
        BackupService backup,
        MonitoringService monitor,
        StartupService startup,
        DiagnosticService diagnostics,
        PlayerCodeService playerCode,
        IAppLogger logger)
    {
        InitializeComponent();
        _settings = settings;
        _store = store;
        _validator = validator;
        _backup = backup;
        _monitor = monitor;
        _startup = startup;
        _diagnostics = diagnostics;
        _playerCode = playerCode;
        _logger = logger;

        SourceTextBox.Text = settings.SourceFolder;
        DestinationTextBox.Text = settings.DestinationFolder;
        IntervalTextBox.Text = settings.ScanIntervalSeconds.ToString();
        AutoLockComboBox.Text = settings.AutoLockMinutes == 0
            ? "Off" : settings.AutoLockMinutes.ToString();
        AutoExitComboBox.Text = settings.AutoExitMinutes == 0
            ? "Off" : settings.AutoExitMinutes.ToString();
        StartupCheckBox.IsChecked = settings.StartWithWindows;
        ConflictComboBox.SelectedValue = settings.ConflictPolicy.ToString();
        SetMonitoringUi(settings.MonitoringEnabled);

        _backup.ProgressChanged += Backup_ProgressChanged;
        _logger.EntryWritten += Logger_EntryWritten;
        foreach (var item in logger.RecentEntries) AddActivity(item);

        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Text = "CACTUS_GAME_ISS",
            Icon = System.Drawing.SystemIcons.Application,
            Visible = true,
            ContextMenuStrip = BuildTrayMenu()
        };
        _trayIcon.DoubleClick += (_, _) => ShowFromTray();
        Closing += MainWindow_Closing;
        Loaded += (_, _) => ResetGame();
        GameCanvas.SizeChanged += (_, _) =>
        {
            GroundLine.Width = Math.Max(0, GameCanvas.ActualWidth);
            Canvas.SetLeft(GameOverPanel, Math.Max(20, (GameCanvas.ActualWidth - 220) / 2));
        };

        _gameTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _gameTimer.Tick += GameTimer_Tick;

        _autoLockTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _autoLockTimer.Tick += AutoLockTimer_Tick;
        _autoLockTimer.Start();
        PreviewMouseDown += (_, _) => RegisterDashboardActivity();
        LockDashboard();
    }

    private System.Windows.Forms.ContextMenuStrip BuildTrayMenu()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Open settings", null, (_, _) => Dispatcher.Invoke(ShowFromTray));
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) =>
            Dispatcher.BeginInvoke(new Action(async () => await ExitApplicationAsync())));
        return menu;
    }

    private void BrowseSource_Click(object sender, RoutedEventArgs e) =>
        PickFolder(SourceTextBox, "Choose the folder to monitor");

    private void BrowseDestination_Click(object sender, RoutedEventArgs e) =>
        PickFolder(DestinationTextBox, "Choose the backup destination");

    private static void PickFolder(System.Windows.Controls.TextBox target, string description)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = description,
            UseDescriptionForTitle = true,
            SelectedPath = Directory.Exists(target.Text) ? target.Text : ""
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            target.Text = dialog.SelectedPath;
    }

    private async void StartPause_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_monitor.IsRunning)
            {
                await _monitor.StopAsync();
                _settings.MonitoringEnabled = false;
                await _store.SaveSettingsAsync(_settings);
                SetMonitoringUi(false);
                return;
            }

            if (!await SaveSettingsAsync()) return;
            Directory.CreateDirectory(_settings.DestinationFolder);
            _settings.MonitoringEnabled = true;
            await _store.SaveSettingsAsync(_settings);
            _monitor.Start(_settings);
            SetMonitoringUi(true);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void RunNow_Click(object sender, RoutedEventArgs e) => await RunNowAsync();

    private async void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!await SaveSettingsAsync()) return;
            RegisterDashboardActivity();
            MessageBox.Show(
                "Settings saved.",
                "CACTUS_GAME_ISS", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async Task RunNowAsync()
    {
        try
        {
            if (!_monitor.IsRunning)
            {
                ShowError("Start monitoring first. Existing files are skipped when monitoring starts.");
                return;
            }
            if (!await SaveSettingsAsync()) return;
            Directory.CreateDirectory(_settings.DestinationFolder);
            _manualBackupTask = _backup.RunAsync(
                _settings, includeExisting: true, _windowLifetimeCts.Token);
            await _manualBackupTask;
        }
        catch (OperationCanceledException) when (_windowLifetimeCts.IsCancellationRequested) { }
        catch (Exception ex) { ShowError(ex.Message); }
        finally { _manualBackupTask = null; }
    }

    private async Task<bool> SaveSettingsAsync()
    {
        var validation = _validator.Validate(SourceTextBox.Text, DestinationTextBox.Text);
        if (!validation.IsValid)
        {
            ShowError(validation.Message);
            return false;
        }
        if (!Directory.Exists(SourceTextBox.Text))
        {
            ShowError("The source folder does not exist or is unavailable.");
            return false;
        }
        if (!int.TryParse(IntervalTextBox.Text, out var interval) || interval is < 10 or > 86400)
        {
            ShowError("Scan interval must be between 10 and 86,400 seconds.");
            return false;
        }
        var autoLockText = AutoLockComboBox.Text.Trim();
        if (!TryParseTimerMinutes(autoLockText, out var autoLockMinutes))
        {
            ShowError("Auto-lock must be Off or a number from 1 to 1,440 minutes.");
            return false;
        }
        var autoExitText = AutoExitComboBox.Text.Trim();
        if (!TryParseTimerMinutes(autoExitText, out var autoExitMinutes))
        {
            ShowError("Auto-stop and exit must be Off or a number from 1 to 1,440 minutes.");
            return false;
        }

        _settings.SourceFolder = Path.GetFullPath(SourceTextBox.Text);
        _settings.DestinationFolder = Path.GetFullPath(DestinationTextBox.Text);
        _settings.ScanIntervalSeconds = interval;
        _settings.AutoLockMinutes = autoLockMinutes;
        _settings.AutoExitMinutes = autoExitMinutes;
        _settings.StartWithWindows = StartupCheckBox.IsChecked == true;
        _settings.ConflictPolicy = Enum.TryParse<ConflictPolicy>(
            ConflictComboBox.SelectedValue?.ToString(), out var policy)
            ? policy : ConflictPolicy.KeepBoth;

        _startup.SetEnabled(_settings.StartWithWindows, Environment.ProcessPath!);
        await _store.SaveSettingsAsync(_settings);
        return true;
    }

    private void OpenDestination_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!Directory.Exists(DestinationTextBox.Text))
                throw new DirectoryNotFoundException("The destination folder is unavailable.");
            Process.Start(new ProcessStartInfo
            {
                FileName = DestinationTextBox.Text,
                UseShellExecute = true
            });
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void CopyDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(_diagnostics.Create(_settings, _backup, _monitor));
        MessageBox.Show("Diagnostic information was copied without folder paths or file contents.",
            "CACTUS_GAME_ISS", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Backup_ProgressChanged(object? sender, BackupProgress progress) =>
        Dispatcher.Invoke(() =>
        {
            StatusTextBlock.Text = $"Status: {progress.Status}";
            CurrentFileTextBlock.Text = $"Current file: {progress.CurrentFile ?? "—"}";
            LastBackupTextBlock.Text = progress.LastSuccessfulBackupUtc is null
                ? "Last successful backup: —"
                : $"Last successful backup: {progress.LastSuccessfulBackupUtc.Value.ToLocalTime():g}";
            CountsTextBlock.Text = $"Pending: {progress.PendingCount}   Errors: {progress.ErrorCount}";
        });

    private void Logger_EntryWritten(object? sender, ActivityEntry entry) =>
        Dispatcher.Invoke(() => AddActivity(entry));

    private void AddActivity(ActivityEntry entry)
    {
        ActivityListBox.Items.Insert(0,
            $"{entry.TimestampUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss} [{entry.Level}] {entry.Message}");
        while (ActivityListBox.Items.Count > 100)
            ActivityListBox.Items.RemoveAt(ActivityListBox.Items.Count - 1);
    }

    private void SetMonitoringUi(bool running)
    {
        StartPauseButton.Content = running ? "Pause monitoring" : "Start monitoring";
        StatusTextBlock.Text = running ? "Status: Monitoring" : "Status: Paused";
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_reallyExit) return;
        e.Cancel = true;
        LockDashboard();
        Hide();
        _trayIcon.ShowBalloonTip(
            1500, "CACTUS_GAME_ISS", "Monitoring continues in the notification area.",
            System.Windows.Forms.ToolTipIcon.Info);
    }

    private void ShowFromTray()
    {
        LockDashboard();
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private async void Exit_Click(object sender, RoutedEventArgs e) => await ExitApplicationAsync();

    private async Task ExitApplicationAsync()
    {
        if (_exitInProgress) return;
        _exitInProgress = true;
        _reallyExit = true;
        IsEnabled = false;
        _windowLifetimeCts.Cancel();
        await _monitor.StopAsync();
        if (_manualBackupTask is not null)
        {
            try { await _manualBackupTask; }
            catch (OperationCanceledException) { }
        }
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _autoLockTimer.Stop();
        _gameTimer.Stop();
        Application.Current.Shutdown();
    }

    private void LockDashboard()
    {
        DashboardPanel.Visibility = Visibility.Collapsed;
        LockScreenPanel.Visibility = Visibility.Visible;
        PlayerCodePanel.Visibility = Visibility.Collapsed;
        PlayerCodeBox.Clear();
        PlayerCodeErrorText.Visibility = Visibility.Collapsed;
        Title = "Cactus Runner";
        ResetGame();
        _gameTimer?.Start();
        Focus();
    }

    private void UnlockCactus_Click(object sender, RoutedEventArgs e)
    {
        PlayerCodePanel.Visibility = Visibility.Visible;
        PlayerCodeBox.Clear();
        PlayerCodeErrorText.Visibility = Visibility.Collapsed;
        PlayerCodeBox.Focus();
    }

    private void UnlockPlayerCode_Click(object sender, RoutedEventArgs e) => TryUnlockDashboard();

    private void PlayerCodeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        TryUnlockDashboard();
        e.Handled = true;
    }

    private void TryUnlockDashboard()
    {
        if (!_playerCode.Verify(_settings, PlayerCodeBox.Password))
        {
            PlayerCodeErrorText.Visibility = Visibility.Visible;
            PlayerCodeBox.SelectAll();
            PlayerCodeBox.Focus();
            return;
        }

        PlayerCodePanel.Visibility = Visibility.Collapsed;
        LockScreenPanel.Visibility = Visibility.Collapsed;
        DashboardPanel.Visibility = Visibility.Visible;
        _gameTimer.Stop();
        RegisterDashboardActivity();
        Title = "CACTUS_GAME_ISS";
    }

    private void CancelPlayerCode_Click(object sender, RoutedEventArgs e)
    {
        PlayerCodePanel.Visibility = Visibility.Collapsed;
        PlayerCodeBox.Clear();
        PlayerCodeErrorText.Visibility = Visibility.Collapsed;
        Focus();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        RegisterDashboardActivity();
        if (LockScreenPanel.Visibility != Visibility.Visible ||
            PlayerCodePanel.Visibility == Visibility.Visible ||
            e.Key != Key.Space)
            return;

        if (_gameOver)
        {
            ResetGame();
            e.Handled = true;
            return;
        }

        if (!_isJumping)
        {
            _isJumping = true;
            _jumpVelocity = 17;
        }
        e.Handled = true;
    }

    private void GameTimer_Tick(object? sender, EventArgs e)
    {
        if (!IsVisible || LockScreenPanel.Visibility != Visibility.Visible) return;
        if (_gameOver) return;

        var width = Math.Max(760, GameCanvas.ActualWidth);
        GroundLine.Width = width;
        _gameSpeed = Math.Min(14, 7 + (_gameScore / 1800.0));

        _obstacleLeft -= _gameSpeed;
        if (_obstacleLeft < -50)
        {
            _obstacleLeft = Math.Max(
                width + _random.Next(120, 420), _obstacleLeftTwo + _random.Next(320, 560));
            _gameScore += 100;
        }
        Canvas.SetLeft(RunnerCactusObstacle, _obstacleLeft);

        _obstacleLeftTwo -= _gameSpeed;
        if (_obstacleLeftTwo < -70)
        {
            _obstacleLeftTwo = Math.Max(
                width + _random.Next(180, 500), _obstacleLeft + _random.Next(340, 620));
            _gameScore += 100;
        }
        Canvas.SetLeft(RunnerCactusObstacleTwo, _obstacleLeftTwo);

        _cloudOneLeft -= _gameSpeed * 0.10;
        if (_cloudOneLeft < -80) _cloudOneLeft = width + _random.Next(120, 400);
        Canvas.SetLeft(GameCloudOne, _cloudOneLeft);
        _cloudTwoLeft -= _gameSpeed * 0.06;
        if (_cloudTwoLeft < -70) _cloudTwoLeft = width + _random.Next(300, 650);
        Canvas.SetLeft(GameCloudTwo, _cloudTwoLeft);

        MoveGroundDash(GroundDashOne, width, _gameSpeed);
        MoveGroundDash(GroundDashTwo, width, _gameSpeed);
        MoveGroundDash(GroundDashThree, width, _gameSpeed);

        if (_isJumping)
        {
            _runnerBottom += _jumpVelocity;
            _jumpVelocity -= 0.9;
            if (_runnerBottom <= 73)
            {
                _runnerBottom = 73;
                _jumpVelocity = 0;
                _isJumping = false;
            }
            Canvas.SetBottom(RunnerCharacter, _runnerBottom);
        }
        else
        {
            _animationFrame++;
            var alternate = (_animationFrame / 6) % 2 == 0;
            Canvas.SetTop(RunnerLegFront, alternate ? 39 : 43);
            Canvas.SetTop(RunnerLegBack, alternate ? 43 : 39);
        }

        _gameScore++;
        GameScoreText.Text = $"HI {(_highScore / 10):D5}  {(_gameScore / 10):D5}";

        var hitsFirst = _obstacleLeft < 164 && _obstacleLeft + 38 > 111;
        var hitsSecond = _obstacleLeftTwo < 164 && _obstacleLeftTwo + 58 > 111;
        if ((hitsFirst || hitsSecond) && _runnerBottom < 124)
        {
            _highScore = Math.Max(_highScore, _gameScore);
            _gameOver = true;
            GameOverPanel.Visibility = Visibility.Visible;
            GameScoreText.Text = $"HI {(_highScore / 10):D5}  {(_gameScore / 10):D5}";
        }
    }

    private void ResetGame()
    {
        _gameScore = 0;
        _runnerBottom = 73;
        _jumpVelocity = 0;
        _isJumping = false;
        _gameOver = false;
        _gameSpeed = 7;
        _animationFrame = 0;
        var width = Math.Max(700, GameCanvas?.ActualWidth ?? 700);
        _obstacleLeft = width + 100;
        _obstacleLeftTwo = width + 620;
        _cloudOneLeft = width * 0.65;
        _cloudTwoLeft = width * 0.25;
        if (RunnerCharacter is not null) Canvas.SetBottom(RunnerCharacter, _runnerBottom);
        if (RunnerCactusObstacle is not null) Canvas.SetLeft(RunnerCactusObstacle, _obstacleLeft);
        if (RunnerCactusObstacleTwo is not null)
            Canvas.SetLeft(RunnerCactusObstacleTwo, _obstacleLeftTwo);
        if (GameCloudOne is not null) Canvas.SetLeft(GameCloudOne, _cloudOneLeft);
        if (GameCloudTwo is not null) Canvas.SetLeft(GameCloudTwo, _cloudTwoLeft);
        if (RunnerLegFront is not null) Canvas.SetTop(RunnerLegFront, 39);
        if (RunnerLegBack is not null) Canvas.SetTop(RunnerLegBack, 43);
        if (GameOverPanel is not null) GameOverPanel.Visibility = Visibility.Collapsed;
        if (GameScoreText is not null)
            GameScoreText.Text = $"HI {(_highScore / 10):D5}  00000";
    }

    private static void MoveGroundDash(
        System.Windows.UIElement dash, double canvasWidth, double speed)
    {
        var left = Canvas.GetLeft(dash);
        if (double.IsNaN(left)) left = canvasWidth;
        left -= speed;
        if (left < -80) left = canvasWidth + 80;
        Canvas.SetLeft(dash, left);
    }

    private void RegisterDashboardActivity()
    {
        if (DashboardPanel.Visibility == Visibility.Visible)
            _lastDashboardActivityUtc = DateTime.UtcNow;
    }

    private async void AutoLockTimer_Tick(object? sender, EventArgs e)
    {
        var idleFor = DateTime.UtcNow - _lastDashboardActivityUtc;
        if (_settings.AutoExitMinutes > 0 &&
            idleFor >= TimeSpan.FromMinutes(_settings.AutoExitMinutes))
        {
            await ExitApplicationAsync();
            return;
        }

        if (DashboardPanel.Visibility == Visibility.Visible &&
            _settings.AutoLockMinutes > 0 &&
            idleFor >= TimeSpan.FromMinutes(_settings.AutoLockMinutes))
            LockDashboard();
    }

    private static bool TryParseTimerMinutes(string text, out int minutes)
    {
        if (string.Equals(text, "Off", StringComparison.OrdinalIgnoreCase))
        {
            minutes = 0;
            return true;
        }
        return int.TryParse(text, out minutes) && minutes is >= 1 and <= 1440;
    }

    private static void ShowError(string message) =>
        MessageBox.Show(message, "CACTUS_GAME_ISS", MessageBoxButton.OK, MessageBoxImage.Warning);
}
