using System.Windows.Input;

namespace FanQieZhong;

public sealed record ShortcutMap
{
    public Shortcut Toggle { get; init; } = new(Key.Enter, ModifierKeys.Control);
    public Shortcut Pause { get; init; } = new(Key.Escape);
    public Shortcut NewTask { get; init; } = new(Key.N, ModifierKeys.Control);

    public ShortcutMap Normalize()
    {
        var seen = new HashSet<Shortcut>();
        Shortcut Keep(Shortcut key) => key.IsAllowed() && seen.Add(key) ? key : default;
        return new ShortcutMap { Toggle = Keep(Toggle), Pause = Keep(Pause), NewTask = Keep(NewTask) };
    }
}

public readonly record struct Shortcut(Key Button, ModifierKeys Modifiers = ModifierKeys.None)
{
    public static Shortcut Read(KeyEventArgs e) =>
        new(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers);

    public bool IsAllowed()
    {
        if ((Modifiers & ~(ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt)) != 0)
            return false;

        if (Button == Key.Escape) return Modifiers == ModifierKeys.None;
        if (Button is >= Key.F1 and <= Key.F24)
            return !(Button == Key.F4 && Modifiers.HasFlag(ModifierKeys.Alt));

        // 保留文字输入、编辑和窗口导航使用的按键。
        if ((Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) == 0) return false;
        if (Modifiers == ModifierKeys.Control && Button is Key.A or Key.C or Key.V or Key.X or Key.Y or Key.Z)
            return false;
        if (Modifiers.HasFlag(ModifierKeys.Alt) && Button == Key.Space) return false;
        return Button is >= Key.A and <= Key.Z or >= Key.D0 and <= Key.D9
            or >= Key.NumPad0 and <= Key.NumPad9 or Key.Enter or Key.Space
            or Key.OemComma or Key.OemPeriod or Key.OemMinus or Key.OemPlus;
    }

    public override string ToString()
    {
        if (Button == Key.None) return "未设置";
        var parts = new List<string>(4);
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(Button switch
        {
            Key.Enter => "Enter",
            Key.Escape => "Esc",
            Key.OemComma => ",",
            Key.OemPeriod => ".",
            Key.OemMinus => "-",
            Key.OemPlus => "=",
            >= Key.D0 and <= Key.D9 => ((int)Button - (int)Key.D0).ToString(),
            _ => Button.ToString()
        });
        return string.Join(" + ", parts);
    }
}
