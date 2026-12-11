using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Klondike.Core;

namespace KlondikeDeluxe;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _ticker = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private int _shownSecond = -1;

    public MainWindow(GameState game)
    {
        InitializeComponent();
        Title = $"Klondike Deluxe — Game #{game.Seed}";
        Table.FindHintsInBackground = true;
        // The only place the player's own statistics file is used: recordings and --check keep theirs in memory.
        Table.Stats = new FileStatsStore(FileStatsStore.DefaultPath);
        Table.State = game;
        Table.NewGameDealt += next => Title = $"Klondike Deluxe — Game #{next.Seed}";

        // The game clock in the status panel: redraw when the second it shows changes.
        _ticker.Tick += (_, _) =>
        {
            int second = (int)Table.ElapsedSeconds;
            if (Table.ClockRunning && second != _shownSecond)
                Table.InvalidateVisual();
            _shownSecond = second;
        };
        Loaded += (_, _) => _ticker.Start();
        Closed += (_, _) => _ticker.Stop();
        Closing += (_, _) => Table.AbandonGame();   // leaving a game under way counts as a loss
    }

    /// <summary>
    /// Ctrl+Z takes back the last move, the same as the UNDO button; H shows a hint, the same
    /// as HINT; F2 deals a new game, the same as NEW.
    /// </summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Table.Undo();
            e.Handled = true;
        }
        else if (e.Key == Key.H && Keyboard.Modifiers == ModifierKeys.None)
        {
            Table.ShowHint();
            e.Handled = true;
        }
        else if (e.Key == Key.F2 && Keyboard.Modifiers == ModifierKeys.None)
        {
            Table.NewGame();
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }
}
