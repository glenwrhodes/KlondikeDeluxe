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

            // Felt in the left margin must be green: proves the felt drew.
            var felt = ReadPixel(frame, new Point(12, size.Height / 2));
            if (!(felt.G > felt.R + 30 && felt.G > felt.B + 30))
                return Fail($"table felt is not green (got {felt})");

            // Ace of spades (row 0, column 0): ivory face, dark pip.
            var ace = DeckSheet.CardRect(size, 0, 0);
            var ivory = ReadPixel(frame, CardPainter.DesignToTarget(ace, new Point(5, 175)));
            if (!(ivory.R > 200 && ivory.G > 200 && ivory.B > 180))
                return Fail($"card face is not ivory (got {ivory})");
            var spade = ReadPixel(frame, CardPainter.DesignToTarget(ace, new Point(125, 182)));
            if (!(spade.R < 60 && spade.G < 60 && spade.B < 60))
                return Fail($"ace of spades pip is not dark (got {spade})");

            // Five of hearts (row 1, column 4): centre pip crimson.
            var five = DeckSheet.CardRect(size, 1, 4);
            var heart = ReadPixel(frame, CardPainter.DesignToTarget(five, CardPainter.PipCentre(0, 0.5)));
            if (!(heart.R > 120 && heart.G < 70 && heart.B < 80))
                return Fail($"five of hearts centre pip is not crimson (got {heart})");

            // Card back: navy field.
            var back = DeckSheet.BackRect(size);
            var navy = ReadPixel(frame, CardPainter.DesignToTarget(back, new Point(40, 175)));
            if (!(navy.B > navy.R + 15 && navy.B < 140))
                return Fail($"card back is not navy (got {navy})");

            if (Application.Current.Windows.Count != 0)
                return Fail("a window was created in check mode");

            ConsoleOutput.Line($"check ok: rendered {frame.PixelWidth}x{frame.PixelHeight} deck offscreen; " +
                $"felt {felt}, card {ivory}, spade {spade}, heart {heart}, back {navy}");
            return 0;
        }
        catch (Exception ex)
        {
            return Fail(ex.ToString());
        }
    }

    public static int RunFrames(string directory, int scale)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var path = Path.GetFullPath(Path.Combine(directory, "frame_00001.png"));
            var frame = OffscreenRenderer.Render(new TableView(), scale: scale);
            OffscreenRenderer.SavePng(frame, path);
            ConsoleOutput.Line($"frames: wrote 1 frame ({frame.PixelWidth}x{frame.PixelHeight}) to {path}");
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
