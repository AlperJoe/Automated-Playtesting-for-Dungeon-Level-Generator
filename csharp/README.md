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
thing (killing a monster, picking up a treasure), dying, winning, and each
HP left when it wins. A game's score for the persona is the count of each
event times its weight, added up.

The MiniDungeons personas all start from one neutral player, the Exit
persona of Holmgård et al. (2014), "Evolving Personas for Player Decision
Modeling": it loses 0.01 a step and gets 0.5 for the exit. Dying costs 10,
more than anything a level can give, so no persona trades its life for
points (Holmgård et al. 2018 give every persona a death penalty too). Each
HP left at the exit is worth 0.003, so HP is worth keeping; this weight is
not in the papers. Each persona then moves one weight to one end of an axis:

| Persona | Axis | Step | Monster | Treasure | Death | Exit | HP left |
|---|---|---|---|---|---|---|---|
| Shortcut Runner | hurry | −0.02 | | | −10 | 0.5 | 0.003 |
| Coward | fight, avoiding end | −0.01 | −0.1 | | −10 | 0.5 | 0.003 |
| Monster Killer | fight, seeking end | −0.01 | 1 | | −10 | 0.5 | 0.003 |
| Treasure Hunter | treasure | −0.01 | | 1 | −10 | 0.5 | 0.003 |

On its own, the hurry axis changes almost nothing, because a player who
wants nothing else already takes the shortest way; the death weight alone
changes nothing either. They change how much a persona pays for what it
wants. Potions have no weight: they only help the other goals. With the
weight on HP left, a potion's 10 HP are worth 0.03. That is more than a
detour of one tile (2 steps) costs the base (0.02) and less than it costs
the runner (0.04), so a hurt persona drinks a potion next to its way and
the runner keeps its hurry. A fight (14 HP assumed) costs the runner as
much as 2 steps, and the others as much as 4.

All personas use the same agent (`Agents/Agent.cs`). It sees the whole map
and the hero's stats, but not the damage rolled for a monster. It picks a
target from the seven strategies of Holmgård et al. (the nearest monster;
the nearest treasure and the nearest potion, each by the shortest way and by
the way with the fewest monsters; the exit, by both ways), tries each on a
copy of the game, walks on to the exit, and scores what happened with the
persona's weights. The copy counts a monster's damage the way the persona
assumes, never with the rolled number. `Persona.Risk` is that guess as a
share of the way from the best case to the worst case (`Rules.AtShare`): 0
is the best case (5), 0.5 the middle (9), 1 the worst case (14), and more
than 1 assumes more than the worst. When two plans score the same, it
takes the one where the hero loses less HP (a potion drunk later does not
undo the damage), and then the one that leaves more HP. The MiniDungeons
personas assume the worst case (Risk 1), so they keep a margin of HP. When
every plan ends in death with that damage, the hero is cornered. It then
asks the solver for a way from where it stands to the exit that it survives
with the same damage (`Solver.SolveFrom`), and walks that way to the next
thing on it before it chooses again. Only when no such way exists does it
count the damage one step more hopefully (the middle, then the best case)
until some way can be survived with luck. Planning further ahead everywhere
would find these ways too, but costs about three times the time on every
choice; the solver is asked only in the rare cornered choices (on 300
generated levels, 3 to 6 of every 100 choices, in about 40 of the levels). While the hero's HP is full, a potion would heal nothing but is
still used up, so a thing that would change nothing now is no target, and
the agent's ways go around it when there is a way around; when it is on
every way, the way goes over it. `Persona.Depth` is how
many targets it plans before the exit; the MiniDungeons personas plan two,
so the monster killer can drink a potion before its next fights. It picks
again when it reaches its target or takes anything on the way. It has no
randomness of its own, so the same level and number always give the same
game. `Agents.Play` plays one game and returns its `Playtrace`; its `damage`
counts monster damage like the tool's damage buttons (rolled like the game by
default). `Agents.Replay` plays a given way instead, for example the Scout's
way, so the tool can say what he takes and show his way as a game; a
`PathPilot` walks it. An agent and a path pilot are both an `IPilot`, so the
tool's game screen can be driven by either. A persona with `Active = false`
stays in the definition but the tool does not show or play it; the MiniDungeons
coward is switched off this way.

## The fight spectrum

A spectrum is one way in which players differ, set with one number from 0
to 100 (`Spectrum.cs`). MiniDungeons has one, `fight`: how a player feels
about monsters. Three reference personas stand on it. At 0 the coward fears
monsters: it avoids every fight it can, keeps away from monsters
(`Persona.NearThreat`) and goes to heal when hurt. At 50 the regular player
has no wish about monsters; it is the base every persona starts from. At
100 the killer seeks monsters and assumes they hit a little less hard (13).
`Spectrum.At` makes the persona at any other point by moving every weight in
a straight line between the two references beside it. The coward and the
regular player are switched off as personas of their own.

On 300 generated levels the persona's optional fights never drop as the
point rises, and HP at the exit never rises. Between 0 and 50 the fights
hardly change, because only about one monster in nine levels can be avoided
on the shortest way; that half changes how much the player heals and how far
it walks (potions per game 1.93 at 0 and 1.27 at 50, steps 29.3 and 22.1).
The coward walks beside a monster about as often as the regular player
(3.30 and 3.39 times per game), although it walks further. Between 50 and
100 most of the change in fights comes between 50 and
70. The killer's lower risk takes effect from 75, where deaths go from 2 to
7 in 300 games.

## Measuring the personas

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --personas [levels] [first number]

It makes the levels the way the tool does (300 by default, from level
numbers 1000, 1097, 1194 and so on), lets every persona play each level once
with the damage rolled like the game, and prints how often each persona won
and died and what it took on average: as the personas are defined, with
depth 1, with the other damages the agents can assume, at the reckless end
of the care axis (no death weight and no weight on HP left), and for a
mixed weight list. The cornered column counts the games with at least one
cornered choice. It also counts the levels where the runner and the coward
walked the same path.
