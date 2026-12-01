// Part 5 in Unity, the middle panel for one category: its title, one line on
// what it holds, and one row per object. A row shows the object's icon, name,
// its other values in words, and its main value to change right there.
// Clicking a row opens every value; pointing at a row lights the object up on
// the map. The Unity version of object_row and draw_panel in src/ui/main.cpp.
//
// The values come in two kinds, and the panel keeps them apart. Level
// settings are what the designer changes (how many walls, how many monsters).
// Game rules are what the programmer fixed for this game (how much damage a
// monster deals); they are shown with a lock and cannot be changed here.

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
            window.PanelBinder.Clear();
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
                if (HasFadedValues(state, cat))
                    panel.Add(Widgets.Text("An original level is on screen. It is fixed, so the level settings here " +
                                           "change only generated levels.", "pt-panel__note"));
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

        static bool HasFadedValues(ToolState state, Category cat)
        {
            foreach (ObjectDef o in state.Game.Objects)
            {
                if (o.Category != cat) continue;
                foreach (List<Param> list in new[] { o.Properties, o.Placement })
                    foreach (Param p in list)
                        if (p.Visible && p.Editable && state.IsFaded(p)) return true;
            }
            return false;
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
            var nameRow = Widgets.Row("pt-object__name-row");
            nameRow.Add(Widgets.Text(o.Name, "pt-object__name"));
            nameRow.Add(Widgets.ChangedMarker(() => state.IsChanged(o), binder));
            texts.Add(nameRow);
            if (!open && (settings.Length > 0 || rules.Length > 0))
            {
                var summary = Widgets.Row("pt-object__summary-row");
                if (settings.Length > 0)
                {
                    var settingsLabel = Widgets.Text(settings, "pt-object__summary");
                    summary.Add(settingsLabel);
                    binder.Add(() =>
                    {
                        Summary(o, main, out string now, out string unused);
                        settingsLabel.text = now;
                    });
                }
                if (rules.Length > 0)
                {
                    var rulesBox = Widgets.Row("pt-object__rules");
                    rulesBox.tooltip = Widgets.RuleNote;
                    rulesBox.Add(new LockIcon(9f));
                    rulesBox.Add(Widgets.Text(rules, "pt-object__summary--rules"));
                    summary.Add(rulesBox);
                }
                texts.Add(summary);
            }
            hit.Add(texts);

            // The main value, right on the row, with its name before it.
            if (main != null)
                header.Add(MainBox(window, o, main));

            // Details: the description, then the level settings, then the game rules.
            if (open)
            {
                var details = new VisualElement();
                details.AddToClassList("pt-object__details");
                if (!string.IsNullOrEmpty(o.Description))
                    details.Add(Widgets.Text(o.Description, "pt-object__description"));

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
                    details.Add(Widgets.Text("Level settings", "pt-group-title"));
                    foreach (VisualElement line in settingLines) details.Add(line);
                }
                if (ruleLines.Count > 0)
                {
                    var title = Widgets.Row("pt-group-title-row");
                    title.tooltip = Widgets.RuleNote;
                    title.Add(Widgets.Text("Game rules", "pt-group-title"));
                    details.Add(title);
                    foreach (VisualElement line in ruleLines) details.Add(line);
                }
                if (main != null || settingLines.Count > 0)
                {
                    var reset = Widgets.MakeButton("Reset", () => window.ResetObject(o), "pt-link",
                                                   "Puts only this object's level settings back to the game's defaults.");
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

            var mainBox = Widgets.Row("pt-object__main");
            if (state.IsFaded(main))
            {
                mainBox.AddToClassList("pt-faded");
                mainBox.tooltip = "An original level is on screen. It is fixed, so this value changes only generated levels.";
            }
            mainBox.Add(Widgets.ChangedMarker(() => state.IsChanged(path, main), binder));
            mainBox.Add(Widgets.Text(main.Label, "pt-object__main-label"));
            if (main.Type == ParamType.Amount && main.Random)
            {
                var range = Widgets.Text(Widgets.ValueText(main), "pt-object__main-range");
                range.tooltip = main.Label + ". Open the row to change it.";
                binder.Add(() => range.text = Widgets.ValueText(main));
                mainBox.Add(range);
            }
            else if (main.Type == ParamType.Toggle)
            {
                var toggle = new Toggle { value = main.Value != 0 };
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

        static void AddProblems(ToolState state, VisualElement panel)
        {
            string text = state.Problems(out string warnings);
            if (text.Length > 0) panel.Add(Widgets.Text(text, "pt-problem"));
            if (!string.IsNullOrEmpty(warnings)) panel.Add(Widgets.Text(warnings.TrimEnd('\n'), "pt-warning"));
        }
    }
}
