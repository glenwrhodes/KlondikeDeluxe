using System.Diagnostics;

namespace KlondikeDeluxe;

/// <summary>
/// Where animation time comes from, in seconds. The window uses real time; frame
/// recording uses a manual clock stepped exactly 1/60 s per frame, so every saved
/// frame is the same no matter how long it takes to render.
/// </summary>
public interface IClock
{
    double Now { get; }
}

public sealed class SystemClock : IClock
{
    private readonly Stopwatch _watch = Stopwatch.StartNew();
    public double Now => _watch.Elapsed.TotalSeconds;
}

public sealed class ManualClock : IClock
{
    public double Now { get; set; }
}

public static class Easing
{
    public static double Clamp01(double t) => t < 0 ? 0 : t > 1 ? 1 : t;

    /// <summary>Fast start, gentle landing.</summary>
    public static double OutCubic(double t)
    {
        t = 1 - Clamp01(t);
        return 1 - t * t * t;
    }

    /// <summary>Gentle start and finish.</summary>
    public static double InOutSine(double t) => (1 - Math.Cos(Math.PI * Clamp01(t))) / 2;
}
