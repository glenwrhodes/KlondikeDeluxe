# Klondike Deluxe

Klondike solitaire for Windows, with hand-drawn art-deco playing cards on green felt. Cards lift as you pick them up, slide into place, and turn over as they're uncovered.

[![Build and release](https://github.com/glenwrhodes/KlondikeDeluxe/actions/workflows/build-and-release.yml/badge.svg)](https://github.com/glenwrhodes/KlondikeDeluxe/actions/workflows/build-and-release.yml)

**[Download the latest version (Windows, 64-bit)](https://github.com/glenwrhodes/KlondikeDeluxe/releases/latest/download/KlondikeDeluxe-win-x64.zip)** · [all releases](https://github.com/glenwrhodes/KlondikeDeluxe/releases)

## What it is

Classic Klondike, draw one:

- Seven tableau columns build down in alternating colours; only a king (or a run headed by a king) may fill an empty column.
- Four foundations build up by suit from the ace.
- The stock deals one card at a time onto the waste; when it runs out, the waste turns back over into the stock, as often as you like.
- Every deal comes from a numbered seed, so any game can be dealt again.

This is the first part of the game. Still to come: undo, a hint button, auto-complete, a win cascade and statistics.

## Running it

1. Download `KlondikeDeluxe-win-x64.zip` from the [latest release](https://github.com/glenwrhodes/KlondikeDeluxe/releases/latest).
2. Unzip it anywhere and run `KlondikeDeluxe.exe`.

It needs 64-bit Windows 10 or 11 and nothing else: the .NET runtime is built into the exe, so there is nothing to install. On its first run the exe unpacks a few of WPF's native files into `%TEMP%\.net\KlondikeDeluxe` and reuses them after that.

The exe isn't code-signed yet, so Windows SmartScreen may say "Windows protected your PC". Choose **More info**, then **Run anyway**.

Each launch deals a new random game; the window title shows its number. To deal a particular game, start it with a seed: `KlondikeDeluxe.exe --seed 18`.

## Controls

Everything is done with the left mouse button.

| To | Do this |
| --- | --- |
| Turn over the next card from the stock | Click the stock (top left) |
| Turn the waste back over into the stock | Click the stock's empty spot once it runs out |
| Move a card or a run | Drag it. Press on any face-up card in a column to pick up that card and everything on top of it; the run moves together, and its bottom card is the one that has to fit |
| Play the waste card | Drag the top card of the waste onto a column or a foundation |
| Send a card up to a foundation | Double-click it, or drag it onto the foundation |
| Take a card back down from a foundation | Drag it onto a column where it fits |

A card dropped where it can't go slides back to where it came from. When a move uncovers a face-down card, it turns over by itself. When all 52 cards are on the foundations, the game shows **YOU WIN**; close it and start it again for a new deal.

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
| `src/Klondike.Core` | The game itself, with no user interface: cards, the seeded shuffle and deal, the rules for every move, command-line parsing |
| `src/KlondikeDeluxe` | The WPF app: card and table drawing, dragging and animation, and the `--check` and `--frames` modes |
| `tests/KlondikeDeluxe.Tests` | xUnit tests for `Klondike.Core` |

To build the same self-contained zip the releases use:

```powershell
./.github/scripts/pack.ps1 -Version 0.1.0 -OutDir dist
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
- double-clicks the last king up in a game one card from won, and checks the win banner appears once it lands;
- replays every frames script (below) and checks each one ends in the position it should, including the full game ending won.

It prints one line saying what passed and exits with 0. If anything is wrong it prints what failed and exits with 1. Exit code 2 means the command line was wrong. It takes about 15 seconds.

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
| `game` | A whole game, from the deal to the YOU WIN banner | #18 | 76 s |

The `game` script finds its moves with a small search over the rules that looks for a winning line; with `--seed` it will play any deal it can win quickly.

Frames are big: about 2.5 MB each at 1920×1080, so the `game` script writes 4,554 frames and about 11 GB, and takes around ten minutes. To turn a folder of frames into a video with [ffmpeg](https://ffmpeg.org/):

```powershell
ffmpeg -framerate 60 -i out/game/frame_%05d.png -c:v libx264 -pix_fmt yuv420p -crf 18 game.mp4
```

The repo ignores `out/`, so that is a good place to record into; recordings never go into the release zip.

## Releases

Every push to `main` runs [the build workflow](.github/workflows/build-and-release.yml) on a clean Windows runner. It builds the solution, runs the tests and `--check`, and packs the self-contained zip. Then it unzips the zip into an empty folder, hides the runner's installed .NET, and runs `--check` again from there. If all of that passes, it publishes the zip as a new release, `v0.1.<run number>`.

## Copyright

© 2026 Tiny Moosh Games Inc.
