using MaterialDesignThemes.Wpf;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Media;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace FanQieZhong
{
    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer _timer;
        private readonly Stopwatch _phaseStopwatch = new();
        private AppSettings _settings = new();
        private StatsData _stats = new();
        private readonly List<TaskItem> _tasks = new();
        private PomodoroPhase _phase = PomodoroPhase.Focus;
        private int _remainingSeconds;
        private double _remainingAtStartSeconds;
        private bool _isRunning;
        private bool _phaseStarted;
        private int _cycleCount;
        private int _customStepIndex;
        private string? _currentTaskId;
        private bool _isLoadingUi = true;

        public MainWindow()
        {
            InitializeComponent();
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(200);
            _timer.Tick += Timer_Tick;
            _bgmTimer = new DispatcherTimer();
            _bgmTimer.Interval = TimeSpan.FromMilliseconds(500);
            _bgmTimer.Tick += BgmTimer_Tick;
            ResetTimer();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _noticeTimer.Tick += (_, _) => HideNotice();
            _dayTimer.Tick += (_, _) =>
            {
                if (_shownDate != DateTime.Today) UpdateTodayStats();
            };
            _dayTimer.Start();
            AppStorage.StorageError += OnStorageError;
            LoadData();
            LoadMusic();
            AdjustHeader();
            SizeChanged += (_, _) => AdjustHeader();
            Closing += MainWindow_Closing;
            Activated += (_, _) => UpdateTodayStats();
        }

        private void AdjustHeader()
        {
            DateText.Visibility = ActualWidth >= 1060 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnStorageError(string message) => ShowNotice(message);

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (StandardSettingsPanel.IsKeyboardFocusWithin) StartBt.Focus();
            _timer.Stop();
            _bgmTimer.Stop();
            StopCompanion();
            _noticeTimer.Stop();
            _dayTimer.Stop();
            SaveSession();
            SaveMusic();
            MediaPlayer.Close();
            SaveData();
            AppStorage.StorageError -= OnStorageError;
        }

        #region 数据加载与保存

        private void LoadData()
        {
            _settings = AppStorage.Load<AppSettings>("settings.json");
            NormalizeSettings();
            UpdateShortcutHints();

            _tasks.Clear();
            var loadedTasks = AppStorage.Load<List<TaskItem>>("tasks.json");
            if (loadedTasks != null)
            {
                foreach (var task in loadedTasks)
                {
                    if (task == null) continue;
                    task.CustomSteps ??= new List<CustomStep>();
                    task.CustomSteps.RemoveAll(step => step == null);
                    foreach (var step in task.CustomSteps)
                    {
                        step.Minutes = Math.Clamp(step.Minutes, 1, 180);
                    }
                    _tasks.Add(task);
                }
            }

            _stats = AppStorage.Load<StatsData>("stats.json");
            _stats.Days ??= new List<DailyStat>();
            _stats.Days.RemoveAll(day => day == null);

            _isLoadingUi = true;
            DisplayDurations();
            AutoStartCheckBox.IsChecked = _settings.AutoStartNext;
            _isLoadingUi = false;

            RestoreSession();
            UpdateTodayStats();
        }

        private void SaveData()
        {
            AppStorage.Save("settings.json", _settings);
            AppStorage.Save("tasks.json", _tasks);
            AppStorage.Save("stats.json", _stats);
        }

        private void NormalizeSettings()
        {
            var loaded = _settings.Shortcuts;
            _settings.Shortcuts = loaded?.Normalize() ?? new ShortcutMap();
            _settings.FocusMinutes = Math.Clamp(_settings.FocusMinutes, 1, 180);
            _settings.ShortBreakMinutes = Math.Clamp(_settings.ShortBreakMinutes, 1, 60);
            _settings.LongBreakMinutes = Math.Clamp(_settings.LongBreakMinutes, 1, 120);
            _settings.LongBreakInterval = Math.Clamp(_settings.LongBreakInterval, 1, 12);

            // 文件里的非法或重复键位会被清掉，立即写回，避免设置界面与实际行为长期不一致。
            if (!Equals(loaded, _settings.Shortcuts)) AppStorage.Save("settings.json", _settings);
        }

        #endregion

        #region 番茄钟

        private TaskItem? GetSelectedTask()
        {
            return _currentTaskId == null
                ? null
                : _tasks.FirstOrDefault(t => t.Id == _currentTaskId);
        }

        private bool IsCustomMode => GetSelectedTask()?.CustomMode == true;

        private List<CustomStep>? GetCurrentSteps()
        {
            return GetSelectedTask()?.CustomSteps;
        }

        private void EnsureCustomStepIndex()
        {
            var steps = GetCurrentSteps();
            if (steps == null || steps.Count == 0)
            {
                _customStepIndex = 0;
                return;
            }

            if (_customStepIndex < 0 || _customStepIndex >= steps.Count)
            {
                _customStepIndex = 0;
            }
        }

        private int GetPhaseSeconds(PomodoroPhase phase)
        {
            if (IsCustomMode)
            {
                var steps = GetCurrentSteps();
                if (steps == null || steps.Count == 0) return 0;

                EnsureCustomStepIndex();
                return Math.Max(1, steps[_customStepIndex].Minutes) * 60;
            }

            return phase switch
            {
                PomodoroPhase.Focus => _settings.FocusMinutes * 60,
                PomodoroPhase.ShortBreak => _settings.ShortBreakMinutes * 60,
                PomodoroPhase.LongBreak => _settings.LongBreakMinutes * 60,
                _ => _settings.FocusMinutes * 60
            };
        }

        private void ResetTimer()
        {
            StopCompanion();
            _timer.Stop();
            _phaseStopwatch.Reset();
            _isRunning = false;
            _phaseStarted = false;

            if (IsCustomMode)
            {
                var steps = GetCurrentSteps();
                if (steps != null && steps.Count > 0)
                {
                    EnsureCustomStepIndex();
                    _phase = steps[_customStepIndex].IsFocus ? PomodoroPhase.Focus : PomodoroPhase.ShortBreak;
                }
                else
                {
                    _phase = PomodoroPhase.Focus;
                }
            }

            _remainingSeconds = GetPhaseSeconds(_phase);
            _remainingAtStartSeconds = _remainingSeconds;
            UpdatePhaseUi();
            UpdateTimeText();
            UpdateProgress();
            UpdateStartButton();
        }

        private void StartTimer()
        {
            if (_isRunning || _remainingSeconds <= 0) return;
            if (IsCodeMode && _phase == PomodoroPhase.Focus && !StartCompanion())
            {
                ShowPanels();
                return;
            }

            HideNotice();
            _phaseStopwatch.Restart();
            _timer.Start();
            _isRunning = true;
            _phaseStarted = true;
            UpdateStartButton();
            UpdateTimeText();
            HidePanels();
        }

        private void PauseTimer()
        {
            if (!_isRunning) return;
            _phaseStopwatch.Stop();
            _remainingAtStartSeconds -= _phaseStopwatch.Elapsed.TotalSeconds;
            if (_remainingAtStartSeconds <= 0)
            {
                FinishPhase();
                return;
            }

            _remainingSeconds = (int)Math.Ceiling(_remainingAtStartSeconds);
            _timer.Stop();
            _isRunning = false;
            StopCompanion();
            UpdateTimeText();
            UpdateProgress();
            UpdateStartButton();
            ShowPanels();
            SaveSession();
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            double remaining = _remainingAtStartSeconds - _phaseStopwatch.Elapsed.TotalSeconds;
            if (remaining <= 0)
            {
                _remainingSeconds = 0;
                UpdateTimeText();
                UpdateProgress();
                FinishPhase();
                return;
            }

            int seconds = (int)Math.Ceiling(remaining);
            if (_remainingSeconds == seconds) return;
            _remainingSeconds = seconds;
            UpdateTimeText();
            UpdateProgress();
        }

        private void FinishPhase(bool skipped = false)
        {
            _timer.Stop();
            _phaseStopwatch.Stop();
            _isRunning = false;
            StopCompanion();

            bool completedFocus = _phase == PomodoroPhase.Focus;
            if (completedFocus)
                RecordFocusComplete(GetPhaseSeconds(_phase) / 60);

            bool planComplete = false;
            if (IsCustomMode)
            {
                _customStepIndex++;
                planComplete = _customStepIndex >= GetCurrentSteps()!.Count;
                if (planComplete) _customStepIndex = 0;
            }
            else if (completedFocus)
            {
                _cycleCount++;
                _phase = PomodoroPhase.ShortBreak;
                if (_cycleCount >= _settings.LongBreakInterval)
                {
                    _phase = PomodoroPhase.LongBreak;
                    _cycleCount = 0;
                }
            }
            else
            {
                _phase = PomodoroPhase.Focus;
            }

            ResetTimer();
            if (!skipped) SystemSounds.Exclamation.Play();
            if (!planComplete && (IsCustomMode || _settings.AutoStartNext))
                StartTimer();
            else
                ShowPanels();

            SaveSession();
            string message = completedFocus ? "专注完成" : skipped ? "已跳过休息" : "休息结束";
            string next = _isRunning ? $"已开始{PhaseText.Text}" : $"接下来是{PhaseText.Text}";
            ShowNotice(planComplete ? "自定义计划已完成" : $"{message}，{next}");
        }

        private void RecordFocusComplete(int focusMinutes)
        {
            var day = GetOrCreateDay(DateTime.Today);
            day.Pomodoros++;
            day.FocusMinutes += focusMinutes;

            var task = GetSelectedTask();
            if (task != null) task.Pomodoros++;

            UpdateTodayStats();
            SaveData();
        }

        private void UpdateTodayStats()
        {
            var date = DateTime.Today;
            _shownDate = date;
            string today = date.ToString("yyyy-MM-dd");
            var day = _stats.Days.FirstOrDefault(d => d.Date == today);
            DateText.Text = date.ToString("M月d日  dddd", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
            TodayTotalText.Text = (day?.FocusMinutes ?? 0).ToString();
            TodayCountText.Text = (day?.Pomodoros ?? 0).ToString();
            TodayKeysText.Text = (day?.Keystrokes ?? 0).ToString("N0");
            AllKeysText.Text = $"代码模式累计敲击  {_stats.Days.Sum(d => d.Keystrokes):N0} 次";

            var completed = _tasks
                .Where(t => t.IsDone && t.CompletedDate == today)
                .Select(t => t.Title)
                .ToList();
            TodayDoneText.Text = completed.Count.ToString();
            TodayTasksList.ItemsSource = completed;
            TodayTasksEmptyText.Visibility = completed.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdatePhaseUi()
        {
            int total = Math.Max(1, GetPhaseSeconds(_phase));
            LineProgress.Maximum = total;
            bool focus = _phase == PomodoroPhase.Focus;
            string colorKey = _phase switch
            {
                PomodoroPhase.ShortBreak => "ShortBreakBrush",
                PomodoroPhase.LongBreak => "LongBreakBrush",
                _ => IsCodeMode ? "CodeBrush" : "FocusBrush"
            };
            TextElement.SetForeground(Clock, (Brush)FindResource(colorKey));
            CodeSymbol.Visibility = focus && IsCodeMode ? Visibility.Visible : Visibility.Collapsed;
            FocusSymbol.Visibility = focus && !IsCodeMode ? Visibility.Visible : Visibility.Collapsed;
            BreakSymbol.Visibility = focus ? Visibility.Collapsed : Visibility.Visible;
            BreakSymbol.Kind = _phase == PomodoroPhase.LongBreak ? PackIconKind.WeatherNight : PackIconKind.CoffeeOutline;

            if (IsCustomMode)
            {
                var steps = GetCurrentSteps();
                if (steps == null || steps.Count == 0)
                {
                    PhaseText.Text = "自定义";
                    RoundText.Text = "请先添加计时阶段";
                    return;
                }

                EnsureCustomStepIndex();
                PhaseText.Text = focus ? "专注" : "休息";
                RoundText.Text = $"第 {_customStepIndex + 1} / {steps.Count} 项";
                return;
            }

            (PhaseText.Text, RoundText.Text) = _phase switch
            {
                PomodoroPhase.ShortBreak => ("短休息", $"本轮已完成 {_cycleCount} 个番茄"),
                PomodoroPhase.LongBreak => ("长休息", "本轮完成，好好放松一下"),
                _ => (IsCodeMode ? "代码专注" : "专注", $"第 {_cycleCount + 1} 个番茄")
            };
        }

        private void UpdateTimeText()
        {
            int min = _remainingSeconds / 60;
            int sec = _remainingSeconds % 60;
            TimeText.Text = $"{min:D2}:{sec:D2}";
            _overlay?.UpdateTime(TimeText.Text);
            Title = _phaseStarted ? $"{TimeText.Text} · {(_isRunning ? PhaseText.Text : "已暂停")} · 番茄钟" : "番茄钟 V4.0";
        }

        private void UpdateProgress()
        {
            int total = Math.Max(1, GetPhaseSeconds(_phase));
            double elapsed = Math.Clamp(total - _remainingSeconds, 0, total);
            Dial.Remaining = _remainingSeconds / (double)total;
            LineProgress.Value = elapsed;
            TaskbarItemInfo.ProgressValue = elapsed / total;
        }

        private void UpdateStartButton()
        {
            StartIcon.Kind = _isRunning ? PackIconKind.Pause : PackIconKind.Play;
            StartText.Text = _isRunning ? "暂停" : _phaseStarted ? "继续" :
                _phase == PomodoroPhase.Focus ? "开始专注" : "开始休息";
            AutomationProperties.SetName(StartBt, StartText.Text);
            RefreshControls();
        }

        private void StartBt_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunning)
            {
                PauseTimer();
            }
            else
            {
                StartTimer();
            }
        }

        private void HidePanels()
        {
            StatsButton.IsChecked = false;
            StartBt.Focus();
            SetPanelsVisible(false);
        }

        private void ShowPanels() => SetPanelsVisible(true);

        private void SetPanelsVisible(bool visible)
        {
            AnimatePanel(LeftPanel, TranslateTransform.XProperty, -42, visible);
            AnimatePanel(RightPanel, TranslateTransform.XProperty, 42, visible);
            AnimatePanel(TopPanel, TranslateTransform.YProperty, -30, visible);
        }

        private static void AnimatePanel(FrameworkElement panel, DependencyProperty axis, double offset, bool visible)
        {
            panel.IsHitTestVisible = visible;
            if (visible) panel.Visibility = Visibility.Visible;

            if (!SystemParameters.ClientAreaAnimation)
            {
                panel.BeginAnimation(OpacityProperty, null);
                panel.RenderTransform.BeginAnimation(axis, null);
                panel.Visibility = visible ? Visibility.Visible : Visibility.Hidden;
                return;
            }

            var duration = TimeSpan.FromMilliseconds(260);
            var easing = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            var fade = new DoubleAnimation(visible ? 1 : 0, duration) { EasingFunction = easing };
            if (!visible)
            {
                fade.Completed += (_, _) =>
                {
                    if (!panel.IsHitTestVisible) panel.Visibility = Visibility.Hidden;
                };
            }

            panel.BeginAnimation(OpacityProperty, fade);
            panel.RenderTransform.BeginAnimation(axis, new DoubleAnimation(visible ? 0 : offset, duration) { EasingFunction = easing });
        }

        #endregion

        #region 设置

        private static int ParseClamped(string text, int min, int max, int fallback)
        {
            return int.TryParse(text.Trim(), out int value) ? Math.Clamp(value, min, max) : fallback;
        }

        private void Duration_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            StartBt.Focus();
            e.Handled = true;
        }

        private void Duration_LostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (_isLoadingUi || _phaseStarted) return;

            _settings.FocusMinutes = ParseClamped(FocusMinutesBox.Text, 1, 180, _settings.FocusMinutes);
            _settings.ShortBreakMinutes = ParseClamped(ShortBreakMinutesBox.Text, 1, 60, _settings.ShortBreakMinutes);
            _settings.LongBreakMinutes = ParseClamped(LongBreakMinutesBox.Text, 1, 120, _settings.LongBreakMinutes);
            _settings.LongBreakInterval = ParseClamped(LongBreakIntervalBox.Text, 1, 12, _settings.LongBreakInterval);
            _cycleCount = Math.Min(_cycleCount, _settings.LongBreakInterval - 1);
            DisplayDurations();
            ApplyModeUi();
            ResetTimer();
            AppStorage.Save("settings.json", _settings);
        }

        private void DisplayDurations()
        {
            FocusMinutesBox.Text = _settings.FocusMinutes.ToString();
            ShortBreakMinutesBox.Text = _settings.ShortBreakMinutes.ToString();
            LongBreakMinutesBox.Text = _settings.LongBreakMinutes.ToString();
            LongBreakIntervalBox.Text = _settings.LongBreakInterval.ToString();
        }

        private void StepMinutes_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter || e.IsRepeat) return;
            AddStepBt_Click(sender, e);
            e.Handled = true;
        }

        private void AutoStartCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;

            _settings.AutoStartNext = AutoStartCheckBox.IsChecked == true;
            AppStorage.Save("settings.json", _settings);
        }

        private void ModeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoadingUi) return;

            var task = GetSelectedTask();
            var selected = (TimingMode)ModeSelector.SelectedIndex;
            if (ModeSelector.SelectedIndex < 0 || (task == null && selected == TimingMode.Custom))
            {
                ModeSelector.SelectedIndex = (int)CurrentMode;
                return;
            }
            if (selected == CurrentMode) return;

            if (task != null)
            {
                task.CustomMode = selected == TimingMode.Custom;
                task.CodeMode = selected == TimingMode.Code;
                AppStorage.Save("tasks.json", _tasks);
            }
            else
            {
                _settings.FreeCodeMode = selected == TimingMode.Code;
                AppStorage.Save("settings.json", _settings);
            }

            ApplyModeUi();
            RefreshStepList();
            ResetPlan();
        }

        private void ApplyModeUi()
        {
            var task = GetSelectedTask();
            bool custom = task?.CustomMode == true;

            CustomSettingsPanel.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            StandardSettingsPanel.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;

            OverlayOptions.Visibility = IsCodeMode ? Visibility.Visible : Visibility.Collapsed;
            AutoStartCheckBox.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
            if (IsCodeMode)
            {
                ModeHintText.Text = _settings.CompactCompanion ? "精简小窗，仅显示次数和时间" : "实时显示键位，仅保存每日次数";
            }
            else if (task == null)
            {
                ModeHintText.Text = "选中任务后可自定义计时";
            }
            else if (custom)
            {
                ModeHintText.Text = "按添加顺序依次专注或休息";
            }
            else
            {
                ModeHintText.Text = $"每完成 {_settings.LongBreakInterval} 个番茄，长休息一次";
            }
        }

        #endregion

        #region 任务列表与自定义时长列表

        private void RefreshTaskList()
        {
            string? keepId = _currentTaskId;

            _isLoadingUi = true;
            TaskComboBox.ItemsSource = null;
            TaskComboBox.ItemsSource = _tasks;
            var current = keepId == null ? null : _tasks.FirstOrDefault(t => t.Id == keepId);
            TaskComboBox.SelectedItem = current;
            _isLoadingUi = false;

            _currentTaskId = current?.Id;
            UpdateCurrentTaskText();
            UpdateSelectedTaskUi();
        }

        private void UpdateCurrentTaskText()
        {
            var task = GetSelectedTask();
            CurrentTaskText.Text = task?.Title ?? string.Empty;
        }

        private void UpdateSelectedTaskUi()
        {
            var task = GetSelectedTask();
            bool hasTask = task != null;

            CustomModeItem.IsEnabled = hasTask;
            TaskDoneCheckBox.IsEnabled = hasTask;
            DeleteTaskBt.IsEnabled = hasTask;
            ClearSelectionBt.Visibility = hasTask ? Visibility.Visible : Visibility.Collapsed;

            _isLoadingUi = true;
            ModeSelector.SelectedIndex = (int)CurrentMode;
            TaskDoneCheckBox.IsChecked = hasTask && task!.IsDone;
            _isLoadingUi = false;

            ApplyModeUi();
            RefreshStepList();
        }

        private void RefreshStepList()
        {
            var task = GetSelectedTask();
            StepListBox.ItemsSource = null;
            StepListBox.ItemsSource = task?.CustomSteps;
        }

        private void AddTaskBt_Click(object sender, RoutedEventArgs e)
        {
            string title = NewTaskInput.Text.Trim();
            if (string.IsNullOrEmpty(title))
            {
                NewTaskInput.Focus();
                ShowNotice("请先输入任务名");
                return;
            }

            var task = new TaskItem { Title = title, CodeMode = IsCodeMode };
            _tasks.Add(task);
            NewTaskInput.Clear();
            _currentTaskId = task.Id;
            RefreshTaskList();
            AppStorage.Save("tasks.json", _tasks);
            ResetPlan();
            StartBt.Focus();
        }

        private void ResetPlan()
        {
            _phase = PomodoroPhase.Focus;
            _cycleCount = 0;
            _customStepIndex = 0;
            ResetTimer();
        }

        private void NewTaskInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                AddTaskBt_Click(sender, e);
                e.Handled = true;
            }
        }

        private void TaskComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoadingUi) return;

            _currentTaskId = (TaskComboBox.SelectedItem as TaskItem)?.Id;
            UpdateCurrentTaskText();
            UpdateSelectedTaskUi();
            ResetPlan();
        }

        private void TaskDoneCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi) return;

            var task = GetSelectedTask();
            if (task == null) return;

            task.IsDone = TaskDoneCheckBox.IsChecked == true;
            task.CompletedDate = task.IsDone ? DateTime.Now.ToString("yyyy-MM-dd") : null;

            // 刷新下拉列表中的显示（含完成标记）
            RefreshTaskList();
            AppStorage.Save("tasks.json", _tasks);
            UpdateTodayStats();
        }

        private void DeleteTaskBt_Click(object sender, RoutedEventArgs e)
        {
            var task = GetSelectedTask();
            if (task == null) return;

            int index = _tasks.IndexOf(task);
            _tasks.RemoveAt(index);
            _currentTaskId = null;
            RefreshTaskList();
            AppStorage.Save("tasks.json", _tasks);
            UpdateTodayStats();
            ResetPlan();

            ShowNotice("任务已删除", () =>
            {
                _tasks.Insert(Math.Min(index, _tasks.Count), task);
                _currentTaskId = task.Id;
                RefreshTaskList();
                ResetPlan();
                AppStorage.Save("tasks.json", _tasks);
                UpdateTodayStats();
            });
        }

        private void AddStepBt_Click(object sender, RoutedEventArgs e)
        {
            var task = GetSelectedTask();
            if (task == null) return;

            if (!int.TryParse(StepMinutesBox.Text.Trim(), out int minutes))
            {
                StepMinutesBox.Focus();
                StepMinutesBox.SelectAll();
                ShowNotice("请输入 1 至 180 之间的分钟数");
                return;
            }

            minutes = Math.Clamp(minutes, 1, 180);
            StepMinutesBox.Text = minutes.ToString();
            task.CustomSteps.Add(new CustomStep
            {
                IsFocus = StepTypeBox.SelectedIndex == 0,
                Minutes = minutes
            });

            AppStorage.Save("tasks.json", _tasks);
            RefreshStepList();

            ResetTimer();
        }

        private void DeleteStep_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button || button.Tag is not CustomStep step) return;

            var task = GetSelectedTask();
            if (task?.CustomSteps == null) return;

            int removed = task.CustomSteps.IndexOf(step);
            if (removed < 0) return;
            task.CustomSteps.RemoveAt(removed);
            if (removed < _customStepIndex) _customStepIndex--;
            if (_customStepIndex >= task.CustomSteps.Count) _customStepIndex = 0;

            AppStorage.Save("tasks.json", _tasks);
            RefreshStepList();

            ResetTimer();
        }

        #endregion
    }
}
