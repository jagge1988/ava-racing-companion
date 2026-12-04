using System.Windows;
using System.Windows.Threading;
using AvaRacingCompanion.App.Services;
using AvaRacingCompanion.App.Tray;
using AvaRacingCompanion.Core.Config;
using AvaRacingCompanion.Core.Logging;
using AvaRacingCompanion.Core.Services;
using AvaRacingCompanion.Core.Versioning;
using AvaRacingCompanion.Telemetry;
using AvaRacingCompanion.Telemetry.Api;
using AvaRacingCompanion.Updater;
using WpfApplication = System.Windows.Application;

namespace AvaRacingCompanion.App;

public partial class App : WpfApplication
{
    private readonly bool _startMinimized;
    private readonly SettingsStore _settingsStore = new();
    private readonly ISecureTokenStore _tokenStore = new WindowsDpapiTokenStore();
    private readonly IAutostartService _autostartService = new WindowsAutostartService();
    private readonly IUpdateService _updateService = new VelopackUpdateService();
    private readonly TelemetryApiClient _telemetryApiClient = new();
    private readonly TelemetryCoordinator _telemetryCoordinator;

    private AppSettings _settings = new();
    private string? _deviceToken;
    private TrayIconManager? _trayIcon;
    private MainWindow? _mainWindow;
    private DispatcherTimer? _updateTimer;
    private EventWaitHandle? _showWindowEvent;
    private RegisteredWaitHandle? _showWindowWaitRegistration;
    private bool _isExiting;

    public App(bool startMinimized = false)
    {
        _startMinimized = startMinimized;
        _telemetryCoordinator = new TelemetryCoordinator(apiClient: _telemetryApiClient);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AppLogger.Shared.Info("App", $"Starte {AppInfo.DisplayName} v{AppInfo.GetCurrentVersion()} (minimized={_startMinimized})");
        DispatcherUnhandledException += (_, args) =>
        {
            AppLogger.Shared.Error("App", "Unbehandelte UI-Exception", args.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                AppLogger.Shared.Error("App", "Unbehandelte AppDomain-Exception", ex);
            }
        };

        _settings = _settingsStore.Load();
        _deviceToken = _tokenStore.LoadToken();

        // Einmalige Migration aus v0.2.0/v0.2.1: Klartext-Token aus settings.json in DPAPI verschieben
        if (!string.IsNullOrWhiteSpace(_settings.DeviceToken))
        {
            _deviceToken = _settings.DeviceToken;
            _tokenStore.SaveToken(_deviceToken);
            _settings = _settings with { DeviceToken = null };
            _settingsStore.Save(_settings);
        }

        // Konsistenz: Falls kein DPAPI-Token mehr existiert, Pairing-Metadaten bereinigen
        if (string.IsNullOrWhiteSpace(_deviceToken) && _settings.PairedCustId.HasValue)
        {
            _settings = _settings with { PairedCustId = null, PairedDriverName = null };
            _settingsStore.Save(_settings);
        }

        var autostartActual = _autostartService.IsEnabled();
        if (autostartActual != _settings.LaunchAtStartup)
        {
            _settings = _settings with { LaunchAtStartup = autostartActual };
            _settingsStore.Save(_settings);
        }

        _trayIcon = new TrayIconManager();
        _trayIcon.OpenRequested += (_, _) => ShowMainWindow();
        _trayIcon.CheckForUpdatesRequested += async (_, _) => await RunUpdateCheckAsync(isManual: true);
        _trayIcon.OpenLogsRequested += (_, _) => AvaRacingCompanion.App.MainWindow.OpenLogLocation();
        _trayIcon.ExitRequested += (_, _) => ExitApplication();

        _mainWindow = new MainWindow(
            initialSettings: _settings,
            isPaired: !string.IsNullOrWhiteSpace(_deviceToken),
            onSettingsChanged: HandleSettingsChanged,
            onManualUpdateCheckRequested: () => RunUpdateCheckAsync(isManual: true),
            onApplyUpdateNowRequested: ApplyUpdateAndRestart,
            onTestConnectionRequested: url => _telemetryApiClient.CheckHealthAsync(url),
            onPairRequested: HandlePairRequestedAsync,
            onUnpairRequested: HandleUnpairRequested,
            onScanIbtRequested: () => _telemetryCoordinator.RequestManualIbtScan());

        _telemetryCoordinator.StatusChanged += status =>
        {
            if (!_isExiting)
            {
                Dispatcher.Invoke(() => _mainWindow?.ApplyTelemetryStatus(status));
            }
        };

        _telemetryCoordinator.AuthRevoked += () =>
        {
            if (!_isExiting)
            {
                Dispatcher.Invoke(HandleAuthRevoked);
            }
        };

        _telemetryCoordinator.Start(_settings, _deviceToken);

        RegisterShowWindowSignal();

        if (!_startMinimized)
        {
            ShowMainWindow();
        }

        StartPeriodicUpdateChecks();
        _ = RunStartupUpdateCheckAsync();
    }

    private void RegisterShowWindowSignal()
    {
        try
        {
            _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowWindowEventName);
            _showWindowWaitRegistration = ThreadPool.RegisterWaitForSingleObject(
                _showWindowEvent,
                (_, _) =>
                {
                    if (!_isExiting)
                    {
                        Dispatcher.Invoke(ShowMainWindow);
                    }
                },
                null,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }
        catch (Exception ex)
        {
            AppLogger.Shared.Warn("App", $"ShowWindow-Signal konnte nicht registriert werden: {ex.Message}");
        }
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null)
        {
            return;
        }

        if (!_mainWindow.IsVisible)
        {
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
    }

    private void HandleSettingsChanged(AppSettings updatedSettings)
    {
        var previousAutostart = _settings.LaunchAtStartup;
        _settings = (updatedSettings with { DeviceToken = null }).Normalized();
        _settingsStore.Save(_settings);
        _telemetryCoordinator.UpdateSettings(_settings, _deviceToken);

        if (previousAutostart != _settings.LaunchAtStartup)
        {
            _autostartService.SetEnabled(_settings.LaunchAtStartup);
        }

        if (_updateTimer is not null)
        {
            _updateTimer.Interval = TimeSpan.FromMinutes(_settings.UpdateCheckIntervalMinutes);
        }
    }

    private async Task<PairResult> HandlePairRequestedAsync(string serverUrl, string code)
    {
        var result = await _telemetryApiClient.ExchangePairingCodeAsync(
            serverUrl,
            code,
            Environment.MachineName);

        if (result.Success && result.Response is not null)
        {
            _deviceToken = result.Response.Token;
            _tokenStore.SaveToken(_deviceToken);

            _settings = (_settings with
            {
                ServerBaseUrl = serverUrl,
                DeviceToken = null,
                PairedDriverName = result.Response.DriverName,
                PairedCustId = result.Response.CustId
            }).Normalized();

            _settingsStore.Save(_settings);
            _telemetryCoordinator.UpdateSettings(_settings, _deviceToken);
            _mainWindow?.RefreshPairingUi(_settings, isPaired: true);
        }

        return result;
    }

    private void HandleUnpairRequested()
    {
        _deviceToken = null;
        _tokenStore.DeleteToken();

        _settings = (_settings with
        {
            DeviceToken = null,
            PairedDriverName = null,
            PairedCustId = null
        }).Normalized();

        _settingsStore.Save(_settings);
        _telemetryCoordinator.UpdateSettings(_settings, _deviceToken);
        _mainWindow?.RefreshPairingUi(_settings, isPaired: false);
    }

    private void HandleAuthRevoked()
    {
        _deviceToken = null;
        _tokenStore.DeleteToken();

        _settings = (_settings with
        {
            DeviceToken = null,
            PairedDriverName = null,
            PairedCustId = null
        }).Normalized();

        _settingsStore.Save(_settings);
        _telemetryCoordinator.UpdateSettings(_settings, _deviceToken);
        _mainWindow?.RefreshPairingUi(_settings, isPaired: false);
        _mainWindow?.ShowAuthRevokedWarning();
    }

    private void StartPeriodicUpdateChecks()
    {
        _updateTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(_settings.UpdateCheckIntervalMinutes)
        };
        _updateTimer.Tick += async (_, _) => await RunUpdateCheckAsync(isManual: false);
        _updateTimer.Start();
    }

    private async Task RunStartupUpdateCheckAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(3));
        if (!_isExiting)
        {
            await RunUpdateCheckAsync(isManual: false);
        }
    }

    private async Task RunUpdateCheckAsync(bool isManual)
    {
        _mainWindow?.SetUpdateCheckingState();

        var result = await _updateService.CheckForUpdatesAsync(
            _settings.UpdateBehavior,
            onDownloadProgress: progress =>
            {
                Dispatcher.Invoke(() => _mainWindow?.SetDownloadProgress(progress));
            });

        Dispatcher.Invoke(() => ApplyUpdateResult(result, isManual));
    }

    private void ApplyUpdateResult(UpdateCheckResult result, bool isManual)
    {
        _mainWindow?.ApplyUpdateCheckResult(result);

        if (result.Status == UpdateCheckStatus.UpdateAvailableNotifyOnly &&
            !string.IsNullOrWhiteSpace(result.AvailableVersion) &&
            !string.IsNullOrWhiteSpace(result.ReleaseUrl))
        {
            var alreadyNotified = string.Equals(
                _settings.LastNotifiedVersion,
                result.AvailableVersion,
                StringComparison.OrdinalIgnoreCase);

            if (isManual || !alreadyNotified)
            {
                _trayIcon?.ShowUpdateNotification(result.AvailableVersion, result.ReleaseUrl);

                if (!alreadyNotified)
                {
                    _settings = _settings with { LastNotifiedVersion = result.AvailableVersion };
                    _settingsStore.Save(_settings);
                }
            }
        }
        else if (result.Status == UpdateCheckStatus.UpdateDownloadedReadyToRestart &&
                 !string.IsNullOrWhiteSpace(result.AvailableVersion))
        {
            _trayIcon?.ShowUpdateReadyNotification(result.AvailableVersion);
        }
    }

    private void ApplyUpdateAndRestart()
    {
        if (!_updateService.HasPendingUpdate)
        {
            return;
        }

        _isExiting = true;
        _updateTimer?.Stop();
        _showWindowWaitRegistration?.Unregister(null);
        _showWindowEvent?.Dispose();
        _telemetryCoordinator.Dispose();
        _trayIcon?.Dispose();
        _updateService.ApplyPendingUpdateAndRestart();
    }

    private void ExitApplication()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        _updateTimer?.Stop();
        _showWindowWaitRegistration?.Unregister(null);
        _showWindowEvent?.Dispose();
        _telemetryCoordinator.Dispose();

        if (_updateService.HasPendingUpdate)
        {
            _updateService.ApplyPendingUpdateOnExit();
        }

        _trayIcon?.Dispose();
        _mainWindow?.AllowActualClose();
        _mainWindow?.Close();
        Shutdown();
    }
}
