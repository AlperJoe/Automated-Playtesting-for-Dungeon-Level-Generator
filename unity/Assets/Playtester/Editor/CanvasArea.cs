// Part 5 in Unity, the right side above the map: the actions (a new level,
// its ID or a ready-made file, Play) and one status line (the check results,
// or the hero's stats while playing). The Unity version of draw_actions and
// draw_status in src/ui/main.cpp. The map itself is MapView.

using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class CanvasArea
    {
        public static void BuildActions(PlaytesterWindow window, VisualElement row)
        {
            ToolState state = window.State;
            row.Clear();
            if (state.Source == LevelSourceMode.Generator)
            {
                row.Add(Widgets.MakeButton("Generate new level", window.NewLevel, "pt-button--primary",
                                           "Makes a new level with a new ID. The G key does the same."));
                row.Add(Widgets.Text("ID", "pt-actions__id"));
                var id = new LongField { value = state.Seed, isDelayed = true };
                id.tooltip = "Every level has an ID. Type an ID to get the same level back.";
                id.AddToClassList("pt-actions__seed");
                id.RegisterValueChangedCallback(e =>
                {
                    state.Seed = System.Math.Max(0, e.newValue);
                    window.ValuesChanged();
                });
                row.Add(id);
            }
            else
            {
                var files = new DropdownField { choices = new System.Collections.Generic.List<string>(state.Game.LevelFiles), index = state.File };
                files.tooltip = "A ready-made level. The checks still run on it.";
                files.AddToClassList("pt-actions__file");
                files.RegisterValueChangedCallback(e =>
                {
                    int i = state.Game.LevelFiles.IndexOf(e.newValue);
                    if (i < 0 || i == state.File) return;
                    state.File = i;
                    window.ValuesChanged();
                });
                row.Add(files);
            }

            row.Add(Widgets.Spacer());
            if (state.Playing)
            {
                row.Add(Widgets.MakeButton("Restart", window.StartPlay, "pt-button--play"));
                row.Add(Widgets.MakeButton("Stop", window.StopPlay, "pt-button--play"));
            }
            else
            {
                var play = Widgets.MakeButton("Play", window.StartPlay, "pt-button--primary",
                                              "Play this level yourself with the arrow keys or W, A, S, D.");
                play.AddToClassList("pt-button--play");
                play.SetEnabled(!state.Report.Level.Empty);
                row.Add(play);
            }
        }

        public static void BuildStatus(PlaytesterWindow window, VisualElement row)
        {
            ToolState state = window.State;
            row.Clear();
            if (state.Playing && state.Play != null)
            {
                BuildHud(state, row);
                return;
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

            if (state.Source == LevelSourceMode.File)
            {
                row.Add(Widgets.Text("A ready-made level, so counts do not change it.", "pt-status__note"));
            }
            else if (!state.Report.Level.Empty)
            {
                if (r.Passed)
                {
                    if (r.Tries > 1) row.Add(Widgets.Text("found on try " + r.Tries, "pt-status__note"));
                }
                else
                {
                    string tip = "";
                    foreach (CheckFailures f in r.Failures)
                        tip += f.Label + " failed in " + f.Count + " of " + r.Tries + " tries. " + f.Hint + "\n";
                    row.Add(Widgets.Chip("No level passed in " + r.TryLimit + " tries", Palette.Warn, false,
                                         tip + "The map shows the level of your ID."));
                }
            }
        }

        // While playing: an HP bar for each stat that has a maximum, the other
        // stats as numbers, the turn, and Won or Lost at the end.
        static void BuildHud(ToolState state, VisualElement row)
        {
            PlayState s = state.Play;
            GameDefinition game = state.Game;
            for (int i = 0; i < s.Stats.Count && i < game.Stats.Count; ++i)
            {
                bool isLimit = false;   // shown as the end of another stat's bar
                foreach (Stat other in game.Stats)
                    if (other.MaxStat == game.Stats[i].Id) isLimit = true;
                if (isLimit) continue;

                var stat = Widgets.Row("pt-hud__stat");
                stat.Add(Widgets.Text(game.Stats[i].Label, "pt-hud__label"));
                int max = game.StatIndex(game.Stats[i].MaxStat);
                if (max >= 0)
                {
                    float f = s.Stats[max] > 0 ? Mathf.Clamp01((float)s.Stats[i] / s.Stats[max]) : 0f;
                    var bar = new VisualElement();
                    bar.AddToClassList("pt-hud__bar");
                    var fill = new VisualElement();
                    fill.AddToClassList("pt-hud__fill");
                    fill.style.width = new Length(f * 100f, LengthUnit.Percent);
                    fill.style.backgroundColor = f > 0.5f ? Palette.Good : f > 0.25f ? Palette.Warn : Palette.Bad;
                    bar.Add(fill);
                    stat.Add(bar);
                    stat.Add(Widgets.Text(s.Stats[i] + " / " + s.Stats[max], "pt-hud__value"));
                }
                else
                {
                    stat.Add(Widgets.Text(s.Stats[i].ToString(), "pt-hud__number"));
                }
                row.Add(stat);
            }
            row.Add(Widgets.Text("Turn " + s.Turn, "pt-hud__label"));
            if (s.Result != PlayResult.Playing)
            {
                bool won = s.Result == PlayResult.Won;
                string last = state.Log.Count > 0 ? state.Log[state.Log.Count - 1].Text : "";
                row.Add(Widgets.Chip(won ? "Won" : "Lost", won ? Palette.Good : Palette.Bad, true, last));
            }
        }
    }
}
