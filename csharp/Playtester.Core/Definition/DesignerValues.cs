// Part 1 helper: the designer's values as a flat list.
//
// The definition holds the designer's values inside its objects and checks.
// This file copies them out as a simple list and puts them back onto a fresh
// copy of the game. Unity uses it to keep the values when it reloads its
// scripts, and to hand the level and its values to the game when the
// designer presses Play. Only values the designer can change are copied: a
// fixed value always comes from the programmer's definition.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    // One value. Path says where it lives:
    //   "object/<object id>/<param id>"  a property or placement value
    //   "check/<check id>/<param id>"    a check setting
    //   "square/<measure or fact>/<param id>"  the range of a price or a map fact
    //                                    of the square ("square/hp_at_exit/min").
    //                                    The point itself is a check setting
    //                                    ("check/square/fight").
    //   "generator/<param id>"           the generation loop's try limit
    [Serializable]
    public class ValueEntry
    {
        public string Path = "";
        public int Value;
        public bool Random;
        public int Lo, Hi;
    }

    public static class DesignerValues
    {
        // Every value the designer can change, in definition order.
        public static List<ValueEntry> Capture(GameDefinition game)
        {
            var list = new List<ValueEntry>();
            foreach (var (path, p) in Editable(game))
                list.Add(new ValueEntry { Path = path, Value = p.Value, Random = p.Random, Lo = p.Lo, Hi = p.Hi });
            return list;
        }

        // Puts the values onto the game. An entry whose value no longer exists,
        // or can no longer be changed, is skipped; values are kept inside the
        // param's limits. Returns how many entries were used.
        public static int Apply(GameDefinition game, IEnumerable<ValueEntry> entries)
        {
            if (entries == null) return 0;
            Dictionary<string, Param> byPath = ByPath(game);

            int used = 0;
            foreach (ValueEntry e in entries)
            {
                if (e == null || !byPath.TryGetValue(e.Path, out Param p)) continue;
                SetClamped(p, e);
                ++used;
            }
            return used;
        }

        static void SetClamped(Param p, ValueEntry e)
        {
            switch (p.Type)
            {
                case ParamType.Choice:
                    p.Value = Clamp(e.Value, 0, Math.Max(0, p.Options.Count - 1));
                    break;
                case ParamType.Toggle:
                    p.Value = e.Value != 0 ? 1 : 0;
                    break;
                case ParamType.Amount:
                    p.Value = Clamp(e.Value, p.Min, p.Max);
                    p.Random = e.Random;
                    p.Lo = Clamp(Math.Min(e.Lo, e.Hi), p.Min, p.Max);
                    p.Hi = Clamp(Math.Max(e.Lo, e.Hi), p.Min, p.Max);
                    break;
                default:
                    p.Value = Clamp(e.Value, p.Min, p.Max);
                    break;
            }
        }

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);

        // Where a value lives, as a path (see ValueEntry).
        public static string ObjectPath(ObjectDef o, Param p) => "object/" + o.Id + "/" + p.Id;
        public static string CheckPath(Check c, Param p) => "check/" + c.Id + "/" + p.Id;
        public static string SquarePath(PointMeasure m, Param p) => "square/" + m.Id + "/" + p.Id;
        public static string SquarePath(PointFact f, Param p) => "square/" + f.Fact + "/" + p.Id;
        public static string GeneratorPath(Param p) => "generator/" + p.Id;

        // Every value the designer can change, by its path. The window uses it
        // to find a value's default in a fresh copy of the game.
        public static Dictionary<string, Param> ByPath(GameDefinition game)
        {
            var map = new Dictionary<string, Param>();
            foreach (var (path, p) in Editable(game)) map[path] = p;
            return map;
        }

        // True when two params hold the same value. A random amount compares
        // its range, a fixed one its number.
        public static bool SameValue(Param a, Param b)
        {
            if (a == null || b == null) return a == b;
            if (a.Type == ParamType.Amount)
            {
                if (a.Random != b.Random) return false;
                return a.Random ? a.Lo == b.Lo && a.Hi == b.Hi : a.Value == b.Value;
            }
            return a.Value == b.Value;
        }

        // The designer's values with their paths, in definition order.
        static IEnumerable<(string, Param)> Editable(GameDefinition game)
        {
            foreach (ObjectDef o in game.Objects)
            {
                foreach (Param p in o.Properties)
                    if (p.Editable) yield return (ObjectPath(o, p), p);
                foreach (Param p in o.Placement)
                    if (p.Editable) yield return (ObjectPath(o, p), p);
            }
            foreach (Check c in game.Goal.Checks)
                foreach (Param p in c.Settings)
                    if (p.Editable) yield return (CheckPath(c, p), p);
            if (game.Square != null)
            {
                foreach (PointMeasure m in game.Square.Measures)
                    foreach (Param p in m.Range)
                        if (p.Editable) yield return (SquarePath(m, p), p);
                foreach (PointFact f in game.Square.Facts)
                    foreach (Param p in f.Range)
                        if (p.Editable) yield return (SquarePath(f, p), p);
            }
            Param tries = game.Generator.TryLimit;
            if (tries != null && tries.Editable) yield return (GeneratorPath(tries), tries);
        }
    }
}
