using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace JxcClient;

public partial class MainWindow : Window
{
    private IntPtr _trayIcon;
    private bool _trayVisible;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Try immediately, retry every 200ms until success
        TrySetupTray();
    }

    private void TrySetupTray()
    {
        if (_trayVisible) return;
        var iconPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo.ico");
        if (!System.IO.File.Exists(iconPath))
        {
            // Retry later - file might not be ready
            Dispatcher.BeginInvoke(() => TrySetupTray(), System.Windows.Threading.DispatcherPriority.Background);
            return;
        }
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            Dispatcher.BeginInvoke(() => TrySetupTray(), System.Windows.Threading.DispatcherPriority.Background);
            return;
        }
        DoSetupTray(handle, iconPath);
    }

    private void DoSetupTray(IntPtr hWnd, string iconPath)
    {
        try
        {
            var large = new IntPtr[1]; var small = new IntPtr[1];
            ExtractIconEx(iconPath, 0, large, small, 1);
            var hIcon = small[0] != IntPtr.Zero ? small[0] : large[0];
            if (hIcon == IntPtr.Zero) return;
            if (large[0] != IntPtr.Zero && large[0] != hIcon) DestroyIcon(large[0]);
            if (small[0] != IntPtr.Zero && small[0] != hIcon) DestroyIcon(small[0]);
            _trayIcon = hIcon;

            var data = new NOTIFYICONDATAW
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
                hWnd = hWnd, uID = 1,
                uFlags = NIF_ICON | NIF_TIP | NIF_MESSAGE,
                uCallbackMessage = WM_TRAY, hIcon = hIcon
            };
            data.szTip = "进销存管理系统";
            _trayVisible = Shell_NotifyIcon(NIM_ADD, ref data);
            if (!_trayVisible) return;

            var src = HwndSource.FromHwnd(hWnd);
            src?.AddHook(TrayWndProc);
        }
        catch { /* tray is optional */ }
    }

    private IntPtr TrayWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_TRAY && (int)lParam == WM_LBUTTONDBLCLK) { ShowWindow(); }
        if (msg == WM_TRAY && (int)lParam == WM_RBUTTONUP) { ShowTrayMenu(); }
        return IntPtr.Zero;
    }

    private void ShowWindow()
    {
        Show(); WindowState = WindowState.Normal; Activate();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }

    private void ShowTrayMenu()
    {
        var menu = new System.Windows.Controls.ContextMenu { PlacementTarget = this };
        var showItem = new System.Windows.Controls.MenuItem { Header = "显示主窗口" };
        showItem.Click += (_, _) => ShowWindow();
        menu.Items.Add(showItem);
        menu.Items.Add(new System.Windows.Controls.Separator());
        var exitItem = new System.Windows.Controls.MenuItem { Header = "退出系统" };
        exitItem.Click += (_, _) =>
        {
            if (_trayVisible)
            {
                var hWnd2 = new WindowInteropHelper(this).Handle;
                var d = new NOTIFYICONDATAW { cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(), hWnd = hWnd2, uID = 1 };
                Shell_NotifyIcon(NIM_DELETE, ref d);
                if (_trayIcon != IntPtr.Zero) DestroyIcon(_trayIcon);
                _trayVisible = false;
            }
            Closing -= OnClosing;
            Application.Current.Shutdown();
        };
        menu.Items.Add(exitItem);
        menu.IsOpen = true;
    }

    private const uint NIM_ADD = 0, NIM_DELETE = 2, NIF_ICON = 2, NIF_TIP = 4, NIF_MESSAGE = 1;
    private const int WM_TRAY = 0x8001, WM_LBUTTONDBLCLK = 0x203, WM_RBUTTONUP = 0x205;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint msg, ref NOTIFYICONDATAW data);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int ExtractIconEx(string file, int idx, IntPtr[] large, IntPtr[] small, int n);
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize; public IntPtr hWnd; public uint uID; public uint uFlags;
        public uint uCallbackMessage; public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
    }
}
