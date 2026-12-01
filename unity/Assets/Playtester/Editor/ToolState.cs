// Part 5 in Unity, the tool's state without the screen: the games with the
// designer's values, the current level, its check results, and the play
// preview. It is the Unity version of `struct App` in src/ui/main.cpp. The
// panels read it and call it; it never touches the screen itself.

using System;
using System.Collections.Generic;
using System.IO;
using Playtester.Core;
using Playtester.Core.Games;
using UnityEngine;

namespace Playtester.Editor
{
    public enum LevelSourceMode { Generator, File }

    // A short text that rises from a tile and fades, for example "-11 HP".
    public class Popup
    {
        public int Cell;
        public string Text = "";
        public Color Color;
        public double Start;   // when it appeared, in editor seconds
    }

    public class ToolState : IDisposable
    {
        public List<GameDefinition> Games = new List<GameDefinition>();      // with the designer's values
        public List<GameDefinition> Defaults = new List<GameDefinition>();   // as the programmer wrote them
        public int GameIndex;
        public LevelSourceMode Source = LevelSourceMode.Generator;
        public int File;
        public long Seed = 42;
        public int Category = (int)Playtester.Core.Category.Threat;   // the most telling first view
        public HashSet<string> Open = new HashSet<string>();          // objects whose details are open

        public GeneratorSource Generator;
        public GenerationReport Report = new GenerationReport();
        public string FileError = "";
        public string BridgeProblem = "";

        // What the pointer is on, so the map can answer.
        public int HoverObject = -1;
        public string HoverCheck = "";

        // The play preview: the designer plays the current level by hand.
        public bool Playing;
        public PlayState Play;
        public List<PlayEvent> Log = new List<PlayEvent>();
        public List<Popup> Popups = new List<Popup>();

        DateTime scriptTime;

        public GameDefinition Game => Games[GameIndex];

        // The repository folder: the Unity project is its "unity" subfolder.
        public static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        public string ScriptPath => Path.Combine(RepoRoot, "scripts", Game.Generator.Script);
        public string LevelPath => Path.Combine(RepoRoot, "levels", Game.LevelDir, Game.LevelFiles[File]);

        public ToolState()
        {
            Games = GameList.All();
            foreach (var g in Games) Defaults.Add(g.Clone());
        }

        public void Dispose()
        {
            Generator?.Dispose();
            Generator = null;
        }

        public void SelectGame(int index)
        {
            GameIndex = index;
            if (Game.LevelFiles.Count == 0) Source = LevelSourceMode.Generator;
            File = 0;
            LoadScript();
            Generate();
        }

        public void ResetValues()
        {
            Games[GameIndex] = Defaults[GameIndex].Clone();
        }

        public void LoadScript()
        {
            if (!GeneratorSource.BridgeAvailable(out BridgeProblem)) return;
            if (Generator == null) Generator = new GeneratorSource();
            Generator.Load(ScriptPath);
            scriptTime = System.IO.File.Exists(ScriptPath) ? System.IO.File.GetLastWriteTimeUtc(ScriptPath) : default;
        }

        // Makes the level again from the current values. It also stops play,
        // because the level under the hero may have changed.
        public void Generate()
        {
            Playing = false;
            Popups.Clear();
            FileError = "";
            if (Source == LevelSourceMode.Generator)
            {
                if (Generator == null || !Generator.Ready)
                {
                    Report = new GenerationReport();
                    return;
                }
                Report = GenerationLoop.GenerateUntilPass(Game, Generator, (ulong)Math.Max(0, Seed));
                return;
            }
            LevelLoad load = LevelFile.Load(Game, LevelPath);
            FileError = load.Error;
            Report = GenerationLoop.CheckLevel(Game, load.Level);
        }

        // True when the script file changed since it was read; it is then read
        // again, so edits to the script show up without a reload button.
        public bool ScriptChanged()
        {
            if (Generator == null || !System.IO.File.Exists(ScriptPath)) return false;
            DateTime t = System.IO.File.GetLastWriteTimeUtc(ScriptPath);
            if (t == scriptTime) return false;
            LoadScript();
            return true;
        }

        public void StartPlay()
        {
            Play = Rules.Start(Game, Report.Level, Report.Seed);
            Log.Clear();
            Popups.Clear();
            Playing = true;
        }

        public void Move(Dir d, double now)
        {
            if (!Playing || Play == null) return;
            foreach (PlayEvent e in Rules.Step(Game, Report.Level, Play, d))
            {
                if (e.Stat >= 0 && e.Change != 0)
                {
                    Popups.Add(new Popup
                    {
                        Cell = e.Cell,
                        Text = (e.Change > 0 ? "+" : "") + e.Change + " " + Game.Stats[e.Stat].Label,
                        Color = e.Change < 0 ? Palette.Bad : Palette.Good,
                        Start = now,
                    });
                }
                Log.Add(e);
            }
            if (Log.Count > 50) Log.RemoveRange(0, Log.Count - 50);
        }

        public CheckResult ResultOf(string checkId)
        {
            foreach (CheckResult r in Report.Results)
                if (r.Id == checkId) return r;
            return null;
        }

        public CheckKind KindOf(string checkId)
        {
            foreach (Check c in Game.Goal.Checks)
                if (c.Id == checkId) return c.Kind;
            return CheckKind.Connectivity;
        }

        // Script errors, unknown params, file errors and warnings, as text.
        public string Problems(out string warnings)
        {
            string text = "";
            if (!string.IsNullOrEmpty(BridgeProblem))
                text += BridgeProblem + "\nRun build.cmd in the repository folder with Unity closed, then open Unity again.\n";
            if (Generator != null)
            {
                if (!string.IsNullOrEmpty(Generator.Error)) text += "Script error: " + Generator.Error + "\n";
                if (Generator.Ready)
                    foreach (string name in Generator.UnknownParams(Game))
                        text += "The script has no param '" + name + "'.\n";
            }
            if (!string.IsNullOrEmpty(FileError)) text += FileError + "\n";
            warnings = Generator != null && Generator.Ready ? Generator.Warnings : "";
            return text.TrimEnd('\n');
        }
    }
}
