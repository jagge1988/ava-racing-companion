using System.Threading;
using System.Windows;
using AvaRacingCompanion.Core.Logging;
using AvaRacingCompanion.Core.Versioning;
using Velopack;

namespace AvaRacingCompanion.App;

public static class Program
{
    public const string ShowWindowEventName = $"Local\\{AppInfo.AppId}_ShowWindow";

    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            // Pflicht für Velopack (nur bei Standalone-Installation, nicht bei MSIX / Microsoft Store):
            // Verarbeitet Install-, Update- und Uninstall-Hooks noch bevor WPF startet.
            if (!PackageRuntimeInfo.IsPackagedApp)
            {
                VelopackApp.Build().Run();
            }

            using var singleInstanceMutex = new Mutex(
                initiallyOwned: true,
                name: $"Local\\{AppInfo.AppId}",
                createdNew: out var createdNew);

            if (!createdNew)
            {
                // Bereits laufende Instanz (z. B. im System-Tray) in den Vordergrund holen
                TrySignalExistingInstance();
                return;
            }

            var startMinimized = args.Any(arg =>
                string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase));

            var app = new App(startMinimized);
            app.InitializeComponent();
            app.Run();
        }
        catch (Exception ex)
        {
            AppLogger.Shared.Error("App", "Fataler Startfehler", ex);
            try
            {
                MessageBox.Show(
                    $"AVA Racing Companion konnte nicht gestartet werden:\n\n{ex.Message}\n\nDetails im Log: {AppLogger.Shared.LogFilePath}",
                    AppInfo.DisplayName,
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            catch
            {
                // Ignorieren, falls kein UI-Kontext verfügbar ist
            }
        }
    }

    private static void TrySignalExistingInstance()
    {
        try
        {
            using var existingEvent = EventWaitHandle.OpenExisting(ShowWindowEventName);
            existingEvent.Set();
        }
        catch
        {
            // Ignorieren, falls bestehende Instanz gerade erst startet oder beendet
        }
    }
}
