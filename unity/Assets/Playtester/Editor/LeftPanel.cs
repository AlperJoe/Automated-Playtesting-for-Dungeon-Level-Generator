// Part 5 in Unity, the left panel of Vanguard: the game's name, a way back to
// all games, and two big tabs under them.
//
// GAME ELEMENTS (ElementsPanel) shows what the level is made of and what the
// designer can change. THE SCOUT (ScoutPanel) is the report on the level on
// the right. The open tab sits on the panel's dark ink with a red line under
// it; the other one is a raised button. The Scout's tab carries a small tag
// with the verdict ("Waiting for a level", "Survived", "Died"), so the answer
// shows even while the elements are open.

using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class LeftPanel
    {
        public static void Build(PlaytesterWindow window, VisualElement left)
        {
            ToolState state = window.State;
            Binder binder = window.PanelBinder;
            binder.Clear();
            left.Clear();

            // The way back, and the game's name.
            var header = Widgets.Row("vg-left__header");
            var back = Widgets.MakeButton("ALL GAMES", window.ShowStart, "vg-back",
                                          "Back to the start screen, to choose another game.");
            back.AddToClassList("vg-heavy");
            header.Add(back);
            header.Add(Widgets.Spacer());
            header.Add(Theme.Text(state.Game.Name.ToUpperInvariant(), "vg-stencil", "vg-left__game"));
            left.Add(header);

            var tabs = Widgets.Row("vg-tabs");
            tabs.Add(ElementsTab(window));
            tabs.Add(ScoutTab(window));
            left.Add(tabs);

            var content = new VisualElement();
            content.AddToClassList("vg-left__content");
            left.Add(content);
            if (window.TabEnters) Widgets.EnterSoftly(content);
            if (state.Tab == LeftTab.Elements)
            {
                ElementsPanel.Build(window, content);
                return;
            }
            // The Scout's report is made to fit; the scroll view is only a
            // safety net for a game with many orders.
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("vg-scout-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            content.Add(scroll);
            ScoutPanel.Build(window, scroll);
            binder.Add(() => ScoutPanel.Build(window, scroll));
        }

        static VisualElement Tab(PlaytesterWindow window, LeftTab which, string tooltip)
        {
            var tab = new VisualElement { tooltip = tooltip };
            tab.AddToClassList("vg-tab");
            if (window.State.Tab == which) tab.AddToClassList("vg-tab--on");
            tab.RegisterCallback<ClickEvent>(e => window.SetTab(which));
            Widgets.Pressable(tab);
            return tab;
        }

        static VisualElement ElementsTab(PlaytesterWindow window)
        {
            ToolState state = window.State;
            var tab = Tab(window, LeftTab.Elements, "What the level is made of, and the values you can change.");
            var texts = new VisualElement();
            texts.AddToClassList("vg-tab__texts");
            texts.Add(Theme.Text("GAME ELEMENTS", "vg-stencil", "vg-tab__title"));
            int parts = ElementsPanel.Categories.Length;
            int tunable = ElementsPanel.TunableCount(state.Game);
            texts.Add(Theme.Text(parts + " parts, " + tunable + " you can tune", null, "vg-tab__sub"));
            tab.Add(texts);
            return tab;
        }

        static VisualElement ScoutTab(PlaytesterWindow window)
        {
            ToolState state = window.State;
            var tab = Tab(window, LeftTab.Scout, "The Scout's report on the level on the right.");
            tab.AddToClassList("vg-tab--scout");
            tab.Add(Theme.Picture("scout", 40, 48, "vg-tab__avatar"));
            var texts = new VisualElement();
            texts.AddToClassList("vg-tab__texts");
            texts.Add(Theme.Text("THE SCOUT", "vg-stencil", "vg-tab__title"));
            var tag = Theme.Text("", "vg-heavy", "vg-tag");
            SetTag(tag, state);
            window.PanelBinder.Add(() => SetTag(tag, state));
            texts.Add(tag);
            tab.Add(texts);
            return tab;
        }

        static void SetTag(Label tag, ToolState state)
        {
            ScoutPanel.Verdict v = ScoutPanel.VerdictOf(state);
            tag.text = ScoutPanel.TagText(v);
            tag.EnableInClassList("vg-tag--died", v == ScoutPanel.Verdict.Died);
            tag.EnableInClassList("vg-tag--plain", v == ScoutPanel.Verdict.NoCheck);
        }
    }
}
