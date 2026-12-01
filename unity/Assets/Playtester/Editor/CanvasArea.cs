// Part 5 in Unity, the right side above the map: one row of actions and one
// status line. The map itself is MapView.
//
// Actions: make a new level, see or type its level ID, open one of the game's
// original levels, and play the level on screen in Unity's Game view.
// Status: the check results as small labels, and a short note on what is on
// screen (an original level, how many tries the generator needed, or that
// the level is being played).

using System.Collections.Generic;
using System.IO;
using Playtester.Core;
using UnityEditor;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class CanvasArea
    {
        public static void BuildActions(PlaytesterWindow window, VisualElement row)
        {
            ToolState state = window.State;
            Binder binder = window.ActionBinder;
            binder.Clear();
            row.Clear();

            row.Add(Widgets.MakeButton("Generate new level", window.NewLevel, "pt-button--primary",
                                       "Makes a new level with a new level ID. Shortcut: G."));

            var idBox = Widgets.Row("pt-actions__id-box");
            if (state.ShowingOriginal) idBox.AddToClassList("pt-faded");
            idBox.Add(Widgets.Text("Level ID", "pt-actions__id"));
            var id = new LongField { value = state.Seed, isDelayed = true };
            id.tooltip = "Every generated level has an ID. Type an ID to get the same level back.";
            id.AddToClassList("pt-actions__seed");
            id.RegisterValueChangedCallback(e => window.SeedChanged(e.newValue));
            binder.Add(() => id.SetValueWithoutNotify(state.Seed));
            idBox.Add(id);
            row.Add(idBox);

            if (state.Game.LevelFiles.Count > 0)
            {
                var choices = new List<string> { "Choose an original level" };
                foreach (string file in state.Game.LevelFiles) choices.Add(Path.GetFileNameWithoutExtension(file));
                var originals = new DropdownField { choices = choices, index = state.ShowingOriginal ? state.File + 1 : 0 };
                originals.tooltip = "The game's original levels. They are fixed, and the checks still run on them.";
                originals.AddToClassList("pt-actions__originals");
                originals.RegisterValueChangedCallback(e =>
                {
                    int i = choices.IndexOf(e.newValue);
                    if (i <= 0) window.ShowGenerated();
                    else window.ShowOriginal(i - 1);
                });
                row.Add(originals);
            }

            row.Add(Widgets.Spacer());
            if (EditorApplication.isPlaying)
            {
                row.Add(Widgets.MakeButton("Stop", window.StopPlaying, "pt-button--stop",
                                           "Stops playing and comes back to the tool."));
            }
            else
            {
                var play = Widgets.MakeButton("Play", window.Play, "pt-button--primary",
                                              "Plays this level in Unity's Game view, with the arrow keys or W, A, S, D.");
                play.AddToClassList("pt-button--play");
                play.SetEnabled(!state.Report.Level.Empty);
                row.Add(play);
            }
        }

        public static void BuildStatus(PlaytesterWindow window, VisualElement row)
        {
            ToolState state = window.State;
            row.Clear();

            if (EditorApplication.isPlaying)
            {
                var playing = Widgets.Row("pt-status__playing");
                playing.Add(Widgets.Dot(Palette.Good, true, 7f));
                playing.Add(Widgets.Text("Playing in the Game view.", "pt-status__playing-text"));
                row.Add(playing);
            }

            GenerationReport r = state.Report;
            foreach (CheckResult res in r.Results)
            {
                if (!res.Ran) continue;
                string text = res.Label;
                CheckKind kind = state.KindOf(res.Id);
                if (kind == CheckKind.Distance && res.Value >= 0) text += ": " + res.Value + " steps";
                if (kind == CheckKind.ThreatsOnWay && res.Value >= 0) text += ": " + res.Value;
                string tip = res.Reason;
                if (!res.Passed)
                    foreach (Check c in state.Game.Goal.Checks)
                        if (c.Id == res.Id && !string.IsNullOrEmpty(c.Hint)) tip += "\n" + c.Hint;
                var chip = Widgets.Chip(text, res.Passed ? Palette.Good : Palette.Bad, true, tip);
                string id = res.Id;
                chip.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(id));
                chip.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));
                row.Add(chip);
            }

            if (state.ShowingOriginal)
            {
                row.Add(Widgets.Text("Original level: it is fixed, and the checks still run on it.", "pt-status__note"));
            }
            else if (!r.Level.Empty)
            {
                if (r.Passed)
                {
                    if (r.Tries > 1) row.Add(Widgets.Text("made in " + r.Tries + " tries", "pt-status__note"));
                }
                else
                {
                    string tip = "";
                    foreach (CheckFailures f in r.Failures)
                        tip += f.Label + " failed in " + f.Count + " of " + r.Tries + " tries. " + f.Hint + "\n";
                    row.Add(Widgets.Chip("No level passed the checks in " + r.TryLimit + " tries", Palette.Warn, false,
                                         tip + "The map shows the level of this ID."));
                }
            }
        }
    }
}
