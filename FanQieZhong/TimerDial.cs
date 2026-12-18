using System.Windows;
using System.Windows.Media;

namespace FanQieZhong;

/// <summary>表盘按 360 × 360 绘制，由外层 Viewbox 和读数一起缩放。</summary>
public sealed class TimerDial : FrameworkElement
{
    public static readonly DependencyProperty StrokeProperty =
        DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(TimerDial),
            new FrameworkPropertyMetadata(Brushes.Tomato, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public static readonly DependencyProperty RemainingProperty =
        DependencyProperty.Register(nameof(Remaining), typeof(double), typeof(TimerDial),
            new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Remaining
    {
        get => (double)GetValue(RemainingProperty);
        set => SetValue(RemainingProperty, value);
    }

    private static readonly Point Center = new(180, 180);
    private const double Radius = 165;

    private static Point OnCircle(double turns, double radius)
    {
        double angle = turns * Math.Tau;
        return new Point(Center.X + radius * Math.Sin(angle), Center.Y - radius * Math.Cos(angle));
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.PushOpacity(.08);
        dc.DrawEllipse(Stroke, null, Center, 179, 179);
        dc.Pop();
        dc.DrawEllipse(Brushes.White, null, Center, Radius + 5, Radius + 5);

        var ring = new Pen(Stroke, 10) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.PushOpacity(.14);
        dc.DrawEllipse(null, ring, Center, Radius, Radius);
        dc.Pop();

        var major = new Pen(Stroke, 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var minor = new Pen(Stroke, 1.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.PushOpacity(.38);
        for (int i = 0; i < 60; i++)
        {
            bool hour = i % 5 == 0;
            dc.DrawLine(hour ? major : minor, OnCircle(i / 60d, hour ? 137 : 143), OnCircle(i / 60d, 147));
        }
        dc.Pop();

        // 剩余弧从指针顺时针延伸到十二点。整圆的两个端点重合，需单独绘制。
        double remaining = Math.Clamp(Remaining, 0, 1);
        Point hand = OnCircle(1 - remaining, Radius);
        if (remaining == 1)
        {
            dc.DrawEllipse(null, ring, Center, Radius, Radius);
        }
        else if (remaining > 0)
        {
            var arc = new StreamGeometry();
            using (var context = arc.Open())
            {
                context.BeginFigure(hand, false, false);
                context.ArcTo(OnCircle(0, Radius), new Size(Radius, Radius), 0,
                    remaining > .5, SweepDirection.Clockwise, true, false);
            }
            dc.DrawGeometry(null, ring, arc);
        }

        dc.DrawEllipse(Brushes.White, new Pen(Stroke, 4), hand, 8, 8);
    }
}
