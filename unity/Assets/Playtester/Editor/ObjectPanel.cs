// Part 5 in Unity, the middle panel for one category: its title, one line on
// what it holds, and one row per object. A row shows the object's icon, name,
// its other values in words, and its main value to change right there.
// Clicking a row opens every value; pointing at a row lights the object up on
// the map. The Unity version of object_row and draw_panel in src/ui/main.cpp.

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class ObjectPanel
    {
        // One line under each category's title. The five categories are the
        // tool's, so these lines hold for every game.
        public static string CategoryLine(Category c)
        {
            switch (c)
            {
                case Category.Environment:   return "The map and the tiles it is made of.";
                case Category.MainCharacter: return "The one the player moves.";
                case Category.Threat:        return "What hurts the hero or stands in the way.";
                case Category.Supplement:    return "What the hero can pick up or use.";
                case Category.Goal:          return "Win, lose, and the checks every level must pass.";
            }
            return "";
        }

        public static void Build(PlaytesterWindow window, VisualElement panel)
        {
            ToolState state = window.State;
            var cat = (Category)state.Category;
            panel.Clear();
            panel.Add(Widgets.Text(Def.CategoryName(cat), "pt-panel__title"));
            panel.Add(Widgets.Text(CategoryLine(cat), "pt-panel__line"));

            if (cat == Category.Goal)
            {
                GoalPanel.Build(window, panel);
            }
            else
            {
                bool any = false;
                for (int i = 0; i < state.Game.Objects.Count; ++i)
                    if (state.Game.Objects[i].Category == cat)
                    {
                        panel.Add(ObjectRow(window, i));
                        any = true;
                    }
                if (!any) panel.Add(Widgets.Text("This game has nothing in this category.", "pt-muted"));
            }
            AddProblems(state, panel);
        }

        // The parameter a row shows directly: the first one the designer can
        // change, placement first (it is what the designer reaches for most).
        public static Param MainParam(ObjectDef o)
        {
            foreach (List<Param> list in new[] { o.Placement, o.Properties })
                foreach (Param p in list)
                    if (p.Visible && p.Editable && p.Type != ParamType.Choice) return p;
            return null;
        }

        static VisualElement ObjectRow(PlaytesterWindow window, int index)
        {
            ToolState state = window.State;
            ObjectDef o = state.Game.Objects[index];
            bool open = state.Open.Contains(o.Id);
            Param main = MainParam(o);

            // The other values, in words, under the name.
            string summary = "";
            foreach (List<Param> list in new[] { o.Properties, o.Placement })
                foreach (Param p in list)
                    if (p.Visible && p != main)
                        summary += (summary.Length > 0 ? ", " : "") + p.Label + " " + Widgets.ValueText(p);
            bool hasDetails = summary.Length > 0 || !string.IsNullOrEmpty(o.Description);

            var row = new VisualElement();
            row.AddToClassList("pt-object");
            if (open) row.AddToClassList("pt-object--open");
            row.RegisterCallback<PointerEnterEvent>(e => window.SetHoverObject(index));
            row.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverObject(-1));

            var header = Widgets.Row("pt-object__header");
            row.Add(header);

            // Icon, name and summary. Clicking them opens the details.
            var hit = Widgets.Row("pt-object__hit");
            hit.tooltip = open ? "" : o.Description;
            if (hasDetails)
                hit.RegisterCallback<ClickEvent>(e =>
                {
                    if (!state.Open.Remove(o.Id)) state.Open.Add(o.Id);
                    window.ViewChanged();
                });
            header.Add(hit);
            if (o.Layer != Layer.None || o.Category == Category.MainCharacter)
                hit.Add(new IconElement(o.Look, 26f));
            else
                hit.Add(new VisualElement { style = { width = 26, flexShrink = 0 } });
            var texts = new VisualElement();
            texts.AddToClassList("pt-object__texts");
            texts.Add(Widgets.Text(o.Name, "pt-object__name"));
            if (summary.Length > 0 && !open) texts.Add(Widgets.Text(summary, "pt-object__summary"));
            hit.Add(texts);

            // The main value, right on the row, with its name before it.
            if (main != null)
            {
                var mainBox = Widgets.Row("pt-object__main");
                mainBox.Add(Widgets.Text(main.Label, "pt-object__main-label"));
                if (main.Type == ParamType.Amount && main.Random)
                {
                    var range = Widgets.Text(Widgets.ValueText(main), "pt-object__main-range");
                    range.tooltip = main.Label + ". Open the row to change it.";
                    mainBox.Add(range);
                }
                else if (main.Type == ParamType.Toggle)
                {
                    var toggle = new Toggle { value = main.Value != 0 };
                    toggle.RegisterValueChangedCallback(e => { main.Value = e.newValue ? 1 : 0; window.ValuesChanged(); });
                    mainBox.Add(toggle);
                }
                else
                {
                    mainBox.Add(Widgets.NumberBox(main.Value, main.Min, main.Max, v => { main.Value = v; window.ValuesChanged(); },
                                                  main.Label + (string.IsNullOrEmpty(main.Help) ? "" : ": " + main.Help)));
                }
                header.Add(mainBox);
            }

            // Details: the description and every value with its own control.
            if (open)
            {
                var details = new VisualElement();
                details.AddToClassList("pt-object__details");
                if (!string.IsNullOrEmpty(o.Description))
                    details.Add(Widgets.Text(o.Description, "pt-object__description"));
                foreach (List<Param> list in new[] { o.Properties, o.Placement })
                    foreach (Param p in list)
                        if (p != main || main.Type == ParamType.Amount)
                            details.Add(Widgets.ParamLine(p, window.ValuesChanged));
                row.Add(details);
            }
            return row;
        }

        static void AddProblems(ToolState state, VisualElement panel)
        {
            string text = state.Problems(out string warnings);
            if (text.Length > 0) panel.Add(Widgets.Text(text, "pt-problem"));
            if (!string.IsNullOrEmpty(warnings)) panel.Add(Widgets.Text(warnings.TrimEnd('\n'), "pt-warning"));
        }
    }
}
