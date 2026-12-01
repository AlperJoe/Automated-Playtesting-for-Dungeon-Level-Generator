// Part 5 in Unity, the left strip: the game, the choice between the
// generator and the ready-made level files, and the five categories, each
// with the icons of what is inside it. The Unity version of draw_strip in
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

            var title = Widgets.Text(game.Name, "pt-strip__game");
            title.tooltip = game.Description;
            strip.Add(title);

            if (game.LevelFiles.Count > 0)
            {
                var pills = Widgets.Pills(new[] { "Generator", "Files" }, state.Source == LevelSourceMode.Generator ? 0 : 1, i =>
                {
                    state.Source = i == 0 ? LevelSourceMode.Generator : LevelSourceMode.File;
                    window.ValuesChanged();
                });
                pills.tooltip = "Generator makes new levels. Files opens the ready-made levels.";
                pills.AddToClassList("pt-strip__source");
                strip.Add(pills);
            }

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
            strip.Add(Widgets.MakeButton("Reset all values", () =>
            {
                state.ResetValues();
                window.ValuesChanged();
            }, "pt-button--subtle", "Puts every value back to what the game started with."));
        }
    }
}
