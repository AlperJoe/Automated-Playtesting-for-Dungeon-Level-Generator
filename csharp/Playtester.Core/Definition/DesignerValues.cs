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
            var byPath = new Dictionary<string, Param>();
            foreach (var (path, p) in Editable(game)) byPath[path] = p;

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

        // The designer's values with their paths, in definition order.
        static IEnumerable<(string, Param)> Editable(GameDefinition game)
        {
            foreach (ObjectDef o in game.Objects)
            {
                foreach (Param p in o.Properties)
                    if (p.Editable) yield return ("object/" + o.Id + "/" + p.Id, p);
                foreach (Param p in o.Placement)
                    if (p.Editable) yield return ("object/" + o.Id + "/" + p.Id, p);
            }
            foreach (Check c in game.Goal.Checks)
                foreach (Param p in c.Settings)
                    if (p.Editable) yield return ("check/" + c.Id + "/" + p.Id, p);
            Param tries = game.Generator.TryLimit;
            if (tries != null && tries.Editable) yield return ("generator/" + tries.Id, tries);
        }
    }
}
