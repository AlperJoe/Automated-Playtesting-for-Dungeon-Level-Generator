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

            // The designer's goal (the decisions of 29 and 30 December): a
            // point on the square of the fight and the treasure scale. The
            // player at that point plays every new level, and the level is kept
            // when the player reaches the exit and pays its prices within the
            // ranges (SquareGoal). It replaces the four goals of the thesis
            // draft. It is off until the designer picks a point, and the ranges
            // stand with the square's measures below.
            var square = new Check
            {
                Id = "square",
                Label = "A player on the square",
                Help = "The player at the chosen point reaches the exit, and what its wishes cost it lies in the ranges.",
                Hint = "Widen a range, or choose another point.",
                Kind = CheckKind.Square,
                NeedsAgents = true,
                Settings =
                {
                    Toggle(SquareGoal.Enabled, "On", false),
                    Number("fight", "Fight", 50, 0, 100, "The point's place on the fight scale."),
                    Number("treasure", "Treasure", 50, 0, 100, "The point's place on the treasure scale."),
                },
            };

            g.Goal.Checks = new List<Check> { connectivity, distance, threats, survival, cases, square };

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
            // game at 50, 5.78 at 60, 6.85 at 100).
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
                    // Measured on 300 levels (Playtester.Tests --scales, 30
                    // December, every persona expecting 14): each step of 5 of
                    // the handle changes the HP at the exit by about 0.5 below
                    // 50 and the extra fights by about 0.5 above it. Straight,
                    // 85% of the change in fights came by 70.
                    Bend = { 0, 17.65, 28.13, 34.04, 36.16, 40.43, 42.55, 44.68, 47.05, 48.93, 50,
                             53.46, 54.13, 55.46, 56.8, 58.13, 60.8, 63.46, 67.2, 72.13, 100 },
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
                    // more steps about every 1.33 points above 50. The runner's
                    // half changes only 0.4 steps a game in all, most of it in
                    // one jump at 37.5, so the handles from 10 to 35 are the
                    // same player.
                    Bend = { 0, 22.49, 37.49, 37.49, 37.49, 37.49, 37.49, 37.49, 44.99, 48.74, 50,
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
            //   - A fighter pays with HP: the HP it gives up against the same
            //     point with fight at 50. Its own HP at the exit and the
            //     monsters it leaves alive are shown beside it.
            //   - A cautious player pays with a detour and with the treasures
            //     it leaves. The HP it keeps is what its caution buys.
            //   - A treasure lover pays with a detour and with HP.
            //   - A player in a hurry has almost no price on these levels, so
            //     its side uses two map facts instead. The treasures on the
            //     shortest way have a range, because treasure is a choice only
            //     when it does not lie on the way.
            // On each side one price decides whether a level is kept (CanDecide,
            // SquareGoal). A fighter's is the HP it gives up for fighting
            // (decided on 2 January): 86% of the spread of the killer's HP at
            // the exit changes with the damage roll alone on the same map, and
            // 26% of the HP it gives up against fight 50. HP kept is a gain,
            // so it never decides. The numbers
            // in the ranges below only say how far a range can go; the default
            // range of a point comes from the point table.
            g.Square = new PlayerSquare
            {
                Scales = { "fight", "treasure" },
                TableFile = "minidungeons/point-table.txt",
                Measures =
                {
                    new PointMeasure { Id = "fight_hp_given_up", Label = "HP given up for fighting", Unit = "HP|HP", Scale = "fight",
                                       Measure = "stat_given_up", Sides = { ScaleSide.Above, ScaleSide.Any }, CanDecide = true,
                                       Range = PriceRange(-40, 40) },
                    new PointMeasure { Id = "hp_at_exit", Label = "HP at the exit", Unit = "HP|HP", Scale = "fight", Measure = "stat_left",
                                       Sides = { ScaleSide.Above, ScaleSide.Any } },
                    new PointMeasure { Id = "monsters_left", Label = "Monsters left alive", Unit = "monster|monsters", Scale = "fight", Measure = "threats_left",
                                       Sides = { ScaleSide.Above, ScaleSide.Any } },
                    new PointMeasure { Id = "caution_steps", Label = "Steps added by caution", Unit = "step|steps", Scale = "fight", Measure = "steps_added",
                                       Sides = { ScaleSide.Below, ScaleSide.Any }, CanDecide = true, Range = PriceRange(-200, 200) },
                    new PointMeasure { Id = "treasures_left", Label = "Treasures left", Unit = "treasure|treasures", Scale = "fight", Measure = "left:treasure",
                                       Sides = { ScaleSide.Below, ScaleSide.Any }, CanDecide = true, Range = PriceRange(0, 7) },
                    new PointMeasure { Id = "hp_kept", Label = "HP kept", Unit = "HP|HP", Scale = "fight", Measure = "stat_kept",
                                       Sides = { ScaleSide.Below, ScaleSide.Any } },
                    new PointMeasure { Id = "treasure_steps", Label = "Steps added for treasure", Unit = "step|steps", Scale = "treasure", Measure = "steps_added",
                                       Sides = { ScaleSide.Any, ScaleSide.Above }, CanDecide = true, Range = PriceRange(-200, 200) },
                    new PointMeasure { Id = "hp_given_up", Label = "HP given up for treasure", Unit = "HP|HP", Scale = "treasure", Measure = "stat_given_up",
                                       Sides = { ScaleSide.Any, ScaleSide.Above }, CanDecide = true, Range = PriceRange(-40, 40) },
                },
                Facts =
                {
                    new PointFact { Fact = "shortest_way", Label = "Length of the shortest way", Unit = "step|steps",
                                    Sides = { ScaleSide.Any, ScaleSide.Below } },
                    new PointFact { Fact = "on_shortest_way:treasure", Label = "Treasures on the shortest way", Unit = "treasure|treasures",
                                    Sides = { ScaleSide.Any, ScaleSide.Below }, DefaultMin = 0, DefaultMax = 1,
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

        // The range of a price that can decide, from the lowest to the highest
        // value it can have. SquareGoal.Pick sets it to the point's default.
        static List<Param> PriceRange(int lowest, int highest) => new List<Param>
        {
            Number("min", "At least", 0, lowest, highest, "Lowest price allowed."),
            Number("max", "At most", 0, lowest, highest, "Highest price allowed."),
        };
    }
}
