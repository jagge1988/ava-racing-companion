using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using AvaRacingCompanion.Core.Versioning;

namespace AvaRacingCompanion.App.Tray;

/// <summary>
/// Reines Win32-System-Tray-Icon (Shell_NotifyIconW + natives Kontextmenü),
/// komplett ohne System.Windows.Forms-Abhängigkeit (~12 MB kleineres Publish-Paket).
/// </summary>
public sealed class TrayIconManager : IDisposable
{
    private const int WmApp = 0x8000;
    private const int CallbackMessage = WmApp + 1;
    private const int WmLButtonDblClk = 0x0203;
    private const int WmRButtonUp = 0x0205;
    private const int NinBalloonUserClick = 0x0405;

    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;

    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint NifInfo = 0x00000010;
    private const uint NiifInfo = 0x00000001;

    private const uint MfString = 0x00000000;
    private const uint MfSeparator = 0x00000800;
    private const uint TpmReturnCmd = 0x0100;
    private const uint TpmRightButton = 0x0002;

    private const uint CmdOpen = 1001;
    private const uint CmdCheckUpdates = 1002;
    private const uint CmdOpenLogs = 1003;
    private const uint CmdExit = 1004;

    private const uint IconId = 1;
    private static readonly IntPtr IdiApplication = new(32512);

    private readonly HwndSource _hwndSource;
    private readonly IntPtr _iconHandle;
    private readonly bool _ownsIconHandle;
    private string? _pendingBalloonUrl;
    private bool _disposed;

    public event EventHandler? OpenRequested;
    public event EventHandler? CheckForUpdatesRequested;
    public event EventHandler? OpenLogsRequested;
    public event EventHandler? ExitRequested;

    public TrayIconManager()
    {
        var parameters = new HwndSourceParameters("AvaRacingCompanionTrayHost")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);

        (_iconHandle, _ownsIconHandle) = LoadAppIcon();
        AddTrayIcon();
    }

    public void ShowUpdateNotification(string version, string releaseUrl)
    {
        _pendingBalloonUrl = releaseUrl;
        ShowBalloon(
            title: $"{AppInfo.DisplayName} – Update verfügbar",
            text: $"Version v{version} ist auf GitHub verfügbar. Klicken, um Release & Changelog zu öffnen.");
    }

    public void ShowUpdateReadyNotification(string version)
    {
        _pendingBalloonUrl = null;
        ShowBalloon(
            title: $"{AppInfo.DisplayName} – Update bereit",
            text: $"Version v{version} wurde heruntergeladen und wird beim nächsten Neustart installiert.");
    }

    private void AddTrayIcon()
    {
        var data = CreateBaseData();
        data.uFlags = NifMessage | NifIcon | NifTip;
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = _iconHandle;
        data.szTip = AppInfo.DisplayName;
        Shell_NotifyIconW(NimAdd, ref data);
    }

    private void ShowBalloon(string title, string text)
    {
        if (_disposed)
        {
            return;
        }

        var data = CreateBaseData();
        data.uFlags = NifInfo;
        data.szInfoTitle = Truncate(title, 63);
        data.szInfo = Truncate(text, 255);
        data.dwInfoFlags = NiifInfo;
        Shell_NotifyIconW(NimModify, ref data);
    }

    private NotifyIconData CreateBaseData() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
        hWnd = _hwndSource.Handle,
        uID = IconId,
        szTip = string.Empty,
        szInfo = string.Empty,
        szInfoTitle = string.Empty
    };

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != CallbackMessage)
        {
            return IntPtr.Zero;
        }

        var evt = lParam.ToInt32() & 0xFFFF;
        switch (evt)
        {
            case WmLButtonDblClk:
                OpenRequested?.Invoke(this, EventArgs.Empty);
                handled = true;
                break;

            case WmRButtonUp:
                ShowContextMenu();
                handled = true;
                break;

            case NinBalloonUserClick:
                if (!string.IsNullOrWhiteSpace(_pendingBalloonUrl))
                {
                    OpenUrl(_pendingBalloonUrl);
                    _pendingBalloonUrl = null;
                }
                else
                {
                    OpenRequested?.Invoke(this, EventArgs.Empty);
                }

                handled = true;
                break;
        }

        return IntPtr.Zero;
    }

    private void ShowContextMenu()
    {
        var hMenu = CreatePopupMenu();
        if (hMenu == IntPtr.Zero)
        {
            return;
        }

        try
        {
            AppendMenuW(hMenu, MfString, CmdOpen, "Öffnen");
            AppendMenuW(hMenu, MfString, CmdCheckUpdates, "Auf Updates prüfen");
            AppendMenuW(hMenu, MfString, CmdOpenLogs, "Log-Ordner öffnen");
            AppendMenuW(hMenu, MfSeparator, 0, null);
            AppendMenuW(hMenu, MfString, CmdExit, "Beenden");

            GetCursorPos(out var pt);
            SetForegroundWindow(_hwndSource.Handle);

            var selected = TrackPopupMenuEx(
                hMenu,
                TpmReturnCmd | TpmRightButton,
                pt.X,
                pt.Y,
                _hwndSource.Handle,
                IntPtr.Zero);

            switch (selected)
            {
                case CmdOpen:
                    OpenRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdCheckUpdates:
                    CheckForUpdatesRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdOpenLogs:
                    OpenLogsRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdExit:
                    ExitRequested?.Invoke(this, EventArgs.Empty);
                    break;
            }
        }
        finally
        {
            DestroyMenu(hMenu);
        }
    }

    private static (IntPtr Handle, bool OwnsHandle) LoadAppIcon()
    {
        try
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exePath))
            {
                var smallIcons = new IntPtr[1];
                var extracted = ExtractIconExW(exePath, 0, null, smallIcons, 1);
                if (extracted > 0 && smallIcons[0] != IntPtr.Zero)
                {
                    return (smallIcons[0], true);
                }
            }
        }
        catch
        {
            // Fallback auf Standard-System-Icon
        }

        return (LoadIconW(IntPtr.Zero, IdiApplication), false);
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // Ignorieren
        }
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        var data = CreateBaseData();
        Shell_NotifyIconW(NimDelete, ref data);

        if (_ownsIconHandle && _iconHandle != IntPtr.Zero)
        {
            DestroyIcon(_iconHandle);
        }

        _hwndSource.RemoveHook(WndProc);
        _hwndSource.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointStruct
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NotifyIconData lpData);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconExW(
        string lpszFile,
        int nIconIndex,
        IntPtr[]? phiconLarge,
        IntPtr[]? phiconSmall,
        uint nIcons);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadIconW(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, uint uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out PointStruct lpPoint);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenuEx(
        IntPtr hMenu,
        uint uFlags,
        int x,
        int y,
        IntPtr hWnd,
        IntPtr lptpm);
}
