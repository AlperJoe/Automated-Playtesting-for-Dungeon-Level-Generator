// Map facts: how much of something a level contains, read from the map alone.
// No agent plays, so a fact is the same for every player. The tool shows them
// as information beside the agents' results and never as an agent's result.
//
//   "shortest_way"          the steps of the shortest way to the goal
//   "on_shortest_way:<id>"  how many of the object <id> lie on that way
//   "threats_on_way"        the fewest threats the hero must take on any way
//                           to the goal (monsters you must fight)
//
// A level can have several ways of the same, shortest length. The facts use
// the one that the distance check measures and the tool draws
// (Checks.ShortestWay).

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    public class MapFact
    {
        public string Name = "";                    // the fact's name, as above
        public string Label = "", Unit = "";        // for the designer; the unit is "one|many"
        public int Value = -1;                      // -1 when the goal cannot be reached
        public List<int> Cells = new List<int>();   // the way the fact was read from
    }

    public static class MapFacts
    {
        public const string ShortestWay = "shortest_way";
        public const string ThreatsOnWay = "threats_on_way";
        public const string OnShortestWay = "on_shortest_way:";

        // True when `name` is a fact this game can read.
        public static bool Known(GameDefinition game, string name)
        {
            if (name == ShortestWay || name == ThreatsOnWay) return true;
            return !string.IsNullOrEmpty(name) && name.StartsWith(OnShortestWay, StringComparison.Ordinal) &&
                   game.ObjectIndex(name.Substring(OnShortestWay.Length)) >= 0;
        }

        // One fact of a level, or null for a name the game does not know.
        public static MapFact Of(GameDefinition game, Level level, string name)
        {
            if (!Known(game, name)) return null;
            var f = new MapFact { Name = name };
            if (name == ThreatsOnWay)
            {
                f.Value = Checks.ThreatsOnWay(game, level, Checks.StartCell(game, level), Checks.WinCells(game, level), f.Cells);
                return f;
            }
            f.Cells = Checks.ShortestWay(game, level);
            if (f.Cells.Count == 0) return f;
            if (name == ShortestWay)
            {
                f.Value = f.Cells.Count - 1;
                return f;
            }
            int o = game.ObjectIndex(name.Substring(OnShortestWay.Length));
            f.Value = 0;
            foreach (int c in f.Cells)
                if (level.Thing[c] == o) ++f.Value;
            return f;
        }
    }
}
