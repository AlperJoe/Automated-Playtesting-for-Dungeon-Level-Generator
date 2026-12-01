// Part 5 in Unity, the tool's state without the screen: the games with the
// designer's values, the level on screen, and its check results. It is the
// Unity version of `struct App` in src/ui/main.cpp. The panels read it and
// call it; it never touches the screen itself.
//
// The level on screen is either a generated level (made from the designer's
// values and the level ID) or one of the game's original levels, which is
// fixed. Playing a level happens in Unity's Game view, not here.

using System;
using System.Collections.Generic;
using System.IO;
using Playtester.Core;
using Playtester.Core.Games;
using UnityEngine;

namespace Playtester.Editor
{
    // Where the level on screen comes from. The window keeps this across
    // reloads as a number, so the order of the names must not change.
    public enum LevelSourceMode { Generator, File }

    public class ToolState : IDisposable
    {
        public List<GameDefinition> Games = new List<GameDefinition>();      // with the designer's values
        public List<GameDefinition> Defaults = new List<GameDefinition>();   // as the programmer wrote them
        public int GameIndex;
        public LevelSourceMode Source = LevelSourceMode.Generator;
        public int File;                                              // the original level shown, when Source is File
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

        DateTime scriptTime;
        Dictionary<string, Param> defaultsByPath;
        int defaultsGame = -1;

        public GameDefinition Game => Games[GameIndex];
        public GameDefinition Default => Defaults[GameIndex];

        // True while one of the game's original levels is on screen. It is
        // fixed, so the values that feed the generator do not change it.
        public bool ShowingOriginal => Source == LevelSourceMode.File && Game.LevelFiles.Count > 0;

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
            GameIndex = Mathf.Clamp(index, 0, Games.Count - 1);
            if (Game.LevelFiles.Count == 0) Source = LevelSourceMode.Generator;
            File = Mathf.Clamp(File, 0, Math.Max(0, Game.LevelFiles.Count - 1));
            LoadScript();
            Generate();
        }

        // Every value of the current game back to the programmer's.
        public void ResetValues()
        {
            Games[GameIndex] = Default.Clone();
        }

        // Only this object's values back to the programmer's.
        public void ResetObject(ObjectDef o)
        {
            ObjectDef d = Default.FindObject(o.Id);
            if (d == null) return;
            CopyValues(d.Properties, o.Properties);
            CopyValues(d.Placement, o.Placement);
        }

        static void CopyValues(List<Param> from, List<Param> to)
        {
            for (int i = 0; i < from.Count && i < to.Count; ++i)
            {
                if (!to[i].Editable) continue;
                to[i].Value = from[i].Value;
                to[i].Random = from[i].Random;
                to[i].Lo = from[i].Lo;
                to[i].Hi = from[i].Hi;
            }
        }

        // True when the designer changed this value from the programmer's.
        public bool IsChanged(string path, Param p)
        {
            if (p == null || !p.Editable) return false;
            if (defaultsByPath == null || defaultsGame != GameIndex)
            {
                defaultsByPath = DesignerValues.ByPath(Default);
                defaultsGame = GameIndex;
            }
            return defaultsByPath.TryGetValue(path, out Param d) && !DesignerValues.SameValue(p, d);
        }

        // True when any of this object's values was changed.
        public bool IsChanged(ObjectDef o)
        {
            foreach (List<Param> list in new[] { o.Properties, o.Placement })
                foreach (Param p in list)
                    if (IsChanged(DesignerValues.ObjectPath(o, p), p)) return true;
            return false;
        }

        // True when this value only feeds the generator and an original level
        // is on screen, so changing it does not change what the designer sees.
        public bool IsFaded(Param p)
        {
            if (!ShowingOriginal || p == null) return false;
            return !string.IsNullOrEmpty(p.GeneratorParam) || p == Game.Generator.TryLimit;
        }

        public void LoadScript()
        {
            if (!GeneratorSource.BridgeAvailable(out BridgeProblem)) return;
            if (Generator == null) Generator = new GeneratorSource();
            Generator.Load(ScriptPath);
            scriptTime = System.IO.File.Exists(ScriptPath) ? System.IO.File.GetLastWriteTimeUtc(ScriptPath) : default;
        }

        // Makes the level on screen again from the current values.
        public void Generate()
        {
            FileError = "";
            if (!ShowingOriginal)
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
