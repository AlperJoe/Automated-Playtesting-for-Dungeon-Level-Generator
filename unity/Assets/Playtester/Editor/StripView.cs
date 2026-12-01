// Part 5 in Unity, the left strip: the game (clicking its name goes back to
// the start screen), and the five categories, each with the icons of what is
// inside it. The Unity version of draw_strip in src/ui/main.cpp.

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

            var list = new VisualElement();
            list.AddToClassList("pt-strip__list");
            strip.Add(list);
            for (int c = 0; c < Def.CategoryCount; ++c)
            {
                int index = c;
                var cat = (Category)c;
                var item = Widgets.Row("pt-cat");
                if (state.Category == c) item.AddToClassList("pt-cat--on");
                item.RegisterCallback<ClickEvent>(e =>
                {
                    if (state.Category == index) return;
                    state.Category = index;
                    window.ViewChanged();
                });
                item.Add(Widgets.Text(Def.CategoryName(cat), "pt-cat__name"));
                item.Add(Widgets.Spacer());

                // Icons on the right: the category's objects, or the goal's state.
                if (cat == Category.Goal)
                {
                    item.Add(Widgets.Dot(state.Report.Passed ? Palette.Good : Palette.Bad, true, 9f));
                }
                else
                {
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

            strip.Add(Widgets.Spacer());
            strip.Add(Widgets.MakeButton("Reset all values", window.ResetAll, "pt-button--subtle",
                                         "Puts every level setting back to the game's defaults. Edit > Undo brings them back."));
        }
    }
}
