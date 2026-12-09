using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>--check and --frames. Both run offscreen and never create a Window.</summary>
public static class HeadlessModes
{
    /// <summary>Deal used by --check and --frames when no --seed is given, so their output is repeatable.</summary>
    public const int DefaultSeed = 1;

    public static int RunCheck(int seed)
    {
        try
        {
            var game = GameState.Deal(seed);
            if (game.AllCards().Distinct().Count() != Deck.Size)
                return Fail("the deal does not hold 52 different cards");

            var frame = OffscreenRenderer.Render(new TableView { State = game });
            var size = new Size(frame.PixelWidth, frame.PixelHeight);
            var layout = new TableLayout(size);

            // Felt in the left margin must be green: proves the felt drew.
            var felt = ReadPixel(frame, new Point(12, size.Height / 2));
            if (!(felt.G > felt.R + 30 && felt.G > felt.B + 30))
                return Fail($"table felt is not green (got {felt})");

            // Stock: a navy card back.
            var stock = ReadPixel(frame, CardPainter.DesignToTarget(layout.StockRect, new Point(40, 175)));
            if (!IsNavy(stock))
                return Fail($"stock is not a card back (got {stock})");

            // Waste and foundations are empty: their centres show darkened felt, not a card.
            foreach (var (name, rect) in new[] { ("waste", layout.WasteRect), ("foundation 1", layout.FoundationRect(0)) })
            {
                var empty = ReadPixel(frame, CardPainter.DesignToTarget(rect, new Point(40, 175)));
                if (!(empty.G > empty.R + 20 && empty.G > empty.B + 20))
                    return Fail($"{name} slot is not an empty outline on felt (got {empty})");
            }

            // Column 7: bottom card face down (navy strip at its top), top card face up (ivory).
            var column = game.Tableau[^1];
            var rects = layout.TableauCardRects(GameState.TableauColumns - 1, column);
            var hidden = ReadPixel(frame, CardPainter.DesignToTarget(rects[0], new Point(125, 12)));
            if (!IsNavy(hidden))
                return Fail($"face-down card in column 7 is not a card back (got {hidden})");
            var top = ReadPixel(frame, CardPainter.DesignToTarget(rects[^1], new Point(5, 175)));
            if (!(top.R > 200 && top.G > 200 && top.B > 180))
                return Fail($"top card of column 7 is not face up (got {top})");

            if (Application.Current.Windows.Count != 0)
                return Fail("a window was created in check mode");

            ConsoleOutput.Line($"check ok: dealt game #{seed} and rendered {frame.PixelWidth}x{frame.PixelHeight} offscreen; " +
                $"felt {felt}, stock {stock}, face-down {hidden}, face-up {top}");
            return 0;
        }
        catch (Exception ex)
        {
            return Fail(ex.ToString());
        }
    }

    public static int RunFrames(string directory, int scale, int seed)
    {
        try
        {
            var game = GameState.Deal(seed);
            Directory.CreateDirectory(directory);
            var path = Path.GetFullPath(Path.Combine(directory, "frame_00001.png"));
            var frame = OffscreenRenderer.Render(new TableView { State = game }, scale: scale);
            OffscreenRenderer.SavePng(frame, path);

            var faceUp = string.Join(" ", game.Tableau.Select(c => c[^1].Card));
            ConsoleOutput.Line($"frames: game #{seed} (face up: {faceUp}), wrote 1 frame ({frame.PixelWidth}x{frame.PixelHeight}) to {path}");
            return 0;
        }
        catch (Exception ex)
        {
            return Fail(ex.ToString());
        }
    }

    private static bool IsNavy(Color c) => c.B > c.R + 15 && c.B > c.G && c.B < 140;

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
