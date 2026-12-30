// Tests for the point table (PointTable): its file, and that it agrees with
// playing.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    public static partial class Program
    {
        // A game with the point table that is in the repository.
        static GameDefinition WithTable()
        {
            GameDefinition game = MiniDungeons.Create();
            string problem = PointTable.LoadFor(game, LevelDir);
            Check(problem.Length == 0, problem);
            return game;
        }

        static void TestPointTable()
        {
            Console.WriteLine("the point table is written and read, and it agrees with playing");
            GameDefinition game = WithTable();
            PointTable t = game.Square.Table;
            CheckEq(t.Points.Count, 441, "steps of 5 on both scales");
            CheckEq(t.Levels, 300, "the 300 development levels");
            string text = t.Write("a comment\nof two lines");
            PointTable again = PointTable.Read(text, out string problem);
            Check(again != null, "it can be read again: " + problem);
            if (again != null) CheckEq(again.Write("a comment\nof two lines"), text, "and says the same");
            Check(PointTable.Read(text.Replace("price hp_at_exit ", "price hp_at_exit x "), out problem) == null && problem.Contains("line"), "a broken line is named: " + problem);
            Check(PointTable.Read("", out problem) == null && problem.Length > 0, "an empty table is a problem");
            Check(PointTable.LoadFor(MiniDungeons.Create(), Path.Combine(root, "nowhere")).Contains("missing"), "a missing file is a problem");
            foreach (var (h, at) in new[] { (0.0, 0.0), (2.4, 0), (2.5, 5), (52, 50), (99, 100), (140, 100), (-3, 0) })
                CheckEq(PointTable.Snap(h), at, h + " moves to " + at);

            // Every point plays the first level again. When this fails after
            // a change to a persona, a bend, a measure or the generator, make
            // the table again (--table).
            if (!BridgeOrSkip()) return;
            using (var source = new GeneratorSource())
            {
                Check(source.Load(Path.Combine(ScriptDir, game.Generator.Script)), "load: " + source.Error);
                Level level = source.Generate(game, t.Seeds[0]);
                PointTable now = SquareTable.Make(game, new List<(Level, ulong)> { (level, t.Seeds[0]) }, t.First);
                foreach (var f in now.Facts) CheckEq(f.Value[0], t.Facts[f.Key][0], "the table is up to date: " + f.Key);
                for (int p = 0; p < now.Points.Count; ++p)
                {
                    PointRow a = now.Points[p], b = t.Points[p];
                    CheckEq(a.Reached[0], b.Reached[0], "the table is up to date: " + string.Join(",", a.Handles) + " reached the exit");
                    foreach (var v in a.Prices)
                        CheckEq(v.Value[0], b.Prices[v.Key][0], "the table is up to date: " + string.Join(",", a.Handles) + " " + v.Key);
                }
            }
        }
    }
}
