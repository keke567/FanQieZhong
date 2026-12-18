using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.IO;

namespace FanQieZhong
{
    public class SongItem
    {
        public string Title { get; set; }
        public string FilePath { get; set; }
        public string CoverPath { get; set; }
    }
    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer _timer;
        private int _totalSeconds = 25 * 60;
        private int _currentSeconds;
        private bool _isRunning;
        // ========== 新增 BGM 字段，放这里 ==========
        private readonly List<SongItem> _songList = new List<SongItem>();
        private int _currentSongIndex = -1;
        private readonly DispatcherTimer _bgmTimer;   // 刷新播放进度
        private bool _isPlaying;                      // 是否正在播放
        private bool _isUpdatingProgress;             // 防止进度条回写死循环
        private int _loopMode;
        // =========================================
        public MainWindow()
        {
            InitializeComponent();
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += Timer_Tick;
            _bgmTimer = new DispatcherTimer();
            _bgmTimer.Interval = TimeSpan.FromMilliseconds(500);
            _bgmTimer.Tick += BgmTimer_Tick;
            ResetTimer();

        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // 初始状态：面板显示
            LeftPanel.RenderTransform.SetValue(TranslateTransform.XProperty, 0.0);
            RightPanel.RenderTransform.SetValue(TranslateTransform.XProperty, 0.0);
            // ===== BGM 初始化 =====
            MediaPlayer.Volume = VolumeSlider.Value;
            RefreshPlayList();
            UpdatePlayButton();
            // ======================
        }

        private void ResetTimer()
        {
            _currentSeconds = _totalSeconds;
            _isRunning = false;
            DeterminateCircularProgress.Value = 0;
            LineProgress.Value = 0;
            UpdateTimeText();
            SetButtonText("开始专注");
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            _currentSeconds--;

            double progressValue = _totalSeconds - _currentSeconds;
            DeterminateCircularProgress.Value = progressValue;
            LineProgress.Value = progressValue;

            UpdateTimeText();

            if (_currentSeconds <= 0)
            {
                _timer.Stop();
                _isRunning = false;
                SetButtonText("重新开始");
                ShowPanels();
            }
        }

        private void UpdateTimeText()
        {
            int min = _currentSeconds / 60;
            int sec = _currentSeconds % 60;
            TimeText.Text = $"{min:D2}:{sec:D2}";
        }

        private void SetButtonText(string text)
        {
            StartBt.Content = text;
        }


        private void StartBt_Click(object sender, RoutedEventArgs e)
        {
            if (_currentSeconds <= 0)
            {
                ResetTimer();
            }

            if (_isRunning)
            {
                // 暂停
                _timer.Stop();
                _isRunning = false;
                SetButtonText("继续专注");
                ShowPanels();
            }
            else
            {
                // 开始 / 继续
                _timer.Start();
                _isRunning = true;
                SetButtonText("暂停");
                HidePanels();
            }
        }

        private void HidePanels()
        {
            var leftOut = FindResource("LeftPanelOut") as Storyboard;
            var rightOut = FindResource("RightPanelOut") as Storyboard;

            leftOut?.Begin();
            rightOut?.Begin();
        }

        private void ShowPanels()
        {
            var leftIn = FindResource("LeftPanelIn") as Storyboard;
            var rightIn = FindResource("RightPanelIn") as Storyboard;

            leftIn?.Begin();
            rightIn?.Begin();
        }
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
            if (_loopMode == 0)
            {
                LoopBt.Content = "🔁";
                LoopBt.ToolTip = "列表循环";
            }
            else
            {
                LoopBt.Content = "🔂";
                LoopBt.ToolTip = "单曲循环";
            }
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

            NextBt_Click(sender, null);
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
        private void BgmTimer_Tick(object sender, EventArgs e)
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
            PlayBt.Content = _isPlaying ? "⏸" : "▶";
        }

        /// <summary>时间格式化</summary>
        private static string FormatTime(TimeSpan ts)
        {
            return ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"mm\:ss");
        }
    }
}
