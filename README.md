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

## Build on other platforms

```
cmake -S . -B build
cmake --build build
./build/tool_tests
./build/playtester
```

## Code layout

- `src/core` has everything except the UI. It is built as the `tool_core` library, which does not link ImGui or SDL, so core code cannot use them.
  - `src/core/level`: the map format and the LevelScript generator.
  - `src/core/checks`: the playability check.
- `src/ui` is the tool's window, built as `playtester`.
- `tests` has `tool_tests`, which tests `tool_core` without a window. `tests/golden/seed42_default.txt` is the expected seed 42 map. Run `tool_tests --write-golden` only when a change to the map is intended.
- `levels/minidungeons` has the 11 MiniDungeons levels.
