using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KlondikeDeluxe;

/// <summary>--check and --frames. Both run offscreen and never create a Window.</summary>
public static class HeadlessModes
{
    public static int RunCheck()
    {
        try
        {
            var frame = OffscreenRenderer.Render(new TableView());

            // The middle of the table must be felt green, which proves the view actually drew.
            var centre = ReadPixel(frame, frame.PixelWidth / 2, frame.PixelHeight / 2);
            if (!(centre.G > centre.R + 30 && centre.G > centre.B + 30))
                return Fail($"table centre is not felt green (got {centre})");

            if (Application.Current.Windows.Count != 0)
                return Fail("a window was created in check mode");

            ConsoleOutput.Line($"check ok: rendered {frame.PixelWidth}x{frame.PixelHeight} table offscreen, centre pixel {centre}");
            return 0;
        }
        catch (Exception ex)
        {
            return Fail(ex.ToString());
        }
    }

    public static int RunFrames(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var path = Path.GetFullPath(Path.Combine(directory, "frame_00001.png"));
            OffscreenRenderer.SavePng(OffscreenRenderer.Render(new TableView()), path);
            ConsoleOutput.Line($"frames: wrote 1 frame to {path}");
            return 0;
        }
        catch (Exception ex)
        {
            return Fail(ex.ToString());
        }
    }

    private static Color ReadPixel(BitmapSource bmp, int x, int y)
    {
        var px = new byte[4];
        bmp.CopyPixels(new Int32Rect(x, y, 1, 1), px, 4, 0);
        return Color.FromArgb(px[3], px[2], px[1], px[0]);
    }

    private static int Fail(string message)
    {
        ConsoleOutput.Error($"check failed: {message}");
        return 1;
    }
}
