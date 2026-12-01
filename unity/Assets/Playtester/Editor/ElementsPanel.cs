// Part 5 in Unity, the GAME ELEMENTS tab: the five parts the tool describes
// every game with (environment, main character, threat, supplement, goal).
//
// Each part is a large card with its emblem and one line made from the game
// definition ("Monster ×8 (damage 5 to 14)"). A click opens the card in
// place, one at a time, and the other cards fold to slim rows, so the panel
// fits without scrolling. An open card lists the part's objects. A row shows
// the object's icon, name, its other values in words, and its main value to
// change right there; a click on the row opens every value. Pointing at a
// row lights the object up on the map.
//
// The values come in two kinds, and the card keeps them apart. Level
// settings are what the designer changes (how many walls). Game rules are
// what the programmer fixed for this game (how much damage a monster deals);
// they show a lock and cannot be changed here. A brass dot marks a value
// the designer changed; Reset puts one object's values back.
//
// The Goal card holds how a level is won and lost and the orders every level
// must meet (the checks), with their settings. The setting for how random
// amounts are counted lives with the Scout, because it changes the Scout's
// answer and nothing else.

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class ElementsPanel
    {
        public static readonly Category[] Categories =
        {
            Category.Environment, Category.MainCharacter, Category.Threat, Category.Supplement, Category.Goal,
        };

        public static void Build(PlaytesterWindow window, VisualElement content)
        {
            var column = new VisualElement();
            column.AddToClassList("vg-elements");
            for (int i = 0; i < Categories.Length; ++i) column.Add(Card(window, i));
            content.Add(column);
        }

        // ── The cards ───────────────────────────────────────────────────────

        static VisualElement Card(PlaytesterWindow window, int index)
        {
            ToolState state = window.State;
            Binder binder = window.PanelBinder;
            Category cat = Categories[index];
            bool open = state.OpenCategory == (int)cat;
            bool small = state.OpenCategory >= 0 && !open;

            var card = new VisualElement();
            card.AddToClassList("vg-card");
            if (open) card.AddToClassList("vg-card--open");
            if (small) card.AddToClassList("vg-card--small");

            var head = Widgets.Row("vg-card__head");
            head.tooltip = open ? "Click to fold this part." : "Click to open " + Def.CategoryName(cat) + ".";
            head.RegisterCallback<ClickEvent>(e => window.ToggleCategory((int)cat));
            Widgets.Pressable(head);

            // The emblem sits on a small tilted plate, each card at its own angle.
            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.AddToClassList("vg-emblem");
            plate.AddToClassList("vg-emblem--" + index);
            float size = small ? 26 : 40;
            plate.Add(Theme.Picture(Theme.Emblem(cat), size, size, "vg-emblem__picture"));
            head.Add(plate);

            var texts = new VisualElement { pickingMode = PickingMode.Ignore };
            texts.AddToClassList("vg-card__texts");
            texts.Add(Theme.Text(Def.CategoryName(cat).ToUpperInvariant(), "vg-stencil", "vg-card__title"));
            if (!small)
            {
                var line = Theme.Text(CardLine(state.Game, cat), null, "vg-card__line");
                binder.Add(() => line.text = CardLine(state.Game, cat));
                texts.Add(line);
            }
            head.Add(texts);
            head.Add(Widgets.Spacer());
            head.Add(Widgets.ChangedMarker(() => Changed(state, cat), binder));
            head.Add(Theme.Text(open ? "−" : "+", "vg-stencil", "vg-card__sign"));
            card.Add(head);

            if (open)
            {
                var body = new ScrollView(ScrollViewMode.Vertical);
                body.AddToClassList("vg-card__body");
                body.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                if (cat == Category.Goal)
                {
                    GoalBody(window, body);
                }
                else
                {
                    bool any = false;
                    for (int i = 0; i < state.Game.Objects.Count; ++i)
                        if (state.Game.Objects[i].Category == cat)
                        {
                            body.Add(ObjectRow(window, i));
                            any = true;
                        }
                    if (!any) body.Add(Theme.Text("This game has nothing in this part.", null, "vg-muted"));
                }
                card.Add(body);
                if (window.CardEnters) Widgets.EnterSoftly(body);   // the card was just opened
            }
            return card;
        }

        // One line about a part, made from the definition, for example
        // "Floor, Wall ×54 to 76, Entrance, Exit" or "Monster ×8 (damage 5 to 14)".
        // Objects that are not on the map (like the map itself) are left out,
        // except the main character.
        public static string CardLine(GameDefinition game, Category cat)
        {
            if (cat == Category.Goal)
            {
                string text = "";
                foreach (Condition c in game.Goal.Win) text += (text.Length > 0 ? " " : "") + c.Label;
                return text.Length > 0 ? text : "No way to win yet.";
            }
            var parts = new List<string>();
            foreach (ObjectDef o in game.Objects)
            {
                if (o.Category != cat) continue;
                if (o.Layer == Layer.None && cat != Category.MainCharacter) continue;
                string part = o.Name;
                Param count = FirstNumber(o.Placement);
                if (count != null)
                {
                    if (count.Type == ParamType.Amount && count.Random) part += " ×" + count.Lo + " to " + count.Hi;
                    else if (count.Value != 1) part += " ×" + count.Value;
                }
                Param first = FirstNumber(o.Properties);
                if (first != null) part += " (" + LowerFirst(first.Label) + " " + Widgets.ValueText(first) + ")";
                parts.Add(part);
            }
            return parts.Count > 0 ? string.Join(", ", parts) : "Nothing in this game.";
        }

        static Param FirstNumber(List<Param> list)
        {
            foreach (Param p in list)
                if (p.Visible && (p.Type == ParamType.Number || p.Type == ParamType.Amount)) return p;
            return null;
        }

        // "Start HP" becomes "start HP": only the first letter, so short names stay right.
        static string LowerFirst(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return char.ToLowerInvariant(s[0]) + s.Substring(1);
        }

        // How many parts have at least one value the designer can change.
        public static int TunableCount(GameDefinition game)
        {
            int n = 0;
            foreach (Category cat in Categories)
                if (Tunable(game, cat)) ++n;
            return n;
        }

        static bool Tunable(GameDefinition game, Category cat)
        {
            if (cat == Category.Goal)
            {
                if (game.Generator.TryLimit.Visible && game.Generator.TryLimit.Editable) return true;
                foreach (Check c in game.Goal.Checks)
                {
                    if (c.NeedsAgents) continue;
                    foreach (Param p in c.Settings)
                        if (p.Visible && p.Editable) return true;
                }
                return false;
            }
            foreach (ObjectDef o in game.Objects)
            {
                if (o.Category != cat) continue;
                foreach (List<Param> list in new[] { o.Properties, o.Placement })
                    foreach (Param p in list)
                        if (p.Visible && p.Editable) return true;
            }
            return false;
        }

        // True when the designer changed any value of this part.
        static bool Changed(ToolState state, Category cat)
        {
            GameDefinition game = state.Game;
            if (cat == Category.Goal)
            {
                Param tries = game.Generator.TryLimit;
                if (state.IsChanged(DesignerValues.GeneratorPath(tries), tries)) return true;
                foreach (Check c in game.Goal.Checks)
                    foreach (Param p in c.Settings)
                        if (state.IsChanged(DesignerValues.CheckPath(c, p), p)) return true;
                return false;
            }
            foreach (ObjectDef o in game.Objects)
                if (o.Category == cat && state.IsChanged(o)) return true;
            return false;
        }

        // ── Objects ─────────────────────────────────────────────────────────

        // The parameter a row shows directly: the first one the designer can
        // change, placement first (it is what the designer reaches for most).
        public static Param MainParam(ObjectDef o)
        {
            foreach (List<Param> list in new[] { o.Placement, o.Properties })
                foreach (Param p in list)
                    if (p.Visible && p.Editable && p.Type != ParamType.Choice) return p;
            return null;
        }

        // The other values in words: the level settings, and the game rules.
        static void Summary(ObjectDef o, Param main, out string settings, out string rules)
        {
            settings = "";
            rules = "";
            foreach (List<Param> list in new[] { o.Properties, o.Placement })
                foreach (Param p in list)
                {
                    if (!p.Visible || p == main) continue;
                    string part = p.Label + " " + Widgets.ValueText(p);
                    if (p.Editable) settings += (settings.Length > 0 ? ", " : "") + part;
                    else rules += (rules.Length > 0 ? ", " : "") + part;
                }
        }

        static VisualElement ObjectRow(PlaytesterWindow window, int index)
        {
            ToolState state = window.State;
            Binder binder = window.PanelBinder;
            ObjectDef o = state.Game.Objects[index];
            bool open = state.Open.Contains(o.Id);
            Param main = MainParam(o);
            Summary(o, main, out string settings, out string rules);
            bool hasDetails = settings.Length > 0 || rules.Length > 0 || main != null || !string.IsNullOrEmpty(o.Description);

            var row = new VisualElement();
            row.AddToClassList("vg-object");
            if (open) row.AddToClassList("vg-object--open");
            row.RegisterCallback<PointerEnterEvent>(e => window.SetHoverObject(index));
            row.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverObject(-1));

            var header = Widgets.Row("vg-object__header");
            row.Add(header);

            // Icon, name and summary. Clicking them opens the details.
            var hit = Widgets.Row("vg-object__hit");
            hit.tooltip = open ? "" : o.Description;
            if (hasDetails)
            {
                hit.AddToClassList("vg-object__hit--click");
                hit.RegisterCallback<ClickEvent>(e =>
                {
                    // One open row at a time, so the card fits.
                    bool wasOpen = state.Open.Contains(o.Id);
                    state.Open.Clear();
                    if (!wasOpen) state.Open.Add(o.Id);
                    window.ViewChanged();
                });
                Widgets.Pressable(hit);
            }
            header.Add(hit);
            if (o.Layer != Layer.None || o.Category == Category.MainCharacter)
                hit.Add(new IconElement(state.Game.Id, o.Look, 30f));
            else
                hit.Add(new VisualElement { style = { width = 30, flexShrink = 0 } });

            var texts = new VisualElement();
            texts.AddToClassList("vg-object__texts");
            var nameRow = Widgets.Row("vg-object__name-row");
            nameRow.Add(Theme.Text(o.Name.ToUpperInvariant(), "vg-stencil-bold", "vg-object__name"));
            nameRow.Add(Widgets.ChangedMarker(() => state.IsChanged(o), binder));
            texts.Add(nameRow);
            if (!open && (settings.Length > 0 || rules.Length > 0))
            {
                var summary = new VisualElement();
                summary.AddToClassList("vg-object__summary");
                if (settings.Length > 0)
                {
                    var settingsLabel = Theme.Text(settings, null, "vg-object__settings");
                    summary.Add(settingsLabel);
                    binder.Add(() =>
                    {
                        Summary(o, main, out string now, out string unused);
                        settingsLabel.text = now;
                    });
                }
                if (rules.Length > 0)
                {
                    var rulesBox = Widgets.Row("vg-object__rules");
                    rulesBox.tooltip = Widgets.RuleNote;
                    rulesBox.Add(new LockIcon(9f));
                    rulesBox.Add(Theme.Text(rules, null, "vg-object__rules-text"));
                    summary.Add(rulesBox);
                }
                texts.Add(summary);
            }
            hit.Add(texts);

            // The main value, right on the row, with its name before it.
            if (main != null) header.Add(MainBox(window, o, main));

            // Details: the description, then the level settings, then the game rules.
            if (open)
            {
                var details = new VisualElement();
                details.AddToClassList("vg-object__details");
                if (!string.IsNullOrEmpty(o.Description))
                    details.Add(Theme.Text(o.Description, null, "vg-object__description"));

                var settingLines = new List<VisualElement>();
                var ruleLines = new List<VisualElement>();
                foreach (List<Param> list in new[] { o.Properties, o.Placement })
                    foreach (Param p in list)
                    {
                        if (!p.Visible) continue;
                        // A number on the row is not repeated here; a range is,
                        // because its Fixed/Random choice lives here.
                        if (p == main && main.Type != ParamType.Amount) continue;
                        VisualElement line = Widgets.ParamLine(window, p, DesignerValues.ObjectPath(o, p),
                                                               "Change " + o.Name + " " + p.Label);
                        (p.Editable ? settingLines : ruleLines).Add(line);
                    }
                if (settingLines.Count > 0)
                {
                    details.Add(Theme.Text("LEVEL SETTINGS", "vg-heavy", "vg-group-title"));
                    foreach (VisualElement line in settingLines) details.Add(line);
                }
                if (ruleLines.Count > 0)
                {
                    var title = Theme.Text("GAME RULES", "vg-heavy", "vg-group-title");
                    title.tooltip = Widgets.RuleNote;
                    details.Add(title);
                    foreach (VisualElement line in ruleLines) details.Add(line);
                }
                if (main != null || settingLines.Count > 0)
                {
                    var reset = Widgets.MakeButton("RESET", () => window.ResetObject(o), "vg-reset",
                                                   "Puts only this object's level settings back to the game's defaults.");
                    reset.AddToClassList("vg-stencil-bold");
                    binder.Add(() => reset.SetEnabled(state.IsChanged(o)));
                    reset.SetEnabled(state.IsChanged(o));
                    details.Add(reset);
                }
                row.Add(details);
            }
            return row;
        }

        static VisualElement MainBox(PlaytesterWindow window, ObjectDef o, Param main)
        {
            ToolState state = window.State;
            Binder binder = window.PanelBinder;
            string path = DesignerValues.ObjectPath(o, main);
            string undoName = "Change " + o.Name + " " + main.Label;

            var mainBox = Widgets.Row("vg-object__main");
            mainBox.Add(Widgets.ChangedMarker(() => state.IsChanged(path, main), binder));
            mainBox.Add(Theme.Text(main.Label, null, "vg-object__main-label"));
            if (main.Type == ParamType.Amount && main.Random)
            {
                var range = Theme.Text(Widgets.ValueText(main), "vg-stencil-bold", "vg-object__main-range");
                range.tooltip = main.Label + ". Open the row to change it.";
                binder.Add(() => range.text = Widgets.ValueText(main));
                mainBox.Add(range);
            }
            else if (main.Type == ParamType.Toggle)
            {
                var toggle = new Toggle { value = main.Value != 0 };
                toggle.AddToClassList("vg-toggle");
                toggle.RegisterValueChangedCallback(e =>
                {
                    main.Value = e.newValue ? 1 : 0;
                    window.ValueChanged(undoName, false);
                });
                binder.Add(() => toggle.SetValueWithoutNotify(main.Value != 0));
                mainBox.Add(toggle);
            }
            else
            {
                mainBox.Add(Widgets.NumberBox(() => main.Value, v => { main.Value = v; window.ValueChanged(undoName, false); },
                                              main.Min, main.Max, binder,
                                              main.Label + (string.IsNullOrEmpty(main.Help) ? "" : ": " + main.Help)));
            }
            return mainBox;
        }

        // ── Goal ────────────────────────────────────────────────────────────

        static void GoalBody(PlaytesterWindow window, VisualElement body)
        {
            GameDefinition game = window.State.Game;
            foreach (Condition c in game.Goal.Win) body.Add(ConditionLine("WIN", c, "vg-goal__win"));
            foreach (Condition c in game.Goal.Lose) body.Add(ConditionLine("LOSE", c, "vg-goal__lose"));

            body.Add(Theme.Text("ORDERS FOR EVERY LEVEL", "vg-heavy", "vg-group-title"));
            body.Add(Theme.Text("A level that fails an order is made again with the next number.", null, "vg-muted"));
            foreach (Check check in game.Goal.Checks)
                body.Add(CheckCard(window, check));

            Param tries = game.Generator.TryLimit;
            var triesLine = Widgets.ParamLine(window, tries, DesignerValues.GeneratorPath(tries), "Change " + tries.Label);
            triesLine.AddToClassList("vg-goal__tries");
            body.Add(triesLine);
        }

        static VisualElement ConditionLine(string title, Condition c, string className)
        {
            var line = Widgets.Row("vg-goal__condition");
            line.Add(Theme.Text(title, "vg-stencil", className));
            line.Add(Theme.Text(c.Label, null, "vg-goal__condition-text"));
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
            card.AddToClassList("vg-check");
            if (!on) card.AddToClassList("vg-check--off");
            card.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(check.Id));
            card.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));

            // The name, and the on/off box (or a note for agent checks).
            var header = Widgets.Row("vg-check__header");
            var name = Theme.Text(check.Label, "vg-heavy", "vg-check__name");
            name.tooltip = Widgets.JoinLines(check.Help, check.Hint.Length > 0 ? "If it fails: " + check.Hint : "");
            header.Add(name);
            header.Add(Widgets.Spacer());
            if (check.NeedsAgents)
            {
                header.Add(Theme.Text("comes with agents", null, "vg-check__agents"));
            }
            else if (enabled != null && enabled.Editable)
            {
                string path = DesignerValues.CheckPath(check, enabled);
                header.Add(Widgets.ChangedMarker(() => state.IsChanged(path, enabled), binder));
                var toggle = new Toggle { value = enabled.Value != 0 };
                toggle.AddToClassList("vg-toggle");
                toggle.tooltip = enabled.Value != 0 ? "Turn this order off." : "Turn this order on.";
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

            Param random = check.Kind == CheckKind.Survival ? state.SurvivalSetting : null;
            if (on)
                foreach (Param p in check.Settings)
                {
                    if (p.Id == "enabled") continue;
                    if (p == random)   // shown with the Scout
                    {
                        card.Add(Theme.Text(p.Label + ": " + Widgets.ValueText(p) + ". Change it on THE SCOUT.", null,
                                            "vg-check__note"));
                        continue;
                    }
                    card.Add(Widgets.ParamLine(window, p, DesignerValues.CheckPath(check, p),
                                               "Change " + check.Label + " " + p.Label));
                }
            return card;
        }
    }
}
