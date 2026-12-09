namespace Klondike.Core;

/// <summary>How the program was asked to run.</summary>
public enum LaunchMode
{
    /// <summary>Normal interactive game window.</summary>
    Play,
    /// <summary>Start up, verify rendering offscreen, exit. Never opens a window.</summary>
    Check,
    /// <summary>Render frames offscreen and save them as PNG files. Never opens a window.</summary>
    Frames,
}

/// <summary>Parsed command line. Kept free of WPF so it can be unit-tested.</summary>
public sealed record LaunchOptions(LaunchMode Mode, string? FramesDirectory = null)
{
    public static LaunchOptions Parse(IReadOnlyList<string> args)
    {
        var mode = LaunchMode.Play;
        string? framesDir = null;

        for (int i = 0; i < args.Count; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--check":
                    mode = SetMode(mode, LaunchMode.Check);
                    break;
                case "--frames":
                    mode = SetMode(mode, LaunchMode.Frames);
                    if (i + 1 >= args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                        throw new ArgumentException("--frames needs a directory, e.g. --frames out/frames");
                    framesDir = args[++i];
                    break;
                default:
                    throw new ArgumentException($"Unknown argument: {args[i]}");
            }
        }

        return new LaunchOptions(mode, framesDir);
    }

    private static LaunchMode SetMode(LaunchMode current, LaunchMode requested) =>
        current == LaunchMode.Play
            ? requested
            : throw new ArgumentException("Use only one of --check and --frames.");
}
