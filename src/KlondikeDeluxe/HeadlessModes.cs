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
            var size = new Size(frame.PixelWidth, frame.PixelHeight);

            // Felt at the left edge of the table must be green: proves the felt drew.
            var felt = ReadPixel(frame, new Point(size.Width * 0.08, size.Height / 2));
            if (!(felt.G > felt.R + 30 && felt.G > felt.B + 30))
                return Fail($"table felt is not green (got {felt})");

            // Just inside the card's left edge must be ivory, and the heart of the spade dark.
            var card = TableView.ShowcaseCardRect(size);
            var ivory = ReadPixel(frame, CardPainter.DesignToTarget(card, new Point(5, 175)));
            if (!(ivory.R > 200 && ivory.G > 200 && ivory.B > 180))
                return Fail($"card face is not ivory (got {ivory})");
            var spade = ReadPixel(frame, CardPainter.DesignToTarget(card, new Point(125, 182)));
            if (!(spade.R < 60 && spade.G < 60 && spade.B < 60))
                return Fail($"ace of spades pip is not dark (got {spade})");

            if (Application.Current.Windows.Count != 0)
                return Fail("a window was created in check mode");

            ConsoleOutput.Line($"check ok: rendered {frame.PixelWidth}x{frame.PixelHeight} table offscreen; felt {felt}, card {ivory}, pip {spade}");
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

    private static Color ReadPixel(BitmapSource bmp, Point p)
    {
        int x = (int)p.X, y = (int)p.Y;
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
