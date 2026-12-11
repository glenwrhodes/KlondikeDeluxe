using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// Plays a game's win cascade (see <see cref="WinCascade"/>) on a table of a given size. Each
/// moving card leaves a copy of itself behind at every physics step; the copies are painted
/// into a bitmap of trails that only ever grows, so drawing a frame costs the same however
/// many copies there are. Copies are counted in whole steps since the cascade began, so the
/// trails come out the same however often (or seldom) frames are drawn.
/// </summary>
public sealed class CascadePlayer
{
    private sealed record Flight(Card Card, int Foundation, int LaunchStep, Point[] Path);

    private static readonly int LaunchSteps = (int)Math.Round(WinCascade.LaunchGap / WinCascade.StepSeconds);

    private readonly Flight[] _flights;
    private readonly Size _table, _card;
    private readonly Dictionary<Card, BitmapSource> _faces = new();
    private RenderTargetBitmap? _trails;
    private int _stampedThrough = -1;   // every copy up to this step is in the trails

    /// <summary>The cascade of <paramref name="won"/> on this layout, starting at <paramref name="startsAt"/> on the view's clock.</summary>
    public CascadePlayer(GameState won, TableLayout layout, double startsAt)
    {
        _table = layout.TableSize;
        _card = new Size(layout.CardWidth, layout.CardHeight);
        StartsAt = startsAt;
        _flights = WinCascade.Launches(won).Select((launch, i) =>
        {
            var from = layout.FoundationRect(launch.Foundation);
            var path = WinCascade.Path(won.Seed, i, from.X, from.Y, _table.Width, _table.Height, _card.Width, _card.Height);
            return new Flight(launch.Card, launch.Foundation, i * LaunchSteps, path.Select(p => new Point(p.X, p.Y)).ToArray());
        }).ToArray();
        int lastStep = _flights.Length == 0 ? 0 : _flights.Max(f => f.LaunchStep + f.Path.Length - 1);
        EndsAt = startsAt + lastStep * WinCascade.StepSeconds;
    }

    public double StartsAt { get; }

    /// <summary>When the last card has run off the table.</summary>
    public double EndsAt { get; }

    /// <summary>How long the cascade of <paramref name="won"/> runs on this layout.</summary>
    public static double Duration(GameState won, TableLayout layout)
    {
        var player = new CascadePlayer(won, layout, 0);
        return player.EndsAt;
    }

    private int StepAt(double now) => (int)Math.Floor((now - StartsAt) / WinCascade.StepSeconds + 1e-6);

    /// <summary>How many cards have left foundation <paramref name="foundation"/> by <paramref name="now"/>.</summary>
    public int LaunchedFrom(int foundation, double now)
    {
        int step = StepAt(now);
        return _flights.Count(f => f.Foundation == foundation && f.LaunchStep <= step);
    }

    /// <summary>Where the last card to leave was last seen whole on the table: nothing is drawn over it after that.</summary>
    public Rect LastCopyOnTable()
    {
        var last = _flights[^1];
        var p = last.Path.Last(q => q.X >= 0 && q.X + _card.Width <= _table.Width);
        return new Rect(p, _card);
    }

    /// <summary>
    /// Adds every copy due by <paramref name="now"/> to the trails and draws them. The trails
    /// are kept at <paramref name="pixelScale"/> pixels per unit, which is set on the first call.
    /// </summary>
    public void Draw(DrawingContext dc, double now, double pixelScale)
    {
        int step = Math.Min(StepAt(now), _flights.Length == 0 ? 0 : _flights.Max(f => f.LaunchStep + f.Path.Length - 1));
        if (step < 0) return;

        _trails ??= new RenderTargetBitmap((int)Math.Ceiling(_table.Width * pixelScale), (int)Math.Ceiling(_table.Height * pixelScale),
            96 * pixelScale, 96 * pixelScale, PixelFormats.Pbgra32);

        if (step > _stampedThrough)
        {
            // Oldest copies first, so newer ones lie on top whatever the frame rate.
            var visual = new DrawingVisual();
            using (var vdc = visual.RenderOpen())
                for (int s = _stampedThrough + 1; s <= step; s++)
                    foreach (var flight in _flights)
                    {
                        int k = s - flight.LaunchStep;
                        if (k >= 0 && k < flight.Path.Length)
                            vdc.DrawImage(Face(flight.Card, pixelScale), new Rect(flight.Path[k], _card));
                    }
            _trails.Render(visual);
            _stampedThrough = step;
        }
        dc.DrawImage(_trails, new Rect(_table));
    }

    /// <summary>A card's face as a bitmap at the card's size, painted once and reused for every copy.</summary>
    private BitmapSource Face(Card card, double pixelScale)
    {
        if (_faces.TryGetValue(card, out var face)) return face;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            CardPainter.DrawFace(dc, card, new Rect(_card));
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(_card.Width * pixelScale), (int)Math.Ceiling(_card.Height * pixelScale),
            96 * pixelScale, 96 * pixelScale, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return _faces[card] = bmp;
    }
}
