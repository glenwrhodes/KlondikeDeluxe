using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KlondikeDeluxe;

/// <summary>Renders an element to a bitmap without any window or screen capture.</summary>
public static class OffscreenRenderer
{
    public const int FrameWidth = 1920;
    public const int FrameHeight = 1080;

    /// <summary>
    /// Lays the element out at <paramref name="width"/> x <paramref name="height"/> and renders it
    /// at <paramref name="scale"/> times that many pixels, so the picture is identical, just sharper.
    /// </summary>
    /// <remarks>
    /// Measure and Arrange lay out (and, if it was invalidated, redraw) just this element.
    /// UpdateLayout is deliberately not called: it would lay out every element in the
    /// application still waiting for it, including table views that earlier checks have
    /// finished with, redrawing each of them offscreen (one ending in a win cascade took 20 s).
    /// </remarks>
    public static RenderTargetBitmap Render(FrameworkElement element, int width = FrameWidth, int height = FrameHeight, int scale = 1)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));

        var bmp = new RenderTargetBitmap(width * scale, height * scale, 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);
        bmp.Render(element);
        bmp.Freeze();
        return bmp;
    }

    public static void SavePng(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }
}
