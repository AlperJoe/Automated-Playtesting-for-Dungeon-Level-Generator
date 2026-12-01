// Part 5 in Unity, the map: draws a level from the game definition alone.
// Every object is drawn from its Look (colour and shape), so this file has no
// game-specific code. It is the Unity version of src/ui/map_view.cpp.

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public class MapView : VisualElement
    {
        static readonly Color Grid = new Color32(45, 52, 72, 255);
        static readonly Color Bad = new Color32(229, 83, 75, 255);
        static readonly Color EdgeOfDarkTile = new Color32(107, 113, 132, 190);

        GameDefinition game;
        Level level;
        List<int> bad = new List<int>();

        public MapView()
        {
            style.flexGrow = 1;
            generateVisualContent += Draw;
        }

        // Shows a level. `badCells` are outlined in red (tiles a check found).
        public void Show(GameDefinition game, Level level, List<int> badCells)
        {
            this.game = game;
            this.level = level;
            bad = badCells ?? new List<int>();
            MarkDirtyRepaint();
        }

        public static Color ColorOf(uint rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
        }

        void Draw(MeshGenerationContext ctx)
        {
            if (game == null || level == null || level.Empty) return;
            Rect area = contentRect;

            // The empty border around the level is cropped, then the map is centred.
            ContentBounds(level, out int x0, out int y0, out int x1, out int y1);
            int cols = x1 - x0 + 1, rows = y1 - y0 + 1;
            float cell = Mathf.Max(2f, Mathf.Floor(Mathf.Min(area.width / cols, area.height / rows)));
            var origin = new Vector2(Mathf.Floor(area.x + (area.width - cell * cols) * 0.5f),
                                     Mathf.Floor(area.y + (area.height - cell * rows) * 0.5f));
            Vector2 TileMin(int i) => new Vector2(origin.x + (i % level.Width - x0) * cell,
                                                  origin.y + (i / level.Width - y0) * cell);
            Vector2 TileMid(int i) => TileMin(i) + new Vector2(cell * 0.5f, cell * 0.5f);

            Painter2D p = ctx.painter2D;

            // Ground first, then the things on top.
            for (int y = y0; y <= y1; ++y)
                for (int x = x0; x <= x1; ++x)
                {
                    int i = level.Cell(x, y);
                    int g = level.Ground[i];
                    if (g < 0) continue;
                    ObjectDef o = game.Objects[g];
                    Vector2 a = TileMin(i);
                    FillRect(p, a, a + new Vector2(cell, cell), ColorOf(o.Look.Color));
                    if (!o.Blocks && cell >= 8)   // a faint grid makes tiles easy to count
                    {
                        Line(p, new Vector2(a.x + cell - 0.5f, a.y), new Vector2(a.x + cell - 0.5f, a.y + cell), Grid, 1f);
                        Line(p, new Vector2(a.x, a.y + cell - 0.5f), new Vector2(a.x + cell, a.y + cell - 0.5f), Grid, 1f);
                    }
                }
            for (int y = y0; y <= y1; ++y)
                for (int x = x0; x <= x1; ++x)
                {
                    int i = level.Cell(x, y);
                    int t = level.Thing[i];
                    if (t >= 0) DrawIcon(p, game.Objects[t].Look, TileMid(i), cell * 0.32f, 1f);
                }

            foreach (int i in bad)
            {
                if (i < 0 || i >= level.Width * level.Height) continue;
                Vector2 a = TileMin(i);
                StrokeRect(p, a + Vector2.one, a + new Vector2(cell - 1, cell - 1), Bad, Mathf.Max(2f, cell * 0.08f));
            }
        }

        // One object's icon, centred on c with half-size r. The panel will use
        // the same icons, so the panel and the map read as one language.
        public static void DrawIcon(Painter2D p, Look look, Vector2 c, float r, float alpha)
        {
            Color col = ColorOf(look.Color, alpha);
            switch (look.Shape)
            {
                case Shape.Circle:
                    Circle(p, c, r, col);
                    break;
                case Shape.Diamond:
                    Polygon(p, col, new Vector2(c.x, c.y - r * 1.1f), new Vector2(c.x + r * 1.1f, c.y),
                            new Vector2(c.x, c.y + r * 1.1f), new Vector2(c.x - r * 1.1f, c.y));
                    break;
                case Shape.Triangle:
                    Polygon(p, col, new Vector2(c.x, c.y - r), new Vector2(c.x + r, c.y + r * 0.8f),
                            new Vector2(c.x - r, c.y + r * 0.8f));
                    break;
                case Shape.Square:
                    FillRect(p, new Vector2(c.x - r * 0.75f, c.y - r * 0.75f), new Vector2(c.x + r * 0.75f, c.y + r * 0.75f), col);
                    break;
                case Shape.Fill:
                {
                    FillRect(p, new Vector2(c.x - r, c.y - r), new Vector2(c.x + r, c.y + r), col);
                    // A very dark tile gets diagonal lines, the usual drawing
                    // sign for solid matter, so it does not look like an empty box.
                    uint lum = ((look.Color >> 16) & 0xFF) + ((look.Color >> 8) & 0xFF) + (look.Color & 0xFF);
                    if (lum < 120)
                    {
                        float k = r * 0.8f, w = Mathf.Max(1f, r * 0.14f);
                        Color edge = EdgeOfDarkTile;
                        edge.a *= alpha;
                        Line(p, new Vector2(c.x - k, c.y + k), new Vector2(c.x + k, c.y - k), edge, w);
                        Line(p, new Vector2(c.x - k, c.y), new Vector2(c.x, c.y - k), edge, w);
                        Line(p, new Vector2(c.x, c.y + k), new Vector2(c.x + k, c.y), edge, w);
                    }
                    break;
                }
                case Shape.None:
                    break;
            }
        }

        // ── Drawing helpers ────────────────────────────────────────────────

        static void FillRect(Painter2D p, Vector2 a, Vector2 b, Color color)
        {
            Polygon(p, color, a, new Vector2(b.x, a.y), b, new Vector2(a.x, b.y));
        }

        static void StrokeRect(Painter2D p, Vector2 a, Vector2 b, Color color, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(new Vector2(b.x, a.y));
            p.LineTo(b);
            p.LineTo(new Vector2(a.x, b.y));
            p.ClosePath();
            p.Stroke();
        }

        static void Polygon(Painter2D p, Color color, params Vector2[] points)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(points[0]);
            for (int i = 1; i < points.Length; ++i) p.LineTo(points[i]);
            p.ClosePath();
            p.Fill();
        }

        static void Circle(Painter2D p, Vector2 c, float r, Color color)
        {
            const int segments = 28;
            var points = new Vector2[segments];
            for (int i = 0; i < segments; ++i)
            {
                float a = i * Mathf.PI * 2f / segments;
                points[i] = new Vector2(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r);
            }
            Polygon(p, color, points);
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b, Color color, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        // The smallest box that holds every tile with content, plus one tile around it.
        static void ContentBounds(Level level, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = level.Width; y0 = level.Height; x1 = -1; y1 = -1;
            for (int y = 0; y < level.Height; ++y)
                for (int x = 0; x < level.Width; ++x)
                {
                    int i = level.Cell(x, y);
                    if (level.Ground[i] < 0 && level.Thing[i] < 0) continue;
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                    y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                }
            if (x1 < 0) { x0 = 0; y0 = 0; x1 = level.Width - 1; y1 = level.Height - 1; return; }
            x0 = Mathf.Max(0, x0 - 1); y0 = Mathf.Max(0, y0 - 1);
            x1 = Mathf.Min(level.Width - 1, x1 + 1); y1 = Mathf.Min(level.Height - 1, y1 + 1);
        }
    }
}
