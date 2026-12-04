using AvaRacingCompanion.Core.Config;
using AvaRacingCompanion.Updater;
using Xunit;

namespace AvaRacingCompanion.Core.Tests;

public sealed class VelopackUpdateServiceTests
{
    [Fact]
    public async Task PackagedStoreApp_DoesNotThrowWithoutVelopackLocator_AndReportsStoreManaged()
    {
        var service = new VelopackUpdateService(currentVersion: "0.2.8", isPackagedAppOverride: true);

        Assert.False(service.IsInstalledViaVelopack);
        var result = await service.CheckForUpdatesAsync(UpdateBehavior.AutoUpdate);

        Assert.Equal(UpdateCheckStatus.UpToDate, result.Status);
        Assert.Contains("Microsoft Store", result.Message ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnpackagedWithoutVelopackLocator_DoesNotThrowOnStartup()
    {
        var service = new VelopackUpdateService(currentVersion: "0.2.8", isPackagedAppOverride: false);

        var result = await service.CheckForUpdatesAsync(UpdateBehavior.AutoUpdate);

        Assert.Equal(UpdateCheckStatus.NotInstalledViaVelopack, result.Status);
    }
}
