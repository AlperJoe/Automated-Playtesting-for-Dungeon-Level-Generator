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
not in the papers. Each persona then moves its weights to one end of a
scale (see "The spectra" below). The damage assumed is the damage the
persona expects from a monster it has not fought (`Persona.Risk`):

| Persona | Scale and end | Step | Monster | Treasure | Death | Exit | HP left | Keep-away | Damage assumed |
|---|---|---|---|---|---|---|---|---|---|
| Coward (Otto) | fight, 0 | −0.01 | −0.1 | | −10 | 0.5 | 0.05 | −0.3 | 14 |
| Regular Player | both, 50 | −0.01 | | | −10 | 0.5 | 0.003 | | 14 |
| Monster Killer (Bruno) | fight, 100 | −0.01 | 0.75 | | −10 | 0.5 | 0.003 | | 14 |
| Shortcut Runner (Rosa) | treasure, 0 | −0.03 | | | −10 | 0.5 | 0.003 | | 14 |
| Treasure Hunter (Greta) | treasure, 100 | −0.01 | | 0.75 | −10 | 0.5 | 0.003 | | 14 |

Each end sits where turning its want up changes nothing more: 0.75 a kill,
1 and 2 gave the same games, and so did 0.75 to 4 a treasure and −0.03 to
−0.3 a step. Keep-away (`Persona.NearThreat`) is paid for each step beside a
monster.

On its own, the hurry axis changes almost nothing, because a player who
wants nothing else already takes the shortest way; the death weight alone
changes nothing either. They change how much a persona pays for what it
wants. Potions have no weight: they only help the other goals. With the
weight on HP left, a potion's 10 HP are worth 0.03. That is more than a
detour of one tile (2 steps) costs the base (0.02) and less than it costs
the runner (0.06), so a hurt persona drinks a potion next to its way and
the runner keeps its hurry. A fight costs the HP it is expected to take, as
much as about 4 steps for the base and about 1.4 steps for the runner, which
hurries.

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
undo the damage), and then the one that leaves more HP. Every MiniDungeons
persona assumes the worst case (Risk 1, 14 damage). It is how a player
decides under hidden information and not a wish, so no scale moves it. When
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
stays in the definition but the tool does not show or play it on its own; the
MiniDungeons coward, regular player and runner are switched off this way, and
the tool reaches them through the scales.

## The spectra

A spectrum is one way in which players differ, set with one number from 0
to 100 (`Definition/Spectrum.cs`). MiniDungeons has two, and the tool shows
each as a scale. Three reference personas stand on each.

- `fight`, how a player feels about monsters: the coward at 0 fears them
  (it avoids every fight it can, keeps away from monsters and goes to heal
  when hurt), the regular player at 50 has no wish about them, and the
  killer at 100 seeks them.
- `treasure`, how far a player goes out of its way: the runner at 0 hurries,
  the regular player at 50 has no wish, and the hunter at 100 goes for every
  treasure.

`Spectrum.At` makes the persona at any point by moving every weight in a
straight line between the two references beside it. The play does not
change evenly along that line: most of the change in fights comes between 50
and 70, and most of the change in treasure between 50 and 60. So each
spectrum has a `Bend`, 21 points for the handle at 0, 5, ..., 100, and
`Spectrum.AtHandle` plays the persona at the bent point. With the bend, each
step of 5 of the handle changes the play about as much. The bend is measured
on the spectrum's two named measures (`LowMeasure` for the half below 50,
`HighMeasure` above; HP at the exit and extra fights for `fight`, steps and
treasures for `treasure`).

A spectrum also names the colours of its two ends (`LowColor`, `HighColor`),
which the tool draws its scale with, and a point can give its player a name of
its own (`SpectrumPoint.Nickname`): the regular player is Brad on the fight
scale and Chad on the treasure scale.

## Measuring the scales

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --scales [levels]

It plays the player at every point from 0 to 100 on the levels (300 by
default, from 1000, 1097, 1194 and so on) and reads each scale's two
measures. In each half, the handle gets the point that has made the same
share of the half's change as the handle has of the half. A point can jump
inside one whole point, because many levels change their way at the same
weight, so it is found by halving the gap between two whole points six
times. It prints the measures at every point, the bend to copy into the
game definition by hand, and the measures at each handle with that bend.
Run it again after a change to the generator or to a persona.

## Rules that play agents

A designer rule can play agents (`CheckKind.SpectrumEnds`). The two ends of
a spectrum play the level once, with the damage rolled from the level's own
number. The rule names its measures in the definition (`TopMeasure` and
`TopUnit` for the high end, `BottomMeasure`, `BottomUnit` and
`BottomAtMost` for the low end), and `Agents/Measures.cs` reads them from a
game: `steps`, `extra_steps` (steps beyond the shortest way to the exit),
`extra_threats` (fights beyond the fewest needed), `threats_left` (monsters
left alive), `stat_left` (the main stat at the end, 0 when lost) and
`taken:<object>`. MiniDungeons has two such rules:

- `fights`, "Monsters for a monster killer": the killer's `extra_threats`
  from 3 to 5 and the exit reached, and the coward's `stat_left` at least 30
  (a quiet setting).
- `treasure_detour`, "Treasure worth a detour": the hunter's `extra_steps`
  from 30 to 60 and the exit reached, and the runner's `taken:treasure` at
  most 1 (a quiet setting).

In the generation loop (`Checks/GenerationLoop.cs`) the agents play last:
only on a level that kept every rule without agents, the low end only when
the high end passed, and a later agent rule waits once an earlier one
failed. The level that is shown is checked in full, and
`GenerationLoop.AddRolls` checks each agent rule on it again with 10 other
damage rolls (`CheckResult.RollsHeld`), which takes about 0.1 s a rule.

A rule can also name a list of players (`CheckKind.Players`). Each player
(`PlayerGoal`) is a point on one or more scales, or a persona by id, with a
named measure and the ids of the settings that hold its range; it must
reach the exit with its measure inside the range. The players play in
order, and in the generation loop a later player plays only when the ones
before it passed. A point on two scales is a combined player
(`Spectrum.Combine`): it starts from the regular player and takes the move
of each scale, weight by weight, so (50, 50) is the regular player and a
player at 50 on one scale is the other scale's player. MiniDungeons has two
such rules:

- `treasure_for_all`, "Treasure for cowards and killers": the
  treasure-loving coward (fight 0, treasure 100) and the treasure-loving
  killer (fight 100, treasure 100) both reach the exit with `taken:treasure`
  at least 6.
- `close_call`, "A close call for the killer": the killer reaches the exit
  with `stat_left` from 1 to 5.

`--calibrate` skips the rules that play agents. Their limits were measured
with the same method (a value is offered when 50 tries find a level for at
least 70% of the numbers) by a separate program, and the numbers are in the
comments of the two rules in `Games/MiniDungeons.cs`.

## The square

A point on both scales is a player (`Spectrum.Combine`). A handle away from
50 is a wish, and the point is measured by the price of its wishes on a
level: what it has to leave, risk or lose. `GameDefinition.Square`
(`Definition/PlayerSquare.cs`) names the two scales, the measures, and the
side of each scale that picks each measure.

Each measure names the scale whose wish it prices. A price is read against
the point's counterpart on that scale: the same point with that handle at 50,
on the same level with the same damage. So (0, 100) has two counterparts,
(50, 100) for its caution and (0, 50) for its wish for treasure. On an axis
the counterpart is the regular player. `PointPlay.Play` plays a point beside
its counterparts and returns the values of its measures. These measures need
the counterpart's game (`Measures.Against` in `Agents/Measures.cs`):

- `steps_added`: the steps beyond the counterpart's;
- `stat_kept` (HP kept) and `stat_given_up` (HP given up): the difference in
  HP at the exit, the same number with opposite signs;
- `left:<object>`: the things the counterpart takes and the point's player
  leaves, compared thing by thing.

| Where the point stands | Measures | Read against |
|---|---|---|
| fight above 50 | HP at the exit, monsters left alive | the point's own game |
| fight below 50 | steps added, treasures left, HP kept | the point with fight at 50 |
| treasure above 50 | steps added, HP given up | the point with treasure at 50 |
| treasure below 50 | map facts in place of an agent's result: length of the shortest way, treasures on the shortest way | no agent |

A point with two wishes gets the measures of both rows. The steps added can
be below 0: a cautious treasure lover that leaves a treasure also saves the
steps to it.

Map facts (`Checks/MapFacts.cs`) are read from the map without agents:
`shortest_way`, `on_shortest_way:<object>` and `threats_on_way` (monsters you
must fight). `PointResult.Facts` keeps them apart from the agents' values.
When several ways are equally short, `on_shortest_way` gives the most that any
of them passes. On the runner's side the treasures on the shortest way have a
range, at most 1 by default (`PointFact.Range`), so then no shortest way
passes more. `PointResult.FactsInRange` says whether a level lies in it. The
range is a designer value like a check's limits, but no screen shows it yet
and the generation loop does not use it.

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --square [levels] [first number] [file]

lets the player at every point of the square, in steps of 10, play the 300
development levels and prints each measure's average, its quartiles and in
how many levels it differs from the counterpart, with the map facts in a
table of their own. That table also counts the levels in
a fact's default range. The file gets every measure at every point as
comma-separated values, with the counterpart and a column that says whether
the point picks it. It takes a few minutes.

## Evaluating the rules

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --evaluate [searches] [file]

For 8 settings (the generator alone, three fight ranges, three treasure
ranges and both rules), it searches from new level numbers (200000, 200097
and so on; 100 searches by default) and measures every level it delivers
four ways: without agents (where the monsters and the treasures lie), by
the players at 25, 50 and 75 on each scale, on 10 other damage rolls, and by
the other scale's testers. It writes one JSON line per level to the file, or
to the screen. The methodology's stage 11 is made from its output.

## Measuring the combined players, the new limits and many settings

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --corners [levels] [first number]
    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --limits [check ids]
    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --settings [first row] [last row]

`--corners` lets the coward, the killer, the hunter and the two combined
players play the 300 development levels and prints what each one does, how
spread their treasures and HP are, and how many levels the shared treasure
rule would pass for each number of treasures. `--limits` measures the
slider limits of the player-list rules like `--calibrate`. `--settings`
searches 100 times from the new level numbers for each of 34 settings and
prints one table row per setting (found, tries, ms per search); for the
default of each agent rule it also checks the delivered levels on 10 other
damage rolls. The rows can be split between two runs.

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
