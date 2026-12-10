// Part 5 in Unity, the map: draws a level from the game definition alone.
// Every object is drawn from its Look (colour and shape), so this file has no
// game-specific code. It is the Unity version of src/ui/map_view.cpp.
//
// It is drawn like a printed poster (the Vanguard look): a thick ink frame
// with a red shadow beside it, walls hatched with diagonal lines, floor with
// halftone dots. A thing whose Look names a picture (Look.Icon) is drawn
// with that picture from the game's pictures (see GameIcons); any other thing
// is drawn as its shape in its own colour with an ink outline and a pale copy
// a little to the side, like two print plates that do not quite line up.
// Only the style is the tool's; colours, shapes and pictures come from the
// game definition.
//
// It is four layers, so the marks always sit on top of the pictures: this
// element draws the board (ground, shapes), a layer of picture elements sits
// above it, a moving layer above that holds what moves (the hero and things
// popping away), and a marks layer on top draws the path dots and the
// outlines of a pointed-at object and of tiles a check found. The board is
// drawn once for each change of the level or of what lies on it (Show); while
// something moves, only the moving layer and the marks are drawn again.
//
// The walls and the floor follow Runtime/TileStyle.cs, the same rules the
// game in the Game view uses, so both look the same. The hero is drawn like
// every other thing: its picture alone, with nothing behind it.
//
// On top of the level it can show marks: tiles a check found (red outlines),
// a measured path (a ring on its first tile and one dot for each step), an
// object the designer points at (its tiles light up and pulse; the tile the
// hero must reach also gets an arrow with WAY OUT; the map itself lights the
// whole frame), tiles numbered in order (the fights of an agent, 1, 2, 3,
// on small tags), a hero that slides from tile to tile, things that pop
// away when they are taken, and short texts that rise from a tile and fade
// ("-8 HP"). The level page uses the first four; the game inside the window
// (GameScreen) uses the rest. Pointing at a thing shows its name in a small
// stencil label beside it, with its flavour line under the name. The map repaints itself only while something
// moves, so the window is idle otherwise, and then it repaints only what moves.

using System.Collections.Generic;
using Playtester.Core;
using Playtester.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    // A short text that rises from a tile and fades, for example "-11 HP".
    public class Popup
    {
        public int Cell;
        public string Text = "";
        public Color Color;
        public double Start;   // when it appeared, in editor seconds
    }

    // Extra things drawn on top of the map.
    public class MapMarks
    {
        public List<int> Bad = new List<int>();    // tiles of a failed check, outlined in red
        public List<int> Path = new List<int>();   // a measured path, drawn as small dots
        public List<int> Broken = new List<int>(); // the path of a rule this level broke, drawn as brass dots
        public List<int> Numbered = new List<int>(); // tiles numbered 1, 2, 3 in this order, on small tags
        public int Highlight = -1;                 // an object whose tiles light up, or -1
        public bool Arrow;                         // an arrow points at the lit tiles ("WAY OUT")
        public bool FrameGlow;                     // the whole map's frame lights up
        public int Hero = -1;                      // a hero drawn on this tile, or -1
        public int HeroFrom = -1;                  // the tile the hero slides from, or -1
        public double HeroMoved;                   // when the slide started, in editor seconds
        public bool[] Removed;                     // things that are gone and not drawn
        public List<Vanish> Vanishing = new List<Vanish>();   // things popping away
    }

    // A thing that was just taken: it grows a little and fades on its tile.
    public class Vanish
    {
        public int Cell;
        public int Object;     // the object's index in the definition
        public double Start;   // in editor seconds
    }

    public class MapView : VisualElement
    {
        static readonly Color Grid = TileStyle.GridLine;
        static readonly Color Bad = new Color32(229, 83, 75, 255);
        static readonly Color PathDot = new Color32(237, 227, 207, 255);
        static readonly Color PathInk = new Color32(18, 16, 22, 230);   // the dark edge that keeps a dot readable on a picture
        static readonly Color HeroRing = new Color32(237, 227, 207, 255);   // the outline of a pointed-at object
        static readonly Color Dim = new Color32(18, 16, 22, 150);
        static readonly Color Dots = TileStyle.Dots;
        static readonly Color Misprint = new Color32(237, 227, 207, 90);   // the pale copy beside each thing
        static readonly Color EdgeOfDarkTile = new Color32(107, 113, 132, 190);
        const double PopupSeconds = 1.1;
        const double SlideSeconds = 0.09;     // the hero's move from one tile to the next
        const double VanishSeconds = 0.25;    // a taken thing popping away

        GameDefinition game;
        Level level;
        MapMarks marks = new MapMarks();
        List<Popup> popups = new List<Popup>();

        readonly VisualElement iconLayer;     // the pictures of the things that stay put
        readonly List<VisualElement> iconPool = new List<VisualElement>();
        readonly VisualElement moverLayer;    // the hero and things popping away
        readonly List<VisualElement> moverPool = new List<VisualElement>();
        readonly VisualElement marksLayer;    // outlines on top of the pictures
        readonly VisualElement numberLayer;   // the numbers of numbered tiles
        readonly List<Label> numberLabels = new List<Label>();
        readonly VisualElement popupLayer;
        readonly List<Label> popupLabels = new List<Label>();
        readonly Label emptyLabel;
        readonly VisualElement nameLayer;     // the name of the thing under the pointer
        readonly VisualElement nameTag;       // the name and the flavour line, beside the tile
        readonly Label nameLabel;
        readonly Label flavorLabel;
        readonly Label arrowLabel;            // "WAY OUT" beside the arrow
        readonly IVisualElementScheduledItem animation;

        // A part of the level to show instead of all of it, like a close-up
        // photo: CropWidth by CropHeight tiles from (CropX, CropY). A width
        // of 0 shows the whole level.
        public int CropX, CropY, CropWidth, CropHeight;
        // The red shadow beside the frame. The game screen turns it off, so
        // nothing but the board draws the eye while playing.
        public bool Shadow = true;

        // The layout of the last frame: where tile (x0, y0) starts and how big a tile is.
        Vector2 origin;
        float cell;
        int x0, y0, x1, y1;

        // The frame's thickness and its shadow's offset, as parts of a tile.
        const float FrameShare = 0.14f, ShadowShare = 0.24f;
        // A picture covers this part of its tile.
        const float IconShare = 0.9f;

        public MapView()
        {
            AddToClassList("vg-map");
            style.flexGrow = 1;
            generateVisualContent += Draw;

            emptyLabel = new Label("No level yet.");
            emptyLabel.AddToClassList("vg-map__empty");
            emptyLabel.pickingMode = PickingMode.Ignore;
            Add(emptyLabel);

            iconLayer = NewLayer();
            Add(iconLayer);
            moverLayer = NewLayer();
            moverLayer.generateVisualContent += DrawMovers;
            Add(moverLayer);
            marksLayer = NewLayer();
            marksLayer.generateVisualContent += DrawMarks;
            Add(marksLayer);
            numberLayer = NewLayer();
            Add(numberLayer);
            popupLayer = NewLayer();
            Add(popupLayer);
            nameLayer = NewLayer();
            nameTag = new VisualElement { pickingMode = PickingMode.Ignore };
            nameTag.AddToClassList("vg-thing-name");
            nameTag.style.position = Position.Absolute;
            nameTag.style.display = DisplayStyle.None;
            nameLabel = new Label { pickingMode = PickingMode.Ignore };
            nameLabel.AddToClassList("vg-stencil-bold");
            nameLabel.AddToClassList("vg-thing-name__name");
            if (Theme.StencilBold != null)
                nameLabel.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(Theme.StencilBold));
            nameTag.Add(nameLabel);
            flavorLabel = new Label { pickingMode = PickingMode.Ignore };
            flavorLabel.AddToClassList("vg-thing-name__flavor");
            nameTag.Add(flavorLabel);
            nameLayer.Add(nameTag);
            arrowLabel = new Label("WAY OUT") { pickingMode = PickingMode.Ignore };
            arrowLabel.AddToClassList("vg-stencil-bold");
            arrowLabel.AddToClassList("vg-map__arrow-label");
            if (Theme.StencilBold != null)
                arrowLabel.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(Theme.StencilBold));
            arrowLabel.style.position = Position.Absolute;
            arrowLabel.style.display = DisplayStyle.None;
            nameLayer.Add(arrowLabel);
            Add(nameLayer);

            // The pictures are elements, so they move when the map's size changes.
            RegisterCallback<GeometryChangedEvent>(e =>
            {
                LayoutIcons();
                LayoutMovers();
                LayoutNumbers();
                PlaceArrowLabel();
            });
            RegisterCallback<PointerMoveEvent>(e => ShowNameAt(e.localPosition));
            RegisterCallback<PointerLeaveEvent>(e => nameTag.style.display = DisplayStyle.None);

            animation = schedule.Execute(Tick).Every(16);
            animation.Pause();
        }

        static VisualElement NewLayer()
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = 0;
            layer.style.right = layer.style.bottom = 0;
            return layer;
        }

        // Shows a level with its marks. `popups` is a list of rising texts;
        // the map reads it and leaves it alone.
        public void Show(GameDefinition game, Level level, MapMarks marks, List<Popup> popups)
        {
            // A name from another level would point at the wrong thing.
            if (level != this.level) nameTag.style.display = DisplayStyle.None;
            this.game = game;
            this.level = level;
            this.marks = marks ?? new MapMarks();
            this.popups = popups ?? new List<Popup>();
            emptyLabel.style.display = level == null || level.Empty ? DisplayStyle.Flex : DisplayStyle.None;
            MarkDirtyRepaint();
            moverLayer.MarkDirtyRepaint();
            marksLayer.MarkDirtyRepaint();
            LayoutIcons();
            LayoutMovers();
            LayoutNumbers();
            PlaceArrowLabel();
            UpdatePopups();
            if (Animating()) animation.Resume();
        }

        static double Now => EditorApplication.timeSinceStartup;

        bool Animating()
        {
            if (marks.Highlight >= 0 || marks.FrameGlow) return true;
            if (Sliding || Vanishing()) return true;
            foreach (Popup p in popups)
                if (Now - p.Start < PopupSeconds) return true;
            return false;
        }

        bool Sliding => marks.Hero >= 0 && marks.HeroFrom >= 0 && Now - marks.HeroMoved < SlideSeconds;

        bool Vanishing()
        {
            foreach (Vanish v in marks.Vanishing)
                if (Now - v.Start < VanishSeconds) return true;
            return false;
        }

        // One frame of animation. The board (every tile, with its lines and
        // dots) and the pictures of the things that stay put are costly, so a
        // frame never draws them; Show draws them once for each change. A
        // frame draws the moving layer (the hero sliding, things popping
        // away) and the marks layer (a pulsing outline, the path, the arrow),
        // which are cheap.
        void Tick()
        {
            moverLayer.MarkDirtyRepaint();
            LayoutMovers();
            marksLayer.MarkDirtyRepaint();
            if (marks.Arrow) PlaceArrowLabel();
            UpdatePopups();
            if (!Animating())
            {
                LayoutMovers();   // the last places, so a move never stops a frame short
                animation.Pause();
            }
        }

        // Where the hero is drawn: on its tile, or on its way there.
        Vector2 HeroCentre()
        {
            Vector2 to = TileMid(marks.Hero);
            if (!Sliding) return to;
            float t = Mathf.Clamp01((float)((Now - marks.HeroMoved) / SlideSeconds));
            return Vector2.Lerp(TileMid(marks.HeroFrom), to, t * (2f - t));
        }

        // The name of the thing under the pointer, in a small stencil label
        // beside its tile, with its flavour line under it when it has one.
        // Nothing is shown over the floor or a wall.
        void ShowNameAt(Vector2 local)
        {
            ObjectDef thing = null;
            int tile = -1;
            if (ComputeLayout())
            {
                int x = Mathf.FloorToInt((local.x - origin.x) / cell) + x0;
                int y = Mathf.FloorToInt((local.y - origin.y) / cell) + y0;
                if (x >= x0 && x <= x1 && y >= y0 && y <= y1)
                {
                    tile = level.Cell(x, y);
                    int t = level.Thing[tile];
                    if (marks.Hero == tile) thing = HeroObject();
                    else if (t >= 0 && !IsRemoved(tile)) thing = game.Objects[t];
                }
            }
            if (thing == null)
            {
                nameTag.style.display = DisplayStyle.None;
                return;
            }
            bool flavor = !string.IsNullOrEmpty(thing.Flavor);
            nameLabel.text = thing.Name.ToUpperInvariant();
            flavorLabel.text = flavor ? thing.Flavor : "";
            flavorLabel.style.display = flavor ? DisplayStyle.Flex : DisplayStyle.None;
            nameTag.style.display = DisplayStyle.Flex;
            Vector2 a = TileMin(tile);
            // Its middle is level with the tile's middle.
            nameTag.style.top = a.y + cell * 0.5f - (flavor ? 22f : 13f);
            // Beside the tile, on the side with more room.
            if (a.x + cell * 0.5f < contentRect.center.x)
            {
                nameTag.style.left = a.x + cell + 4f;
                nameTag.style.right = StyleKeyword.Auto;
            }
            else
            {
                nameTag.style.right = contentRect.width - a.x + 4f;
                nameTag.style.left = StyleKeyword.Auto;
            }
        }

        // The main character's object, which is drawn on the hero's tile.
        ObjectDef HeroObject()
        {
            foreach (ObjectDef o in game.Objects)
                if (o.Category == Category.MainCharacter && o.Layer == Layer.None) return o;
            return new ObjectDef { Name = "Hero" };
        }

        public static Color ColorOf(uint rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
        }

        bool ComputeLayout()
        {
            if (game == null || level == null || level.Empty) return false;
            Rect area = contentRect;
            if (area.width <= 0 || area.height <= 0) return false;
            // The empty border around the level is cropped (or the close-up
            // is taken), then the map is centred.
            if (CropWidth > 0 && CropHeight > 0)
            {
                x0 = Mathf.Clamp(CropX, 0, level.Width - 1);
                y0 = Mathf.Clamp(CropY, 0, level.Height - 1);
                x1 = Mathf.Min(level.Width - 1, x0 + CropWidth - 1);
                y1 = Mathf.Min(level.Height - 1, y0 + CropHeight - 1);
            }
            else
            {
                ContentBounds(level, out x0, out y0, out x1, out y1);
            }
            int cols = x1 - x0 + 1, rows = y1 - y0 + 1;
            // Room for the frame on every side and the shadow on the right and below.
            float extra = 2 * FrameShare + (Shadow ? ShadowShare : 0f);
            cell = Mathf.Max(2f, Mathf.Floor(Mathf.Min(area.width / (cols + extra), area.height / (rows + extra))));
            float w = cell * (cols + extra), h = cell * (rows + extra);
            origin = new Vector2(Mathf.Floor(area.x + (area.width - w) * 0.5f + cell * FrameShare),
                                 Mathf.Floor(area.y + (area.height - h) * 0.5f + cell * FrameShare));
            return true;
        }

        Vector2 TileMin(int i) => new Vector2(origin.x + (i % level.Width - x0) * cell, origin.y + (i / level.Width - y0) * cell);
        Vector2 TileMid(int i) => TileMin(i) + new Vector2(cell * 0.5f, cell * 0.5f);
        bool IsRemoved(int i) => marks.Removed != null && i < marks.Removed.Length && marks.Removed[i];

        void Draw(MeshGenerationContext ctx)
        {
            if (!ComputeLayout()) return;
            Painter2D p = ctx.painter2D;
            int cols = x1 - x0 + 1, rows = y1 - y0 + 1;
            bool highlighting = marks.Highlight >= 0;

            // The red shadow (when it is on), then the ink frame, like a poster
            // pinned on a wall.
            Vector2 size = new Vector2(cell * cols, cell * rows);
            float frame = Mathf.Max(3f, cell * FrameShare), shadow = Mathf.Max(4f, cell * ShadowShare);
            if (Shadow)
                FillRect(p, origin + new Vector2(shadow - frame, shadow - frame), origin + size + new Vector2(shadow + frame, shadow + frame),
                         Theme.Blood);
            FillRect(p, origin - new Vector2(frame, frame), origin + size + new Vector2(frame, frame), Theme.InkDeep);

            // Ground first, then the things. The path is drawn on the marks
            // layer, above the pictures, so no dot is hidden.
            for (int y = y0; y <= y1; ++y)
                for (int x = x0; x <= x1; ++x)
                {
                    int i = level.Cell(x, y);
                    int g = level.Ground[i];
                    if (g < 0) continue;
                    ObjectDef o = game.Objects[g];
                    Vector2 a = TileMin(i);
                    FillRect(p, a, a + new Vector2(cell, cell), ColorOf(o.Look.Color));
                    if (o.Blocks)
                    {
                        if (cell >= 8) HatchTile(p, a, ColorOf(o.Look.Color));
                    }
                    else if (cell >= 8)
                    {
                        DotTile(p, a);
                        // A faint grid makes tiles easy to count.
                        Line(p, new Vector2(a.x + cell - 0.5f, a.y), new Vector2(a.x + cell - 0.5f, a.y + cell), Grid, 1f);
                        Line(p, new Vector2(a.x, a.y + cell - 0.5f), new Vector2(a.x + cell, a.y + cell - 0.5f), Grid, 1f);
                    }
                }
            // While an object is highlighted, everything else steps back.
            if (highlighting)
                FillRect(p, origin, origin + new Vector2(cell * cols, cell * rows), Dim);
            for (int y = y0; y <= y1; ++y)
                for (int x = x0; x <= x1; ++x)
                {
                    int i = level.Cell(x, y);
                    bool litGround = highlighting && level.Ground[i] == marks.Highlight;
                    int t = level.Thing[i];
                    bool litThing = highlighting && t == marks.Highlight && !IsRemoved(i);
                    Vector2 a = TileMin(i);
                    if (litGround)   // redraw the tile on top of the dimming
                        FillRect(p, a, a + new Vector2(cell, cell), ColorOf(game.Objects[level.Ground[i]].Look.Color));
                    // A thing with a picture is drawn by the picture layer.
                    if (t >= 0 && !IsRemoved(i) && Picture(game.Objects[t].Look) == null)
                    {
                        float alpha = highlighting && !litThing ? 110f / 255f : 1f;
                        DrawPrintedIcon(p, game.Objects[t].Look, TileMid(i), cell * 0.32f, alpha);
                    }
                }
        }

        // The moving layer: things popping away and the hero, drawn here when
        // they have no picture (a picture is an element of this layer).
        void DrawMovers(MeshGenerationContext ctx)
        {
            if (!ComputeLayout()) return;
            Painter2D p = ctx.painter2D;
            foreach (Vanish v in marks.Vanishing)
            {
                float age = (float)((Now - v.Start) / VanishSeconds);
                if (age < 0f || age >= 1f || v.Object < 0 || v.Object >= game.Objects.Count) continue;
                Look gone = game.Objects[v.Object].Look;
                if (Picture(gone) == null)
                    DrawPrintedIcon(p, gone, TileMid(v.Cell), cell * 0.32f * (1f + 0.6f * age), 1f - age);
            }

            if (marks.Hero >= 0)
            {
                Vector2 c = HeroCentre();
                Look look = HeroLook();
                if (Picture(look) == null) DrawPrintedIcon(p, look, c, cell * 0.3f, 1f);
            }
        }

        // The marks layer: the path, the pulsing outline of the object the
        // designer points at, and the red outline of tiles a check found. It
        // sits above the pictures.
        void DrawMarks(MeshGenerationContext ctx)
        {
            if (!ComputeLayout()) return;
            Painter2D p = ctx.painter2D;
            DrawPath(p, marks.Broken, Theme.Brass);
            DrawPath(p, marks.Path, PathDot);
            float pulse = 0.65f + 0.35f * Mathf.Sin((float)Now * 5f);
            if (marks.FrameGlow)
            {
                // Pointing at the map itself lights its whole frame; so does a
                // floor of a run that broke a rule.
                int cols = x1 - x0 + 1, rows = y1 - y0 + 1;
                float frame = Mathf.Max(3f, cell * FrameShare);
                float width = Mathf.Max(2f, frame * 0.6f);
                Vector2 a = origin - new Vector2(frame - width * 0.5f, frame - width * 0.5f);
                Vector2 b = origin + new Vector2(cell * cols, cell * rows) + new Vector2(frame - width * 0.5f, frame - width * 0.5f);
                StrokeRect(p, a, b, Palette.WithAlpha(Theme.Brass, pulse), width);
            }
            if (marks.Highlight >= 0)
            {
                for (int y = y0; y <= y1; ++y)
                    for (int x = x0; x <= x1; ++x)
                    {
                        int i = level.Cell(x, y);
                        bool lit = level.Ground[i] == marks.Highlight ||
                                   (level.Thing[i] == marks.Highlight && !IsRemoved(i));
                        if (!lit) continue;
                        Vector2 a = TileMin(i);
                        StrokeRect(p, a + new Vector2(1.5f, 1.5f), a + new Vector2(cell - 1.5f, cell - 1.5f),
                                   Palette.WithAlpha(HeroRing, pulse), Mathf.Max(1.5f, cell * 0.06f));
                    }
                int arrowTile = ArrowTile();
                if (arrowTile >= 0) DrawArrow(p, arrowTile);
            }
            foreach (int i in marks.Bad)
            {
                if (i < 0 || i >= level.Width * level.Height) continue;
                Vector2 a = TileMin(i);
                StrokeRect(p, a + Vector2.one, a + new Vector2(cell - 1, cell - 1), Bad, Mathf.Max(2f, cell * 0.08f));
            }
        }

        // The tile the arrow points at: the first lit tile, when the marks ask
        // for an arrow. -1 otherwise.
        int ArrowTile()
        {
            if (!marks.Arrow || marks.Highlight < 0) return -1;
            for (int y = y0; y <= y1; ++y)
                for (int x = x0; x <= x1; ++x)
                {
                    int i = level.Cell(x, y);
                    if (level.Ground[i] == marks.Highlight || (level.Thing[i] == marks.Highlight && !IsRemoved(i))) return i;
                }
            return -1;
        }

        // Where the arrow is: it comes from above, or from below when the
        // tile is on the top rows, and it bobs a little. `dir` is -1 when its
        // tail is above the tip.
        void ArrowPlace(int tile, out float cx, out float tipY, out float dir, out float length)
        {
            Vector2 a = TileMin(tile);
            cx = a.x + cell * 0.5f;
            bool fromAbove = tile / level.Width - y0 >= 2;
            dir = fromAbove ? -1f : 1f;
            length = cell * 1.1f;
            float bob = Mathf.Sin((float)Now * 5f) * cell * 0.08f;
            tipY = (fromAbove ? a.y - cell * 0.08f : a.y + cell * 1.08f) + bob;
        }

        // A brass arrow pointing at a tile ("WAY OUT" sits at its tail).
        void DrawArrow(Painter2D p, int tile)
        {
            ArrowPlace(tile, out float cx, out float tipY, out float dir, out float length);
            float headLength = cell * 0.42f, headHalf = cell * 0.34f, shaftHalf = cell * 0.12f;
            Vector2 P(float x, float along) => new Vector2(cx + x, tipY + dir * along);
            Vector2[] points =
            {
                P(0f, 0f), P(-headHalf, headLength), P(-shaftHalf, headLength), P(-shaftHalf, length),
                P(shaftHalf, length), P(shaftHalf, headLength), P(headHalf, headLength),
            };
            Polygon(p, Theme.Brass, points);
            p.strokeColor = Theme.InkDeep;
            p.lineWidth = Mathf.Max(2f, cell * 0.06f);
            p.BeginPath();
            p.MoveTo(points[0]);
            for (int k = 1; k < points.Length; ++k) p.LineTo(points[k]);
            p.ClosePath();
            p.Stroke();
        }

        // Moves "WAY OUT" to the arrow's tail, or hides it.
        void PlaceArrowLabel()
        {
            int tile = ComputeLayout() ? ArrowTile() : -1;
            if (tile < 0)
            {
                arrowLabel.style.display = DisplayStyle.None;
                return;
            }
            ArrowPlace(tile, out float cx, out float tipY, out float dir, out float length);
            arrowLabel.style.display = DisplayStyle.Flex;
            arrowLabel.style.left = cx;
            arrowLabel.style.top = tipY + dir * (length + 2f);
            arrowLabel.style.translate = new Translate(Length.Percent(-50), Length.Percent(dir < 0 ? -100 : 0));
        }

        // A path: a small ring on the tile it starts from, and one dot on
        // every tile the hero steps onto, the last one included. So the dots
        // can be counted, and their number is the number of steps. A tile the
        // hero steps onto twice gets two dots side by side.
        void DrawPath(Painter2D p, List<int> path, Color dot)
        {
            if (path == null || path.Count == 0) return;
            int size = level.Width * level.Height;
            float r = Mathf.Max(2f, cell * 0.1f);
            float edge = Mathf.Max(1f, cell * 0.035f);

            if (path[0] >= 0 && path[0] < size)
            {
                Vector2 c = TileMid(path[0]);
                Ring(p, c, r * 1.9f, PathInk, edge * 2f + 2.5f);
                Ring(p, c, r * 1.9f, dot, 2.5f);
            }

            var visits = new Dictionary<int, int>();
            for (int k = 1; k < path.Count; ++k)
            {
                if (path[k] >= 0) visits[path[k]] = visits.TryGetValue(path[k], out int n) ? n + 1 : 1;
            }
            var drawn = new Dictionary<int, int>();
            for (int k = 1; k < path.Count; ++k)
            {
                int tile = path[k];
                if (tile < 0 || tile >= size) continue;
                drawn[tile] = drawn.TryGetValue(tile, out int before) ? before + 1 : 1;
                // Visits of one tile sit in a short row across its middle.
                float gap = r * 2.6f;
                float shift = (drawn[tile] - 1 - (visits[tile] - 1) * 0.5f) * gap;
                Vector2 c = TileMid(tile) + new Vector2(shift, 0f);
                Circle(p, c, r + edge, PathInk);
                Circle(p, c, r, dot);
            }
        }

        Texture2D Picture(Look look) => game == null ? null : Playtester.Runtime.GameIcons.Texture(game.Id, look);

        Look HeroLook()
        {
            foreach (ObjectDef o in game.Objects)
                if (o.Category == Category.MainCharacter && o.Layer == Layer.None) return o.Look;
            return new Look(0xA8F0A0, Shape.Circle);
        }

        // Places one picture element on every thing that has a picture, and
        // fades the others while an object is pointed at. Runs when the level,
        // the marks or the map's size change, never on an animation frame.
        void LayoutIcons()
        {
            int used = 0;
            if (ComputeLayout())
            {
                bool highlighting = marks.Highlight >= 0;
                for (int y = y0; y <= y1; ++y)
                    for (int x = x0; x <= x1; ++x)
                    {
                        int i = level.Cell(x, y);
                        int t = level.Thing[i];
                        if (t < 0 || IsRemoved(i)) continue;
                        Texture2D tex = Picture(game.Objects[t].Look);
                        if (tex == null) continue;
                        bool lit = t == marks.Highlight;
                        PlacePicture(iconPool, iconLayer, ref used, TileMid(i), tex, highlighting && !lit ? 0.43f : 1f);
                    }
            }
            for (int k = used; k < iconPool.Count; ++k) iconPool[k].style.display = DisplayStyle.None;
        }

        // The pictures of what moves: things popping away, and the hero on
        // its tile or on its way there. Runs on every animation frame.
        void LayoutMovers()
        {
            int used = 0;
            if (ComputeLayout())
            {
                foreach (Vanish v in marks.Vanishing)
                {
                    float age = (float)((Now - v.Start) / VanishSeconds);
                    if (age < 0f || age >= 1f || v.Object < 0 || v.Object >= game.Objects.Count) continue;
                    Texture2D tex = Picture(game.Objects[v.Object].Look);
                    if (tex != null) PlacePicture(moverPool, moverLayer, ref used, TileMid(v.Cell), tex, 1f - age, 1f + 0.6f * age);
                }
                if (marks.Hero >= 0)
                {
                    Texture2D tex = Picture(HeroLook());
                    if (tex != null) PlacePicture(moverPool, moverLayer, ref used, HeroCentre(), tex, 1f);
                }
            }
            for (int k = used; k < moverPool.Count; ++k) moverPool[k].style.display = DisplayStyle.None;
        }

        // Shows `tex` on the next element of `pool`, made in `layer` when the
        // pool has none left, centred on `centre`.
        void PlacePicture(List<VisualElement> pool, VisualElement layer, ref int used, Vector2 centre, Texture2D tex,
                          float opacity, float scale = 1f)
        {
            if (used == pool.Count)
            {
                var made = new VisualElement { pickingMode = PickingMode.Ignore };
                made.style.position = Position.Absolute;
                pool.Add(made);
                layer.Add(made);
            }
            VisualElement e = pool[used++];
            float size = Mathf.Floor(cell * IconShare);
            Vector2 a = centre - new Vector2(size * 0.5f, size * 0.5f);
            e.style.display = DisplayStyle.Flex;
            e.style.left = a.x;
            e.style.top = a.y;
            e.style.width = size;
            e.style.height = size;
            e.style.backgroundImage = new StyleBackground(tex);
            e.style.opacity = opacity;
            e.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        // The numbers of numbered tiles: a small ink tag with a bone number
        // over the tile's upper left corner, 1 for the first tile in the list.
        // They are labels, so they move when the map's size changes.
        void LayoutNumbers()
        {
            int shown = 0;
            if (ComputeLayout())
                for (int k = 0; k < marks.Numbered.Count; ++k)
                {
                    int i = marks.Numbered[k];
                    if (i < 0 || i >= level.Width * level.Height) continue;
                    int x = i % level.Width, y = i / level.Width;
                    if (x < x0 || x > x1 || y < y0 || y > y1) continue;
                    if (shown == numberLabels.Count)
                    {
                        var made = new Label { pickingMode = PickingMode.Ignore };
                        made.AddToClassList("vg-map__number");
                        made.AddToClassList("vg-stencil-bold");
                        if (Theme.StencilBold != null)
                            made.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(Theme.StencilBold));
                        made.style.position = Position.Absolute;
                        numberLabels.Add(made);
                        numberLayer.Add(made);
                    }
                    Label label = numberLabels[shown++];
                    Vector2 a = TileMin(i);
                    float size = Mathf.Clamp(Mathf.Round(cell * 0.45f), 13f, 20f);
                    label.text = (k + 1).ToString();
                    label.style.display = DisplayStyle.Flex;
                    label.style.fontSize = Mathf.Round(size * 0.75f);
                    label.style.minWidth = size;
                    label.style.height = size;
                    label.style.left = a.x - size * 0.3f;
                    label.style.top = a.y - size * 0.3f;
                }
            for (int j = shown; j < numberLabels.Count; ++j) numberLabels[j].style.display = DisplayStyle.None;
        }

        // The rising texts are labels on top of the map, moved and faded each frame.
        void UpdatePopups()
        {
            int shown = 0;
            if (ComputeLayout())
            {
                foreach (Popup pop in popups)
                {
                    float age = (float)((Now - pop.Start) / PopupSeconds);
                    if (age < 0f || age >= 1f || pop.Cell < 0) continue;
                    if (shown == popupLabels.Count)
                    {
                        var made = new Label { pickingMode = PickingMode.Ignore };
                        made.AddToClassList("vg-popup");
                        made.AddToClassList("vg-stencil");
                        if (Theme.Stencil != null)
                            made.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(Theme.Stencil));
                        popupLabels.Add(made);
                        popupLayer.Add(made);
                    }
                    Label label = popupLabels[shown++];
                    const float width = 160f;
                    float size = Mathf.Max(13f, cell * 0.42f);
                    Vector2 c = TileMid(pop.Cell);
                    label.text = pop.Text;
                    label.style.display = DisplayStyle.Flex;
                    label.style.fontSize = size;
                    label.style.width = width;
                    label.style.left = c.x - width * 0.5f;
                    label.style.top = c.y - cell * 0.55f - cell * 0.6f * age - size * 0.7f;
                    label.style.color = Palette.WithAlpha(pop.Color, 1f - age * age);
                }
            }
            for (int i = shown; i < popupLabels.Count; ++i) popupLabels[i].style.display = DisplayStyle.None;
        }

        // Diagonal lines across a wall tile: the drawing sign for solid matter.
        void HatchTile(Painter2D p, Vector2 a, Color tile)
        {
            // The same lines as the game's wall tiles (TileStyle).
            Color hatch = TileStyle.HatchColor(tile);
            float w = Mathf.Max(1f, cell * TileStyle.HatchWidth);
            for (int k = 1; k <= TileStyle.HatchLines; ++k)
            {
                float s = cell * k * TileStyle.HatchStep;   // the line x + y = s, in the tile
                Vector2 from = s <= cell ? new Vector2(a.x, a.y + s) : new Vector2(a.x + s - cell, a.y + cell);
                Vector2 to = s <= cell ? new Vector2(a.x + s, a.y) : new Vector2(a.x + cell, a.y + s - cell);
                Line(p, from, to, hatch, w);
            }
        }

        // Halftone dots on a floor tile.
        void DotTile(Painter2D p, Vector2 a)
        {
            int n = TileStyle.DotsPerSide;
            float r = Mathf.Max(0.7f, cell * TileStyle.DotRadius);
            for (int dy = 0; dy < n; ++dy)
                for (int dx = 0; dx < n; ++dx)
                    SmallDot(p, new Vector2(a.x + cell * (dx + 0.5f) / n, a.y + cell * (dy + 0.5f) / n), r, Dots);
        }

        // A thing on the map: a pale copy a little to the side, then the
        // shape in its own colour with an ink outline.
        public static void DrawPrintedIcon(Painter2D p, Look look, Vector2 c, float r, float alpha)
        {
            Vector2[] shape = ShapePoints(look.Shape, c, r);
            if (shape == null)
            {
                DrawIcon(p, look, c, r, alpha);
                return;
            }
            Vector2 shift = new Vector2(r * 0.2f, r * 0.2f);
            var copy = new Vector2[shape.Length];
            for (int i = 0; i < shape.Length; ++i) copy[i] = shape[i] + shift;
            Color misprint = Misprint;
            misprint.a *= alpha;
            Polygon(p, misprint, copy);
            Polygon(p, ColorOf(look.Color, alpha), shape);
            Color ink = Theme.InkDeep;
            ink.a *= alpha;
            p.strokeColor = ink;
            p.lineWidth = Mathf.Max(1f, r * 0.12f);
            p.BeginPath();
            p.MoveTo(shape[0]);
            for (int i = 1; i < shape.Length; ++i) p.LineTo(shape[i]);
            p.ClosePath();
            p.Stroke();
        }

        // The outline of a shape, or null for shapes drawn differently.
        static Vector2[] ShapePoints(Shape shape, Vector2 c, float r)
        {
            switch (shape)
            {
                case Shape.Circle:
                {
                    const int segments = 28;
                    var points = new Vector2[segments];
                    for (int i = 0; i < segments; ++i)
                    {
                        float a = i * Mathf.PI * 2f / segments;
                        points[i] = new Vector2(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r);
                    }
                    return points;
                }
                case Shape.Diamond:
                    return new[] { new Vector2(c.x, c.y - r * 1.1f), new Vector2(c.x + r * 1.1f, c.y),
                                   new Vector2(c.x, c.y + r * 1.1f), new Vector2(c.x - r * 1.1f, c.y) };
                case Shape.Triangle:
                    return new[] { new Vector2(c.x, c.y - r), new Vector2(c.x + r, c.y + r * 0.8f), new Vector2(c.x - r, c.y + r * 0.8f) };
                case Shape.Square:
                case Shape.Fill:
                {
                    float k = shape == Shape.Square ? r * 0.75f : r;
                    return new[] { new Vector2(c.x - k, c.y - k), new Vector2(c.x + k, c.y - k),
                                   new Vector2(c.x + k, c.y + k), new Vector2(c.x - k, c.y + k) };
                }
            }
            return null;
        }

        static void SmallDot(Painter2D p, Vector2 c, float r, Color color)
        {
            Polygon(p, color, new Vector2(c.x - r, c.y), new Vector2(c.x, c.y - r), new Vector2(c.x + r, c.y), new Vector2(c.x, c.y + r));
        }

        // One object's icon, centred on c with half-size r. The panel uses the
        // same icons, so the panel and the map read as one language.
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

        static void Ring(Painter2D p, Vector2 c, float r, Color color, float width)
        {
            const int segments = 28;
            p.strokeColor = color;
            p.lineWidth = width;
            p.BeginPath();
            for (int i = 0; i < segments; ++i)
            {
                float a = i * Mathf.PI * 2f / segments;
                var point = new Vector2(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r);
                if (i == 0) p.MoveTo(point);
                else p.LineTo(point);
            }
            p.ClosePath();
            p.Stroke();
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
