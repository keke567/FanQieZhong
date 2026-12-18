using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace FanQieZhong.Companion;

public partial class CodeOverlay : Window
{
    private readonly DispatcherTimer _idle = new() { Interval = TimeSpan.FromSeconds(1.6) };
    public event Action? Keystroke;

    private readonly bool _onRight;
    private readonly bool _compact;

    public CodeOverlay(bool compact = false, bool onRight = false)
    {
        InitializeComponent();
        _onRight = onRight;
        _compact = compact;
        if (compact)
        {
            Board.Visibility = Visibility.Collapsed;
            StatusBar.Margin = new Thickness(0);
            Layout.Width = 310;
            Layout.Height = 157;
            Canvas.SetLeft(Character, (Layout.Width - 476) / 2);
            Width = 280;
            Height = 142;
        }
        PlaceInWorkArea();
        _idle.Tick += (_, _) => PlayIdle();
        PlayIdle();
        SystemParameters.StaticPropertyChanged += WorkAreaChanged;
    }

    private void WorkAreaChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.WorkArea)) PlaceInWorkArea();
    }

    private void PlaceInWorkArea()
    {
        var area = SystemParameters.WorkArea;
        Left = _onRight ? area.Right - Width - 14 : area.Left + 14;
        Top = area.Bottom - Height - 12;
    }

    public void UpdateTime(string remaining) => RemainingText.Text = remaining;

    public void UpdateCount(long count) => CountText.Text = $"今日敲击  {count:N0} 次";

    private void PlayIdle()
    {
        _idle.Stop();
        EchoLabel.Text = string.Empty;
        Player.BeginAnimation(Image.SourceProperty, PetClips.Idle);
        AlignPlayer(Board.Width / 2);
    }

    private void PressKey(int position)
    {
        if (!_idle.IsEnabled) Player.BeginAnimation(Image.SourceProperty, PetClips.Tap);
        _idle.Stop();
        _idle.Start();
        Keystroke?.Invoke();
        if (_compact) return;

        var (x, label) = Board.LightUp(position);
        // 原素材双手在图像中心左侧，让同一个键帽落在双手下方。
        AlignPlayer(x + 18);
        EchoLabel.Text = label;
        EchoCap.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(410))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
            FillBehavior = FillBehavior.Stop
        });
    }

    private void AlignPlayer(double keyCenter)
    {
        double offset = Math.Clamp(keyCenter - Board.Width / 2, -180, 180);
        PlayerOffset.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(offset, TimeSpan.FromMilliseconds(105))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        StopInput();
        _idle.Stop();
        SystemParameters.StaticPropertyChanged -= WorkAreaChanged;
        Player.BeginAnimation(Image.SourceProperty, null);
        base.OnClosing(e);
    }
}
