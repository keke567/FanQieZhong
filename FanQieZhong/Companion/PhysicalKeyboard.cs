using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FanQieZhong.Companion;

/// <summary>标准 ANSI 键盘。扩展键以 0x100 区分 E0 前缀，小键盘独立显示。</summary>
public sealed class PhysicalKeyboard : Canvas
{
    private const int Pitch = 20;
    private readonly Dictionary<int, Border> _keys = new();
    private static readonly SolidColorBrush MainKey = new(Color.FromRgb(242, 248, 255));
    private static readonly SolidColorBrush Modifier = new(Color.FromRgb(180, 209, 247));
    private static readonly SolidColorBrush Ink = new(Color.FromRgb(31, 56, 99));
    private static readonly SolidColorBrush Hit = new(Color.FromRgb(255, 163, 81));

    public PhysicalKeyboard()
    {
        Width = 22.6 * Pitch;
        Height = 6.25 * Pitch;

        Key(0x01, "Esc", 0, 0);
        Row(0x3b, "F1 F2 F3 F4", 2, 0);
        Row(0x3f, "F5 F6 F7 F8", 6.5, 0);
        Row(0x43, "F9 F10", 11, 0);
        Row(0x57, "F11 F12", 13, 0);

        Key(0x29, "`", 0, 1.25);
        Row(0x02, "1 2 3 4 5 6 7 8 9 0 - =", 1, 1.25);
        Key(0x0e, "⌫", 13, 1.25, 2);
        Key(0x0f, "Tab", 0, 2.25, 1.5);
        Row(0x10, "Q W E R T Y U I O P [ ]", 1.5, 2.25);
        Key(0x2b, "\\", 13.5, 2.25, 1.5);
        Key(0x3a, "Caps", 0, 3.25, 1.75);
        Row(0x1e, "A S D F G H J K L ; '", 1.75, 3.25);
        Key(0x1c, "Enter", 12.75, 3.25, 2.25);
        Key(0x2a, "Shift", 0, 4.25, 2.25);
        Row(0x2c, "Z X C V B N M , . /", 2.25, 4.25);
        Key(0x36, "Shift", 12.25, 4.25, 2.75);
        Key(0x1d, "Ctrl", 0, 5.25, 1.25);
        Key(0x15b, "Win", 1.25, 5.25, 1.25);
        Key(0x38, "Alt", 2.5, 5.25, 1.25);
        Key(0x39, "Space", 3.75, 5.25, 6.25);
        Key(0x138, "Alt", 10, 5.25, 1.25);
        Key(0x15c, "Win", 11.25, 5.25, 1.25);
        Key(0x15d, "☰", 12.5, 5.25, 1.25);
        Key(0x11d, "Ctrl", 13.75, 5.25, 1.25);

        const double nav = 15.3;
        Key(0x137, "Prt", nav, 0);
        Key(0x46, "Scr", nav + 1, 0);
        Key(0x21d, "Pau", nav + 2, 0);
        Key(0x152, "Ins", nav, 1.25);
        Key(0x147, "Hm", nav + 1, 1.25);
        Key(0x149, "Pg↑", nav + 2, 1.25);
        Key(0x153, "Del", nav, 2.25);
        Key(0x14f, "End", nav + 1, 2.25);
        Key(0x151, "Pg↓", nav + 2, 2.25);
        Key(0x148, "↑", nav + 1, 4.25);
        Key(0x14b, "←", nav, 5.25);
        Key(0x150, "↓", nav + 1, 5.25);
        Key(0x14d, "→", nav + 2, 5.25);

        const double pad = 18.6;
        Key(0x45, "Num", pad, 1.25);
        Key(0x135, "/", pad + 1, 1.25);
        Key(0x37, "*", pad + 2, 1.25);
        Key(0x4a, "-", pad + 3, 1.25);
        Row(0x47, "7 8 9", pad, 2.25);
        Row(0x4b, "4 5 6", pad, 3.25);
        Row(0x4f, "1 2 3", pad, 4.25);
        Key(0x4e, "+", pad + 3, 2.25, 1, 2);
        Key(0x11c, "↵", pad + 3, 4.25, 1, 2);
        Key(0x52, "0", pad, 5.25, 2);
        Key(0x53, ".", pad + 2, 5.25);
    }

    private void Row(int code, string legends, double x, double y)
    {
        foreach (var legend in legends.Split(' '))
            Key(code++, legend, x++, y);
    }

    private void Key(int code, string label, double x, double y, double width = 1, double height = 1)
    {
        var cap = new Border
        {
            Width = width * Pitch - 2,
            Height = height * Pitch - 2,
            CornerRadius = new CornerRadius(4),
            Background = width > 1 || y == 0 || label.Length > 1 ? Modifier : MainKey,
            RenderTransform = new TranslateTransform(),
            Child = new TextBlock
            {
                Text = label,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = label.Length >= 3 && width <= 1.25 ? 8 : 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ink,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            }
        };
        SetLeft(cap, x * Pitch + 1);
        SetTop(cap, y * Pitch + 1);
        Children.Add(cap);
        _keys.Add(code, cap);
    }

    public (double Center, string Label) LightUp(int position)
    {
        if (!_keys.TryGetValue(position, out var key)) return (Width / 2, "•");
        var flash = new ObjectAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(185),
            FillBehavior = FillBehavior.Stop
        };
        flash.KeyFrames.Add(new DiscreteObjectKeyFrame(Hit, TimeSpan.Zero));
        key.BeginAnimation(Border.BackgroundProperty, flash);
        key.RenderTransform.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(2, 0, TimeSpan.FromMilliseconds(140)) { FillBehavior = FillBehavior.Stop });
        return (GetLeft(key) + key.Width / 2, ((TextBlock)key.Child).Text);
    }
}
