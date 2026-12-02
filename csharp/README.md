# C# core

The tool's core in C#, for the Unity version of the tool. It is a port of the
C++ core in `src/core` and `src/games`: game definitions, levels and level
files, checks, the generation loop and the rules. It has no screen and no
Unity code, so the same files compile in .NET and inside Unity.

- `Playtester.Core`: the library. It targets `netstandard2.1` and C# 9, the
  versions Unity 6 supports.
- `Playtester.Tests`: a console program with the tests. They mirror
  `tests/tool_tests.cpp` and compare with numbers measured on the C++ code.

LevelScript stays in C++. `GeneratorSource` calls it through the bridge
library described in `src/bridge/ls_bridge.h` (`ls_bridge.dll` on Windows,
`libls_bridge.so` on Linux, `libls_bridge.dylib` on macOS).

## Running the tests

From the repository folder:

    dotnet run --project csharp/Playtester.Tests

The tests that need LevelScript print `skipped: ls_bridge library not found`
when the bridge library cannot be found. To include them, point the tests to
the folder where the C++ build put the library:

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests

On Windows PowerShell: `$env:LS_BRIDGE_DIR="build"; dotnet run --project csharp/Playtester.Tests`.

## Measuring the limits of the rules

The sliders of the designer's rules (RULES FOR EVERY NEW LEVEL) only offer
values that still find a level. The limits come from a measurement:

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --calibrate

For each rule with an "at least" and an "at most" end, it moves one end at a
time while the other end stays at its default, from 100 level numbers, with
every other rule at its default, and keeps a value when the tool finds a
level for at least 70 of them within the try limit. The other side of each
handle runs to the lowest or highest reading the raw levels had, which is no
limit. It also gives the find rate of each option of a choice (Monster
cases). Check ids after `--calibrate` (for example `distance`) measure only
those rules. The numbers are copied into the game definition by hand, so run
it again after a change to the generator script.
