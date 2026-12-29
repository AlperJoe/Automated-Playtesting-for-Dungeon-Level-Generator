// Plays a point on the square (PlayerSquare) and reads what its wish costs on
// a level. The point's player, the neutral player and, for a measure between
// two players, the other player all play the same level with the same seed,
// so every monster deals them the same damage and a difference between them
// comes from how they play.

using System.Collections.Generic;

namespace Playtester.Core
{
    // One measure of a point on one level.
    public class PointValue
    {
        public PointMeasure Measure;
        public double Value;       // what the point's player got
        public double Neutral;     // what the neutral player gets when it is measured the same way
        public bool Differs => Value != Neutral;
    }

    // A point's game on one level, with its measures. The map facts stand
    // apart, because no agent made them.
    public class PointResult
    {
        public List<double> Handles = new List<double>();
        public Persona Player;
        public Playtrace Game, NeutralGame;
        public List<PointValue> Values = new List<PointValue>();       // the measures the point's sides pick
        public List<MapFact> Facts = new List<MapFact>();              // every fact of the level, as information
        public List<string> FactsInPlace = new List<string>();         // the names of the facts the point uses in place of an agent's result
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
            Persona player = Player(game, handles), neutral = game.Square == null ? null : game.FindPersona(game.Square.Neutral);
            if (player == null || neutral == null) return null;
            var r = new PointResult
            {
                Handles = new List<double>(handles),
                Player = player,
                Game = Agents.Play(game, level, seed, player),
                NeutralGame = Agents.Play(game, level, seed, neutral),
                Facts = Facts(game, level),
            };
            foreach (PointMeasure m in game.Square.MeasuresAt(handles))
            {
                Playtrace other = m.Other.Count > 0 ? Agents.Play(game, level, seed, Player(game, m.Other)) : null;
                r.Values.Add(Read(game, level, m, r.Game, r.NeutralGame, other));
            }
            foreach (PointFact f in game.Square.FactsAt(handles)) r.FactsInPlace.Add(f.Fact);
            return r;
        }

        // Reads one measure from games that were already played, all on
        // `level` with the same seed. `other` is needed only for a measure
        // between two players.
        public static PointValue Read(GameDefinition game, Level level, PointMeasure m, Playtrace t, Playtrace neutral,
                                      Playtrace other = null)
        {
            return new PointValue
            {
                Measure = m,
                Value = Number(game, level, m.Measure, t, neutral, other),
                Neutral = Number(game, level, m.Measure, neutral, neutral, other),
            };
        }

        static double Number(GameDefinition game, Level level, string name, Playtrace t, Playtrace neutral, Playtrace other)
        {
            if (Measures.IsCompared(name)) return Measures.Against(game, level, t, neutral, name);
            if (Measures.IsBetween(game, name)) return other == null ? double.NaN : Measures.Between(game, level, t, other, name);
            return Measures.Of(game, level, t, name);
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
