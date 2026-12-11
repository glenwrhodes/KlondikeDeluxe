using System.Windows;
using System.Windows.Input;
using Klondike.Core;

namespace KlondikeDeluxe;

public partial class MainWindow : Window
{
    public MainWindow(GameState game)
    {
        InitializeComponent();
        Title = $"Klondike Deluxe — Game #{game.Seed}";
        Table.FindHintsInBackground = true;
        Table.State = game;
        Table.NewGameDealt += next => Title = $"Klondike Deluxe — Game #{next.Seed}";
    }

    /// <summary>Ctrl+Z takes back the last move, the same as the UNDO button; H shows a hint, the same as HINT.</summary>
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
        base.OnPreviewKeyDown(e);
    }
}
