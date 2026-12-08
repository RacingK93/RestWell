using System.IO;
using RestWell.Core;
using RestWell.Services;
using RestWell.ViewModels;

namespace RestWell.App.Tests;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        var cases = new (string, Action)[]
        {
            ("Old settings default to enabled and toggle persists even with invalid input", () =>
            {
                using var fixture = new Fixture();
                Equal(true, fixture.Vm.StartReminderEnabled);
                fixture.Vm.FocusMinutes = "invalid";
                fixture.Vm.StartReminderEnabled = false;
                Equal(false, fixture.Store.Load().StartReminderEnabled);
                Equal(45, fixture.Store.Load().FocusMinutes);
                fixture.Clock.Advance(600);
                fixture.Engine.Tick();
                Equal(false, fixture.Vm.IsReminder);
            }),
            ("Idle prompt starts the configured duration rather than the engine default", () =>
            {
                using var fixture = new Fixture();
                fixture.ShowPrompt();
                Equal(true, fixture.Vm.IsStartReminder);
                Equal("开始专注", fixture.Vm.RestNextLabel);
                fixture.Vm.NextRoundCommand.Execute(null);
                Equal(SessionState.Focusing, fixture.Engine.State);
                Equal(TimeSpan.FromMinutes(45), fixture.Engine.Remaining);
                Equal(false, fixture.Vm.IsReminder);
            }),
            ("Esc command snoozes; a later prompt resumes the frozen paused duration", () =>
            {
                using var fixture = new Fixture();
                fixture.Vm.StartCommand.Execute(null);
                fixture.Clock.Advance(60);
                fixture.Engine.Pause();
                fixture.ShowPrompt();
                Equal("继续专注", fixture.Vm.RestNextLabel);
                fixture.Vm.EndReminderCommand.Execute(null);
                Equal(SessionState.Paused, fixture.Engine.State);
                Equal(false, fixture.Vm.IsReminder);
                fixture.ShowPrompt();
                fixture.Vm.NextRoundCommand.Execute(null);
                Equal(SessionState.Focusing, fixture.Engine.State);
                Equal(TimeSpan.FromMinutes(44), fixture.Engine.Remaining);
            }),
            ("Invalid settings open the editor instead of leaving an unusable full-screen prompt", () =>
            {
                using var fixture = new Fixture();
                fixture.Vm.FocusMinutes = "bad";
                fixture.ShowPrompt();
                var openEditor = false;
                fixture.Vm.OpenSettingsRequested += (_, _) => openEditor = true;
                fixture.Vm.NextRoundCommand.Execute(null);
                Equal(true, openEditor);
                Equal(false, fixture.Vm.IsReminder);
                Equal(SessionState.Idle, fixture.Engine.State);
            }),
            ("Real rest reminder retains its original actions", () =>
            {
                using var fixture = new Fixture();
                fixture.Vm.FocusMinutes = "0";
                fixture.Vm.FocusSeconds = "1";
                fixture.Vm.StartCommand.Execute(null);
                fixture.Clock.Advance(1);
                fixture.Engine.Tick();
                Equal(true, fixture.Vm.IsRestReminder);
                Equal(false, fixture.Vm.IsStartReminder);
                Equal("结束本次提醒", fixture.Vm.DismissReminderLabel);
                fixture.Vm.EndReminderCommand.Execute(null);
                Equal(SessionState.Idle, fixture.Engine.State);
                Equal(false, fixture.Vm.IsReminder);
            })
        };
        var failures = 0;
        foreach (var (name, run) in cases)
        {
            try { run(); Console.WriteLine("PASS " + name); }
            catch (Exception e) { failures++; Console.Error.WriteLine("FAIL " + name + ": " + e); }
        }
        Console.WriteLine($"{cases.Length - failures}/{cases.Length} application scenarios passed.");
        return failures == 0 ? 0 : 1;
    }

    private static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"Expected {expected}, got {actual}");
    }

    private sealed class FakeClock : IElapsedClock
    {
        public long Milliseconds { get; private set; }
        public void Advance(int seconds) => Milliseconds += seconds * 1000L;
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "RestWell-tests", Guid.NewGuid().ToString("N"));
        public FakeClock Clock { get; } = new();
        public CountdownEngine Engine { get; }
        public SettingsStore Store { get; }
        public MainViewModel Vm { get; }

        public Fixture()
        {
            Directory.CreateDirectory(_directory);
            // This matches v1.0 settings, without the newly added property.
            File.WriteAllText(Path.Combine(_directory, "settings.json"), "{\"FocusMinutes\":45,\"RestMinutes\":5}");
            Store = new(_directory);
            Engine = new(Clock);
            var monitor = new StartReminderMonitor(Clock);
            Engine.Changed += (_, _) => monitor.Update(Engine.State, Engine.IsSessionLocked);
            Vm = new(Engine, Store, monitor);
        }

        public void ShowPrompt() { Clock.Advance(300); Engine.Tick(); }
        public void Dispose() => Directory.Delete(_directory, true);
    }
}
