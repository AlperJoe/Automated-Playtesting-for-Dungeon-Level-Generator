// Measures the bend of each scale (Playtester.Tests --scales [levels]).
//
// A straight scale mixes the weights evenly, but the play changes unevenly:
// on 300 generated levels most of the change in fights comes between 50 and
// 70, and most of the change in treasure between 50 and 60. This plays the
// player at every point from 0 to 100 on the levels and reads the scale's
// measures (Spectrum.LowMeasure for the half below 50, HighMeasure above).
// In each half, the share of the change a point has made is how far its
// measure has moved from the half's start, out of the whole half's move,
// never going down. The handle then gets the point that has made the same
// share of the change as the handle has of its half: a quarter of the way
// along the half gets the point that made a quarter of the change. The
// change can jump inside one point (many levels flip at the same weight), so
// that point is found by halving the gap between two whole points six times,
// playing the levels at each try. The references stay at 0, 50 and 100.
//
// It prints, for each scale, the measures at every point (for the
// methodology's charts), the bend to copy into the game definition, and the
// measures at each handle with that bend, to check that the steps are now
// about equal.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    static class ScaleCalibration
    {
        public static void Run(string scriptDir, int count)
        {
            GameDefinition game = MiniDungeons.Create();
            using (var source = new GeneratorSource())
            {
                if (!source.Load(System.IO.Path.Combine(scriptDir, game.Generator.Script)))
                {
                    Console.WriteLine("cannot load the script: " + source.Error);
                    return;
                }
                var levels = PersonaReport.Levels(game, source, 1000, count);
                Console.WriteLine("Scales of " + game.Name + " on " + levels.Count + " levels (numbers 1000 + i*97)");
                foreach (Spectrum s in game.Spectra)
                {
                    var straight = new double[101][];
                    for (int p = 0; p <= 100; ++p) straight[p] = Read(game, levels, s, s.At(game, p));
                    Console.WriteLine();
                    Console.WriteLine("scale " + s.Id + " (low: " + s.LowMeasure + ", high: " + s.HighMeasure + ")");
                    Console.WriteLine("point,low,high");
                    for (int p = 0; p <= 100; ++p)
                        Console.WriteLine(p + "," + F(straight[p][0]) + "," + F(straight[p][1]));

                    List<double> bend = BendOf(game, levels, s, straight);
                    Console.WriteLine("bend: Bend = { " + string.Join(", ", bend.Select(b => F(b))) + " },");

                    var bent = s.Clone();
                    bent.Bend = bend;
                    Console.WriteLine("handle,point,low,high");
                    for (int h = 0; h <= 100; h += 5)
                    {
                        double[] m = Read(game, levels, bent, bent.AtHandle(game, h));
                        Console.WriteLine(h + "," + F(bent.PointAt(h)) + "," + F(m[0]) + "," + F(m[1]));
                    }
                }
            }
        }

        // The mean of the scale's two measures over the levels, for one player.
        static double[] Read(GameDefinition game, List<(Level Level, ulong Seed)> levels, Spectrum s, Persona p)
        {
            double low = 0, high = 0;
            foreach (var (level, seed) in levels)
            {
                Playtrace t = Agents.Play(game, level, seed, p);
                if (s.LowMeasure.Length > 0) low += Measures.Of(game, level, t, s.LowMeasure);
                if (s.HighMeasure.Length > 0) high += Measures.Of(game, level, t, s.HighMeasure);
            }
            return new[] { low / levels.Count, high / levels.Count };
        }

        // The bend from the measures at every whole point: for each stretch
        // between two references, the measure of its half (low below 50, high
        // above). Each handle's point is first bracketed by two whole points,
        // then found by halving.
        static List<double> BendOf(GameDefinition game, List<(Level Level, ulong Seed)> levels, Spectrum s, double[][] m)
        {
            var bend = new List<double>();
            for (int h = 0; h <= 100; h += 5)
            {
                int k = 0;
                while (k + 1 < s.Points.Count - 1 && h > s.Points[k + 1].At) ++k;
                int a = (int)s.Points[k].At, b = (int)s.Points[k + 1].At;
                if (h == a || h == b)
                {
                    bend.Add(h);
                    continue;
                }
                int which = (a + b) / 2.0 < 50 ? 0 : 1;
                double whole = Math.Abs(m[b][which] - m[a][which]);
                double want = (h - a) / (double)(b - a);
                if (whole <= 0)
                {
                    bend.Add(h);
                    continue;
                }
                // The share each whole point has made, never going down.
                var share = new double[b - a + 1];
                for (int p = a + 1; p <= b; ++p)
                    share[p - a] = Math.Max(share[p - a - 1], Math.Min(1, Math.Abs(m[p][which] - m[a][which]) / whole));
                int lo = a;
                while (lo + 1 < b && share[lo + 1 - a] < want) ++lo;
                double low = lo, high = lo + 1;
                for (int i = 0; i < 6; ++i)
                {
                    double mid = (low + high) / 2;
                    double[] r = Read(game, levels, s, s.At(game, mid));
                    if (Math.Abs(r[which] - m[a][which]) / whole < want) low = mid;
                    else high = mid;
                }
                bend.Add(Math.Round((low + high) / 2, 2));
            }
            // A bend never goes down.
            for (int i = 1; i < bend.Count; ++i) bend[i] = Math.Max(bend[i], bend[i - 1]);
            return bend;
        }

        static string F(double x) => x.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
