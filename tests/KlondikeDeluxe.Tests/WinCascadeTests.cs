using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class WinCascadeTests
{
    // A 1920x1080 table, with cards and foundations where the game puts them.
    private const double Width = 1920, Height = 1080, CardW = 162, CardH = 227, FoundationY = 49;
    private static double FoundationX(int f) => 286 + (3 + f) * CardW * 1.22;

    private static IReadOnlyList<(double X, double Y)> PathOf(int seed, int index) =>
        WinCascade.Path(seed, index, FoundationX(index % 4), FoundationY, Width, Height, CardW, CardH);

    [Fact]
    public void KingsLeaveFirst_ThenEachRankDown_OneFoundationAtATime()
    {
        var launches = WinCascade.Launches(Positions.Won);

        Assert.Equal(Deck.Size, launches.Select(l => l.Card).Distinct().Count());
        Assert.All(launches.Take(4), l => Assert.Equal(Rank.King, l.Card.Rank));
        Assert.All(launches.TakeLast(4), l => Assert.Equal(Rank.Ace, l.Card.Rank));
        Assert.Equal([0, 1, 2, 3, 0], launches.Take(5).Select(l => l.Foundation));
        Assert.Equal(51 * WinCascade.LaunchGap, launches[^1].At, 9);
    }

    [Fact]
    public void ThePathIsTheSameEveryRun_AndDiffersBetweenGames()
    {
        Assert.Equal(PathOf(7, 12), PathOf(7, 12));
        Assert.NotEqual(PathOf(7, 12), PathOf(8, 12));
    }

    [Theory]
    [InlineData(1), InlineData(2), InlineData(30)]
    public void EveryCardStaysOnTheTable_BouncesAlongTheBottom_AndRunsOffASide(int seed)
    {
        for (int i = 0; i < Deck.Size; i++)
        {
            var path = PathOf(seed, i);

            Assert.All(path, p => Assert.InRange(p.Y, 0, Height - CardH));
            Assert.Contains(path, p => p.Y == Height - CardH);   // it reaches the bottom and bounces
            var (x, _) = path[^1];
            Assert.True(x + CardW <= 0 || x >= Width, $"card {i} of game {seed} stops at x = {x:F0}, still on the table");
            Assert.True(path.Count * WinCascade.StepSeconds < 8, $"card {i} of game {seed} takes {path.Count * WinCascade.StepSeconds:F1} s");
        }
    }
}
