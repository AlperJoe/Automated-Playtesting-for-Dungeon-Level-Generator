// Part 5 in Unity, the GAME RULES tab: the five parts the tool describes
// every game with (environment, main character, threat, supplement, goal).
// It tells what the game is. What the designer changes, the rules for new
// levels, is under the posters on the expedition page (RulesPanel).
//
// Each part is a large card with its emblem and one line in the game's own
// voice ("Stone walls, a way in and a way out."). A click opens the card in
// place, one at a time, and the other cards fold to slim rows, so the panel
// fits without scrolling. An open card lists the part's objects, and the first
// object is open at once. A row shows the object's badge (its picture on a
// small tilted plate), its name and its flavour line; an open object shows
// its badge and name larger in the middle, its description, its rules with a
// lock, and its values that are set as rules for new levels. Pointing at a row lights
// the object up on the map: its tiles, an arrow at the tile the hero must
// reach, or the whole frame for the map.
//
// The Goal card holds how a level is won and lost, fixed like the other
// rules, and says where the level filters are.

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
                var line = Theme.Text(CardLine(state.Game, cat), "vg-body", "vg-card__line");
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

        // True when the designer changed any value of this part.
        static bool Changed(ToolState state, Category cat)
        {
            GameDefinition game = state.Game;
            if (cat == Category.Goal) return false;   // nothing to change here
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
            // Only an open row builds its lines, so closed rows add nothing to
            // the binder.
            List<VisualElement> lines = open ? ValueLines(window, o) : null;
            bool hasDetails = !string.IsNullOrEmpty(o.Description) || HasValues(state.Game, o);

            var row = new VisualElement();
            row.AddToClassList("vg-object");
            if (open) row.AddToClassList("vg-object--open");
            row.RegisterCallback<PointerEnterEvent>(e => window.SetHoverObject(index));
            row.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverObject(-1));

            // Closed: the badge, the name and the flavour line in a row.
            // Open: the badge and the name stand in the middle, larger, and the
            // flavour line steps aside for the description and the values.
            VisualElement hit = open ? new VisualElement() : Widgets.Row();
            hit.AddToClassList(open ? "vg-object__head" : "vg-object__hit");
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
            hit.Add(Badge(state, o, index, open ? 44f : 30f, binder));

            var texts = new VisualElement();
            texts.AddToClassList("vg-object__texts");
            var nameRow = Widgets.Row("vg-object__name-row");
            nameRow.Add(Theme.Text(o.Name.ToUpperInvariant(), "vg-stencil-bold", open ? "vg-object__title" : "vg-object__name"));
            nameRow.Add(Widgets.ChangedMarker(() => state.IsChanged(o), binder));
            texts.Add(nameRow);
            if (!open && !string.IsNullOrEmpty(o.Flavor))
                texts.Add(Theme.Text(o.Flavor, "vg-body", "vg-object__flavor"));
            hit.Add(texts);

            // The values: the description, then the game's rules and the values
            // that are set as rules for new levels.
            if (open)
            {
                var details = new VisualElement();
                details.AddToClassList("vg-object__details");
                if (!string.IsNullOrEmpty(o.Description))
                    details.Add(Theme.Text(o.Description, "vg-body", "vg-object__description"));
                foreach (VisualElement line in lines) details.Add(line);
                row.Add(details);
            }
            return row;
        }

        static bool HasValues(GameDefinition game, ObjectDef o)
        {
            foreach (List<Param> list in new[] { o.Properties, o.Placement })
                foreach (Param p in list)
                    if (p.Visible) return true;
            foreach (Check c in game.Goal.Checks)
                if (c.RuleOf == o.Id) return true;
            return false;
        }

        // The badge: the object's picture on a small tilted plate, like the
        // part emblems. An object with no tiles (the map itself) shows the
        // level in small instead.
        static VisualElement Badge(ToolState state, ObjectDef o, int index, float size, Binder binder)
        {
            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.AddToClassList("vg-badge");
            plate.AddToClassList(index % 2 == 0 ? "vg-badge--left" : "vg-badge--right");
            plate.style.width = size + 10f;
            plate.style.height = size + 10f;
            if (o.Layer != Layer.None || o.Category == Category.MainCharacter)
            {
                plate.Add(new IconElement(state.Game.Id, o.Look, size));
            }
            else
            {
                var mini = new MiniMapIcon(state, size);
                binder.Add(mini.MarkDirtyRepaint);
                plate.Add(mini);
            }
            return plate;
        }

        // The lines of an open object: its rules (with a lock), the orders
        // that are always on and belong to it (for example "Everything
        // reachable" with the map), and its values the designer sets in LEVEL
        // FILTERS, shown as facts.
        static List<VisualElement> ValueLines(PlaytesterWindow window, ObjectDef o)
        {
            GameDefinition game = window.State.Game;
            var rules = new List<VisualElement>();
            var filters = new List<VisualElement>();
            foreach (List<Param> list in new[] { o.Placement, o.Properties })
                foreach (Param p in list)
                {
                    if (!p.Visible) continue;
                    if (p.Editable) filters.Add(Widgets.InfoLine(p, "A rule for new levels, set under the posters (NEW EXPEDITION).", window.PanelBinder));
                    else rules.Add(Widgets.RuleLine(p));
                }
            foreach (Check c in game.Goal.Checks)
                if (c.RuleOf == o.Id && !RulesPanel.Switchable(c)) rules.Add(CheckRuleLine(c));

            var lines = new List<VisualElement>();
            if (rules.Count > 0)
            {
                var title = Theme.Text("GAME RULES", "vg-heavy", "vg-group-title");
                title.tooltip = Widgets.RuleNote;
                lines.Add(title);
                lines.AddRange(rules);
            }
            if (filters.Count > 0)
            {
                lines.Add(Theme.Text("RULE FOR NEW LEVELS", "vg-heavy", "vg-group-title"));
                lines.AddRange(filters);
            }
            return lines;
        }

        // An order that is always on, as a rule: a lock, its name and ON.
        static VisualElement CheckRuleLine(Check c)
        {
            var line = Widgets.Row("vg-param");
            line.tooltip = c.Help.Length > 0 ? c.Help : Widgets.RuleNote;
            line.Add(new LockIcon());
            line.Add(Widgets.Text(c.Label, "vg-param__label--rule"));
            line.Add(Widgets.Text("ON", "vg-param__fixed"));
            return line;
        }

        // ── Goal ────────────────────────────────────────────────────────────

        static void GoalBody(PlaytesterWindow window, VisualElement body)
        {
            GameDefinition game = window.State.Game;
            var rules = Theme.Text("GAME RULES", "vg-heavy", "vg-group-title");
            rules.tooltip = Widgets.RuleNote;
            body.Add(rules);
            foreach (Condition c in game.Goal.Win) body.Add(ConditionLine("WIN", c, "vg-goal__win"));
            foreach (Condition c in game.Goal.Lose) body.Add(ConditionLine("LOSE", c, "vg-goal__lose"));
            foreach (Check c in game.Goal.Checks)
                if (c.RuleOf.Length == 0 && !c.NeedsAgents && !RulesPanel.Switchable(c)) body.Add(CheckRuleLine(c));

            body.Add(Theme.Text("What every new level must have is set in RULES FOR EVERY NEW LEVEL, under the posters.",
                                "vg-body", "vg-goal__note"));
        }

        static VisualElement ConditionLine(string title, Condition c, string className)
        {
            var line = Widgets.Row("vg-goal__condition");
            line.Add(Theme.Text(title, "vg-stencil", className));
            line.Add(Theme.Text(c.Label, null, "vg-goal__condition-text"));
            line.Add(Widgets.Spacer());
            line.Add(new LockIcon());
            return line;
        }
    }
}
