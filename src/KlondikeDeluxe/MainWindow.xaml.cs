using System.Windows;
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
}
