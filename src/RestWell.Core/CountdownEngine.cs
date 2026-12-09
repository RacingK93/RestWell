namespace RestWell.Core;

public enum SessionState
{
    Idle,
    Focusing,
    Paused,
    ReminderPending,
    Resting,
    RestCompleted
}

public sealed record SessionOptions(TimeSpan FocusDuration, TimeSpan RestDuration, bool AutoRepeat)
{
    public void Validate()
    {
        if (FocusDuration < TimeSpan.FromSeconds(1) || FocusDuration > TimeSpan.FromHours(24))
            throw new ArgumentOutOfRangeException(nameof(FocusDuration));
        if (RestDuration < TimeSpan.FromSeconds(1) || RestDuration > TimeSpan.FromHours(3))
            throw new ArgumentOutOfRangeException(nameof(RestDuration));
    }
}

public interface IElapsedClock
{
    long Milliseconds { get; }
}

// Windows uptime includes sleep and is independent of wall-clock adjustments.
public sealed class SystemElapsedClock : IElapsedClock
{
    public long Milliseconds => Environment.TickCount64;
}

public sealed class CountdownEngine(IElapsedClock clock)
{
    private long _deadline;
    private TimeSpan _pausedRemaining;
    private bool _sessionLocked;

    public bool IsSessionLocked => _sessionLocked;
    public SessionState State { get; private set; }
    public SessionOptions Options { get; private set; } = new(TimeSpan.FromMinutes(30), TimeSpan.FromMinutes(5), false);
    public event EventHandler? Changed;

    public TimeSpan Remaining => State switch
    {
        SessionState.Focusing or SessionState.Resting => TimeSpan.FromMilliseconds(Math.Max(0, _deadline - clock.Milliseconds)),
        SessionState.Paused => _pausedRemaining,
        SessionState.Idle => Options.FocusDuration,
        _ => TimeSpan.Zero
    };

    public double Progress
    {
        get
        {
            if (State == SessionState.Idle) return 0;
            var total = State is SessionState.Resting or SessionState.RestCompleted ? Options.RestDuration : Options.FocusDuration;
            return Math.Clamp(1 - Remaining.TotalMilliseconds / total.TotalMilliseconds, 0, 1);
        }
    }

    public void Start(SessionOptions options)
    {
        options.Validate();
        Options = options;
        StartFocus();
    }

    public void StartNextRound() => StartFocus();

    public void Pause()
    {
        Tick();
        if (State != SessionState.Focusing) return;
        _pausedRemaining = Remaining;
        SetState(SessionState.Paused);
    }

    public void Resume()
    {
        if (State != SessionState.Paused) return;
        _deadline = clock.Milliseconds + (long)_pausedRemaining.TotalMilliseconds;
        SetState(SessionState.Focusing);
    }

    public void Stop() => SetState(SessionState.Idle);

    public void Tick()
    {
        if (State == SessionState.Focusing && Remaining == TimeSpan.Zero)
        {
            if (_sessionLocked) SetState(SessionState.ReminderPending);
            else BeginRest();
        }
        else if (State == SessionState.Resting && Remaining == TimeSpan.Zero)
        {
            // Start at most one new round after a delayed tick or a long sleep.
            if (Options.AutoRepeat && !_sessionLocked) StartFocus();
            else SetState(SessionState.RestCompleted);
        }
        else Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetSessionLocked(bool locked)
    {
        _sessionLocked = locked;
        Tick();
        if (!locked && State == SessionState.ReminderPending) BeginRest();
        else if (!locked && State == SessionState.RestCompleted && Options.AutoRepeat) StartFocus();
    }

    private void StartFocus()
    {
        _deadline = clock.Milliseconds + (long)Options.FocusDuration.TotalMilliseconds;
        SetState(SessionState.Focusing);
    }

    private void BeginRest()
    {
        _deadline = clock.Milliseconds + (long)Options.RestDuration.TotalMilliseconds;
        SetState(SessionState.Resting);
    }

    private void SetState(SessionState state)
    {
        State = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
