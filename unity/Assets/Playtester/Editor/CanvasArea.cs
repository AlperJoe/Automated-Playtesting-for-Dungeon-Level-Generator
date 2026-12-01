// Part 5 in Unity, the right side above the map.
//
// Actions: the mode (Solo or Roguelite) and the level ID on one row, then two
// big buttons: make a new level (or run) and play it in Unity's Game view.
// Status: one short line that says whether the level (or run) can be
// survived; clicking it opens the Solver panel with the details. In
// Roguelite, a row of 10 numbered tiles picks which level the map shows.
// The map itself is MapView.

using Playtester.Core;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class CanvasArea
    {
        public static void BuildActions(PlaytesterWindow window, VisualElement area)
        {
            ToolState state = window.State;
            Binder binder = window.ActionBinder;
            binder.Clear();
            area.Clear();

            // The mode and the ID.
            var top = Widgets.Row("pt-actions__top");
            var modes = Widgets.Pills(new[] { "Solo", "Roguelite" }, (int)state.Mode, i => window.SetMode((ToolMode)i));
            modes.AddToClassList("pt-actions__modes");
            modes.tooltip = "Solo: one level.\nRoguelite: a run of " + Runs.Length +
                            " levels played one after another; the HP carries from level to level.";
            top.Add(modes);
            top.Add(Widgets.Spacer());
            top.Add(Widgets.Text(state.Roguelite ? "Run ID" : "Level ID", "pt-actions__id"));
            var id = new LongField { value = state.Seed, isDelayed = true };
            id.tooltip = state.Roguelite
                ? "Every run has an ID. Type an ID to get the same run back."
                : "Every level has an ID. Type an ID to get the same level back.";
            id.AddToClassList("pt-actions__seed");
            id.RegisterValueChangedCallback(e => window.SeedChanged(e.newValue));
            binder.Add(() => id.SetValueWithoutNotify(state.Seed));
            top.Add(id);
            area.Add(top);

            // The two big buttons.
            var buttons = Widgets.Row("pt-actions__big");
            var generate = Widgets.MakeButton(state.Roguelite ? "Generate new run" : "Generate new level", window.NewLevel,
                                              "pt-button--primary",
                                              (state.Roguelite ? "Makes a new run of " + Runs.Length + " levels with a new run ID."
                                                               : "Makes a new level with a new level ID.") + " Shortcut: G.");
            generate.AddToClassList("pt-button--big");
            buttons.Add(generate);
            var play = Widgets.MakeButton("Play", window.Play, "pt-button--play",
                                          state.Roguelite
                                              ? "Plays the run in Unity's Game view, from level 1, with the arrow keys or W, A, S, D."
                                              : "Plays this level in Unity's Game view, with the arrow keys or W, A, S, D.");
            play.AddToClassList("pt-button--big");
            play.SetEnabled(!state.Report.Level.Empty);
            buttons.Add(play);
            area.Add(buttons);
        }

        public static void BuildStatus(PlaytesterWindow window, VisualElement area)
        {
            ToolState state = window.State;
            area.Clear();

            var line = Widgets.Row("pt-status__line");
            line.tooltip = "Click to see what the solver found.";
            line.RegisterCallback<ClickEvent>(e => window.ShowSolver());
            Summary(state, out string text, out UnityEngine.Color color);
            line.Add(Widgets.Dot(color, true, 9f));
            var label = Widgets.Text(text, "pt-status__text");
            label.style.color = color;
            line.Add(label);
            line.Add(Widgets.Spacer());
            line.Add(Widgets.Text("Details", "pt-status__more"));
            area.Add(line);

            if (state.Roguelite && state.Run != null)
                area.Add(RunTiles(window));
        }

        // The status line's words and colour.
        static void Summary(ToolState state, out string text, out UnityEngine.Color color)
        {
            color = Palette.Good;
            if (state.Report.Level.Empty)
            {
                text = "No level yet.";
                color = Palette.Faint;
                return;
            }
            if (state.Roguelite && state.Run != null)
            {
                RunReport run = state.Run;
                string stat = run.Stat >= 0 ? state.Game.Stats[run.Stat].Label : "";
                if (run.Survivable)
                {
                    text = "The run can be survived" +
                           (run.Chain.Count > 0 && stat.Length > 0 ? ": it ends with " + run.Chain[run.Chain.Count - 1] + " " + stat : "") +
                           ".";
                }
                else
                {
                    text = "The run cannot be survived: the hero dies in level " + (run.FailedAt + 1) + ".";
                    color = Palette.Bad;
                }
                return;
            }
            CheckResult survival = state.SurvivalResult;
            if (!state.Report.Passed)
            {
                text = "No level passed the checks in " + state.Report.TryLimit + " tries.";
                color = Palette.Warn;
                if (survival != null && !survival.Passed) text = "Cannot be survived. " + text;
                return;
            }
            if (survival == null)
            {
                text = state.SurvivalCheck != null ? "Passes the checks. The survival check is off." : "Passes the checks.";
                return;
            }
            int main = Solver.MainStat(state.Game, out _);
            text = survival.Value >= 0 && main >= 0
                ? "Can be survived: " + survival.Value + " " + state.Game.Stats[main].Label + " left."
                : "Can be survived.";
        }

        // Roguelite: one tile per level of the run, with a dot that says how
        // the hero does there with the carried HP.
        static VisualElement RunTiles(PlaytesterWindow window)
        {
            ToolState state = window.State;
            RunReport run = state.Run;
            var row = Widgets.Row("pt-run");
            for (int i = 0; i < run.Levels.Count; ++i)
            {
                int index = i;
                RunLevel level = run.Levels[i];
                var tile = Widgets.Row("pt-run__tile");
                if (i == state.RunLevel) tile.AddToClassList("pt-run__tile--on");
                UnityEngine.Color color;
                string tip;
                if (level.Solve == null)
                {
                    color = Palette.Faint;
                    tip = "Level " + (i + 1) + ": the hero does not get this far.";
                }
                else if (level.Solve.Survivable)
                {
                    color = Palette.Good;
                    tip = "Level " + (i + 1) + ": survived" + StatWords(state, level) + ".";
                }
                else
                {
                    color = Palette.Bad;
                    tip = "Level " + (i + 1) + ": the hero dies here with the HP carried from the levels before.";
                }
                tile.tooltip = tip;
                tile.Add(Widgets.Text((i + 1).ToString(), "pt-run__number"));
                tile.Add(Widgets.Dot(color, true, 6f));
                tile.RegisterCallback<ClickEvent>(e => window.ShowRunLevel(index));
                row.Add(tile);
            }
            return row;
        }

        // ", 40 HP in, 31 HP out" for one level of a run.
        public static string StatWords(ToolState state, RunLevel level)
        {
            int stat = state.Run != null ? state.Run.Stat : -1;
            if (stat < 0 || level.Solve == null || level.StartStats.Count <= stat) return "";
            string name = state.Game.Stats[stat].Label;
            string text = ", " + level.StartStats[stat] + " " + name + " in";
            if (level.Solve.Survivable) text += ", " + level.Solve.StatLeft + " " + name + " out";
            return text;
        }
    }
}
