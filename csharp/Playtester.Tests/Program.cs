// Tests for the C# core: everything except the screen. They mirror
// tests/tool_tests.cpp, and add reference numbers measured with the C++
// code, so the two versions are known to behave the same.
//
//   dotnet run --project csharp/Playtester.Tests [repo folder]
//   dotnet run --project csharp/Playtester.Tests -- --personas [levels] [first number]
//     measures the personas on generated levels instead (PersonaReport.cs).
//
// The repo folder is found by itself when the tests run inside the repo.
// Tests that need the native LevelScript bridge are skipped when it cannot be
// found. Set LS_BRIDGE_DIR to the folder that holds ls_bridge.dll /
// libls_bridge.so / libls_bridge.dylib, or LS_BRIDGE_PATH to the file.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    public static partial class Program
    {
        static int failures;
        static string root = "";

        static string ScriptDir => Path.Combine(root, "scripts");
        static string LevelDir => Path.Combine(root, "levels");
        static string Golden => Path.Combine(root, "tests", "golden", "seed42_default.txt");

        // ── Small test helpers, like CHECK and CHECK_EQ in C++ ──────────────

        static void Check(bool cond, string what = "", [CallerLineNumber] int line = 0)
        {
            if (cond) return;
            Console.WriteLine("  FAIL Program.cs:" + line + ": " + what);
            ++failures;
        }

        static void CheckEq<T>(T a, T b, string what = "", [CallerLineNumber] int line = 0)
        {
            if (EqualityComparer<T>.Default.Equals(a, b)) return;
            Console.WriteLine("  FAIL Program.cs:" + line + ": " + what + " (" + a + " vs " + b + ")");
            ++failures;
        }

        static void CheckList<T>(IList<T> a, IList<T> b, string what, [CallerLineNumber] int line = 0)
        {
            if (a.Count == b.Count && a.SequenceEqual(b)) return;
            Console.WriteLine("  FAIL Program.cs:" + line + ": " + what + " (" + string.Join(",", a) +
                              " vs " + string.Join(",", b) + ")");
            ++failures;
        }

        // Tests that need LevelScript call this first.
        static bool BridgeOrSkip()
        {
            if (GeneratorSource.BridgeAvailable(out _)) return true;
            Console.WriteLine("  skipped: ls_bridge library not found");
            return false;
        }

        static string ReadText(string path)
        {
            return File.ReadAllText(path).Replace("\r", "");
        }

        static CheckResult FindResult(List<CheckResult> results, string id)
        {
            return results.Find(r => r.Id == id);
        }

        static string PaperLevel(int i) => Path.Combine(LevelDir, "minidungeons", "map" + i + ".txt");

        static ulong Fnv(string s, ulong h = 1469598103934665603UL)
        {
            foreach (byte c in Encoding.UTF8.GetBytes(s))
            {
                h ^= c;
                h = unchecked(h * 1099511628211UL);
            }
            return h;
        }

        // What we measured on the 11 paper levels (see the architecture notes).
        static readonly int[] PaperDistance = { 20, 14, 21, 34, 22, 24, 20, 22, 22, 15, 29 };
        static readonly int[] PaperThreats = { 0, 0, 1, 3, 3, 1, 1, 1, 4, 0, 2 };

        // The most HP the hero can have at the exit of each paper level, found
        // with an independent Python search: every monster deals 9 (Average)
        // or 14 (Worst case), potions heal 10 up to 40. -1: cannot be survived.
        static readonly int[] PaperSurviveAverage = { 40, 40, 40, 35, 40, 40, 40, 40, 26, 40, 35 };
        static readonly int[] PaperSurviveWorst = { 40, 40, 40, 18, 28, 32, 36, 32, -1, 40, 22 };

        // ── Part 1 ──────────────────────────────────────────────────────────

        static void TestDefinitionsAreValid()
        {
            Console.WriteLine("game definitions are consistent");
            foreach (var game in GameList.All())
            {
                var problems = Def.Validate(game);
                foreach (var p in problems) Console.WriteLine("  " + p);
                Check(problems.Count == 0, "no problems in " + game.Id);
            }
            Check(Def.Validate(TestGames.BspTestDefinition()).Count == 0, "no problems in the BSP test definition");

            // The validator finds mistakes.
            GameDefinition broken = MiniDungeons.Create();
            broken.Objects[2].Symbol = '.';                                  // the wall takes the floor's symbol
            broken.FindObject("monster").Behaviors[0].Effects[0].Param = "nope";
            CheckEq(Def.Validate(broken).Count, 2, "problems in the broken definition");
        }

        static void TestGeneratorValues()
        {
            Console.WriteLine("bound values reach the generator");
            var values = Def.GeneratorValues(MiniDungeons.Create());
            int ValueOf(string name)
            {
                foreach (var v in values)
                    if (v.Name == name) return v.Value;
                return -1;
            }
            CheckEq(ValueOf("map_width"), 12, "map_width");
            CheckEq(ValueOf("walls_min"), 54, "walls_min");
            CheckEq(ValueOf("walls_max"), 76, "walls_max");
            CheckEq(ValueOf("monsters"), 8, "monsters");
            CheckEq(ValueOf("treasures"), 7, "treasures");
            CheckEq(ValueOf("potions"), 4, "potions");
        }

        // C# copies definitions with Clone(), where C++ copies by value. A copy
        // must not share anything with the original.
        static void TestCopiesAreIndependent()
        {
            Console.WriteLine("copies of a definition do not share values");
            GameDefinition a = MiniDungeons.Create();
            GameDefinition b = a.Clone();
            b.FindObject("monster").Placement[0].Value = 3;
            b.FindObject("monster").Properties[0].Lo = 1;
            b.CheckSetting("distance", "min").Value = 30;
            b.Objects[0].Properties[0].Options.Add("x");
            b.Stats[0].Label = "changed";
            b.Goal.Win[0].Label = "changed";
            b.Generator.TryLimit.Value = 3;
            CheckEq(a.FindObject("monster").Placement[0].Value, 8, "monster count");
            CheckEq(a.FindObject("monster").Properties[0].Lo, 5, "damage lo");
            CheckEq(a.CheckSetting("distance", "min").Value, 14, "distance min");
            CheckEq(a.Objects[0].Properties[0].Options.Count, 0, "options");
            CheckEq(a.Stats[0].Label, "HP", "stat label");
            CheckEq(a.Goal.Win[0].Label, "The hero reaches the exit.", "win label");
            CheckEq(a.Generator.TryLimit.Value, 50, "try limit");

            // The chainable setters return a changed copy, like the C++ ones.
            Param p = Def.Number("n", "N", 1, 0, 9);
            Param f = Def.Bound(Def.Fixed(p), "gen");
            Check(p.Editable && p.GeneratorParam == "" && !f.Editable && f.GeneratorParam == "gen", "Fixed and Bound copy");
        }

        // ── Part 2 ──────────────────────────────────────────────────────────

        // The same seed and params must always give the same map. The BSP test
        // definition reads the BSP script, and its map must match the reference
        // saved before the tool work.
        static void TestSeed42MatchesGolden()
        {
            Console.WriteLine("seed 42 map matches the saved reference");
            if (!BridgeOrSkip()) return;
            GameDefinition game = TestGames.BspTestDefinition();
            using (var source = new GeneratorSource())
            {
                Check(source.Load(Path.Combine(ScriptDir, game.Generator.Script)), "load: " + source.Error);
                Level level = source.Generate(game, 42);
                Check(!level.Empty, "level not empty");
                CheckEq(level.ToText(game), ReadText(Golden), "seed 42 map");
                Check(Checks.AllPassed(Checks.RunChecks(game, level)), "checks pass");
            }
        }

        static void TestPaperLevelsLoad()
        {
            Console.WriteLine("the 11 MiniDungeons paper levels load with the right objects");
            GameDefinition game = MiniDungeons.Create();
            for (int i = 0; i <= 10; ++i)
            {
                LevelLoad load = LevelFile.Load(game, PaperLevel(i));
                if (!load.Ok) Console.WriteLine("  map" + i + ": " + load.Error);
                Check(load.Ok, "map" + i + " loads");
                Level l = load.Level;
                CheckEq(l.Width, 12, "width");
                CheckEq(l.Height, 12, "height");
                CheckEq(l.Count(game.ObjectIndex("entrance")), 1, "entrances");
                CheckEq(l.Count(game.ObjectIndex("exit")), 1, "exits");
                CheckEq(l.Count(game.ObjectIndex("monster")), i == 9 ? 7 : 8, "monsters");
                CheckEq(l.Count(game.ObjectIndex("treasure")), 7, "treasures");
                CheckEq(l.Count(game.ObjectIndex("potion")), 4, "potions");
                // Reading and writing back gives the same text.
                string text = ReadText(PaperLevel(i)).TrimEnd('\n');
                CheckEq(l.ToText(game), text + "\n", "map" + i + " round trip");
            }
        }

        static void TestLevelFileErrors()
        {
            Console.WriteLine("level files with mistakes give clear errors");
            GameDefinition game = MiniDungeons.Create();
            CheckEq(LevelFile.Parse(game, "..#\n.Z#\n").Error, "Row 2, column 2: unknown symbol 'Z'.", "unknown symbol");
            CheckEq(LevelFile.Parse(game, "...\n..\n").Error, "Row 2 has 2 characters, but row 1 has 3.", "short row");
            CheckEq(LevelFile.Parse(game, "").Error, "The file has no rows.", "empty file");
            Check(!LevelFile.Load(game, Path.Combine(root, "no_such_file.txt")).Ok, "missing file");
        }

        static void TestMiniDungeonsGenerator()
        {
            Console.WriteLine("the MiniDungeons generator follows the definition's limits");
            if (!BridgeOrSkip()) return;
            GameDefinition game = MiniDungeons.Create();
            using (var source = new GeneratorSource())
            {
                Check(source.Load(Path.Combine(ScriptDir, game.Generator.Script)), "load: " + source.Error);
                Check(source.UnknownParams(game).Count == 0, "no unknown params");
                CheckEq(string.Join(" ", source.ScriptParams),
                        "map_width map_height walls_min walls_max monsters treasures potions", "script params");

                int pass = 0;
                const int n = 200;
                for (int seed = 1; seed <= n; ++seed)
                {
                    Level level = source.Generate(game, (ulong)seed);
                    CheckEq(level.Width, 12, "width");
                    CheckEq(level.Height, 12, "height");
                    int walls = level.Count(game.ObjectIndex("wall"));
                    Check(walls >= 54 && walls <= 76, "walls " + walls);
                    CheckEq(level.Count(game.ObjectIndex("entrance")), 1, "entrances");
                    CheckEq(level.Count(game.ObjectIndex("exit")), 1, "exits");
                    CheckEq(level.Count(game.ObjectIndex("monster")), 8, "monsters");
                    CheckEq(level.Count(game.ObjectIndex("treasure")), 7, "treasures");
                    CheckEq(level.Count(game.ObjectIndex("potion")), 4, "potions");
                    var results = Checks.RunChecks(game, level);
                    Check(FindResult(results, "connectivity").Passed, "connected, seed " + seed);
                    pass += Checks.AllPassed(results) ? 1 : 0;
                }
                Check(pass >= n * 9 / 10, "most levels pass: " + pass);

                // The same maps as the C++ tool, seed by seed.
                ulong h = 1469598103934665603UL;
                for (ulong s = 1; s <= 50; ++s) h = Fnv(source.Generate(game, s).ToText(game), h);
                CheckEq(h, 0x942953A436B6D64BUL, "maps of seeds 1..50 equal the C++ maps");
                CheckEq(source.Generate(game, 42).ToText(game),
                        "########...#\n" +
                        "#######.m#rm\n" +
                        "########r#.#\n" +
                        "#####p#.#..m\n" +
                        "###.....#E#p\n" +
                        "#...##.#r#..\n" +
                        "###.##.m.##p\n" +
                        "###...##..mr\n" +
                        ".#m.#..m#...\n" +
                        "Xr##.....m.#\n" +
                        "#..#.##r#r##\n" +
                        "##...#.p.###\n", "seed 42 map equals the C++ map");

                // The designer's values reach the generator.
                game.FindObject("monster").Placement[0].Value = 5;
                game.FindObject("map").Properties[0].Value = 16;   // width
                game.FindObject("map").Properties[1].Value = 10;   // height
                Param walls2 = game.FindObject("wall").Placement[0];
                walls2.Random = false;
                walls2.Value = 60;
                Level changed = source.Generate(game, 7);
                CheckEq(changed.Width, 16, "changed width");
                CheckEq(changed.Height, 10, "changed height");
                CheckEq(changed.Count(game.ObjectIndex("monster")), 5, "changed monsters");
                CheckEq(changed.Count(game.ObjectIndex("wall")), 60, "changed walls");
                CheckEq(Fnv(changed.ToText(game)), 0x6CE3990991A5DCE3UL, "changed map equals the C++ map");

                // A script with an error keeps the working version.
                string bad = Path.Combine(Path.GetTempPath(), "playtester_bad_" + Guid.NewGuid().ToString("N") + ".lvs");
                File.WriteAllText(bad, "this is not levelscript\n");
                Check(!source.Load(bad), "a broken script does not load");
                Check(source.Error.Length > 0, "the error is kept");
                Check(source.Ready, "the old script still works");
                CheckEq(source.Generate(MiniDungeons.Create(), 42).ToText(game).Length, 12 * 13, "still generates");
                File.Delete(bad);
            }
        }

        // ── Part 3 ──────────────────────────────────────────────────────────

        static void TestRules()
        {
            Console.WriteLine("the rules play MiniDungeons step by step");
            GameDefinition game = MiniDungeons.Create();
            int hp = game.StatIndex("hp"), treasures = game.StatIndex("treasures");

            // Entrance, monster, treasure, floor, exit in a row, with fixed damage 12.
            Level row = LevelFile.Parse(game, "Emr.X\n").Level;
            Param damage = game.FindObject("monster").Properties[0];
            damage.Random = false;
            damage.Value = 12;
            PlayState s = Rules.Start(game, row, 1);
            CheckEq(s.Stats[hp], 40, "start hp");
            Check(!Rules.CanMove(game, row, s, Dir.Left), "off the map");
            Check(Rules.Step(game, row, s, Dir.Left).Count == 0, "no events off the map");
            Rules.Step(game, row, s, Dir.Right);
            CheckEq(s.Stats[hp], 28, "hp after monster");
            Check(s.Removed[row.Cell(1, 0)], "the monster is gone");
            Rules.Step(game, row, s, Dir.Right);
            CheckEq(s.Stats[treasures], 1, "treasure");
            Rules.Step(game, row, s, Dir.Right);
            var last = Rules.Step(game, row, s, Dir.Right);
            CheckEq(s.Result, PlayResult.Won, "won");
            CheckEq(s.Turn, 4, "turns");
            Check(last.Count > 0 && last[last.Count - 1].Text.StartsWith("Won", StringComparison.Ordinal), "won event");

            // Events say which stat changed and by how much (for the popups).
            PlayState e = Rules.Start(game, row, 1);
            var ev = Rules.Step(game, row, e, Dir.Right);
            Check(ev.Count == 1 && ev[0].Stat == hp && ev[0].Change == -12 && ev[0].Cell == 1, "damage event");
            CheckEq(ev[0].Text, "Aaron the Toxic Personality: HP -12 (now 28)", "damage event text");

            // Walking back over a removed monster does nothing.
            PlayState back = Rules.Start(game, row, 1);
            Rules.Step(game, row, back, Dir.Right);
            Rules.Step(game, row, back, Dir.Left);
            Rules.Step(game, row, back, Dir.Right);
            CheckEq(back.Stats[hp], 28, "hp after walking back");

            // A potion cannot heal above Max HP.
            Level potionFirst = LevelFile.Parse(game, "Epm.X\n").Level;
            PlayState p = Rules.Start(game, potionFirst, 1);
            Rules.Step(game, potionFirst, p, Dir.Right);
            CheckEq(p.Stats[hp], 40, "potion at full hp");
            Rules.Step(game, potionFirst, p, Dir.Right);
            CheckEq(p.Stats[hp], 28, "then the monster");

            // Walls block, and HP 0 loses.
            Level walled = LevelFile.Parse(game, "E#X\nm..\n").Level;
            game.FindObject("hero").Properties[0].Value = 10;   // start HP
            PlayState w = Rules.Start(game, walled, 1);
            Check(!Rules.CanMove(game, walled, w, Dir.Right), "wall blocks");
            CheckEq(Rules.LegalMoves(game, walled, w).Count, 1, "one legal move");
            Rules.Step(game, walled, w, Dir.Down);
            CheckEq(w.Result, PlayResult.Lost, "lost");
            Check(Rules.LegalMoves(game, walled, w).Count == 0, "no moves after losing");

            // Random damage: worst case is the highest, the seed decides otherwise.
            game = MiniDungeons.Create();
            PlayState worst = Rules.Start(game, row, 1);
            Rules.Step(game, row, worst, Dir.Right, new PlaySettings(RandomMode.WorstCase, 1000));
            CheckEq(worst.Stats[hp], 40 - 14, "worst case damage");
            PlayState a = Rules.Start(game, row, 99), b = Rules.Start(game, row, 99);
            Rules.Step(game, row, a, Dir.Right);
            Rules.Step(game, row, b, Dir.Right);
            CheckEq(a.Stats[hp], b.Stats[hp], "same seed, same game");
            Check(a.Stats[hp] >= 40 - 14 && a.Stats[hp] <= 40 - 5, "damage in range");
            // Like the original MiniDungeons, each monster's damage is rolled once
            // when the level starts: a fresh copy keeps it, other seeds change it.
            PlayState fresh = Rules.WithFreshRandomness(Rules.Start(game, row, 99), 3);
            Rules.Step(game, row, fresh, Dir.Right);
            CheckEq(fresh.Stats[hp], a.Stats[hp], "a fresh copy keeps the rolled damage");
            int differs = 0;
            for (ulong k = 1; k <= 20; ++k)
            {
                PlayState c = Rules.Start(game, row, k);
                Rules.Step(game, row, c, Dir.Right);
                differs += c.Stats[hp] != a.Stats[hp] ? 1 : 0;
            }
            Check(differs > 0, "other seeds roll other damage");

            // Best case is the lowest damage.
            PlayState lucky = Rules.Start(game, row, 1);
            Rules.Step(game, row, lucky, Dir.Right, new PlaySettings(RandomMode.BestCase, 1000));
            CheckEq(lucky.Stats[hp], 40 - 5, "best case damage");

            // A copied state is a separate game.
            PlayState orig = Rules.Start(game, row, 5);
            PlayState copy = orig.Clone();
            Rules.Step(game, row, copy, Dir.Right);
            Check(orig.Turn == 0 && !orig.Removed[1] && orig.Stats[hp] == 40 && orig.Rng.State == 5, "copy is separate");
        }

        // The random numbers and whole games are the same as in C++.
        static void TestRulesMatchCpp()
        {
            Console.WriteLine("the rules give the same numbers and games as the C++ code");
            CheckEq(new Rng(0).Next(), 0xE220A8397B1DCDAFUL, "seed 0");
            var r = new Rng(42);
            ulong[] expected =
            {
                0xBDD732262FEB6E95UL, 0x28EFE333B266F103UL, 0x47526757130F9F52UL, 0x581CE1FF0E4AE394UL,
                0x09BC585A244823F2UL, 0xDE4431FA3C80DB06UL, 0x37E9671C45376D5DUL, 0xCCF635EE9E9E2FA4UL,
                0x5705B8770B3D7DD5UL, 0x9E54D738297F77AEUL,
            };
            var got = new List<ulong>();
            for (int i = 0; i < 10; ++i) got.Add(r.Next());
            CheckList(got, expected, "seed 42 numbers");
            var q = new Rng(42);
            var ranges = new List<int>();
            for (int i = 0; i < 10; ++i) ranges.Add(q.Range(5, 14));
            CheckList(ranges, new[] { 8, 6, 13, 9, 5, 7, 10, 13, 10, 9 }, "seed 42 ranges");
            CheckEq(q.Range(0, 0), 0, "range 0..0");
            CheckEq(q.Range(3, 1), 3, "empty range");
            CheckEq(q.Range(-3, 3), 2, "range -3..3");
            CheckEq(Rules.WithFreshRandomness(new PlayState(), 7).Rng.State, 6118055877326454977UL, "fresh randomness");

            // Whole games: a fixed pseudo-random walk on paper levels.
            GameDefinition game = MiniDungeons.Create();
            Level map0 = LevelFile.Load(game, PaperLevel(0)).Level;
            Level map3 = LevelFile.Load(game, PaperLevel(3)).Level;
            // The two Seeded walks no longer match C++: damage is now rolled once
            // per monster when the level starts (like the original game), from
            // its own numbers, so the walk's Rng stays at the seed.
            Play(game, map0, 42, RandomMode.Seeded, 0x0528913119B3BA8CUL, 300, new[] { 40, 40, 1 }, 300,
                 PlayResult.Playing, 7, 81, 7, "Heal Potion: HP +8 (now 40)", 42UL, "map0 seeded");
            Play(game, map0, 42, RandomMode.WorstCase, 0x0528913119B3BA8CUL, 300, new[] { 28, 40, 1 }, 300,
                 PlayResult.Playing, 7, 81, 7, "Heal Potion: HP +10 (now 28)", 42UL, "map0 worst case");
            Play(game, map3, 7, RandomMode.Seeded, 0x1A5D4EE0BBAC3AE8UL, 300, new[] { 18, 40, 2 }, 300,
                 PlayResult.Playing, 6, 69, 6, "Regular Treasure: Treasures +1 (now 2)", 7UL, "map3 seeded");
            Play(game, map3, 7, RandomMode.Fixed, 0x1A5D4EE0BBAC3AE8UL, 300, new[] { 23, 40, 2 }, 300,
                 PlayResult.Playing, 6, 69, 6, "Regular Treasure: Treasures +1 (now 2)", 7UL, "map3 fixed");
            GameDefinition weak = MiniDungeons.Create();
            weak.FindObject("hero").Properties[0].Value = 10;
            Play(weak, map0, 42, RandomMode.WorstCase, 0x30ED06FAC9A70224UL, 102, new[] { -4, 40, 0 }, 102,
                 PlayResult.Lost, 1, 81, 2, "Lost: The hero's HP drops to 0.", 42UL, "map0 worst case, 10 HP");
        }

        // Walks with a fixed pseudo-random choice among the legal moves (the
        // same walk the C++ reference program made) and compares the end.
        static void Play(GameDefinition game, Level level, ulong seed, RandomMode mode, ulong movesFnv, int movesLen,
                         int[] stats, int turn, PlayResult result, int removed, int hero, int events, string lastText,
                         ulong rngState, string name)
        {
            PlayState s = Rules.Start(game, level, seed);
            var moves = new StringBuilder();
            int eventCount = 0;
            string last = "";
            ulong x = 12345;
            while (s.Result == PlayResult.Playing && s.Turn < 300)
            {
                var legal = Rules.LegalMoves(game, level, s);
                if (legal.Count == 0) break;
                x = unchecked(x * 6364136223846793005UL + 1442695040888963407UL);
                Dir d = legal[(int)((x >> 33) % (ulong)legal.Count)];
                moves.Append("UDLR"[(int)d]);
                var ev = Rules.Step(game, level, s, d, new PlaySettings(mode, 1000));
                eventCount += ev.Count;
                if (ev.Count > 0) last = ev[ev.Count - 1].Text;
            }
            CheckEq(Fnv(moves.ToString()), movesFnv, name + ": moves");
            CheckEq(moves.Length, movesLen, name + ": number of moves");
            CheckList(s.Stats, stats, name + ": stats");
            CheckEq(s.Turn, turn, name + ": turn");
            CheckEq(s.Result, result, name + ": result");
            CheckEq(s.Removed.Count(b => b), removed, name + ": removed");
            CheckEq(s.Hero, hero, name + ": hero tile");
            CheckEq(eventCount, events, name + ": events");
            CheckEq(last, lastText, name + ": last event");
            CheckEq(s.Rng.State, rngState, name + ": random state");
        }

        // ── Part 4 ──────────────────────────────────────────────────────────

        static void TestChecksOnPaperLevels()
        {
            Console.WriteLine("checks on the paper levels give the measured values");
            GameDefinition game = MiniDungeons.Create();
            game.CheckSetting("threats_on_way", "enabled").Value = 1;
            game.CheckSetting("survival", "random").Value = 2;   // Fair fight: the average numbers below
            for (int i = 0; i <= 10; ++i)
            {
                Level level = LevelFile.Load(game, PaperLevel(i)).Level;
                var results = Checks.RunChecks(game, level);
                CheckResult conn = FindResult(results, "connectivity");
                CheckResult dist = FindResult(results, "distance");
                CheckResult thr = FindResult(results, "threats_on_way");
                Check(conn != null && conn.Ran && conn.Passed, "connectivity map" + i);
                Check(dist != null && dist.Ran, "distance ran");
                Check(thr != null && thr.Ran, "threats ran");
                if (dist == null || thr == null) continue;
                CheckEq(dist.Value, PaperDistance[i], "distance map" + i);
                CheckEq(dist.Cells.Count, PaperDistance[i] + 1, "path length map" + i);   // the path, start included
                CheckEq(thr.Value, PaperThreats[i], "threats map" + i);
                Check(dist.Passed, "every paper level has 14 to 34 steps");
                Check(thr.Passed, "and 0 to 4 monsters on the way");
                CheckResult surv = FindResult(results, "survival");
                Check(surv != null && surv.Ran && surv.Passed, "survival ran and passed, map" + i);
                if (surv != null) CheckEq(surv.Value, PaperSurviveAverage[i], "HP left with average damage, map" + i);
            }

            // The exact tiles and texts of map0, measured with the C++ code.
            var map0 = Checks.RunChecks(game, LevelFile.Load(game, PaperLevel(0)).Level);
            CheckList(FindResult(map0, "distance").Cells,
                      new[] { 11, 10, 22, 34, 46, 58, 70, 69, 81, 93, 94, 106, 118, 130, 129, 128, 127, 139, 138, 137, 125 },
                      "map0 distance path");
            CheckList(FindResult(map0, "threats_on_way").Cells,
                      new[] { 11, 23, 35, 47, 59, 71, 70, 69, 68, 67, 66, 65, 53, 52, 51, 50, 49, 48, 60, 72, 84, 96, 108,
                              120, 121, 122, 123, 135, 136, 137, 125 },
                      "map0 threats path");
            CheckEq(FindResult(map0, "connectivity").Reason, "Every object can be reached.", "connectivity reason");
            CheckEq(FindResult(map0, "distance").Reason, "Shortest path: 20 steps (allowed 14 to 34).", "distance reason");
            CheckEq(FindResult(map0, "threats_on_way").Reason, "0 on the way (allowed 0 to 4).", "threats reason");
            CheckEq(FindResult(map0, "survival").Reason, "Can reach the exit alive with 40 HP left (30 steps).",
                    "survival reason");

            // An order that is off does not run, but Measure still gives
            // what it would say: the same as when it is on.
            Level paper0 = LevelFile.Load(game, PaperLevel(0)).Level;
            Check survival = null;
            foreach (Check c in game.Goal.Checks)
                if (c.Id == "survival") survival = c;
            Param on = null;
            foreach (Param p in survival.Settings)
                if (p.Id == "enabled") on = p;
            on.Value = 0;
            CheckResult skipped = FindResult(Checks.RunChecks(game, paper0), "survival");
            CheckResult measured = Checks.Measure(game, paper0, survival);
            on.Value = 1;
            Check(skipped != null && !skipped.Ran, "an order that is off does not run");
            Check(measured.Ran && measured.Passed, "Measure runs it anyway");
            CheckEq(measured.Value, FindResult(map0, "survival").Value, "Measure gives the same HP");
            CheckEq(measured.Cells.Count, FindResult(map0, "survival").Cells.Count, "and the same way");
        }

        static void TestChecksFailWithReasons()
        {
            Console.WriteLine("checks fail with tiles and reasons");
            GameDefinition game = MiniDungeons.Create();
            // The treasure on the right is walled off, and the exit is 2 steps away.
            Level level = LevelFile.Parse(game,
                "######\n" +
                "#E.X##\n" +
                "####r#\n" +
                "######\n").Level;
            var results = Checks.RunChecks(game, level);
            CheckResult conn = FindResult(results, "connectivity");
            CheckResult dist = FindResult(results, "distance");
            Check(conn != null && !conn.Passed && conn.Cells.Count == 1 && conn.Cells[0] == level.Cell(4, 2), "walled-off treasure");
            CheckEq(conn.Reason, "1 object cannot be reached.", "connectivity reason");
            Check(dist != null && !dist.Passed && dist.Value == 2, "exit too close");
            CheckEq(FindResult(results, "threats_on_way").Reason, "Off.", "threats are off");
            Check(!Checks.AllPassed(results), "not all passed");
        }

        // A level source for tests: it hands out the level of a function and
        // remembers which seeds it was asked for.
        class FakeSource : ILevelSource
        {
            readonly Func<ulong, Level> make;
            public readonly List<ulong> Seeds = new List<ulong>();
            public FakeSource(Func<ulong, Level> make) { this.make = make; }
            public Level Generate(GameDefinition game, ulong seed)
            {
                Seeds.Add(seed);
                return make(seed);
            }
        }

        static void TestGenerationLoopWithFakeSource()
        {
            Console.WriteLine("the generation loop retries, is repeatable, and reports failures (fake source)");
            GameDefinition game = MiniDungeons.Create();
            Level tooClose = LevelFile.Parse(game, "######\n#E.X##\n######\n").Level;   // 2 steps
            Level good = LevelFile.Parse(game,
                "##################\n" +
                "#E..............X#\n" +
                "##################\n").Level;                                         // 15 steps

            // Seeds below 45 fail, so the loop moves on until seed 45.
            var source = new FakeSource(s => s < 45 ? tooClose : good);
            GenerationReport a = GenerationLoop.GenerateUntilPass(game, source, 42);
            GenerationReport b = GenerationLoop.GenerateUntilPass(game, source, 42);
            Check(a.Passed, "passed");
            CheckEq(a.Seed, 45UL, "seed");
            CheckEq(a.Tries, 4, "tries");
            CheckEq(a.TryLimit, 50, "try limit");
            CheckEq(a.Seed, b.Seed, "repeatable");
            CheckEq(a.Level.ToText(game), good.ToText(game), "the passing level");
            CheckEq(a.Failures.Count, 1, "one failing check");
            CheckEq(a.Failures[0].Id, "distance", "distance failed");
            CheckEq(a.Failures[0].Count, 3, "three times");
            Check(a.Failures[0].Hint.Length > 0, "with its hint");

            // An impossible limit: every try fails, and the first seed's map is shown.
            game.Generator.TryLimit.Value = 10;
            var always = new FakeSource(s => tooClose);
            GenerationReport none = GenerationLoop.GenerateUntilPass(game, always, 5);
            Check(!none.Passed, "not passed");
            CheckEq(none.Tries, 10, "tries");
            CheckEq(none.Seed, 5UL, "first seed");
            CheckList(always.Seeds, new ulong[] { 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }, "seeds tried");
            CheckEq(none.Failures[0].Count, 10, "failed every time");

            // Equal counts keep the order in which the checks first failed.
            Level both = LevelFile.Parse(game, "######\n#E.X##\n####r#\n######\n").Level;
            GenerationReport two = GenerationLoop.GenerateUntilPass(game, new FakeSource(s => both), 1);
            CheckList(two.Failures.Select(f => f.Id).ToList(), new[] { "connectivity", "distance" }, "failure order");

            // A try limit below 1 still makes one try.
            game.Generator.TryLimit.Value = 0;
            CheckEq(GenerationLoop.GenerateUntilPass(game, new FakeSource(s => good), 1).Tries, 1, "at least one try");

            // A ready-made level: one try, and the report keeps its own copy.
            GenerationReport ready = GenerationLoop.CheckLevel(game, good);
            Check(ready.Passed && ready.Tries == 1 && ready.TryLimit == 1, "ready-made level passes");
            ready.Level.Thing[ready.Level.Cell(1, 1)] = -1;
            CheckEq(good.Thing[good.Cell(1, 1)], game.ObjectIndex("entrance"), "the report has a copy");
        }

        static void TestGenerationLoop()
        {
            Console.WriteLine("the generation loop retries, is repeatable, and reports failures");
            if (!BridgeOrSkip()) return;
            GameDefinition game = MiniDungeons.Create();
            using (var source = new GeneratorSource())
            {
                Check(source.Load(Path.Combine(ScriptDir, game.Generator.Script)), "load: " + source.Error);

                GenerationReport a = GenerationLoop.GenerateUntilPass(game, source, 42);
                GenerationReport b = GenerationLoop.GenerateUntilPass(game, source, 42);
                Check(a.Passed, "passed");
                CheckEq(a.Seed, b.Seed, "repeatable");
                CheckEq(a.Level.ToText(game), b.Level.ToText(game), "same level");
                Check(a.Seed >= 42 && a.Seed < 42 + (ulong)a.TryLimit, "seed in range");
                Check(Checks.AllPassed(a.Results), "results pass");
                CheckEq(a.Seed, 42UL, "seed 42 passes at once, like in C++");
                CheckEq(a.Tries, 1, "one try, like in C++");

                // A seed whose first level fails: the loop moves on to the next seed.
                ulong failing = 0;
                for (ulong s = 1; s < 200 && failing == 0; ++s)
                    if (!Checks.AllPassed(Checks.RunChecks(game, source.Generate(game, s)))) failing = s;
                CheckEq(failing, 43UL, "first failing seed, like in C++");
                GenerationReport retry = GenerationLoop.GenerateUntilPass(game, source, failing);
                Check(retry.Passed, "retry passed");
                Check(retry.Tries >= 2, "retry tries");
                Check(retry.Seed > failing, "retry seed");
                Check(retry.Failures.Count > 0, "retry failures");
                CheckEq(retry.Seed, 44UL, "retry seed, like in C++");

                // An impossible limit: every try fails, the first seed's map is
                // shown, and the report names the check with its hint.
                game.CheckSetting("distance", "min").Value = 60;
                game.Generator.TryLimit.Value = 10;
                GenerationReport none = GenerationLoop.GenerateUntilPass(game, source, 5);
                Check(!none.Passed, "not passed");
                CheckEq(none.Tries, 10, "tries");
                CheckEq(none.Seed, 5UL, "first seed");
                Check(none.Failures.Count > 0, "failures");
                CheckEq(none.Failures[0].Id, "distance", "distance failed");
                CheckEq(none.Failures[0].Count, 10, "every time");
                Check(none.Failures[0].Hint.Length > 0, "with its hint");
            }
        }

        // The same parts work with a definition that is not MiniDungeons.
        static void TestOtherDefinition()
        {
            Console.WriteLine("the code works with a definition other than MiniDungeons");
            GameDefinition game = TestGames.BspTestDefinition();
            LevelLoad load = LevelFile.Parse(game,
                "#######\n" +
                "#@.e.X#\n" +
                "#######\n");
            Check(load.Ok, "loads");
            var path = new List<int>();
            int onWay = Checks.ThreatsOnWay(game, load.Level, Checks.StartCell(game, load.Level),
                                            Checks.WinCells(game, load.Level), path);
            CheckEq(onWay, 1, "one enemy on the way");
            CheckEq(path.Count, 5, "path length");
            Check(Checks.AllPassed(Checks.RunChecks(game, load.Level)), "checks pass");
        }


        // ── The solver and runs ─────────────────────────────────────────────

        // True when `path` goes from the start to an exit, one tile at a time,
        // over tiles the hero can stand on.
        static bool IsWay(GameDefinition game, Level level, List<int> path)
        {
            if (path.Count < 2 || path[0] != Checks.StartCell(game, level)) return false;
            if (!Checks.WinCells(game, level).Contains(path[path.Count - 1])) return false;
            for (int i = 1; i < path.Count; ++i)
            {
                int a = path[i - 1], b = path[i];
                int dx = Math.Abs(a % level.Width - b % level.Width), dy = Math.Abs(a / level.Width - b / level.Width);
                if (dx + dy != 1 || !Checks.Walkable(game, level, b)) return false;
            }
            return true;
        }

        static void TestSolverOnPaperLevels()
        {
            Console.WriteLine("the solver finds the HP left on the paper levels, with both damage counts");
            GameDefinition game = MiniDungeons.Create();
            int hp = game.StatIndex("hp");
            for (int i = 0; i <= 10; ++i)
            {
                Level level = LevelFile.Load(game, PaperLevel(i)).Level;
                foreach (var (mode, expected) in new[] { (RandomMode.Fixed, PaperSurviveAverage), (RandomMode.WorstCase, PaperSurviveWorst) })
                {
                    SolverResult r = Solver.Solve(game, level, null, mode);
                    string where = "map" + i + " " + mode;
                    Check(r.Ran, "ran " + where);
                    CheckEq(r.Survivable, expected[i] >= 0, "survivable " + where);
                    CheckEq(r.StatLeft, expected[i], "HP left " + where);
                    CheckEq(r.Stat, hp, "the solver follows HP");
                    if (!r.Survivable) continue;
                    Check(IsWay(game, level, r.Path), "the way is a real way " + where);
                    CheckEq(r.Steps, r.Path.Count - 1, "steps " + where);
                    CheckEq(r.EndStats[hp], r.StatLeft, "end stats " + where);
                }
            }

            // Playing the solver's way with the rules gives the same HP.
            Level map3 = LevelFile.Load(game, PaperLevel(3)).Level;
            SolverResult way = Solver.Solve(game, map3, null, RandomMode.WorstCase);
            PlayState s = Rules.Start(game, map3, 1);
            var settings = new PlaySettings(RandomMode.WorstCase);
            for (int i = 1; i < way.Path.Count; ++i)
            {
                int a = way.Path[i - 1], b = way.Path[i];
                Dir d = b == a + 1 ? Dir.Right : b == a - 1 ? Dir.Left : b > a ? Dir.Down : Dir.Up;
                Rules.Step(game, map3, s, d, settings);
            }
            CheckEq(s.Result, PlayResult.Won, "the rules win on the solver's way");
            CheckEq(s.Stats[hp], way.StatLeft, "with the same HP");
        }

        static void TestSolverWhenSurvivalIsImpossible()
        {
            Console.WriteLine("the solver says no when no way keeps the hero alive");
            GameDefinition game = MiniDungeons.Create();
            // Five monsters in a corridor: 5 x 9 = 45 damage even on Average.
            Level corridor = LevelFile.Parse(game,
                "####################\n" +
                "#E.mmmmm..........X#\n" +
                "####################\n").Level;
            SolverResult r = Solver.Solve(game, corridor, null, RandomMode.Fixed);
            Check(r.Ran && !r.Survivable, "not survivable");
            CheckEq(r.StatLeft, -1, "no HP left");
            CheckEq(r.Path.Count, 0, "no way");
            CheckResult check = FindResult(Checks.RunChecks(game, corridor), "survival");
            Check(check != null && check.Ran && !check.Passed, "the check fails");
            CheckEq(check.Reason, "The hero cannot reach the exit alive.", "failure reason");

            // A potion before the last monster saves the hero on Average (40-36+10-9 = 5).
            Level saved = LevelFile.Parse(game,
                "####################\n" +
                "#E.mmmmpm.........X#\n" +
                "####################\n").Level;
            SolverResult s = Solver.Solve(game, saved, null, RandomMode.Fixed);
            Check(s.Survivable, "the potion saves the hero");
            CheckEq(s.StatLeft, 5, "with 5 HP left");
            Check(!Solver.Solve(game, saved, null, RandomMode.WorstCase).Survivable, "but not in the worst case");

            // Carried HP: with 10 HP at the entrance, even one monster on Worst case is too much.
            Level one = LevelFile.Parse(game, "########\n#E.m..X#\n########\n").Level;
            Check(Solver.Solve(game, one, null, RandomMode.WorstCase).Survivable, "40 HP survives one monster");
            var low = new List<int> { 10, 40, 0 };
            Check(!Solver.Solve(game, one, low, RandomMode.WorstCase).Survivable, "10 HP does not");
            CheckEq(Solver.Solve(game, one, low, RandomMode.Fixed).StatLeft, 1, "10 HP survives an average monster with 1");

            // Treasures never matter for surviving, and never cost a way.
            Level loot = LevelFile.Parse(game, "#########\n#E.rrr.X#\n#########\n").Level;
            SolverResult l = Solver.Solve(game, loot, null, RandomMode.WorstCase);
            Check(l.Survivable && l.StatLeft == 40 && l.Steps == 6, "a corridor of treasure is a plain way");

            // More relevant objects than the solver can follow: it says so instead of hanging.
            var big = new StringBuilder();
            big.Append(new string('#', 40)).Append('\n');
            big.Append("#E").Append(new string('p', 31)).Append(".....X#\n");
            big.Append(new string('#', 40)).Append('\n');
            SolverResult tooMany = Solver.Solve(game, LevelFile.Parse(game, big.ToString()).Level, null, RandomMode.Fixed);
            Check(!tooMany.Ran, "too many objects: not run");
            Check(tooMany.Problem.Contains("31"), "the problem names the number: " + tooMany.Problem);
            CheckResult notRun = FindResult(Checks.RunChecks(game, LevelFile.Parse(game, big.ToString()).Level), "survival");
            Check(notRun != null && !notRun.Ran, "the check does not run either");
        }

        static void TestRunChainOnPaperLevels()
        {
            Console.WriteLine("a run of the 10 paper levels carries HP from level to level");
            GameDefinition game = MiniDungeons.Create();
            var run = new RunReport { Stat = game.StatIndex("hp") };
            for (int i = 1; i <= 10; ++i)
                run.Levels.Add(new RunLevel { Seed = (ulong)i, Report = GenerationLoop.CheckLevel(game, LevelFile.Load(game, PaperLevel(i)).Level) });

            Runs.Chain(game, run, RandomMode.Fixed);
            Check(run.Survivable, "survivable on Average");
            CheckEq(run.FailedAt, -1, "no failure");
            CheckList(run.Chain, new[] { 40, 40, 35, 38, 40, 40, 40, 26, 40, 35 }, "HP chain on Average");
            CheckEq(run.Levels[3].StartStats[run.Stat], 35, "map4 starts with map3's HP");

            Runs.Chain(game, run, RandomMode.WorstCase);
            Check(!run.Survivable, "not survivable in the worst case");
            CheckEq(run.FailedAt, 4, "the hero dies in map5");
            CheckList(run.Chain, new[] { 40, 40, 18, 6 }, "HP chain in the worst case");
            Check(run.Levels[5].Solve == null, "levels after the failure are not solved");
        }

        static void TestGenerationLoopRejectsUnsurvivable()
        {
            Console.WriteLine("the generation loop rejects levels the hero cannot survive");
            GameDefinition game = MiniDungeons.Create();
            game.CheckSetting("survival", "random").Value = 2;   // Fair fight, so the HP below is exact
            Level deadly = LevelFile.Parse(game,
                "####################\n" +
                "#E.mmmmm..........X#\n" +
                "####################\n").Level;
            Level fine = LevelFile.Parse(game,
                "####################\n" +
                "#E.mm.............X#\n" +
                "####################\n").Level;
            var source = new FakeSource(s => s < 12 ? deadly : fine);
            GenerationReport r = GenerationLoop.GenerateUntilPass(game, source, 10);
            Check(r.Passed, "passed");
            CheckEq(r.Seed, 12UL, "moved on to seed 12");
            CheckEq(r.Failures.Count, 1, "one failing check");
            CheckEq(r.Failures[0].Id, "survival", "survival failed");
            CheckEq(r.Failures[0].Count, 2, "twice");
            CheckEq(FindResult(r.Results, "survival").Value, 22, "the kept level leaves 22 HP");

            // With the check off, the first level is kept.
            game.CheckSetting("survival", "enabled").Value = 0;
            CheckEq(GenerationLoop.GenerateUntilPass(game, source, 10).Seed, 10UL, "check off: the first level stays");
        }

        // Fate: the solver uses the damage rolled for the seed, so playing its
        // way with the rules (Seeded) ends exactly as it says.
        static void TestSolverFateIsTheRealGame()
        {
            Console.WriteLine("the solver's Fate answer is the game that is really played for that seed");
            GameDefinition game = MiniDungeons.Create();
            int hp = game.StatIndex("hp");
            int checkedWays = 0, differentFromAverage = 0;
            for (int i = 0; i <= 10; ++i)
            {
                Level level = LevelFile.Load(game, PaperLevel(i)).Level;
                for (ulong seed = 1; seed <= 5; ++seed)
                {
                    SolverResult way = Solver.Solve(game, level, null, RandomMode.Seeded, seed);
                    Check(way.Ran, "ran map" + i + " seed " + seed);
                    if (!way.Survivable) continue;
                    PlayState s = Rules.Start(game, level, seed);
                    for (int k = 1; k < way.Path.Count; ++k)
                    {
                        int a = way.Path[k - 1], b = way.Path[k];
                        Dir d = b == a + 1 ? Dir.Right : b == a - 1 ? Dir.Left : b > a ? Dir.Down : Dir.Up;
                        Rules.Step(game, level, s, d);
                    }
                    CheckEq(s.Result, PlayResult.Won, "the rules win on the Fate way, map" + i + " seed " + seed);
                    CheckEq(s.Stats[hp], way.StatLeft, "with the same HP, map" + i + " seed " + seed);
                    ++checkedWays;
                    if (way.StatLeft != PaperSurviveAverage[i]) ++differentFromAverage;
                }
            }
            Check(checkedWays >= 40, "most paper levels and seeds were checked (" + checkedWays + ")");
            Check(differentFromAverage > 0, "Fate is not the same as Fair fight");

            // The solver's Fate answer changes with the seed and stays the same for a seed.
            Level map8 = LevelFile.Load(game, PaperLevel(8)).Level;
            var left = new HashSet<int>();
            for (ulong seed = 1; seed <= 20; ++seed) left.Add(Solver.Solve(game, map8, null, RandomMode.Seeded, seed).StatLeft);
            Check(left.Count > 1, "map8: other seeds, other HP left");
            CheckEq(Solver.Solve(game, map8, null, RandomMode.Seeded, 9).StatLeft,
                    Solver.Solve(game, map8, null, RandomMode.Seeded, 9).StatLeft, "map8: the same seed, the same answer");

            // Fortune (best case) leaves at least as much HP as Fair fight, Doom at most as much.
            for (int i = 0; i <= 10; ++i)
            {
                Level level = LevelFile.Load(game, PaperLevel(i)).Level;
                int best = Solver.Solve(game, level, null, RandomMode.BestCase).StatLeft;
                Check(best >= PaperSurviveAverage[i] && PaperSurviveAverage[i] >= PaperSurviveWorst[i],
                      "Fortune >= Fair fight >= Doom, map" + i);
            }

            // The check's setting picks the mode: Fate, Fortune, Fair fight, Doom.
            Check survival = game.Goal.Checks.Find(c => c.Id == "survival");
            var modes = new List<RandomMode>();
            for (int v = 0; v < 4; ++v)
            {
                game.CheckSetting("survival", "random").Value = v;
                modes.Add(Checks.SurvivalMode(survival));
            }
            CheckList(modes, new[] { RandomMode.Seeded, RandomMode.BestCase, RandomMode.Fixed, RandomMode.WorstCase },
                      "the four damage options");
            game.CheckSetting("survival", "random").Value = 0;
            CheckEq(MiniDungeons.Create().CheckSetting("survival", "random").Value, 0, "Fate is the default");
        }

        static void TestPlayRun()
        {
            Console.WriteLine("a play-through goes from level to level, carrying the stats");
            GameDefinition game = MiniDungeons.Create();
            int hp = game.StatIndex("hp");
            Param damage = game.FindObject("monster").Properties[0];
            damage.Random = false;
            damage.Value = 12;
            Level first = LevelFile.Parse(game, "EmX\n").Level;
            Level second = LevelFile.Parse(game, "EmmmX\n").Level;

            // One level: won at the exit, then nothing moves any more.
            var one = new PlayRun(game, new[] { first }, new ulong[] { 7 }, false);
            Check(!one.Roguelite && !one.HasNextLevel, "one level is not a run");
            one.Move(Dir.Right);
            CheckEq(one.State.Stats[hp], 28, "hp after the monster");
            one.Move(Dir.Right);
            Check(one.Over && one.Won && !one.LevelCleared, "one level won");
            Check(one.EndText.Length > 0 && !one.EndText.StartsWith("Won", StringComparison.Ordinal), "end text without the result word");
            CheckEq(one.Move(Dir.Left).Count, 0, "no moves after the end");

            // A run: the first level cleared, the next starts with the hp carried.
            var run = new PlayRun(game, new[] { first, second }, new ulong[] { 7, 8 }, true);
            Check(run.Roguelite && run.HasNextLevel, "two levels are a run");
            run.Move(Dir.Right);
            run.Move(Dir.Right);
            Check(run.LevelCleared && !run.Over, "first level cleared, run goes on");
            run.NextLevel();
            CheckEq(run.LevelIndex, 1, "second level");
            CheckEq(run.State.Stats[hp], 28, "hp carried in");
            CheckEq(run.State.Result, PlayResult.Playing, "second level playing");
            run.Move(Dir.Right);
            run.Move(Dir.Right);
            run.Move(Dir.Right);   // 28 - 3 * 12 is below zero: dead on the third monster
            Check(run.Over && !run.Won, "run over");
            CheckEq(run.State.Result, PlayResult.Lost, "lost");

            // Restart goes back to the first level with the start values.
            run.Restart();
            CheckEq(run.LevelIndex, 0, "restart: first level");
            CheckEq(run.State.Stats[hp], 40, "restart: start hp");
            Check(!run.Over && !run.LevelCleared, "restart: playing");
        }

        static void TestLevelNames()
        {
            Console.WriteLine("a level's name comes from its seed and never changes");
            CheckEq(LevelNames.For(42), LevelNames.For(42), "the same seed, the same name");
            Check(LevelNames.For(42).StartsWith("The ", StringComparison.Ordinal), "names start with The");
            var names = new HashSet<string>();
            for (ulong seed = 0; seed < 200; ++seed) names.Add(LevelNames.For(seed));
            Check(names.Count > 150, "200 seeds give many different names (" + names.Count + ")");
            Console.WriteLine("  seed 42: " + LevelNames.For(42) + ", seed 7: " + LevelNames.For(7));
        }

        static void TestIcons()
        {
            Console.WriteLine("things have picture names; a game without pictures still works");
            GameDefinition game = MiniDungeons.Create();
            foreach (ObjectDef o in game.Objects)
            {
                bool drawnAsThing = o.Layer == Layer.Thing || o.Category == Category.MainCharacter;
                if (drawnAsThing)
                    Check(o.Look.HasIcon && Look.IsValidIconName(o.Look.Icon), o.Id + " has a valid picture name");
                else
                    Check(!o.Look.HasIcon, o.Id + " is a tile and has no picture");
            }
            Check(new Look(0x123456, Shape.Circle).Icon == "" && !new Look(0x123456, Shape.Circle).HasIcon,
                  "a look without a picture name has none");
            Check(!default(Look).HasIcon, "an empty look has no picture");

            // Without any picture names the game is the same game.
            GameDefinition plain = MiniDungeons.Create();
            for (int i = 0; i < plain.Objects.Count; ++i)
                plain.Objects[i].Look = new Look(plain.Objects[i].Look.Color, plain.Objects[i].Look.Shape);
            CheckEq(Def.Validate(plain).Count, 0, "valid without pictures");
            Level map0 = LevelFile.Load(plain, PaperLevel(0)).Level;
            CheckResult distance = FindResult(Checks.RunChecks(plain, map0), "distance");
            CheckEq(distance.Value, 20, "map0 distance without pictures");

            // A picture name is a file name, so only safe characters are allowed.
            GameDefinition bad = MiniDungeons.Create();
            ObjectDef monster = bad.FindObject("monster");
            monster.Look = new Look(monster.Look.Color, monster.Look.Shape, "../Monster");
            Check(Def.Validate(bad).Count == 1, "an unsafe picture name is a problem");
        }

        static void TestFlavorLines()
        {
            Console.WriteLine("every element has a short flavour line; it is optional");
            GameDefinition game = MiniDungeons.Create();
            foreach (ObjectDef o in game.Objects)
            {
                Check(!string.IsNullOrEmpty(o.Flavor), o.Id + " has a flavour line");
                int words = o.Flavor.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
                Check(words <= 7, o.Id + "'s flavour line is short (" + words + " words)");
            }
            // A copy keeps the lines, and a game without them is still valid.
            CheckEq(game.Clone().FindObject("monster").Flavor, game.FindObject("monster").Flavor, "a copy keeps the line");
            GameDefinition plain = MiniDungeons.Create();
            foreach (ObjectDef o in plain.Objects) o.Flavor = "";
            CheckEq(Def.Validate(plain).Count, 0, "valid without flavour lines");
        }

        static void TestRunIsRepeatable()
        {
            Console.WriteLine("a Roguelite run is the same for the same run seed");
            CheckEq(Runs.LevelSeed(7, 0), Runs.LevelSeed(7, 0), "level seeds repeat");
            Check(Runs.LevelSeed(7, 0) != Runs.LevelSeed(7, 1) && Runs.LevelSeed(7, 0) != Runs.LevelSeed(8, 0),
                  "levels and runs get different seeds");
            if (!BridgeOrSkip()) return;
            GameDefinition game = MiniDungeons.Create();
            using (var source = new GeneratorSource())
            {
                Check(source.Load(Path.Combine(ScriptDir, game.Generator.Script)), "load: " + source.Error);
                RunReport a = Runs.Make(game, source, 7);
                RunReport b = Runs.Make(game, source, 7);
                CheckEq(a.Levels.Count, Runs.Length, "ten levels");
                CheckEq(a.RunSeed, b.RunSeed, "same run seed");
                CheckList(a.Chain, b.Chain, "same HP chain");
                for (int i = 0; i < a.Levels.Count; ++i)
                    CheckEq(a.Levels[i].Report.Level.ToText(game), b.Levels[i].Report.Level.ToText(game), "same level " + i);
                Check(a.Survivable, "the run can be survived with Fate, the default");
                CheckEq(a.Chain.Count, Runs.Length, "an HP value after every level");
                Check(a.Levels.TrueForAll(l => l.Report.Passed), "every level passes its own checks");
                Check(a.Levels[1].StartStats[a.Stat] == a.Chain[0], "level 2 starts with level 1's HP");
                Console.WriteLine("  run 7: try " + a.Tries + ", HP chain " + string.Join(",", a.Chain));
            }
        }

        // ── Setup ───────────────────────────────────────────────────────────

        // The repo folder: the argument, or the first folder upwards that has
        // the paper levels in it.
        static string FindRoot(string[] args)
        {
            if (args.Length > 0) return Path.GetFullPath(args[0]);
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    if (Directory.Exists(Path.Combine(dir.FullName, "levels", "minidungeons")) &&
                        Directory.Exists(Path.Combine(dir.FullName, "scripts")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }
            return Directory.GetCurrentDirectory();
        }

        // Lets the tests find the native bridge in a build folder.
        static void SetupBridgeSearch()
        {
            NativeLibrary.SetDllImportResolver(typeof(GeneratorSource).Assembly,
                (string name, Assembly assembly, DllImportSearchPath? path) =>
                {
                    if (name != "ls_bridge") return IntPtr.Zero;
                    var candidates = new List<string>();
                    string file = Environment.GetEnvironmentVariable("LS_BRIDGE_PATH");
                    if (!string.IsNullOrEmpty(file)) candidates.Add(file);
                    string dir = Environment.GetEnvironmentVariable("LS_BRIDGE_DIR");
                    if (!string.IsNullOrEmpty(dir))
                        foreach (var f in new[] { "ls_bridge.dll", "libls_bridge.so", "libls_bridge.dylib" })
                            candidates.Add(Path.Combine(dir, f));
                    foreach (var c in candidates)
                        if (File.Exists(c) && NativeLibrary.TryLoad(c, out IntPtr handle)) return handle;
                    return IntPtr.Zero;   // fall back to the normal search
                });
        }

        // MiniDungeons with its wall count open to the designer. The game
        // fixes the walls, but the values code must still handle an amount
        // (a fixed number or a range), so these tests open it.
        static GameDefinition WallsEditable()
        {
            GameDefinition g = MiniDungeons.Create();
            g.FindParam("wall", "count").Editable = true;
            return g;
        }

        // The Monster cases rule: the hero lives or dies as asked with the
        // best, average and worst case. Paper map8 can be survived with the
        // average case but not with the worst case.
        static void TestMonsterCases()
        {
            Console.WriteLine("the monster cases rule asks how the hero does with weak and strong monsters");
            GameDefinition game = MiniDungeons.Create();
            Level map8 = LevelFile.Load(game, PaperLevel(8)).Level;
            Check cases = null;
            foreach (Check c in game.Goal.Checks)
                if (c.Kind == CheckKind.Cases) cases = c;
            Check(cases != null, "MiniDungeons has the rule");

            CheckResult any = Checks.Measure(game, map8, cases);
            Check(!any.Ran, "with every case on Any it does not run");

            // MiniDungeons offers only the worst case; the check knows the
            // average case too, so the test adds it.
            cases.Settings.Add(Def.Choice("average", "Average case", new[] { "Any", "Lives", "Dies" }, 0));
            game.CheckSetting("cases", "average").Value = 1;   // lives
            game.CheckSetting("cases", "worst").Value = 2;     // dies
            CheckResult fair = Checks.Measure(game, map8, cases);
            Check(fair.Ran && fair.Passed, "map8: lives with the average case and dies with the worst case");
            CheckEq(fair.Value, 2, "two cases were asked about");

            game.CheckSetting("cases", "worst").Value = 1;     // lives
            CheckResult strong = Checks.Measure(game, map8, cases);
            Check(strong.Ran && !strong.Passed, "map8 does not keep 'lives with the worst case'");
        }

        static void TestDesignerValues()
        {
            Console.WriteLine("designer values are kept and put back, inside their limits");
            GameDefinition changed = WallsEditable();
            changed.CheckSetting("threats_on_way", "max").Value = 2;
            Param walls = changed.FindParam("wall", "count");
            walls.Random = false; walls.Value = 60;
            changed.CheckSetting("distance", "min").Value = 18;
            changed.CheckSetting("threats_on_way", "enabled").Value = 1;
            changed.Generator.TryLimit.Value = 80;

            List<ValueEntry> entries = DesignerValues.Capture(changed);
            Check(entries.Count > 0, "there are values to keep");
            Check(entries.TrueForAll(e => e.Path != "object/hero/moves"), "fixed values are not kept");
            // MiniDungeons' core rules are fixed, so they are not designer values.
            foreach (string rule in new[] { "object/map/width", "object/map/height", "object/hero/hp", "object/hero/max_hp",
                                            "object/monster/damage", "object/potion/heal", "object/treasure/value",
                                            "object/monster/count", "object/treasure/count", "object/potion/count" })
                Check(entries.TrueForAll(e => e.Path != rule), "the rule " + rule + " is not a designer value");
            Check(entries.TrueForAll(e => e.Path != "check/connectivity/enabled"), "fixed check settings are not kept");
            Check(entries.TrueForAll(e => e.Path != "check/survival/random"),
                  "the survival order counts damage like the game, so it is not a designer value");

            GameDefinition fresh = WallsEditable();
            CheckEq(DesignerValues.Apply(fresh, entries), entries.Count, "every entry is used");
            List<ValueEntry> back = DesignerValues.Capture(fresh);
            CheckEq(back.Count, entries.Count, "same number of values");
            for (int i = 0; i < Math.Min(back.Count, entries.Count); ++i)
            {
                ValueEntry a = entries[i], b = back[i];
                Check(a.Path == b.Path && a.Value == b.Value && a.Random == b.Random && a.Lo == b.Lo && a.Hi == b.Hi,
                      "value " + a.Path + " comes back the same");
            }
            CheckEq(fresh.CheckSetting("threats_on_way", "max").Value, 2, "threats setting");
            CheckEq(fresh.FindParam("wall", "count").Random, false, "walls switched to a fixed number");
            CheckEq(fresh.CheckSetting("distance", "min").Value, 18, "distance setting");
            CheckEq(fresh.Generator.TryLimit.Value, 80, "try limit");

            // Values that no longer exist are skipped.
            GameDefinition other = WallsEditable();
            var unknown = new List<ValueEntry>
            {
                new ValueEntry { Path = "object/dragon/count", Value = 3 },
                new ValueEntry { Path = "check/distance/no_such_setting", Value = 3 },
                new ValueEntry { Path = "something else", Value = 3 },
                null,
            };
            CheckEq(DesignerValues.Apply(other, unknown), 0, "unknown entries are skipped");
            CheckEq(DesignerValues.Apply(other, null), 0, "no list is fine");

            // Fixed values stay as the programmer wrote them.
            var fixedOnes = new List<ValueEntry>
            {
                new ValueEntry { Path = "object/hero/moves", Value = 5 },
                new ValueEntry { Path = "object/entrance/count", Value = 3 },
                new ValueEntry { Path = "object/hero/hp", Value = 25 },
                new ValueEntry { Path = "object/monster/damage", Random = true, Lo = 3, Hi = 20 },
                new ValueEntry { Path = "object/monster/count", Value = 11 },
            };
            CheckEq(DesignerValues.Apply(other, fixedOnes), 0, "fixed values cannot be set");
            CheckEq(other.FindParam("monster", "count").Value, 8, "monster count stays 8");
            CheckEq(other.FindParam("entrance", "count").Value, 1, "entrance count stays 1");
            CheckEq(other.FindParam("hero", "hp").Value, 40, "start HP stays 40");
            Check(other.FindParam("monster", "damage").Lo == 5 && other.FindParam("monster", "damage").Hi == 14,
                  "damage stays 5 to 14");

            // Values outside the limits are pulled back inside them.
            var wild = new List<ValueEntry>
            {
                new ValueEntry { Path = "check/distance/min", Value = 999 },
                new ValueEntry { Path = "check/threats_on_way/max", Value = -5 },
                new ValueEntry { Path = "object/wall/count", Random = true, Lo = 900, Hi = -10 },
                new ValueEntry { Path = "check/distance/enabled", Value = 7 },
                new ValueEntry { Path = "check/survival/random", Value = 9 },
            };
            // The survival order's damage counting is fixed (like the game), so
            // its entry is not used.
            CheckEq(DesignerValues.Apply(other, wild), 4, "the four values the designer can set are used");
            Param minSteps = other.CheckSetting("distance", "min");
            CheckEq(minSteps.Value, minSteps.Max, "too many steps is cut to the maximum");
            Param maxThreats = other.CheckSetting("threats_on_way", "max");
            CheckEq(maxThreats.Value, maxThreats.Min, "a negative value is raised to the minimum");
            CheckEq(other.CheckSetting("survival", "random").Value, 0, "a fixed choice is not changed");
            Param wallRange = other.FindParam("wall", "count");
            Check(wallRange.Lo == wallRange.Min && wallRange.Hi == wallRange.Max,
                  "a swapped, too wide range is put in order and cut to the limits");
            CheckEq(other.CheckSetting("distance", "enabled").Value, 1, "a toggle becomes 0 or 1");

            // Finding a value's default by its path, and comparing values.
            GameDefinition mine = WallsEditable(), theirs = WallsEditable();
            Dictionary<string, Param> defaults = DesignerValues.ByPath(theirs);
            CheckEq(defaults.Count, DesignerValues.Capture(theirs).Count, "one path per designer value");
            Param aWalls = mine.FindParam("wall", "count");
            string wallPath = DesignerValues.ObjectPath(mine.FindObject("wall"), aWalls);
            Check(DesignerValues.SameValue(aWalls, defaults[wallPath]), "an unchanged value is the same as its default");
            aWalls.Hi += 1;
            Check(!DesignerValues.SameValue(aWalls, defaults[wallPath]), "a changed range differs from its default");
            aWalls.Hi -= 1;
            aWalls.Value += 5;   // a random amount does not use its fixed number
            Check(DesignerValues.SameValue(aWalls, defaults[wallPath]), "a random amount compares only its range");
            aWalls.Random = false;
            Check(!DesignerValues.SameValue(aWalls, defaults[wallPath]), "switching to a fixed number is a change");
            Check(defaults.ContainsKey(DesignerValues.CheckPath(theirs.Goal.Checks[1], theirs.Goal.Checks[1].Settings[1])),
                  "check settings have paths");
            Check(defaults.ContainsKey(DesignerValues.GeneratorPath(theirs.Generator.TryLimit)), "the try limit has a path");
        }

        public static int Main(string[] args)
        {
            // --personas [levels] [first number] measures the personas on
            // generated levels instead of running the tests (PersonaReport.cs).
            int personas = Array.IndexOf(args, "--personas");
            if (personas >= 0)
            {
                string[] rest = args.Skip(personas + 1).ToArray();
                root = FindRoot(args.Take(personas).ToArray());
                SetupBridgeSearch();
                if (!GeneratorSource.BridgeAvailable(out string missing))
                {
                    Console.WriteLine(missing);
                    return 1;
                }
                int count = rest.Length > 0 && int.TryParse(rest[0], out int c) ? c : 300;
                ulong first = rest.Length > 1 && ulong.TryParse(rest[1], out ulong f) ? f : 1000;
                PersonaReport.Run(ScriptDir, count, first);
                return 0;
            }

            // --corners [levels] [first number] measures the combined players
            // instead of running the tests (CornerReport.cs).
            int corners = Array.IndexOf(args, "--corners");
            if (corners >= 0)
            {
                string[] rest = args.Skip(corners + 1).ToArray();
                root = FindRoot(args.Take(corners).ToArray());
                SetupBridgeSearch();
                if (!GeneratorSource.BridgeAvailable(out string missing))
                {
                    Console.WriteLine(missing);
                    return 1;
                }
                int count = rest.Length > 0 && int.TryParse(rest[0], out int c) ? c : 300;
                ulong first = rest.Length > 1 && ulong.TryParse(rest[1], out ulong f) ? f : 1000;
                CornerReport.Run(ScriptDir, count, first);
                return 0;
            }

            // --loop [searches] [first number] [tries] measures the guided change loop
            // instead of running the tests (LoopReport.cs).
            int loopAt = Array.IndexOf(args, "--loop");
            if (loopAt >= 0)
            {
                string[] rest = args.Skip(loopAt + 1).ToArray();
                root = FindRoot(args.Take(loopAt).ToArray());
                SetupBridgeSearch();
                if (!GeneratorSource.BridgeAvailable(out string missing))
                {
                    Console.WriteLine(missing);
                    return 1;
                }
                int count = rest.Length > 0 && int.TryParse(rest[0], out int c) ? c : 20;
                ulong first = rest.Length > 1 && ulong.TryParse(rest[1], out ulong f) ? f : 5000;
                int tries = rest.Length > 2 && int.TryParse(rest[2], out int t) ? t : 0;
                LoopReport.Run(ScriptDir, LevelDir, count, first, tries);
                return 0;
            }

            // --square [levels] [first number] [file] measures the points of the
            // square instead of running the tests (SquareReport.cs).
            int square = Array.IndexOf(args, "--square");
            if (square >= 0)
            {
                string[] rest = args.Skip(square + 1).ToArray();
                root = FindRoot(args.Take(square).ToArray());
                SetupBridgeSearch();
                if (!GeneratorSource.BridgeAvailable(out string missing))
                {
                    Console.WriteLine(missing);
                    return 1;
                }
                int count = rest.Length > 0 && int.TryParse(rest[0], out int c) ? c : 300;
                ulong first = rest.Length > 1 && ulong.TryParse(rest[1], out ulong f) ? f : 1000;
                SquareReport.Run(ScriptDir, count, first, rest.Length > 2 ? rest[2] : "");
                return 0;
            }

            // --table [levels] [first number] [file], --ranges [file] and
            // --find fight,treasure ... are about the designer's square goal
            // (SquareTable.cs).
            int table = Array.IndexOf(args, "--table"), ranges = Array.IndexOf(args, "--ranges"), find = Array.IndexOf(args, "--find");
            if (table >= 0 || ranges >= 0 || find >= 0)
            {
                int at = Math.Max(table, Math.Max(ranges, find));
                string[] rest = args.Skip(at + 1).ToArray();
                root = FindRoot(args.Take(at).ToArray());
                if (ranges >= 0)
                {
                    SquareTable.Ranges(LevelDir, rest.Length > 0 ? rest[0] : "");
                    return 0;
                }
                SetupBridgeSearch();
                if (!GeneratorSource.BridgeAvailable(out string missing))
                {
                    Console.WriteLine(missing);
                    return 1;
                }
                if (find >= 0)
                {
                    SquareTable.Find(ScriptDir, LevelDir, rest.ToList());
                    return 0;
                }
                int count = rest.Length > 0 && int.TryParse(rest[0], out int c) ? c : 300;
                ulong first = rest.Length > 1 && ulong.TryParse(rest[1], out ulong f) ? f : 1000;
                SquareTable.Make(ScriptDir, LevelDir, count, first, rest.Length > 2 ? rest[2] : "");
                return 0;
            }

            // --evaluate [searches] [file] measures the generator's levels on new
            // numbers instead of running the tests (Evaluation.cs).
            int evaluate = Array.IndexOf(args, "--evaluate");
            if (evaluate >= 0)
            {
                string[] rest = args.Skip(evaluate + 1).ToArray();
                root = FindRoot(args.Take(evaluate).ToArray());
                SetupBridgeSearch();
                if (!GeneratorSource.BridgeAvailable(out string missing))
                {
                    Console.WriteLine(missing);
                    return 1;
                }
                Evaluation.Run(ScriptDir, rest.Length > 0 && int.TryParse(rest[0], out int n) ? n : 100,
                               rest.Length > 1 ? rest[1] : "");
                return 0;
            }

            // --scales [levels] measures the bend of each scale instead of
            // running the tests (ScaleCalibration.cs).
            int scales = Array.IndexOf(args, "--scales");
            if (scales >= 0)
            {
                string[] rest = args.Skip(scales + 1).ToArray();
                root = FindRoot(args.Take(scales).ToArray());
                SetupBridgeSearch();
                if (!GeneratorSource.BridgeAvailable(out string missing))
                {
                    Console.WriteLine(missing);
                    return 1;
                }
                ScaleCalibration.Run(ScriptDir, rest.Length > 0 && int.TryParse(rest[0], out int n) ? n : 300);
                return 0;
            }

            // --calibrate [check ids] measures the limits of the designer's
            // rules instead of running the tests (Calibrate.cs).
            int flag = Array.IndexOf(args, "--calibrate");
            bool calibrate = flag >= 0;
            var only = new List<string>();
            if (calibrate)
            {
                only = args.Skip(flag + 1).ToList();
                args = args.Take(flag).ToArray();
            }
            root = FindRoot(args);
            SetupBridgeSearch();
            if (!GeneratorSource.BridgeAvailable(out string problem)) Console.WriteLine("note: " + problem);
            if (calibrate)
            {
                Calibrate.Run(ScriptDir, only);
                return 0;
            }

            TestDefinitionsAreValid();
            TestGeneratorValues();
            TestCopiesAreIndependent();
            TestSeed42MatchesGolden();
            TestPaperLevelsLoad();
            TestLevelFileErrors();
            TestMiniDungeonsGenerator();
            TestRules();
            TestRulesMatchCpp();
            TestChecksOnPaperLevels();
            TestChecksFailWithReasons();
            TestGenerationLoopWithFakeSource();
            TestGenerationLoop();
            TestOtherDefinition();
            TestDesignerValues();
            TestSolverOnPaperLevels();
            TestSolverWhenSurvivalIsImpossible();
            TestRunChainOnPaperLevels();
            TestGenerationLoopRejectsUnsurvivable();
            TestRunIsRepeatable();
            TestSolverFateIsTheRealGame();
            TestMonsterCases();
            TestLevelNames();
            TestIcons();
            TestFlavorLines();
            TestPlayRun();
            TestPersonas();
            TestSpectrum();
            TestCombinedPlayer();
            TestAgentChoices();
            TestAgentsDoNotSeeDamage();
            TestAgentsOnPaperLevels();
            TestPilots();
            TestPersonasPlayAsIntended();
            TestPriceMeasures();
            TestTreasuresLeft();
            TestMapFacts();
            TestSquare();
            TestCounterparts();
            TestFactRange();
            TestPointTable();
            TestDecidingPrice();
            TestDefaultRange();
            TestOfferedValues();
            TestSquareGoalValues();
            TestSquareGoalOnLevels();
            TestSideCard();
            TestFixedAmounts();
            TestChangeLoop();

            if (failures == 0)
            {
                Console.WriteLine("All tests passed.");
                return 0;
            }
            Console.WriteLine(failures + " check(s) failed.");
            return 1;
        }
    }
}
