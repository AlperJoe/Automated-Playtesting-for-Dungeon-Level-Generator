// The point table: what the player at every point of the square paid on the
// development levels. The tool reads from it which price decides at a point,
// that price's default range and the ranges it can offer (SquareGoal), so the
// editor never has to play those games itself.
//
// Points lie on steps of 5 on every scale. For each point and each level the
// table holds whether the player reached the goal and the value of each
// measure the point picks. The map facts are the same for every player, so
// they are held once for each level.
//
// Playtester.Tests --table makes the table and writes it to the file that
// PlayerSquare.TableFile names. It is plain text:
//
//   game minidungeons
//   levels 300 1000 97          how many, the first level number, the step
//   seeds 1000 1097 ...         the number that made each level
//   fact shortest_way 22 17 ... one value for each level
//   point 100 50 1101...        the handles; 1 where the player reached the goal
//   price hp_at_exit 9 12 ...   of the point above, one value for each level
//
// Lines that start with # are comments. Make the table again after a change
// to the generator, a persona, a scale's bend or a measure.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Playtester.Core
{
    // One point of the table, over all its levels.
    public class PointRow
    {
        public List<int> Handles = new List<int>();
        public bool[] Reached = new bool[0];                                         // per level: the player reached the goal
        public Dictionary<string, int[]> Prices = new Dictionary<string, int[]>();   // per measure id of the point, one value a level
    }

    public class PointTable
    {
        public const int Step = 5;   // between two points on a scale

        public string Game = "";
        public ulong First, Spacing;                                                 // the level numbers: First + i * Spacing
        public List<ulong> Seeds = new List<ulong>();                                // the number that made each level
        public Dictionary<string, int[]> Facts = new Dictionary<string, int[]>();    // per map fact, one value a level
        public List<PointRow> Points = new List<PointRow>();

        public int Levels => Seeds.Count;

        readonly Dictionary<string, PointRow> byHandles = new Dictionary<string, PointRow>();

        // The row of a point, or null when the table does not have it.
        public PointRow At(IList<double> handles)
        {
            if (handles == null) return null;
            if (byHandles.Count != Points.Count) Index();
            var whole = new List<int>();
            foreach (double h in handles)
            {
                if (h != Math.Round(h)) return null;
                whole.Add((int)h);
            }
            return byHandles.TryGetValue(string.Join(" ", whole), out PointRow row) ? row : null;
        }

        void Index()
        {
            byHandles.Clear();
            foreach (PointRow p in Points) byHandles[string.Join(" ", p.Handles)] = p;
        }

        // The nearest handle that the table has.
        public static double Snap(double handle)
        {
            double h = Math.Round(handle / Step, MidpointRounding.AwayFromZero) * Step;
            return h < 0 ? 0 : h > 100 ? 100 : h;
        }

        // ── The file ────────────────────────────────────────────────────────

        public string Write(string comment = "")
        {
            var text = new StringBuilder();
            foreach (string line in comment.Split('\n'))
                if (line.Length > 0) text.Append("# ").Append(line).Append('\n');
            text.Append("game ").Append(Game).Append('\n');
            text.Append("levels ").Append(Levels).Append(' ').Append(First).Append(' ').Append(Spacing).Append('\n');
            text.Append("seeds ").Append(string.Join(" ", Seeds)).Append('\n');
            foreach (var f in Facts) text.Append("fact ").Append(f.Key).Append(' ').Append(string.Join(" ", f.Value)).Append('\n');
            foreach (PointRow p in Points)
            {
                text.Append("point ").Append(string.Join(" ", p.Handles)).Append(' ');
                foreach (bool r in p.Reached) text.Append(r ? '1' : '0');
                text.Append('\n');
                foreach (var v in p.Prices) text.Append("price ").Append(v.Key).Append(' ').Append(string.Join(" ", v.Value)).Append('\n');
            }
            return text.ToString();
        }

        // Reads a table from its text. Null, with the reason in `problem`,
        // when a line cannot be read or does not have a value for every level.
        public static PointTable Read(string text, out string problem)
        {
            var t = new PointTable();
            PointRow point = null;
            int count = -1, number = 0;
            problem = "";
            foreach (string raw in text.Split('\n'))
            {
                ++number;
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                string[] w = line.Split(' ');
                bool ok = w.Length > 1;
                switch (w[0])
                {
                    case "game":
                        if (ok) t.Game = w[1];
                        break;
                    case "levels":
                        ok = w.Length == 4 && int.TryParse(w[1], out count) && ulong.TryParse(w[2], out t.First) &&
                             ulong.TryParse(w[3], out t.Spacing);
                        break;
                    case "seeds":
                        for (int i = 1; ok && i < w.Length; ++i)
                        {
                            ok = ulong.TryParse(w[i], out ulong s);
                            t.Seeds.Add(s);
                        }
                        ok &= t.Seeds.Count == count;
                        break;
                    case "fact":
                    case "price":
                    {
                        int[] values = Values(w, count);
                        ok = values != null && (w[0] == "fact" || point != null);
                        if (ok) (w[0] == "fact" ? t.Facts : point.Prices)[w[1]] = values;
                        break;
                    }
                    case "point":
                        point = new PointRow { Reached = new bool[Math.Max(0, count)] };
                        for (int i = 1; ok && i < w.Length - 1; ++i)
                        {
                            ok = int.TryParse(w[i], out int h);
                            point.Handles.Add(h);
                        }
                        ok &= point.Handles.Count > 0 && w[w.Length - 1].Length == count;
                        for (int i = 0; ok && i < count; ++i) point.Reached[i] = w[w.Length - 1][i] == '1';
                        t.Points.Add(point);
                        break;
                    default:
                        ok = false;
                        break;
                }
                if (ok) continue;
                problem = "The point table cannot be read at line " + number + ".";
                return null;
            }
            if (t.Levels > 0 && t.Points.Count > 0)
            {
                t.Index();
                return t;
            }
            problem = "The point table is empty.";
            return null;
        }

        // The numbers after a line's first two words, or null when there is
        // not one for each level.
        static int[] Values(string[] words, int count)
        {
            if (words.Length != count + 2) return null;
            var values = new int[count];
            for (int i = 0; i < count; ++i)
                if (!int.TryParse(words[i + 2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out values[i])) return null;
            return values;
        }

        // Loads the table of the game's square from `levelsFolder` (the
        // repository's "levels" folder) and puts it on the square. Returns the
        // problem, or "" when the game has its table or needs none.
        public static string LoadFor(GameDefinition game, string levelsFolder)
        {
            if (game.Square == null || string.IsNullOrEmpty(game.Square.TableFile)) return "";
            string path = Path.Combine(levelsFolder, game.Square.TableFile);
            if (!File.Exists(path)) return "The point table is missing: " + path;
            PointTable t = Read(File.ReadAllText(path), out string problem);
            if (t != null && t.Game != game.Id) problem = "The point table is of another game, '" + t.Game + "'.";
            if (problem.Length > 0) return problem;
            game.Square.Table = t;
            return "";
        }
    }
}
