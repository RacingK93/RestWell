using System.Windows.Threading;
using Microsoft.Win32;
using RestWell.Core;
using RestWell.ViewModels;
using Screen = System.Windows.Forms.Screen;

namespace RestWell.Services;

public sealed class ReminderService : IDisposable
{
    private readonly CountdownEngine _engine;
    private readonly MainViewModel _viewModel;
    private readonly Dispatcher _dispatcher;
    private readonly List<ReminderWindow> _windows = [];
    private bool _disposed;

    public ReminderService(CountdownEngine engine, MainViewModel viewModel, Dispatcher dispatcher)
    {
        _engine = engine;
        _viewModel = viewModel;
        _dispatcher = dispatcher;
        engine.Changed += OnChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    private bool ShouldShow => _engine.State is SessionState.Resting or SessionState.RestCompleted;

    private void OnChanged(object? sender, EventArgs e)
    {
        if (_disposed) return;
        if (ShouldShow && _windows.Count == 0) ShowAll();
        else if (!ShouldShow && _windows.Count > 0) CloseAll();
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => _dispatcher.BeginInvoke(() =>
    {
        if (_disposed || !ShouldShow) return;
        CloseAll();
        ShowAll();
    });

    private void ShowAll()
    {
        foreach (var screen in Screen.AllScreens.OrderBy(s => s.Primary))
        {
            var window = new ReminderWindow(screen) { DataContext = _viewModel };
            window.DismissRequested += (_, _) => _engine.Stop();
            _windows.Add(window);
            window.Show();
        }
    }

    public void Activate()
    {
        var window = _windows.FirstOrDefault(w => w.IsActive) ?? _windows.LastOrDefault();
        window?.Activate();
    }

    private void CloseAll()
    {
        foreach (var window in _windows) { window.AllowClose = true; window.Close(); }
        _windows.Clear();
    }

    public void Dispose()
    {
        _disposed = true;
        _engine.Changed -= OnChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        CloseAll();
    }
}
