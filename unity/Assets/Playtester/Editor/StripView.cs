// Part 5 in Unity, the left strip. At the top, the game (clicking its name
// goes back to the start screen). Then "Elements": the five categories, each
// with the icons of what is inside it. Then "Solver": what the checks and the
// solver found, with one dot that says whether all is well. "Reset all
// values" sits at the bottom. The Unity version of draw_strip in
// src/ui/main.cpp.

using Playtester.Core;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class StripView
    {
        public static void Build(PlaytesterWindow window, VisualElement strip)
        {
            ToolState state = window.State;
            GameDefinition game = state.Game;
            strip.Clear();

            // The game's name. Clicking it goes back to the start screen.
            var title = Widgets.Text(game.Name, "pt-strip__game");
            title.tooltip = game.Description + "\nClick to go back to all games.";
            title.RegisterCallback<ClickEvent>(e => window.ShowStart());
            strip.Add(title);
            var back = Widgets.Text("All games", "pt-strip__back");
            back.tooltip = "Back to the start screen.";
            back.RegisterCallback<ClickEvent>(e => window.ShowStart());
            strip.Add(back);

            strip.Add(Widgets.Text("Elements", "pt-strip__heading"));
            var list = new VisualElement();
            list.AddToClassList("pt-strip__list");
            strip.Add(list);
            for (int c = 0; c < Def.CategoryCount; ++c)
            {
                var cat = (Category)c;
                VisualElement item = Item(window, c, Def.CategoryName(cat));
                if (cat != Category.Goal)
                {
                    // The category's objects as icons on the right.
                    var icons = Widgets.Row("pt-cat__icons");
                    int shown = 0;
                    for (int i = game.Objects.Count - 1; i >= 0 && shown < 3; --i)
                    {
                        ObjectDef o = game.Objects[i];
                        if (o.Category != cat) continue;
                        if (o.Layer == Layer.None && o.Category != Category.MainCharacter) continue;
                        icons.Insert(0, new IconElement(o.Look, 14f, state.Category == c ? 1f : 0.67f));
                        ++shown;
                    }
                    item.Add(icons);
                }
                list.Add(item);
            }

            var gap = new VisualElement();
            gap.AddToClassList("pt-strip__gap");
            strip.Add(gap);
            VisualElement solver = Item(window, ToolState.SolverView, "Solver");
            solver.tooltip = "What the checks and the solver found on the level on the map.";
            solver.Add(Widgets.Dot(state.AllGood ? Palette.Good : Palette.Bad, true, 9f));
            strip.Add(solver);

            strip.Add(Widgets.Spacer());
            strip.Add(Widgets.MakeButton("Reset all values", window.ResetAll, "pt-button--subtle",
                                         "Puts every level setting back to the game's defaults. Edit > Undo brings them back."));
        }

        // One clickable line of the strip; the chosen one joins the panel.
        static VisualElement Item(PlaytesterWindow window, int view, string name)
        {
            ToolState state = window.State;
            var item = Widgets.Row("pt-cat");
            if (state.Category == view) item.AddToClassList("pt-cat--on");
            item.RegisterCallback<ClickEvent>(e =>
            {
                if (state.Category == view) return;
                state.Category = view;
                window.ViewChanged();
            });
            item.Add(Widgets.Text(name, "pt-cat__name"));
            item.Add(Widgets.Spacer());
            return item;
        }
    }
}
