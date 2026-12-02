// The game: plays the level from the editor window when the designer presses
// Unity's Play button. In Roguelite it plays the run: the levels one after
// another, with the HP and the other stats carried from level to level. Dying
// ends the run; clearing the last level completes it.
//
// It sets itself up in whatever scene is open, so no scene file is needed.
// When the window wrote no play session, it does nothing and the scene plays
// as usual. It uses the same C# rules as the window's Scout, so what the
// designer tested is what is played here.
//
// The look is the window's (Vanguard): ink, bone, blood and brass, the board
// in a thick ink frame with a red shadow beside it, and the same two fonts
// (Big Shoulders Stencil and Big Shoulders, loaded from Resources). Every
// object is drawn from its Look, so there is no game-specific code.
//
// The Game view has three parts. A band across the top holds the HUD: the
// game's and the level's names on the left, then the HP bar, the other
// stats, the turn and, in Roguelite, "Level k of 10". A band across the
// bottom holds the keys. The board fills the space between them, as large
// as it fits, so nothing is drawn over it while the level is played.
//
// Keys: the arrow keys or W, A, S, D move; R restarts the level (or the run).
//
// The order of the levels (clear one, the next starts with the stats carried
// over; die, and the run is over) is PlayRun in the core, the same flow the
// window's own game uses. While a game runs, LevelGame.Current lets the
// editor's STOP window see when it is over.

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine;

namespace Playtester.Runtime
{
    public class LevelGame : MonoBehaviour
    {
        // The Vanguard colours, the same as in the window (Editor/Theme.cs).
        static readonly Color Canvas = new Color32(0x12, 0x10, 0x16, 255);    // ink
        static readonly Color InkDeep = new Color32(0x0A, 0x09, 0x0C, 255);   // the board's frame
        static readonly Color Soot = new Color32(0x1E, 0x1A, 0x20, 255);      // the HUD and help bands
        static readonly Color Frame = new Color32(0x2A, 0x24, 0x2B, 255);     // an empty bar
        static readonly Color Text = new Color32(0xED, 0xE3, 0xCF, 255);      // bone
        static readonly Color Muted = new Color32(0xB5, 0xAA, 0x9C, 255);
        static readonly Color Good = new Color32(0x7C, 0xC5, 0x76, 255);
        static readonly Color Brass = new Color32(0xD9, 0xA4, 0x41, 255);
        static readonly Color Blood = new Color32(0xC8, 0x35, 0x2B, 255);

        // The board's frame and its red shadow, in tiles.
        const float FrameTiles = 0.14f, ShadowTiles = 0.24f;

        // Sizes in tiles, as in the window's map.
        const float ThingRadius = 0.32f, HeroRadius = 0.3f;
        const float PictureShare = 0.9f;         // a thing's picture covers this part of its tile
        const float SlideSeconds = 0.09f, PopupSeconds = 1.1f;
        const float NextLevelSeconds = 0.9f;   // Roguelite: the pause between a cleared level and the next

        // The bands, in text units (see Unit): a HUD row, the space above and
        // below the rows, the help band, and the space around the board.
        const float RowUnits = 2.2f, BandEdgeUnits = 0.4f, HelpUnits = 2.4f, BoardPadUnits = 0.8f;

        // The game that runs now, or null. The editor's STOP window reads it.
        public static LevelGame Current { get; private set; }

        // The play-through is over: the hero died, or cleared the last level.
        public bool IsOver => play != null && play.Over;
        public bool IsWon => play != null && play.Won;
        public bool IsRun => play != null && play.Roguelite;

        PlaySession session;
        PlayRun play;
        GameDefinition game;
        List<Level> levels = new List<Level>();
        List<long> seeds = new List<long>();
        int levelIndex;
        Level level;
        PlayState state;
        string problem = "";
        float nextLevelAt = -1f;               // Roguelite: when the next level starts, or -1

        ShapeSprites shapes;
        Transform board;
        SpriteRenderer[] things = new SpriteRenderer[0];   // per tile, or null
        Transform hero;
        Vector3 heroFrom, heroTo;
        float slideStart = -10f;
        int x0, y0, x1, y1;   // the cropped part of the level that is shown
        string endText = "";

        class FloatingText
        {
            public Vector3 World;
            public string Text = "";
            public Color Color;
            public float Start;
        }
        readonly List<FloatingText> floating = new List<FloatingText>();

        GUIStyle titleStyle, labelStyle, valueStyle, bigStyle, popupStyle, tagStyle;
        float styleUnit = -1f;
        int hudRows = 1;   // OnGUI measures the HUD; the camera leaves room for this many rows

        // The base text size, in pixels: larger in a larger Game view.
        static float Unit => Mathf.Max(14f, Screen.height / 42f);

        // The bands' heights, in pixels.
        static float TopBand(float u, int rows) => u * (2f * BandEdgeUnits + RowUnits * rows);
        static float BottomBand(float u) => u * HelpUnits;

        // Runs after the first scene is loaded in Play mode. It starts the game
        // only when the window handed over a level.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            PlaySession s = PlaySession.Read();
            if (s == null) return;
            var go = new GameObject("Vanguard Game");
            go.AddComponent<LevelGame>().session = s;
            Debug.Log(s.Roguelite
                ? "Vanguard: playing the run of " + s.Levels.Length + " levels from the window."
                : "Vanguard: playing the level from the window.");
        }

        bool Roguelite => session != null && session.Roguelite && levels.Count > 1;

        void Start()
        {
            if (session == null || !session.Rebuild(out game, out levels, out seeds, out problem))
            {
                if (string.IsNullOrEmpty(problem)) problem = "There is no level to play.";
                Debug.LogWarning("Vanguard: " + problem);
                return;
            }
            shapes = new ShapeSprites();
            var levelSeeds = new List<ulong>();
            foreach (long s in seeds) levelSeeds.Add((ulong)s);
            play = new PlayRun(game, levels, levelSeeds, session.Roguelite);
            Current = this;
            Restart();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            shapes?.Destroy();
        }

        // ── The board ───────────────────────────────────────────────────────

        // The smallest box that holds every tile with content, plus one tile
        // around it, like the window's map.
        void CropBounds()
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

        // The centre of a tile in the world: one unit per tile, rows going down.
        Vector3 TileCentre(int cell)
        {
            return new Vector3(cell % level.Width - x0, -(cell / level.Width - y0), 0f);
        }

        void BuildBoard()
        {
            if (board != null)
            {
                // Destroy waits for the end of the frame. Hidden now, the old
                // level never shows next to the new one.
                board.gameObject.SetActive(false);
                Destroy(board.gameObject);
            }
            board = new GameObject("Board").transform;
            board.SetParent(transform, false);
            things = new SpriteRenderer[level.Width * level.Height];

            // The red shadow and the ink frame behind the tiles, like a poster on a wall.
            int cols = x1 - x0 + 1, rows = y1 - y0 + 1;
            var middle = new Vector3((cols - 1) / 2f, -(rows - 1) / 2f, 0f);
            var size = new Vector3(cols + 2f * FrameTiles, rows + 2f * FrameTiles, 1f);
            AddSprite("Shadow", Shape.Fill, Blood, middle + new Vector3(ShadowTiles, -ShadowTiles, 0f), 1f, -2).transform.localScale = size;
            AddSprite("Frame", Shape.Fill, InkDeep, middle, 1f, -1).transform.localScale = size;

            for (int y = y0; y <= y1; ++y)
                for (int x = x0; x <= x1; ++x)
                {
                    int i = level.Cell(x, y);
                    int g = level.Ground[i];
                    if (g >= 0)
                    {
                        // The same tiles as the window's map: lines on a wall,
                        // dots and a grid line on the floor (see TileStyle).
                        ObjectDef o = game.Objects[g];
                        SpriteRenderer tile = AddSprite("Tile", Shape.Fill, Color.white, TileCentre(i), 1f, 1);
                        tile.sprite = TileStyle.GroundSprite(ColorOf(o.Look.Color), o.Blocks);
                    }
                    int t = level.Thing[i];
                    if (t >= 0 && (game.Objects[t].Look.Shape != Shape.None || game.Objects[t].Look.HasIcon))
                        things[i] = AddIcon(game.Objects[t].Name, game.Objects[t].Look, TileCentre(i), ThingRadius, 2);
                }

            hero = new GameObject("Hero").transform;
            hero.SetParent(board, false);
            // The hero's plate, the same as in the window: a soot square with a
            // darker edge, turned a little clockwise.
            float plate = TileStyle.BadgeShare;
            SpriteRenderer edge = AddSprite("Plate edge", Shape.Fill, TileStyle.BadgeEdge, Vector3.zero, plate, 3, hero);
            edge.transform.localRotation = Quaternion.Euler(0f, 0f, -TileStyle.BadgeTurn);
            SpriteRenderer fill = AddSprite("Plate", Shape.Fill, TileStyle.BadgeFill, Vector3.zero,
                                            plate * (1f - 2f * TileStyle.BadgeEdgeShare), 4, hero);
            fill.transform.localRotation = Quaternion.Euler(0f, 0f, -TileStyle.BadgeTurn);
            Look look = new Look(0xA8F0A0, Shape.Circle);
            foreach (ObjectDef o in game.Objects)
                if (o.Category == Category.MainCharacter && o.Layer == Layer.None) { look = o.Look; break; }
            AddIcon("Look", look, Vector3.zero, HeroRadius, 5, hero);
        }

        // An object's icon, with half-size `radius` in tiles. A Look that names
        // a picture is drawn with it (see GameIcons); any other is its shape in
        // its colour.
        SpriteRenderer AddIcon(string name, Look look, Vector3 at, float radius, int order, Transform parent = null)
        {
            Sprite picture = GameIcons.SpriteOf(game.Id, look);
            if (picture != null)
            {
                SpriteRenderer r = AddSprite(name, Shape.Fill, Color.white, at, PictureShare, order, parent);
                r.sprite = picture;
                return r;
            }
            // A Fill icon is a square of side 2r; a shape's picture is wider than
            // its r (see ShapeSprites.Extent).
            float scale = look.Shape == Shape.Fill ? 2f * radius : 2f * ShapeSprites.Extent * radius;
            return AddSprite(name, look.Shape, ColorOf(look.Color), at, scale, order, parent);
        }

        SpriteRenderer AddSprite(string name, Shape shape, Color color, Vector3 at, float scale, int order,
                                 Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : board, false);
            go.transform.localPosition = at;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = shapes.Get(shape);
            r.color = color;
            r.sortingOrder = order;
            return r;
        }

        static Color ColorOf(uint rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        // ── Playing ─────────────────────────────────────────────────────────

        // The first level with the game's start stats. In Roguelite this
        // starts the whole run again.
        void Restart()
        {
            play.Restart();
            ShowLevel();
        }

        // Puts the play-through's current level on the board, with the stats
        // it starts with (carried from the level before in Roguelite).
        void ShowLevel()
        {
            levelIndex = play.LevelIndex;
            level = play.Level;
            state = play.State;
            nextLevelAt = -1f;
            CropBounds();
            BuildBoard();
            floating.Clear();
            endText = play.EndText;
            slideStart = -10f;   // no slide left over from the last level
            heroFrom = heroTo = state.Hero >= 0 ? TileCentre(state.Hero) : Vector3.zero;
            hero.localPosition = heroTo;
            hero.gameObject.SetActive(state.Hero >= 0);
        }

        bool HasNextLevel => play != null && play.HasNextLevel;

        void Update()
        {
            if (state == null) return;
            if (Input.GetKeyDown(KeyCode.R))
            {
                Restart();
                return;
            }
            // Roguelite: after a short pause, the next level starts with the stats carried over.
            if (nextLevelAt > 0f && Time.time >= nextLevelAt)
            {
                play.NextLevel();
                ShowLevel();
                return;
            }
            if (state.Result == PlayResult.Playing)
            {
                if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Move(Dir.Up);
                else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Move(Dir.Down);
                else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Move(Dir.Left);
                else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Move(Dir.Right);
            }

            // The hero slides to its new tile instead of jumping.
            float t = Mathf.Clamp01((Time.time - slideStart) / SlideSeconds);
            hero.localPosition = Vector3.Lerp(heroFrom, heroTo, t * (2f - t));
            floating.RemoveAll(f => Time.time - f.Start > PopupSeconds);
        }

        void Move(Dir d)
        {
            int before = state.Hero;
            List<PlayEvent> events = play.Move(d);
            if (state.Hero == before && events.Count == 0) return;   // a wall or the edge

            heroFrom = hero.localPosition;
            heroTo = TileCentre(state.Hero);
            slideStart = Time.time;

            foreach (PlayEvent e in events)
            {
                if (e.Stat >= 0 && e.Change != 0 && e.Cell >= 0)
                    floating.Add(new FloatingText
                    {
                        World = TileCentre(e.Cell),
                        Text = (e.Change > 0 ? "+" : "") + e.Change + " " + game.Stats[e.Stat].Label,
                        Color = e.Change < 0 ? Blood : Good,
                        Start = Time.time,
                    });
            }
            endText = play.EndText;
            if (play.LevelCleared) nextLevelAt = Time.time + NextLevelSeconds;
            for (int i = 0; i < things.Length; ++i)
                if (things[i] != null && i < state.Removed.Length) things[i].enabled = !state.Removed[i];
        }

        // The camera fits the board, with its frame and shadow, into the space
        // between the HUD band and the help band, as large as it fits. It is
        // set every frame, so resizing the Game view just works.
        void LateUpdate()
        {
            if (state == null) return;
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Vanguard Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            float u = Unit, pad = u * BoardPadUnits;
            float top = TopBand(u, hudRows), bottom = BottomBand(u);
            float areaWidth = Mathf.Max(1f, Screen.width - 2f * pad);
            float areaHeight = Mathf.Max(1f, Screen.height - top - bottom - 2f * pad);

            // The board's edges in the world (one unit per tile, rows going
            // down): the frame on every side, the shadow right and below.
            int cols = x1 - x0 + 1, rows = y1 - y0 + 1;
            float left = -0.5f - FrameTiles, right = cols - 0.5f + FrameTiles + ShadowTiles;
            float upper = 0.5f + FrameTiles, lower = -(rows - 0.5f) - FrameTiles - ShadowTiles;
            float unitsPerPixel = Mathf.Max((right - left) / areaWidth, (upper - lower) / areaHeight);

            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Canvas;
            cam.orthographicSize = Screen.height * unitsPerPixel / 2f;
            cam.transform.rotation = Quaternion.identity;
            // The board's middle goes to the middle of the free space, which is
            // not the middle of the screen when the bands differ in height.
            float spaceMidX = pad + areaWidth / 2f;              // pixels from the left
            float spaceMidY = bottom + pad + areaHeight / 2f;    // pixels from the bottom, as the camera counts
            float x = (left + right) / 2f - (spaceMidX - Screen.width / 2f) * unitsPerPixel;
            float y = (upper + lower) / 2f - (spaceMidY - Screen.height / 2f) * unitsPerPixel;
            cam.transform.position = new Vector3(x, y, -10f);
        }

        // ── Stats, messages and rising texts ────────────────────────────────

        void OnGUI()
        {
            float u = Unit;
            MakeStyles(u);

            if (state == null)
            {
                if (!string.IsNullOrEmpty(problem))
                    GUI.Label(new Rect(u, u, Screen.width - 2 * u, 4 * u), "Vanguard: " + problem, labelStyle);
                return;
            }

            // The HUD band. The names and the stats share one row when they
            // fit; otherwise the stats go on a second row.
            float pad = u;
            float namesWidth = Names(0f, 0f, u, false);
            float statsWidth = Stats(0f, 0f, u, false);
            hudRows = namesWidth + 2f * u + statsWidth <= Screen.width - 2f * pad ? 1 : 2;
            float hudHeight = TopBand(u, hudRows), edge = Mathf.Max(2f, u * 0.15f);
            Fill(new Rect(0f, 0f, Screen.width, hudHeight), Soot);
            Fill(new Rect(0f, hudHeight - edge, Screen.width, edge), Blood);   // a red line under it, like the window's open tab
            float firstRow = u * BandEdgeUnits;
            Names(pad, firstRow, u, true);
            if (hudRows == 1) Stats(Screen.width - pad - statsWidth, firstRow, u, true);
            else Stats(pad, firstRow + u * RowUnits, u, true);

            // The help band, under the board.
            float bottom = BottomBand(u);
            Fill(new Rect(0f, Screen.height - bottom, Screen.width, bottom), Soot);
            const string help = "Arrow keys or W, A, S, D to move.  R to restart.";
            float helpHeight = labelStyle.CalcSize(new GUIContent(help)).y;
            Centered(Screen.height - bottom + (bottom - helpHeight) / 2f, help, labelStyle, Muted);

            // The end of the level (or run): a dark band across the middle
            // of the screen with a red line above it and big stencil words.
            if (state.Result != PlayResult.Playing)
            {
                bool won = state.Result == PlayResult.Won;
                float top = Screen.height * 0.36f;
                string big, line, again = "Press R to restart.";
                if (!Roguelite)
                {
                    big = won ? "WON" : "DIED";
                    line = endText;
                }
                else if (!won)
                {
                    big = "RUN OVER";
                    line = endText + " Level " + (levelIndex + 1) + " of " + levels.Count + ".";
                }
                else if (HasNextLevel)
                {
                    big = "LEVEL " + (levelIndex + 1) + " CLEARED";
                    line = "Level " + (levelIndex + 2) + " of " + levels.Count + " is next.";
                    again = "";
                }
                else
                {
                    big = "RUN COMPLETE";
                    line = "All " + levels.Count + " levels cleared.";
                }
                float bandTop = top - u * 0.8f, bandHeight = u * 6.6f;
                Fill(new Rect(0f, bandTop, Screen.width, bandHeight), new Color(Canvas.r, Canvas.g, Canvas.b, 0.9f));
                Fill(new Rect(0f, bandTop, Screen.width, Mathf.Max(3f, u * 0.25f)), Blood);
                Centered(top, big, bigStyle, won ? Brass : Blood);
                Centered(top + u * 3.1f, line, labelStyle, Text);
                if (again.Length > 0) Centered(top + u * 4.4f, again, labelStyle, Muted);
            }

            // "-8 HP" rises from the tile and fades.
            Camera cam = Camera.main;
            if (cam == null) return;
            float tilePixels = Screen.height / (2f * cam.orthographicSize);
            popupStyle.fontSize = Mathf.RoundToInt(Mathf.Max(u, tilePixels * 0.42f));
            foreach (FloatingText f in floating)
            {
                float age = Mathf.Clamp01((Time.time - f.Start) / PopupSeconds);
                Vector3 sp = cam.WorldToScreenPoint(f.World + new Vector3(0f, 0.55f + 0.6f * age, 0f));
                Vector2 size = popupStyle.CalcSize(new GUIContent(f.Text));
                var rect = new Rect(sp.x - size.x / 2f, Screen.height - sp.y - size.y / 2f, size.x, size.y);
                Color c = f.Color;
                c.a = 1f - age * age;
                Shadowed(rect, f.Text, popupStyle, c);
            }
        }

        // The game's name, then the level's name. Draws only when `draw` is
        // true; returns the width either way, so the HUD can be measured first.
        float Names(float x, float rowTop, float u, bool draw)
        {
            float start = x;
            x = Item(x, rowTop, u, game.Name.ToUpperInvariant(), titleStyle, Text, draw) + u * 0.7f;
            x = Item(x, rowTop, u, LevelNames.For((ulong)seeds[levelIndex]), labelStyle, Muted, draw);
            return x - start;
        }

        // The stats with a bar (HP and its maximum) first, then the others,
        // the turn and, in Roguelite, which level of the run this is. Draws
        // only when `draw` is true; returns the width either way.
        float Stats(float x, float rowTop, float u, bool draw)
        {
            float start = x, gap = u * 1.2f;
            for (int pass = 0; pass < 2; ++pass)
                for (int i = 0; i < game.Stats.Count && i < state.Stats.Count; ++i)
                {
                    if (IsLimitOfAnother(i)) continue;   // shown as the end of another stat's bar
                    Stat stat = game.Stats[i];
                    int max = game.StatIndex(stat.MaxStat);
                    bool hasBar = max >= 0 && max < state.Stats.Count;
                    if (hasBar != (pass == 0)) continue;
                    x = Item(x, rowTop, u, stat.Label.ToUpperInvariant(), labelStyle, Muted, draw) + u * 0.4f;
                    if (hasBar)
                    {
                        float w = u * 7f, h = u * 0.55f;
                        if (draw)
                        {
                            float f = state.Stats[max] > 0 ? Mathf.Clamp01((float)state.Stats[i] / state.Stats[max]) : 0f;
                            Color col = f > 0.5f ? Good : (f > 0.25f ? Brass : Blood);
                            var bar = new Rect(x, rowTop + (u * RowUnits - h) / 2f, w, h);
                            Fill(bar, Frame);
                            if (f > 0f) Fill(new Rect(bar.x, bar.y, w * f, h), col);
                        }
                        x += w + u * 0.4f;
                        x = Item(x, rowTop, u, state.Stats[i] + " / " + state.Stats[max], valueStyle, Text, draw);
                    }
                    else
                    {
                        x = Item(x, rowTop, u, state.Stats[i].ToString(), valueStyle, Text, draw);
                    }
                    x += gap;
                }
            x = Item(x, rowTop, u, "TURN", labelStyle, Muted, draw) + u * 0.4f;
            x = Item(x, rowTop, u, state.Turn.ToString(), valueStyle, Text, draw);
            if (Roguelite)
                x = Tag(x + gap, rowTop, u, "Level " + (levelIndex + 1) + " of " + levels.Count, draw);
            return x - start;
        }

        // One text of the HUD, centred in the height of its row. Returns
        // where the next one starts.
        static float Item(float x, float rowTop, float u, string text, GUIStyle style, Color color, bool draw)
        {
            Vector2 size = style.CalcSize(new GUIContent(text));
            if (draw) Shadowed(new Rect(x, rowTop + (u * RowUnits - size.y) / 2f, size.x + 2f, size.y), text, style, color);
            return x + size.x;
        }

        bool IsLimitOfAnother(int stat)
        {
            foreach (Stat s in game.Stats)
                if (s.MaxStat == game.Stats[stat].Id) return true;
            return false;
        }

        // The window's fonts, from Resources/VanguardFonts. The weight is in
        // each font, so the styles ask for no bold. Without the files, Unity's
        // own font is used in bold.
        static Font stencil, stencilBold, plain, heavy;

        static void LoadFonts()
        {
            if (plain != null) return;
            stencil = Resources.Load<Font>("VanguardFonts/BigShouldersStencil-Black");
            stencilBold = Resources.Load<Font>("VanguardFonts/BigShouldersStencil-Bold");
            plain = Resources.Load<Font>("VanguardFonts/BigShoulders-Bold");
            heavy = Resources.Load<Font>("VanguardFonts/BigShoulders-ExtraBold");
        }

        static GUIStyle Style(Font font, float size, bool wrap = false)
        {
            return new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = Mathf.RoundToInt(size),
                fontStyle = font != null ? FontStyle.Normal : FontStyle.Bold,
                wordWrap = wrap,
            };
        }

        void MakeStyles(float u)
        {
            if (Mathf.Approximately(u, styleUnit) && titleStyle != null) return;
            styleUnit = u;
            LoadFonts();
            titleStyle = Style(stencil, u * 1.6f);
            labelStyle = Style(heavy, u * 1.05f);
            valueStyle = Style(stencil, u * 1.4f);
            bigStyle = Style(stencil, u * 3.2f);
            popupStyle = Style(stencilBold, u);
            tagStyle = Style(heavy, u * 0.95f);
        }

        // A brass tag with dark words, like the one on the window's poster,
        // centred in the height of its row. Returns where the next text starts.
        float Tag(float x, float rowTop, float u, string text, bool draw)
        {
            Vector2 size = tagStyle.CalcSize(new GUIContent(text));
            float pad = u * 0.35f;
            if (draw)
            {
                float y = rowTop + (u * RowUnits - size.y) / 2f;
                Fill(new Rect(x, y, size.x + 2f * pad, size.y), Brass);
                Color old = tagStyle.normal.textColor;
                tagStyle.normal.textColor = Canvas;
                GUI.Label(new Rect(x + pad, y, size.x + 2f, size.y), text, tagStyle);
                tagStyle.normal.textColor = old;
            }
            return x + size.x + 2f * pad;
        }

        static void Centered(float y, string text, GUIStyle style, Color color)
        {
            Vector2 size = style.CalcSize(new GUIContent(text));
            Shadowed(new Rect((Screen.width - size.x) / 2f, y, size.x + 2f, size.y), text, style, color);
        }

        // A text with a dark shadow, so it reads on any tile.
        static void Shadowed(Rect rect, string text, GUIStyle style, Color color)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, color.a * 0.8f);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
            style.normal.textColor = old;
        }

        static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
