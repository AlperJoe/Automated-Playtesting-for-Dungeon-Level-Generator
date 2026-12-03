// Part 5 in Unity, the right side of Vanguard: two pages.
//
// Page 1, CHOOSE YOUR EXPEDITION: two posters, and under them the RULES FOR
// EVERY NEW LEVEL (RulesPanel). ONE LEVEL (red) makes one level; ROGUELITE
// (bone) makes a run of levels played one after another, with the HP carried
// from floor to floor. A click on a poster makes the
// level: the poster rises (the window waits for it), and page 2 opens with
// the same poster as its banner, landing from below.
//
// Page 2, the level: its name, and under it its number ("THE DROWNED VAULT
// #42"; the same number always gives the same level) with a small patch for
// the expedition; on the right two square buttons, PLAY IN UNITY (Unity's
// Game view) and BACK (to page 1), and a big red PLAY that plays the level
// inside the window (GameScreen). The
// map gets all the space under them. In Roguelite a row of floors picks
// which level of the run the map shows. A row of AGENTS shows how each
// persona's agent does on the level on the map; a click on one plays its
// game inside the window. The G key makes another level.
//
// The posters' pictures and the halftone dots are drawn for this project
// (Editor/Art). The words are the tool's; numbers come from the game.
//
// A page that replaces the other comes in softly (Widgets.EnterSoftly), and
// the posters, PLAY and the floor tiles press down when clicked
// (Widgets.Pressable).

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class Pages
    {
        // Builds the page the state is on. Returns the map on the level
        // page, else null. `bannerEnters` lets the banner land (after a poster rose).
        public static MapView Build(PlaytesterWindow window, VisualElement right, bool bannerEnters)
        {
            window.PageBinder.Clear();
            right.Clear();
            if (window.State.Page == ToolPage.Expedition)
            {
                Expedition(window, right);
                return null;
            }
            return LevelPage(window, right, bannerEnters);
        }

        // A heading with a short red slash before it.
        public static VisualElement Heading(string text, string className)
        {
            var row = Widgets.Row(className);
            var slash = new VisualElement { pickingMode = PickingMode.Ignore };
            slash.AddToClassList("vg-slash");
            row.Add(slash);
            row.Add(Theme.Text(text, "vg-stencil", "vg-heading__text"));
            return row;
        }

        // A dark block under an element, a little lower, like a poster
        // shadow. USS has no box shadow, so it is a layer of its own.
        static VisualElement Shadow(string className = "vg-shadow")
        {
            var s = new VisualElement { pickingMode = PickingMode.Ignore };
            s.AddToClassList(className);
            return s;
        }

        // ── Page 1: the expedition ──────────────────────────────────────────

        static void Expedition(PlaytesterWindow window, VisualElement right)
        {
            ToolState state = window.State;
            var page = new VisualElement();
            page.AddToClassList("vg-page");
            page.AddToClassList("vg-page--expedition");
            // The heading, and on the right the game's name with the way back
            // to all games.
            var headRow = Widgets.Row("vg-expedition__head");
            headRow.Add(Heading("CHOOSE YOUR EXPEDITION", "vg-heading"));
            headRow.Add(Widgets.Spacer());
            headRow.Add(Theme.Text(state.Game.Name.ToUpperInvariant(), "vg-stencil", "vg-expedition__game"));
            headRow.Add(IconButton(new Glyph(Glyph.Kind.Close, 20f), null, window.ShowStart,
                                   "Close " + state.Game.Name + " and go back to all games (Esc).", "vg-icon-button--close"));
            page.Add(headRow);

            string problems = state.Problems(out string unused);
            if (problems.Length > 0) page.Add(Theme.Text(problems, null, "vg-problem"));

            var posters = Widgets.Row("vg-posters");
            // With the rules unfolded the posters are shorter, so both fit.
            if (state.RulesOpen) posters.AddToClassList("vg-posters--compact");
            posters.Add(Poster(window, ToolMode.Solo));
            posters.Add(Poster(window, ToolMode.Roguelite));
            page.Add(posters);
            // The rules for the levels the posters make.
            page.Add(RulesPanel.Build(window));
            right.Add(page);
            if (window.PageEnters) Widgets.EnterSoftly(page);
        }

        static VisualElement Poster(PlaytesterWindow window, ToolMode mode)
        {
            bool solo = mode == ToolMode.Solo;
            var wrap = new VisualElement
            {
                tooltip = solo ? "Makes one new level." : "Makes a new run of " + Runs.Length + " levels.",
            };
            wrap.AddToClassList("vg-poster-wrap");
            wrap.AddToClassList(solo ? "vg-poster-wrap--solo" : "vg-poster-wrap--run");
            wrap.Add(Shadow());

            var poster = new VisualElement { pickingMode = PickingMode.Ignore };
            poster.AddToClassList("vg-poster");
            poster.AddToClassList(solo ? "vg-poster--solo" : "vg-poster--run");
            poster.Add(Theme.Halftone(solo ? "halftone-ink" : "halftone-red", 7));

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("vg-poster__top");
            top.Add(Theme.Text(solo ? "SOLO" : Runs.Length + " LEVELS IN A ROW", "vg-heavy", "vg-poster__tag"));
            top.Add(Theme.Text(solo ? "ONE" : "ROGUE", "vg-stencil", "vg-poster__title"));
            top.Add(Theme.Text(solo ? "LEVEL" : "LITE", "vg-stencil", "vg-poster__title"));
            top.Add(Theme.Text(solo ? "Enter alone.\nOne dungeon, one exit." : Runs.Length + " floors deep.\nYour wounds come with you.",
                               "vg-heavy", "vg-poster__line"));
            poster.Add(top);

            var picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.AddToClassList("vg-poster__picture");
            picture.AddToClassList(solo ? "vg-poster__picture--arch" : "vg-poster__picture--floors");
            picture.style.backgroundImage = new StyleBackground(Theme.Art(solo ? "poster-arch" : "poster-floors"));
            poster.Add(picture);

            poster.Add(Theme.Text(solo ? "GENERATE" : "GENERATE RUN", "vg-stencil", "vg-poster__go"));
            wrap.Add(poster);
            wrap.RegisterCallback<ClickEvent>(e => window.ChooseExpedition(mode, wrap));
            Widgets.Pressable(wrap, poster, wrap);
            return wrap;
        }

        // ── Page 2: the level ───────────────────────────────────────────────

        static MapView LevelPage(PlaytesterWindow window, VisualElement right, bool bannerEnters)
        {
            ToolState state = window.State;
            Binder binder = window.PageBinder;
            var page = new VisualElement();
            page.AddToClassList("vg-page");
            page.AddToClassList("vg-page--level");

            // The top row: the level's name, and under it its number with a
            // small patch for the expedition; on the right two square buttons
            // (PLAY IN UNITY and BACK) and a big PLAY. The map gets all the
            // space under them.
            var top = Widgets.Row("vg-level__top");
            var naming = new VisualElement();
            naming.AddToClassList("vg-level__naming");
            var name = Theme.Text(LevelName(state), "vg-stencil", "vg-level__name");
            name.style.fontSize = NameSize(name.text);
            binder.Add(() =>
            {
                name.text = LevelName(state);
                name.style.fontSize = NameSize(name.text);
            });
            naming.Add(name);
            var numberRow = Widgets.Row("vg-level__number-row");
            numberRow.Add(Theme.Text("#", "vg-heavy", "vg-level__hash"));
            var number = new LongField { value = state.Seed, isDelayed = true };
            number.AddToClassList("vg-level__number");
            number.AddToClassList("vg-heavy");
            number.tooltip = state.Roguelite
                ? "The same number always makes the same run. Type one to get its run back. G makes a new one."
                : "The same number always makes the same level. Type one to get its level back. G makes a new one.";
            number.RegisterValueChangedCallback(e => window.SeedChanged(e.newValue));
            binder.Add(() => number.SetValueWithoutNotify(state.Seed));
            numberRow.Add(number);
            var badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("vg-banner");
            badge.AddToClassList(state.Roguelite ? "vg-banner--run" : "vg-banner--solo");
            badge.Add(Theme.Text(state.Roguelite ? "ROGUELITE" : "ONE LEVEL", "vg-stencil", "vg-banner__text"));
            if (bannerEnters)
            {
                // It starts a little low and see-through, and the class going
                // away lets the transition in Vanguard.uss bring it up.
                badge.AddToClassList("vg-banner--entering");
                badge.schedule.Execute(() => badge.RemoveFromClassList("vg-banner--entering")).StartingIn(16);
            }
            numberRow.Add(badge);
            naming.Add(numberRow);
            top.Add(naming);

            var actions = Widgets.Row("vg-level__actions");
            bool hasLevel = !state.Report.Level.Empty;
            Texture logo = UnityIcon();
            VisualElement unityIcon;
            if (logo != null)
            {
                unityIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                unityIcon.AddToClassList("vg-icon-button__picture");
                unityIcon.style.backgroundImage = new StyleBackground(logo as Texture2D);
            }
            else
            {
                unityIcon = new Glyph(Glyph.Kind.Play, 22f);
            }
            var unity = IconButton(unityIcon, "PLAY IN UNITY", window.Play, "Plays it in Unity's Game view.", "vg-icon-button--square");
            unity.SetEnabled(hasLevel && (state.Roguelite || state.Report.Passed));
            actions.Add(unity);
            actions.Add(IconButton(new Glyph(Glyph.Kind.Back, 22f), "BACK", window.BackToGenerate,
                                   "Back to the expeditions and the rules for new levels (Esc).", "vg-icon-button--square"));

            var playWrap = new VisualElement();
            playWrap.AddToClassList("vg-play-wrap");
            // Soft fog drifts out from behind PLAY, and a thin red frame grows
            // out of it and fades, every few seconds, so the next step is easy
            // to see.
            bool found = hasLevel && (state.Roguelite || state.Report.Passed);
            if (found) playWrap.Add(Fog());
            playWrap.Add(Shadow());
            if (found) playWrap.Add(Halo());
            var play = new VisualElement
            {
                tooltip = state.Roguelite ? "Plays the run here, from level 1." : "Plays the level here.",
            };
            play.AddToClassList("vg-play");
            play.Add(Theme.Halftone("halftone-ink", 7));
            play.Add(Theme.Text("PLAY", "vg-stencil", "vg-play__text"));
            play.RegisterCallback<ClickEvent>(e => window.PlayHere());
            play.SetEnabled(found);
            Widgets.Pressable(play, play, playWrap);
            playWrap.Add(play);
            actions.Add(playWrap);
            top.Add(actions);
            page.Add(top);

            string warnings;
            string problems = state.Problems(out warnings);
            if (!string.IsNullOrEmpty(warnings)) page.Add(Theme.Text(warnings.TrimEnd('\n'), null, "vg-warning"));

            // Roguelite: the floors of the run in one row.
            if (state.Roguelite && state.Run != null) page.Add(Floors(window));

            // The agents: how each persona does on the level on the map.
            if (!state.Report.Level.Empty && (state.Roguelite || state.Report.Passed) && state.Game.Personas.Count > 0)
                page.Add(AgentsRow(window, binder));

            // The map, with all the space that is left. When no level kept the
            // rules there is no map: a pop-up says so and offers two ways on.
            bool noneFound = hasLevel && !state.Roguelite && !state.Report.Passed;
            var holder = new VisualElement();
            holder.AddToClassList("vg-map-holder");
            MapView map = null;
            if (state.Report.Level.Empty)
            {
                holder.Add(Theme.Text(problems.Length > 0 ? problems : "No level yet.", null, "vg-problem"));
            }
            else if (!noneFound)
            {
                map = new MapView();
                holder.Add(map);
            }
            page.Add(holder);
            right.Add(page);
            if (noneFound) right.Add(NoLevelFound(window));
            // After a poster rose, the landing badge is the entrance; a fade
            // on top would make the change take longer than 0.3 s.
            if (window.PageEnters && !bannerEnters) Widgets.EnterSoftly(page);
            return map;
        }

        // The level's name in a size that fits: long names get smaller letters.
        static StyleLength NameSize(string text)
        {
            int n = text.Length;
            return n <= 16 ? 40 : n <= 20 ? 34 : n <= 24 ? 30 : 26;
        }

        // The frame around PLAY: it starts on PLAY's edge and grows and fades.
        // Two classes take turns: one puts it back without a transition, the
        // other lets it grow and fade (Vanguard.uss).
        static VisualElement Halo()
        {
            var halo = new VisualElement { pickingMode = PickingMode.Ignore };
            halo.AddToClassList("vg-play__halo");
            halo.schedule.Execute(() =>
            {
                halo.RemoveFromClassList("vg-play__halo--out");
                halo.AddToClassList("vg-play__halo--start");
                halo.schedule.Execute(() =>
                {
                    halo.RemoveFromClassList("vg-play__halo--start");
                    halo.AddToClassList("vg-play__halo--out");
                }).StartingIn(40);
            }).Every(2200);
            return halo;
        }

        // Fog behind PLAY: a few soft puffs that rise from its edges, drift
        // aside and fade, one after another. Each puff only moves, grows and
        // fades (USS transitions on translate, scale and opacity), so nothing
        // is drawn again while it plays.
        const int FogPuffs = 4;
        const long FogCycleMs = 5200;

        static VisualElement Fog()
        {
            var fog = new VisualElement { pickingMode = PickingMode.Ignore };
            fog.AddToClassList("vg-fog");
            Texture2D soft = SoftPuff();
            for (int i = 0; i < FogPuffs; ++i)
            {
                var puff = new VisualElement { pickingMode = PickingMode.Ignore };
                puff.AddToClassList("vg-fog__puff");
                puff.AddToClassList("vg-fog__puff--" + i);
                puff.AddToClassList(i % 2 == 0 ? "vg-fog__puff--left" : "vg-fog__puff--right");
                puff.style.backgroundImage = new StyleBackground(soft);
                fog.Add(puff);
                long offset = i * FogCycleMs / FogPuffs;
                puff.schedule.Execute(() =>
                {
                    puff.RemoveFromClassList("vg-fog__puff--out");
                    puff.AddToClassList("vg-fog__puff--start");
                    puff.schedule.Execute(() =>
                    {
                        puff.RemoveFromClassList("vg-fog__puff--start");
                        puff.AddToClassList("vg-fog__puff--rise");
                    }).StartingIn(40);
                    puff.schedule.Execute(() =>
                    {
                        puff.RemoveFromClassList("vg-fog__puff--rise");
                        puff.AddToClassList("vg-fog__puff--out");
                    }).StartingIn(2440);
                }).StartingIn(offset).Every(FogCycleMs);
            }
            return fog;
        }

        // A white disc that fades out to its edge, made once.
        static Texture2D softPuff;

        static Texture2D SoftPuff()
        {
            if (softPuff != null) return softPuff;
            const int size = 64;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; ++y)
                for (int x = 0; x < size; ++x)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = 1f - d;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
            softPuff = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            softPuff.SetPixels(pixels);
            softPuff.Apply(false, true);
            return softPuff;
        }

        // When no level kept every rule: a pop-up over the page with what
        // happened, why, and two ways on: look again from new numbers, or go
        // back and change the rules.
        static VisualElement NoLevelFound(PlaytesterWindow window)
        {
            ToolState state = window.State;
            var veil = new VisualElement();
            veil.AddToClassList("vg-modal-veil");
            var box = new VisualElement();
            box.AddToClassList("vg-modal");
            box.Add(Theme.Text("NO LEVEL FOUND", "vg-stencil", "vg-modal__title"));
            box.Add(Theme.Text("The tool made " + state.Report.TryLimit + " levels and none of them kept every rule.",
                               "vg-body", "vg-modal__text"));
            string why = "";
            foreach (CheckFailures f in state.Report.Failures)
                why = Widgets.JoinLines(why, f.Label + " was broken " + f.Count + " times.");
            if (why.Length > 0) box.Add(Theme.Text(why, "vg-body", "vg-modal__why"));
            var buttons = Widgets.Row("vg-modal__buttons");
            var again = new VisualElement { tooltip = "Looks again, from new level numbers." };
            again.AddToClassList("vg-modal__main");
            again.Add(Theme.Text("TRY AGAIN", "vg-stencil", "vg-modal__main-text"));
            again.RegisterCallback<ClickEvent>(e => window.NewLevel());
            Widgets.Pressable(again);
            buttons.Add(again);
            buttons.Add(IconButton(new Glyph(Glyph.Kind.Back, 20f), "CHANGE THE RULES", window.OpenRules,
                                   "Back to the posters, with the rules open.", "vg-icon-button--wide"));
            box.Add(buttons);
            veil.Add(box);
            return veil;
        }

        // A button that is an icon, with a short word under it when `label` is
        // given: the square PLAY IN UNITY and BACK, and the cross that closes
        // a game.
        static VisualElement IconButton(VisualElement icon, string label, System.Action onClick, string tooltip,
                                        string className)
        {
            var button = new VisualElement { tooltip = tooltip };
            button.AddToClassList("vg-icon-button");
            button.AddToClassList(className);
            button.Add(icon);
            if (label != null) button.Add(Theme.Text(label, "vg-heavy", "vg-icon-button__label"));
            button.RegisterCallback<ClickEvent>(e =>
            {
                if (button.enabledInHierarchy) onClick();
            });
            Widgets.Pressable(button);
            return button;
        }

        // Unity's own logo from the editor's icons, for PLAY IN UNITY, or
        // null when this editor does not have it.
        static Texture UnityIcon()
        {
            foreach (string name in new[] { "d_UnityLogo", "UnityLogo" })
            {
                Texture t = UnityEditor.EditorGUIUtility.FindTexture(name);
                if (t != null) return t;
            }
            return null;
        }

        // "THE DROWNED VAULT": a name made from the number that made the level,
        // so a level keeps its name. In Roguelite every floor has its own.
        static string LevelName(ToolState state)
        {
            return state.Report.Level.Empty ? "NO LEVEL YET" : LevelNames.For(state.Report.Seed).ToUpperInvariant();
        }

        // Roguelite: one tile per floor of the run. A click shows that floor
        // on the map; the colour says how the Scout does there. A floor that
        // broke a rule (no level number kept every rule within the tries, so
        // the run kept the first one) has a brass crack on its tile; on
        // the map, the broken rule is drawn in brass too.
        static VisualElement Floors(PlaytesterWindow window)
        {
            ToolState state = window.State;
            RunReport run = state.Run;
            var block = new VisualElement();
            block.AddToClassList("vg-floors");
            block.Add(Theme.Text("FLOOR " + (state.RunLevel + 1) + " OF " + run.Levels.Count, "vg-stencil-bold",
                                 "vg-floors__title"));
            var grid = Widgets.Row("vg-floors__grid");
            for (int i = 0; i < run.Levels.Count; ++i)
            {
                int index = i;
                RunLevel level = run.Levels[i];
                var tile = new VisualElement();
                tile.AddToClassList("vg-floor");
                if (level.Solve == null) tile.AddToClassList("vg-floor--never");
                else if (!level.Solve.Survivable) tile.AddToClassList("vg-floor--died");
                if (i == state.RunLevel) tile.AddToClassList("vg-floor--on");
                string broken = BrokenRule(state, level.Report);
                if (broken != null) tile.Add(new Crack());
                tile.Add(Theme.Text((i + 1).ToString(), "vg-stencil", "vg-floor__number"));
                tile.tooltip = "Floor " + (i + 1) + ": " + (level.Solve == null ? "the Scout never gets here."
                                                           : level.Solve.Survivable ? "the Scout gets through."
                                                           : "the Scout dies here.")
                               + (broken != null ? " It breaks " + broken + "." : "");
                tile.RegisterCallback<ClickEvent>(e => window.ShowRunLevel(index));
                Widgets.Pressable(tile);
                grid.Add(tile);
            }
            block.Add(grid);
            return block;
        }

        // The agents in one row: one tile per persona, green when its game on
        // the level on the map reaches the exit, red when it dies there. A
        // click on a tile plays that game here, step by step (WatchAgent).
        // The tiles are made again when another level is on the map.
        static VisualElement AgentsRow(PlaytesterWindow window, Binder binder)
        {
            ToolState state = window.State;
            var block = new VisualElement();
            block.AddToClassList("vg-agents");
            block.Add(Theme.Text("AGENTS", "vg-stencil-bold", "vg-agents__title"));
            var grid = Widgets.Row("vg-agents__grid");
            Level shown = null;
            void Fill()
            {
                if (state.Report.Level == shown) return;
                shown = state.Report.Level;
                grid.Clear();
                List<Playtrace> games = state.AgentGames();
                for (int i = 0; i < state.Game.Personas.Count && i < games.Count; ++i)
                {
                    Persona persona = state.Game.Personas[i];
                    Playtrace t = games[i];
                    bool won = t.Result == PlayResult.Won;
                    var tile = new VisualElement();
                    tile.AddToClassList("vg-agent");
                    tile.AddToClassList(won ? "vg-agent--won" : "vg-agent--died");
                    tile.Add(Theme.Text(persona.Name.ToUpperInvariant(), "vg-stencil", "vg-agent__name"));
                    tile.Add(Theme.Text((won ? "EXIT IN " : "DIES AFTER ") + t.Steps + " STEPS", "vg-heavy",
                                        "vg-agent__result"));
                    tile.tooltip = persona.Name + ". " + persona.Description + "\n" + AgentLine(state.Game, t) +
                                   "\nClick to watch it play.";
                    tile.RegisterCallback<ClickEvent>(e => window.WatchAgent(persona));
                    Widgets.Pressable(tile);
                    grid.Add(tile);
                }
            }
            Fill();
            binder.Add(Fill);
            block.Add(grid);
            return block;
        }

        // An agent's game in one sentence: "It reaches the exit in 21 steps
        // with 25 HP, taking 1 treasure and 2 monsters."
        static string AgentLine(GameDefinition game, Playtrace t)
        {
            string line = t.Result == PlayResult.Won ? "It reaches the exit in " + t.Steps + " steps"
                        : t.Stuck ? "It finds nowhere to go after " + t.Steps + " steps"
                        : "It dies after " + t.Steps + " steps";
            for (int i = 0; i < game.Stats.Count && i < t.Stats.Count; ++i)
                if (!string.IsNullOrEmpty(game.Stats[i].MaxStat) && t.Result == PlayResult.Won)
                {
                    line += " with " + t.Stats[i] + " " + game.Stats[i].Label;
                    break;
                }
            var took = new List<string>();
            for (int i = 0; i < game.Objects.Count && i < t.Taken.Length; ++i)
                if (t.Taken[i] > 0) took.Add(t.Taken[i] + " " + game.Objects[i].Id + (t.Taken[i] == 1 ? "" : "s"));
            if (took.Count > 0)
                line += ", taking " + (took.Count == 1 ? took[0]
                                       : string.Join(", ", took.GetRange(0, took.Count - 1)) + " and " + took[took.Count - 1]);
            return line + ".";
        }

        // The name of the first rule a floor broke, or null.
        static string BrokenRule(ToolState state, GenerationReport report)
        {
            if (report == null || report.Passed) return null;
            foreach (CheckResult r in report.Results)
                if (r.Ran && !r.Passed) return r.Label.ToUpperInvariant();
            return null;
        }

        // A crack down the right side of a floor's tile, beside the number: a
        // brass zigzag with a short branch and a dark edge, so it shows on
        // every colour the tile can have.
        class Crack : VisualElement
        {
            static readonly Vector2[] Main =
            {
                new Vector2(0.70f, 0.00f), new Vector2(0.80f, 0.24f), new Vector2(0.73f, 0.40f),
                new Vector2(0.88f, 0.58f), new Vector2(0.83f, 0.74f), new Vector2(1.00f, 0.90f),
            };
            static readonly Vector2[] Branch = { new Vector2(0.80f, 0.24f), new Vector2(1.00f, 0.16f) };

            public Crack()
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("vg-floor__crack");
                generateVisualContent += Draw;
            }

            void Draw(MeshGenerationContext mgc)
            {
                Rect box = contentRect;
                if (box.width <= 0f || box.height <= 0f) return;
                Painter2D p = mgc.painter2D;
                p.lineJoin = LineJoin.Miter;
                p.lineCap = LineCap.Butt;
                Line(p, box, Main, Theme.Ink, 4f);
                Line(p, box, Branch, Theme.Ink, 3.6f);
                Line(p, box, Main, Theme.Brass, 2f);
                Line(p, box, Branch, Theme.Brass, 1.6f);
            }

            static void Line(Painter2D p, Rect box, Vector2[] points, Color colour, float width)
            {
                p.strokeColor = colour;
                p.lineWidth = width;
                p.BeginPath();
                for (int k = 0; k < points.Length; ++k)
                {
                    var at = new Vector2(box.x + points[k].x * box.width, box.y + points[k].y * box.height);
                    if (k == 0) p.MoveTo(at);
                    else p.LineTo(at);
                }
                p.Stroke();
            }
        }
    }
}
