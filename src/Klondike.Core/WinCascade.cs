namespace Klondike.Core;

/// <summary>
/// The celebration once a game is won: one by one the cards leap off the foundations, fall,
/// bounce along the bottom of the table and run off a side. Positions are worked out in fixed
/// steps from a seeded random generator, so a game's cascade is the same on every run, at any
/// frame rate, on screen or recorded.
/// </summary>
public static class WinCascade
{
    /// <summary>The physics step, and how often a moving card leaves a copy of itself behind.</summary>
    public const double StepSeconds = 1.0 / 60;

    /// <summary>Time between one card leaving its foundation and the next.</summary>
    public const double LaunchGap = 0.2;

    private const double Gravity = 2.8;     // table heights per second per second
    private const double Bounce = 0.72;     // share of its speed a card keeps when it hits the bottom
    private const double MaxSeconds = 12;   // no card is on the move longer than this

    /// <summary>A card leaving foundation <see cref="Foundation"/>, <see cref="At"/> seconds after the cascade starts.</summary>
    public readonly record struct Launch(Card Card, int Foundation, double At);

    /// <summary>
    /// The order the cards leave: the top card of each foundation in turn, left to right, so
    /// the four kings go first, then the queens, down to the aces.
    /// </summary>
    public static IReadOnlyList<Launch> Launches(GameState won)
    {
        var piles = won.Foundations.Select(f => f.ToList()).ToArray();
        var launches = new List<Launch>();
        while (piles.Any(p => p.Count > 0))
            for (int f = 0; f < piles.Length; f++)
                if (piles[f].Count > 0)
                {
                    launches.Add(new Launch(piles[f][^1], f, launches.Count * LaunchGap));
                    piles[f].RemoveAt(piles[f].Count - 1);
                }
        return launches;
    }

    /// <summary>
    /// Where the top-left corner of launch number <paramref name="index"/> is, every
    /// <see cref="StepSeconds"/> from the moment it leaves (<paramref name="startX"/>, <paramref name="startY"/>)
    /// until it is right off the table at one side. It sets off sideways, a little up or down,
    /// falls, and bounces off the bottom edge, losing height each time; it never leaves the
    /// top or bottom of the table.
    /// </summary>
    public static IReadOnlyList<(double X, double Y)> Path(int seed, int index, double startX, double startY,
        double tableWidth, double tableHeight, double cardWidth, double cardHeight)
    {
        var random = new SeededRandom(unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + (ulong)index * 0xD1B54A32D192ED03UL + 1));
        double Uniform() => random.Next(1_000_000) / 1_000_000.0;

        double direction = Uniform() < 0.5 ? -1 : 1;
        double vx = direction * tableWidth * (0.16 + 0.22 * Uniform());
        double vy = tableHeight * (-0.42 + 0.47 * Uniform());   // a hop up (never high enough to leave the top), or a drop
        double gravity = Gravity * tableHeight, floor = tableHeight - cardHeight;

        // Every card should bounce at least once: if the side it heads for is too near to reach
        // the bottom first (with some way to go after), it heads for the other side instead.
        double fall = (-vy + Math.Sqrt(vy * vy + 2 * gravity * (floor - startY))) / gravity;   // time to reach the bottom
        double room = vx < 0 ? startX + cardWidth : tableWidth - startX;
        if (room < Math.Abs(vx) * fall * 1.4)
            vx = -vx;

        double x = startX, y = startY;
        var path = new List<(double, double)> { (x, y) };
        int maxSteps = (int)(MaxSeconds / StepSeconds);
        while (x + cardWidth > 0 && x < tableWidth && path.Count < maxSteps)
        {
            vy += gravity * StepSeconds;
            x += vx * StepSeconds;
            y += vy * StepSeconds;
            if (y > floor)
            {
                y = floor;
                vy = -vy * Bounce;
            }
            else if (y < 0)
            {
                y = 0;
                vy = 0;
            }
            path.Add((x, y));
        }
        return path;
    }
}
