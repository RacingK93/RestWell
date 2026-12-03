using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Screen = System.Windows.Forms.Screen;

namespace RestWell;

public partial class ReminderWindow : Window
{
    private readonly Screen _screen;
    public bool AllowClose { get; set; }
    public event EventHandler? DismissRequested;

    public ReminderWindow(Screen screen)
    {
        _screen = screen;
        InitializeComponent();
        ShowActivated = screen.Primary;
        SourceInitialized += (_, _) => CoverScreen();
        Loaded += (_, _) => CoverScreen();
        Closing += OnClosing;
    }

    private void CoverScreen()
    {
        var bounds = _screen.Bounds;
        // Screen bounds and SetWindowPos both use physical pixels under PerMonitorV2.
        SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(-1), bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x0010 | 0x0040);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (AllowClose) return;
        e.Cancel = true;
        Dispatcher.BeginInvoke(() => DismissRequested?.Invoke(this, EventArgs.Empty));
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
}
