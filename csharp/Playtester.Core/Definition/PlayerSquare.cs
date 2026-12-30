// Part 1: a game as pure data. This file holds the square: the points a
// designer can choose on two scales at once, and what each point is measured
// by.
//
// A point is one handle from 0 to 100 on each scale. It is a player
// (Spectrum.Combine). A handle away from 50 is a wish, and the point is
// measured by the price of its wishes on a level: what the player has to
// leave, risk or lose.
//
// A point can have a wish on each scale, and each wish has its own price. So
// each measure names the scale whose wish it prices, and it is read against
// the point's counterpart on that scale: the same point with that handle at
// 50. Only that wish differs between the two, so the difference is its
// price. On an axis the counterpart is the player at 50 on every scale (the
// regular player in MiniDungeons).
//
// Where the point stands picks its measures. Each measure names the side of
// each scale it belongs to, so in MiniDungeons a point above 50 on the fight
// scale is measured as a fighter, and one below 50 as a cautious player. A
// side can have map facts instead, when its own price is too small to
// measure (the runner's side in MiniDungeons).
//
// The designer's goal is one point with ranges (Checks/SquareGoal.cs). On
// each side of the point one price decides whether a level is kept: of the
// measures that can decide there (CanDecide), the one that shows up in the
// most development levels. What the players at every point paid on those
// levels is in the point table (Checks/PointTable.cs).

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
        public string Scale = "";                       // the scale whose wish it prices, so the counterpart has this handle at 50
        public string Measure = "";                     // a named measure (Measures): of the point's own game, or against its counterpart
        public List<ScaleSide> Sides = new List<ScaleSide>();     // per scale of the square, in its order
        // It can be the price that decides whether a level is kept. A measure
        // of what the wish buys (HP kept) is a gain, so it never decides.
        public bool CanDecide;
        // The range the designer asks for when it decides: "min" and "max",
        // like a check's limits. SquareGoal.Pick fills it with the point's
        // default range. Empty when the measure cannot decide.
        public List<Param> Range = new List<Param>();

        public PointMeasure Clone()
        {
            var m = (PointMeasure)MemberwiseClone();
            m.Sides = new List<ScaleSide>(Sides);
            m.Range = Def.CloneParams(Range);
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
        // The range the designer asks for on those sides: "min" and "max",
        // like a check's limits. Empty when the fact has no range.
        public List<Param> Range = new List<Param>();
        public int DefaultMin, DefaultMax;              // the range at every point that is newly picked

        // True when `value` lies in the range, or when there is no range. A
        // level whose goal cannot be reached (-1) lies in no range.
        public bool InRange(int value)
        {
            if (Range.Count == 0) return true;
            Param min = Range.Find(p => p.Id == "min"), max = Range.Find(p => p.Id == "max");
            return value >= (min == null ? 0 : min.Value) && value <= (max == null ? int.MaxValue : max.Value);
        }

        public PointFact Clone()
        {
            var f = (PointFact)MemberwiseClone();
            f.Sides = new List<ScaleSide>(Sides);
            f.Range = Def.CloneParams(Range);
            return f;
        }
    }

    [Serializable]
    public class PlayerSquare
    {
        public List<string> Scales = new List<string>();    // the scales' ids, in the order of a point's handles
        public List<PointMeasure> Measures = new List<PointMeasure>();
        public List<PointFact> Facts = new List<PointFact>();

        // The point table's file, relative to the levels folder, and the
        // table once PointTable.LoadFor has read it. The table never changes,
        // so every copy of the game shares it.
        public string TableFile = "";
        [NonSerialized] public PointTable Table;

        // The handle without a wish, on every scale.
        public const double Middle = 50;

        public static ScaleSide SideOf(double handle) => handle < Middle ? ScaleSide.Below : handle > Middle ? ScaleSide.Above : ScaleSide.Middle;

        // The handles of the point's counterpart on `scale`: the same point
        // with that scale's handle at 50. Null for a scale the square does
        // not have.
        public List<double> Counterpart(IList<double> handles, string scale)
        {
            int k = Scales.IndexOf(scale);
            if (k < 0 || handles == null || k >= handles.Count) return null;
            return new List<double>(handles) { [k] = Middle };
        }

        // The point on the other side of the middle on every scale: the
        // player who wants the opposite.
        public static List<double> Opposite(IList<double> handles)
        {
            var o = new List<double>();
            foreach (double h in handles) o.Add(2 * Middle - h);
            return o;
        }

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
