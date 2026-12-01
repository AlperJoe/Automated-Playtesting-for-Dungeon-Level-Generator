// Removes an old play session when the Playtester window is not open.
//
// The window writes the play session just before Play mode starts and removes
// it when Play mode ends. If Unity stopped in between (a crash, say), an old
// file could stay behind and be played the next time someone presses Play
// without the window. This small hook removes it in that case.

using Playtester.Runtime;
using UnityEditor;

namespace Playtester.Editor
{
    [InitializeOnLoad]
    static class PlaySessionCleanup
    {
        static PlaySessionCleanup()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.ExitingEditMode && !EditorWindow.HasOpenInstances<PlaytesterWindow>())
                    PlaySession.Delete();
            };
        }
    }
}
