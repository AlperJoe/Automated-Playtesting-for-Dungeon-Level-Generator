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
//
// The designer's handle can be bent (Bend). A straight mix changes the play
// unevenly: on the fight scale most of the change in fights comes between 50
// and 70, and on the treasure scale most of the change in treasure between 50
// and 60. The bend gives, for each step of 5 of the handle, the point the
// weights are mixed at, measured so that equal moves of the handle give about
// equal change in what that half of the scale is about (LowMeasure below 50,
// HighMeasure above). The reference players stay where they are. AtHandle
// gives the player at a handle; At gives the plain mix at a point.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Playtester.Core
{
    // A reference persona and its place on a spectrum.
    [Serializable]
    public class SpectrumPoint
    {
        public double At;            // its place, from 0 to 100
        public string Persona = "";  // the persona's id
        // The player's name at this point of this spectrum, when it is not
        // the persona's own nickname. One persona can stand on two spectra
        // (the regular player is Brad on the fight scale and Chad on the
        // treasure scale), and each point keeps its own name so the two
        // scales do not mix. Empty uses the persona's nickname.
        public string Nickname = "";

        public SpectrumPoint() { }

        public SpectrumPoint(double at, string persona, string nickname = "")
        {
            At = at;
            Persona = persona;
            Nickname = nickname ?? "";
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
        public string LowMeasure = "";    // the named measure (Measures) the half below 50 is about
        public string HighMeasure = "";   // the named measure the half above 50 is about
        public List<double> Bend = new List<double>();   // the mix point for the handle at 0, 5, ..., 100; empty is straight
        // The colours of the two ends (0xRRGGBB), like an object's Look. The
        // tool draws the scale from the low colour through a neutral grey at
        // each reference player between the ends to the high colour. 0 lets
        // the tool choose.
        public uint LowColor, HighColor;

        // The mix point for a handle from 0 to 100: the handle itself when
        // the scale is straight, else read from Bend between its steps of 5.
        public double PointAt(double handle)
        {
            if (handle < 0) handle = 0;
            if (handle > 100) handle = 100;
            if (Bend.Count != 21) return handle;
            double i = handle / 5;
            int k = (int)Math.Floor(i);
            if (k >= 20) return Bend[20];
            return Bend[k] + (Bend[k + 1] - Bend[k]) * (i - k);
        }

        // The player at a handle from 0 to 100, named by the handle
        // ("Fight 75"). Null when a reference persona is missing.
        public Persona AtHandle(GameDefinition game, double handle)
        {
            if (handle < 0) handle = 0;
            if (handle > 100) handle = 100;
            Persona p = At(game, PointAt(handle));
            if (p == null) return null;
            string at = handle.ToString("0.##", CultureInfo.InvariantCulture);
            p.Id = Id + "@" + at;
            p.Name = Name + " " + at;
            p.Description = "A player at " + at + " between " + LowName + " (0) and " + HighName + " (100).";
            return p;
        }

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

        // A player who stands on several scales at once, one handle for each
        // scale (Methodology 3.4). Each scale moves a player away from its
        // middle (the player at 50, the regular player in MiniDungeons) in
        // its own direction. The combined player takes every one of these
        // moves at once: it starts from the first scale's player and adds,
        // for each other scale, how far that scale's player stands from that
        // scale's middle, weight by weight. So a player at 50 on every scale
        // but one is exactly that scale's player, and 50 on every scale is
        // the middle. In MiniDungeons the fight and the treasure scale move
        // different weights, except the damage expected (Risk), which both
        // move on the runner's side: there the two moves add up too (a
        // killer who is also a runner expects 14 - 1 - 3 = 10).
        // Null when a scale is missing or a reference persona is missing.
        public static Persona Combine(GameDefinition game, IList<Spectrum> scales, IList<double> handles)
        {
            if (scales == null || handles == null || scales.Count == 0 || scales.Count != handles.Count) return null;
            if (scales.Any(s => s == null)) return null;
            // Start from a scale whose handle is not at the middle, so that a
            // player who moved on one scale only is that scale's player to the
            // last digit (the other moves are then exactly 0).
            int start = 0;
            while (start < scales.Count - 1 && handles[start] == 50) ++start;
            Persona p = scales[start].AtHandle(game, handles[start]);
            if (p == null) return null;
            var ids = new List<string>();
            var names = new List<string>();
            for (int k = 0; k < scales.Count; ++k)
            {
                Persona at = scales[k].AtHandle(game, handles[k]), middle = scales[k].AtHandle(game, 50);
                if (at == null || middle == null) return null;
                ids.Add(at.Id);
                names.Add(at.Name);
                if (k == start) continue;
                p.Step += at.Step - middle.Step;
                p.Death += at.Death - middle.Death;
                p.Win += at.Win - middle.Win;
                p.HpLeft += at.HpLeft - middle.HpLeft;
                p.NearThreat += at.NearThreat - middle.NearThreat;
                p.Risk += at.Risk - middle.Risk;
                var objects = new List<string>();
                foreach (ObjectWeight w in at.Takes) if (!objects.Contains(w.Object)) objects.Add(w.Object);
                foreach (ObjectWeight w in middle.Takes) if (!objects.Contains(w.Object)) objects.Add(w.Object);
                foreach (string id in objects)
                {
                    double move = at.WeightOf(id) - middle.WeightOf(id);
                    if (move == 0) continue;
                    ObjectWeight own = p.Takes.Find(w => w.Object == id);
                    if (own != null) own.Weight += move;
                    else p.Takes.Add(new ObjectWeight(id, move));
                }
                p.Takes.RemoveAll(w => w.Weight == 0);
            }
            p.Id = string.Join("+", ids);
            p.Name = string.Join(" + ", names);
            p.Nickname = "";
            p.Description = "A player on several scales at once: " + string.Join(", ", names) + ".";
            p.Active = true;
            return p;
        }

        // The same, with the scales named by id ("fight", "treasure").
        public static Persona Combine(GameDefinition game, IList<string> scaleIds, IList<double> handles)
        {
            if (scaleIds == null) return null;
            return Combine(game, scaleIds.Select(id => game.FindSpectrum(id)).ToList(), handles);
        }

        public Spectrum Clone()
        {
            var s = (Spectrum)MemberwiseClone();
            s.Points = new List<SpectrumPoint>();
            foreach (SpectrumPoint p in Points) s.Points.Add(p.Clone());
            s.Bend = new List<double>(Bend);
            return s;
        }
    }
}
