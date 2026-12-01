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

The Unity version of the tool is a window inside the Unity editor. It needs Unity 6.3 LTS (6000.3.29f1).

1. Close Unity, then run `.\build.cmd test` once. It builds `ls_bridge.dll` (LevelScript as a library) and copies it into `unity\Assets\Plugins\x86_64`.
2. In Unity Hub, choose Projects, then Add, then "Add project from disk", and pick the `unity` folder of this repository.
3. Open the project and choose Tools > Alper's Playtester.

Using the window:

- It opens on a start screen with one card per game. Click a game to open it; click the game's name (or "All games") at the top of the left strip to go back.
- The left strip has the five categories. Each object shows its level settings, which you can change, and the game's rules, which have a lock: the programmer fixed them for this game. A small blue dot marks a value you changed; each object has its own Reset, and "Reset all values" resets everything.
- Above the map: "Generate new level" (or the G key) makes a new level, "Level ID" brings a level back by its ID, and "Original levels" opens one of the game's own levels. An original level is fixed, so the level settings do not change it, but the checks still run on it.
- Edit > Undo (Ctrl+Z) and Redo (Ctrl+Y) undo and redo value changes.
- Play plays the level on screen in Unity's Game view; it is the same as Unity's own Play button. Move with the arrow keys or W, A, S, D, and press R to start again. Stop comes back to the tool. The window keeps your values when Play starts and ends, and when Unity reloads scripts.

Unity keeps `ls_bridge.dll` locked while it is open. After a change to the C++ code, close Unity before running `build.cmd`, or the old DLL stays in the project. Changes to the generator scripts in `scripts` need no rebuild; the window reloads a script when its file changes.

Where the Unity version lives:

- `src/bridge`: `ls_bridge`, a plain C interface to LevelScript that C# can call. `bridge_tests` checks that it gives the same levels as the C++ tool.
- `csharp/Playtester.Core`: the core in C# (parts 1 to 4 and the game definitions), a port of `src/core` and `src/games`. Unity reads it as a local package; it has no Unity code. See `csharp/README.md` for its tests.
- `unity`: the Unity project with the editor window (part 5) in `Assets/Playtester/Editor`.

The C++ core in `src/core` is kept as the reference: the C# tests compare their results with numbers measured on it.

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
