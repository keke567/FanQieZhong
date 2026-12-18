using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace FanQieZhong.Companion;

/// <summary>播放 dsh-pet 的两段原始透明 GIF，来源及授权见 NOTICE.md。</summary>
internal static class PetClips
{
    public static readonly ObjectAnimationUsingKeyFrames Idle = Load("daiji-huxi-xiuxian.gif");
    public static readonly ObjectAnimationUsingKeyFrames Tap = Load("yuandi-qiaoji-zhuomian-hudong.gif", 1.25);

    private static ObjectAnimationUsingKeyFrames Load(string name, double startSeconds = 0)
    {
        var uri = new Uri($"/FanQieZhong;component/Companion/{name}", UriKind.Relative);
        using Stream stream = Application.GetResourceStream(uri).Stream;
        var decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var animation = new ObjectAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
        var time = TimeSpan.Zero;

        // 这两份 GIF 每帧都清空前一帧，每个局部图像都有独立的偏移和延时。
        foreach (var frame in decoder.Frames)
        {
            var metadata = (BitmapMetadata)frame.Metadata;
            int x = Convert.ToInt32(metadata.GetQuery("/imgdesc/Left"));
            int y = Convert.ToInt32(metadata.GetQuery("/imgdesc/Top"));
            int delay = Convert.ToInt32(metadata.GetQuery("/grctlext/Delay"));
            var drawing = new DrawingGroup();
            using (var context = drawing.Open())
            {
                context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 220, 124));
                context.DrawImage(frame, new Rect(x, y, frame.PixelWidth, frame.PixelHeight));
            }
            var source = new DrawingImage(drawing);
            source.Freeze();
            animation.KeyFrames.Add(new DiscreteObjectKeyFrame(source, time));
            time += TimeSpan.FromMilliseconds(Math.Max(1, delay) * 10);
        }

        animation.BeginTime = TimeSpan.FromSeconds(-startSeconds);
        animation.Duration = time;
        animation.Freeze();
        return animation;
    }
}
