// Part 5 in Unity, the Goal panel: how a level is won or lost, the checks
// every generated level must pass, and how many tries the generator gets.
// Each check is a card with its state; a failed check says what to change.
// Pointing at a card shows the check's path on the map. The Unity version of
// goal_panel in src/ui/main.cpp.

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

            var tries = Widgets.ParamLine(game.Generator.TryLimit, window.ValuesChanged);
            tries.AddToClassList("pt-goal__tries");
            panel.Add(tries);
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
            Param enabled = null;
            foreach (Param p in check.Settings)
                if (p.Id == "enabled") enabled = p;
            CheckResult r = state.ResultOf(check.Id);
            bool on = !check.NeedsAgents && (enabled == null || enabled.Value != 0);
            bool hasResult = on && r != null && r.Ran;

            var card = new VisualElement();
            card.AddToClassList("pt-check");
            card.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(check.Id));
            card.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));

            // State dot, name, and the on/off box (or a note for agent checks).
            var header = Widgets.Row("pt-check__header");
            header.Add(hasResult ? Widgets.Dot(r.Passed ? Palette.Good : Palette.Bad, true)
                                 : Widgets.Dot(Palette.Faint, false));
            var name = Widgets.Text(check.Label, check.NeedsAgents ? "pt-check__name--agents" : "pt-check__name");
            name.tooltip = check.Help;
            header.Add(name);
            header.Add(Widgets.Spacer());
            if (check.NeedsAgents)
            {
                header.Add(Widgets.Text("comes with agents", "pt-check__agents"));
            }
            else if (enabled != null && enabled.Editable)
            {
                var toggle = new Toggle { value = enabled.Value != 0 };
                toggle.tooltip = enabled.Value != 0 ? "Turn this check off." : "Turn this check on.";
                toggle.RegisterValueChangedCallback(e =>
                {
                    enabled.Value = e.newValue ? 1 : 0;
                    window.ValuesChanged();
                });
                header.Add(toggle);
            }
            card.Add(header);

            if (hasResult)
            {
                card.Add(Widgets.Text(r.Reason, "pt-check__reason"));
                // When it fails, say what to change, so the designer does not have to guess.
                if (!r.Passed && !string.IsNullOrEmpty(check.Hint))
                    card.Add(Widgets.Text(check.Hint, "pt-check__hint"));
            }
            if (on)
                foreach (Param p in check.Settings)
                    if (p.Id != "enabled") card.Add(Widgets.ParamLine(p, window.ValuesChanged));
            return card;
        }
    }
}
