using System.Threading;
using AvaRacingCompanion.Core.Versioning;
using Velopack;

namespace AvaRacingCompanion.App;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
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
            return;
        }

        var startMinimized = args.Any(arg =>
            string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase));

        var app = new App(startMinimized);
        app.InitializeComponent();
        app.Run();
    }
}
