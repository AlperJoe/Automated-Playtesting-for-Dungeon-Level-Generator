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

A designer rule can play agents (`Check.NeedsAgents`). In the generation loop
(`Checks/GenerationLoop.cs`) the agents play last, only on a level that kept
every rule without agents, with the damage rolled from the level's own
number. MiniDungeons has one such rule, the goal on the square below. It
replaced the four goals of the thesis draft (30 December).

`Agents/Measures.cs` reads named measures from a game: `steps`, `extra_steps`
(steps beyond the shortest way to the exit), `extra_threats` (fights beyond
the fewest needed), `threats_left` (monsters left alive), `stat_left` (the
main stat at the end, 0 when lost) and `taken:<object>`. The scales and the
square name their measures from this list.

A point on two scales is a combined player (`Spectrum.Combine`): it starts
from the regular player and takes the move of each scale, weight by weight,
so (50, 50) is the regular player and a player at 50 on one scale is the
other scale's player.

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
| fight above 50 | HP given up for fighting | the point with fight at 50 |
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
passes more.

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --square [levels] [first number] [file]

lets the player at every point of the square, in steps of 10, play the 300
development levels and prints each measure's average, its quartiles and in
how many levels it differs from the counterpart, with the map facts in a
table of their own. That table also counts the levels in
a fact's default range. The file gets every measure at every point as
comma-separated values, with the counterpart and a column that says whether
the point picks it. It takes a few minutes.

## The goal on the square

The designer's goal is one point on the square (`Checks/SquareGoal.cs`). The
player at that point plays every new level, and the level is kept when the
player reaches the exit and pays its prices within the ranges. The goal is
the check `square` (`CheckKind.Square`). It is off until
`SquareGoal.Pick` sets a point. In Unity the designer picks it on the square page after ONE LEVEL (`unity/Assets/Playtester/Editor/SquarePage.cs`), and the level page shows the side card beside the map (`SideCardPanel.cs`).

Each side of the point has one deciding price:

| Side | Deciding price |
|---|---|
| fight above 50 | HP given up for fighting (since 2 January 2027; it was HP at the exit) |
| fight below 50 | steps added by caution or treasures left, the one that is above 0 in more development levels |
| treasure above 50 | steps added for treasure or HP given up, the one that is above 0 in more development levels |
| treasure below 50 | the map fact treasures on the shortest way, at most 1 by default |
| 50 | none; at (50, 50) there is nothing to test |

Only the levels where the point's player reached the exit count. The default
range of a price is the middle half of the levels where it is above 0. A
range is offered when at least 8 of the 300 development levels pass with it,
because a search of 50 tries then finds a level for at least 70 of 100 level
numbers (`SquareGoal.Offers`). Each end moves on its own while everything
else stays at its default. A price whose own default is not offered is left
out at that point.

The point and the ranges are designer values (`DesignerValues`):
`check/square/enabled`, `check/square/fight`, `check/square/treasure`,
and `square/<price or map fact>/min` and `max`.

`CheckResult.Square` holds the player with each deciding price, its value and
its range, and why it failed: the player died, a price was out of its range,
or the map fact was. For the level that is shown,
`GenerationLoop.AddSideCard` also records what other players do
(`GenerationReport.SideCard`): the point's other prices, how many of the
points within 5 pay the same prices within the same ranges, and any deaths.
That is information and never changes whether a level passes. The opposite
point and the guard were removed on 2 January 2027: the price is already
measured against the same point without the wish, so the opposite player
added nothing to whether a level fits the chosen player.

All of this is read from the point table, `levels/minidungeons/point-table.txt`
(`Checks/PointTable.cs`): what the player at every point, in steps of 5, paid
on the 300 development levels. `PointTable.LoadFor` puts it on the game.

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --table [levels] [first number] [file]
    dotnet run --project csharp/Playtester.Tests -- --ranges [file]
    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --find fight,treasure [fight,treasure ...]

`--table` makes the table again (about 2.5 minutes on 2 cores). Run it after a
change to the generator, a persona, a bend or a measure; a test fails when
the table is out of date. `--ranges` prints the deciding prices, the default
ranges and the offered values of every point. `--find` checks the count with
100 real searches at each point given.

The fighter's deciding price changed on 2 January 2027. On the 300
development levels, each map also played with 10 other damage rolls, 86% of
the spread of the killer's HP at the exit changes with the roll alone, and
26% of the HP it gives up against fight 50. So the HP it gives up says more
about the level. Its HP at the exit is still shown on the side card.

## The guided change loop

`Checks/ChangeLoop.cs`, decided on 2 January 2027. With a point on the
square, `ChangeLoop.Generate` makes a level in three stages, and the level
gets the label of the stage that made it fit (`ChangeReport.Label`):

1. **Generated.** Generate and test, as `GenerationLoop.GenerateUntilPass`
   does, up to the try limit.
2. **Positions.** Otherwise the valid level with the lowest score
   (`SquareGoal.Score`: how far each deciding price lies from its range,
   divided by that price's spread on the development levels) changes one
   thing at a time. Each move is read from the games of the player and its
   counterparts, for the price that lies furthest from its range: for
   example a potion the player drank moves away from its way when the
   player gives up too little HP. A change is kept when every rule without
   agents still holds and the score does not rise. When no change helps,
   the stage starts once more from the next closest level. 200 changes are
   tried at most.
3. **Damage.** Only when a price paid in HP is still out of range. Only a
   monster that the player fought and its counterpart did not changes, by 1
   at a time, inside 5 to 14. 100 changes are tried at most.

A level fixes its damages before it changes (`Level.Amounts`,
`Rules.FixAmounts`), so a monster keeps its damage when it moves and a
level plays the same whatever its number. After every change the players
play the level again. `ChangeReport` holds every kept change with its
reason, the number of changes tried, the time, and the final check: on how
many of 10 other damage rolls on the same map the player still fits.
Without a point on the square it is the plain generation loop.

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --loop [searches] [first number]

measures the loop at seven points, with the default ranges and with the
first deciding price narrowed to two values, and counts the four labels.

## Speed

Made faster on 2 January 2027 without changing any result: the point
table, the solver's answers on 300 levels in four damage modes, and the
loop's labels at seven points came out the same before and after.

- The agent finds its ways with a heap instead of looking through every
  tile each round, and remembers the ways of a state it met before in the
  same game (`Agent.Candidates`). Its planned steps write no event text
  (`Rules.StepQuiet`). A game takes 1 to 2 ms instead of 5 to 10.
- The solver works out each tile's effects once per search, keeps its best
  states in chains instead of a list per state, and reuses its tables on
  the same thread. A search takes about 7 ms instead of about 23.
- So a search with the loop takes 0.2 to 1.8 seconds on average instead of
  1.2 to 7.5, the point table 2.5 minutes, and the tests 14 seconds.

## Measuring the generator's levels

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --evaluate [searches] [file]

It searches from new level numbers (200000, 200097 and so on; 100 searches by
default) with the generator alone, and measures every level it delivers two
ways: without agents (where the monsters and the treasures lie), and by the
players at 0, 25, 50, 75 and 100 on each scale. It writes one JSON line per
level to the file, or to the screen. The settings of the four old goals are
gone, and the settings of the square goal come with the new evaluation.

## Measuring the combined players

    LS_BRIDGE_DIR=build dotnet run --project csharp/Playtester.Tests -- --corners [levels] [first number]

It lets the coward, the killer, the hunter and the two combined players play
the 300 development levels and prints what each one does and how spread their
treasures are.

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
