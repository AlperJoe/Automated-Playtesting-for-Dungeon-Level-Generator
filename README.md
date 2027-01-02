# Automated-Playtesting-for-Dungeon-Level-Generator

![Vanguard: level 233 with the VANGUARD tab open](docs/screenshots/level-vanguard.png)

Vanguard, the Unity version of the tool, on level 233. The Scout, Rosa and Greta reach the exit; Bruno, the killer, dies on the way, and his report and his way are shown on the map.

This project uses [LevelScript](https://github.com/enci/levelscript) by Bojan Endrovski (MIT License). It is included as a submodule in `external/levelscript`.

The MiniDungeons levels in `levels/minidungeons` come from [sentientdesigns/minidungeons](https://github.com/sentientdesigns/minidungeons) (LGPL). See `levels/minidungeons/SOURCE.md`.

## Screenshots

![The start screen](docs/screenshots/start-screen.png)

The start screen, with one poster card per game.

![GAME RULES on level 233](docs/screenshots/level-rules.png)

The same level with the GAME RULES tab open.

![WATCH on level 233](docs/screenshots/watch.png)

WATCH halfway through Greta's run, with the tiles she has walked as dots.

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

1. Clone the repository with its submodule: `git clone --recurse-submodules https://github.com/AlperJoe/automated-playtesting-for-dungeon-level-generator.git`. Without the submodule the bridge cannot be built, and Unity reports that `ls_bridge` is missing.
2. Close Unity, then run `.\build.cmd test` once. It builds `ls_bridge.dll` (LevelScript as a library) and copies it into `unity\Assets\Plugins\x86_64`.
3. In Unity Hub, choose Projects, then Add, then "Add project from disk", and pick the `unity` folder of this repository.
4. Open the project and choose Tools > Vanguard.

On a Mac:

1. Install the build tools once: `xcode-select --install`, then `brew install cmake`.
2. Clone the repository with its submodule: `git clone --recurse-submodules https://github.com/AlperJoe/automated-playtesting-for-dungeon-level-generator.git`
3. Close Unity, then run `./build.sh` in the repository folder. It builds `libls_bridge.dylib` for Apple silicon and Intel Macs and copies it into `unity/Assets/Plugins/macOS`. It builds only the bridge, so it needs no other downloads.
4. Install Unity 6.3 LTS (6000.3.29f1) in Unity Hub, add the `unity` folder as a project, open it and choose Tools > Vanguard.

Using the window:

- It fills the Unity window when it opens. A floating window takes the place of the Unity window, and a docked window is maximized (Shift+Space on its tab gives the other windows back).
- It opens on a start screen with one large poster card per game; each card shows a close-up of one of the game's levels, with the hero at the start, and fits the window's height. Click a card to open that game. The cross beside the game's name on the expedition page closes the game and goes back to all games; Esc steps back too (from the level to the expeditions, from there to all games).
- The left panel has two tabs. GAME RULES shows what the game is, all on one page: the five parts are blocks, one under the other, and each part has its own colour (the floor's slate, the hero's green, the monster's red, the treasure's gold, the exit's violet). A block has a spine in that colour on its left, as tall as the block, with the part's emblem in the middle; beside it are the part's name and the game's line for it, then one row per object with its badge (its edge in the part's colour), its name and its values as small tags under the name (DAMAGE 5–14, ×8). Every row has the same height, so the badges and names line up. Nothing opens or folds. Point at an object to light it up on the map (its tiles pulse, the tile the hero must reach gets an arrow with WAY OUT, the map lights its frame, the main character lights the start tile); its tooltip has its flavour line and description. The Goal block shows how a level is won and how it is lost. Orders the programmer keeps always on are listed with the object they belong to (the check's `RuleOf`), for example EVERYTHING REACHABLE with the map.
- The right side has two pages. The first page, headed by the game's name with the methodology's book beside it, has two posters. ONE LEVEL makes one level. ROGUELITE makes a run of 10 levels that are played one after another, and the HP carries from level to level. Click a poster to make the level. Under the posters are the RULES FOR EVERY NEW LEVEL, folded to their title; a click unfolds them and the posters get shorter. The rules are the orders a new level must pass: how many steps the shortest way from the entrance to the exit has (SHORTEST WAY TO EXIT), how many monsters the hero must fight because they stand on every way to the exit (MONSTERS YOU MUST FIGHT), and MONSTER CASES, where the designer picks whether the hero lives or dies (or any) when every monster hits its highest, 14 (the worst case). ONE LEVEL first opens PICK YOUR PLAYER: the square of the two scales, with the reference players on its axes (Otto, Brad and Bruno along the fight scale, Rosa, Chad and Greta up the treasure scale). Dragging or clicking on the square picks the player the level is made for, and the VANGUARD tab on the left shows what that player wants (the regular player's points plus each scale's part, after the bend), what it must pay on each side with bars of what that price was on the 300 development levels and two brass handles for the range, how many development levels keep the ranges, and GENERATE. When none of the tried levels fits that player, the guided change loop changes the closest one: it moves one thing at a time, and changes a monster's damage by 1 only when a price paid in HP is still out of range (see `csharp/README.md`). On the level page such a level has a side card beside the map: what the player did on the way, what it paid against what was asked, HOW IT WAS MADE (GENERATED, CHANGED · POSITIONS, CHANGED · DAMAGE or NO FIT, each change it kept with the reason, and on how many of 10 other damage rolls on the map the player still fits), its other prices, the players around the point and any deaths. In One level the VANGUARD tab then lists Albert the Scout and that player. BACK on the level page goes back to the square (see `csharp/README.md` for the goal itself). Each rule says in one sentence what it does. A rule with a lower and an upper end is one range with a slider with two handles (ALLOWED 14 – 34). Each handle only offers values that still find a level while the other handle stays at its default: each end was measured from 100 level numbers, and a value is offered when the tool finds a level for at least 70 of them (see `csharp/README.md`). The defaults are the paper levels' ranges, 14 to 34 steps and 0 to 4 monsters. So AT LEAST for the shortest way goes up to 29 (30 finds a level only half the time) and AT MOST down to 14; for the monsters you must fight, AT LEAST goes up to 4. A handle stops there even though the slider goes on, because the slider also holds the other handle's values. Moving both handles close together can still find nothing; then the pop-up below says so. The best case (every monster hits 5) and the average case (9) are not offered: with them the hero always lived in the levels the tool makes, and DIES never found a level. The rules act on the next level that is made (a poster, a new number or G), never on the level already on the map; the tool tries level numbers one after another until a level keeps them all, and when none does within the tries a pop-up says NO LEVEL FOUND, with why, and offers TRY AGAIN (new numbers) or CHANGE THE RULES. RESET RULES puts them back. The walls (54 to 76, like the paper levels) and everything reachable are fixed and listed under GAME RULES; the hero can survive (with damage rolled like the game) is fixed too, and the Scout's report shows it.
- The book beside the game's name on the expedition page opens the build log inside the window: every research decision behind the tool in the order it was built, in fourteen stages and a future work section, each with its motivation and its decisions with their reasons, with the Scout and the agents and where each agent stands on its axis. BACK or Esc closes it. `docs/almanac/log.html` is the same build log as one page for a browser. `docs/almanac/index.html` is the methodology, the draft of the thesis's Chapter 3 from December 2026, which presents the same work by research question (the folder keeps the methodology's first name, the almanac). Notes on it mark what changed after the draft; stages 12 to 14 of the build log hold those decisions. Both are built with `python3 docs/almanac/build.py`.
- The second page shows the level: its name, and under it its number (for example THE DROWNED VAULT #42), a small GO button that makes the level of a number typed in the box (Enter or a click elsewhere does the same), and a small patch for the expedition (ONE LEVEL or ROGUELITE); on the right two square buttons, BACK (to the posters and the rules) and PLAY IN UNITY, and a big PLAY in red, with soft fog drifting out from behind it and a thin red frame that grows out of it and fades every few seconds. The fog and the frame only move, grow and fade, so nothing is drawn again while they play. The map takes the rest of the page. When no level kept every rule within the tries, the page says so. Point at a thing on the map to see its name and its flavour line. The same number always gives the same level, so you can type a number to get a level back. G makes another level. In Roguelite, a row of floor tiles under the name picks which level of the run the map shows. A run never shows NO LEVEL FOUND: when no level number for a floor keeps every rule within the tries, the run keeps that floor's first level, which breaks a rule. Such a floor has a brass crack on its tile, and while it is on the map the map shows the broken rule in brass: the frame lights up, the rule's path is drawn as brass dots (the shortest way, or the way with the fewest monsters), and the monsters that matter get a red outline (the ones on that way, or all of them when the hero has no way through). Near the end of a slider many floors can break a rule: in 4 runs with AT LEAST 29 steps, 17 of 40 floors did.
- The VANGUARD tab is the group that goes in before any player: Albert the Scout and the players on the game's scales. In One level with a player picked on the square, the row has the Scout and that player. In Roguelite, which makes its run without the square goal, the row of mini buttons at the top has three members: the Scout, the FIGHT scale (it opens at Bruno, the KILLER) and the TREASURE scale (it opens at Greta, the HUNTER). Each button shows the member's face and role, with a green bottom edge when its game reaches the exit and a red one when it dies; a scale's button also has a thin strip in the scale's colours with a tick where its player stands. A click opens that member's report. Every report has the same parts: the portrait with a stamp on it (SURVIVED, DIED or STUCK) and the name plate; the HP left at the exit with a bar and the steps of its way (ALBERT'S WAY, ROSA'S WAY), which flash when they change, and pointing at the steps shows the way on the map; ON THE WAY, what it took out of what the level has (monsters, treasure, potions); and WATCH, which plays the level inside the window: the Scout walks his way, an agent chooses as it goes, one step at a time, and the tiles it has walked stay on the board as small dots; Space pauses, R restarts and Esc goes back. The Scout's way is the safest one the solver finds; the agents choose as their personas (see `csharp/README.md`). MONSTER DAMAGE picks how damage is counted for all of them and for WATCH: RANDOM (each monster's damage rolled once when the level starts, like the game; the default), BEST CASE (5), AVERAGE CASE (9) or WORST CASE (14). Picking one never makes a new level. A scale's report has the scale under the name plate, on a plate of its own: a bar of 20 segments in the scale's colours, with a short line in each reference player's colour leading to its name. The fight scale has Otto the coward at 0, Brad the regular player at 50 and Bruno the killer at 100; the treasure scale has Rosa the runner at 0, Chad the regular player at 50 and Greta the hunter at 100. Drag or click the bar, or click a name, to pick a point in steps of 5: the segments from 50 to the handle light up, the handle shows the player's face, and the portrait and the name plate follow. The player at that point plays the level when the handle is let go, and the whole report and WATCH are then about that player. Its name is the reference player's (OTTO, BRAD, BRUNO) or the scale and the point (FIGHT 75), and between two reference players the faces are split where the player stands. The handle is bent, so that every step of 5 changes the play about as much (methodology stage 09). The i beside the name opens a card with the scale's reference players. The coward's and the regular player's portraits are stand-ins for now. In Roguelite the Scout's report adds the HP after each floor, and the agents play only the floor on the map, from full HP. The survival rule always counts damage like the game, so every level the tool makes can be left alive.
- Edit > Undo (Ctrl+Z) and Redo (Ctrl+Y) undo and redo value changes.
- PLAY plays the level (or the run, from level 1) inside the Vanguard window. The window becomes a game screen: the board takes the space, and because it is square the HUD is one column on its left: the game, the level (in a run, which level of how many, very large: 3 OF 10), the stats, the turn and QUIT; the keys are at the bottom. The board has no red shadow while playing, so nothing but the board draws the eye. Move with the arrow keys or W, A, S, D, and press R to restart. In a run, the HP carries to the next level, and dying ends the run. At the end a stamp says WON or DIED (RUN COMPLETE or RUN OVER in a run), and two buttons of the same kind follow: BACK (bone) goes back to the level page and PLAY AGAIN (green) starts again. QUIT goes away at the end, so only one button leads back. Esc leaves the game at any time.
- PLAY IN UNITY plays the same game in Unity's Game view, with the same rules. It is the same as Unity's own Play button. While the game runs, the Game view fills the Unity window. The HUD is laid out as in the window: one panel on the left of the board with the names, the level and the stats, and the keys in a band at the bottom, so nothing covers the board. The board has no red shadow there either. A small window with one big red STOP stays at the top right, so the game stays in view. A Vanguard in a window of its own closes for the game and opens again after it with the same level and view; a Vanguard docked in the Unity window, which the Game view covers, stays where it is. Both get the STOP window. When the game ends, STOP becomes DONE, green after a win and red after a loss. After STOP, the Game view goes back to its place and Vanguard fills the Unity window again. The window keeps your values when Play starts and ends, and when Unity reloads scripts.

Unity keeps `ls_bridge.dll` locked while it is open. After a change to the C++ code, close Unity before running `build.cmd`, or the old DLL stays in the project. Changes to the generator scripts in `scripts` need no rebuild; the window reloads a script when its file changes.

Where the Unity version lives:

- `src/bridge`: `ls_bridge`, a plain C interface to LevelScript that C# can call. `bridge_tests` checks that it gives the same levels as the C++ tool.
- `csharp/Playtester.Core`: the core in C# (parts 1 to 4, the game definitions and the agents in `Agents`), a port of `src/core` and `src/games`. Unity reads it as a local package; it has no Unity code. See `csharp/README.md` for its tests.
- `unity`: the Unity project with the editor window (part 5) in `Assets/Playtester/Editor`, its pictures in `Assets/Playtester/Editor/Art`, the game that runs in the Game view in `Assets/Playtester/Runtime`, and the fonts in `Assets/Playtester/Resources/VanguardFonts`.

The C++ core in `src/core` is kept as the reference: the C# tests compare their results with numbers measured on it. Four things exist only in the C# core: Random as the game plays it (damage rolled once per level), the best case, the level names and the agents with their personas. Average case and worst case are the C++ tool's Average and Worst case and give the same numbers.

Credits for the Unity version: the fonts Big Shoulders and Big Shoulders Stencil come from Google Fonts under the SIL Open Font License (see `unity/Assets/Playtester/Resources/VanguardFonts/OFL.txt`), and Inter, used for small sentences, is under the same licence (`OFL-Inter.txt`). The Scout's portrait, the agents' portraits (sources in `art/portraits`), the five emblems, the poster pictures, the halftone tiles and the pictures of the MiniDungeons things (sources in `art/icons`) were drawn for this project.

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
