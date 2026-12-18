using System.ComponentModel;
using System.Text.Json.Serialization;

namespace FanQieZhong
{
    public class AppSettings
    {
        public int FocusMinutes { get; set; } = 25;
        public int ShortBreakMinutes { get; set; } = 5;
        public int LongBreakMinutes { get; set; } = 15;
        public int LongBreakInterval { get; set; } = 4;
        public bool AutoStartNext { get; set; } = false;
        public bool CustomMode { get; set; } = false;
        public int CustomFocusMinutes { get; set; } = 25;
        public int CustomBreakMinutes { get; set; } = 5;
    }

    public class TaskItem : INotifyPropertyChanged
    {
        private string _title = string.Empty;
        private bool _isDone;
        private int _pomodoros;

        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public int FocusMinutes { get; set; } = 25;
        public int BreakMinutes { get; set; } = 5;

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

        [JsonIgnore]
        public string DisplayTitle
        {
            get
            {
                string prefix = IsDone ? "✓ " : string.Empty;
                string suffix = Pomodoros > 0 ? $" (🍅×{Pomodoros})" : string.Empty;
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
    }

    public class StatsData
    {
        public List<DailyStat> Days { get; set; } = new();
    }
}
