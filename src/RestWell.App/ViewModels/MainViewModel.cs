using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using RestWell.Core;
using RestWell.Models;
using RestWell.Services;

namespace RestWell.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly CountdownEngine _engine;
    private readonly SettingsStore _store;
    private readonly StartReminderMonitor _startReminder;
    private string _focusMinutes;
    private string _focusSeconds;
    private string _restMinutes;
    private bool _autoRepeat;
    private string _message = "设置一个小目标，给休息留一点时间。";

    public MainViewModel(CountdownEngine engine, SettingsStore store, StartReminderMonitor startReminder)
    {
        _engine = engine;
        _store = store;
        _startReminder = startReminder;
        var settings = store.Load();
        _focusMinutes = settings.FocusMinutes.ToString(CultureInfo.InvariantCulture);
        _focusSeconds = settings.FocusSeconds.ToString(CultureInfo.InvariantCulture);
        _restMinutes = settings.RestMinutes.ToString(CultureInfo.InvariantCulture);
        _autoRepeat = settings.AutoRepeat;
        _startReminder.Enabled = settings.StartReminderEnabled;
        StartCommand = new RelayCommand(Start, () => IsIdle);
        PauseCommand = new RelayCommand(() => { if (IsPaused) engine.Resume(); else engine.Pause(); }, () => IsWorking);
        CancelCommand = new RelayCommand(() => { engine.Stop(); Message = "本轮已结束，准备好后可以重新开始。"; }, () => !IsIdle);
        PresetCommand = new RelayCommand(value => { FocusMinutes = value?.ToString() ?? "25"; FocusSeconds = "0"; Message = "已选择专注时长，准备好就开始吧。"; }, _ => IsIdle);
        NextRoundCommand = new RelayCommand(() =>
        {
            if (!IsStartReminder) { engine.StartNextRound(); return; }
            if (IsPaused) engine.Resume();
            else
            {
                Start();
                if (IsIdle)
                {
                    _startReminder.Dismiss();
                    OpenSettingsRequested?.Invoke(this, EventArgs.Empty);
                }
            }
        });
        EndReminderCommand = new RelayCommand(() =>
        {
            if (IsStartReminder) _startReminder.Dismiss();
            else engine.Stop();
        });
        engine.Changed += (_, _) => Refresh();
        _startReminder.Changed += (_, _) => Refresh();
    }

    public string FocusMinutes { get => _focusMinutes; set { _focusMinutes = value; OnPropertyChanged(); OnPropertyChanged(nameof(TimerText)); } }
    public string FocusSeconds { get => _focusSeconds; set { _focusSeconds = value; OnPropertyChanged(); OnPropertyChanged(nameof(TimerText)); } }
    public string RestMinutes { get => _restMinutes; set { _restMinutes = value; OnPropertyChanged(); } }
    public bool AutoRepeat { get => _autoRepeat; set { _autoRepeat = value; OnPropertyChanged(); } }
    public string Message { get => _message; private set { _message = value; OnPropertyChanged(); } }
    public bool IsIdle => _engine.State == SessionState.Idle;
    public bool IsWorking => _engine.State is SessionState.Focusing or SessionState.Paused;
    public bool IsPaused => _engine.State == SessionState.Paused;
    public bool IsStartReminder => _startReminder.IsVisible;
    public bool IsReminder => IsStartReminder || _engine.State is SessionState.Resting or SessionState.RestCompleted;
    public bool IsRestReminder => !IsStartReminder && IsReminder;
    public bool StartReminderEnabled
    {
        get => _startReminder.Enabled;
        set
        {
            if (_startReminder.Enabled == value) return;
            _startReminder.Enabled = value;
            SaveIfValid();
            OnPropertyChanged();
            OnPropertyChanged(nameof(StartReminderDescription));
        }
    }
    public string StartReminderDescription => StartReminderEnabled
        ? "未开始或暂停满 5 分钟，全屏提醒开启。"
        : "已关闭未计时提醒。";
    public bool IsRestComplete => _engine.State == SessionState.RestCompleted;
    public string PauseLabel => IsPaused ? "继续专注" : "暂停计时";
    public string PhaseLabel => _engine.State switch
    {
        SessionState.Focusing => "专注进行中",
        SessionState.Paused => "已暂停 · 慢慢来",
        SessionState.ReminderPending => "等待解锁后提醒",
        SessionState.Resting => "休息时间",
        SessionState.RestCompleted => "休息完成",
        _ => "准备好，开始专注"
    };
    public string TimerText => FormatDuration(IsIdle && TryGetSettings(out var settings)
        ? TimeSpan.FromSeconds(settings.FocusMinutes * 60 + settings.FocusSeconds)
        : _engine.Remaining);
    public string TimerCaption => _engine.State switch
    {
        SessionState.Focusing => "每一份专注，都值得一次好好休息。",
        SessionState.Paused => "倒计时已暂停，继续后从这里出发。",
        SessionState.Resting => "放松肩颈，起身走走，喝一杯水。",
        SessionState.RestCompleted => "休息好了，再开启下一段专注。",
        SessionState.ReminderPending => "工作时间已到，解锁后开始休息。",
        _ => "专注一会儿，也记得照顾自己。"
    };
    public double ProgressPercent => IsIdle ? 0 : _engine.Progress * 100;
    public double ProgressAngle => Math.Max(0.01, (IsIdle ? 0 : _engine.Progress) * 359.99);
    public Point ArcEnd => new(150 + 132 * Math.Sin(ProgressAngle * Math.PI / 180), 150 - 132 * Math.Cos(ProgressAngle * Math.PI / 180));
    public bool IsLargeArc => ProgressAngle > 180;
    public string RestTimerText => FormatDuration(_engine.Remaining);
    public string RestStatus => IsStartReminder ? "TIME TO START" : IsRestComplete ? "休息完成 · 按自己的节奏继续" : "REST & RECHARGE";
    public string ReminderHeadline => IsStartReminder ? "记得开启番茄钟。" : "该休息一下了。";
    public string ReminderSubtitle => IsStartReminder ? (IsPaused ? "计时已暂停超过 5 分钟" : "已经 5 分钟没有开始计时了") : "请劳逸结合，合理安排工作时间";
    public string ReminderDetail => IsStartReminder ? "开始一段专注，也给休息留出时间" : "定时休息，定时喝水";
    public string RestHint => IsStartReminder ? "准备好就开始；暂时不方便，可以 5 分钟后再提醒。" : IsRestComplete ? "已经给自己充好电了，准备好就开始下一轮。" : "远眺一下，舒展肩颈，让身体也透一口气。";
    public string RestCountdownCaption => IsRestComplete ? "本次休息已完成" : "距离休息结束";
    public string RestNextLabel => IsStartReminder ? (IsPaused ? "继续专注" : "开始专注") : IsRestComplete ? "开始下一轮" : "提前开始下一轮";
    public string DismissReminderLabel => IsStartReminder ? "5 分钟后提醒" : "结束本次提醒";
    public string DismissReminderShortcut => DismissReminderLabel + " · Esc";
    public string TrayText => "RestWell · " + PhaseLabel + (IsIdle ? "" : " " + TimerText);

    public ICommand StartCommand { get; }
    public ICommand PauseCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand PresetCommand { get; }
    public ICommand NextRoundCommand { get; }
    public ICommand EndReminderCommand { get; }
    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? OpenSettingsRequested;

    public void SaveIfValid()
    {
        if (!TryGetSettings(out var settings)) settings = _store.Load();
        settings.StartReminderEnabled = StartReminderEnabled;
        _store.Save(settings);
    }

    private void Start()
    {
        if (!TryGetSettings(out var settings))
        {
            Message = "请输入有效时间：专注 1 秒–24 小时，秒数 0–59，休息 1–180 分钟。";
            return;
        }
        var saved = _store.Save(settings);
        _engine.Start(new SessionOptions(TimeSpan.FromSeconds(settings.FocusMinutes * 60 + settings.FocusSeconds), TimeSpan.FromMinutes(settings.RestMinutes), settings.AutoRepeat));
        Message = saved ? "计时已开始。最小化后也会继续，到时在所有屏幕提醒你。" : "计时已开始；设置暂时无法保存，下次打开会使用默认值。";
    }

    private bool TryGetSettings(out UserSettings settings)
    {
        settings = new();
        if (!int.TryParse(FocusMinutes, NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)
            || !int.TryParse(FocusSeconds, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            || !int.TryParse(RestMinutes, NumberStyles.None, CultureInfo.InvariantCulture, out var rest)) return false;
        settings = new() { FocusMinutes = minutes, FocusSeconds = seconds, RestMinutes = rest, AutoRepeat = AutoRepeat, StartReminderEnabled = StartReminderEnabled };
        return settings.IsValid();
    }

    private void Refresh()
    {
        OnPropertyChanged(string.Empty);
        CommandManager.InvalidateRequerySuggested();
    }

    private static string FormatDuration(TimeSpan remaining)
    {
        var seconds = (long)Math.Ceiling(Math.Max(0, remaining.TotalSeconds));
        return seconds >= 3600 ? $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}" : $"{seconds / 60:00}:{seconds % 60:00}";
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class RelayCommand(Action<object?> execute, Predicate<object?>? canExecute = null) : ICommand
{
    public RelayCommand(Action execute, Func<bool>? canExecute = null) : this(_ => execute(), canExecute is null ? null : _ => canExecute()) { }
    public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => execute(parameter);
    public event EventHandler? CanExecuteChanged { add => CommandManager.RequerySuggested += value; remove => CommandManager.RequerySuggested -= value; }
}
