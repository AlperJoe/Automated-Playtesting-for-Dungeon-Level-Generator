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
// Keys: the arrow keys or W, A, S, D move; R restarts the level (or the run).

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
        static readonly Color Grid = new Color32(42, 48, 66, 255);
        static readonly Color Frame = new Color32(0x2A, 0x24, 0x2B, 255);     // an empty bar
        static readonly Color Text = new Color32(0xED, 0xE3, 0xCF, 255);      // bone
        static readonly Color Muted = new Color32(0xB5, 0xAA, 0x9C, 255);
        static readonly Color Good = new Color32(0x7C, 0xC5, 0x76, 255);
        static readonly Color Brass = new Color32(0xD9, 0xA4, 0x41, 255);
        static readonly Color Blood = new Color32(0xC8, 0x35, 0x2B, 255);
        static readonly Color HeroRing = new Color32(0xED, 0xE3, 0xCF, 255);

        // The board's frame and its red shadow, in tiles.
        const float FrameTiles = 0.14f, ShadowTiles = 0.24f;

        // Sizes in tiles, as in the window's map.
        const float ThingRadius = 0.32f, HeroRingRadius = 0.46f, HeroRadius = 0.3f;
        const float PictureShare = 0.9f;         // a thing's picture covers this part of its tile
        const float WalkableTileScale = 0.95f;   // the gap shows the grid colour, like the window's grid lines
        const float SlideSeconds = 0.09f, PopupSeconds = 1.1f;
        const float NextLevelSeconds = 0.9f;   // Roguelite: the pause between a cleared level and the next

        PlaySession session;
        GameDefinition game;
        List<Level> levels = new List<Level>();
        List<long> seeds = new List<long>();
        int levelIndex;
        Level level;
        PlayState state;
        string problem = "";
        float nextLevelAt = -1f;               // Roguelite: when the next level starts, or -1
        List<int> carried;                     // Roguelite: the stats the next level starts with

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
            Restart();
        }

        void OnDestroy()
        {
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
            if (board != null) Destroy(board.gameObject);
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
                        ObjectDef o = game.Objects[g];
                        if (o.Blocks)
                        {
                            AddSprite("Tile", Shape.Fill, ColorOf(o.Look.Color), TileCentre(i), 1f, 1);
                        }
                        else
                        {
                            AddSprite("Grid", Shape.Fill, Grid, TileCentre(i), 1f, 0);
                            AddSprite("Tile", Shape.Fill, ColorOf(o.Look.Color), TileCentre(i), WalkableTileScale, 1);
                        }
                    }
                    int t = level.Thing[i];
                    if (t >= 0 && (game.Objects[t].Look.Shape != Shape.None || game.Objects[t].Look.HasIcon))
                        things[i] = AddIcon(game.Objects[t].Name, game.Objects[t].Look, TileCentre(i), ThingRadius, 2);
                }

            hero = new GameObject("Hero").transform;
            hero.SetParent(board, false);
            AddSprite("Ring", Shape.Circle, HeroRing, Vector3.zero, 2f * ShapeSprites.Extent * HeroRingRadius, 3, hero);
            Look look = new Look(0xA8F0A0, Shape.Circle);
            foreach (ObjectDef o in game.Objects)
                if (o.Category == Category.MainCharacter && o.Layer == Layer.None) { look = o.Look; break; }
            AddIcon("Look", look, Vector3.zero, HeroRadius, 4, hero);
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
            LoadLevel(0, null);
        }

        // Puts a level on the board. `stats` are the stats carried from the
        // level before (Roguelite), or null for the game's start values.
        void LoadLevel(int index, List<int> stats)
        {
            levelIndex = index;
            level = levels[index];
            nextLevelAt = -1f;
            CropBounds();
            BuildBoard();
            state = Rules.Start(game, level, (ulong)seeds[index]);
            if (stats != null)
                for (int i = 0; i < state.Stats.Count && i < stats.Count; ++i) state.Stats[i] = stats[i];
            floating.Clear();
            endText = state.Result == PlayResult.Playing ? "" : "The level has no start tile.";
            heroFrom = heroTo = state.Hero >= 0 ? TileCentre(state.Hero) : Vector3.zero;
            hero.localPosition = heroTo;
            hero.gameObject.SetActive(state.Hero >= 0);
        }

        bool HasNextLevel => Roguelite && levelIndex + 1 < levels.Count;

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
                LoadLevel(levelIndex + 1, carried);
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
            List<PlayEvent> events = Rules.Step(game, level, state, d);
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
                if (state.Result != PlayResult.Playing) endText = WithoutResult(e.Text);
            }
            if (state.Result == PlayResult.Won && HasNextLevel)
            {
                carried = new List<int>(state.Stats);
                nextLevelAt = Time.time + NextLevelSeconds;
            }
            for (int i = 0; i < things.Length; ++i)
                if (things[i] != null && i < state.Removed.Length) things[i].enabled = !state.Removed[i];
        }

        // The camera shows the whole cropped level, with room above it for the
        // stats. It is set every frame, so resizing the Game view just works.
        void LateUpdate()
        {
            if (state == null) return;
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Vanguard Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            int cols = x1 - x0 + 1, rows = y1 - y0 + 1;
            const float margin = 1f, roomForStats = 1.8f;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Canvas;
            cam.orthographicSize = Mathf.Max((rows + margin + roomForStats) / 2f, (cols + margin) / (2f * cam.aspect));
            cam.transform.rotation = Quaternion.identity;
            cam.transform.position = new Vector3((cols - 1) / 2f, -(rows - 1) / 2f + roomForStats / 2f, -10f);
        }

        // ── Stats, messages and rising texts ────────────────────────────────

        void OnGUI()
        {
            float u = Mathf.Max(14f, Screen.height / 42f);   // the base text size, in pixels
            MakeStyles(u);

            if (state == null)
            {
                if (!string.IsNullOrEmpty(problem))
                    GUI.Label(new Rect(u, u, Screen.width - 2 * u, 4 * u), "Vanguard: " + problem, labelStyle);
                return;
            }

            // The game's name, the level's name (and which level of the run),
            // then one line of stats.
            float x = u, y = u * 0.6f;
            float afterName = Label(x, y, game.Name.ToUpperInvariant(), titleStyle, Text, u * 0.7f);
            afterName = Label(afterName, y + u * 0.35f, LevelNames.For((ulong)seeds[levelIndex]), labelStyle, Muted, u * 0.7f);
            if (Roguelite)
                Tag(afterName, y + u * 0.3f, "Level " + (levelIndex + 1) + " of " + levels.Count, u);
            y += u * 2f;
            for (int i = 0; i < game.Stats.Count && i < state.Stats.Count; ++i)
            {
                if (IsLimitOfAnother(i)) continue;   // shown as the end of another stat's bar
                Stat stat = game.Stats[i];
                x = Label(x, y, stat.Label.ToUpperInvariant(), labelStyle, Muted, u * 0.4f);
                int max = game.StatIndex(stat.MaxStat);
                if (max >= 0 && max < state.Stats.Count)
                {
                    float w = u * 8f, h = u * 0.55f;
                    float f = state.Stats[max] > 0 ? Mathf.Clamp01((float)state.Stats[i] / state.Stats[max]) : 0f;
                    Color col = f > 0.5f ? Good : (f > 0.25f ? Brass : Blood);
                    var bar = new Rect(x, y + (u * 1.2f - h) / 2f, w, h);
                    Fill(bar, Frame);
                    if (f > 0f) Fill(new Rect(bar.x, bar.y, w * f, h), col);
                    x += w + u * 0.4f;
                    x = Label(x, y - u * 0.15f, state.Stats[i] + " / " + state.Stats[max], valueStyle, Text, u * 1.2f);
                }
                else
                {
                    x = Label(x, y - u * 0.15f, state.Stats[i].ToString(), valueStyle, Text, u * 1.2f);
                }
            }
            Label(x, y, "Turn " + state.Turn, labelStyle, Muted, 0f);

            // The end of the level (or run): a dark band across the middle
            // of the screen with a red line above it and big stencil words.
            if (state.Result != PlayResult.Playing)
            {
                bool won = state.Result == PlayResult.Won;
                float top = Screen.height * 0.36f;
                string big, line, again = "Press R to restart.";
                if (!Roguelite)
                {
                    big = won ? "WON" : "LOST";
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
            else
            {
                Centered(Screen.height - u * 1.8f, "Arrow keys or W, A, S, D to move.  R to restart.", labelStyle, Muted);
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

        // "Won: reach the exit." becomes "Reach the exit.", since the big
        // Won or Lost line already says the first part.
        static string WithoutResult(string text)
        {
            foreach (string prefix in new[] { "Won: ", "Lost: " })
                if (text.StartsWith(prefix))
                {
                    string rest = text.Substring(prefix.Length);
                    return rest.Length > 0 ? char.ToUpperInvariant(rest[0]) + rest.Substring(1) : rest;
                }
            return text;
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

        // A brass tag with dark words, like the one on the window's poster.
        float Tag(float x, float y, string text, float u)
        {
            Vector2 size = tagStyle.CalcSize(new GUIContent(text));
            float pad = u * 0.35f;
            Fill(new Rect(x, y, size.x + 2f * pad, size.y), Brass);
            Color old = tagStyle.normal.textColor;
            tagStyle.normal.textColor = Canvas;
            GUI.Label(new Rect(x + pad, y, size.x + 2f, size.y), text, tagStyle);
            tagStyle.normal.textColor = old;
            return x + size.x + 2f * pad;
        }

        // Draws a text and returns where the next one starts.
        static float Label(float x, float y, string text, GUIStyle style, Color color, float gapAfter)
        {
            Vector2 size = style.CalcSize(new GUIContent(text));
            Shadowed(new Rect(x, y, size.x + 2f, size.y), text, style, color);
            return x + size.x + gapAfter;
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
