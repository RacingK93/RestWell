using RestWell.Core;

// Deliberately dependency-free: a fake clock makes long sleep / lock scenarios instant.
var tests = new (string Name, Action Run)[]
{
    ("Idle reminder appears at five minutes, never earlier", () =>
    {
        var clock = new FakeClock();
        var reminder = new StartReminderMonitor(clock);
        clock.Advance(299.999);
        reminder.Update(SessionState.Idle, false);
        Equal(false, reminder.IsVisible);
        clock.Advance(0.001);
        reminder.Update(SessionState.Idle, false);
        Equal(true, reminder.IsVisible);
    }),
    ("An open reminder does not repeatedly create notifications", () =>
    {
        var clock = new FakeClock();
        var reminder = new StartReminderMonitor(clock);
        var notifications = 0;
        reminder.Changed += (_, _) => notifications++;
        clock.Advance(300);
        reminder.Update(SessionState.Idle, false);
        clock.Advance(3600);
        reminder.Update(SessionState.Idle, false);
        Equal(1, notifications);
    }),
    ("Dismiss and Escape defer the next reminder by five minutes", () =>
    {
        var clock = new FakeClock();
        var reminder = new StartReminderMonitor(clock);
        clock.Advance(300);
        reminder.Update(SessionState.Idle, false);
        reminder.Dismiss();
        Equal(false, reminder.IsVisible);
        clock.Advance(299);
        reminder.Update(SessionState.Idle, false);
        Equal(false, reminder.IsVisible);
        clock.Advance(1);
        reminder.Update(SessionState.Idle, false);
        Equal(true, reminder.IsVisible);
    }),
    ("Focus and every rest state suppress start reminders", () =>
    {
        foreach (var state in new[] { SessionState.Focusing, SessionState.ReminderPending, SessionState.Resting, SessionState.RestCompleted })
        {
            var clock = new FakeClock();
            var reminder = new StartReminderMonitor(clock);
            clock.Advance(900);
            reminder.Update(state, false);
            Equal(false, reminder.IsVisible);
            clock.Advance(900);
            reminder.Update(state, false);
            Equal(false, reminder.IsVisible);
        }
    }),
    ("Stopping focus starts a fresh five-minute grace period", () =>
    {
        var clock = new FakeClock();
        var reminder = new StartReminderMonitor(clock);
        reminder.Update(SessionState.Focusing, false);
        clock.Advance(1800);
        reminder.Update(SessionState.Idle, false);
        Equal(false, reminder.IsVisible);
        clock.Advance(300);
        reminder.Update(SessionState.Idle, false);
        Equal(true, reminder.IsVisible);
    }),
    ("A forgotten pause is also detected after five minutes", () =>
    {
        var clock = new FakeClock();
        var reminder = new StartReminderMonitor(clock);
        reminder.Update(SessionState.Focusing, false);
        clock.Advance(100);
        reminder.Update(SessionState.Paused, false);
        clock.Advance(299);
        reminder.Update(SessionState.Paused, false);
        Equal(false, reminder.IsVisible);
        clock.Advance(1);
        reminder.Update(SessionState.Paused, false);
        Equal(true, reminder.IsVisible);
        reminder.Update(SessionState.Focusing, false);
        Equal(false, reminder.IsVisible);
    }),
    ("Lock screen suppresses overdue reminders until unlock", () =>
    {
        var clock = new FakeClock();
        var reminder = new StartReminderMonitor(clock);
        clock.Advance(600);
        reminder.Update(SessionState.Idle, true);
        Equal(false, reminder.IsVisible);
        reminder.Update(SessionState.Idle, false);
        Equal(true, reminder.IsVisible);
        reminder.Update(SessionState.Idle, true);
        Equal(false, reminder.IsVisible);
        reminder.Update(SessionState.Idle, false);
        Equal(true, reminder.IsVisible);
    }),
    ("Disable closes the reminder; re-enable starts a new five-minute period", () =>
    {
        var clock = new FakeClock();
        var reminder = new StartReminderMonitor(clock);
        clock.Advance(300);
        reminder.Update(SessionState.Idle, false);
        reminder.Enabled = false;
        Equal(false, reminder.IsVisible);
        clock.Advance(3600);
        reminder.Update(SessionState.Idle, false);
        Equal(false, reminder.IsVisible);
        reminder.Enabled = true;
        reminder.Update(SessionState.Idle, false);
        Equal(false, reminder.IsVisible);
        clock.Advance(300);
        reminder.Update(SessionState.Idle, false);
        Equal(true, reminder.IsVisible);
    }),
    ("A fresh session is idle", () =>
    {
        var timer = new CountdownEngine(new FakeClock());
        Equal(SessionState.Idle, timer.State);
    }),
    ("Elapsed time is measured rather than counted by ticks", () =>
    {
        var (clock, timer) = Create();
        clock.Advance(7.5);
        Equal(TimeSpan.FromSeconds(2.5), timer.Remaining);
        Near(0.75, timer.Progress);
    }),
    ("Focus deadline starts a full rest period exactly once", () =>
    {
        var (clock, timer) = Create();
        clock.Advance(10);
        timer.Tick();
        Equal(SessionState.Resting, timer.State);
        Equal(TimeSpan.FromSeconds(5), timer.Remaining);
        clock.Advance(1);
        timer.Tick();
        Equal(TimeSpan.FromSeconds(4), timer.Remaining);
    }),
    ("Pause freezes remaining time even across a long sleep", () =>
    {
        var (clock, timer) = Create();
        clock.Advance(3);
        timer.Pause();
        clock.Advance(86400);
        timer.Tick();
        Equal(SessionState.Paused, timer.State);
        Equal(TimeSpan.FromSeconds(7), timer.Remaining);
        timer.Resume();
        clock.Advance(6);
        timer.Tick();
        Equal(TimeSpan.FromSeconds(1), timer.Remaining);
        clock.Advance(1);
        timer.Tick();
        Equal(SessionState.Resting, timer.State);
    }),
    ("Pausing at the deadline cannot suppress the reminder", () =>
    {
        var (clock, timer) = Create();
        clock.Advance(10);
        timer.Pause();
        Equal(SessionState.Resting, timer.State);
    }),
    ("An overdue wake-up starts one full rest period", () =>
    {
        var (clock, timer) = Create();
        clock.Advance(7200);
        timer.Tick();
        Equal(SessionState.Resting, timer.State);
        Equal(TimeSpan.FromSeconds(5), timer.Remaining);
    }),
    ("Focus completed while locked waits until unlock", () =>
    {
        var (clock, timer) = Create();
        timer.SetSessionLocked(true);
        clock.Advance(50);
        timer.Tick();
        Equal(SessionState.ReminderPending, timer.State);
        clock.Advance(3600);
        timer.Tick();
        Equal(SessionState.ReminderPending, timer.State);
        timer.SetSessionLocked(false);
        Equal(SessionState.Resting, timer.State);
        Equal(TimeSpan.FromSeconds(5), timer.Remaining);
    }),
    ("Unlock detects an elapsed deadline even without an intervening tick", () =>
    {
        var (clock, timer) = Create();
        timer.SetSessionLocked(true);
        clock.Advance(20);
        timer.SetSessionLocked(false);
        Equal(SessionState.Resting, timer.State);
    }),
    ("Manual mode leaves the completed reminder visible", () =>
    {
        var (clock, timer) = Create();
        clock.Advance(10); timer.Tick();
        clock.Advance(5); timer.Tick();
        Equal(SessionState.RestCompleted, timer.State);
        Equal(TimeSpan.Zero, timer.Remaining);
        clock.Advance(100); timer.Tick();
        Equal(SessionState.RestCompleted, timer.State);
    }),
    ("Automatic mode starts a fresh focus period", () =>
    {
        var (clock, timer) = Create(true);
        clock.Advance(10); timer.Tick();
        clock.Advance(50); timer.Tick();
        Equal(SessionState.Focusing, timer.State);
        Equal(TimeSpan.FromSeconds(10), timer.Remaining);
    }),
    ("Automatic focus does not begin while the session is locked", () =>
    {
        var (clock, timer) = Create(true);
        clock.Advance(10); timer.Tick();
        timer.SetSessionLocked(true);
        clock.Advance(5); timer.Tick();
        Equal(SessionState.RestCompleted, timer.State);
        timer.SetSessionLocked(false);
        Equal(SessionState.Focusing, timer.State);
    }),
    ("Dismissing rest stops automatic repetition", () =>
    {
        var (clock, timer) = Create(true);
        clock.Advance(10); timer.Tick();
        timer.Stop();
        clock.Advance(100); timer.Tick();
        Equal(SessionState.Idle, timer.State);
    }),
    ("Next round starts with the original configured duration", () =>
    {
        var (clock, timer) = Create();
        clock.Advance(10); timer.Tick();
        timer.StartNextRound();
        Equal(SessionState.Focusing, timer.State);
        Equal(TimeSpan.FromSeconds(10), timer.Remaining);
    }),
    ("Invalid duration is rejected without changing a running session", () =>
    {
        var (_, timer) = Create();
        Throws(() => timer.Start(new(TimeSpan.Zero, TimeSpan.FromMinutes(1), false)));
        Throws(() => timer.Start(new(TimeSpan.FromDays(2), TimeSpan.FromMinutes(1), false)));
        Throws(() => timer.Start(new(TimeSpan.FromSeconds(1), TimeSpan.Zero, false)));
        Throws(() => timer.Start(new(TimeSpan.FromSeconds(1), TimeSpan.FromHours(4), false)));
        Equal(SessionState.Focusing, timer.State);
        Equal(TimeSpan.FromSeconds(10), timer.Remaining);
    }),
    ("Progress and remaining time stay bounded after a long delay", () =>
    {
        var (clock, timer) = Create();
        clock.Advance(10000);
        Equal(TimeSpan.Zero, timer.Remaining);
        Near(1, timer.Progress);
        timer.Stop();
        Near(0, timer.Progress);
    })
};

var failures = 0;
foreach (var (name, run) in tests)
{
    try { run(); Console.WriteLine("PASS " + name); }
    catch (Exception ex) { failures++; Console.Error.WriteLine("FAIL " + name + ": " + ex.Message); }
}
Console.WriteLine($"\n{tests.Length - failures}/{tests.Length} scenarios passed.");
return failures == 0 ? 0 : 1;

static (FakeClock Clock, CountdownEngine Timer) Create(bool autoRepeat = false)
{
    var clock = new FakeClock();
    var timer = new CountdownEngine(clock);
    timer.Start(new(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(5), autoRepeat));
    return (clock, timer);
}
static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}, got {actual}");
}
static void Near(double expected, double actual)
{
    if (Math.Abs(expected - actual) > 0.0001) throw new Exception($"Expected {expected}, got {actual}");
}
static void Throws(Action action)
{
    try { action(); }
    catch (ArgumentOutOfRangeException) { return; }
    throw new Exception("Expected ArgumentOutOfRangeException");
}
sealed class FakeClock : IElapsedClock
{
    public long Milliseconds { get; private set; } = 100_000;
    public void Advance(double seconds) => Milliseconds += (long)(seconds * 1000);
}
