// Part 5 in Unity, the drawn parts of the square page (SquarePage) and of the
// side card on the level page (SideCardPanel):
//   - SquareLook: the names, colours and words of a point on the square,
//     shared by both;
//   - BlendFace: a portrait of the player at a point, mixed from the
//     reference players' portraits;
//   - SquarePad: the square itself, one cell for each point in steps of 5,
//     with the picked player's face on it;
//   - PriceRange: what a price was on the development levels, as bars, with
//     the range the designer asks for and its two handles;
//   - Rays: soft rays behind the square in the colour of the point, like the
//     rays behind the portraits.
// UI Toolkit has no gradients and no filters in its style sheets, so the
// cells, the bars and the rays are drawn as meshes, like ScaleGradient.

using System;
using System.Collections.Generic;
using System.Globalization;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class SquareLook
    {
        public const int Step = PointTable.Step;   // between two points on a scale
        public const int Cells = 100 / Step + 1;   // points on one side of the square

        static readonly Color32 Empty = new Color32(0x1A, 0x16, 0x1C, 255);   // the middle: no wish at all

        // The square's scale k (MiniDungeons: 0 is fight, 1 is treasure), or null.
        public static Spectrum Scale(GameDefinition game, int k)
        {
            PlayerSquare q = game.Square;
            return q != null && k < q.Scales.Count ? game.FindSpectrum(q.Scales[k]) : null;
        }

        // The reference player at the end a handle leans to, or null at the middle.
        public static SpectrumPoint EndOf(Spectrum s, double handle)
        {
            if (s == null || s.Points.Count == 0 || handle == PlayerSquare.Middle) return null;
            return handle < PlayerSquare.Middle ? s.Points[0] : s.Points[s.Points.Count - 1];
        }

        // The reference player nearest the middle of a scale (the regular player).
        public static SpectrumPoint MiddleOf(Spectrum s)
        {
            if (s == null || s.Points.Count == 0) return null;
            SpectrumPoint best = s.Points[0];
            foreach (SpectrumPoint p in s.Points)
                if (Math.Abs(p.At - PlayerSquare.Middle) < Math.Abs(best.At - PlayerSquare.Middle)) best = p;
            return best;
        }

        // A reference player's name: "BRUNO", "BRAD".
        public static string Nickname(GameDefinition game, SpectrumPoint p)
        {
            Persona persona = game.FindPersona(p.Persona);
            if (persona == null) return p.Persona.ToUpperInvariant();
            string n = ScoutPanel.NicknameAt(p, persona);
            return (string.IsNullOrEmpty(n) ? ScoutPanel.ShortName(persona) : n).ToUpperInvariant();
        }

        // A reference player's kind: "KILLER", "REGULAR".
        public static string Role(GameDefinition game, SpectrumPoint p)
        {
            Persona persona = game.FindPersona(p.Persona);
            return persona == null ? "" : ScoutPanel.ShortName(persona);
        }

        // The player at a point: "BRUNO × GRETA" with a wish on both scales,
        // "BRUNO" with one, and the middle player's name with none.
        public static string NameOf(GameDefinition game, IList<double> handles)
        {
            var parts = new List<string>();
            for (int k = 0; k < handles.Count && k < 2; ++k)
            {
                SpectrumPoint end = EndOf(Scale(game, k), handles[k]);
                if (end != null) parts.Add(Nickname(game, end));
            }
            if (parts.Count > 0) return string.Join(" × ", parts);
            SpectrumPoint middle = MiddleOf(Scale(game, 0));
            return middle != null ? Nickname(game, middle) : "THE REGULAR PLAYER";
        }

        // What the player at a point does, in plain words, from where it
        // leans on the fight scale (0) and the treasure scale (1).
        public static string Says(IList<double> handles)
        {
            double fight = handles.Count > 0 ? handles[0] : PlayerSquare.Middle;
            double treasure = handles.Count > 1 ? handles[1] : PlayerSquare.Middle;
            var parts = new List<string>();
            if (fight > PlayerSquare.Middle) parts.Add("Seeks fights");
            if (fight < PlayerSquare.Middle) parts.Add("Keeps away from monsters");
            if (treasure > PlayerSquare.Middle) parts.Add(parts.Count == 0 ? "Detours for treasure" : "detours for treasure");
            if (treasure < PlayerSquare.Middle) parts.Add(parts.Count == 0 ? "Hurries to the exit" : "hurries to the exit");
            return parts.Count == 0 ? "Wants only the exit, like a regular player. There is nothing to test." : string.Join(", ", parts) + ".";
        }

        // "(80, 50)"
        public static string At(IList<double> handles)
        {
            var parts = new List<string>();
            foreach (double h in handles) parts.Add(Whole(h));
            return "(" + string.Join(", ", parts) + ")";
        }

        public static string Whole(double x) => ((int)Math.Round(x)).ToString(CultureInfo.InvariantCulture);

        // How far a handle leans from the middle: 0 at 50, 1 at either end.
        public static float Lean(double handle) => Mathf.Clamp01((float)Math.Abs(handle - PlayerSquare.Middle) / 50f);

        // How much of the end player's wish the player at a handle has, after
        // the scale's bend: 0 at the middle, 1 at the end. Fight 80 is 0.22.
        public static float Share(Spectrum s, double handle)
        {
            if (s == null) return 0f;
            return Mathf.Clamp01((float)Math.Abs(s.PointAt(handle) - PlayerSquare.Middle) / 50f);
        }

        // The colour of the end a handle leans to: the scale's low or high colour.
        public static Color SideColour(Spectrum s, double handle)
        {
            if (s == null || handle == PlayerSquare.Middle) return Theme.Faint;
            return handle < PlayerSquare.Middle ? ScaleGradient.Low(s) : ScaleGradient.High(s);
        }

        // A colour light enough for small text on the dark panel.
        public static Color TextColour(Color c) => Color.Lerp(c, Color.white, 0.22f);

        // The colour of a cell: the two ends the point leans to, mixed by how
        // far it leans each way, over the dark of the middle.
        public static Color CellColour(GameDefinition game, double f, double t)
        {
            float wf = Lean(f), wt = Lean(t), sum = wf + wt;
            if (sum <= 0f) return Empty;
            Color a = SideColour(Scale(game, 0), f), b = SideColour(Scale(game, 1), t);
            Color mixed = Color.Lerp(a, b, wt / sum);
            return Color.Lerp(Theme.Raised, mixed, 0.22f + 0.62f * Mathf.Max(wf, wt));
        }

        // The plural or singular word of a unit "step|steps".
        public static string Unit(string unit, int value)
        {
            if (string.IsNullOrEmpty(unit)) return "";
            string[] forms = unit.Split('|');
            return forms.Length > 1 && value != 1 ? forms[1] : forms[0];
        }

        // A weight in few digits: 0.162, −0.01, 0.75.
        public static string Number(double x, bool signed)
        {
            if (Math.Abs(x) < 0.0005) return signed ? "·" : "0";
            string digits = Math.Abs(Math.Round(x, 3)).ToString("0.###", CultureInfo.InvariantCulture);
            return (x < 0 ? "−" : signed ? "+" : "") + digits;
        }
    }

    // The portrait of the player at a point: the middle player's portrait,
    // with the end players' portraits over it, as strong as the point leans
    // to each. Round or square by its class (vg-blend--round).
    public class BlendFace : VisualElement
    {
        readonly VisualElement baseLayer, fightLayer, treasureLayer;

        public BlendFace(string className)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("vg-blend");
            if (!string.IsNullOrEmpty(className)) AddToClassList(className);
            baseLayer = Layer();
            fightLayer = Layer();
            treasureLayer = Layer();
        }

        VisualElement Layer()
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.AddToClassList("vg-blend__layer");
            Add(layer);
            return layer;
        }

        public void Show(GameDefinition game, IList<double> handles)
        {
            Spectrum fight = SquareLook.Scale(game, 0), treasure = SquareLook.Scale(game, 1);
            SpectrumPoint middle = SquareLook.MiddleOf(fight);
            SpectrumPoint fe = SquareLook.EndOf(fight, handles[0]), te = SquareLook.EndOf(treasure, handles[1]);
            float wf = SquareLook.Lean(handles[0]), wt = SquareLook.Lean(handles[1]);
            float most = Mathf.Max(wf, wt), sum = wf + wt;
            float a = sum > 0f ? wf / sum * most : 0f, b = sum > 0f ? wt / sum * most : 0f;
            Picture(baseLayer, middle, 1f);
            Picture(fightLayer, fe, fe != null && b < 1f ? a / (1f - b) : 0f);
            Picture(treasureLayer, te, te != null ? b : 0f);
        }

        static void Picture(VisualElement layer, SpectrumPoint p, float opacity)
        {
            Texture2D t = p != null ? Theme.Art(ScoutPanel.PortraitOf(p.Persona)) : null;
            layer.style.backgroundImage = t != null ? new StyleBackground(t) : new StyleBackground(StyleKeyword.None);
            layer.style.opacity = t != null ? opacity : 0f;
        }
    }

    // Quads and triangles for one mesh, sent in one go.
    class MeshList
    {
        readonly List<Vertex> vertices = new List<Vertex>();
        readonly List<ushort> indices = new List<ushort>();

        public void Rect(float x0, float y0, float x1, float y1, Color c)
        {
            if (x1 <= x0 || y1 <= y0) return;
            ushort b = (ushort)vertices.Count;
            vertices.Add(new Vertex { position = new Vector3(x0, y1, Vertex.nearZ), tint = c });
            vertices.Add(new Vertex { position = new Vector3(x0, y0, Vertex.nearZ), tint = c });
            vertices.Add(new Vertex { position = new Vector3(x1, y0, Vertex.nearZ), tint = c });
            vertices.Add(new Vertex { position = new Vector3(x1, y1, Vertex.nearZ), tint = c });
            indices.Add(b);
            indices.Add((ushort)(b + 1));
            indices.Add((ushort)(b + 2));
            indices.Add((ushort)(b + 2));
            indices.Add((ushort)(b + 3));
            indices.Add(b);
        }

        // An outline of a rectangle, `width` thick, inside it.
        public void Frame(float x0, float y0, float x1, float y1, float width, Color c)
        {
            Rect(x0, y0, x1, y0 + width, c);
            Rect(x0, y1 - width, x1, y1, c);
            Rect(x0, y0 + width, x0 + width, y1 - width, c);
            Rect(x1 - width, y0 + width, x1, y1 - width, c);
        }

        // A triangle, turned the same way as the quads above (and as the
        // example in Unity's manual), whichever way its corners are given.
        public void Triangle(Vector2 a, Color ca, Vector2 b, Color cb, Vector2 c, Color cc)
        {
            float turn = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            if (turn < 0f)
            {
                Vector2 p = b;
                b = c;
                c = p;
                Color q = cb;
                cb = cc;
                cc = q;
            }
            ushort i = (ushort)vertices.Count;
            vertices.Add(new Vertex { position = new Vector3(a.x, a.y, Vertex.nearZ), tint = ca });
            vertices.Add(new Vertex { position = new Vector3(b.x, b.y, Vertex.nearZ), tint = cb });
            vertices.Add(new Vertex { position = new Vector3(c.x, c.y, Vertex.nearZ), tint = cc });
            indices.Add(i);
            indices.Add((ushort)(i + 1));
            indices.Add((ushort)(i + 2));
        }

        public void Send(MeshGenerationContext ctx)
        {
            if (vertices.Count == 0) return;
            MeshWriteData mesh = ctx.Allocate(vertices.Count, indices.Count);
            foreach (Vertex v in vertices) mesh.SetNextVertex(v);
            foreach (ushort i in indices) mesh.SetNextIndex(i);
        }
    }

    // The square: one cell for each point in steps of 5, coloured by where it
    // leans (SquareLook.CellColour). The picked point carries the player's
    // face, the eight points around it have a thin ring (the side card counts
    // them), and the opposite point has a pale ring (the player who wants
    // the opposite). The corners name the four mixes.
    //
    // Dragging or clicking picks a point, and the arrow keys move it one
    // step. Moved reports each new point at once, so the page follows the
    // pointer; Committed reports when the pointer lets go or a key moved it.
    public class SquarePad : VisualElement
    {
        const float FaceSize = 52f, OppositeSize = 26f;

        readonly GameDefinition game;
        readonly BlendFace face;
        readonly VisualElement opposite;
        double fight, treasure;
        bool dragging;

        public event Action<double, double> Moved;
        public event Action Committed;

        public SquarePad(GameDefinition game, double fight, double treasure)
        {
            this.game = game;
            this.fight = fight;
            this.treasure = treasure;
            focusable = true;
            AddToClassList("vg-pad");
            tooltip = "Drag or click to pick a player. The arrow keys move it one step of 5.";
            generateVisualContent += Draw;

            string[] corners = { "vg-pad__corner--tl", "vg-pad__corner--tr", "vg-pad__corner--bl", "vg-pad__corner--br" };
            double[][] at = { new double[] { 0, 100 }, new double[] { 100, 100 }, new double[] { 0, 0 }, new double[] { 100, 0 } };
            for (int i = 0; i < 4; ++i)
            {
                var label = Theme.Text(SquareLook.NameOf(game, at[i]), null, "vg-pad__corner", corners[i]);
                label.pickingMode = PickingMode.Ignore;
                Add(label);
            }
            opposite = new VisualElement { pickingMode = PickingMode.Ignore };
            opposite.AddToClassList("vg-pad__opposite");
            Add(opposite);
            face = new BlendFace("vg-blend--round");
            face.AddToClassList("vg-pad__face");
            Add(face);

            RegisterCallback<GeometryChangedEvent>(e => Place());
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(e => Finish());
            RegisterCallback<KeyDownEvent>(OnKey);
        }

        // Puts the point somewhere else without reporting it.
        public void Set(double f, double t)
        {
            fight = f;
            treasure = t;
            Place();
            MarkDirtyRepaint();
        }

        void OnDown(PointerDownEvent e)
        {
            if (e.button != 0) return;
            dragging = true;
            this.CapturePointer(e.pointerId);
            Focus();
            MoveTo(e.localPosition);
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (dragging && this.HasPointerCapture(e.pointerId)) MoveTo(e.localPosition);
        }

        void OnUp(PointerUpEvent e)
        {
            if (!dragging) return;
            if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
            Finish();
            e.StopPropagation();
        }

        void Finish()
        {
            if (!dragging) return;
            dragging = false;
            Committed?.Invoke();
        }

        void OnKey(KeyDownEvent e)
        {
            double df = e.keyCode == KeyCode.LeftArrow ? -SquareLook.Step : e.keyCode == KeyCode.RightArrow ? SquareLook.Step : 0;
            double dt = e.keyCode == KeyCode.DownArrow ? -SquareLook.Step : e.keyCode == KeyCode.UpArrow ? SquareLook.Step : 0;
            if (df == 0 && dt == 0) return;
            e.StopPropagation();
            double f = Math.Max(0, Math.Min(100, fight + df)), t = Math.Max(0, Math.Min(100, treasure + dt));
            if (f == fight && t == treasure) return;
            Set(f, t);
            Moved?.Invoke(f, t);
            Committed?.Invoke();
        }

        // The cell under the pointer.
        void MoveTo(Vector2 local)
        {
            float w = layout.width, h = layout.height;
            if (float.IsNaN(w) || w <= 0f || h <= 0f) return;
            int col = Mathf.Clamp(Mathf.FloorToInt(local.x / w * SquareLook.Cells), 0, SquareLook.Cells - 1);
            int row = Mathf.Clamp(Mathf.FloorToInt(local.y / h * SquareLook.Cells), 0, SquareLook.Cells - 1);
            double f = col * SquareLook.Step, t = (SquareLook.Cells - 1 - row) * SquareLook.Step;
            if (f == fight && t == treasure) return;
            Set(f, t);
            Moved?.Invoke(f, t);
        }

        float CellSize => layout.width / SquareLook.Cells;

        void Place()
        {
            face.Show(game, new[] { fight, treasure });
            float c = CellSize;
            if (float.IsNaN(c) || c <= 0f) return;
            face.style.left = (float)(fight / SquareLook.Step) * c + c / 2f - FaceSize / 2f;
            face.style.top = (float)((100 - treasure) / SquareLook.Step) * c + c / 2f - FaceSize / 2f;
            opposite.style.left = (float)((100 - fight) / SquareLook.Step) * c + c / 2f - OppositeSize / 2f;
            opposite.style.top = (float)(treasure / SquareLook.Step) * c + c / 2f - OppositeSize / 2f;
        }

        void Draw(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (float.IsNaN(r.width) || r.width <= 0f || r.height <= 0f) return;
            float c = r.width / SquareLook.Cells, gap = Mathf.Max(1f, Mathf.Round(c * 0.09f));
            var mesh = new MeshList();
            for (int row = 0; row < SquareLook.Cells; ++row)
                for (int col = 0; col < SquareLook.Cells; ++col)
                {
                    double f = col * SquareLook.Step, t = (SquareLook.Cells - 1 - row) * SquareLook.Step;
                    float x0 = r.x + col * c, y0 = r.y + row * c;
                    mesh.Rect(x0, y0, x0 + c - gap, y0 + c - gap, SquareLook.CellColour(game, f, t));
                }
            // The points within one step: the side card's neighbours.
            Color ring = Palette.WithAlpha(Theme.Bone, 0.6f);
            for (int dc = -1; dc <= 1; ++dc)
                for (int dr = -1; dr <= 1; ++dr)
                {
                    if (dc == 0 && dr == 0) continue;
                    int col = (int)Math.Round(fight / SquareLook.Step) + dc, row = SquareLook.Cells - 1 - (int)Math.Round(treasure / SquareLook.Step) + dr;
                    if (col < 0 || row < 0 || col >= SquareLook.Cells || row >= SquareLook.Cells) continue;
                    float x0 = r.x + col * c, y0 = r.y + row * c;
                    mesh.Frame(x0, y0, x0 + c - gap, y0 + c - gap, 2f, ring);
                }
            mesh.Send(ctx);
        }
    }

    // What a price (or a map fact) was on the development levels, as bars:
    // one bar for each value, or for a few values together when there are
    // many. The bars in the range the designer asks for are in the colour of
    // the wish; a price of 0 or less (the wish cost nothing there) is darker.
    // Under the bars, two brass handles hold the range's ends, and two thin
    // brass lines show how far each end can go and still find a level (the
    // rule of 3.5.1, counted on the development levels: SquareGoal.Offers).
    // Dragging near a handle moves it, in whole values. Without a range to
    // change (the side card), a bone line marks one level's value instead.
    public class PriceRange : VisualElement
    {
        const float HandleStrip = 12f;

        readonly List<int> values;
        readonly bool price;
        readonly Color colour;
        readonly Param low, high;
        readonly OfferedRange offered;
        readonly int marker;
        readonly bool hasMarker;
        readonly int vmin, vmax;
        int moving;   // 0 none, 1 the low end, 2 the high end

        // Each change while a handle moves (false), and when it is let go (true).
        public event Action<bool> Changed;

        public PriceRange(List<int> values, bool price, Color colour, Param low, Param high, OfferedRange offered,
                          int? marker = null)
        {
            this.values = values;
            this.price = price;
            this.colour = colour;
            this.low = low;
            this.high = high;
            this.offered = offered;
            hasMarker = marker.HasValue;
            this.marker = marker ?? 0;
            AddToClassList("vg-price-range");
            if (offered != null) AddToClassList("vg-price-range--edit");

            int lo = int.MaxValue, hi = int.MinValue;
            void Take(int v)
            {
                lo = Math.Min(lo, v);
                hi = Math.Max(hi, v);
            }
            foreach (int v in values) Take(v);
            if (low != null) Take(low.Value);
            if (high != null) Take(high.Value);
            if (offered != null)
            {
                Take(offered.AtLeastFrom);
                Take(offered.AtMostTo);
            }
            if (hasMarker) Take(this.marker);
            if (lo > hi) lo = hi = 0;
            vmin = lo;
            vmax = hi;

            generateVisualContent += Draw;
            if (offered == null) return;
            tooltip = "Drag a brass handle to change what the player must pay. Each end stops where too few levels are left.";
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(e => Finish());
        }

        public int Lowest => vmin;
        public int Highest => vmax;
        int Span => vmax - vmin + 1;

        float X(float v, float width) => (v - vmin + 0.5f) / Span * width;

        int ValueAt(float x, float width) => Mathf.Clamp(vmin + Mathf.FloorToInt(x / width * Span), vmin, vmax);

        void OnDown(PointerDownEvent e)
        {
            if (e.button != 0 || low == null || high == null) return;
            float w = layout.width;
            if (float.IsNaN(w) || w <= 0f) return;
            float x = e.localPosition.x;
            moving = Math.Abs(x - X(low.Value, w)) <= Math.Abs(x - X(high.Value, w)) ? 1 : 2;
            if (low.Value == high.Value) moving = x < X(low.Value, w) ? 1 : 2;
            this.CapturePointer(e.pointerId);
            MoveTo(x);
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (moving != 0 && this.HasPointerCapture(e.pointerId)) MoveTo(e.localPosition.x);
        }

        void OnUp(PointerUpEvent e)
        {
            if (moving == 0) return;
            if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
            Finish();
            e.StopPropagation();
        }

        void Finish()
        {
            if (moving == 0) return;
            moving = 0;
            Changed?.Invoke(true);
        }

        // Each end stays inside the values that still find a level, and the
        // low end never passes the high one.
        void MoveTo(float x)
        {
            float w = layout.width;
            if (float.IsNaN(w) || w <= 0f) return;
            int v = ValueAt(x, w);
            if (moving == 1)
            {
                v = Mathf.Clamp(v, offered.AtLeastFrom, Math.Min(offered.AtLeastTo, high.Value));
                if (v == low.Value) return;
                low.Value = v;
            }
            else
            {
                v = Mathf.Clamp(v, Math.Max(offered.AtMostFrom, low.Value), offered.AtMostTo);
                if (v == high.Value) return;
                high.Value = v;
            }
            MarkDirtyRepaint();
            Changed?.Invoke(false);
        }

        void Draw(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (float.IsNaN(r.width) || r.width <= 0f || r.height <= HandleStrip) return;
            float barsTop = r.y, barsBottom = r.yMax - HandleStrip, height = barsBottom - barsTop;
            int span = Span, bins = Math.Min(40, span), width = Mathf.CeilToInt(span / (float)bins);
            bins = Mathf.CeilToInt(span / (float)width);
            var counts = new int[bins];
            foreach (int v in values) ++counts[Math.Min(bins - 1, (v - vmin) / width)];
            int top = 1;
            foreach (int n in counts) top = Math.Max(top, n);

            var mesh = new MeshList();
            int from = low != null ? low.Value : int.MinValue, to = high != null ? high.Value : int.MaxValue;
            Color dim = Theme.Line, none = Theme.Raised;
            for (int b = 0; b < bins; ++b)
            {
                if (counts[b] == 0) continue;
                int a0 = vmin + b * width, a1 = a0 + width - 1;
                float x0 = r.x + (float)(b * width) / span * r.width, x1 = r.x + (float)((b + 1) * width) / span * r.width - 1f;
                float h = Mathf.Max(3f, counts[b] / (float)top * height);
                Color c = price && a1 <= 0 ? none : (a1 >= from && a0 <= to) ? colour : dim;
                mesh.Rect(x0, barsBottom - h, x1, barsBottom, c);
            }
            mesh.Rect(r.x, barsBottom, r.xMax, barsBottom + 1f, Theme.Line);

            if (offered != null)
            {
                // How far each end can go: thin brass lines from the base.
                foreach (int limit in new[] { offered.AtLeastTo, offered.AtMostFrom })
                {
                    float x = r.x + X(limit, r.width);
                    mesh.Rect(x - 0.5f, barsBottom - height * 0.35f, x + 0.5f, barsBottom, Palette.WithAlpha(Theme.Brass, 0.8f));
                }
                // The handles: brass triangles under the base, pointing up.
                foreach (Param end in new[] { low, high })
                {
                    if (end == null) continue;
                    float x = r.x + X(end.Value, r.width), y = barsBottom + 2f;
                    mesh.Triangle(new Vector2(x, y), Theme.Brass, new Vector2(x - 6f, y + 9f), Theme.Brass,
                                  new Vector2(x + 6f, y + 9f), Theme.Brass);
                }
            }
            if (hasMarker)
            {
                float x = r.x + X(marker, r.width);
                mesh.Rect(x - 1f, barsTop, x + 1f, barsBottom, Theme.Bone);
                mesh.Triangle(new Vector2(x, barsBottom + 2f), Theme.Bone, new Vector2(x - 6f, barsBottom + 11f), Theme.Bone,
                              new Vector2(x + 6f, barsBottom + 11f), Theme.Bone);
            }
            mesh.Send(ctx);
        }
    }

    // Soft rays from a point, in a colour that fades out to their ends.
    public class Rays : VisualElement
    {
        const int Count = 28;

        Color colour = Theme.Faint;
        Vector2 centre;

        public Rays()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("vg-rays");
            generateVisualContent += Draw;
        }

        public void Set(Color c, Vector2 at)
        {
            colour = c;
            centre = at;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (float.IsNaN(r.width) || r.width <= 0f || r.height <= 0f) return;
            Vector2 from = float.IsNaN(centre.x) || float.IsNaN(centre.y) ? r.center : centre;
            float reach = Mathf.Max(r.width, r.height);
            Color inner = Palette.WithAlpha(colour, 0.22f), outer = Palette.WithAlpha(colour, 0f);
            var mesh = new MeshList();
            for (int i = 0; i < Count; ++i)
            {
                float a0 = i * Mathf.PI * 2f / Count, a1 = a0 + Mathf.PI * 2f / Count * 0.42f;
                var p0 = new Vector2(from.x + Mathf.Cos(a0) * reach, from.y + Mathf.Sin(a0) * reach);
                var p1 = new Vector2(from.x + Mathf.Cos(a1) * reach, from.y + Mathf.Sin(a1) * reach);
                mesh.Triangle(from, inner, p0, outer, p1, outer);
            }
            mesh.Send(ctx);
        }
    }
}
