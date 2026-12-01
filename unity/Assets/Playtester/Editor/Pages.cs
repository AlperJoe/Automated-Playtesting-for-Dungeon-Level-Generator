// Part 5 in Unity, the right side of Vanguard: two pages.
//
// Page 1, CHOOSE YOUR EXPEDITION: two posters. ONE LEVEL (red) makes one
// level; ROGUELITE (bone) makes a run of levels played one after another,
// with the HP carried from floor to floor. A click on a poster makes the
// level: the poster rises (the window waits for it), and page 2 opens with
// the same poster as its banner, landing from below.
//
// Page 2, the level: the banner, the level's name and number ("THE DROWNED
// VAULT #42"; the same number always gives the same level), the map, a huge
// red PLAY that plays the level inside the window (GameScreen), a small PLAY
// IN UNITY for Unity's Game view, and a way back to page 1. In Roguelite a
// row of floors picks which level of the run the map shows. G makes another
// level.
//
// The posters' pictures and the halftone dots are drawn for this project
// (Editor/Art). The words are the tool's; numbers come from the game.
//
// A page that replaces the other comes in softly (Widgets.EnterSoftly), and
// the posters, PLAY and the floor tiles press down when clicked
// (Widgets.Pressable).

using Playtester.Core;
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
            page.Add(Heading("CHOOSE YOUR EXPEDITION", "vg-heading"));

            string problems = state.Problems(out string unused);
            if (problems.Length > 0) page.Add(Theme.Text(problems, null, "vg-problem"));

            var posters = Widgets.Row("vg-posters");
            posters.Add(Poster(window, ToolMode.Solo));
            posters.Add(Poster(window, ToolMode.Roguelite));
            page.Add(posters);
            right.Add(page);
            if (window.PageEnters) Widgets.EnterSoftly(page);
        }

        static VisualElement Poster(PlaytesterWindow window, ToolMode mode)
        {
            bool solo = mode == ToolMode.Solo;
            var wrap = new VisualElement
            {
                tooltip = solo ? "Makes one level with a new number. Then you can play it."
                               : "Makes a run of " + Runs.Length + " levels with a new number. Then you can play it from floor 1.",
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

            // The banner, the name and the number.
            var top = Widgets.Row("vg-level__top");
            var banner = new VisualElement { pickingMode = PickingMode.Ignore };
            banner.AddToClassList("vg-banner");
            banner.AddToClassList(state.Roguelite ? "vg-banner--run" : "vg-banner--solo");
            banner.Add(Theme.Halftone(state.Roguelite ? "halftone-red" : "halftone-ink", 7));
            banner.Add(Theme.Text(state.Roguelite ? "ROGUELITE" : "ONE LEVEL", "vg-stencil", "vg-banner__text"));
            if (bannerEnters)
            {
                // It starts a little low and see-through, and the class going
                // away lets the transition in Vanguard.uss bring it up.
                banner.AddToClassList("vg-banner--entering");
                banner.schedule.Execute(() => banner.RemoveFromClassList("vg-banner--entering")).StartingIn(16);
            }
            top.Add(banner);

            var naming = new VisualElement();
            naming.AddToClassList("vg-level__naming");
            var name = Theme.Text(LevelName(state), "vg-stencil", "vg-level__name");
            binder.Add(() => name.text = LevelName(state));
            naming.Add(name);
            var numberRow = Widgets.Row("vg-level__number-row");
            numberRow.Add(Theme.Text("#", "vg-heavy", "vg-level__hash"));
            var number = new LongField { value = state.Seed, isDelayed = true };
            number.AddToClassList("vg-level__number");
            number.AddToClassList("vg-heavy");
            number.tooltip = state.Roguelite
                ? "Every run has a number. Type a number to get the same run back."
                : "Every level has a number. Type a number to get the same level back.";
            number.RegisterValueChangedCallback(e => window.SeedChanged(e.newValue));
            binder.Add(() => number.SetValueWithoutNotify(state.Seed));
            numberRow.Add(number);
            numberRow.Add(Theme.Text(state.Roguelite ? "Keep the number to find this run again."
                                                     : "Keep the number to find this level again.",
                                     null, "vg-level__keep"));
            naming.Add(numberRow);
            top.Add(naming);
            page.Add(top);

            string warnings;
            string problems = state.Problems(out warnings);
            if (!string.IsNullOrEmpty(warnings)) page.Add(Theme.Text(warnings.TrimEnd('\n'), null, "vg-warning"));

            // The map, and the column with PLAY.
            var body = Widgets.Row("vg-level__body");
            var holder = new VisualElement();
            holder.AddToClassList("vg-map-holder");
            MapView map = null;
            if (state.Report.Level.Empty)
            {
                holder.Add(Theme.Text(problems.Length > 0 ? problems : "No level yet.", null, "vg-problem"));
            }
            else
            {
                map = new MapView();
                holder.Add(map);
            }
            body.Add(holder);

            var side = new VisualElement();
            side.AddToClassList("vg-level__side");
            if (state.Roguelite && state.Run != null) side.Add(Floors(window));

            var playWrap = new VisualElement();
            playWrap.AddToClassList("vg-play-wrap");
            playWrap.Add(Shadow());
            var play = new VisualElement
            {
                tooltip = state.Roguelite ? "Plays the run here, from level 1." : "Plays the level here.",
            };
            play.AddToClassList("vg-play");
            play.Add(Theme.Halftone("halftone-ink", 7));
            play.Add(Theme.Text("PLAY", "vg-stencil", "vg-play__text"));
            play.RegisterCallback<ClickEvent>(e => window.PlayHere());
            play.SetEnabled(!state.Report.Level.Empty);
            Widgets.Pressable(play, play, playWrap);
            playWrap.Add(play);
            side.Add(playWrap);

            var unity = Widgets.MakeButton("PLAY IN UNITY", window.Play, "vg-play-unity",
                                           "Plays it in Unity's Game view.");
            unity.AddToClassList("vg-stencil-bold");
            unity.SetEnabled(!state.Report.Level.Empty);
            side.Add(unity);

            var back = Widgets.MakeButton("BACK TO GENERATE", window.BackToGenerate, "vg-back-big",
                                          "Back to choosing the expedition.");
            back.AddToClassList("vg-stencil-bold");
            side.Add(back);
            side.Add(Theme.Text(state.Roguelite ? "G makes another run." : "G makes another level.", null, "vg-level__key"));
            body.Add(side);
            page.Add(body);
            right.Add(page);
            // After a poster rose, the landing banner is the entrance; a fade
            // on top would make the change take longer than 0.3 s.
            if (window.PageEnters && !bannerEnters) Widgets.EnterSoftly(page);
            return map;
        }

        // "THE DROWNED VAULT": a name made from the number that made the level,
        // so a level keeps its name. In Roguelite every floor has its own.
        static string LevelName(ToolState state)
        {
            return state.Report.Level.Empty ? "NO LEVEL YET" : LevelNames.For(state.Report.Seed).ToUpperInvariant();
        }

        // Roguelite: one tile per floor of the run. A click shows that floor
        // on the map; the colour says how the Scout does there.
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
                tile.Add(Theme.Text((i + 1).ToString(), "vg-stencil", "vg-floor__number"));
                tile.tooltip = "Floor " + (i + 1) + ": " + (level.Solve == null ? "the Scout never gets this far."
                                                           : level.Solve.Survivable ? "the Scout gets through."
                                                           : "the Scout dies here.");
                tile.RegisterCallback<ClickEvent>(e => window.ShowRunLevel(index));
                Widgets.Pressable(tile);
                grid.Add(tile);
            }
            block.Add(grid);
            return block;
        }
    }
}
