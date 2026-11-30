using System.Runtime.InteropServices;

namespace AvaRacingCompanion.Core.Versioning;

/// <summary>
/// Erkennt, ob die Anwendung als verpackte Microsoft-Store-/MSIX-App läuft.
/// </summary>
public static class PackageRuntimeInfo
{
    private const int ErrorInsufficientBuffer = 122;
    private const int AppModelErrorNoPackage = 15700;

    private static readonly Lazy<bool> IsPackagedLazy = new(DetectIsPackaged);

    public static bool IsPackagedApp => IsPackagedLazy.Value;

    private static bool DetectIsPackaged()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            var length = 0;
            var result = GetCurrentPackageFullName(ref length, IntPtr.Zero);
            return result is 0 or ErrorInsufficientBuffer && result != AppModelErrorNoPackage;
        }
        catch
        {
            return false;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, IntPtr packageFullName);
}
