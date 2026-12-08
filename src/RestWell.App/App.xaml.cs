using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using RestWell.Core;
using RestWell.Services;
using RestWell.ViewModels;

namespace RestWell;

public partial class App : Application
{
    private Mutex? _mutex;
    private bool _ownsMutex;
    private EventWaitHandle? _openEvent;
    private RegisteredWaitHandle? _openRegistration;
    private DispatcherTimer? _timer;
    private CountdownEngine? _engine;
    private StartReminderMonitor? _startReminder;
    private MainViewModel? _viewModel;
    private MainWindow? _window;
    private TrayService? _tray;
    private ReminderService? _reminders;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var identity = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
        _openEvent = new(false, EventResetMode.AutoReset, @"Local\RestWell.Open." + identity);
        _mutex = new(true, @"Local\RestWell.Instance." + identity, out _ownsMutex);
        if (!_ownsMutex) { _openEvent.Set(); Shutdown(); return; }

        DispatcherUnhandledException += OnUnhandledException;
        var clock = new SystemElapsedClock();
        _engine = new(clock);
        _startReminder = new(clock);
        _engine.Changed += (_, _) => _startReminder.Update(_engine.State, _engine.IsSessionLocked);
        _viewModel = new(_engine, new SettingsStore(), _startReminder);
        _window = new() { DataContext = _viewModel };
        MainWindow = _window;
        _reminders = new(_viewModel, Dispatcher);
        _viewModel.OpenSettingsRequested += (_, _) => _window.Restore();
        _tray = new(_engine, _viewModel, Dispatcher, ShowMainWindow, ExitApplication);
        _window.HiddenToTray += (_, _) => _tray.ShowBackgroundHint();
        _openRegistration = ThreadPool.RegisterWaitForSingleObject(_openEvent, (_, _) => Dispatcher.BeginInvoke(ShowMainWindow), null, Timeout.Infinite, false);
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        _engine.SetSessionLocked(IsSessionLocked());
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => _engine.Tick();
        _timer.Start();
        _window.Show();
    }

    private void ShowMainWindow()
    {
        if (_exiting || _window is null) return;
        if (_viewModel?.IsReminder == true) _reminders?.Activate();
        else _window.Restore();
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect)
            Dispatcher.BeginInvoke(() => { if (!_exiting) _engine?.SetSessionLocked(true); });
        else if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect)
            Dispatcher.BeginInvoke(() => { if (!_exiting) _engine?.SetSessionLocked(IsSessionLocked()); });
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            Dispatcher.BeginInvoke(() => { if (!_exiting) _engine?.SetSessionLocked(IsSessionLocked()); });
    }

    private void ExitApplication()
    {
        if (_exiting) return;
        _exiting = true;
        _viewModel?.SaveIfValid();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exiting = true;
        _timer?.Stop();
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        _openRegistration?.Unregister(null);
        _reminders?.Dispose();
        _tray?.Dispose();
        _viewModel?.SaveIfValid();
        if (_window is not null) { _window.AllowClose = true; _window.Close(); }
        _openEvent?.Dispose();
        if (_ownsMutex) _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.DataDirectory);
            File.AppendAllText(Path.Combine(SettingsStore.DataDirectory, "error.log"), $"{DateTimeOffset.Now:O}\n{e.Exception}\n\n");
        }
        catch (Exception) { /* Error reporting must not prevent a clean exit. */ }
        e.Handled = true;
        MessageBox.Show("RestWell 遇到错误，即将退出。错误记录位于：\n" + SettingsStore.DataDirectory + "\\error.log", "RestWell", MessageBoxButton.OK, MessageBoxImage.Error);
        ExitApplication();
    }

    private static bool IsSessionLocked()
    {
        var desktop = OpenInputDesktop(0, false, 0x0001);
        if (desktop == IntPtr.Zero) return true;
        try
        {
            var name = new StringBuilder(256);
            return !GetUserObjectInformation(desktop, 2, name, name.Capacity * 2, out _)
                || !name.ToString().Equals("Default", StringComparison.OrdinalIgnoreCase);
        }
        finally { CloseDesktop(desktop); }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr OpenInputDesktop(uint flags, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint access);
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetUserObjectInformation(IntPtr handle, int index, StringBuilder information, int length, out int needed);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseDesktop(IntPtr desktop);
}
