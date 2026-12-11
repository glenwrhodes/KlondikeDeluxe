# Klondike Deluxe

Klondike solitaire for Windows, with hand-drawn art-deco playing cards on green felt. Cards lift as you pick them up, slide into place, and turn over as they're uncovered. Take back as many moves as you like, ask for a hint, let auto-complete finish a game that's won, and watch the cards cascade off the table when you win. It keeps your statistics from game to game.

[![Build and release](https://github.com/glenwrhodes/KlondikeDeluxe/actions/workflows/build-and-release.yml/badge.svg)](https://github.com/glenwrhodes/KlondikeDeluxe/actions/workflows/build-and-release.yml)

**[Download the latest version (Windows, 64-bit)](https://github.com/glenwrhodes/KlondikeDeluxe/releases/latest/download/KlondikeDeluxe-win-x64.zip)** · [all releases](https://github.com/glenwrhodes/KlondikeDeluxe/releases)

## What it is

Classic Klondike, draw one:

- Seven tableau columns build down in alternating colours; only a king (or a run headed by a king) may fill an empty column.
- Four foundations build up by suit from the ace.
- The stock deals one card at a time onto the waste; when it runs out, the waste turns back over into the stock, as often as you like.
- Every deal comes from a numbered seed, so any game can be dealt again.

On top of that:

- **Unlimited undo.** Every move can be taken back, right back to the deal, and plays backwards as it goes.
- **Hints.** HINT lights up a move worth making in gold: one that leads to a win if it can find one quickly, otherwise a useful move. If nothing helps, it says **NO MOVES LEFT**.
- **Auto-complete.** Once every card in the columns is face up, AUTO glows; press it and the remaining cards fly up to the foundations one after another.
- **The win cascade.** When the last card goes up, the cards leap off the foundations one at a time, kings first, and bounce across the table leaving trails.
- **A status panel** in the top left shows the game number, the moves made and the time played.
- **Statistics:** games played and won, win rate, current and best winning streak, best time and fewest moves.

## Running it

1. Download `KlondikeDeluxe-win-x64.zip` from the [latest release](https://github.com/glenwrhodes/KlondikeDeluxe/releases/latest).
2. Unzip it anywhere and run `KlondikeDeluxe.exe`.

It needs 64-bit Windows 10 or 11 and nothing else: the .NET runtime is built into the exe, so there is nothing to install. On its first run the exe unpacks a few of WPF's native files into `%TEMP%\.net\KlondikeDeluxe` and reuses them after that.

The exe isn't code-signed yet, so Windows SmartScreen may say "Windows protected your PC". Choose **More info**, then **Run anyway**.

Each launch deals a new random game; its number shows in the status panel and the window title. To deal a particular game, start it with a seed: `KlondikeDeluxe.exe --seed 18`.

## Controls

Cards are played with the left mouse button:

| To | Do this |
| --- | --- |
| Turn over the next card from the stock | Click the stock (top left) |
| Turn the waste back over into the stock | Click the stock's empty spot once it runs out |
| Move a card or a run | Drag it. Press on any face-up card in a column to pick up that card and everything on top of it; the run moves together, and its bottom card is the one that has to fit |
| Play the waste card | Drag the top card of the waste onto a column or a foundation |
| Send a card up to a foundation | Double-click it, or drag it onto the foundation |
| Take a card back down from a foundation | Drag it onto a column where it fits |

A card dropped where it can't go slides back to where it came from. When a move uncovers a face-down card, it turns over by itself.

The buttons down the right of the table, and their keys:

| Button | Key | What it does |
| --- | --- | --- |
| **UNDO** | Ctrl+Z | Takes back the last move, as many times as you like. It works after a win too, until the cascade starts |
| **HINT** | H | Lights up a move worth making for a couple of seconds, or says **NO MOVES LEFT** |
| **AUTO** | | Finishes the game once every card in the columns is face up (it glows when it can) |
| **NEW** | F2 | Gives up this game and deals a new one |
| **STATS** | | Shows your statistics; click anywhere to close them |

When all 52 cards are on the foundations the cards cascade off the table, then a **YOU WIN** panel shows how the game went and your statistics with it, marking any record you've just set **NEW BEST**. Click anywhere, once the cascade has started, for a new game.

## The status panel and statistics

The status panel shows the game's number, the moves made and the time played. Every move counts one, and so does every move taken back. The clock starts with your first move and stops when you win.

Statistics are kept from game to game in a small file:

```
%APPDATA%\KlondikeDeluxe\stats.json
```

- A game counts once you've made a move in it. Winning it adds a win; giving it up (NEW, F2, or closing the game) adds a loss.
- Best time and fewest moves come from won games only. Undoing the winning move, before the cascade starts, takes the win back off.
- To start your statistics again, close the game and delete the file. A file that is missing or damaged reads as no games played, and is replaced the next time a game is recorded.
- `--check` and `--frames` (below) keep their statistics in memory and never read or write this file; `--check` fails if the file changes while it runs.

## Building from source

You need Windows and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (or a newer SDK plus the .NET 8 runtime).

```powershell
dotnet build KlondikeDeluxe.sln -c Release
dotnet test KlondikeDeluxe.sln -c Release
dotnet run --project src/KlondikeDeluxe -c Release
```

The solution has three projects:

| Project | What's in it |
| --- | --- |
| `src/Klondike.Core` | The game itself, with no user interface: cards, the seeded shuffle and deal, the rules for every move, the move history behind undo, the search for winning lines and hints, auto-complete, the cascade's physics, statistics and their file, command-line parsing |
| `src/KlondikeDeluxe` | The WPF app: card and table drawing, dragging and animation, the buttons and panels, and the `--check` and `--frames` modes |
| `tests/KlondikeDeluxe.Tests` | xUnit tests for `Klondike.Core` |

To build the same self-contained zip the releases use:

```powershell
./.github/scripts/pack.ps1 -Version 0.2.0 -OutDir dist
```

It writes `dist/KlondikeDeluxe-win-x64.zip`, holding just `KlondikeDeluxe.exe` and this README.

## Check mode: `--check`

```powershell
KlondikeDeluxe.exe --check [--seed N]
```

Starts up, tests itself offscreen and exits, without ever opening a window. It:

- deals a game (game #1, or the one given by `--seed`) and checks it holds all 52 cards;
- renders the table offscreen at 1920×1080 and checks pixels: green felt, a card back on the stock, empty waste and foundation outlines, face-down and face-up cards in the tableau;
- drags a card through the same input code the mouse uses, and checks it lifts, follows the pointer and slides home;
- clicks through the whole stock, then turns the waste back over and checks the stock comes back in its original order;
- double-clicks the last king up in a game one card from won, and checks the cascade starts a moment after it lands, leaves trails, and is followed by the YOU WIN panel, that UNDO no longer works then, and that a click deals the next game;
- checks UNDO takes a draw back and is only lit when there is a move to undo;
- checks the status panel: the clock waits for the first move, moves and undos both count, winning stops the clock, and NEW starts everything again from zero;
- checks the statistics: a game given up after a move is a loss, a win is recorded with its time and moves and comes back off if it's undone, and STATS opens the panel; and that the real statistics file was left alone;
- checks HINT lights a legal move, and says **NO MOVES LEFT** when there is none;
- checks AUTO only offers itself once every card is face up, then finishes the game;
- replays every frames script (below) and checks each one ends in the position it should (and, for `stats`, with the statistics it should).

It prints one line saying what passed, and a second saying how long each part took, and exits with 0. If anything is wrong it prints what failed and exits with 1. Exit code 2 means the command line was wrong. It takes one to two minutes, depending on the machine.

## Frames mode: `--frames`

```powershell
KlondikeDeluxe.exe --frames <folder> [--script <name>] [--seed N] [--scale 1-4]
```

Renders the game offscreen and saves the frames as PNG files, without capturing the screen and without opening a window. Use it to make videos of the game.

- Without `--script`, it saves a single picture of the dealt table as `frame_00001.png`.
- With `--script`, it plays a scripted performance through the same mouse-input code a player uses, and saves every frame at 60 frames per second as `frame_00001.png`, `frame_00002.png` and so on. Any old `frame_*.png` files in the folder are deleted first.
- `--scale` multiplies the 1920×1080 resolution: `--scale 2` gives 3840×2160.
- `--seed` picks the deal. Each script has a deal it plays when `--seed` is left out, and says so if it can't be performed in the deal you give it.

| Script | What it shows | Its deal | Length |
| --- | --- | --- | --- |
| `drag` | A card picked up, carried round the table and let go over empty felt; it slides home | any (#1) | 5 s |
| `rules` | A legal drop that turns a card over, then an illegal drop sliding back | #4 | 6 s |
| `run` | A run built, then picked up by its bottom card and moved whole | #5 | 6 s |
| `stock` | Clicking through the stock, then playing the waste card onto a column | #3 | 9 s |
| `foundations` | Aces and twos going up to the foundations, by drag and by double-click | #9 | 13 s |
| `game` | A whole game, from the deal through the win cascade to the YOU WIN panel | #18 | 89 s |
| `undo` | A draw, a drag that turns a card over and a double-click up, then UNDO three times, each move playing backwards to the deal | #6 | 10 s |
| `hint` | HINT pressed three times; each time the move it lights up is made | #1 | 12 s |
| `finish` | From the moment the last card turns over: AUTO glows, is pressed, sends every card up, and the cascade follows | #30 | 24 s |
| `cascade` | The last king double-clicked up, the win cascade, the YOU WIN panel, and a click for the next game | any (#1) | 20 s |
| `newgame` | Three moves and an UNDO counting up in the status panel while the clock runs, then NEW deals the next game from zero | #1 | 10 s |
| `stats` | STATS showing the record so far, then a win from one king out: the cascade, and YOU WIN with the win counted in and a new best time | any (#1) | 25 s |

The `game` and `finish` scripts find their moves with a small search over the rules that looks for a winning line; with `--seed` they will play any deal they can win quickly. The `cascade` and `stats` scripts start from a made-up position one king from won (the deal's number still shapes the cascade), and `stats` starts with a few games already on its record, all kept in memory.

Frames are big: about 2.5 MB each at 1920×1080, so the `game` script writes about 5,400 frames and 13 GB, and can take half an hour; the cascade's frames are the slowest. To turn a folder of frames into a video with [ffmpeg](https://ffmpeg.org/):

```powershell
ffmpeg -framerate 60 -i out/game/frame_%05d.png -c:v libx264 -pix_fmt yuv420p -crf 18 game.mp4
```

The repo ignores `out/`, so that is a good place to record into; recordings never go into the release zip.

## Releases

Every push to `main` runs [the build workflow](.github/workflows/build-and-release.yml) on a clean Windows runner. It builds the solution, runs the tests and `--check`, and packs the self-contained zip. Then it unzips the zip into an empty folder, hides the runner's installed .NET, and runs `--check` again from there. If all of that passes, it publishes the zip as a new release, `v0.2.<run number>`. Each `--check` has five minutes to finish; on GitHub's runners it takes about a minute.

## Copyright

© 2026 Tiny Moosh Games Inc.
