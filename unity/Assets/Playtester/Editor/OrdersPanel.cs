// Part 5 in Unity, the orders: what every new level must meet. They sit on
// THE SCOUT tab, under the Scout's report and the damage filter.
//
// An order is a check the generator runs on each new level. A level that
// fails an order that is on is thrown away, and the next number is tried, up
// to Tries. Each order is one card: a mark (green met, red failed, grey off),
// its name, what it measured on the level on the map, and its ON | OFF
// switch, with its settings under it. An order that is off still shows what
// it measures, in grey, so the designer sees the number before turning it
// on. Pointing at an order shows its way on the map.
//
// The orders used to be in the Goal card. They moved here because they are
// what the Scout checks, so they sit next to what he found, and because
// agents will join here: THE SQUAD lists the checks that need agents.
//
// The cards are built once per screen build. Their marks and readings follow
// the level through the panel's binder, so a slider keeps working while it
// is dragged.

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class OrdersPanel
    {
        public static void Build(PlaytesterWindow window, VisualElement into)
        {
            ToolState state = window.State;
            Binder binder = window.PanelBinder;
            GameDefinition game = state.Game;

            var block = new VisualElement();
            block.AddToClassList("vg-orders");
            block.Add(Theme.Text("ORDERS FOR EVERY LEVEL", "vg-heavy", "vg-section-title"));
            block.Add(Theme.Text("A new level that fails an order is thrown away, and the next number is tried.",
                                 null, "vg-orders__intro"));
            bool any = false;
            foreach (Check check in game.Goal.Checks)
            {
                if (check.NeedsAgents) continue;
                block.Add(OrderCard(window, check));
                any = true;
            }
            if (!any) block.Add(Theme.Text("This game has no orders.", null, "vg-muted"));

            // How many tries the level took, and how many the generator gets.
            var tries = new VisualElement();
            tries.AddToClassList("vg-orders__tries");
            void ShowTries()
            {
                tries.Clear();
                VisualElement line = TriesLine(state);
                if (line != null) tries.Add(line);
            }
            ShowTries();
            binder.Add(ShowTries);
            block.Add(tries);
            Param limit = game.Generator.TryLimit;
            if (limit.Visible)
                block.Add(Widgets.ParamLine(window, limit, DesignerValues.GeneratorPath(limit), "Change " + limit.Label));
            into.Add(block);

            VisualElement squad = Squad(game);
            if (squad != null) into.Add(squad);
        }

        // ── One order ───────────────────────────────────────────────────────

        static VisualElement OrderCard(PlaytesterWindow window, Check check)
        {
            ToolState state = window.State;
            Binder binder = window.PanelBinder;
            Param enabled = null;
            foreach (Param p in check.Settings)
                if (p.Id == "enabled") enabled = p;
            bool on = enabled == null || enabled.Value != 0;
            // How random amounts are counted is the damage filter above the
            // orders, so it is not repeated in the card.
            Param random = check.Kind == CheckKind.Survival ? state.SurvivalSetting : null;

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
            var reading = Theme.Text("", null, "vg-check__reading");
            header.Add(reading);

            void ShowReading()
            {
                CheckResult ran = state.HasLevel ? state.ResultOf(check.Id) : null;
                if (ran != null && !ran.Ran) ran = null;
                CheckResult seen = state.HasLevel ? state.Reading(check.Id) : null;
                mark.style.backgroundColor = ran == null ? Theme.Line : ran.Passed ? Theme.Alive : Theme.Blood;
                reading.text = seen == null ? "" : ReadingText(state.Game, check.Kind, seen);
                reading.EnableInClassList("vg-check__reading--failed", ran != null && !ran.Passed);
                // What it measured, or what to change when it failed.
                string tip = check.Help;
                if (ran != null && !ran.Passed && check.Hint.Length > 0) tip = Widgets.JoinLines(ran.Reason, check.Hint);
                else if (ran != null) tip = Widgets.JoinLines(tip, ran.Reason);
                else if (seen != null) tip = Widgets.JoinLines(tip, "Off. On this level: " + seen.Reason);
                if (random != null) tip = Widgets.JoinLines(tip, random.Label + ": " + Widgets.ValueText(random) + ", set above.");
                card.tooltip = tip;
            }
            ShowReading();
            binder.Add(ShowReading);

            if (enabled != null && enabled.Editable)
            {
                string path = DesignerValues.CheckPath(check, enabled);
                header.Add(Widgets.ChangedMarker(() => state.IsChanged(path, enabled), binder));
                header.Add(Widgets.Switch(() => enabled.Value != 0, turnOn =>
                {
                    enabled.Value = turnOn ? 1 : 0;
                    // Its settings appear or go away, so the panel is built again.
                    window.ValueChanged((turnOn ? "Turn on " : "Turn off ") + check.Label, true);
                }, binder));
            }
            else if (enabled != null)
            {
                // Always on: the programmer fixed it.
                var fixedOn = Widgets.Row("vg-check__fixed");
                fixedOn.tooltip = Widgets.RuleNote;
                fixedOn.Add(new LockIcon());
                fixedOn.Add(Theme.Text(enabled.Value != 0 ? "ON" : "OFF", "vg-stencil-bold", "vg-check__fixed-text"));
                header.Add(fixedOn);
            }
            card.Add(header);

            if (on)
                foreach (Param p in check.Settings)
                {
                    if (p.Id == "enabled" || p == random) continue;
                    card.Add(Widgets.ParamLine(window, p, DesignerValues.CheckPath(check, p),
                                               "Change " + check.Label + " " + p.Label));
                }
            return card;
        }

        // What an order measured, in a few words.
        static string ReadingText(GameDefinition game, CheckKind kind, CheckResult r)
        {
            switch (kind)
            {
                case CheckKind.Connectivity:
                    return r.Passed ? "yes" : r.Cells.Count + " cut off";
                case CheckKind.Distance:
                    if (r.Value >= 0) return r.Value == 1 ? "1 step" : r.Value + " steps";
                    break;
                case CheckKind.ThreatsOnWay:
                    if (r.Value >= 0) return r.Value + " on the way";
                    break;
                case CheckKind.Survival:
                    if (!r.Passed) return "dies";
                    int main = Solver.MainStat(game, out _);
                    return main >= 0 ? r.Value + " " + game.Stats[main].Label + " left" : "survives";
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

        // ── The squad: checks that need agents ──────────────────────────────

        static VisualElement Squad(GameDefinition game)
        {
            var later = new List<Check>();
            foreach (Check c in game.Goal.Checks)
                if (c.NeedsAgents) later.Add(c);
            if (later.Count == 0) return null;

            var block = new VisualElement();
            block.AddToClassList("vg-squad");
            block.Add(Theme.Text("THE SQUAD", "vg-heavy", "vg-section-title"));
            block.Add(Theme.Text("Agents join the Scout here, each with its own goals to test.", null, "vg-orders__intro"));
            foreach (Check c in later)
            {
                var card = new VisualElement { tooltip = c.Help };
                card.AddToClassList("vg-check");
                card.AddToClassList("vg-check--later");
                var header = Widgets.Row("vg-check__header");
                header.Add(Theme.Text(c.Label, "vg-heavy", "vg-check__name"));
                header.Add(Widgets.Spacer());
                header.Add(Theme.Text("comes with agents", null, "vg-check__agents"));
                card.Add(header);
                block.Add(card);
            }
            return block;
        }
    }
}
