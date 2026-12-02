// Part 5 in Unity, the GAME RULES tab: what the game is, all on one page.
//
// The five parts the tool describes every game with (environment, main
// character, threat, supplement, goal) are groups. Each group has a fixed
// label on the left (its emblem and its name) and its objects on the right,
// one block each: the object's badge (its picture on a small plate; the map
// shows the level in small), its name, and its values as small tags
// ("DAMAGE 5–14", "×8"). Nothing opens or folds, so the whole game is seen
// at once. Pointing at an object lights it up on the map (its tiles, an
// arrow at the tile the hero must reach, the frame for the map, the start
// tile for the main character); its tooltip has its flavour line and its
// description. The Goal group shows how a level is won and lost and the
// rules that are always on.
//
// Everything here is fixed by the game's programmer. What the designer
// changes is under the posters (RulesPanel).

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
            // A scroll view only as a safety net for a small window or a big game.
            var page = new ScrollView(ScrollViewMode.Vertical);
            page.AddToClassList("vg-elements");
            page.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            for (int i = 0; i < Categories.Length; ++i) page.Add(Group(window, i));
            content.Add(page);
        }

        // One part: its label on the left, its objects (or the goal) on the right.
        static VisualElement Group(PlaytesterWindow window, int index)
        {
            GameDefinition game = window.State.Game;
            Category cat = Categories[index];

            var group = Widgets.Row("vg-part");
            var label = new VisualElement { tooltip = CardLine(game, cat) };
            label.AddToClassList("vg-part__label");
            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.AddToClassList("vg-emblem");
            plate.AddToClassList("vg-emblem--" + index);
            plate.Add(Theme.Picture(Theme.Emblem(cat), 28, 28, "vg-emblem__picture"));
            label.Add(plate);
            label.Add(Theme.Text(Def.CategoryName(cat).ToUpperInvariant(), "vg-stencil-bold", "vg-part__name"));
            group.Add(label);

            var items = new VisualElement();
            items.AddToClassList("vg-part__items");
            if (cat == Category.Goal)
            {
                GoalLines(game, items);
            }
            else
            {
                for (int i = 0; i < game.Objects.Count; ++i)
                    if (game.Objects[i].Category == cat) items.Add(ObjectLine(window, i));
                if (items.childCount == 0) items.Add(Theme.Text("Nothing in this part.", "vg-body", "vg-muted"));
            }
            group.Add(items);
            return group;
        }

        // The game's own line for a part (PartLines), or else the names of its
        // objects. It is the tooltip of the part's label.
        public static string CardLine(GameDefinition game, Category cat)
        {
            if (game.PartLines.TryGetValue(cat, out string own) && !string.IsNullOrEmpty(own)) return own;
            var parts = new List<string>();
            foreach (ObjectDef o in game.Objects)
                if (o.Category == cat) parts.Add(o.Name);
            return parts.Count > 0 ? string.Join(", ", parts) : "";
        }

        // ── Objects ─────────────────────────────────────────────────────────

        static VisualElement ObjectLine(PlaytesterWindow window, int index)
        {
            ToolState state = window.State;
            ObjectDef o = state.Game.Objects[index];

            var line = Widgets.Row("vg-item");
            line.tooltip = Widgets.JoinLines(o.Flavor, o.Description);
            line.RegisterCallback<PointerEnterEvent>(e => window.SetHoverObject(index));
            line.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverObject(-1));
            line.Add(Badge(state, o, index, 24f, window.PanelBinder));

            var texts = new VisualElement();
            texts.AddToClassList("vg-item__texts");
            texts.Add(Theme.Text(o.Name.ToUpperInvariant(), "vg-stencil-bold", "vg-item__name"));
            List<string> tags = Tags(state.Game, o);
            if (tags.Count > 0)
            {
                var row = Widgets.Row("vg-item__tags");
                foreach (string tag in tags) row.Add(Theme.Text(tag, "vg-heavy", "vg-chip"));
                texts.Add(row);
            }
            line.Add(texts);
            return line;
        }

        // An object's values as short tags: "DAMAGE 5–14", "×8" for a count
        // (a count of one is left out), and the orders that are always on and
        // belong to it ("EVERYTHING REACHABLE" with the map).
        static List<string> Tags(GameDefinition game, ObjectDef o)
        {
            var tags = new List<string>();
            foreach (List<Param> list in new[] { o.Properties, o.Placement })
                foreach (Param p in list)
                {
                    if (!p.Visible) continue;
                    string value = Widgets.ValueText(p).Replace(" to ", "–");
                    if (p.Id == "count")
                    {
                        if (value != "1") tags.Add("×" + value);
                        continue;
                    }
                    tags.Add((p.Label + " " + value).ToUpperInvariant());
                }
            foreach (Check c in game.Goal.Checks)
                if (c.RuleOf == o.Id && !RulesPanel.Switchable(c)) tags.Add(c.Label.ToUpperInvariant());
            return tags;
        }

        // The badge: the object's picture on a small tilted plate, like the
        // part emblems. An object with no tiles (the map itself) shows the
        // level in small instead.
        static VisualElement Badge(ToolState state, ObjectDef o, int index, float size, Binder binder)
        {
            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.AddToClassList("vg-badge");
            plate.AddToClassList(index % 2 == 0 ? "vg-badge--left" : "vg-badge--right");
            plate.style.width = size + 12f;
            plate.style.height = size + 12f;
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

        // ── Goal ────────────────────────────────────────────────────────────

        // How a level is won and lost, then the orders that are always on and
        // belong to no object (for MiniDungeons: the hero can survive).
        static void GoalLines(GameDefinition game, VisualElement items)
        {
            foreach (Condition c in game.Goal.Win) items.Add(ConditionLine("WIN", c.Label, "vg-goal__win"));
            foreach (Condition c in game.Goal.Lose) items.Add(ConditionLine("LOSE", c.Label, "vg-goal__lose"));
            foreach (Check c in game.Goal.Checks)
                if (c.RuleOf.Length == 0 && !c.NeedsAgents && !RulesPanel.Switchable(c))
                    items.Add(ConditionLine("ALWAYS", c.Help, "vg-goal__always"));
        }

        static VisualElement ConditionLine(string title, string text, string className)
        {
            var line = Widgets.Row("vg-goal__condition");
            line.Add(Theme.Text(title, "vg-stencil", className));
            line.Add(Theme.Text(text, "vg-body", "vg-goal__condition-text"));
            return line;
        }
    }
}
