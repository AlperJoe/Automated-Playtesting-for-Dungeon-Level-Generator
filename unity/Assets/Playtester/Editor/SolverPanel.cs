// Part 5 in Unity, the Solver panel: what the level on the map got. The
// Goal element holds what the designer wants (the check settings); this panel
// shows the results.
//
// First the survival answer: can the hero reach the goal alive, with how much
// HP left, in how many steps. Pointing at it shows the solver's way on the
// map. In Roguelite, the run comes next: the HP from level to level and where
// the hero dies, if anywhere. Then the other checks with their reasons, how
// many tries the generator needed, and one line that compares the level with
// the game's original levels.

using System.Globalization;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class SolverPanel
    {
        public static void Build(PlaytesterWindow window, VisualElement panel)
        {
            ToolState state = window.State;
            GameDefinition game = state.Game;
            if (state.Report.Level.Empty) return;

            if (state.Roguelite && state.Run != null)
                panel.Add(Widgets.Text("Level " + (state.RunLevel + 1) + " of " + state.Run.Levels.Count, "pt-solver__level"));

            panel.Add(SurvivalCard(window));
            if (state.Roguelite && state.Run != null) panel.Add(RunCard(window));

            // The other checks, one compact line each.
            var checks = new VisualElement();
            checks.AddToClassList("pt-solver__checks");
            foreach (CheckResult r in state.Report.Results)
            {
                if (!r.Ran || state.KindOf(r.Id) == CheckKind.Survival) continue;
                checks.Add(CheckLine(window, r));
            }
            if (checks.childCount > 0)
            {
                panel.Add(Widgets.Text("Checks", "pt-group-title"));
                panel.Add(checks);
            }

            panel.Add(TriesLine(state));
            VisualElement compare = CompareLine(state);
            if (compare != null) panel.Add(compare);
        }

        // ── Survival ────────────────────────────────────────────────────────

        static VisualElement SurvivalCard(PlaytesterWindow window)
        {
            ToolState state = window.State;
            Check check = state.SurvivalCheck;
            var card = new VisualElement();
            card.AddToClassList("pt-solver__card");

            CheckResult r = state.SurvivalResult;
            string headline;
            Color color;
            string detail = "";
            if (check == null)
            {
                headline = "This game has no survival check";
                color = Palette.Faint;
            }
            else if (r == null)
            {
                CheckResult off = state.ResultOf(check.Id);
                headline = off != null && off.Reason != "Off." && off.Reason.Length > 0 ? off.Reason : "The survival check is off";
                color = Palette.Faint;
                detail = "Turn it on in Goal.";
            }
            else if (r.Passed)
            {
                headline = "Can be survived";
                color = Palette.Good;
                detail = r.Reason;
            }
            else
            {
                headline = "Cannot be survived";
                color = Palette.Bad;
                detail = r.Reason + (string.IsNullOrEmpty(check.Hint) ? "" : " " + check.Hint);
            }

            var header = Widgets.Row("pt-solver__header");
            header.Add(Widgets.Dot(color, true, 10f));
            var title = Widgets.Text(headline, "pt-solver__headline");
            title.style.color = color;
            header.Add(title);
            card.Add(header);
            if (detail.Length > 0) card.Add(Widgets.Text(detail, "pt-solver__detail"));
            Param setting = state.SurvivalSetting;
            if (r != null && setting != null)
                card.Add(Widgets.Text(setting.Label + ": " + setting.Options[setting.Value] + ". It can be changed in Goal.",
                                      "pt-solver__note"));

            if (r != null && r.Passed)
            {
                card.tooltip = "Point here to see the solver's way on the map.";
                string id = check.Id;
                card.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(id));
                card.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));
            }
            return card;
        }

        // ── The run (Roguelite) ─────────────────────────────────────────────

        static VisualElement RunCard(PlaytesterWindow window)
        {
            ToolState state = window.State;
            RunReport run = state.Run;
            RunLevel level = state.CurrentRunLevel;
            var card = new VisualElement();
            card.AddToClassList("pt-solver__card");

            Color color = run.Survivable ? Palette.Good : Palette.Bad;
            var header = Widgets.Row("pt-solver__header");
            header.Add(Widgets.Dot(color, true, 10f));
            var title = Widgets.Text(run.Survivable ? "The run can be survived" : "The run cannot be survived",
                                     "pt-solver__headline");
            title.style.color = color;
            header.Add(title);
            card.Add(header);

            string stat = run.Stat >= 0 ? state.Game.Stats[run.Stat].Label : "";
            if (run.Stat >= 0)
            {
                // The HP after each level, in order.
                var chain = Widgets.Row("pt-solver__chain");
                chain.Add(Widgets.Text(stat + " after each level:", "pt-solver__note"));
                for (int i = 0; i < run.Levels.Count; ++i)
                {
                    string text = i < run.Chain.Count ? run.Chain[i].ToString() : (i == run.FailedAt ? "dies" : "–");
                    var value = Widgets.Text(text, "pt-solver__chain-value");
                    if (i == run.FailedAt) value.style.color = Palette.Bad;
                    else if (i >= run.Chain.Count) value.style.color = Palette.Faint;
                    if (i == state.RunLevel) value.AddToClassList("pt-solver__chain-value--on");
                    chain.Add(value);
                }
                card.Add(chain);
            }

            if (level != null && level.Solve != null)
            {
                string words = level.Solve.Survivable
                    ? "This level in the run: " + CanvasArea.StatWords(state, level).TrimStart(',', ' ') +
                      ", " + level.Solve.Steps + " steps."
                    : "This level in the run: the hero starts with " + Start(state, level) + " " + stat + " and cannot reach " +
                      Checks.GoalName(state.Game) + " alive.";
                card.Add(Widgets.Text(words, "pt-solver__detail"));
                if (level.Solve.Survivable)
                {
                    card.tooltip = "Point here to see the way through this level with the carried " + stat + ".";
                    card.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(ToolState.RunPath));
                    card.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));
                }
            }
            else if (level != null)
            {
                card.Add(Widgets.Text("The hero does not get to this level.", "pt-solver__detail"));
            }
            if (run.Tries > 1)
                card.Add(Widgets.Text(run.Survivable
                                          ? "Made in " + run.Tries + " runs: the runs before could not be survived."
                                          : "No run could be survived in " + run.TryLimit + " tries; this is the run of your ID.",
                                      "pt-solver__note"));
            return card;
        }

        static string Start(ToolState state, RunLevel level)
        {
            int stat = state.Run.Stat;
            return stat >= 0 && level.StartStats.Count > stat ? level.StartStats[stat].ToString() : "?";
        }

        // ── Other checks, tries, comparison ─────────────────────────────────

        static VisualElement CheckLine(PlaytesterWindow window, CheckResult r)
        {
            ToolState state = window.State;
            var line = new VisualElement();
            line.AddToClassList("pt-solver__check");
            var header = Widgets.Row("pt-solver__check-header");
            header.Add(Widgets.Dot(r.Passed ? Palette.Good : Palette.Bad, true, 8f));
            header.Add(Widgets.Text(r.Label, "pt-solver__check-name"));
            line.Add(header);
            line.Add(Widgets.Text(r.Reason, "pt-solver__check-reason"));
            if (!r.Passed)
                foreach (Check c in state.Game.Goal.Checks)
                    if (c.Id == r.Id && !string.IsNullOrEmpty(c.Hint))
                        line.Add(Widgets.Text(c.Hint, "pt-check__hint"));
            if (r.Cells.Count > 0)
            {
                string id = r.Id;
                line.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(id));
                line.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));
            }
            return line;
        }

        static VisualElement TriesLine(ToolState state)
        {
            GenerationReport r = state.Report;
            if (r.Passed)
                return Widgets.Text(r.Tries > 1 ? "Made in " + r.Tries + " tries: the levels before failed a check."
                                                : "Made in 1 try.", "pt-solver__note");
            string text = "No level passed the checks in " + r.TryLimit + " tries; the map shows the level of the ID.";
            foreach (CheckFailures f in r.Failures)
                text += "\n" + f.Label + " failed " + f.Count + " times. " + f.Hint;
            var label = Widgets.Text(text, "pt-solver__note");
            label.style.color = Palette.Warn;
            return label;
        }

        // One line: how the original levels do under the same damage setting.
        static VisualElement CompareLine(ToolState state)
        {
            if (state.SurvivalCheck == null) return null;
            ToolState.OriginalsSummary o = state.Originals();
            if (o == null || o.Count == 0) return null;
            int main = Solver.MainStat(state.Game, out _);
            string stat = main >= 0 ? state.Game.Stats[main].Label : "";
            string text = "The " + o.Count + " original levels: " +
                          (o.Survivable == o.Count ? "all" : o.Survivable + " of " + o.Count) + " can be survived";
            if (o.Survivable > 0 && main >= 0)
                text += ", with " + Round(o.StatLeft) + " " + stat + " left and " + Round(o.Steps) + " steps on average";
            text += ".";
            var line = Widgets.Text(text, "pt-solver__compare");
            line.tooltip = "The solver on the game's original levels, with the same damage setting. " +
                           "It helps to see whether this level is easier or harder than the originals.";
            return line;
        }

        static string Round(float v) => Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture);
    }
}
