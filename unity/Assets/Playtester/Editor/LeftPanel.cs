// Part 5 in Unity, the left panel of Vanguard: two big tabs. (The game's name
// and the way back to all games are on the expedition page.)
//
// GAME RULES (ElementsPanel) shows what the game is made of and its rules.
// VANGUARD (ScoutPanel) is the Scout and the agents, each with a report on
// the level on the right. The rules for new levels are under the posters on
// the expedition page (RulesPanel). The open tab sits on the panel's dark ink
// with a red line under it; the other one is a raised button. The Vanguard
// tab shows the face of the member that is open, and a small tag with the
// Scout's verdict ("Waiting for a level", "Survived", "Died"), so the answer
// shows even while the elements are open.
//
// Both tabs scroll only as a safety net for a small window, so their scroll
// bars stay hidden; the mouse wheel still scrolls.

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
            // The Scout's report; the scroll view is a safety net for a small
            // window.
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("vg-scout-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            content.Add(scroll);
            ScoutPanel.Build(window, scroll);   // it adds its own updates to the binder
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
            var tab = Tab(window, LeftTab.Elements, "What the game is: its parts and its rules.");
            var texts = new VisualElement();
            texts.AddToClassList("vg-tab__texts");
            texts.Add(Theme.Text("GAME RULES", "vg-stencil", "vg-tab__title"));
            texts.Add(Theme.Text("All game elements", null, "vg-tab__sub"));
            tab.Add(texts);
            return tab;
        }

        static VisualElement ScoutTab(PlaytesterWindow window)
        {
            ToolState state = window.State;
            var tab = Tab(window, LeftTab.Scout, "The Scout and the agents: how each of them does on this level.");
            tab.AddToClassList("vg-tab--scout");
            var members = ScoutPanel.Members(state.Game);
            string face = members[UnityEngine.Mathf.Clamp(state.Member, 0, members.Count - 1)].Portrait;
            tab.Add(Theme.Picture(face, 40, 48, "vg-tab__avatar"));
            var texts = new VisualElement();
            texts.AddToClassList("vg-tab__texts");
            texts.Add(Theme.Text("VANGUARD", "vg-stencil", "vg-tab__title"));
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
