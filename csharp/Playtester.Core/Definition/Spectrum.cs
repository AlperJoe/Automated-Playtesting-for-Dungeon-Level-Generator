// Part 1: a game as pure data. This file holds the spectra: axes of play
// that a designer can set with one number.
//
// A spectrum is one way in which players differ, for example how a player
// feels about monsters, from one end (the Coward, who fears them) to the
// other (the Monster Killer, who seeks them). A designer picks a point on it
// from 0 to 100. A few reference personas stand at fixed points; for
// MiniDungeons they stand at 0, 50 and 100. A persona at any other point is
// made from the two references beside it: each weight moves in a straight
// line from the one to the other (Spectrum.At). So the persona at 25 has, for
// every weight, the value halfway between the references at 0 and at 50.
//
// The references are ordinary personas in GameDefinition.Personas, named
// here by id. They plan equally far ahead (Depth), so only the weights and
// Risk are blended.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Playtester.Core
{
    // A reference persona and its place on a spectrum.
    [Serializable]
    public class SpectrumPoint
    {
        public double At;            // its place, from 0 to 100
        public string Persona = "";  // the persona's id

        public SpectrumPoint() { }

        public SpectrumPoint(double at, string persona)
        {
            At = at;
            Persona = persona;
        }

        public SpectrumPoint Clone() => (SpectrumPoint)MemberwiseClone();
    }

    [Serializable]
    public class Spectrum
    {
        public string Id = "";
        public string Name = "";
        public string LowName = "";    // the end at 0, for the designer ("Coward")
        public string HighName = "";   // the end at 100 ("Monster Killer")
        public string Description = "";
        public List<SpectrumPoint> Points = new List<SpectrumPoint>();   // from 0 to 100, in order

        // The persona at `point` (0 to 100; a point outside is moved to the
        // nearest end). Null when a reference persona is missing.
        public Persona At(GameDefinition game, double point)
        {
            if (Points.Count == 0) return null;
            SpectrumPoint first = Points[0], last = Points[Points.Count - 1];
            if (point < first.At) point = first.At;
            if (point > last.At) point = last.At;

            int i = 0;
            while (i + 1 < Points.Count - 1 && point > Points[i + 1].At) ++i;
            SpectrumPoint lo = Points[i], hi = Points[Math.Min(i + 1, Points.Count - 1)];
            Persona a = game.FindPersona(lo.Persona), b = game.FindPersona(hi.Persona);
            if (a == null || b == null) return null;
            double t = hi.At > lo.At ? (point - lo.At) / (hi.At - lo.At) : 0;

            Persona p = a.Clone();
            string at = point.ToString("0.##", CultureInfo.InvariantCulture);
            p.Id = Id + "@" + at;
            p.Name = Name + " " + at;
            p.Nickname = "";
            p.Description = "A player at " + at + " between " + LowName + " (0) and " + HighName + " (100).";
            p.Active = true;
            p.Step = Blend(a.Step, b.Step, t);
            p.Death = Blend(a.Death, b.Death, t);
            p.Win = Blend(a.Win, b.Win, t);
            p.HpLeft = Blend(a.HpLeft, b.HpLeft, t);
            p.NearThreat = Blend(a.NearThreat, b.NearThreat, t);
            p.Risk = Blend(a.Risk, b.Risk, t);
            p.Takes = new List<ObjectWeight>();
            var ids = new List<string>();
            foreach (ObjectWeight w in a.Takes) if (!ids.Contains(w.Object)) ids.Add(w.Object);
            foreach (ObjectWeight w in b.Takes) if (!ids.Contains(w.Object)) ids.Add(w.Object);
            foreach (string id in ids)
            {
                double weight = Blend(a.WeightOf(id), b.WeightOf(id), t);
                if (weight != 0) p.Takes.Add(new ObjectWeight(id, weight));
            }
            return p;
        }

        // Written as two shares so that t = 0 gives a and t = 1 gives b exactly.
        static double Blend(double a, double b, double t) => a * (1 - t) + b * t;

        public Spectrum Clone()
        {
            var s = (Spectrum)MemberwiseClone();
            s.Points = new List<SpectrumPoint>();
            foreach (SpectrumPoint p in Points) s.Points.Add(p.Clone());
            return s;
        }
    }
}
