using System.Windows;
using Klondike.Core;

namespace KlondikeDeluxe;

public enum PointerAction { Down, Move, Up }

/// <summary>One scripted pointer event at a time in seconds from the start of the recording.</summary>
public readonly record struct PointerEvent(double Time, PointerAction Action, Point Position);

/// <summary>A scripted performance: pointer events, and how long to keep recording.</summary>
public sealed record FrameScript(string Name, double Duration, IReadOnlyList<PointerEvent> Events)
{
    public int FrameCount => (int)Math.Ceiling(Duration * FrameScripts.FramesPerSecond) + 1;
}

/// <summary>
/// The named scripts that --frames --script can play. Each is built for the actual
/// deal and table size, so it aims at real cards.
/// </summary>
public static class FrameScripts
{
    public const int FramesPerSecond = 60;

    private static readonly Dictionary<string, Func<GameState, TableLayout, FrameScript>> Builders =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["drag"] = Drag,
        };

    public static IEnumerable<string> Names => Builders.Keys;

    public static bool Exists(string name) => Builders.ContainsKey(name);

    public static FrameScript Build(string name, GameState state, TableLayout layout) => Builders[name](state, layout);

    /// <summary>
    /// Pick up the top card of the middle column, carry it in a loop around the table,
    /// let go over empty felt and watch it slide home.
    /// </summary>
    private static FrameScript Drag(GameState state, TableLayout layout)
    {
        const int column = 3;
        const double pressAt = 0.5, carrySeconds = 3.2, settleSeconds = 0.8;

        var top = layout.TableauCardRects(column, state.Tableau[column])[^1];
        var grab = new Point(top.X + top.Width * 0.5, top.Y + top.Height * 0.4);
        var size = layout.TableSize;
        Point At(double fx, double fy) => new(size.Width * fx, size.Height * fy);

        // Up towards the foundations, across the top to the stock side,
        // down through the empty felt and out to the right.
        Point[] path = [grab, At(0.64, 0.38), At(0.66, 0.2), At(0.42, 0.16), At(0.2, 0.36), At(0.24, 0.76), At(0.52, 0.86), At(0.8, 0.7)];

        var events = new List<PointerEvent> { new(pressAt, PointerAction.Down, grab) };
        int steps = (int)Math.Round(carrySeconds * FramesPerSecond);
        for (int i = 1; i <= steps; i++)
        {
            double u = SmoothStep((double)i / steps);
            events.Add(new(pressAt + (double)i / FramesPerSecond, PointerAction.Move, AlongPath(path, u)));
        }
        double releaseAt = pressAt + (double)steps / FramesPerSecond;
        events.Add(new(releaseAt, PointerAction.Up, path[^1]));

        return new FrameScript("drag", releaseAt + DragController.ReturnSeconds + settleSeconds, events);
    }

    private static double SmoothStep(double t) => t * t * (3 - 2 * t);

    /// <summary>Point at <paramref name="u"/> (0..1) along a smooth Catmull-Rom curve through all the points.</summary>
    private static Point AlongPath(IReadOnlyList<Point> pts, double u)
    {
        int segments = pts.Count - 1;
        double s = Math.Clamp(u, 0, 1) * segments;
        int i = Math.Min((int)s, segments - 1);
        double t = s - i;

        Point p0 = pts[Math.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Math.Min(i + 2, segments)];
        double t2 = t * t, t3 = t2 * t;
        double Blend(double a, double b, double c, double d) =>
            0.5 * (2 * b + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (-a + 3 * b - 3 * c + d) * t3);
        return new Point(Blend(p0.X, p1.X, p2.X, p3.X), Blend(p0.Y, p1.Y, p2.Y, p3.Y));
    }
}
