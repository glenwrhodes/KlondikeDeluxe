using Klondike.Core;

namespace KlondikeDeluxe.Tests;

public class StatisticsTests
{
    [Fact]
    public void WinsAndLosses_CountGames_AndKeepTheWinRate()
    {
        var stats = Statistics.Empty.WithWin(200, 120).WithLoss().WithWin(300, 140).WithLoss();
        Assert.Equal(4, stats.GamesPlayed);
        Assert.Equal(2, stats.GamesWon);
        Assert.Equal(0.5, stats.WinRate);
        Assert.Equal(0, Statistics.Empty.WinRate);
    }

    [Fact]
    public void ALoss_EndsTheStreak_ButTheBestStreakStays()
    {
        var stats = Statistics.Empty.WithWin(100, 100).WithWin(100, 100).WithWin(100, 100);
        Assert.Equal((3, 3), (stats.CurrentStreak, stats.BestStreak));

        stats = stats.WithLoss().WithWin(100, 100);
        Assert.Equal((1, 3), (stats.CurrentStreak, stats.BestStreak));
    }

    [Fact]
    public void BestTimeAndFewestMoves_OnlyEverImprove_EachOnItsOwn()
    {
        Assert.Null(Statistics.Empty.BestTimeSeconds);
        Assert.Null(Statistics.Empty.WithLoss().FewestMoves);

        var stats = Statistics.Empty.WithWin(250, 130).WithWin(200, 150).WithWin(400, 110);
        Assert.Equal(200, stats.BestTimeSeconds);
        Assert.Equal(110, stats.FewestMoves);
    }

    [Fact]
    public void AFileStore_SavesAndReadsBack_AndAMissingFileIsNoGamesYet()
    {
        using var dir = new TempDir();
        var store = new FileStatsStore(Path.Combine(dir.Path, "sub", "stats.json"));   // the folder doesn't exist yet
        Assert.Equal(Statistics.Empty, store.Load());

        var stats = Statistics.Empty.WithWin(187.5, 121).WithLoss();
        store.Save(stats);
        Assert.Equal(stats, new FileStatsStore(store.Path).Load());
        Assert.False(File.Exists(store.Path + ".tmp"));
        Assert.DoesNotContain("winRate", File.ReadAllText(store.Path));
    }

    [Theory]
    [InlineData("not json at all {")]
    [InlineData("")]
    [InlineData("[1, 2, 3]")]
    [InlineData("""{ "gamesPlayed": 2, "gamesWon": 5 }""")]               // more wins than games
    [InlineData("""{ "gamesPlayed": -1 }""")]
    [InlineData("""{ "gamesPlayed": 3, "gamesWon": 1, "currentStreak": 1, "bestStreak": 1 }""")]   // a win but no best time
    public void ADamagedFile_ReadsAsNoGames_AndIsReplacedAtTheNextSave(string contents)
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "stats.json");
        File.WriteAllText(path, contents);
        var store = new FileStatsStore(path);
        Assert.Equal(Statistics.Empty, store.Load());

        store.Save(Statistics.Empty.WithLoss());
        Assert.Equal(1, store.Load().GamesPlayed);
    }

    [Fact]
    public void AMemoryStore_StartsFromWhatItIsGiven()
    {
        var start = Statistics.Empty.WithWin(90, 99);
        var store = new MemoryStatsStore(start);
        Assert.Equal(start, store.Load());
        store.Save(start.WithLoss());
        Assert.Equal(2, store.Load().GamesPlayed);
    }

    private sealed class TempDir : IDisposable
    {
        public string Path { get; } = Directory.CreateDirectory(
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "klondike-tests", Guid.NewGuid().ToString("N"))).FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
