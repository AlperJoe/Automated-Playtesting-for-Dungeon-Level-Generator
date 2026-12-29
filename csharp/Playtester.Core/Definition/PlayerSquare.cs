// Part 1: a game as pure data. This file holds the square: the points a
// designer can choose on two scales at once, and what each point is measured
// by.
//
// A point is one handle from 0 to 100 on each scale. It is a player
// (Spectrum.Combine). What the point is measured by is the price of its wish
// on a level: what the player has to leave, risk or lose. A price is read
// against the neutral player, who has no wish (the regular player in
// MiniDungeons), or against another player who gives nothing up.
//
// Where the point stands picks its measures. Each measure names the side of
// each scale it belongs to, so in MiniDungeons a point above 50 on the fight
// scale is measured as a fighter, and one below 50 as a cautious player. A
// side can have map facts instead, when its own price is too small to
// measure (the runner's side in MiniDungeons).

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    // Where a handle stands on its scale, against the middle (50). A measure
    // can belong to several of these.
    [Flags]
    public enum ScaleSide
    {
        Below = 1,
        Middle = 2,
        Above = 4,
        Any = Below | Middle | Above,
    }

    // One measure of a point, and the side of each scale that picks it.
    [Serializable]
    public class PointMeasure
    {
        public string Id = "";
        public string Label = "", Unit = "";            // for the designer; the unit is "one|many"
        public string Measure = "";                     // a named measure (Measures): of one game, against the neutral player, or between two players
        public List<ScaleSide> Sides = new List<ScaleSide>();     // per scale of the square, in its order
        // A measure between two players: the handles of the other player, the
        // one who takes what this one leaves.
        public List<double> Other = new List<double>();

        public PointMeasure Clone()
        {
            var m = (PointMeasure)MemberwiseClone();
            m.Sides = new List<ScaleSide>(Sides);
            m.Other = new List<double>(Other);
            return m;
        }
    }

    // One map fact the square shows, and the side of each scale that uses it
    // in place of an agent's result (none when it is only information).
    [Serializable]
    public class PointFact
    {
        public string Fact = "";                        // a map fact's name (MapFacts)
        public string Label = "", Unit = "";
        public List<ScaleSide> Sides = new List<ScaleSide>();     // empty: information only

        public PointFact Clone()
        {
            var f = (PointFact)MemberwiseClone();
            f.Sides = new List<ScaleSide>(Sides);
            return f;
        }
    }

    [Serializable]
    public class PlayerSquare
    {
        public List<string> Scales = new List<string>();    // the scales' ids, in the order of a point's handles
        public string Neutral = "";                         // the id of the persona without a wish
        public List<PointMeasure> Measures = new List<PointMeasure>();
        public List<PointFact> Facts = new List<PointFact>();

        public static ScaleSide SideOf(double handle) => handle < 50 ? ScaleSide.Below : handle > 50 ? ScaleSide.Above : ScaleSide.Middle;

        // The measures of the point, in the square's order. None at a point
        // where no side has one.
        public List<PointMeasure> MeasuresAt(IList<double> handles) => Measures.FindAll(m => On(m.Sides, handles));

        // The map facts the point uses in place of an agent's result.
        public List<PointFact> FactsAt(IList<double> handles) => Facts.FindAll(f => On(f.Sides, handles));

        static bool On(List<ScaleSide> sides, IList<double> handles)
        {
            if (sides.Count == 0 || handles == null || sides.Count != handles.Count) return false;
            for (int i = 0; i < sides.Count; ++i)
                if ((sides[i] & SideOf(handles[i])) == 0) return false;
            return true;
        }

        public PlayerSquare Clone()
        {
            var q = (PlayerSquare)MemberwiseClone();
            q.Scales = new List<string>(Scales);
            q.Measures = Measures.ConvertAll(m => m.Clone());
            q.Facts = Facts.ConvertAll(f => f.Clone());
            return q;
        }
    }
}
