// Part 5 in Unity, the start screen: the first thing Vanguard shows.
//
// At the top, the name VANGUARD with its brass ribbon ("Every dungeon needs
// someone to go first.") and three numbered stamps that say how the tool is
// used. Under "CHOOSE A GAME", each game is a poster card: a red header with
// the game's name, a close-up of a level made by that game's own generator
// (the part with the hero's start and the most kinds of things, like a
// photo of the game), the
// game's one line about itself, and ENTER. A dashed last card, BRING A NEW
// GAME, opens the README section on adding a game. A red band runs across
// the back, like paint on a wall. Everything here comes from the game
// definitions, so a new game appears without any change to this file.
//
// ALMANAC, beside "CHOOSE A GAME" (and on the expedition page), opens the
// almanac in the browser: every decision behind the tool, with its reason
// (docs/almanac/index.html in the repository).

using System.Collections.Generic;
using System.IO;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class StartScreen
    {
        public const string AddGameUrl =
            "https://github.com/AlperJoe/Automated-Playtesting-for-Dungeon-Level-Generator#adding-a-game";

        const ulong PreviewSeed = 42;   // the same picture every time the window opens
        const int CropWidth = 6, CropHeight = 4;   // the close-up on the card, in tiles

        // Previews are made once per script reload: making a level takes a
        // moment, and the programmer's defaults do not change while Unity runs.
        static readonly Dictionary<string, Level> previews = new Dictionary<string, Level>();
        static readonly Dictionary<string, string> previewProblems = new Dictionary<string, string>();

        public static void Build(PlaytesterWindow window, VisualElement screen)
        {
            ToolState state = window.State;
            screen.Clear();
            screen.Add(Theme.Halftone("halftone-bone", 8));
            var band = new VisualElement { pickingMode = PickingMode.Ignore };
            band.AddToClassList("vg-start__band");
            screen.Add(band);

            var header = Widgets.Row("vg-start__header");
            var titles = new VisualElement();
            titles.AddToClassList("vg-start__titles");
            titles.Add(Theme.Text("VANGUARD", "vg-stencil", "vg-start__title"));
            titles.Add(Theme.Text("Every dungeon needs someone to go first.", "vg-heavy", "vg-ribbon"));
            header.Add(titles);
            header.Add(Widgets.Spacer());

            // How the tool is used, in three steps. They are a real order, so
            // they are numbered.
            var steps = Widgets.Row("vg-steps");
            string[] stepTexts = { "SET THE VALUES", "GENERATE A LEVEL", "PLAY IT" };
            for (int i = 0; i < stepTexts.Length; ++i)
            {
                var step = Widgets.Row("vg-step");
                step.AddToClassList("vg-step--" + i);
                var number = new VisualElement();
                number.AddToClassList("vg-step__ring");
                number.Add(Theme.Text((i + 1).ToString(), "vg-stencil", "vg-step__number"));
                step.Add(number);
                step.Add(Theme.Text(stepTexts[i], "vg-heavy", "vg-step__text"));
                steps.Add(step);
            }
            header.Add(steps);
            screen.Add(header);

            VisualElement heading = Pages.Heading("CHOOSE A GAME", "vg-start__heading");
            heading.Add(Widgets.Spacer());
            heading.Add(AlmanacButton());
            screen.Add(heading);

            var cards = Widgets.Row("vg-cards");
            for (int i = 0; i < state.Games.Count; ++i)
                cards.Add(GameCard(window, i));
            cards.Add(NewGameCard());
            screen.Add(cards);
        }

        // The almanac, a page in the repository, opened in the browser.
        public static void OpenAlmanac()
        {
            string path = Path.Combine(ToolState.RepoRoot, "docs", "almanac", "index.html");
            if (!File.Exists(path))
            {
                Debug.LogWarning("Vanguard: cannot find the almanac at " + path);
                return;
            }
            Application.OpenURL(new System.Uri(path).AbsoluteUri);
        }

        // A small brass-edged button that opens the almanac.
        public static VisualElement AlmanacButton()
        {
            var button = new VisualElement
            {
                tooltip = "Opens the almanac in the browser: every decision behind Vanguard, with its reason.",
            };
            button.AddToClassList("vg-almanac");
            button.Add(Theme.Text("ALMANAC", "vg-stencil", "vg-almanac__text"));
            button.RegisterCallback<ClickEvent>(e => OpenAlmanac());
            Widgets.Pressable(button);
            return button;
        }

        static VisualElement GameCard(PlaytesterWindow window, int index)
        {
            GameDefinition game = window.State.Defaults[index];

            var wrap = new VisualElement { tooltip = "Open " + game.Name + "." };
            wrap.AddToClassList("vg-game-wrap");
            var shadow = new VisualElement { pickingMode = PickingMode.Ignore };
            shadow.AddToClassList("vg-shadow");
            wrap.Add(shadow);
            wrap.RegisterCallback<ClickEvent>(e => window.OpenGame(index));

            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.AddToClassList("vg-game");
            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.AddToClassList("vg-game__head");
            head.Add(Theme.Halftone("halftone-ink", 7));
            head.Add(Theme.Text(game.Name.ToUpperInvariant(), "vg-stencil", "vg-game__name"));
            card.Add(head);

            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.AddToClassList("vg-game__body");
            var preview = new VisualElement { pickingMode = PickingMode.Ignore };
            preview.AddToClassList("vg-game__preview");
            Level level = Preview(game, out string problem);
            if (level != null)
            {
                // A game board ready to play: the hero stands on its plate at
                // the start, as when the game begins.
                var marks = new MapMarks();
                int start = game.HeroStartObject();
                for (int i = 0; start >= 0 && i < level.Thing.Length; ++i)
                    if (level.Thing[i] == start)
                    {
                        marks.Hero = i;
                        break;
                    }
                // A close-up, like a photo of the game: the part of the level
                // with the most kinds of things, the hero's start first.
                var map = new MapView { pickingMode = PickingMode.Ignore };
                // The preview centres its child, so the map needs its own size
                // (a centred element without one is 0 wide and draws nothing).
                map.style.width = Length.Percent(100);
                map.style.height = Length.Percent(100);
                BestCrop(game, level, CropWidth, CropHeight, out map.CropX, out map.CropY);
                map.CropWidth = CropWidth;
                map.CropHeight = CropHeight;
                map.Show(game, level, marks, null);
                preview.Add(map);
            }
            else
            {
                preview.Add(Theme.Text(problem, null, "vg-game__placeholder"));
            }
            body.Add(preview);
            body.Add(Theme.Text(string.IsNullOrEmpty(game.Tagline) ? game.Description : game.Tagline, null, "vg-game__line"));
            body.Add(Theme.Text("ENTER", "vg-stencil", "vg-game__enter"));
            card.Add(body);
            wrap.Add(card);
            Widgets.Pressable(wrap, card, wrap);
            return wrap;
        }

        static VisualElement NewGameCard()
        {
            var card = new VisualElement { tooltip = "How to add a game, in your browser." };
            card.AddToClassList("vg-new-game");
            card.RegisterCallback<ClickEvent>(e => Application.OpenURL(AddGameUrl));
            card.generateVisualContent += DrawDashes;   // USS borders are solid only
            card.Add(Theme.Text("+", "vg-stencil", "vg-new-game__plus"));
            card.Add(Theme.Text("BRING A", "vg-stencil-bold", "vg-new-game__text"));
            card.Add(Theme.Text("NEW GAME", "vg-stencil-bold", "vg-new-game__text"));
            Widgets.Pressable(card);
            return card;
        }

        // A dashed frame around the card: an empty place on the wall.
        static void DrawDashes(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            Painter2D p = ctx.painter2D;
            p.strokeColor = Theme.Line;
            p.lineWidth = 3f;
            const float dash = 12f, gap = 8f;
            var corners = new[]
            {
                new Vector2(r.xMin + 1.5f, r.yMin + 1.5f), new Vector2(r.xMax - 1.5f, r.yMin + 1.5f),
                new Vector2(r.xMax - 1.5f, r.yMax - 1.5f), new Vector2(r.xMin + 1.5f, r.yMax - 1.5f),
            };
            for (int side = 0; side < 4; ++side)
            {
                Vector2 a = corners[side], b = corners[(side + 1) % 4];
                float length = Vector2.Distance(a, b);
                Vector2 step = (b - a) / length;
                for (float t = 0; t < length; t += dash + gap)
                {
                    p.BeginPath();
                    p.MoveTo(a + step * t);
                    p.LineTo(a + step * Mathf.Min(length, t + dash));
                    p.Stroke();
                }
            }
        }

        // The CropWidth by CropHeight part of the level that shows the game
        // best: the hero's start counts most, then each kind of thing, then
        // each thing.
        static void BestCrop(GameDefinition game, Level level, int w, int h, out int bestX, out int bestY)
        {
            bestX = 0;
            bestY = 0;
            int start = game.HeroStartObject(), best = -1;
            var kinds = new HashSet<int>();
            for (int y = 0; y + h <= level.Height; ++y)
                for (int x = 0; x + w <= level.Width; ++x)
                {
                    kinds.Clear();
                    int things = 0;
                    bool hasStart = false;
                    for (int dy = 0; dy < h; ++dy)
                        for (int dx = 0; dx < w; ++dx)
                        {
                            int t = level.Thing[level.Cell(x + dx, y + dy)];
                            if (t < 0) continue;
                            ++things;
                            kinds.Add(t);
                            if (t == start) hasStart = true;
                        }
                    int score = (hasStart ? 6 : 0) + 3 * kinds.Count + things;
                    if (score > best)
                    {
                        best = score;
                        bestX = x;
                        bestY = y;
                    }
                }
        }

        // A level for the card: made by the game's generator with the
        // programmer's values, or the first original level when there is no
        // generator. Null when neither works; `problem` then says why, calmly.
        static Level Preview(GameDefinition game, out string problem)
        {
            if (previews.TryGetValue(game.Id, out Level cached))
            {
                problem = previewProblems.TryGetValue(game.Id, out string p) ? p : "";
                return cached;
            }
            Level level = MakePreview(game, out problem);
            previews[game.Id] = level;
            previewProblems[game.Id] = problem;
            return level;
        }

        static Level MakePreview(GameDefinition game, out string problem)
        {
            problem = "";
            if (!string.IsNullOrEmpty(game.Generator.Script))
            {
                if (GeneratorSource.BridgeAvailable(out string unused))
                {
                    string script = Path.Combine(ToolState.RepoRoot, "scripts", game.Generator.Script);
                    using (var source = new GeneratorSource())
                    {
                        if (source.Load(script) && source.Ready)
                        {
                            GenerationReport report = GenerationLoop.GenerateUntilPass(game, source, PreviewSeed);
                            if (!report.Level.Empty) return report.Level;
                        }
                    }
                    problem = "No preview: the generator script did not load.";
                }
                else
                {
                    problem = "The preview needs the ls_bridge library. Run build.cmd with Unity closed.";
                }
            }
            if (game.LevelFiles.Count > 0)
            {
                LevelLoad load = LevelFile.Load(game, Path.Combine(ToolState.RepoRoot, "levels", game.LevelDir, game.LevelFiles[0]));
                if (load.Ok)
                {
                    problem = "";
                    return load.Level;
                }
            }
            if (problem.Length == 0) problem = "No preview for this game yet.";
            return null;
        }
    }
}
