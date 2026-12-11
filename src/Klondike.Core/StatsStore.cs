using System.Text.Json;

namespace Klondike.Core;

/// <summary>Where <see cref="Statistics"/> are kept between games.</summary>
public interface IStatsStore
{
    Statistics Load();
    void Save(Statistics stats);
}

/// <summary>Statistics kept in memory only: for recordings, checks and tests, which must never touch the player's own.</summary>
public sealed class MemoryStatsStore(Statistics? start = null) : IStatsStore
{
    private Statistics _stats = start ?? Statistics.Empty;

    public Statistics Load() => _stats;

    public void Save(Statistics stats) => _stats = stats;
}

/// <summary>
/// Statistics in a small JSON file. A missing, unreadable or damaged file reads as no games
/// played, and is replaced at the next save. Saving writes a new file and then swaps it in,
/// so a crash halfway through never leaves half a file. Failing to save never stops the game.
/// </summary>
public sealed class FileStatsStore(string path) : IStatsStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public string Path { get; } = path;

    /// <summary>The player's own file: %APPDATA%\KlondikeDeluxe\stats.json.</summary>
    public static string DefaultPath =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KlondikeDeluxe", "stats.json");

    public Statistics Load()
    {
        try
        {
            if (!File.Exists(Path)) return Statistics.Empty;
            var stats = JsonSerializer.Deserialize<Statistics>(File.ReadAllText(Path), Json);
            return stats is { IsConsistent: true } ? stats : Statistics.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return Statistics.Empty;
        }
    }

    public void Save(Statistics stats)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
            string temp = Path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(stats, Json));
            File.Move(temp, Path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The statistics are a nicety: a locked or read-only file must not end the game.
        }
    }
}
