// Part 5 in Unity, the Goal panel: what the designer wants. How a level is
// won or lost, the checks every generated level must pass with their
// settings, and how many tries the generator gets. The results (what the
// level got) are in the Solver panel. Pointing at a check shows its path on
// the map. The Unity version of goal_panel in src/ui/main.cpp.

using Playtester.Core;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class GoalPanel
    {
        public static void Build(PlaytesterWindow window, VisualElement panel)
        {
            ToolState state = window.State;
            GameDefinition game = state.Game;

            foreach (Condition c in game.Goal.Win) panel.Add(ConditionLine("Win", c, "pt-goal__win"));
            foreach (Condition c in game.Goal.Lose) panel.Add(ConditionLine("Lose", c, "pt-goal__lose"));

            panel.Add(Widgets.Text("Checks", "pt-goal__checks"));
            panel.Add(Widgets.Text("A level that fails a check is made again with the next ID.", "pt-muted"));
            foreach (Check check in game.Goal.Checks)
                panel.Add(CheckCard(window, check));

            Param tries = game.Generator.TryLimit;
            var triesLine = Widgets.ParamLine(window, tries, DesignerValues.GeneratorPath(tries), "Change " + tries.Label);
            triesLine.AddToClassList("pt-goal__tries");
            panel.Add(triesLine);
        }

        static VisualElement ConditionLine(string title, Condition c, string className)
        {
            var line = Widgets.Row("pt-goal__condition");
            line.Add(Widgets.Text(title, className));
            line.Add(Widgets.Text(c.Label, "pt-goal__condition-text"));
            return line;
        }

        static VisualElement CheckCard(PlaytesterWindow window, Check check)
        {
            ToolState state = window.State;
            Binder binder = window.PanelBinder;
            Param enabled = null;
            foreach (Param p in check.Settings)
                if (p.Id == "enabled") enabled = p;
            bool on = !check.NeedsAgents && (enabled == null || enabled.Value != 0);

            var card = new VisualElement();
            card.AddToClassList("pt-check");
            if (!on) card.AddToClassList("pt-check--off");
            card.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(check.Id));
            card.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));

            // The name, and the on/off box (or a note for agent checks).
            var header = Widgets.Row("pt-check__header");
            var name = Widgets.Text(check.Label, check.NeedsAgents ? "pt-check__name--agents" : "pt-check__name");
            name.tooltip = Widgets.JoinLines(check.Help, check.Hint.Length > 0 ? "If it fails: " + check.Hint : "");
            header.Add(name);
            header.Add(Widgets.Spacer());
            if (check.NeedsAgents)
            {
                header.Add(Widgets.Text("comes with agents", "pt-check__agents"));
            }
            else if (enabled != null && enabled.Editable)
            {
                string path = DesignerValues.CheckPath(check, enabled);
                header.Add(Widgets.ChangedMarker(() => state.IsChanged(path, enabled), binder));
                var toggle = new Toggle { value = enabled.Value != 0 };
                toggle.tooltip = enabled.Value != 0 ? "Turn this check off." : "Turn this check on.";
                toggle.RegisterValueChangedCallback(e =>
                {
                    enabled.Value = e.newValue ? 1 : 0;
                    // Its settings appear or go away, so the panel is built again.
                    window.ValueChanged((e.newValue ? "Turn on " : "Turn off ") + check.Label, true);
                });
                header.Add(toggle);
            }
            else if (enabled != null)
            {
                header.Add(new LockIcon());
            }
            card.Add(header);

            if (on)
                foreach (Param p in check.Settings)
                    if (p.Id != "enabled")
                        card.Add(Widgets.ParamLine(window, p, DesignerValues.CheckPath(check, p),
                                                   "Change " + check.Label + " " + p.Label));
            return card;
        }
    }
}
