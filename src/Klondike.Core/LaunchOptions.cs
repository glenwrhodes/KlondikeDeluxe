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

/// <summary>
/// Parsed command line. Kept free of WPF so it can be unit-tested.
/// <see cref="Scale"/> multiplies the 1920x1080 frame resolution (2 = 3840x2160).
/// <see cref="Seed"/> picks the deal; null means "choose one" (random when playing).
/// <see cref="Script"/> names a scripted performance to record frame by frame; null records one still frame.
/// </summary>
public sealed record LaunchOptions(LaunchMode Mode, string? FramesDirectory = null, int Scale = 1, int? Seed = null, string? Script = null)
{
    public const int MaxScale = 4;

    public static LaunchOptions Parse(IReadOnlyList<string> args)
    {
        var mode = LaunchMode.Play;
        string? framesDir = null;
        int scale = 1;
        int? seed = null;
        string? script = null;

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
                case "--scale":
                    if (i + 1 >= args.Count || !int.TryParse(args[i + 1], out scale) || scale < 1 || scale > MaxScale)
                        throw new ArgumentException($"--scale needs a whole number from 1 to {MaxScale}");
                    i++;
                    break;
                case "--seed":
                    if (i + 1 >= args.Count || !int.TryParse(args[i + 1], out int s) || s < 0)
                        throw new ArgumentException("--seed needs a whole number, 0 or more");
                    seed = s;
                    i++;
                    break;
                case "--script":
                    if (i + 1 >= args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                        throw new ArgumentException("--script needs a script name, e.g. --script drag");
                    script = args[++i];
                    break;
                default:
                    throw new ArgumentException($"Unknown argument: {args[i]}");
            }
        }

        if (scale != 1 && mode != LaunchMode.Frames)
            throw new ArgumentException("--scale only applies to --frames");
        if (script is not null && mode != LaunchMode.Frames)
            throw new ArgumentException("--script only applies to --frames");

        return new LaunchOptions(mode, framesDir, scale, seed, script);
    }

    private static LaunchMode SetMode(LaunchMode current, LaunchMode requested) =>
        current == LaunchMode.Play
            ? requested
            : throw new ArgumentException("Use only one of --check and --frames.");
}
