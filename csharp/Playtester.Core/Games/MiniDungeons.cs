// A game definition: MiniDungeons, from Liapis, Holmgard, Yannakakis and
// Togelius (2015), "Procedural Personas as Critics for Dungeon Generation".
//
// The rules follow the paper and the game code of the MiniDungeons 1
// repository (github.com/sentientdesigns/minidungeons): the hero starts with
// 40 HP, a monster deals 5 to 14 damage and dies, a potion heals 10 up to
// 40, a treasure adds 1. The symbols are the characters of that repository's
// level files. The generator limits come from measuring its 11 levels.
// The names of the hero, the monster, the treasure and the potion are this
// tool's own; the paper calls them hero, monster, treasure and potion.
//
// The game's core rules are fixed here: the designer sees them but cannot
// change them, because changing them would make a different game. The map
// size, the hero's HP, the damage, the healing, the treasure value and how many
// monsters, treasures and potions a level has are such rules. The designer
// changes the walls and the goals (the checks). The C++ definition in
// src/games/minidungeons.cpp is the frozen first version and still lets the
// designer change the rules; the values themselves are the same.

using System.Collections.Generic;
using static Playtester.Core.Def;

namespace Playtester.Core.Games
{
    // Every game the tool knows (C++: all_games()).
    public static class GameList
    {
        public static List<GameDefinition> All()
        {
            return new List<GameDefinition> { MiniDungeons.Create() };
        }
    }

    public static class MiniDungeons
    {
        public static GameDefinition Create()
        {
            var g = new GameDefinition
            {
                Id = "minidungeons",
                Name = "MiniDungeons",
                Description = "A turn-based dungeon on a small grid. The hero walks from the entrance " +
                              "to the exit, fighting monsters, collecting treasure and drinking potions.",
                Tagline = "Twelve by twelve. Eight monsters. One exit.",
                PartLines =
                {
                    [Category.Environment] = "Walls and two doors.",
                    [Category.MainCharacter] = "One warrior walks alone.",
                    [Category.Threat] = "Enemies that take you down.",
                    [Category.Supplement] = "Something to grab.",
                    [Category.Goal] = "Reach the exit alive.",
                },
            };

            // ── Environment ─────────────────────────────────────────────────
            var map = new ObjectDef
            {
                Id = "map",
                Name = "Map",
                Flavor = "Twelve by twelve, every time.",
                Description = "Every level is 12 by 12 tiles.",
                Category = Category.Environment,
                Properties =
                {
                    Fixed(Bound(Number("width", "Width", 12, 8, 20,
                                       "Tiles from left to right."), "map_width")),
                    Fixed(Bound(Number("height", "Height", 12, 8, 20,
                                       "Tiles from top to bottom."), "map_height")),
                },
            };

            var floor = new ObjectDef
            {
                Id = "floor",
                Name = "Floor",
                Flavor = "Cold, damp, walkable.",
                Description = "An empty tile the hero can walk on.",
                Category = Category.Environment,
                Layer = Layer.Ground,
                Symbol = '.',
                Look = new Look(0x363E54, Shape.Fill),
                DefaultGround = true,
                GeneratorTags = { "level.floor" },
            };

            var wall = new ObjectDef
            {
                Id = "wall",
                Name = "Wall",
                Flavor = "Solid stone. No way through.",
                Description = "Blocks movement.",
                Category = Category.Environment,
                Layer = Layer.Ground,
                Symbol = '#',
                Look = new Look(0x0D1018, Shape.Fill),
                Blocks = true,
                GeneratorTags = { "level.wall" },
                Placement =
                {
                    Fixed(Bound(AmountRange("count", "Walls", 54, 76, 0, 200,
                                      "How many walls a new level has. The paper levels have 54 to 76."),
                          "walls")),
                },
            };

            var entrance = new ObjectDef
            {
                Id = "entrance",
                Name = "Entrance",
                Flavor = "Where every run begins.",
                Description = "The hero starts here.",
                Category = Category.Environment,
                Layer = Layer.Thing,
                Symbol = 'E',
                Look = new Look(0x7CC576, Shape.Circle, "entrance"),
                HeroStart = true,
                GeneratorTags = { "entities.entrance" },
                Placement = { Fixed(Number("count", "Count", 1, 1, 1, "A level has one entrance.")) },
            };

            var exit = new ObjectDef
            {
                Id = "exit",
                Name = "Exit",
                Flavor = "Reach it alive.",
                Description = "Reaching it wins the level.",
                Category = Category.Environment,
                Layer = Layer.Thing,
                Symbol = 'X',
                Look = new Look(0xB392F0, Shape.Diamond, "exit"),
                GeneratorTags = { "entities.exit" },
                Placement = { Fixed(Number("count", "Count", 1, 1, 1, "A level has one exit.")) },
            };

            // ── Main character ──────────────────────────────────────────────
            var hero = new ObjectDef
            {
                Id = "hero",
                Name = "Kane the Warrior",
                Flavor = "Forty HP and a stubborn heart.",
                Description = "Moves one tile per turn.",
                Category = Category.MainCharacter,
                Look = new Look(0xA8F0A0, Shape.Circle, "hero"),
                Properties =
                {
                    Fixed(Number("hp", "Start HP", 40, 1, 100,
                                 "The hero dies at 0 HP.")),
                    Fixed(Number("max_hp", "Max HP", 40, 1, 100,
                                 "Potions never heal above this.")),
                    Fixed(Choice("moves", "Movement", new[] { "1 tile, 4 directions" }, 0,
                                 "One tile up, down, left or right.")),
                },
            };

            // ── Threat ──────────────────────────────────────────────────────
            var monster = new ObjectDef
            {
                Id = "monster",
                Name = "Aaron the Toxic Personality",
                Flavor = "Hits once. Falls after.",
                Description = "Hits once when stepped on, then dies.",
                Category = Category.Threat,
                Layer = Layer.Thing,
                Symbol = 'm',
                Look = new Look(0xE5534B, Shape.Triangle, "monster"),
                GeneratorTags = { "entities.monster" },
                Properties =
                {
                    Fixed(AmountRange("damage", "Damage", 5, 14, 0, 40,
                                      "Each monster deals 5 to 14 damage once.")),
                },
                Behaviors = { new Behavior(Trigger.OnEnter, ChangeStat("hp", "damage", -1), RemoveSelf()) },
                Placement =
                {
                    // Only map9 of the paper levels has 7.
                    Fixed(Bound(Number("count", "Count", 8, 0, 20,
                                       "Every level has 8 monsters."), "monsters")),
                },
            };

            // ── Supplement / items ──────────────────────────────────────────
            var treasure = new ObjectDef
            {
                Id = "treasure",
                Name = "Regular Treasure",
                Flavor = "Probably money in it.",
                Description = "Only raises the treasure count.",
                Category = Category.Supplement,
                Layer = Layer.Thing,
                Symbol = 'r',
                Look = new Look(0xF2C14E, Shape.Square, "treasure"),
                GeneratorTags = { "entities.treasure" },
                Properties = { Fixed(Number("value", "Value", 1, 1, 1, "Each treasure adds 1.")) },
                Behaviors = { new Behavior(Trigger.OnEnter, ChangeStat("treasures", "value"), RemoveSelf()) },
                Placement =
                {
                    Fixed(Bound(Number("count", "Count", 7, 0, 20,
                                       "Every level has 7 treasures."), "treasures")),
                },
            };

            var potion = new ObjectDef
            {
                Id = "potion",
                Name = "Heal Potion",
                Flavor = "Ten HP back. Never past forty.",
                Description = "Heals when stepped on, up to Max HP.",
                Category = Category.Supplement,
                Layer = Layer.Thing,
                Symbol = 'p',
                Look = new Look(0x5CC8E6, Shape.Circle, "potion"),
                GeneratorTags = { "entities.potion" },
                Properties =
                {
                    Fixed(Number("heal", "Heal", 10, 0, 40,
                                 "A potion heals 10 HP.")),
                },
                Behaviors = { new Behavior(Trigger.OnEnter, ChangeStat("hp", "heal"), RemoveSelf()) },
                Placement =
                {
                    Fixed(Bound(Number("count", "Count", 4, 0, 20,
                                       "Every level has 4 potions."), "potions")),
                },
            };

            g.Objects = new List<ObjectDef> { map, floor, wall, entrance, exit, hero, monster, treasure, potion };

            g.Stats = new List<Stat>
            {
                new Stat("hp", "HP", "hero", "hp", "max_hp"),
                new Stat("max_hp", "Max HP", "hero", "max_hp", ""),
                new Stat("treasures", "Treasures", "", "", "") { One = "Treasure" },
            };

            // ── Goal ────────────────────────────────────────────────────────
            g.Goal.Win.Add(new Condition(ConditionKind.OnObject, "exit", "", 0, "The hero reaches the exit."));
            g.Goal.Lose.Add(new Condition(ConditionKind.StatAtMost, "", "hp", 0, "The hero's HP drops to 0."));

            var connectivity = new Check
            {
                Id = "connectivity",
                Label = "Everything reachable",
                Help = "Every thing can be reached from the entrance.",
                Hint = "Use fewer walls.",
                Kind = CheckKind.Connectivity,
                Settings = { Fixed(Toggle("enabled", "On", true, "Always on.")) },
                RuleOf = "map",
            };

            var distance = new Check
            {
                Id = "distance",
                Label = "Shortest way to exit",
                Help = "A new level's exit is this many steps from the entrance, on the shortest way.",   // 14 to 34 in the paper levels
                Hint = "Lower the minimum, or change the walls.",
                Kind = CheckKind.Distance,
                Settings =
                {
                    // The defaults are the paper levels' range, 14 to 34. Each
                    // handle only offers values that still find a level from at
                    // least 70 of 100 level numbers while the other handle stays
                    // at its default (measured with Playtester.Tests
                    // --calibrate): at least 29 finds one 73% of the time, 30
                    // only 50%; at most 14 finds one 71% of the time. The other
                    // ends (12 and 34) are no limit: the generator made shortest
                    // ways of 12 to 31 steps.
                    Toggle("enabled", "On", true),
                    Number("min", "At least", 14, 12, 29, "Fewest steps on the shortest way."),
                    Number("max", "At most", 34, 14, 34, "Most steps on the shortest way."),
                },
            };

            var threats = new Check
            {
                Id = "threats_on_way",
                Label = "Monsters you must fight",
                Help = "Some monsters stand on every way to the exit, so the hero has to fight them. A new level has this many of them.",   // 0 to 4 in the paper levels
                Hint = "Widen the range, or change the walls.",
                Kind = CheckKind.ThreatsOnWay,
                Settings =
                {
                    // The defaults are the paper levels' range, 0 to 4. Measured
                    // like the shortest way: at least 4 (with at most 4) finds a
                    // level 96% of the time, and at least 5 cannot be picked
                    // because the generator rarely makes it (58% with no upper
                    // end). At most 0 always finds one. At most 6 is no limit.
                    Toggle("enabled", "On", false),
                    Number("min", "At least", 0, 0, 4, "Fewest monsters the hero must fight."),
                    Number("max", "At most", 4, 0, 6, "Most monsters the hero must fight."),
                },
            };

            var survival = new Check
            {
                Id = "survival",
                Label = "Hero can survive to the exit",
                Help = "A new level can be left alive, with damage rolled like the game.",   // the solver tries every way, with potions
                Hint = "Change the walls.",
                Kind = CheckKind.Survival,
                Settings =
                {
                    // Always on: every level the tool makes can be left alive.
                    Fixed(Toggle("enabled", "On", true, "Always on.")),
                    // The order counts monster damage like the real game: each
                    // monster's damage is rolled once when the level starts.
                    // So it is fixed. The tool's Scout can look at the same level
                    // with the other ways of counting (best case 5, average case
                    // 9, worst case 14) without making a new level. With the
                    // worst case, one of the 11 paper levels (map8) cannot be
                    // survived.
                    Fixed(OptionHelp(Choice("random", "Monster damage",
                                            new[] { "Random", "Best case", "Average case", "Worst case" }, 0,
                                            "How monster damage is counted."),
                                     "Each monster's damage is rolled once, like the game.",
                                     "Every monster hits its lowest.",
                                     "Every monster hits its average.",
                                     "Every monster hits its highest.")),
                },
            };

            // How a new level goes with weaker or stronger monsters: the
            // hero lives or dies as the designer asks with the best case (every
            // monster hits 5), the average case (9) and the worst case (14).
            // For example best case lives and worst case dies gives levels that
            // are hard but fair. Any leaves a case out.
            var cases = new Check
            {
                Id = "cases",
                Label = "Monster cases",
                Help = "Whether the hero lives or dies when every monster hits its highest, 14. Any leaves it out.",
                Hint = "Set the case to Any, or try again.",
                Kind = CheckKind.Cases,
                Settings =
                {
                    // The check also knows the best case (every monster hits
                    // 5) and the average case (9), but they are not offered:
                    // measured from 100 level numbers, "dies" never found a
                    // level in either, and "lives" holds for every level the
                    // tool makes, because a level must be survivable with
                    // damage rolled like the game. With the worst case, "dies"
                    // finds a level 83% of the time and "lives" always does.
                    Choice("worst", "Worst case", new[] { "Any", "Lives", "Dies" }, 0, "Every monster hits its highest, 14."),
                },
            };

            // The designer's fight rule (Almanac 7.1 to 7.3): the two ends of the
            // fight scale play every new level once. The killer must find that
            // many extra fights and reach the exit, and the coward must reach
            // it with HP to spare. An extra fight is one beyond the fewest the
            // hero must fight on any way to the exit.
            //
            // The coward keeps 30 of its 40 HP, three quarters, unless the
            // designer says otherwise. Measured on 300 levels: with 20 the
            // coward removed 9 levels and said almost nothing, with 30 it
            // removes 66. The coward's HP at the exit falls with the fights
            // the hero must fight (40.0 on average with none, 31.0 with three,
            // 25.7 with four), so it mostly removes levels that force fights.
            //
            // The limits are measured like the others (csharp/README.md): a
            // number is offered when 50 tries find a level at least 70% of the
            // time. With the coward at 30, "at most" 3 finds one in 96% of
            // searches and "at most" 2 in 57%, so "at most" starts at 3. "At
            // least" 8 finds one in 91% (Almanac 7.1).
            var fights = new Check
            {
                Id = "fights",
                Label = "Monsters for a monster killer",
                Help = "The killer finds this many extra fights and reaches the exit. The coward reaches it too, " +
                       "with HP to spare. An extra fight is a fight beyond the fewest needed to reach the exit.",
                Hint = "Widen the range of extra fights, or let the coward keep less HP.",
                Kind = CheckKind.SpectrumEnds,
                Spectrum = "fight",
                TopMeasure = "extra_threats", TopUnit = "extra fight|extra fights",
                BottomMeasure = "stat_left", BottomUnit = "HP|HP",
                NeedsAgents = true,
                Settings =
                {
                    Toggle("enabled", "On", false),
                    Number("min", "At least", 3, 0, 8, "Fewest extra fights the killer finds."),
                    Number("max", "At most", 5, 3, 8, "Most extra fights the killer finds."),
                    Quiet(Number("keep", "Coward keeps", 30, 0, 40, "HP the coward still has at the exit, of its 40.")),
                },
            };

            // The designer's treasure rule (Methodology stage 10): the two ends
            // of the treasure scale play every new level once. The hunter must
            // walk that many extra steps for treasure and reach the exit, and
            // the runner's way must pass at most one treasure, so treasure is
            // a choice and not something on the way. An extra step is a step
            // beyond the shortest way to the exit.
            //
            // Measured on 300 levels: the hunter's extra steps run from 10 to
            // 98, and half of the levels give 34 to 60. The runner's way passes
            // at most one treasure in 206 of them. A treasure count would not
            // work as a target, because the hunter takes 6 or 7 treasures in 9
            // of 10 levels.
            //
            // The limits are measured like the others (70% of searches of 50
            // tries, with the runner at one treasure): "at least" goes up to 80
            // (85%; 85 finds a level in 69%), and "at most" starts at 25 (74%;
            // 20 finds one in 28%).
            var detour = new Check
            {
                Id = "treasure_detour",
                Label = "Treasure worth a detour",
                Help = "The hunter walks this many extra steps for treasure and reaches the exit. The runner's way " +
                       "passes little treasure, so treasure is a choice. An extra step is a step beyond the shortest way to the exit.",
                Hint = "Widen the range of extra steps, or let the runner's way pass more treasure.",
                Kind = CheckKind.SpectrumEnds,
                Spectrum = "treasure",
                TopMeasure = "extra_steps", TopUnit = "extra step|extra steps",
                BottomMeasure = "taken:treasure", BottomUnit = "treasure|treasures", BottomAtMost = true,
                NeedsAgents = true,
                Settings =
                {
                    Toggle("enabled", "On", false),
                    Number("min", "At least", 30, 0, 80, "Fewest extra steps the hunter walks for treasure."),
                    Number("max", "At most", 60, 25, 100, "Most extra steps the hunter walks for treasure."),
                    Quiet(Number("keep", "Runner's treasures", 1, 0, 7, "Most treasures on the runner's way, so treasure stays a choice.")),
                },
            };

            // The designer's rule for treasure that stays open to every kind
            // of fighter (Methodology 3.5.5). It is the example goal of
            // Chapter 2 (2.5.2): collecting treasure stays possible both for a
            // player who avoids fights and for one who seeks them. Two players
            // who mix the two scales play every new level once: the
            // treasure-loving coward (fight 0, treasure 100) and the
            // treasure-loving killer (fight 100, treasure 100). Both must reach
            // the exit and take at least this many treasures.
            //
            // Measured on 300 levels: the treasure-loving coward takes fewer
            // treasures than the treasure-loving killer in 195 of them, and its
            // count spreads (7 in 88 levels, 6 in 89, 5 in 74, 4 or fewer in
            // 49), so a treasure count works here, unlike for the hunter. Both
            // reach the exit with at least 6 treasures in 169 of the 300
            // levels, so 6 is the default.
            //
            // The limits are measured like the others (70% of searches of 50
            // tries, Playtester.Tests --limits): every value from 1 to 7 finds
            // a level in all 100 searches, so the slider offers them all.
            var treasureForAll = new Check
            {
                Id = "treasure_for_all",
                Label = "Treasure for cowards and killers",
                Help = "A treasure-loving coward and a treasure-loving killer both reach the exit and take at least " +
                       "this many treasures, so treasure is open to players who avoid fights and to players who seek them.",
                Hint = "Ask for fewer treasures, or try again.",
                Kind = CheckKind.Players,
                NeedsAgents = true,
                Players =
                {
                    new PlayerGoal { Name = "treasure-loving coward", Scales = { "fight", "treasure" }, Handles = { 0, 100 },
                                     Measure = "taken:treasure", Unit = "treasure|treasures", MinSetting = "min" },
                    new PlayerGoal { Name = "treasure-loving killer", Scales = { "fight", "treasure" }, Handles = { 100, 100 },
                                     Measure = "taken:treasure", Unit = "treasure|treasures", MinSetting = "min" },
                },
                Settings =
                {
                    Toggle("enabled", "On", false),
                    Number("min", "At least", 6, 1, 7, "Fewest treasures each of the two players takes."),
                },
            };

            // The designer's close call (Methodology 3.5.6): the killer gets
            // through, but only just. It must reach the exit with HP in the
            // range, 1 to 5 by default. A close call is a win with very little
            // HP left (Fernandes et al. 2021). Measured on 300 levels: the
            // killer reaches the exit with 1 to 5 HP in 87 of them, with 6 to
            // 10 in 116, and dies in 8.
            //
            // The limits are measured like the others (Playtester.Tests
            // --limits): with one end moved at a time, every value finds a
            // level in at least 82% of searches (1 to 1 is the hardest), so
            // the slider offers every value. The killer's HP depends on the
            // damage roll: a level kept with 1 to 5 holds on 3.3 of 10 other
            // rolls on average (Playtester.Tests --settings).
            var closeCall = new Check
            {
                Id = "close_call",
                Label = "A close call for the killer",
                Help = "The killer reaches the exit with this much HP left, so it gets through, but only just.",
                Hint = "Widen the range of HP, or try again.",
                Kind = CheckKind.Players,
                NeedsAgents = true,
                Players =
                {
                    new PlayerGoal { Name = "Monster Killer", Persona = "killer",
                                     Measure = "stat_left", Unit = "HP|HP", MinSetting = "min", MaxSetting = "max" },
                },
                Settings =
                {
                    Toggle("enabled", "On", false),
                    Number("min", "At least", 1, 1, 40, "Least HP the killer has at the exit."),
                    Number("max", "At most", 5, 1, 40, "Most HP the killer has at the exit."),
                },
            };

            // The numbers measured for the four rules that play agents, and
            // their limits, are from before 29 December, when the killer
            // expected 13 damage and the runner 11. They were not measured
            // again since every persona expects 14.
            g.Goal.Checks = new List<Check> { connectivity, distance, threats, survival, cases, fights, detour, treasureForAll, closeCall };

            // ── Personas ────────────────────────────────────────────────────
            // Every persona starts from one neutral player: it loses 0.01 a
            // step and gets 0.5 for the exit (the Exit persona of Holmgård et
            // al. 2014, Table I). Dying costs 10, more than anything a level
            // can give, so no persona trades its life for points; Holmgård et
            // al. (2018) give every persona a death penalty too. Each persona
            // then moves one weight to one end of an axis:
            //   - treasure: the runner and the hunter, the two ends of the
            //     treasure spectrum below;
            //   - fight: the coward and the killer, the two ends of the fight
            //     spectrum below.
            // On its own, hurry changes almost nothing: a player who wants
            // nothing else already takes the shortest way. Potions have no
            // weight, but every persona gets 0.003 for each HP left at the
            // exit, so HP is worth keeping. A potion's 10 HP is then worth
            // 0.03: more than a detour of one tile (2 steps, 0.02) for the
            // base, less than that detour for the runner (0.06), so a hurt
            // persona takes a potion next to its way and the runner keeps
            // its hurry. A fight costs the runner (14 HP assumed, 0.042)
            // less than 2 steps, so it cuts through. This weight is not in
            // the papers. Every persona assumes the worst damage (Risk 1: 14)
            // for monsters it has not fought, and plans two targets ahead.
            // The damage assumed is how a player decides under hidden
            // information. It is the same for all of them and not a wish, so
            // no scale moves it, and a death means that the level left the
            // persona's wish no safe choice.
            //
            // The fight spectrum describes how a player feels about
            // monsters, from fear (0, the coward) through none (50, the
            // regular player) to desire (100, the killer). Each reference
            // was built from that purpose (see the week 5 decision log):
            //   - The coward fears monsters. It avoids every fight it can
            //     (-0.1 a fight, where a stronger dislike changes nothing
            //     more), goes to heal when hurt (0.05 an HP left, where HP at
            //     the exit stops rising) and keeps away from them (-0.3 for
            //     each step beside one, just before it would start to fight
            //     monsters to clear its way).
            //   - The regular player has no wish about monsters at all: it
            //     is the neutral base. It fights what is on its way when a
            //     way around costs more than the fight.
            //   - The killer seeks monsters. It gets 0.75 a kill, where more
            //     changes nothing.
            // The treasure spectrum describes how far a player goes out of
            // its way, from hurry (0, the runner) through none (50, the
            // regular player) to desire for treasure (100, the hunter).
            // Measured on 300 generated levels (10 December, the runner again on
            // 29 December):
            //   - The runner wants the exit. Hurry stops changing anything at
            //     -0.03 a step (-0.03 to -0.3 give the same games): it skips
            //     the potion detours the regular player takes. It
            //     walks another way than the regular player in 45 of 300
            //     levels (0.4 fewer steps, 1.13 potions instead of 1.27).
            //   - The hunter gets 0.75 a treasure, where more changes
            //     nothing (0.75, 1, 2 and 4 give the same games), like the
            //     killer's 0.75 a kill.
            // On these levels the regular player already walks the shortest
            // way, so the half from 0 to 50 changes little. Most of the
            // change in treasure comes between 50 and 60 (1.10 treasures a
            // game at 50, 6.17 at 60, 6.85 at 100).
            // Only the player at the top of each spectrum is switched on (the
            // killer, the hunter). The others are switched off (Active =
            // false): the tool does not show or play them on their own, and
            // the designer reaches them by moving that spectrum's handle (the
            // coward and the runner at 0, the regular player at 50).
            g.Personas = new List<Persona>
            {
                new Persona
                {
                    Id = "runner", Name = "Shortcut Runner", Nickname = "Rosa",
                    Description = "Wants the exit in as few steps as possible.",
                    Active = false,
                    Step = -0.03, Death = -10, Win = 0.5, HpLeft = 0.003, Depth = 2, Risk = 1,
                },
                new Persona
                {
                    Id = "coward", Name = "Coward", Nickname = "Otto",
                    Description = "Fears monsters. Avoids fights, keeps away from monsters and heals when hurt.",
                    Active = false,
                    Step = -0.01, Death = -10, Win = 0.5, HpLeft = 0.05, NearThreat = -0.3, Depth = 2, Risk = 1,
                    Takes = { new ObjectWeight("monster", -0.1) },
                },
                new Persona
                {
                    Id = "regular", Name = "Regular Player",
                    Description = "Has no wish about monsters. Fights what is on its way.",
                    Active = false,
                    Step = -0.01, Death = -10, Win = 0.5, HpLeft = 0.003, Depth = 2, Risk = 1,
                },
                new Persona
                {
                    Id = "killer", Name = "Monster Killer", Nickname = "Bruno",
                    Description = "Wants to kill monsters, and drinks potions to keep fighting.",
                    Step = -0.01, Death = -10, Win = 0.5, HpLeft = 0.003, Depth = 2, Risk = 1,
                    Takes = { new ObjectWeight("monster", 0.75) },
                },
                new Persona
                {
                    Id = "hunter", Name = "Treasure Hunter", Nickname = "Greta",
                    Description = "Wants every treasure it can reach.",
                    Step = -0.01, Death = -10, Win = 0.5, HpLeft = 0.003, Depth = 2, Risk = 1,
                    Takes = { new ObjectWeight("treasure", 0.75) },
                },
            };

            g.Spectra = new List<Spectrum>
            {
                new Spectrum
                {
                    Id = "fight", Name = "Fight", LowName = "Coward", HighName = "Monster Killer",
                    Description = "How a player feels about monsters: fear, none, or desire.",
                    LowMeasure = "stat_left", HighMeasure = "extra_threats",
                    LowColor = 0x3FA592, HighColor = 0xC8352B,   // calm green-blue for fear, blood red for desire
                    // Measured on 300 levels (Playtester.Tests --scales): each
                    // step of 5 of the handle changes the HP at the exit by
                    // about 0.5 below 50 and the extra fights by about 0.5
                    // above it. Straight, 84% of the change in fights came by 70.
                    Bend = { 0, 17.65, 28.13, 34.04, 36.16, 40.43, 42.55, 44.68, 47.05, 48.93, 50,
                             53.46, 54.13, 55.46, 56.8, 58.13, 60.8, 63.8, 67.46, 72.8, 100 },
                    Points =
                    {
                        new SpectrumPoint(0, "coward"),
                        new SpectrumPoint(50, "regular", "Brad"),
                        new SpectrumPoint(100, "killer"),
                    },
                },
                new Spectrum
                {
                    Id = "treasure", Name = "Treasure", LowName = "Shortcut Runner", HighName = "Treasure Hunter",
                    Description = "How far a player goes out of its way: not at all and in a hurry, not at all, or for every treasure.",
                    LowMeasure = "steps", HighMeasure = "taken:treasure",
                    // The low ends of both scales share one colour (the coward's
                    // and the runner's), so the low end reads the same on both.
                    LowColor = 0x3FA592, HighColor = 0xE2B33C,   // the low ends' green-blue, gold for treasure
                    // Measured the same way. Straight, 97% of the change in
                    // treasure came by 70. The play changes in jumps that no
                    // bend can split: a treasure becomes worth a detour of 2
                    // more steps about every 1.33 points above 50, and below 50
                    // the expected damage moved in whole steps, at 8.3, 25 and
                    // 41.7. So on the runner's half some steps change nothing.
                    // Both bends were measured while the killer expected 13
                    // damage and the runner 11, and not again since every
                    // persona expects 14 (29 December).
                    Bend = { 0, 8.34, 25.01, 25.01, 25.01, 37.49, 37.49, 41.66, 41.66, 41.66, 50,
                             51.34, 51.99, 52.66, 53.93, 54.66, 55.66, 57.46, 59.46, 64.07, 100 },
                    Points =
                    {
                        new SpectrumPoint(0, "runner"),
                        new SpectrumPoint(50, "regular", "Chad"),
                        new SpectrumPoint(100, "hunter"),
                    },
                },
            };

            // ── The square ──────────────────────────────────────────────────
            // The designer chooses a point on the fight scale and the treasure
            // scale. The point is a player, and it is measured by the price of
            // its wishes on the level: what it has to leave, risk or lose (the
            // decisions of 29 December). Each measure names the scale whose
            // wish it prices. A price is read against the same point with that
            // handle at 50, so only that wish differs between the two players,
            // and a point with two wishes has two counterparts. How much a
            // level contains is a map fact.
            //   - A fighter pays with HP, and has to give up fights. Both are
            //     read from its own game: the HP it has at the exit and the
            //     monsters it leaves alive.
            //   - A cautious player pays with a detour and with the treasures
            //     it leaves. The HP it keeps is what its caution buys.
            //   - A treasure lover pays with a detour and with HP.
            //   - A player in a hurry has almost no price on these levels, so
            //     its side uses two map facts instead. The treasures on the
            //     shortest way have a range, because treasure is a choice only
            //     when it does not lie on the way.
            g.Square = new PlayerSquare
            {
                Scales = { "fight", "treasure" },
                Measures =
                {
                    new PointMeasure { Id = "hp_at_exit", Label = "HP at the exit", Unit = "HP|HP", Scale = "fight", Measure = "stat_left",
                                       Sides = { ScaleSide.Above, ScaleSide.Any } },
                    new PointMeasure { Id = "monsters_left", Label = "Monsters left alive", Unit = "monster|monsters", Scale = "fight", Measure = "threats_left",
                                       Sides = { ScaleSide.Above, ScaleSide.Any } },
                    new PointMeasure { Id = "caution_steps", Label = "Steps added by caution", Unit = "step|steps", Scale = "fight", Measure = "steps_added",
                                       Sides = { ScaleSide.Below, ScaleSide.Any } },
                    new PointMeasure { Id = "treasures_left", Label = "Treasures left", Unit = "treasure|treasures", Scale = "fight", Measure = "left:treasure",
                                       Sides = { ScaleSide.Below, ScaleSide.Any } },
                    new PointMeasure { Id = "hp_kept", Label = "HP kept", Unit = "HP|HP", Scale = "fight", Measure = "stat_kept",
                                       Sides = { ScaleSide.Below, ScaleSide.Any } },
                    new PointMeasure { Id = "treasure_steps", Label = "Steps added for treasure", Unit = "step|steps", Scale = "treasure", Measure = "steps_added",
                                       Sides = { ScaleSide.Any, ScaleSide.Above } },
                    new PointMeasure { Id = "hp_given_up", Label = "HP given up", Unit = "HP|HP", Scale = "treasure", Measure = "stat_given_up",
                                       Sides = { ScaleSide.Any, ScaleSide.Above } },
                },
                Facts =
                {
                    new PointFact { Fact = "shortest_way", Label = "Length of the shortest way", Unit = "step|steps",
                                    Sides = { ScaleSide.Any, ScaleSide.Below } },
                    new PointFact { Fact = "on_shortest_way:treasure", Label = "Treasures on the shortest way", Unit = "treasure|treasures",
                                    Sides = { ScaleSide.Any, ScaleSide.Below },
                                    Range =
                                    {
                                        Number("min", "At least", 0, 0, 7, "Lowest number of treasures allowed on the shortest way."),
                                        Number("max", "At most", 1, 0, 7, "Highest number of treasures allowed on the shortest way. Every shortest way has to stay under it."),
                                    } },
                    new PointFact { Fact = "threats_on_way", Label = "Monsters you must fight", Unit = "monster|monsters" },
                },
            };

            // ── Generator and level files ───────────────────────────────────
            g.Generator.Script = "minidungeons.lvs";
            g.Generator.TryLimit = Number("tries", "Tries", 50, 1, 500,
                                          "Levels to try before giving up.");

            g.LevelDir = "minidungeons";
            for (int i = 0; i <= 10; ++i) g.LevelFiles.Add("map" + i + ".txt");
            return g;
        }
    }
}
