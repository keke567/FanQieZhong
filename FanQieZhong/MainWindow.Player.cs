using MaterialDesignThemes.Wpf;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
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

    public partial class MainWindow
    {
        private readonly List<SongItem> _songList = new List<SongItem>();
        private int _currentSongIndex = -1;
        private readonly DispatcherTimer _bgmTimer;   // 刷新播放进度
        private bool _isPlaying;                      // 是否正在播放
        private bool _isUpdatingProgress;             // 防止进度条回写死循环
        private int _loopMode;
        private bool _updatingPlaylist;

        private void LoadMusic()
        {
            var music = AppStorage.Load<MusicState>("music.json");
            VolumeSlider.Value = Math.Clamp(music.Volume, 0, 1);
            MediaPlayer.Volume = VolumeSlider.Value;
            _loopMode = music.RepeatOne ? 1 : 0;
            UpdateLoopButton();
            AddFiles(music.Files ?? new List<string>());

            _currentSongIndex = _songList.FindIndex(song =>
                string.Equals(song.FilePath, music.SelectedFile, StringComparison.OrdinalIgnoreCase));
            RefreshPlayList();
            UpdatePlayButton();
        }

        private void SaveMusic()
        {
            AppStorage.Save("music.json", new MusicState
            {
                Files = _songList.Select(song => song.FilePath).ToList(),
                SelectedFile = _currentSongIndex < 0 ? null : _songList[_currentSongIndex].FilePath,
                Volume = VolumeSlider.Value,
                RepeatOne = _loopMode == 1
            });
        }

        private void AddFiles(IEnumerable<string> files)
        {
            var existing = _songList.Select(song => song.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                if (string.IsNullOrWhiteSpace(file) || !Path.IsPathFullyQualified(file) || !existing.Add(file)) continue;
                _songList.Add(new SongItem { FilePath = file, Title = Path.GetFileNameWithoutExtension(file) });
            }
        }

        private void AddSongBt_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择音乐文件",
                Multiselect = true,
                Filter = "音频文件|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma|所有文件|*.*"
            };

            if (dialog.ShowDialog(this) != true) return;
            int before = _songList.Count;
            AddFiles(dialog.FileNames);
            int added = _songList.Count - before;
            if (added == 0)
            {
                ShowNotice("所选音乐已在列表中");
                return;
            }

            RefreshPlayList();
            SaveMusic();
            ShowNotice($"已添加 {added} 首音乐");
        }

        private void RemoveSong_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: SongItem song }) return;
            int index = _songList.IndexOf(song);
            if (index == -1) return;

            bool current = index == _currentSongIndex;
            bool resume = current && _isPlaying;
            if (current) ClearPlayback();
            _songList.RemoveAt(index);
            if (index < _currentSongIndex) _currentSongIndex--;
            _currentSongIndex = Math.Min(_currentSongIndex, _songList.Count - 1);

            RefreshPlayList();
            if (resume && _currentSongIndex >= 0) PlaySong(_currentSongIndex);
            SaveMusic();
        }

        private void RefreshPlayList()
        {
            // 恢复或重绑列表时，选中曲目和用户主动点播是两个操作。
            _updatingPlaylist = true;
            BgmListBox.ItemsSource = null;
            BgmListBox.ItemsSource = _songList;
            if (_songList.Count > 0)
            {
                if (_currentSongIndex < 0) _currentSongIndex = 0;
                BgmListBox.SelectedIndex = _currentSongIndex;
                LoadSongInfo(_songList[_currentSongIndex]);
            }
            else
            {
                BgmTitle.Text = "暂未播放";
                BgmArtist.Text = "本地音乐";
            }
            _updatingPlaylist = false;
            EmptyPlaylist.Visibility = _songList.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            SongCountText.Text = $"{_songList.Count} 首";
            PrevBt.IsEnabled = NextBt.IsEnabled = _songList.Count > 0;
        }

        private void ClearPlayback()
        {
            _bgmTimer.Stop();
            _isPlaying = false;
            MediaPlayer.Close();
            MediaPlayer.Source = null;
            ResetSeekBar();
            UpdatePlayButton();
        }

        private void ResetSeekBar()
        {
            _isUpdatingProgress = true;
            BgmProgress.IsEnabled = false;
            BgmProgress.Value = 0;
            CurrentTimeText.Text = TotalTimeText.Text = "00:00";
            _isUpdatingProgress = false;
        }

        private void MediaPlayer_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            if (MediaPlayer.Source == null) return;
            ClearPlayback();
            BgmArtist.Text = "无法播放，请检查音频格式";
            ShowNotice("这首音乐无法播放，请选择其他曲目");
        }

        /// <summary>播放/暂停</summary>
        private void PlayBt_Click(object sender, RoutedEventArgs e)
        {
            if (_songList.Count == 0)
            {
                AddSongBt_Click(sender, e);
                return;
            }

            if (MediaPlayer.Source == null)
            {
                PlaySong(_currentSongIndex);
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
            UpdateLoopButton();
            SaveMusic();
        }

        private void UpdateLoopButton()
        {
            LoopIcon.Kind = _loopMode == 0 ? PackIconKind.Repeat : PackIconKind.RepeatOnce;
            string mode = _loopMode == 0 ? "列表循环" : "单曲循环";
            LoopBt.ToolTip = mode;
            AutomationProperties.SetName(LoopBt, mode);
        }

        /// <summary>列表选择 → 播放</summary>
        private void BgmListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingPlaylist) return;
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
            _updatingPlaylist = true;
            BgmListBox.SelectedIndex = index;
            BgmListBox.ScrollIntoView(song);
            _updatingPlaylist = false;
            ClearPlayback();
            LoadSongInfo(song);

            if (!File.Exists(song.FilePath) || !Uri.TryCreate(song.FilePath, UriKind.Absolute, out var source))
            {
                BgmArtist.Text = "文件不存在或已移动";
                ShowNotice("找不到这首音乐，请重新添加文件");
                return;
            }

            MediaPlayer.Source = source;
            MediaPlayer.Play();
            _isPlaying = true;
            _bgmTimer.Start();
            UpdatePlayButton();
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
            if (!_isPlaying) return;
            if (_loopMode == 1 || _songList.Count == 1)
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
    }
}
