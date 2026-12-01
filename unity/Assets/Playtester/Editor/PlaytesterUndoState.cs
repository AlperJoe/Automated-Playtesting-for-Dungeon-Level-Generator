// Part 5 in Unity, undo for the designer's values.
//
// Unity's Edit > Undo (Ctrl+Z) and Redo (Ctrl+Y, or Ctrl+Shift+Z) work on
// Unity objects. This small object holds the designer's values as text; the
// window records it before each change, so Unity's own undo steps through the
// values, and the window puts them back when Unity undoes or redoes a step.
// It is never saved to disk.

using UnityEngine;

namespace Playtester.Editor
{
    public class PlaytesterUndoState : ScriptableObject
    {
        public string Values = "";   // the designer's values as ValueSet JSON
    }
}
