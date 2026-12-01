// The small STOP window. While the game runs, the Game view fills the Unity
// window. A docked Vanguard is then covered (Unity even closes it until the
// Game view goes back), so this window shows the big red STOP instead. It is
// a utility window, and Unity keeps utility windows in front of its other
// windows, so STOP stays in reach. PlayLayout opens and closes it.
//
// Build makes the STOP screen itself; the floating Vanguard shows the same
// screen when it shrinks for the game. When the game ends, the screen says
// how (WON, DIED, RUN COMPLETE, RUN OVER), and STOP becomes BACK TO THE
// LEVEL: green after a win, red after a loss. It still stops the game, and
// the level page comes back.

using Playtester.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public class StopWindow : EditorWindow
    {
        const string StylePath = "Assets/Playtester/Editor/Vanguard.uss";
        static readonly Vector2 Size = new Vector2(380, 260);

        public static void Open()
        {
            CloseAll();
            var window = CreateInstance<StopWindow>();
            window.titleContent = new GUIContent("Vanguard");
            window.minSize = Size;
            window.ShowUtility();
            window.position = TopRight(Size);
        }

        public static void CloseAll()
        {
            foreach (StopWindow w in Resources.FindObjectsOfTypeAll<StopWindow>())
                w.Close();
        }

        // A place at the top right of the Unity window, out of the game's way.
        public static Rect TopRight(Vector2 size)
        {
            Rect main = EditorGUIUtility.GetMainWindowPosition();
            return new Rect(main.xMax - size.x - 24, main.y + 96, size.x, size.y);
        }

        void CreateGUI()
        {
            // A window left over from a game that ended while it was not
            // listening (Unity stopped, say) has nothing to stop: it goes.
            if (!EditorApplication.isPlaying)
            {
                EditorApplication.delayCall += () =>
                {
                    if (this != null) Close();
                };
                return;
            }
            VisualElement root = rootVisualElement;
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath);
            if (sheet != null) root.styleSheets.Add(sheet);
            root.AddToClassList("vg-root");
            VisualElement screen = Build("Stop brings Vanguard back at full size.");
            root.Add(screen);
            Theme.ApplyFonts(root, screen);
        }

        const string PlayingTitle = "PLAYING IN THE GAME VIEW";

        // The STOP screen: a short title, one huge red STOP that presses down
        // like the other buttons, and a note under it.
        public static VisualElement Build(string note)
        {
            var screen = new VisualElement();
            screen.AddToClassList("vg-playing");
            Label title = Theme.Text(PlayingTitle, "vg-heavy", "vg-playing__title");
            screen.Add(title);

            var wrap = new VisualElement();
            wrap.AddToClassList("vg-stop-wrap");
            var shadow = new VisualElement { pickingMode = PickingMode.Ignore };
            shadow.AddToClassList("vg-shadow");
            wrap.Add(shadow);
            var stop = new VisualElement { tooltip = "Stops the game and brings the tool back." };
            stop.AddToClassList("vg-stop");
            stop.Add(Theme.Halftone("halftone-ink", 7));
            Label stopText = Theme.Text("STOP", "vg-stencil", "vg-stop__text");
            stop.Add(stopText);
            stop.RegisterCallback<ClickEvent>(e =>
            {
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            });
            Widgets.Pressable(stop, stop, wrap);
            wrap.Add(stop);
            screen.Add(wrap);

            Label noteText = Theme.Text(note, null, "vg-playing__note");
            screen.Add(noteText);

            // The game tells whether it is over; a look five times a second is enough.
            screen.schedule.Execute(() => ShowResult(title, stop, stopText, noteText, note)).Every(200);
            return screen;
        }

        static void ShowResult(Label title, VisualElement stop, Label stopText, Label noteText, string note)
        {
            LevelGame game = EditorApplication.isPlaying ? LevelGame.Current : null;
            bool over = game != null && game.IsOver;
            bool won = over && game.IsWon;
            string result = !over ? PlayingTitle
                          : game.IsRun ? (won ? "RUN COMPLETE" : "RUN OVER")
                          : (won ? "WON" : "DIED");
            if (title.text == result) return;   // nothing changed
            title.text = result;
            title.EnableInClassList("vg-playing__title--won", won);
            title.EnableInClassList("vg-playing__title--lost", over && !won);
            stopText.text = over ? "BACK TO THE LEVEL" : "STOP";
            stopText.EnableInClassList("vg-stop__text--back", over);
            stop.EnableInClassList("vg-stop--won", won);
            stop.tooltip = over ? "Ends the game and shows the level." : "Stops the game and brings the tool back.";
            noteText.text = over ? "R in the game plays again." : note;
        }
    }
}
