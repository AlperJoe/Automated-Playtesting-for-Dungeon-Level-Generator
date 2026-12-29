// Plays a point on the square (PlayerSquare) and reads what its wishes cost
// on a level. The point's player plays beside its counterparts, one for each
// scale whose wish a measure prices. All of them play the same level with
// the same seed, so every monster deals them the same damage and a
// difference between two of them comes from how they play.

using System.Collections.Generic;

namespace Playtester.Core
{
    // One measure of a point on one level.
    public class PointValue
    {
        public PointMeasure Measure;
        public double Value;           // what the point's player got
        public double Counterpart;     // what its counterpart gets when it is measured the same way (0 for a price)
        public bool Differs => Value != Counterpart;
    }

    // A point's game on one level, with its measures. The map facts stand
    // apart, because no agent made them.
    public class PointResult
    {
        public List<double> Handles = new List<double>();
        public Persona Player;
        public Playtrace Game;
        // The counterparts' games, by the scale whose handle is at 50. Only
        // the scales that one of the point's measures names.
        public Dictionary<string, Playtrace> Counterparts = new Dictionary<string, Playtrace>();
        public List<PointValue> Values = new List<PointValue>();       // the measures the point's sides pick
        public List<MapFact> Facts = new List<MapFact>();              // every fact of the level, as information
        public List<string> FactsInPlace = new List<string>();         // the names of the facts the point uses in place of an agent's result
        public bool FactsInRange = true;                               // each of those facts lies in its range
    }

    public static class PointPlay
    {
        // The player at a point of the game's square, or null when the game
        // has no square or a scale is missing.
        public static Persona Player(GameDefinition game, IList<double> handles)
        {
            return game.Square == null ? null : Spectrum.Combine(game, game.Square.Scales, handles);
        }

        // Plays the point on the level and reads its measures and the level's
        // facts. Null when the point has no player.
        public static PointResult Play(GameDefinition game, Level level, ulong seed, IList<double> handles)
        {
            Persona player = Player(game, handles);
            if (player == null) return null;
            var r = new PointResult
            {
                Handles = new List<double>(handles),
                Player = player,
                Game = Agents.Play(game, level, seed, player),
                Facts = Facts(game, level),
            };
            foreach (PointMeasure m in game.Square.MeasuresAt(handles))
            {
                if (!r.Counterparts.TryGetValue(m.Scale, out Playtrace counterpart))
                {
                    counterpart = Agents.Play(game, level, seed, Player(game, game.Square.Counterpart(handles, m.Scale)));
                    r.Counterparts[m.Scale] = counterpart;
                }
                r.Values.Add(Read(game, level, m, r.Game, counterpart));
            }
            foreach (PointFact f in game.Square.FactsAt(handles))
            {
                r.FactsInPlace.Add(f.Fact);
                MapFact fact = r.Facts.Find(x => x.Name == f.Fact);
                r.FactsInRange &= fact != null && f.InRange(fact.Value);
            }
            return r;
        }

        // Reads one measure from two games that were already played on
        // `level` with the same seed: the point's and its counterpart's on
        // the measure's scale.
        public static PointValue Read(GameDefinition game, Level level, PointMeasure m, Playtrace t, Playtrace counterpart)
        {
            double Number(Playtrace of) => Measures.IsCompared(game, m.Measure)
                ? Measures.Against(game, level, of, counterpart, m.Measure)
                : Measures.Of(game, level, of, m.Measure);
            return new PointValue { Measure = m, Value = Number(t), Counterpart = Number(counterpart) };
        }

        // The square's map facts for a level, with their words. No agent plays.
        public static List<MapFact> Facts(GameDefinition game, Level level)
        {
            var facts = new List<MapFact>();
            if (game.Square == null) return facts;
            foreach (PointFact f in game.Square.Facts)
            {
                MapFact fact = MapFacts.Of(game, level, f.Fact);
                if (fact == null) continue;
                fact.Label = f.Label;
                fact.Unit = f.Unit;
                facts.Add(fact);
            }
            return facts;
        }
    }
}
