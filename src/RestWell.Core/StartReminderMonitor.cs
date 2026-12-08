namespace RestWell.Core;

/// <summary>Reminds the user after five minutes without an active focus/rest session.</summary>
public sealed class StartReminderMonitor(IElapsedClock clock)
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    private long _deadline = clock.Milliseconds + (long)Interval.TotalMilliseconds;
    private bool _wasInactive = true;
    private bool _enabled = true;

    public bool IsVisible { get; private set; }
    public event EventHandler? Changed;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            Dismiss();
        }
    }

    public void Update(SessionState state, bool sessionLocked)
    {
        var inactive = state is SessionState.Idle or SessionState.Paused;
        if (!Enabled || !inactive || !_wasInactive)
            _deadline = clock.Milliseconds + (long)Interval.TotalMilliseconds;
        _wasInactive = inactive;

        // Keep the elapsed deadline while locked, then show just once after unlock.
        SetVisible(Enabled && inactive && !sessionLocked && clock.Milliseconds >= _deadline);
    }

    public void Dismiss()
    {
        _deadline = clock.Milliseconds + (long)Interval.TotalMilliseconds;
        SetVisible(false);
    }

    private void SetVisible(bool visible)
    {
        if (IsVisible == visible) return;
        IsVisible = visible;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
