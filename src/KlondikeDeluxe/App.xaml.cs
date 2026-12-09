using System.Windows;
using Klondike.Core;

namespace KlondikeDeluxe;

/// <summary>
/// Entry point. Picks a mode from the command line. --check and --frames
/// run entirely offscreen and never create a Window.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        LaunchOptions options;
        try
        {
            options = LaunchOptions.Parse(e.Args);
        }
        catch (ArgumentException ex)
        {
            ConsoleOutput.Error(ex.Message);
            ExitWith(2);
            return;
        }

        if (options.Mode != LaunchMode.Play)
            PowerThrottling.DisableForThisProcess();

        switch (options.Mode)
        {
            case LaunchMode.Check:
                ExitWith(HeadlessModes.RunCheck(options.Seed ?? HeadlessModes.DefaultSeed));
                break;
            case LaunchMode.Frames:
                ExitWith(HeadlessModes.RunFrames(options.FramesDirectory!, options.Scale,
                    options.Seed ?? HeadlessModes.DefaultSeed, options.Script));
                break;
            default:
                // Playing without --seed gets a fresh random deal each time.
                int seed = options.Seed ?? Random.Shared.Next(1, 1_000_000);
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                MainWindow = new MainWindow(GameState.Deal(seed));
                MainWindow.Show();
                break;
        }
    }

    private void ExitWith(int code)
    {
        Environment.ExitCode = code;
        Shutdown(code);
    }
}
