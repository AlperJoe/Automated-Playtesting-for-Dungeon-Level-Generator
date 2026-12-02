// Part 5 in Unity, THE SCOUT tab: the report on the level on the right.
//
// The Scout is the one who goes in first. The solver walks every way through
// the level, and the Scout reports what it found: a stamp (SURVIVED or DIED),
// the main stat at the goal with a bar ("HP AT EXIT"), and the steps of the
// Scout's way (SCOUT'S WAY), the safest way it found; pointing at it shows
// that way on the map. The shortest way can be shorter; it is one of the
// orders below, and pointing at it shows it. Then:
//   - how random amounts are counted (the damage filter): Fate rolls each
//     amount once, as the game will; Fortune, Fair fight and Doom count the
//     best case, the middle and the worst case. The names come from the game.
//   - ORDERS: the other checks, each with a mark and what it measured.
//   - in Roguelite, the HP after each floor of the run; a click shows that floor.
//   - one line that compares the level with the game's original levels.
//
// The report has no text boxes, so after every change it is simply built
// again (LeftPanel puts it in the panel's binder).

using System.Collections.Generic;
using System.Globalization;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class ScoutPanel
    {
        public enum Verdict { Waiting, Survived, Died, NoCheck }

        // The stamp on screen now ("SURVIVED", "DIED" or none), so a new
        // verdict lands and the same one stays still.
        static string shownStamp = "";

        public static Verdict VerdictOf(ToolState state)
        {
            if (!state.HasLevel) return Verdict.Waiting;
            if (state.Roguelite && state.Run != null) return state.Run.Survivable ? Verdict.Survived : Verdict.Died;
            CheckResult r = state.SurvivalResult;
            if (r == null) return Verdict.NoCheck;
            return r.Passed ? Verdict.Survived : Verdict.Died;
        }

        // The words on the Scout's tab.
        public static string TagText(Verdict v)
        {
            switch (v)
            {
                case Verdict.Survived: return "Survived";
                case Verdict.Died:     return "Died";
                case Verdict.NoCheck:  return "Report ready";
            }
            return "Waiting for a level";
        }

        public static void Build(PlaytesterWindow window, VisualElement into)
        {
            ToolState state = window.State;
            into.Clear();
            var report = new VisualElement();
            report.AddToClassList("vg-scout");
            into.Add(report);

            report.Add(Top(state));
            if (state.HasLevel) report.Add(Numbers(window));
            else
                report.Add(Theme.Text("Choose an expedition on the right.", null, "vg-scout__waiting"));

            VisualElement filter = DamageFilter(window);
            if (filter != null) report.Add(filter);
            if (state.HasLevel)
            {
                VisualElement orders = Orders(window);
                if (orders != null) report.Add(orders);
                VisualElement tries = TriesLine(state);
                if (tries != null) report.Add(tries);
                if (state.Roguelite && state.Run != null) report.Add(Chain(window));
            }
            VisualElement compare = CompareLine(state);
            if (compare != null) report.Add(compare);
        }

        // ── The portrait and the stamp ──────────────────────────────────────

        static VisualElement Top(ToolState state)
        {
            var top = Widgets.Row("vg-scout__top");

            // The portrait: an ink frame, halftone dots over the picture and
            // a red shadow beside it (two layers, because USS has no box shadow).
            var portrait = new VisualElement { pickingMode = PickingMode.Ignore };
            portrait.AddToClassList("vg-portrait");
            var shadow = new VisualElement { pickingMode = PickingMode.Ignore };
            shadow.AddToClassList("vg-portrait__shadow");
            portrait.Add(shadow);
            var frame = Theme.Picture("scout", 118, 140, "vg-portrait__frame");
            frame.Add(Theme.Halftone("halftone-portrait", 5));
            portrait.Add(frame);
            top.Add(portrait);

            var texts = new VisualElement();
            texts.AddToClassList("vg-scout__texts");
            // Two lines, so the name fits beside the portrait.
            texts.Add(Theme.Text("ALBERT\nTHE SCOUT", "vg-stencil", "vg-scout__name"));
            texts.Add(Theme.Text("Goes in first.\nComes back with the truth.", null, "vg-scout__motto"));
            Verdict v = VerdictOf(state);
            if (v == Verdict.Survived || v == Verdict.Died)
            {
                var stamp = Theme.Text(v == Verdict.Survived ? "SURVIVED" : "DIED", "vg-stencil", "vg-stamp");
                if (v == Verdict.Died) stamp.AddToClassList("vg-stamp--died");
                // The stamp lands only when the verdict is new. The report is
                // built again after every value change, and a stamp that kept
                // landing would be noise.
                if (stamp.text != shownStamp) Widgets.EnterSoftly(stamp, "vg-stamp--enter", "vg-stamp--from");
                shownStamp = stamp.text;
                texts.Add(stamp);
            }
            else
            {
                shownStamp = "";
            }
            if (v == Verdict.NoCheck)
            {
                texts.Add(Theme.Text(state.SurvivalCheck != null
                                         ? "The survival order is off in Goal."
                                         : "This game has no survival order.", null, "vg-scout__note"));
            }
            top.Add(texts);
            return top;
        }

        // ── HP at the goal, and the steps ───────────────────────────────────

        static VisualElement Numbers(PlaytesterWindow window)
        {
            ToolState state = window.State;
            GameDefinition game = state.Game;
            int main = Solver.MainStat(game, out _);
            string goal = Checks.GoalName(game).ToUpperInvariant();

            // What to show: the level alone (One level), or this floor with
            // the HP carried in (Roguelite).
            bool known, alive;
            int left = -1, steps = -1, cameIn = -1;
            string pathId;
            if (state.Roguelite && state.Run != null)
            {
                RunLevel level = state.CurrentRunLevel;
                SolverResult s = level != null ? level.Solve : null;
                known = s != null;
                alive = s != null && s.Survivable;
                if (alive)
                {
                    left = s.StatLeft;
                    steps = s.Steps;
                }
                if (level != null && main >= 0 && level.StartStats.Count > main) cameIn = level.StartStats[main];
                pathId = ToolState.RunPath;
            }
            else
            {
                CheckResult r = state.SurvivalResult;
                known = r != null;
                alive = r != null && r.Passed;
                if (alive)
                {
                    left = r.Value;
                    steps = Mathf.Max(0, r.Cells.Count - 1);
                }
                pathId = state.SurvivalCheck != null ? state.SurvivalCheck.Id : "";
            }

            var row = Widgets.Row("vg-numbers");
            if (main >= 0)
            {
                int max = StatMax(game, main);
                var box = NumberBox(game.Stats[main].Label.ToUpperInvariant() + " AT " + goal,
                                    !known ? "?" : alive ? left + " / " + max : "0");
                var bar = new VisualElement();
                bar.AddToClassList("vg-bar");
                var fill = new VisualElement();
                fill.AddToClassList("vg-bar__fill");
                float share = alive && max > 0 ? Mathf.Clamp01(left / (float)max) : 0f;
                fill.style.width = new Length(share * 100f, LengthUnit.Percent);
                fill.style.backgroundColor = share > 0.5f ? Theme.Alive : share > 0.25f ? Theme.Brass : Theme.Blood;
                bar.Add(fill);
                box.Add(bar);
                if (cameIn >= 0) box.Add(Theme.Text("Came in with " + cameIn + ".", null, "vg-number__sub"));
                row.Add(box);
            }

            // The Scout's way is the safest way, so it can be longer than the
            // shortest way (an order below). The title says which way it is.
            var stepsBox = NumberBox("SCOUT'S WAY", alive ? steps.ToString(CultureInfo.InvariantCulture) : "–",
                                     alive ? "steps" : null);
            // When the Scout got out, pointing at the box shows its way; the
            // dots on the map say it, so no line here does. Otherwise one line
            // says why there is no way.
            if (!alive)
                stepsBox.Add(Theme.Text(!known ? (state.Roguelite ? "Never got this far" : "No survival order")
                                               : "No way out alive", null, "vg-number__sub"));
            if (alive && pathId.Length > 0)
            {
                stepsBox.tooltip = "Point here to see the Scout's way on the map.";
                stepsBox.AddToClassList("vg-number--hover");
                stepsBox.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(pathId));
                stepsBox.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));
            }
            row.Add(stepsBox);
            return row;
        }

        // A title over a big number, with a small unit after the number ("28 steps").
        static VisualElement NumberBox(string title, string value, string unit = null)
        {
            var box = new VisualElement();
            box.AddToClassList("vg-number");
            box.Add(Theme.Text(title, "vg-heavy", "vg-number__title"));
            var row = Widgets.Row("vg-number__row");
            row.Add(Theme.Text(value, "vg-stencil", "vg-number__value"));
            if (!string.IsNullOrEmpty(unit)) row.Add(Theme.Text(unit, null, "vg-number__unit"));
            box.Add(row);
            return box;
        }

        // The top of the bar: the stat's limit (Max HP) when it has one, else
        // its start value.
        static int StatMax(GameDefinition game, int stat)
        {
            Stat s = game.Stats[stat];
            int limit = string.IsNullOrEmpty(s.MaxStat) ? -1 : game.StatIndex(s.MaxStat);
            return StartValue(game, limit >= 0 ? limit : stat);
        }

        static int StartValue(GameDefinition game, int stat)
        {
            Stat s = game.Stats[stat];
            Param p = game.FindParam(s.StartObject, s.StartParam);
            return p != null ? p.Value : 0;
        }

        // ── The damage filter ───────────────────────────────────────────────

        static VisualElement DamageFilter(PlaytesterWindow window)
        {
            ToolState state = window.State;
            Param setting = state.SurvivalSetting;
            Check check = state.SurvivalCheck;
            if (setting == null || check == null) return null;
            string undoName = "Change " + setting.Label;
            bool modes = setting.Options.Count == Checks.SurvivalModes.Length;

            var block = new VisualElement();
            block.AddToClassList("vg-filter");
            block.Add(Theme.Text(setting.Label.ToUpperInvariant(), "vg-heavy", "vg-section-title"));
            var row = Widgets.Row("vg-filter__row");
            for (int i = 0; i < setting.Options.Count; ++i)
            {
                int index = i;
                var button = new VisualElement { tooltip = OptionHelp(setting, i) };
                button.AddToClassList("vg-mode");
                if (i == setting.Value) button.AddToClassList("vg-mode--on");
                button.Add(Theme.Text(setting.Options[i].ToUpperInvariant(), "vg-stencil", "vg-mode__name"));
                if (modes) button.Add(Theme.Text(ModeWords(Checks.SurvivalModes[i]), null, "vg-mode__sub"));
                button.RegisterCallback<ClickEvent>(e =>
                {
                    if (setting.Value == index) return;
                    setting.Value = index;
                    window.ValueChanged(undoName, true);
                });
                Widgets.Pressable(button);
                row.Add(button);
            }
            block.Add(row);
            block.Add(Theme.Text(OptionHelp(setting, setting.Value), null, "vg-filter__caption"));
            return block;
        }

        // One short line on an option: the game's own words when it has
        // them, else the tool's words for that way of counting.
        static string OptionHelp(Param setting, int option)
        {
            if (option >= 0 && option < setting.OptionHelp.Count && setting.OptionHelp[option].Length > 0)
                return setting.OptionHelp[option];
            if (setting.Options.Count == Checks.SurvivalModes.Length && option >= 0 && option < setting.Options.Count)
                return ModeCaption(Checks.SurvivalModes[option]);
            return setting.Help;
        }

        // The tool's own words for each way of counting; the names are the game's.
        static string ModeWords(RandomMode m)
        {
            switch (m)
            {
                case RandomMode.Seeded:    return "random";
                case RandomMode.BestCase:  return "best case";
                case RandomMode.Fixed:     return "middle";
                case RandomMode.WorstCase: return "worst case";
            }
            return "";
        }

        static string ModeCaption(RandomMode m)
        {
            switch (m)
            {
                case RandomMode.Seeded:    return "Each amount rolled once, like the game.";
                case RandomMode.BestCase:  return "Every amount at its lowest.";
                case RandomMode.Fixed:     return "Every amount at its middle value.";
                case RandomMode.WorstCase: return "Every amount at its highest.";
            }
            return "";
        }

        // ── Orders ──────────────────────────────────────────────────────────

        static VisualElement Orders(PlaytesterWindow window)
        {
            ToolState state = window.State;
            var lines = new List<VisualElement>();
            foreach (Check check in state.Game.Goal.Checks)
            {
                if (check.NeedsAgents || check.Kind == CheckKind.Survival) continue;
                CheckResult r = state.ResultOf(check.Id);
                if (r == null) continue;
                lines.Add(OrderLine(window, check, r));
            }
            if (lines.Count == 0) return null;
            var block = new VisualElement();
            block.AddToClassList("vg-orders");
            block.Add(Theme.Text("ORDERS", "vg-heavy", "vg-section-title"));
            foreach (VisualElement line in lines) block.Add(line);
            return block;
        }

        static VisualElement OrderLine(PlaytesterWindow window, Check check, CheckResult r)
        {
            var line = Widgets.Row("vg-order");
            var mark = new VisualElement { pickingMode = PickingMode.Ignore };
            mark.AddToClassList("vg-order__mark");
            mark.style.backgroundColor = !r.Ran ? Theme.Line : r.Passed ? Theme.Alive : Theme.Blood;
            line.Add(mark);
            var name = Theme.Text(check.Label, null, "vg-order__name");
            if (!r.Ran) name.AddToClassList("vg-order__name--off");
            line.Add(name);
            line.Add(Theme.Text(OrderValue(check.Kind, r), null, "vg-order__value"));
            // What it measured, or what to change when it failed.
            line.tooltip = r.Ran && !r.Passed && check.Hint.Length > 0 ? check.Hint : r.Reason;
            if (r.Ran && r.Cells.Count > 0)
            {
                string id = r.Id;
                line.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(id));
                line.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));
            }
            return line;
        }

        // What an order measured, in a few words.
        static string OrderValue(CheckKind kind, CheckResult r)
        {
            if (!r.Ran) return "off";
            switch (kind)
            {
                case CheckKind.Connectivity:
                    return r.Passed ? "done" : r.Cells.Count + " cut off";
                case CheckKind.Distance:
                    if (r.Value >= 0) return r.Value == 1 ? "1 step" : r.Value + " steps";
                    break;
                case CheckKind.ThreatsOnWay:
                    if (r.Value >= 0) return r.Value + " on the way";
                    break;
            }
            return r.Passed ? "done" : "failed";
        }

        // How many tries the level took, or a warning when none met the orders.
        static VisualElement TriesLine(ToolState state)
        {
            if (state.Roguelite && state.Run != null)
            {
                RunReport run = state.Run;
                if (run.Tries <= 1) return null;
                return Theme.Text(run.Survivable
                                      ? "Took " + run.Tries + " tries to find a survivable run."
                                      : "No survivable run in " + run.TryLimit + " tries.",
                                  null, run.Survivable ? "vg-scout__note" : "vg-scout__warning");
            }
            GenerationReport r = state.Report;
            if (r.Passed)
                return r.Tries > 1 ? Theme.Text("Took " + r.Tries + " tries to meet every order.", null, "vg-scout__note")
                                   : null;
            var label = Theme.Text("No level met every order in " + r.TryLimit + " tries.", null, "vg-scout__warning");
            string why = "";
            foreach (CheckFailures f in r.Failures)
                why = Widgets.JoinLines(why, f.Label + " failed " + f.Count + " times. " + f.Hint);
            label.tooltip = why;
            return label;
        }

        // ── The run (Roguelite) ─────────────────────────────────────────────

        static VisualElement Chain(PlaytesterWindow window)
        {
            ToolState state = window.State;
            RunReport run = state.Run;
            string stat = run.Stat >= 0 ? state.Game.Stats[run.Stat].Label.ToUpperInvariant() : "RESULT";

            var block = new VisualElement();
            block.AddToClassList("vg-chain");
            block.Add(Theme.Text(stat + " AFTER EACH FLOOR", "vg-heavy", "vg-section-title"));
            var row = Widgets.Row("vg-chain__row");
            for (int i = 0; i < run.Levels.Count; ++i)
            {
                int index = i;
                bool reached = i < run.Chain.Count;
                bool died = i == run.FailedAt;
                var cell = new VisualElement();
                cell.AddToClassList("vg-chain__cell");
                if (died) cell.AddToClassList("vg-chain__cell--died");
                else if (!reached) cell.AddToClassList("vg-chain__cell--never");
                if (i == state.RunLevel) cell.AddToClassList("vg-chain__cell--on");
                cell.Add(Theme.Text(reached ? run.Chain[i].ToString(CultureInfo.InvariantCulture) : died ? "×" : "–",
                                    "vg-stencil", "vg-chain__value"));
                cell.tooltip = "Floor " + (i + 1) + ": " +
                               (reached ? "the Scout leaves with " + run.Chain[i] + "."
                                : died ? "the Scout dies here."
                                : "the Scout never gets here.");
                cell.RegisterCallback<ClickEvent>(e => window.ShowRunLevel(index));
                Widgets.Pressable(cell);
                row.Add(cell);
            }
            block.Add(row);
            return block;
        }

        // ── The original levels ─────────────────────────────────────────────

        // One line: how the game's original levels do with the same counting.
        static VisualElement CompareLine(ToolState state)
        {
            if (state.SurvivalCheck == null) return null;
            ToolState.OriginalsSummary o = state.Originals();
            if (o == null || o.Count == 0) return null;
            int main = Solver.MainStat(state.Game, out _);
            Param setting = state.SurvivalSetting;
            string how = setting != null ? ", " + setting.Options[setting.Value] : "";
            string text = "Original levels" + how + ": " +
                          (o.Survivable == o.Count ? "all " + o.Count : o.Survivable + " of " + o.Count) + " survived";
            if (o.Survivable > 0 && main >= 0)
                text += ", " + Round(o.StatLeft) + " " + state.Game.Stats[main].Label + " left on average";
            text += ".";
            var line = Theme.Text(text, null, "vg-scout__compare");
            line.tooltip = "The game's " + o.Count + " levels, counted the same way.";
            return line;
        }

        static string Round(float v) => Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture);
    }
}
