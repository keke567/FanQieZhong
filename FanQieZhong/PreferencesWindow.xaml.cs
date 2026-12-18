using FanQieZhong.Companion;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace FanQieZhong;

public partial class PreferencesWindow : Window
{
    private const string HelpText = "可用 Ctrl 或 Alt 组合键、F1–F24 或 Esc。点 × 可清除。";
    private readonly Dictionary<Button, Shortcut> _bindings = new();
    private Button? _recording;
    public AppSettings Draft { get; }

    public PreferencesWindow(AppSettings current)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        Draft = current with { };
        CompactToggle.IsChecked = Draft.CompactCompanion;
        ShowPosition();
        SetBindings(current.Shortcuts);
    }

    private void ShowPosition()
    {
        LeftPreset.Tag = RightPreset.Tag = MoveButton.Tag = null;
        var active = Draft.CompanionPosition != null ? MoveButton :
            Draft.CompanionOnRight ? RightPreset : LeftPreset;
        active.Tag = "Selected";
    }

    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        Draft.CompanionPosition = null;
        Draft.CompanionOnRight = sender == RightPreset;
        ShowPosition();
    }

    private void Move_Click(object sender, RoutedEventArgs e)
    {
        var preview = new CodeOverlay(CompactToggle.IsChecked == true, Draft.CompanionOnRight,
            Draft.CompanionPosition, positioning: true) { Owner = this };
        if (preview.ShowDialog() != true) return;
        Draft.CompanionPosition = preview.Position;
        ShowPosition();
    }

    private void SetBindings(ShortcutMap shortcuts)
    {
        _bindings[ToggleKey] = shortcuts.Toggle;
        _bindings[PauseKey] = shortcuts.Pause;
        _bindings[NewTaskKey] = shortcuts.NewTask;
        FinishRecording();
    }

    private void Restore_Click(object sender, RoutedEventArgs e) => SetBindings(new ShortcutMap());

    private void BeginRecording(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        if (_recording == button)
        {
            FinishRecording();
            return;
        }

        button.Focus();
        _recording = button;
        button.Content = "请按下快捷键…";
        button.Tag = "Recording";
        SetFeedback("再次点击当前键位可以取消录入。");
    }

    private void EndRecording(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender == _recording) FinishRecording();
    }

    private void FinishRecording()
    {
        _recording = null;
        foreach (var (button, shortcut) in _bindings)
        {
            button.Tag = null;
            button.Content = shortcut.ToString();
        }
        SetFeedback(HelpText);
    }

    private void SetFeedback(string message, bool error = false)
    {
        Feedback.Text = message;
        Feedback.Foreground = (Brush)FindResource(error ? "FocusInk" : "SecondaryInk");
    }

    private void ClearShortcut(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Button target }) return;
        _bindings[target] = default;
        FinishRecording();
    }

    private void RecordShortcut(object sender, KeyEventArgs e)
    {
        if (_recording == null) return;
        var shortcut = Shortcut.Read(e);
        if (shortcut.Button == Key.Tab) return;
        e.Handled = true;
        if (e.IsRepeat || shortcut.Button is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;

        if (!shortcut.IsAllowed())
        {
            SetFeedback("该键位不可用，请用 Ctrl 或 Alt 组合键、功能键或 Esc。", true);
            return;
        }

        foreach (var (button, existing) in _bindings)
        {
            if (button == _recording || existing != shortcut) continue;
            SetFeedback($"已用于「{AutomationProperties.GetName(button)}」，请换一个或先清除原绑定。", true);
            return;
        }

        _bindings[_recording] = shortcut;
        FinishRecording();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        Draft.CompactCompanion = CompactToggle.IsChecked == true;
        Draft.Shortcuts = new ShortcutMap
        {
            Toggle = _bindings[ToggleKey],
            Pause = _bindings[PauseKey],
            NewTask = _bindings[NewTaskKey]
        };
        if (!AppStorage.Save("settings.json", Draft))
        {
            SetFeedback("设置保存失败，请检查本地设置文件是否可写。", true);
            return;
        }
        DialogResult = true;
    }
}
