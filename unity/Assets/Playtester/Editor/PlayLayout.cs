// What happens to Unity's windows around a game started with Vanguard open.
// While the game runs, the Game view fills the Unity window: it is maximized,
// the same as Shift+Space on its tab. A Vanguard docked in the Unity window is
// covered then, and a Vanguard in a window of its own closes for the game, so
// a small STOP window (StopWindow) appears in front. After Stop, the Game view
// goes back to its place, a closed Vanguard opens again with the view it had,
// and Vanguard fills the Unity window again.
//
// This is a static hook and not part of the window, because Unity closes the
// other docked windows while one is maximized and opens them again after it.
// A docked Vanguard is gone while the game runs, so it cannot put things back
// itself. The window calls Begin just before Play mode starts; a Play without
// Vanguard open leaves Unity's windows alone.
//
// A Game view that floats in its own window cannot be maximized, so it stays
// as it is, like Unity's own "Play Maximized" does.

using Playtester.Runtime;
using UnityEditor;
using UnityEngine;

namespace Playtester.Editor
{
    [InitializeOnLoad]
    static class PlayLayout
    {
        // Kept for the editor session, so they last through the script
        // reload that starts Play mode.
        const string ActiveKey = "Vanguard.PlayLayout.Active";
        const string DockedKey = "Vanguard.PlayLayout.VanguardDocked";
        const string MaximizedKey = "Vanguard.PlayLayout.GameViewMaximized";   // by us, so we restore it
        const string ClosedKey = "Vanguard.PlayLayout.VanguardClosed";         // it closed for the game

        static PlayLayout()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static void Begin(bool vanguardDocked, bool vanguardClosed = false)
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(DockedKey, vanguardDocked);
            SessionState.SetBool(ClosedKey, vanguardClosed);
            SessionState.SetBool(MaximizedKey, false);
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                // One update later, when Unity has finished showing the Game view.
                EditorApplication.delayCall += GameStarted;
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(ActiveKey, false);
                StopWindow.CloseAll();
                RestoreGameView();
                // A docked Vanguard was closed while the game ran and could not
                // remove the play session file, so it goes here too.
                PlaySession.Delete();
                // A Vanguard that closed for the game opens again.
                bool reopen = SessionState.GetBool(ClosedKey, false);
                SessionState.SetBool(ClosedKey, false);
                // One update later, when Unity has opened its windows again.
                EditorApplication.delayCall += () =>
                {
                    if (reopen) PlaytesterWindow.Open();
                    else FillVanguard();
                };
            }
        }

        static void GameStarted()
        {
            if (!EditorApplication.isPlaying) return;
            EditorWindow view = FindGameView();
            if (view == null) return;
            if (view.docked && !view.maximized)
            {
                view.maximized = true;
                SessionState.SetBool(MaximizedKey, true);
            }
            // The full Game view covers a docked Vanguard, and a Vanguard in a
            // window of its own closed for the game: STOP gets its own window.
            if ((view.maximized && SessionState.GetBool(DockedKey, false)) || SessionState.GetBool(ClosedKey, false))
                StopWindow.Open();
        }

        // Only a Game view that we maximized is put back. One that Unity
        // maximized itself ("Play Maximized") is Unity's to put back.
        static void RestoreGameView()
        {
            if (!SessionState.GetBool(MaximizedKey, false)) return;
            SessionState.SetBool(MaximizedKey, false);
            EditorWindow view = FindGameView();
            if (view != null && view.maximized) view.maximized = false;
        }

        static void FillVanguard()
        {
            foreach (PlaytesterWindow window in Resources.FindObjectsOfTypeAll<PlaytesterWindow>())
                window.FillScreen();
        }

        // Unity's Game view. Its class is internal to Unity, so it is found by
        // its name. When there are several, the focused one wins.
        static EditorWindow FindGameView()
        {
            System.Type type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (type == null)
            {
                foreach (System.Reflection.Assembly assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    type = assembly.GetType("UnityEditor.GameView");
                    if (type != null) break;
                }
            }
            if (type == null) return null;
            EditorWindow focused = EditorWindow.focusedWindow;
            if (focused != null && type.IsInstanceOfType(focused)) return focused;
            Object[] views = Resources.FindObjectsOfTypeAll(type);
            return views.Length > 0 ? views[0] as EditorWindow : null;
        }
    }
}
