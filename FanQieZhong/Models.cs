using System.ComponentModel;
using System.Text.Json.Serialization;

namespace FanQieZhong
{
    public record AppSettings
    {
        public int FocusMinutes { get; set; } = 25;
        public int ShortBreakMinutes { get; set; } = 5;
        public int LongBreakMinutes { get; set; } = 15;
        public int LongBreakInterval { get; set; } = 4;
        public bool FreeCodeMode { get; set; }
        public bool CompactCompanion { get; set; }
        public bool CompanionOnRight { get; set; }
        public OverlayPosition? CompanionPosition { get; set; }
        public ShortcutMap Shortcuts { get; set; } = new();
        public bool AutoStartNext { get; set; } = false;
    }

    // 在显示器可移动区域里的相对位置，随工作区及小窗大小变化。
    public sealed record OverlayPosition(string Display, double X, double Y);

    public enum PomodoroPhase { Focus, ShortBreak, LongBreak }

    public class SessionState
    {
        public string? TaskId { get; set; }
        public PomodoroPhase Phase { get; set; }
        public int CycleCount { get; set; }
        public int StepIndex { get; set; }
        public double? RemainingSeconds { get; set; }
    }

    public class MusicState
    {
        public List<string> Files { get; set; } = new();
        public string? SelectedFile { get; set; }
        public double Volume { get; set; } = 0.7;
        public bool RepeatOne { get; set; }
    }

    public class CustomStep
    {
        public bool IsFocus { get; set; } = true;
        public int Minutes { get; set; } = 25;

        [JsonIgnore]
        public string DisplayText => $"{(IsFocus ? "专注" : "休息")}  {Minutes} 分钟";
    }

    public class TaskItem : INotifyPropertyChanged
    {
        private string _title = string.Empty;
        private bool _isDone;
        private int _pomodoros;

        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public string Title
        {
            get => _title;
            set
            {
                _title = value;
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(DisplayTitle));
            }
        }

        public bool IsDone
        {
            get => _isDone;
            set
            {
                _isDone = value;
                OnPropertyChanged(nameof(IsDone));
                OnPropertyChanged(nameof(DisplayTitle));
            }
        }

        public int Pomodoros
        {
            get => _pomodoros;
            set
            {
                _pomodoros = value;
                OnPropertyChanged(nameof(Pomodoros));
                OnPropertyChanged(nameof(DisplayTitle));
            }
        }

        /// <summary>该任务是否使用自定义模式</summary>
        public bool CustomMode { get; set; }
        public bool CodeMode { get; set; }

        /// <summary>该任务自定义模式下的专注/休息时长列表</summary>
        public List<CustomStep> CustomSteps { get; set; } = new();

        /// <summary>任务被勾选完成的日期（yyyy-MM-dd），用于今日统计</summary>
        public string? CompletedDate { get; set; }

        [JsonIgnore]
        public string DisplayTitle
        {
            get
            {
                string prefix = IsDone ? "✓ " : string.Empty;
                string suffix = Pomodoros > 0 ? $"  ·  {Pomodoros} 个番茄" : string.Empty;
                return prefix + Title + suffix;
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class DailyStat
    {
        public string Date { get; set; } = string.Empty;
        public int Pomodoros { get; set; }
        public int FocusMinutes { get; set; }
        public long Keystrokes { get; set; }
    }

    public class StatsData
    {
        public List<DailyStat> Days { get; set; } = new();
    }
}
