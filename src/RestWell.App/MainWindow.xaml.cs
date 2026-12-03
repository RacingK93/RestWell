using System.ComponentModel;
using System.Windows;

namespace RestWell;

public partial class MainWindow : Window
{
    public bool AllowClose { get; set; }
    public event EventHandler? HiddenToTray;

    public MainWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) HideToTray(); };
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (AllowClose) return;
        e.Cancel = true;
        HideToTray();
    }

    private void HideToTray_Click(object sender, RoutedEventArgs e) => HideToTray();

    private void HideToTray()
    {
        Hide();
        HiddenToTray?.Invoke(this, EventArgs.Empty);
    }

    public void Restore()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }
}
