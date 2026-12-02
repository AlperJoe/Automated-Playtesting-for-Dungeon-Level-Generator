// Part 5 in Unity, LEVEL FILTERS: what the designer wants from every new
// level, in a column left of the map on the level page.
//
// Everything the designer can change lives here, next to the map it changes:
//   - THE MAP: the level settings of the game's objects (for MiniDungeons,
//     how many walls).
//   - EVERY LEVEL: the orders, the checks a new level must pass. A level that
//     fails an order that is on is thrown away and the next number is tried,
//     up to Tries. Each order is one card: a mark (green met, red failed, grey
//     off), its name, what it measured on the level on the map, its ON | OFF
//     switch, and its settings under it. An order that is off still shows
//     what it measures, in grey. Pointing at an order shows its way on the map.
// Orders the programmer keeps always on are rules, so they are listed with
// the game's rules (GAME RULES tab), not here.
//
// The lines are built once per page build and follow the values through the
// page's binder, so a slider keeps working while it is dragged.

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class FiltersPanel
    {
        public static VisualElement Build(PlaytesterWindow window)
        {
            ToolState state = window.State;
            Binder binder = window.PageBinder;
            GameDefinition game = state.Game;

            var column = new ScrollView(ScrollViewMode.Vertical);
            column.AddToClassList("vg-filters");
            column.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            column.Add(Theme.Text("LEVEL FILTERS", "vg-stencil", "vg-filters__title"));
            column.Add(Theme.Text("What every new level must have. Change one and the level is made again.",
                                  "vg-body", "vg-filters__intro"));

            // The level settings of the objects.
            var settings = new List<VisualElement>();
            foreach (ObjectDef o in game.Objects)
                foreach (List<Param> list in new[] { o.Placement, o.Properties })
                    foreach (Param p in list)
                        if (p.Visible && p.Editable)
                            settings.Add(Widgets.ParamLine(window, p, DesignerValues.ObjectPath(o, p),
                                                           "Change " + o.Name + " " + p.Label, binder));
            if (settings.Count > 0)
            {
                column.Add(Theme.Text("THE MAP", "vg-heavy", "vg-group-title"));
                foreach (VisualElement line in settings) column.Add(line);
            }

            // The orders the designer can switch.
            var orders = new List<Check>();
            foreach (Check check in game.Goal.Checks)
                if (!check.NeedsAgents && Switchable(check)) orders.Add(check);
            if (orders.Count > 0)
            {
                column.Add(Theme.Text("EVERY LEVEL", "vg-heavy", "vg-group-title"));
                foreach (Check check in orders) column.Add(OrderCard(window, check));
            }

            // How many tries the level took, and how many the generator gets.
            var tries = new VisualElement();
            tries.AddToClassList("vg-filters__tries");
            void ShowTries()
            {
                tries.Clear();
                VisualElement line = TriesLine(state);
                if (line != null) tries.Add(line);
            }
            ShowTries();
            binder.Add(ShowTries);
            column.Add(tries);
            Param limit = game.Generator.TryLimit;
            if (limit.Visible)
                column.Add(Widgets.ParamLine(window, limit, DesignerValues.GeneratorPath(limit), "Change " + limit.Label, binder));

            var reset = Widgets.MakeButton("RESET FILTERS", () => window.ResetAllValues(), "vg-reset",
                                           "All filters back to the game's defaults.");
            reset.AddToClassList("vg-stencil-bold");
            binder.Add(() => reset.SetEnabled(state.AnyChanged()));
            reset.SetEnabled(state.AnyChanged());
            column.Add(reset);
            return column;
        }

        // True when the designer can switch the check on and off.
        public static bool Switchable(Check check)
        {
            foreach (Param p in check.Settings)
                if (p.Id == "enabled") return p.Editable;
            return true;
        }

        // ── One order ───────────────────────────────────────────────────────

        static VisualElement OrderCard(PlaytesterWindow window, Check check)
        {
            ToolState state = window.State;
            Binder binder = window.PageBinder;
            Param enabled = null;
            foreach (Param p in check.Settings)
                if (p.Id == "enabled") enabled = p;
            bool on = enabled == null || enabled.Value != 0;

            var card = new VisualElement();
            card.AddToClassList("vg-check");
            if (!on) card.AddToClassList("vg-check--off");
            string id = check.Id;
            card.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(id));
            card.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));

            var header = Widgets.Row("vg-check__header");
            var mark = new VisualElement { pickingMode = PickingMode.Ignore };
            mark.AddToClassList("vg-order__mark");
            header.Add(mark);
            header.Add(Theme.Text(check.Label, "vg-heavy", "vg-check__name"));
            header.Add(Widgets.Spacer());
            if (enabled != null)
            {
                string path = DesignerValues.CheckPath(check, enabled);
                header.Add(Widgets.ChangedMarker(() => state.IsChanged(path, enabled), binder));
                header.Add(Widgets.Switch(() => enabled.Value != 0, turnOn =>
                {
                    enabled.Value = turnOn ? 1 : 0;
                    // Its settings appear or go away, so the screen is built again.
                    window.ValueChanged((turnOn ? "Turn on " : "Turn off ") + check.Label, true);
                }, binder));
            }
            card.Add(header);

            // What it measured on the level on the map, under the name.
            var reading = Theme.Text("", "vg-body", "vg-check__reading");
            card.Add(reading);
            void ShowReading()
            {
                CheckResult ran = state.HasLevel ? state.ResultOf(check.Id) : null;
                if (ran != null && !ran.Ran) ran = null;
                CheckResult seen = state.HasLevel ? state.Reading(check.Id) : null;
                mark.style.backgroundColor = ran == null ? Theme.Line : ran.Passed ? Theme.Alive : Theme.Blood;
                reading.text = seen == null ? "" : (ran == null ? "Off. This level: " : "This level: ") +
                                                   ReadingText(state.Game, check.Kind, seen);
                reading.EnableInClassList("vg-check__reading--failed", ran != null && !ran.Passed);
                string tip = check.Help;
                if (ran != null && !ran.Passed && check.Hint.Length > 0) tip = Widgets.JoinLines(ran.Reason, check.Hint);
                else if (seen != null) tip = Widgets.JoinLines(tip, seen.Reason);
                card.tooltip = tip;
            }
            ShowReading();
            binder.Add(ShowReading);

            // How random amounts are counted is fixed for the order (like the
            // game); the Scout's damage choice is a separate view.
            Param random = check.Kind == CheckKind.Survival ? state.SurvivalSetting : null;
            if (on)
                foreach (Param p in check.Settings)
                {
                    if (p.Id == "enabled" || p == random || !p.Visible || !p.Editable) continue;
                    card.Add(Widgets.ParamLine(window, p, DesignerValues.CheckPath(check, p),
                                               "Change " + check.Label + " " + p.Label, binder));
                }
            return card;
        }

        // What an order measured, in a few words.
        static string ReadingText(GameDefinition game, CheckKind kind, CheckResult r)
        {
            switch (kind)
            {
                case CheckKind.Connectivity:
                    return r.Passed ? "everything reachable" : r.Cells.Count + " cut off";
                case CheckKind.Distance:
                    if (r.Value >= 0) return r.Value == 1 ? "1 step" : r.Value + " steps";
                    break;
                case CheckKind.ThreatsOnWay:
                    if (r.Value >= 0) return r.Value + " on the way";
                    break;
                case CheckKind.Survival:
                    if (!r.Passed) return "the hero dies";
                    int main = Solver.MainStat(game, out _);
                    return main >= 0 ? r.Value + " " + game.Stats[main].Label + " left" : "the hero survives";
            }
            return r.Passed ? "met" : "failed";
        }

        // How many tries the level took, or a warning when none met the orders.
        static VisualElement TriesLine(ToolState state)
        {
            if (!state.HasLevel) return null;
            if (state.Roguelite && state.Run != null)
            {
                RunReport run = state.Run;
                if (run.Tries <= 1) return null;
                return Theme.Text(run.Tries + " tries to find a run the hero can survive.", "vg-body",
                                  "vg-filters__note");
            }
            GenerationReport r = state.Report;
            if (r.Passed)
                return r.Tries > 1 ? Theme.Text(r.Tries + " tries to meet every filter.", "vg-body", "vg-filters__note")
                                   : null;
            var label = Theme.Text("No level met every filter in " + r.TryLimit + " tries.", "vg-body",
                                   "vg-filters__warning");
            string why = "";
            foreach (CheckFailures f in r.Failures)
                why = Widgets.JoinLines(why, f.Label + " failed " + f.Count + " times. " + f.Hint);
            label.tooltip = why;
            return label;
        }
    }
}
