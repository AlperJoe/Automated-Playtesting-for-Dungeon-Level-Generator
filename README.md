# Automated-Playtesting-for-Dungeon-Level-Generator
This project uses [LevelScript](https://github.com/enci/levelscript) by Bojan Endrovski (MIT License). It is included as a submodule in `external/levelscript`.

The MiniDungeons levels in `levels/minidungeons` come from [sentientdesigns/minidungeons](https://github.com/sentientdesigns/minidungeons) (LGPL). See `levels/minidungeons/SOURCE.md`.

## Build on Windows

1. Install Git and the Visual Studio Build Tools with the C++ workload:

   ```
   winget install --id Git.Git -e --source winget
   winget install --id Microsoft.VisualStudio.BuildTools -e --source winget --override "--passive --wait --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended"
   ```

2. Clone the repository with its submodule. Use a short path without spaces or non-ASCII characters, outside OneDrive, for example `C:\dev`:

   ```
   git clone --recursive https://github.com/AlperJoe/Automated-Playtesting-for-Dungeon-Level-Generator
   ```

3. In a terminal in the repository folder:

   ```
   .\build.cmd          build
   .\build.cmd run      build and open the tool
   .\build.cmd test     build and run the tests
   ```

The first build downloads and builds SDL3 and Dear ImGui, so it takes a few minutes.

The build stores the full paths of `scripts` and `assets` in the program. If you move the folder, build again.

## Unity version

The Unity version of the tool is Vanguard, a window inside the Unity editor. It needs Unity 6.3 LTS (6000.3.29f1).

1. Close Unity, then run `.\build.cmd test` once. It builds `ls_bridge.dll` (LevelScript as a library) and copies it into `unity\Assets\Plugins\x86_64`.
2. In Unity Hub, choose Projects, then Add, then "Add project from disk", and pick the `unity` folder of this repository.
3. Open the project and choose Tools > Vanguard.

On a Mac:

1. Install the build tools once: `xcode-select --install`, then `brew install cmake`.
2. Clone the repository with its submodule: `git clone --recurse-submodules -b unity-tool https://github.com/AlperJoe/automated-playtesting-for-dungeon-level-generator.git`
3. Close Unity, then run `./build.sh` in the repository folder. It builds `libls_bridge.dylib` for Apple silicon and Intel Macs and copies it into `unity/Assets/Plugins/macOS`. It builds only the bridge, so it needs no other downloads.
4. Install Unity 6.3 LTS (6000.3.29f1) in Unity Hub, add the `unity` folder as a project, open it and choose Tools > Vanguard.

Using the window:

- It fills the Unity window when it opens. A floating window takes the place of the Unity window, and a docked window is maximized (Shift+Space on its tab gives the other windows back).
- It opens on a start screen with one poster card per game. Click a card to open that game. ALL GAMES at the top left of the tool goes back.
- The left panel has two tabs. GAME ELEMENTS shows the game's five parts as cards, each with one line in the game's own voice (the definition's `PartLines`). Click a card to open it. It lists the objects, each with its icon, its name and a short flavour line, and the first object's values are open at once. Point at an object to light it up on the map: its tiles pulse, the tile the hero must reach also gets an arrow with WAY OUT, the map row (its icon is the level in small) lights the map's frame, and the main character lights the start tile. Click an object to open its values: the level settings, which you change with a slider (or type the number), and the game's rules, which have a lock because the programmer fixed them for this game. A brass dot marks a value you changed, and each object has its own Reset. The Goal card holds how a level is won and lost. Like the other parts' rules, these are fixed, and OPEN THE ORDERS goes to the orders on THE SCOUT tab.
- The right side has two pages. The first page, CHOOSE YOUR EXPEDITION, has two posters. ONE LEVEL makes one level. ROGUELITE makes a run of 10 levels that are played one after another, and the HP carries from level to level. Click a poster to make the level.
- The second page shows the level: its name and number (for example THE DROWNED VAULT #42), the map, a big PLAY, a small PLAY IN UNITY and NEW EXPEDITION. Point at a thing on the map to see its name and its flavour line. The same number always gives the same level, so you can type a number to get a level back. G makes another level. In Roguelite, the floor tiles pick which level of the run the map shows.
- THE SCOUT tab is the report on the level. The Scout goes in first: the solver tries every way through the level. The report says whether the Scout survived, the HP left at the exit with a bar, and SCOUT'S WAY: the steps of the safest way the Scout found. Point at it to see that way on the map: a ring on the start tile and one dot for each step. The shortest way can be shorter; it is the order Shortest way to exit, and pointing at that order shows it. Below that are the orders with what each one measured, the HP after each floor in Roguelite, and how the game's original levels compare.
- Under the report, THE SCOUT tab holds the ORDERS FOR EVERY LEVEL (the checks). A new level that fails an order that is on is thrown away, and the next number is tried, up to Tries. Each order shows a mark (green met, red failed, grey off), what it measured on the level on the map, its ON | OFF switch and its settings. An order that is off still shows what it measures, and the Scout reports even when the survival order is off. Point at an order to see its way on the map. THE SQUAD, under the orders, is where agents will join with their own test goals.
- The damage filter on THE SCOUT sets how monster damage is counted. Fate rolls each monster's damage once when the level starts, from the level's number, so the Scout's answer is the game you will play. Fortune counts every monster at its lowest damage, Fair fight at the middle, and Doom at the highest.
- Edit > Undo (Ctrl+Z) and Redo (Ctrl+Y) undo and redo value changes.
- PLAY plays the level (or the run, from level 1) inside the Vanguard window. The window becomes a game screen: the stats and the turn in a band at the top, the map in the middle, the keys at the bottom. Move with the arrow keys or W, A, S, D, and press R to restart. In a run, the HP carries to the next level, and dying ends the run. At the end a stamp says WON or DIED (RUN COMPLETE or RUN OVER in a run), and DONE (green after a win, red after a loss) goes back to the level page. PLAY AGAIN starts again. QUIT or Esc leaves the game at any time.
- PLAY IN UNITY plays the same game in Unity's Game view, with the same rules. It is the same as Unity's own Play button. While the game runs, the Game view fills the Unity window. The game's name, the level's name and the stats are in a band at the top, and the keys are in a band at the bottom, so nothing covers the board. A small window with one big red STOP stays at the top right: a floating Vanguard shrinks to it, and a docked Vanguard (which the Game view covers) gets a separate STOP window. When the game ends, STOP becomes DONE, green after a win and red after a loss. After STOP, the Game view goes back to its place and Vanguard fills the Unity window again. The window keeps your values when Play starts and ends, and when Unity reloads scripts.

Unity keeps `ls_bridge.dll` locked while it is open. After a change to the C++ code, close Unity before running `build.cmd`, or the old DLL stays in the project. Changes to the generator scripts in `scripts` need no rebuild; the window reloads a script when its file changes.

Where the Unity version lives:

- `src/bridge`: `ls_bridge`, a plain C interface to LevelScript that C# can call. `bridge_tests` checks that it gives the same levels as the C++ tool.
- `csharp/Playtester.Core`: the core in C# (parts 1 to 4 and the game definitions), a port of `src/core` and `src/games`. Unity reads it as a local package; it has no Unity code. See `csharp/README.md` for its tests.
- `unity`: the Unity project with the editor window (part 5) in `Assets/Playtester/Editor`, its pictures in `Assets/Playtester/Editor/Art`, the game that runs in the Game view in `Assets/Playtester/Runtime`, and the fonts in `Assets/Playtester/Resources/VanguardFonts`.

The C++ core in `src/core` is kept as the reference: the C# tests compare their results with numbers measured on it. Three things exist only in the C# core: Fate (damage rolled once per level), Fortune (the best case) and the level names. Fair fight and Doom are the C++ tool's Average and Worst case and give the same numbers.

Credits for the Unity version: the fonts Big Shoulders and Big Shoulders Stencil come from Google Fonts under the SIL Open Font License (see `unity/Assets/Playtester/Resources/VanguardFonts/OFL.txt`). The Scout's portrait, the five emblems, the poster pictures, the halftone tiles and the pictures of the MiniDungeons things (sources in `art/icons`) were drawn for this project.

A game's things can have pictures: an object's `Look.Icon` names one (for example `"monster"`), and the tool loads `unity/Assets/Playtester/Resources/GameIcons/<game id>/<icon>.png` on the map, in the panel and in the game. A thing without a picture is drawn as its shape and colour.

## Build on other platforms

```
cmake -S . -B build
cmake --build build
./build/tool_tests
./build/playtester
```

## Code layout

The tool follows five parts. Parts 1 to 4 are in `src/core` and have no screen code; only part 5 changes when the tool moves to Unity.

- `src/core/definition` (part 1): a game as pure data. Objects, parameters, behaviors, stats, the goal and the generator settings.
- `src/core/level` (part 2): the shared map format (`Level`), the level file reader and the LevelScript generator source.
- `src/core/rules` (part 3): plays a game step by step, with the tool's own random number generator.
- `src/core/checks` (part 4): the checks on a level and the generation loop (generate, check, generate again).
- `src/ui` (part 5): the designer's window, built as `playtester`. It is drawn from the definition and has no game-specific code.
- `src/games`: the game definitions the tool offers. Everything specific to one game is here and in its generator script in `scripts`.
- `tests`: `tool_tests` tests the core without a window. `tests/golden/seed42_default.txt` is the expected map of the BSP test definition for seed 42. Run `tool_tests --write-golden` only when a change to that map is intended. `tool_tests --sample N [first seed]` prints generated MiniDungeons levels and their numbers.
- `levels/minidungeons`: the 11 MiniDungeons levels.

`src/core` is built as the library `tool_core`, which does not link ImGui or SDL, so core code cannot use them.

## Adding a game

1. Write its definition in `src/games`, following `minidungeons.cpp`, and add it to `all_games()`.
2. Write its generator script in `scripts`. Name its tags so the definition's `generator_tags` can refer to them, and declare a param for every value the definition binds.
3. Run `tool_tests`. It checks every definition for repeated ids and broken references.
