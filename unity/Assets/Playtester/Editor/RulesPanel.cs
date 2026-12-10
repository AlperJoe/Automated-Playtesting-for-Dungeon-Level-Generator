// Part 5 in Unity, RULES FOR EVERY NEW LEVEL: under the two posters on the
// expedition page.
//
// These are the designer's rules for the levels the tool makes. They act on
// the next level that is made (a poster, a new number, or G), never on the
// level already on the map, so it is always clear what a change does:
//   - the level settings of the game's objects (for MiniDungeons, how many
//     walls a new level has);
//   - the orders: a new level must pass each one that is on (how many steps
//     the shortest way to the exit has, how many monsters the hero must
//     fight, and whether the hero lives or dies, or either, when every
//     monster hits its highest). The tool tries level numbers one after another until a
//     level passes them all, and the level page offers TRY AGAIN when none
//     did.
// A rule with an "at least" and an "at most" is one range with two handles.
// Its slider only offers values that were measured to still find a level
// from at least 70 of 100 level numbers (Playtester.Tests --calibrate), so a
// rule at either end of its slider still finds levels.
// The panel is folded by default to its title, and a click unfolds the
// cards (the posters get shorter to make room).
// Each rule is one card: its name, one plain sentence on what it does, its
// switch, and its value. Rules the programmer keeps always on are listed with
// the game (GAME RULES tab), and how many numbers to try is left to the game.
//
// The cards follow the values through the page's binder, so a slider keeps
// working while it is dragged.

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class RulesPanel
    {
        public static VisualElement Build(PlaytesterWindow window)
        {
            ToolState state = window.State;
            Binder binder = window.PageBinder;
            GameDefinition game = state.Game;

            var block = new VisualElement();
            block.AddToClassList("vg-rules");
            if (state.RulesOpen) block.AddToClassList("vg-rules--open");

            // The head folds and unfolds the rules; folded, the posters keep
            // their room.
            var head = Widgets.Row("vg-rules__head");
            head.tooltip = state.RulesOpen ? "Fold the rules." : "Open the rules for new levels.";
            head.RegisterCallback<ClickEvent>(e => window.ToggleRules());
            Widgets.Pressable(head);
            head.Add(Theme.Text("RULES FOR EVERY NEW LEVEL", "vg-stencil", "vg-rules__title"));
            head.Add(Widgets.Spacer());
            if (state.RulesOpen)
            {
                var reset = Widgets.MakeButton("RESET RULES", () => window.ResetAllValues(), "vg-reset",
                                               "Every rule back to the game's defaults.");
                reset.AddToClassList("vg-stencil-bold");
                binder.Add(() => reset.SetEnabled(state.AnyChanged()));
                reset.SetEnabled(state.AnyChanged());
                head.Add(reset);
            }
            head.Add(Theme.Text(state.RulesOpen ? "−" : "+", "vg-stencil", "vg-rules__sign"));
            block.Add(head);
            if (!state.RulesOpen) return block;
            block.Add(Theme.Text("The tool makes only levels that keep these rules. They act on the next level you make.",
                                 "vg-body", "vg-rules__intro"));

            var cards = Widgets.Row("vg-rules__cards");
            foreach (ObjectDef o in game.Objects)
                foreach (List<Param> list in new[] { o.Placement, o.Properties })
                    foreach (Param p in list)
                        if (p.Visible && p.Editable) cards.Add(SettingCard(window, o, p));
            // A rule that plays agents (Monsters for a monster killer) is a card like the
            // others. Its quiet values sit small at the bottom of the card.
            foreach (Check check in game.Goal.Checks)
                if (Switchable(check)) cards.Add(OrderCard(window, check));
            block.Add(cards);
            return block;
        }

        // True when the designer can switch the check on and off.
        public static bool Switchable(Check check)
        {
            foreach (Param p in check.Settings)
                if (p.Id == "enabled") return p.Editable;
            return true;
        }

        // A level setting of an object, as a rule card.
        static VisualElement SettingCard(PlaytesterWindow window, ObjectDef o, Param p)
        {
            var card = Card(p.Label, p.Help, out _);
            card.Add(Widgets.ParamLine(window, p, DesignerValues.ObjectPath(o, p), "Change " + o.Name + " " + p.Label,
                                       window.PageBinder, true));
            return card;
        }

        // An order as a rule card: its name, what it does, its switch, and
        // its values while it is on. A check without a switch (Monster cases)
        // is always shown with its choices.
        static VisualElement OrderCard(PlaytesterWindow window, Check check)
        {
            ToolState state = window.State;
            Binder binder = window.PageBinder;
            Param enabled = null;
            foreach (Param p in check.Settings)
                if (p.Id == "enabled") enabled = p;
            bool on = enabled == null || enabled.Value != 0;

            var card = Card(check.Label, check.Help, out VisualElement header);
            if (!on) card.AddToClassList("vg-rule--off");
            if (enabled != null)
            {
                string path = DesignerValues.CheckPath(check, enabled);
                header.Add(Widgets.ChangedMarker(() => state.IsChanged(path, enabled), binder));
                header.Add(Widgets.Switch(() => enabled.Value != 0, turnOn =>
                {
                    enabled.Value = turnOn ? 1 : 0;
                    // Its values appear or go away, so the screen is built again.
                    window.ValueChanged((turnOn ? "Turn on " : "Turn off ") + check.Label, true);
                }, binder));
            }
            // How damage is counted is fixed for the order (like the game).
            Param random = check.Kind == CheckKind.Survival ? state.SurvivalSetting : null;
            // An "at least" and an "at most" are one range with two handles.
            Param low = Editable(check, "min"), high = Editable(check, "max");
            bool range = low != null && high != null;
            if (on && range)
                card.Add(Widgets.RangePairLine(window, low, high, DesignerValues.CheckPath(check, low),
                                               DesignerValues.CheckPath(check, high), "Change " + check.Label, binder));
            if (on)
                foreach (Param p in check.Settings)
                {
                    if (p.Id == "enabled" || p == random || !p.Visible || !p.Editable) continue;
                    if (range && (p == low || p == high)) continue;
                    string undoName = "Change " + check.Label + " " + p.Label;
                    string path = DesignerValues.CheckPath(check, p);
                    if (p.Quiet) continue;
                    if (p.Type == ParamType.Choice && p.Options.Count <= 3) card.Add(ChoiceRow(window, p, path, undoName));
                    else card.Add(Widgets.ParamLine(window, p, path, undoName, binder));
                }
            // A quiet value is a detail of the rule: the rule uses it whether or
            // not the designer changes it, so it sits small under the rest.
            if (on)
                foreach (Param p in check.Settings)
                {
                    if (!p.Quiet || !p.Visible || !p.Editable) continue;
                    VisualElement line = Widgets.ParamLine(window, p, DesignerValues.CheckPath(check, p),
                                                           "Change " + check.Label + " " + p.Label, binder);
                    line.AddToClassList("vg-set--quiet");
                    card.Add(line);
                }
            return card;
        }

        // The check's number setting with this id, when the designer can change it.
        static Param Editable(Check check, string id)
        {
            foreach (Param p in check.Settings)
                if (p.Id == id && p.Type == ParamType.Number && p.Visible && p.Editable) return p;
            return null;
        }

        // A small choice on one line: its name on the left, its options as
        // pills on the right ("Worst case   ANY | LIVES | DIES").
        static VisualElement ChoiceRow(PlaytesterWindow window, Param p, string path, string undoName)
        {
            ToolState state = window.State;
            var row = Widgets.Row("vg-rule__choice");
            row.Add(Widgets.ChangedMarker(() => state.IsChanged(path, p), window.PageBinder));
            var name = Theme.Text(p.Label, "vg-heavy", "vg-rule__choice-name");
            name.tooltip = p.Help;
            row.Add(name);
            row.Add(Widgets.Spacer());
            var options = new List<string>();
            foreach (string o in p.Options) options.Add(o.ToUpperInvariant());
            row.Add(Widgets.Pills(options, p.Value, i =>
            {
                if (i == p.Value) return;
                p.Value = i;
                window.ValueChanged(undoName, true);
            }));
            return row;
        }

        static VisualElement Card(string title, string help, out VisualElement header)
        {
            var card = new VisualElement();
            card.AddToClassList("vg-rule");
            header = Widgets.Row("vg-rule__header");
            header.Add(Theme.Text(title.ToUpperInvariant(), "vg-stencil-bold", "vg-rule__name"));
            header.Add(Widgets.Spacer());
            card.Add(header);
            if (!string.IsNullOrEmpty(help)) card.Add(Theme.Text(help, "vg-body", "vg-rule__help"));
            return card;
        }
    }
}
