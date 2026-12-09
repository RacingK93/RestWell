namespace RestWell.Models;

public sealed class UserSettings
{
    public int FocusMinutes { get; set; } = 30;
    public int FocusSeconds { get; set; }
    public int RestMinutes { get; set; } = 5;
    public bool AutoRepeat { get; set; }
    public bool StartReminderEnabled { get; set; } = true;

    public bool IsValid() => FocusMinutes is >= 0 and <= 1440
        && FocusSeconds is >= 0 and <= 59
        && FocusMinutes * 60 + FocusSeconds is >= 1 and <= 86400
        && RestMinutes is >= 1 and <= 180;
}
