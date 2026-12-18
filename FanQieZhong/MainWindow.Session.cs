using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Threading;

namespace FanQieZhong;

public partial class MainWindow
{
    private readonly DispatcherTimer _noticeTimer = new();
    private Action? _undo;
    private DateTime _shownDate;
    private readonly DispatcherTimer _dayTimer = new() { Interval = TimeSpan.FromMinutes(1) };

    private void ShowNotice(string message, Action? undo = null, int seconds = 6)
    {
        _undo = undo;
        NoticeText.Text = message;
        UndoBt.Visibility = undo == null ? Visibility.Collapsed : Visibility.Visible;
        Notice.Visibility = Visibility.Visible;
        _noticeTimer.Stop();
        _noticeTimer.Interval = TimeSpan.FromSeconds(seconds);
        _noticeTimer.Start();
    }

    private void HideNotice()
    {
        _noticeTimer.Stop();
        Notice.Visibility = Visibility.Collapsed;
        _undo = null;
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        var undo = _undo;
        HideNotice();
        undo?.Invoke();
    }

    private void StatsPopup_Opened(object sender, EventArgs e)
    {
        UpdateTodayStats();
        var today = DateTime.Today;
        var days = Enumerable.Range(-6, 7).Select(offset =>
        {
            var date = today.AddDays(offset);
            var entry = _stats.Days.FirstOrDefault(d => d.Date == date.ToString("yyyy-MM-dd")) ?? new DailyStat();
            return (Date: date, Data: entry);
        }).ToList();

        int max = Math.Max(1, days.Max(d => d.Data.FocusMinutes));
        WeekBars.ItemsSource = days.Select(d => new
        {
            Day = d.Date == today ? "今天" : d.Date.ToString("M/d"),
            Minutes = d.Data.FocusMinutes,
            BarHeight = d.Data.FocusMinutes > 0 ? Math.Max(4, 72.0 * d.Data.FocusMinutes / max) : 0,
            Color = d.Date == today ? FindResource("FocusBrush") : FindResource("CodeBrush"),
            Summary = $"{d.Date:M月d日} · {d.Data.Pomodoros} 个番茄 · 敲击 {d.Data.Keystrokes:N0} 次"
        }).ToList();

        WeekTotal.Text = $"{days.Sum(d => d.Data.FocusMinutes):N0} 分钟";
        WeekSummary.Text = $"完成 {days.Sum(d => d.Data.Pomodoros)} 个番茄    ·    敲击 {days.Sum(d => d.Data.Keystrokes):N0} 次";
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = Shortcut.Read(e);
        if (key.Button == Key.None) return;
        if (key.Button == Key.Escape && key.Modifiers == ModifierKeys.None)
        {
            // 先让展开的列表或统计浮层响应 Esc。
            if (TaskComboBox.IsDropDownOpen || StepTypeBox.IsDropDownOpen) return;
            if (StatsButton.IsChecked == true)
            {
                StatsButton.IsChecked = false;
                e.Handled = true;
                return;
            }
        }

        var map = _settings.Shortcuts;
        if (key == map.Toggle)
        {
            if (!e.IsRepeat && StartBt.IsEnabled)
            {
                StartBt.Focus();
                StartBt_Click(sender, e);
            }
        }
        else if (key == map.Pause)
        {
            if (!e.IsRepeat && _isRunning) PauseTimer();
        }
        else if (key == map.NewTask)
        {
            if (!e.IsRepeat && !_phaseStarted)
            {
                StatsButton.IsChecked = false;
                NewTaskInput.Focus();
            }
        }
        else
        {
            // 只让单次普通回车提交输入，避免改绑后误提交，或长按时触发刚获得焦点的按钮。
            // 聚焦在开始按钮上时，回车/空格会被按钮当作激活键，必须拦下，否则改绑后仍能开始或暂停。
            if (key.Button == Key.Enter && (key.Modifiers != ModifierKeys.None || e.IsRepeat))
                e.Handled = true;
            else if (key.Button is Key.Enter or Key.Space && key.Modifiers == ModifierKeys.None
                     && Keyboard.FocusedElement == StartBt)
                e.Handled = true;
            return;
        }
        e.Handled = true;
    }

    private void Preferences_Click(object sender, RoutedEventArgs e)
    {
        StatsButton.IsChecked = false;
        var dialog = new PreferencesWindow(_settings) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        _settings = dialog.Draft;
        UpdateShortcutHints();
        ApplyModeUi();
        ShowNotice("设置已保存", seconds: 2);
    }

    private void UpdateShortcutHints()
    {
        static string Hint(string label, Shortcut key) => key.Button == Key.None ? label : $"{label}  {key}";
        var map = _settings.Shortcuts;
        StartBt.ToolTip = Hint("开始或暂停", map.Toggle);
        if (map.Pause.Button != Key.None)
            StartBt.ToolTip += $"\n仅暂停  {map.Pause}";
        NewTaskInput.ToolTip = Hint("新建任务", map.NewTask);
    }

    private void ResetBt_Click(object sender, RoutedEventArgs e)
    {
        if (_isRunning || !_phaseStarted) return;
        if (MessageBox.Show(this, "重置当前阶段？本段已用时间将清零，已统计的敲击次数会保留。",
                "重置计时", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel)
            != MessageBoxResult.OK) return;
        ResetTimer();
        ShowNotice("本阶段已重置，可以编辑任务和时长");
    }

    private void SkipBreak_Click(object sender, RoutedEventArgs e)
    {
        if (_phase != PomodoroPhase.Focus) FinishPhase(skipped: true);
    }

    private void ClearSelection_Click(object sender, RoutedEventArgs e)
    {
        TaskComboBox.SelectedIndex = -1;
    }

    private void RefreshControls()
    {
        // 暂停只锁定任务归属和阶段编排，小窗偏好与自动开始仍可调整。
        TaskEntry.IsEnabled = TaskActions.IsEnabled = !_phaseStarted;
        ClearSelectionBt.IsEnabled = TaskComboBox.IsEnabled = !_phaseStarted;
        ModeSelector.IsEnabled = StandardSettingsPanel.IsEnabled = CustomSettingsPanel.IsEnabled = !_phaseStarted;
        StandardSettingsPanel.Opacity = CustomSettingsPanel.Opacity = _phaseStarted ? .65 : 1;
        ResetBt.Visibility = _phaseStarted && !_isRunning ? Visibility.Visible : Visibility.Collapsed;
        SkipBreakBt.Visibility = _phase == PomodoroPhase.Focus ? Visibility.Collapsed : Visibility.Visible;
        StartBt.IsEnabled = _remainingSeconds > 0;
        NextText.Text = GetNextHint();
        TaskbarItemInfo.ProgressState = _isRunning ? TaskbarItemProgressState.Normal :
            _phaseStarted ? TaskbarItemProgressState.Paused : TaskbarItemProgressState.None;
    }

    private string GetNextHint()
    {
        if (_phaseStarted && !_isRunning) return "已暂停   ·   重置后可编辑计划";
        if (IsCustomMode)
        {
            var steps = GetCurrentSteps()!;
            if (steps.Count == 0) return "请在左侧添加第一个阶段";
            if (_customStepIndex + 1 == steps.Count) return "本阶段结束后完成计划";
            var next = steps[_customStepIndex + 1];
            return $"下一项   ·   {next.DisplayText}";
        }

        if (_phase != PomodoroPhase.Focus) return $"接下来   ·   专注 {_settings.FocusMinutes} 分钟";
        return _cycleCount + 1 >= _settings.LongBreakInterval
            ? $"接下来   ·   长休息 {_settings.LongBreakMinutes} 分钟"
            : $"接下来   ·   短休息 {_settings.ShortBreakMinutes} 分钟";
    }

    private void SaveSession()
    {
        double remaining = _remainingAtStartSeconds;
        if (_isRunning) remaining -= _phaseStopwatch.Elapsed.TotalSeconds;
        AppStorage.Save("session.json", new SessionState
        {
            TaskId = _currentTaskId,
            Phase = _phase,
            CycleCount = _cycleCount,
            StepIndex = _customStepIndex,
            RemainingSeconds = _phaseStarted ? Math.Max(0, remaining) : null
        });
    }

    private void RestoreSession()
    {
        var session = AppStorage.Load<SessionState>("session.json");
        if (session.TaskId != null && !_tasks.Any(t => t.Id == session.TaskId))
            session = new SessionState();

        _currentTaskId = session.TaskId;
        _cycleCount = Math.Clamp(session.CycleCount, 0, _settings.LongBreakInterval - 1);
        _customStepIndex = session.StepIndex;
        _phase = Enum.IsDefined(session.Phase) ? session.Phase : PomodoroPhase.Focus;
        RefreshTaskList();
        ResetTimer();

        // 离线时间不计入专注，恢复时等用户手动继续。
        if (session.RemainingSeconds is not > 0 || _remainingSeconds == 0) return;
        _remainingAtStartSeconds = Math.Min(session.RemainingSeconds.Value, _remainingSeconds);
        _remainingSeconds = (int)Math.Ceiling(_remainingAtStartSeconds);
        _phaseStarted = true;
        UpdateTimeText();
        UpdateProgress();
        UpdateStartButton();
        ShowNotice("已恢复上一次计时，点击继续即可接着计时");
    }
}
