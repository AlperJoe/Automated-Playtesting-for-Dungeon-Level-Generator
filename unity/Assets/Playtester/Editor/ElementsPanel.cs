// Part 5 in Unity, the GAME ELEMENTS tab: the five parts the tool describes
// every game with (environment, main character, threat, supplement, goal).
//
// Each part is a large card with its emblem and one line in the game's own
// voice ("Stone walls, a way in and a way out."). A click opens the card in
// place, one at a time, and the other cards fold to slim rows, so the panel
// fits without scrolling. An open card lists the part's objects, and the first
// object's values are open at once. A row shows
// the object's icon, its name and its flavour line (one short line in the
// game's own voice); a click on the row opens its values, one setting to a
// line. Pointing at a row lights the object up on the map: its tiles, an
// arrow at the tile the hero must reach, or the whole frame for the map.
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
            head.tooltip = open ? "Fold this part." : "Open " + Def.CategoryName(cat) + ".";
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
            // The open Goal card shows its WIN line right below, so its head
            // does not say it twice.
            if (!small && !(open && cat == Category.Goal))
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

        // One line about a part: the game's own line for it (PartLines), or
        // else the names of the part's objects ("Floor, Wall, Entrance, Exit").
        // Objects that are not on the map (like the map itself) are left out,
        // except the main character.
        public static string CardLine(GameDefinition game, Category cat)
        {
            if (game.PartLines.TryGetValue(cat, out string own) && !string.IsNullOrEmpty(own)) return own;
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
                parts.Add(o.Name);
            }
            return parts.Count > 0 ? string.Join(", ", parts) : "Nothing in this game.";
        }

        // The first object of a part that has something to open (values or a
        // description), or null. The Goal part has no objects.
        public static string FirstObjectId(GameDefinition game, Category cat)
        {
            if (cat == Category.Goal) return null;
            foreach (ObjectDef o in game.Objects)
            {
                if (o.Category != cat) continue;
                if (!string.IsNullOrEmpty(o.Description)) return o.Id;
                foreach (List<Param> list in new[] { o.Properties, o.Placement })
                    foreach (Param p in list)
                        if (p.Visible) return o.Id;
            }
            return null;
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

        static VisualElement ObjectRow(PlaytesterWindow window, int index)
        {
            ToolState state = window.State;
            Binder binder = window.PanelBinder;
            ObjectDef o = state.Game.Objects[index];
            bool open = state.Open.Contains(o.Id);
            bool hasValues = false;
            foreach (List<Param> list in new[] { o.Properties, o.Placement })
                foreach (Param p in list)
                    if (p.Visible) hasValues = true;
            bool hasDetails = hasValues || !string.IsNullOrEmpty(o.Description);

            var row = new VisualElement();
            row.AddToClassList("vg-object");
            if (open) row.AddToClassList("vg-object--open");
            row.RegisterCallback<PointerEnterEvent>(e => window.SetHoverObject(index));
            row.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverObject(-1));

            // Icon, name and flavour. Clicking them opens the values.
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
            row.Add(hit);
            if (o.Layer != Layer.None || o.Category == Category.MainCharacter)
            {
                hit.Add(new IconElement(state.Game.Id, o.Look, 30f));
            }
            else
            {
                // An object with no tiles (the map itself) shows the level in small.
                var mini = new MiniMapIcon(state, 30f);
                binder.Add(mini.MarkDirtyRepaint);
                hit.Add(mini);
            }

            var texts = new VisualElement();
            texts.AddToClassList("vg-object__texts");
            var nameRow = Widgets.Row("vg-object__name-row");
            nameRow.Add(Theme.Text(o.Name.ToUpperInvariant(), "vg-stencil-bold", "vg-object__name"));
            nameRow.Add(Widgets.ChangedMarker(() => state.IsChanged(o), binder));
            texts.Add(nameRow);
            if (!string.IsNullOrEmpty(o.Flavor))
                texts.Add(Theme.Text(o.Flavor, null, "vg-object__flavor"));
            hit.Add(texts);

            // The values: the description, the level settings, then the game rules.
            if (open)
            {
                var details = new VisualElement();
                details.AddToClassList("vg-object__details");
                if (!string.IsNullOrEmpty(o.Description))
                    details.Add(Theme.Text(o.Description, null, "vg-object__description"));

                var settingLines = new List<VisualElement>();
                var ruleLines = new List<VisualElement>();
                foreach (List<Param> list in new[] { o.Placement, o.Properties })
                    foreach (Param p in list)
                    {
                        if (!p.Visible) continue;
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
                if (settingLines.Count > 0)
                {
                    var reset = Widgets.MakeButton("RESET", () => window.ResetObject(o), "vg-reset",
                                                   "Back to the game's defaults.");
                    reset.AddToClassList("vg-stencil-bold");
                    binder.Add(() => reset.SetEnabled(state.IsChanged(o)));
                    reset.SetEnabled(state.IsChanged(o));
                    details.Add(reset);
                }
                row.Add(details);
            }
            return row;
        }

        // ── Goal ────────────────────────────────────────────────────────────

        static void GoalBody(PlaytesterWindow window, VisualElement body)
        {
            GameDefinition game = window.State.Game;
            foreach (Condition c in game.Goal.Win) body.Add(ConditionLine("WIN", c, "vg-goal__win"));
            foreach (Condition c in game.Goal.Lose) body.Add(ConditionLine("LOSE", c, "vg-goal__lose"));

            var orders = Theme.Text("ORDERS FOR EVERY LEVEL", "vg-heavy", "vg-group-title");
            orders.tooltip = "A level that fails an order is made again.";
            body.Add(orders);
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

            // How random amounts are counted is set with the Scout, because it
            // changes the Scout's answer and nothing else. The card says so
            // when pointed at.
            Param random = check.Kind == CheckKind.Survival ? state.SurvivalSetting : null;
            if (random != null)
                card.tooltip = random.Label + ": " + Widgets.ValueText(random) + ". It is set on THE SCOUT.";

            // The name, and the ON | OFF switch (or a note for agent checks).
            var header = Widgets.Row("vg-check__header");
            var name = Theme.Text(check.Label, "vg-heavy", "vg-check__name");
            name.tooltip = check.Help;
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
    }
}
