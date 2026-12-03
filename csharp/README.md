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

## The agents

An agent plays a level in the designer's place, with the same rules. It plays
as a persona. A persona is a weight list in the game definition
(`Definition/Persona.cs`): how much it values a step, taking each kind of
thing (killing a monster, picking up a treasure), dying and winning. A
game's score for the persona is the count of each event times its weight,
added up. MiniDungeons has four personas with the weights of Holmgård et al.
(2014), "Evolving Personas for Player Decision Modeling":

| Persona | Step | Monster | Treasure | Death | Exit |
|---|---|---|---|---|---|
| Shortcut Runner | −0.02 | | | | 0.5 |
| Coward | −0.01 | | | −1 | 0.5 |
| Monster Killer | −0.01 | 1 | | | 0.5 |
| Treasure Hunter | −0.01 | | 1 | | 0.5 |

All personas use the same agent (`Agents/Agent.cs`). It sees the whole map
and the hero's stats, but not the damage rolled for a monster. It picks a
target from the seven strategies of Holmgård et al. (the nearest monster;
the nearest treasure and the nearest potion, each by the shortest way and by
the way with the fewest monsters; the exit, by both ways), tries each on a
copy of the game, walks on to the exit, and scores what happened with the
persona's weights. The copy counts a monster's damage the way the persona
assumes (`Persona.Risk`: the best case, the middle of the range or the worst
case), never with the rolled number. When every way ends in death with that
damage, the hero is cornered and counts the damage one step more hopefully,
until some way can be survived with luck. `Persona.Depth` is how many
targets it plans before the exit (1 or 2). It picks again when it reaches its
target or takes anything on the way. It has no randomness of its own, so the
same level and number always give the same game. `Agents.Play` plays one
game and returns its `Playtrace`.

## Measuring the personas

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --personas [levels] [first number]

It makes the levels the way the tool does (300 by default, from level
numbers 1000, 1097, 1194 and so on), lets every persona play each level once
with the damage rolled like the game, and prints how often each persona won
and died and what it took on average, with depth 1 and 2, with each damage
the agents can assume, and for a few mixed weight lists. It also counts the
levels where the runner and the coward walked the same path.
