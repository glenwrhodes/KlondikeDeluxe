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
        Table.State = game;
    }

    /// <summary>Ctrl+Z takes back the last move, the same as the UNDO button.</summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Table.Undo();
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }
}
