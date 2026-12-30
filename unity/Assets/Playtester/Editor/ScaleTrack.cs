// Part 5 in Unity, a scale on the Vanguard tab (see ScoutPanel), drawn like
// an instrument on a poster:
//   - a bar in 20 segments, one for each step of 5 of the handle, coloured
//     from the scale's low end to its high end (ScaleGradient). The segments
//     between the middle reference player (50, no wish either way) and the
//     handle are lit, the others are dim, so the bar shows which way and how
//     far the player leans. At 50 none is lit;
//   - a short line under the bar at each reference player, in its colour,
//     leading down to its name;
//   - the handle: a round face of the player at the point, split between the
//     two nearest reference players like the big portrait, with a brass tag
//     with the number above it;
//   - a thin line where a click would land, while the pointer is over the bar;
//   - the reference players' names under the bar, at their points and in
//     their colours. The two players the point mixes are bright, the others
//     dim, and the one the handle stands on is underlined. A name jumps to
//     its point.
//
// Dragging or clicking moves the handle in steps of 5, and the arrow keys move
// it one step. While the pointer is down only the handle, its face, the lit
// segments, the names and the number move, and Moved reports each new point
// so the name plate above can follow. Letting go reports the point (commit),
// and the report is built again around the player at that point. Playing the
// level on every small move would rebuild the report under the pointer and
// end the drag.

using System;
using System.Collections.Generic;
using System.Globalization;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public class ScaleTrack : VisualElement
    {
        const int Step = 5;
        const float TagWidth = 40f, MedalSize = 32f, FaceSize = 28f, PointerWidth = 10f;

        readonly Spectrum scale;
        readonly Action<int> commit;
        readonly VisualElement area, tag, pointer, medal, face, upperClip, upper, seam, ghost;
        readonly ScaleGradient bar;
        readonly Label number;
        readonly List<Label> names = new List<Label>();
        readonly List<SpectrumPoint> named = new List<SpectrumPoint>();
        readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
        readonly double neutral;
        int value;
        bool dragging;

        // Each new point while the handle is dragged, before it is let go.
        public event Action<int> Moved;

        public ScaleTrack(GameDefinition game, Spectrum scale, int start, Action<int> commit)
        {
            this.scale = scale;
            this.commit = commit;
            value = Mathf.Clamp(start, 0, 100);
            neutral = NeutralPoint(scale);
            AddToClassList("vg-scale__track");

            area = new VisualElement { focusable = true };
            area.AddToClassList("vg-scale__area");
            area.tooltip = "Drag, or click, to choose a player. The arrow keys move it too.";
            Add(area);

            bar = new ScaleGradient(scale, false, 100 / Step);
            bar.AddToClassList("vg-scale__bar");
            area.Add(bar);

            // The lines under the bar. The ends sit inside the bar's ends, so
            // the line at 0 does not fall half outside it.
            for (int i = 0; i < scale.Points.Count; ++i)
            {
                SpectrumPoint p = scale.Points[i];
                var tick = new VisualElement { pickingMode = PickingMode.Ignore };
                tick.AddToClassList("vg-scale__tick");
                tick.style.left = new Length((float)p.At, LengthUnit.Percent);
                tick.style.marginLeft = i == 0 ? 0f : i == scale.Points.Count - 1 ? -2f : -1f;
                tick.style.backgroundColor = ScaleGradient.At(scale, p.At);
                area.Add(tick);
            }

            ghost = new VisualElement { pickingMode = PickingMode.Ignore };
            ghost.AddToClassList("vg-scale__ghost");
            ghost.style.display = DisplayStyle.None;
            area.Add(ghost);

            pointer = new VisualElement { pickingMode = PickingMode.Ignore };
            pointer.AddToClassList("vg-scale__pointer");
            area.Add(pointer);
            tag = new VisualElement { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("vg-scale__tag");
            number = Theme.Text("", "vg-stencil", "vg-scale__number");
            number.pickingMode = PickingMode.Ignore;
            tag.Add(number);
            area.Add(tag);

            // The handle: a dark disc a little to the side, and the face over it.
            medal = new VisualElement { pickingMode = PickingMode.Ignore };
            medal.AddToClassList("vg-scale__medal");
            var shadow = new VisualElement { pickingMode = PickingMode.Ignore };
            shadow.AddToClassList("vg-scale__medal-shadow");
            medal.Add(shadow);
            face = new VisualElement { pickingMode = PickingMode.Ignore };
            face.AddToClassList("vg-scale__face");
            upperClip = new VisualElement { pickingMode = PickingMode.Ignore };
            upperClip.AddToClassList("vg-scale__face-clip");
            upper = new VisualElement { pickingMode = PickingMode.Ignore };
            upper.AddToClassList("vg-scale__face-upper");
            upperClip.Add(upper);
            face.Add(upperClip);
            seam = new VisualElement { pickingMode = PickingMode.Ignore };
            seam.AddToClassList("vg-scale__face-seam");
            face.Add(seam);
            medal.Add(face);
            area.Add(medal);

            var row = new VisualElement();
            row.AddToClassList("vg-scale__names");
            for (int i = 0; i < scale.Points.Count; ++i)
            {
                SpectrumPoint p = scale.Points[i];
                Persona reference = game.FindPersona(p.Persona);
                if (reference == null) continue;
                int at = Mathf.RoundToInt((float)p.At);
                var name = Theme.Text(ScoutPanel.ShortName(reference), "vg-stencil-bold", "vg-scale__name");
                name.style.color = ScaleGradient.At(scale, p.At);
                name.style.left = new Length((float)p.At, LengthUnit.Percent);
                if (i == scale.Points.Count - 1) name.style.translate = new Translate(Length.Percent(-100), new Length(0f));
                else if (i > 0) name.style.translate = new Translate(Length.Percent(-50), new Length(0f));
                name.tooltip = ScoutPanel.CalledAt(p, reference) + ", at " + at + ".";
                name.RegisterCallback<ClickEvent>(e =>
                {
                    value = at;
                    Place();
                    commit(at);
                });
                names.Add(name);
                named.Add(p);
                row.Add(name);
            }
            Add(row);

            area.RegisterCallback<GeometryChangedEvent>(e => Place());
            area.RegisterCallback<PointerDownEvent>(OnDown);
            area.RegisterCallback<PointerMoveEvent>(OnMove);
            area.RegisterCallback<PointerUpEvent>(OnUp);
            area.RegisterCallback<PointerLeaveEvent>(e => ghost.style.display = DisplayStyle.None);
            area.RegisterCallback<PointerCaptureOutEvent>(e => Finish());
            area.RegisterCallback<KeyDownEvent>(OnKey);
            Place();
        }

        // Where the bar is lit from: the reference player between the ends
        // nearest the middle (the regular player at 50), or the low end when
        // the scale has only its two ends.
        static double NeutralPoint(Spectrum scale)
        {
            double best = scale.Points.Count > 0 ? scale.Points[0].At : 0;
            double distance = double.MaxValue;
            for (int i = 1; i + 1 < scale.Points.Count; ++i)
            {
                double d = Math.Abs(scale.Points[i].At - 50);
                if (d < distance) { distance = d; best = scale.Points[i].At; }
            }
            return best;
        }

        void OnDown(PointerDownEvent e)
        {
            if (e.button != 0) return;
            dragging = true;
            area.CapturePointer(e.pointerId);
            area.Focus();
            area.AddToClassList("vg-scale__area--drag");
            ghost.style.display = DisplayStyle.None;
            MoveTo(e.localPosition.x);
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (dragging && area.HasPointerCapture(e.pointerId))
            {
                MoveTo(e.localPosition.x);
                return;
            }
            if (dragging) return;
            // Where a click would land.
            float width = area.layout.width;
            if (float.IsNaN(width) || width <= 0f) return;
            ghost.style.left = SnapOf(e.localPosition.x, width) / 100f * width - 1f;
            ghost.style.display = DisplayStyle.Flex;
        }

        void OnUp(PointerUpEvent e)
        {
            if (!dragging) return;
            if (area.HasPointerCapture(e.pointerId)) area.ReleasePointer(e.pointerId);
            Finish();
            e.StopPropagation();
        }

        // The pointer let go, or the capture was taken away: report once.
        void Finish()
        {
            if (!dragging) return;
            dragging = false;
            area.RemoveFromClassList("vg-scale__area--drag");
            commit(value);
        }

        void OnKey(KeyDownEvent e)
        {
            int step = e.keyCode == KeyCode.LeftArrow || e.keyCode == KeyCode.DownArrow ? -Step
                     : e.keyCode == KeyCode.RightArrow || e.keyCode == KeyCode.UpArrow ? Step : 0;
            if (step == 0) return;
            value = Mathf.Clamp(value + step, 0, 100);
            Place();
            commit(value);
            e.StopPropagation();
        }

        static int SnapOf(float x, float width) =>
            Mathf.Clamp(Mathf.RoundToInt(x / width * 100f / Step) * Step, 0, 100);

        // The point under the pointer, in steps of 5.
        void MoveTo(float x)
        {
            float width = area.layout.width;
            if (float.IsNaN(width) || width <= 0f) return;
            int point = SnapOf(x, width);
            if (point == value) return;
            value = point;
            Place();
            Moved?.Invoke(value);
        }

        Texture2D Picture(string name)
        {
            if (!pictures.TryGetValue(name, out Texture2D t))
            {
                t = Theme.Art(name);
                pictures[name] = t;
            }
            return t;
        }

        // Everything that follows the point: the number, the handle and its
        // face, the lit segments and the names.
        void Place()
        {
            number.text = value.ToString(CultureInfo.InvariantCulture);
            bar.SetLit((float)Math.Min(neutral, value), (float)Math.Max(neutral, value));

            // The two reference players around the point, as the name plate
            // finds them (ScoutPanel.ScaleMember).
            List<SpectrumPoint> points = scale.Points;
            SpectrumPoint lo = null, hi = null;
            float share = 0f;
            if (points.Count > 0)
            {
                int i = 0;
                while (i + 1 < points.Count - 1 && value > points[i + 1].At) ++i;
                lo = points[i];
                hi = points[Mathf.Min(i + 1, points.Count - 1)];
                share = hi.At > lo.At ? Mathf.Clamp01((float)((value - lo.At) / (hi.At - lo.At))) : 0f;
            }
            SpectrumPoint exact = lo == null ? null : share <= 0f ? lo : share >= 1f ? hi : null;
            if (lo != null)
            {
                bool split = exact == null;
                Texture2D base_ = Picture(ScoutPanel.PortraitOf((exact ?? lo).Persona));
                face.style.backgroundImage = base_ != null ? new StyleBackground(base_) : new StyleBackground(StyleKeyword.None);
                upperClip.style.display = split ? DisplayStyle.Flex : DisplayStyle.None;
                seam.style.display = split ? DisplayStyle.Flex : DisplayStyle.None;
                if (split)
                {
                    float cut = Mathf.Round(FaceSize * (1f - share));
                    upperClip.style.left = cut;
                    upper.style.left = -cut;
                    Texture2D top = Picture(ScoutPanel.PortraitOf(hi.Persona));
                    upper.style.backgroundImage = top != null ? new StyleBackground(top) : new StyleBackground(StyleKeyword.None);
                    seam.style.left = cut - 1f;
                }
            }
            for (int i = 0; i < names.Count; ++i)
            {
                SpectrumPoint p = named[i];
                names[i].EnableInClassList("vg-scale__name--far", p != lo && p != hi);
                names[i].EnableInClassList("vg-scale__name--on", p == exact);
            }

            float width = area.layout.width;
            if (float.IsNaN(width) || width <= 0f) return;
            float x = value / 100f * width;
            medal.style.left = x - MedalSize / 2f;
            pointer.style.left = x - PointerWidth / 2f;
            tag.style.left = Mathf.Clamp(x - TagWidth / 2f, -8f, width - TagWidth + 8f);
        }
    }

    // A bar coloured along its length, from the scale's low colour at 0
    // through a neutral grey at each reference player between the ends to its
    // high colour at 100 (Spectrum.LowColor, HighColor), blended in between.
    // On the fight scale it runs from a calm green-blue (the coward) through
    // grey (the regular player) to blood red (the killer). A vertical bar runs
    // from 0 at the top to 100 at the bottom. UI Toolkit has no gradients in
    // its style sheets, so the bar is a strip of quads whose corners carry
    // the colours, and the graphics card blends them.
    //
    // With segments it is drawn as that many blocks with a thin gap between
    // them, each in the colour at its middle. Blocks outside the lit part
    // (SetLit) are drawn at about two fifths of their strength, so the dark
    // behind them shows through.
    public class ScaleGradient : VisualElement
    {
        // The grey of a reference player between the ends: no wish either way.
        static readonly Color32 Neutral = new Color32(0xC9, 0xC0, 0xB0, 255);
        const float Gap = 1f;
        const byte Dim = 105;

        readonly List<float> at = new List<float>();
        readonly List<Color32> colors = new List<Color32>();
        readonly bool vertical;
        readonly int segments;
        // A vertical bar runs from 0 at the top; with Flip it runs from 0 at
        // the bottom, like the up axis of a chart (the square's treasure scale).
        public bool Flip;
        float litFrom, litTo = 100f;
        bool dimOutside;

        public ScaleGradient(Spectrum scale, bool vertical = false, int segments = 0)
        {
            pickingMode = PickingMode.Ignore;
            this.vertical = vertical;
            this.segments = segments;
            Stops(scale, at, colors);
            generateVisualContent += Draw;
        }

        // Light only the blocks between two points (0 to 100). With from equal
        // to to, no block is lit.
        public void SetLit(float from, float to)
        {
            if (dimOutside && Mathf.Approximately(from, litFrom) && Mathf.Approximately(to, litTo)) return;
            litFrom = from;
            litTo = to;
            dimOutside = true;
            MarkDirtyRepaint();
        }

        // The colour of the low end, of the high end, and of any point.
        public static Color Low(Spectrum scale) => scale.LowColor != 0 ? MapView.ColorOf(scale.LowColor) : Theme.Bone;
        public static Color High(Spectrum scale) => scale.HighColor != 0 ? MapView.ColorOf(scale.HighColor) : Theme.Blood;

        public static Color At(Spectrum scale, double point)
        {
            var at = new List<float>();
            var colors = new List<Color32>();
            Stops(scale, at, colors);
            return ColorAt(at, colors, (float)point);
        }

        static Color32 ColorAt(List<float> at, List<Color32> colors, float point)
        {
            float p = Mathf.Clamp(point, 0f, 100f);
            for (int i = 0; i + 1 < at.Count; ++i)
                if (p <= at[i + 1])
                {
                    float t = at[i + 1] > at[i] ? (p - at[i]) / (at[i + 1] - at[i]) : 1f;
                    return Color32.Lerp(colors[i], colors[i + 1], t);
                }
            return colors[colors.Count - 1];
        }

        // One stop at each reference player; the ends always reach 0 and 100.
        static void Stops(Spectrum scale, List<float> at, List<Color32> colors)
        {
            Color32 low = Low(scale), high = High(scale);
            int n = scale.Points.Count;
            if (n == 0 || scale.Points[0].At > 0) { at.Add(0f); colors.Add(low); }
            for (int i = 0; i < n; ++i)
            {
                at.Add(Mathf.Clamp((float)scale.Points[i].At, 0f, 100f));
                colors.Add(i == 0 ? low : i == n - 1 ? high : Neutral);
            }
            if (n == 0 || scale.Points[n - 1].At < 100) { at.Add(100f); colors.Add(high); }
        }

        void Draw(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (at.Count < 2 || float.IsNaN(r.width) || r.width <= 0f || r.height <= 0f) return;
            if (segments > 0) DrawSegments(ctx, r);
            else DrawBlend(ctx, r);
        }

        // The blocks: four corners and two triangles each.
        void DrawSegments(MeshGenerationContext ctx, Rect r)
        {
            int n = segments;
            float length = vertical ? r.height : r.width;
            float size = (length - Gap * (n - 1)) / n;
            if (size <= 0f) return;
            MeshWriteData mesh = ctx.Allocate(n * 4, n * 6);
            for (int k = 0; k < n; ++k)
            {
                float middle = (k + 0.5f) * 100f / n;
                Color32 c = ColorAt(at, colors, middle);
                bool lit = !dimOutside || (middle > litFrom && middle < litTo);
                if (!lit) c.a = Dim;
                int place = Flip ? n - 1 - k : k;
                float a0 = place * (size + Gap), a1 = a0 + size;
                Vector3 p0, p1, p2, p3;   // like the manual: lower left, upper left, upper right, lower right
                if (vertical)
                {
                    p0 = new Vector3(r.xMin, r.yMin + a1, Vertex.nearZ);
                    p1 = new Vector3(r.xMin, r.yMin + a0, Vertex.nearZ);
                    p2 = new Vector3(r.xMax, r.yMin + a0, Vertex.nearZ);
                    p3 = new Vector3(r.xMax, r.yMin + a1, Vertex.nearZ);
                }
                else
                {
                    p0 = new Vector3(r.xMin + a0, r.yMax, Vertex.nearZ);
                    p1 = new Vector3(r.xMin + a0, r.yMin, Vertex.nearZ);
                    p2 = new Vector3(r.xMin + a1, r.yMin, Vertex.nearZ);
                    p3 = new Vector3(r.xMin + a1, r.yMax, Vertex.nearZ);
                }
                mesh.SetNextVertex(new Vertex { position = p0, tint = c });
                mesh.SetNextVertex(new Vertex { position = p1, tint = c });
                mesh.SetNextVertex(new Vertex { position = p2, tint = c });
                mesh.SetNextVertex(new Vertex { position = p3, tint = c });
                ushort b = (ushort)(4 * k);
                mesh.SetNextIndex(b);
                mesh.SetNextIndex((ushort)(b + 1));
                mesh.SetNextIndex((ushort)(b + 2));
                mesh.SetNextIndex((ushort)(b + 2));
                mesh.SetNextIndex((ushort)(b + 3));
                mesh.SetNextIndex(b);
            }
        }

        // The smooth bar: a strip of quads, one between each pair of stops.
        void DrawBlend(MeshGenerationContext ctx, Rect r)
        {
            int n = at.Count;
            MeshWriteData mesh = ctx.Allocate(n * 2, (n - 1) * 6);
            for (int i = 0; i < n; ++i)
            {
                float t = at[i] / 100f;
                Vector3 a, b;
                if (vertical)
                {
                    float y = r.yMin + t * r.height;
                    a = new Vector3(r.xMin, y, Vertex.nearZ);
                    b = new Vector3(r.xMax, y, Vertex.nearZ);
                }
                else
                {
                    float x = r.xMin + t * r.width;
                    a = new Vector3(x, r.yMax, Vertex.nearZ);
                    b = new Vector3(x, r.yMin, Vertex.nearZ);
                }
                mesh.SetNextVertex(new Vertex { position = a, tint = colors[i] });
                mesh.SetNextVertex(new Vertex { position = b, tint = colors[i] });
            }
            // Two triangles between each pair of stops, turning the same way
            // as the example in Unity's manual.
            for (int i = 0; i + 1 < n; ++i)
            {
                ushort k = (ushort)(2 * i);
                mesh.SetNextIndex(k);
                mesh.SetNextIndex((ushort)(k + 1));
                mesh.SetNextIndex((ushort)(k + 3));
                mesh.SetNextIndex((ushort)(k + 3));
                mesh.SetNextIndex((ushort)(k + 2));
                mesh.SetNextIndex(k);
            }
        }
    }
}
