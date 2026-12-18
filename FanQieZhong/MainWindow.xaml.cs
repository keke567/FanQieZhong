using MaterialDesignThemes.Wpf;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FanQieZhong
{
    public class SongItem
    {
        public string Title { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string? CoverPath { get; set; }
    }

    public partial class MainWindow : Window
    {
        private enum PomodoroPhase
        {
            Focus,
            ShortBreak,
            LongBreak
        }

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

        // ========== BGM 字段 ==========
        private readonly List<SongItem> _songList = new List<SongItem>();
        private int _currentSongIndex = -1;
        private readonly DispatcherTimer _bgmTimer;   // 刷新播放进度
        private bool _isPlaying;                      // 是否正在播放
        private bool _isUpdatingProgress;             // 防止进度条回写死循环
        private int _loopMode;
        // ==============================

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
            // 初始化播放控件
            MediaPlayer.Volume = VolumeSlider.Value;
            RefreshPlayList();
            UpdatePlayButton();
            LoadData();
            AdjustHeader();
            SizeChanged += (_, _) => AdjustHeader();
            Closing += MainWindow_Closing;
            Activated += (_, _) => UpdateTodayStats();
        }

        private void AdjustHeader()
        {
            DateText.Visibility = ActualWidth >= 1010 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            _timer.Stop();
            _bgmTimer.Stop();
            StopCompanion();
            SaveData();
        }

        #region 数据加载与保存

        private void LoadData()
        {
            _settings = AppStorage.Load<AppSettings>("settings.json");
            NormalizeSettings();

            _tasks.Clear();
            var loadedTasks = AppStorage.Load<List<TaskItem>>("tasks.json");
            if (loadedTasks != null)
            {
                foreach (var task in loadedTasks)
                {
                    if (task == null) continue;
                    task.CustomSteps ??= new List<CustomStep>();
                    foreach (var step in task.CustomSteps)
                    {
                        if (step != null) step.Minutes = Math.Clamp(step.Minutes, 1, 180);
                    }
                    _tasks.Add(task);
                }
            }

            _stats = AppStorage.Load<StatsData>("stats.json");
            if (_stats.Days == null) _stats.Days = new List<DailyStat>();

            _isLoadingUi = true;
            FocusMinutesBox.Text = _settings.FocusMinutes.ToString();
            ShortBreakMinutesBox.Text = _settings.ShortBreakMinutes.ToString();
            LongBreakMinutesBox.Text = _settings.LongBreakMinutes.ToString();
            LongBreakIntervalBox.Text = _settings.LongBreakInterval.ToString();
            AutoStartCheckBox.IsChecked = _settings.AutoStartNext;
            _isLoadingUi = false;

            RefreshTaskList();
            UpdateTodayStats();
            ResetTimer();
        }

        private void SaveData()
        {
            AppStorage.Save("settings.json", _settings);
            AppStorage.Save("tasks.json", _tasks);
            AppStorage.Save("stats.json", _stats);
        }

        private void NormalizeSettings()
        {
            _settings.FocusMinutes = Math.Clamp(_settings.FocusMinutes, 1, 180);
            _settings.ShortBreakMinutes = Math.Clamp(_settings.ShortBreakMinutes, 1, 60);
            _settings.LongBreakMinutes = Math.Clamp(_settings.LongBreakMinutes, 1, 120);
            _settings.LongBreakInterval = Math.Clamp(_settings.LongBreakInterval, 1, 12);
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
            UpdatePhaseUi();
            UpdateTimeText();
            UpdateProgress();
            UpdateStartButton();
        }

        private void StartTimer()
        {
            if (IsCustomMode)
            {
                var steps = GetCurrentSteps();
                if (steps == null || steps.Count == 0)
                {
                    MessageBox.Show(this, "请先为当前任务添加专注或休息时间。", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                EnsureCustomStepIndex();
            }

            if (_remainingSeconds <= 0)
            {
                _remainingSeconds = GetPhaseSeconds(_phase);
                if (_remainingSeconds <= 0) return;
            }

            if (IsCodeMode && _phase == PomodoroPhase.Focus && !StartCompanion()) return;

            _remainingAtStartSeconds = _remainingSeconds;
            _phaseStopwatch.Restart();
            _timer.Start();
            _isRunning = true;
            _phaseStarted = true;
            UpdateStartButton();
            HidePanels();
        }

        private void PauseTimer()
        {
            _remainingSeconds = GetRemainingSeconds();
            _phaseStopwatch.Stop();
            _timer.Stop();
            _isRunning = false;
            StopCompanion();
            UpdateTimeText();
            UpdateProgress();
            UpdateStartButton();
            ShowPanels();
        }

        private int GetRemainingSeconds()
        {
            double remaining = _remainingAtStartSeconds - _phaseStopwatch.Elapsed.TotalSeconds;
            return remaining <= 0 ? 0 : (int)Math.Ceiling(remaining);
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

            _remainingSeconds = (int)Math.Ceiling(remaining);
            UpdateTimeText();
            UpdateProgress();
        }

        private void FinishPhase()
        {
            _timer.Stop();
            _phaseStopwatch.Stop();
            _isRunning = false;
            StopCompanion();

            if (IsCustomMode)
            {
                var steps = GetCurrentSteps();
                if (steps == null || steps.Count == 0)
                {
                    ResetTimer();
                    return;
                }

                EnsureCustomStepIndex();
                var step = steps[_customStepIndex];
                if (step.IsFocus)
                {
                    RecordFocusComplete(step.Minutes);
                }

                AdvanceCustomStep();
                return;
            }

            PomodoroPhase finished = _phase;
            string message;

            if (finished == PomodoroPhase.Focus)
            {
                RecordFocusComplete(_settings.FocusMinutes);
                _cycleCount++;
                if (_cycleCount >= _settings.LongBreakInterval)
                {
                    _phase = PomodoroPhase.LongBreak;
                    _cycleCount = 0;
                    message = "专注完成！开始长休息吧。";
                }
                else
                {
                    _phase = PomodoroPhase.ShortBreak;
                    message = "专注完成！休息一下吧。";
                }
            }
            else
            {
                _phase = PomodoroPhase.Focus;
                message = finished == PomodoroPhase.LongBreak
                    ? "长休息结束，开始新一轮专注吧。"
                    : "休息结束，开始专注吧。";
            }

            _remainingSeconds = GetPhaseSeconds(_phase);
            _phaseStarted = false;
            UpdatePhaseUi();
            UpdateTimeText();
            UpdateProgress();
            ShowPanels();

            SystemSounds.Exclamation.Play();
            MessageBox.Show(this, message, "番茄钟", MessageBoxButton.OK, MessageBoxImage.Information);

            if (_settings.AutoStartNext)
            {
                StartTimer();
            }
            else
            {
                UpdateStartButton();
            }
        }

        /// <summary>自定义模式：按列表顺序推进到下一项</summary>
        private void AdvanceCustomStep()
        {
            var task = GetSelectedTask();
            var steps = task?.CustomSteps;
            if (steps == null || steps.Count == 0)
            {
                ResetTimer();
                return;
            }

            _customStepIndex++;
            if (_customStepIndex >= steps.Count)
            {
                // 全部完成，回到第一项待开始
                _customStepIndex = 0;
                _phase = steps[0].IsFocus ? PomodoroPhase.Focus : PomodoroPhase.ShortBreak;
                _phaseStarted = false;
                _remainingSeconds = GetPhaseSeconds(_phase);
                UpdatePhaseUi();
                UpdateTimeText();
                UpdateProgress();
                UpdateStartButton();
                ShowPanels();

                SystemSounds.Exclamation.Play();
                MessageBox.Show(this, "自定义计划全部完成！", "番茄钟",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _phase = steps[_customStepIndex].IsFocus ? PomodoroPhase.Focus : PomodoroPhase.ShortBreak;
            _phaseStarted = false;
            _remainingSeconds = GetPhaseSeconds(_phase);
            UpdatePhaseUi();
            UpdateTimeText();
            UpdateProgress();

            SystemSounds.Exclamation.Play();
            StartTimer();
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
        }

        private void UpdateProgress()
        {
            int total = Math.Max(1, GetPhaseSeconds(_phase));
            double elapsed = Math.Clamp(total - _remainingSeconds, 0, total);
            Dial.Remaining = _remainingSeconds / (double)total;
            LineProgress.Value = elapsed;
        }

        private void UpdateStartButton()
        {
            StartIcon.Kind = _isRunning ? PackIconKind.Pause : PackIconKind.Play;
            StartText.Text = _isRunning ? "暂停" : _phaseStarted ? "继续" :
                _phase == PomodoroPhase.Focus ? "开始专注" : "开始休息";
            AutomationProperties.SetName(StartBt, StartText.Text);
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

        private void SettingsBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isLoadingUi) return;

            int focus = ParseClamped(FocusMinutesBox.Text, 1, 180, _settings.FocusMinutes);
            int shortBreak = ParseClamped(ShortBreakMinutesBox.Text, 1, 60, _settings.ShortBreakMinutes);
            int longBreak = ParseClamped(LongBreakMinutesBox.Text, 1, 120, _settings.LongBreakMinutes);
            int interval = ParseClamped(LongBreakIntervalBox.Text, 1, 12, _settings.LongBreakInterval);

            bool changed = focus != _settings.FocusMinutes
                           || shortBreak != _settings.ShortBreakMinutes
                           || longBreak != _settings.LongBreakMinutes
                           || interval != _settings.LongBreakInterval;

            if (!changed) return;

            _settings.FocusMinutes = focus;
            _settings.ShortBreakMinutes = shortBreak;
            _settings.LongBreakMinutes = longBreak;
            _settings.LongBreakInterval = interval;

            AppStorage.Save("settings.json", _settings);
            ApplyModeUi();

            // 未开始计时时，立即应用新的阶段时长
            if (!_phaseStarted && !_isRunning)
            {
                ResetTimer();
            }
            else
            {
                UpdatePhaseUi();
            }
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

            _phase = PomodoroPhase.Focus;
            _cycleCount = 0;
            _customStepIndex = 0;
            ApplyModeUi();
            RefreshStepList();
            ResetTimer();
            ShowPanels();
        }

        private void ApplyModeUi()
        {
            var task = GetSelectedTask();
            bool custom = task?.CustomMode == true;

            CustomSettingsPanel.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            StandardSettingsPanel.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;

            if (IsCodeMode)
            {
                ModeHintText.Text = "实时显示键位，仅保存每日次数";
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
            if (string.IsNullOrEmpty(title)) return;

            var task = new TaskItem { Title = title, CodeMode = IsCodeMode };
            _tasks.Add(task);
            NewTaskInput.Clear();
            _currentTaskId = task.Id;
            RefreshTaskList();
            AppStorage.Save("tasks.json", _tasks);

            if (!_phaseStarted && !_isRunning)
            {
                _phase = PomodoroPhase.Focus;
                _cycleCount = 0;
                _customStepIndex = 0;
                ResetTimer();
            }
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

            if (TaskComboBox.SelectedItem is TaskItem task)
            {
                _currentTaskId = task.Id;
            }
            else
            {
                _currentTaskId = null;
            }

            UpdateCurrentTaskText();
            UpdateSelectedTaskUi();

            if (!_phaseStarted && !_isRunning)
            {
                _phase = PomodoroPhase.Focus;
                _cycleCount = 0;
                _customStepIndex = 0;
                ResetTimer();
            }
            else
            {
                UpdatePhaseUi();
                UpdateStartButton();
            }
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

            _tasks.Remove(task);
            _currentTaskId = null;
            RefreshTaskList();
            AppStorage.Save("tasks.json", _tasks);
            UpdateTodayStats();

            if (!_phaseStarted && !_isRunning)
            {
                _phase = PomodoroPhase.Focus;
                _cycleCount = 0;
                _customStepIndex = 0;
                ResetTimer();
            }
            else
            {
                UpdatePhaseUi();
            }
        }

        private void AddStepBt_Click(object sender, RoutedEventArgs e)
        {
            var task = GetSelectedTask();
            if (task == null) return;

            if (!int.TryParse(StepMinutesBox.Text.Trim(), out int minutes))
            {
                MessageBox.Show(this, "请输入正确的分钟数。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            minutes = Math.Clamp(minutes, 1, 180);
            task.CustomSteps ??= new List<CustomStep>();
            task.CustomSteps.Add(new CustomStep
            {
                IsFocus = StepTypeBox.SelectedIndex == 0,
                Minutes = minutes
            });

            AppStorage.Save("tasks.json", _tasks);
            RefreshStepList();

            if (!_phaseStarted && !_isRunning)
            {
                ResetTimer();
            }
            else
            {
                UpdatePhaseUi();
            }
        }

        private void DeleteStep_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button || button.Tag is not CustomStep step) return;

            var task = GetSelectedTask();
            if (task?.CustomSteps == null) return;

            task.CustomSteps.Remove(step);
            if (_customStepIndex >= task.CustomSteps.Count) _customStepIndex = 0;

            AppStorage.Save("tasks.json", _tasks);
            RefreshStepList();

            if (!_phaseStarted && !_isRunning)
            {
                ResetTimer();
            }
            else
            {
                UpdatePhaseUi();
            }
        }

        #endregion

        #region BGM 播放器

        /// <summary>添加本地音乐（支持多选）</summary>
        private void AddSongBt_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择音乐文件",
                Multiselect = true,
                Filter = "音频文件|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma|所有文件|*.*"
            };

            if (dlg.ShowDialog() != true) return;

            foreach (var file in dlg.FileNames)
            {
                _songList.Add(new SongItem
                {
                    Title = Path.GetFileNameWithoutExtension(file),
                    FilePath = file,
                    CoverPath = null
                });
            }

            RefreshPlayList();

            // 列表原本为空时，自动选中第一首（不自动播放）
            if (_currentSongIndex < 0 && _songList.Count > 0)
            {
                _currentSongIndex = 0;
                BgmListBox.SelectedIndex = 0;
                LoadSongInfo(_songList[0]);
            }
        }

        /// <summary>刷新播放列表显示</summary>
        private void RefreshPlayList()
        {
            BgmListBox.ItemsSource = null;
            BgmListBox.ItemsSource = _songList;
            EmptyPlaylist.Visibility = _songList.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            SongCountText.Text = $"{_songList.Count} 首";
        }

        /// <summary>播放/暂停</summary>
        private void PlayBt_Click(object sender, RoutedEventArgs e)
        {
            if (_songList.Count == 0)
            {
                MessageBox.Show("播放列表为空，请先添加本地音乐。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (_currentSongIndex < 0)
            {
                PlaySong(0);
                return;
            }

            if (_isPlaying)
            {
                MediaPlayer.Pause();
                _isPlaying = false;
                _bgmTimer.Stop();
            }
            else
            {
                MediaPlayer.Play();
                _isPlaying = true;
                _bgmTimer.Start();
            }

            UpdatePlayButton();
        }

        /// <summary>上一首</summary>
        private void PrevBt_Click(object sender, RoutedEventArgs e)
        {
            if (_songList.Count == 0) return;

            int idx = _currentSongIndex <= 0 ? _songList.Count - 1 : _currentSongIndex - 1;
            PlaySong(idx);
        }

        /// <summary>下一首</summary>
        private void NextBt_Click(object sender, RoutedEventArgs e)
        {
            if (_songList.Count == 0) return;

            int idx = (_currentSongIndex < 0 || _currentSongIndex >= _songList.Count - 1)
                ? 0
                : _currentSongIndex + 1;

            PlaySong(idx);
        }

        /// <summary>切换循环模式</summary>
        private void LoopBt_Click(object sender, RoutedEventArgs e)
        {
            _loopMode = (_loopMode + 1) % 2;
            LoopIcon.Kind = _loopMode == 0 ? PackIconKind.Repeat : PackIconKind.RepeatOnce;
            string mode = _loopMode == 0 ? "列表循环" : "单曲循环";
            LoopBt.ToolTip = mode;
            AutomationProperties.SetName(LoopBt, mode);
        }

        /// <summary>列表选择 → 播放</summary>
        private void BgmListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int idx = BgmListBox.SelectedIndex;
            if (idx < 0) return;
            if (idx == _currentSongIndex && MediaPlayer.Source != null) return;

            PlaySong(idx);
        }

        /// <summary>播放指定索引的歌曲</summary>
        private void PlaySong(int index)
        {
            if (index < 0 || index >= _songList.Count) return;

            _currentSongIndex = index;
            var song = _songList[index];

            MediaPlayer.Stop();
            MediaPlayer.Source = new Uri(song.FilePath);

            LoadSongInfo(song);

            // 同步列表选中（事件里已做去重判断，不会递归）
            if (BgmListBox.SelectedIndex != index)
                BgmListBox.SelectedIndex = index;

            MediaPlayer.Play();
            _isPlaying = true;
            _bgmTimer.Start();
            UpdatePlayButton();

            // 重置进度条，等 MediaOpened 拿到真实时长
            _isUpdatingProgress = true;
            BgmProgress.Value = 0;
            BgmProgress.IsEnabled = false;
            CurrentTimeText.Text = "00:00";
            TotalTimeText.Text = "00:00";
            _isUpdatingProgress = false;
        }

        /// <summary>加载歌曲信息到界面</summary>
        private void LoadSongInfo(SongItem song)
        {
            BgmTitle.Text = song.Title;
            BgmArtist.Text = "本地音乐";

            if (!string.IsNullOrEmpty(song.CoverPath) && File.Exists(song.CoverPath))
            {
                BgmCover.Source = new BitmapImage(new Uri(song.CoverPath));
                CoverPlaceholder.Visibility = Visibility.Collapsed;
            }
            else
            {
                BgmCover.Source = null;
                CoverPlaceholder.Visibility = Visibility.Visible;
            }
        }

        /// <summary>媒体打开：拿到总时长</summary>
        private void MediaPlayer_MediaOpened(object sender, RoutedEventArgs e)
        {
            if (!MediaPlayer.NaturalDuration.HasTimeSpan) return;

            var total = MediaPlayer.NaturalDuration.TimeSpan;

            _isUpdatingProgress = true;
            BgmProgress.Maximum = total.TotalSeconds;
            BgmProgress.Value = 0;
            _isUpdatingProgress = false;

            BgmProgress.IsEnabled = true;
            TotalTimeText.Text = FormatTime(total);
        }

        /// <summary>一首播完</summary>
        private void MediaPlayer_MediaEnded(object sender, RoutedEventArgs e)
        {
            if (_loopMode == 1)
            {
                // 单曲循环
                MediaPlayer.Position = TimeSpan.Zero;
                MediaPlayer.Play();
                return;
            }

            NextBt_Click(sender, new RoutedEventArgs());
        }

        /// <summary>进度条拖动/跳转</summary>
        private void BgmProgress_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUpdatingProgress) return;
            if (MediaPlayer == null) return;
            if (MediaPlayer.Source == null) return;
            if (!MediaPlayer.NaturalDuration.HasTimeSpan) return;

            var target = TimeSpan.FromSeconds(e.NewValue);
            if (target < TimeSpan.Zero) target = TimeSpan.Zero;
            if (target > MediaPlayer.NaturalDuration.TimeSpan)
                target = MediaPlayer.NaturalDuration.TimeSpan;

            MediaPlayer.Position = target;
            CurrentTimeText.Text = FormatTime(target);
        }

        /// <summary>定时刷新播放进度</summary>
        private void BgmTimer_Tick(object? sender, EventArgs e)
        {
            if (MediaPlayer == null || MediaPlayer.Source == null) return;
            if (!MediaPlayer.NaturalDuration.HasTimeSpan) return;
            if (BgmProgress.IsMouseCaptureWithin) return;   // 用户正在拖动时不覆盖

            _isUpdatingProgress = true;
            BgmProgress.Value = MediaPlayer.Position.TotalSeconds;
            CurrentTimeText.Text = FormatTime(MediaPlayer.Position);
            _isUpdatingProgress = false;
        }

        /// <summary>音量</summary>
        private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (MediaPlayer != null)
                MediaPlayer.Volume = e.NewValue;
        }

        /// <summary>更新播放按钮图标</summary>
        private void UpdatePlayButton()
        {
            PlayIcon.Kind = _isPlaying ? PackIconKind.Pause : PackIconKind.Play;
            string action = _isPlaying ? "暂停音乐" : "播放音乐";
            PlayBt.ToolTip = action;
            AutomationProperties.SetName(PlayBt, action);
        }

        /// <summary>时间格式化</summary>
        private static string FormatTime(TimeSpan ts)
        {
            return ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"mm\:ss");
        }

        #endregion
    }
}
