using FanQieZhong.Companion;
using System.Windows;
using System.Windows.Threading;

namespace FanQieZhong;

public partial class MainWindow
{
    private enum TimingMode { Standard, Code, Custom }

    private TimingMode CurrentMode
    {
        get
        {
            var task = GetSelectedTask();
            if (task?.CustomMode == true) return TimingMode.Custom;
            return (task?.CodeMode ?? _settings.FreeCodeMode) ? TimingMode.Code : TimingMode.Standard;
        }
    }

    private bool IsCodeMode => CurrentMode == TimingMode.Code;
    private CodeOverlay? _overlay;
    private DailyStat? _typingDay;
    private DateTime _typingDate;
    private bool _countsChanged;
    private readonly DispatcherTimer _saveCounts = new() { Interval = TimeSpan.FromSeconds(15) };

    private bool StartCompanion()
    {
        if (_overlay != null) return true;
        _overlay = new CodeOverlay(_settings.CompactCompanion, _settings.CompanionOnRight, _settings.CompanionPosition);
        _overlay.UpdateTime(TimeText.Text);
        _overlay.Keystroke += CountKeystroke;
        _overlay.Show();
        if (!_overlay.StartInput())
        {
            StopCompanion();
            MessageBox.Show(this, "键盘显示暂时不可用，请重试或切换到专注模式。", "代码模式");
            return false;
        }

        SetTypingDay();
        _saveCounts.Tick += SaveCounts_Tick;
        _saveCounts.Start();
        return true;
    }

    private void SetTypingDay()
    {
        _typingDate = DateTime.Today;
        _typingDay = GetOrCreateDay(_typingDate);
        _overlay?.UpdateCount(_typingDay.Keystrokes);
    }

    private void CountKeystroke()
    {
        if (!_isRunning || _overlay == null || _typingDay == null) return;
        if (DateTime.Today != _typingDate) SetTypingDay();
        _typingDay.Keystrokes++;
        _countsChanged = true;
        _overlay.UpdateCount(_typingDay.Keystrokes);
    }

    private void SaveCounts_Tick(object? sender, EventArgs e)
    {
        if (DateTime.Today != _typingDate) SetTypingDay();
        if (!_countsChanged) return;
        _countsChanged = !AppStorage.Save("stats.json", _stats);
    }

    private void StopCompanion()
    {
        if (_overlay == null) return;
        _saveCounts.Stop();
        _saveCounts.Tick -= SaveCounts_Tick;
        _overlay.Keystroke -= CountKeystroke;
        _overlay.Close();
        _overlay = null;
        _typingDay = null;
        if (_countsChanged) AppStorage.Save("stats.json", _stats);
        _countsChanged = false;
        UpdateTodayStats();
    }

    private DailyStat GetOrCreateDay(DateTime date)
    {
        string key = date.ToString("yyyy-MM-dd");
        var day = _stats.Days.FirstOrDefault(d => d.Date == key);
        if (day != null) return day;
        day = new DailyStat { Date = key };
        _stats.Days.Add(day);
        return day;
    }
}
