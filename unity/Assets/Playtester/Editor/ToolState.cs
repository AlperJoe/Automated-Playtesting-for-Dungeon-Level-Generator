// Part 5 in Unity, the tool's state without the screen: the games with the
// designer's values, the level (or run of levels) on screen, and what the
// checks and the solver found. It is the Unity version of `struct App` in
// src/ui/main.cpp. The panels read it and call it; it never touches the
// screen itself.
//
// Two modes. Solo (One level) shows one generated level. Roguelite shows a run
// of 10 generated levels that are played one after another, with the HP
// carried from level to level; the map shows one level of the run at a time.
// Playing happens in Unity's Game view, not here.
//
// The screen has pages on the right (choose the expedition, pick the player
// on the square for One level, then the level) and two tabs on the left (the
// game's elements, and the Vanguard: the Scout and the agents, with their
// report on the level).
//
// The agents: each active persona plays the level on the map once, with the
// damage counted the way the Scout counts it (ScoutMode), when the screen
// first asks (AgentGames). The Scout's way is played as a game too
// (ScoutGame), so his report can say what he takes on the way.
//
// The fight scale: the killer's report on the Vanguard tab can show any
// player on the game's first spectrum (MiniDungeons: from the coward at 0 to
// the killer at 100). Every spectrum works the same way: the treasure scale is
// on the hunter's report. The player at a scale's point plays the level the
// same way as the agents (ScaleGame).

using System;
using System.Collections.Generic;
using System.IO;
using Playtester.Core;
using Playtester.Core.Games;
using UnityEngine;

namespace Playtester.Editor
{
    // The window keeps this across reloads as a number, so the order of the
    // names must not change.
    public enum ToolMode { Solo, Roguelite }

    // The left panel's two tabs. Scout is the Vanguard tab: the Scout and
    // the agents.
    public enum LeftTab { Elements, Scout }

    // The right side's pages: choosing the expedition (One level or
    // Roguelite), the level made for it, and, for One level, picking the
    // player on the square before the level is made (SquarePage). The window
    // keeps the page as a number, so new pages go at the end.
    public enum ToolPage { Expedition, Level, Square }

    public class ToolState : IDisposable
    {
        public List<GameDefinition> Games = new List<GameDefinition>();      // with the designer's values
        public List<GameDefinition> Defaults = new List<GameDefinition>();   // as the programmer wrote them
        public int GameIndex;
        public ToolMode Mode = ToolMode.Solo;
        public long Seed = 42;                                        // the level ID (Solo) or the run ID (Roguelite)
        public LeftTab Tab = LeftTab.Elements;
        public ToolPage Page = ToolPage.Expedition;
        public int OpenCategory = -1;                                 // the element card that is open, or -1
        public HashSet<string> Open = new HashSet<string>();          // the object whose details are open (one at most)

        public GeneratorSource Generator;
        public GenerationReport Report = new GenerationReport();     // the level on the map, with its checks
        public RunReport Run;                                         // Roguelite: the whole run, else null
        public int RunLevel;                                          // Roguelite: which level of the run is on the map
        public string BridgeProblem = "";

        // What the pointer is on, so the map can answer. HoverCheck is a
        // check's id, or ScoutPath for the Scout's way through the level on the
        // map (in Roguelite, through this floor with the HP carried in).
        public const string ScoutPath = "@scout";

        // HoverCheck for an agent's way: this, then the persona's id.
        public const string AgentPathPrefix = "@agent:";

        // Who the Vanguard tab shows: 0 is the Scout, 1 and on are the
        // active personas in order (Game.ActivePersonas()).
        public int Member;

        // How the Scout counts random amounts (monster damage) when he walks
        // the level: an index into Checks.SurvivalModes (random, best case,
        // average case, worst case). It is a way of looking at the level, so
        // changing it never makes a new level.
        public int ScoutMode;
        public RandomMode ScoutRandomMode => Checks.SurvivalModes[Mathf.Clamp(ScoutMode, 0, Checks.SurvivalModes.Length - 1)];

        // One Level: the Scout's walk through the level on the map, counted
        // with ScoutMode. Null when there is no level. (Roguelite keeps each
        // floor's walk in its RunLevel.)
        public SolverResult ScoutSolve;
        public int HoverObject = -1;
        public string HoverCheck = "";
        public bool RulesOpen;                                        // the rules for new levels are unfolded

        DateTime scriptTime;
        Dictionary<string, Param> defaultsByPath;
        int defaultsGame = -1;
        readonly Dictionary<string, OriginalsSummary> originals = new Dictionary<string, OriginalsSummary>();

        public GameDefinition Game => Games[GameIndex];
        public GameDefinition Default => Defaults[GameIndex];
        public bool Roguelite => Mode == ToolMode.Roguelite;

        // The repository folder: the Unity project is its "unity" subfolder.
        public static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        public string ScriptPath => Path.Combine(RepoRoot, "scripts", Game.Generator.Script);

        public ToolState()
        {
            Games = GameList.All();
            foreach (var g in Games)
            {
                // The table the square goal reads. Without it the goal cannot
                // be picked, and everything else works.
                string problem = PointTable.LoadFor(g, Path.Combine(RepoRoot, "levels"));
                if (problem.Length > 0) Debug.LogWarning(problem);
                Defaults.Add(g.Clone());
            }
        }

        public void Dispose()
        {
            Generator?.Dispose();
            Generator = null;
        }

        // Levels are made only on the level page; the expedition page has none.
        public void SelectGame(int index)
        {
            GameIndex = Mathf.Clamp(index, 0, Games.Count - 1);
            LoadScript();
            if (Page == ToolPage.Level) Generate();
            else ClearLevel();
        }

        public void ClearLevel()
        {
            Report = new GenerationReport();
            Run = null;
            ScoutSolve = null;
            Measured.Clear();
            agentGames.Clear();
            agentsLevel = null;
            scaleGames.Clear();
            squareGames.Clear();
            scoutGame = null;
            scoutGameOf = null;
        }

        // ── The agents ──────────────────────────────────────────────────────

        Level agentsLevel;
        ulong agentsSeed;
        int agentsMode = -1;
        readonly List<Playtrace> agentGames = new List<Playtrace>();

        // Each active persona's game on the level on the map (in Roguelite,
        // the floor on the map, from full HP), in the order of
        // Game.ActivePersonas(), with the damage counted like ScoutMode.
        // Played when first asked for and kept until the level or ScoutMode
        // changes. Empty when there is no level.
        public List<Playtrace> AgentGames()
        {
            if (Report.Level.Empty)
            {
                agentGames.Clear();
                agentsLevel = null;
                return agentGames;
            }
            List<Persona> personas = Game.ActivePersonas();
            if (agentsLevel == Report.Level && agentsSeed == Report.Seed && agentsMode == ScoutMode &&
                agentGames.Count == personas.Count)
                return agentGames;
            agentGames.Clear();
            foreach (Persona p in personas)
                agentGames.Add(Agents.Play(Game, Report.Level, Report.Seed, p, 1000, ScoutRandomMode));
            agentsLevel = Report.Level;
            agentsSeed = Report.Seed;
            agentsMode = ScoutMode;
            return agentGames;
        }

        // The game of the active persona with this id, or null.
        public Playtrace AgentGameOf(string personaId)
        {
            List<Persona> personas = Game.ActivePersonas();
            List<Playtrace> games = AgentGames();
            for (int i = 0; i < personas.Count && i < games.Count; ++i)
                if (personas[i].Id == personaId) return games[i];
            return null;
        }

        // ── The scales ──────────────────────────────────────────────────────

        // Where each scale on the Vanguard tab stands, from 0 to 100, by the
        // spectrum's id. A scale that is not here stands at 100, so the report
        // shows the reference player at the top (the killer, the hunter).
        public readonly Dictionary<string, int> ScalePoints = new Dictionary<string, int>();

        public int PointOf(string spectrumId) => ScalePoints.TryGetValue(spectrumId, out int p) ? p : 100;

        // The points as text for the saved view state: "fight=75;treasure=100".
        public string ScalePointsText()
        {
            var parts = new List<string>();
            foreach (var kv in ScalePoints) parts.Add(kv.Key + "=" + kv.Value);
            return string.Join(";", parts);
        }

        public void ReadScalePoints(string text)
        {
            ScalePoints.Clear();
            if (string.IsNullOrEmpty(text)) return;
            foreach (string part in text.Split(';'))
            {
                string[] kv = part.Split('=');
                if (kv.Length == 2 && int.TryParse(kv[1], out int p)) ScalePoints[kv[0]] = p;
            }
        }

        // HoverCheck for the way of the player on a scale: this, then the
        // spectrum's id.
        public const string ScalePathPrefix = "@scale:";

        class ScaleCache
        {
            public Level Level;
            public ulong Seed;
            public int Mode = -1, Point = -1;
            public Playtrace Game;
        }

        readonly Dictionary<string, ScaleCache> scaleGames = new Dictionary<string, ScaleCache>();

        // The game of the player at the scale's point on the level on the
        // map, with the damage counted like ScoutMode. Played when first
        // asked for and kept until the level, ScoutMode or the point changes.
        // Null when there is no level or no such spectrum.
        public Playtrace ScaleGame(string spectrumId)
        {
            Spectrum scale = Game.FindSpectrum(spectrumId);
            if (Report.Level.Empty || scale == null) return null;
            int point = PointOf(spectrumId);
            if (scaleGames.TryGetValue(spectrumId, out ScaleCache c) && c.Game != null && c.Level == Report.Level &&
                c.Seed == Report.Seed && c.Mode == ScoutMode && c.Point == point)
                return c.Game;
            Persona p = scale.AtHandle(Game, point);
            if (p == null) return null;
            c = new ScaleCache
            {
                Game = Agents.Play(Game, Report.Level, Report.Seed, p, 1000, ScoutRandomMode),
                Level = Report.Level, Seed = Report.Seed, Mode = ScoutMode, Point = point,
            };
            scaleGames[spectrumId] = c;
            return c.Game;
        }

        // ── The player on the square ───────────────────────────────────────

        // HoverCheck for the way of a player on the square: this, then its
        // point ("80,80").
        public const string SquarePathPrefix = "@square:";

        class SquareCache
        {
            public Level Level;
            public ulong Seed;
            public int Mode = -1;
            public Playtrace Game;
        }

        readonly Dictionary<string, SquareCache> squareGames = new Dictionary<string, SquareCache>();

        // The game of the player at a point of the square on the level on the
        // map, played like the square check plays it (PointPlay.Player), with
        // the damage counted like ScoutMode. With RANDOM it is the very game
        // the check and the side card read. Kept until the level or ScoutMode
        // changes. Null when there is no level or no square.
        public Playtrace SquareGame(IList<double> handles)
        {
            if (Report.Level.Empty || handles == null || Game.Square == null) return null;
            string key = SquareKey(handles);
            if (squareGames.TryGetValue(key, out SquareCache c) && c.Game != null && c.Level == Report.Level &&
                c.Seed == Report.Seed && c.Mode == ScoutMode)
                return c.Game;
            Persona p = PointPlay.Player(Game, handles);
            if (p == null) return null;
            c = new SquareCache
            {
                Game = Agents.Play(Game, Report.Level, Report.Seed, p, 1000, ScoutRandomMode),
                Level = Report.Level, Seed = Report.Seed, Mode = ScoutMode,
            };
            squareGames[key] = c;
            return c.Game;
        }

        // "80,80" for the point (80, 80), and back.
        public static string SquareKey(IList<double> handles)
        {
            var parts = new List<string>();
            foreach (double h in handles) parts.Add(((int)Math.Round(h)).ToString(System.Globalization.CultureInfo.InvariantCulture));
            return string.Join(",", parts);
        }

        public static List<double> SquareHandles(string key)
        {
            var handles = new List<double>();
            foreach (string part in key.Split(','))
                if (int.TryParse(part, out int h)) handles.Add(h);
            return handles;
        }

        // The Scout's walk on the level on the map: in One Level the level, in
        // Roguelite this floor with the HP carried in. Null when there is none.
        public SolverResult ScoutWalk => Roguelite ? (CurrentRunLevel != null ? CurrentRunLevel.Solve : null) : ScoutSolve;

        SolverResult scoutGameOf;
        Playtrace scoutGame;

        // The Scout's way played as a game, with the damage he counted, so his
        // report can say what he takes on the way. Null when he has no way
        // out alive. (In Roguelite it starts from full HP; the HP he reports
        // is the solver's, with the HP carried in.)
        public Playtrace ScoutGame()
        {
            SolverResult walk = ScoutWalk;
            if (walk == null || !walk.Ran || !walk.Survivable || Report.Level.Empty) return null;
            if (walk == scoutGameOf && scoutGame != null) return scoutGame;
            scoutGame = Agents.Replay(Game, Report.Level, Report.Seed, walk.Path, ScoutRandomMode);
            scoutGameOf = walk;
            return scoutGame;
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

        // True when the designer changed any value of the game.
        public bool AnyChanged()
        {
            foreach (ObjectDef o in Game.Objects)
                if (IsChanged(o)) return true;
            foreach (Check c in Game.Goal.Checks)
                foreach (Param p in c.Settings)
                    if (IsChanged(DesignerValues.CheckPath(c, p), p)) return true;
            Param tries = Game.Generator.TryLimit;
            return IsChanged(DesignerValues.GeneratorPath(tries), tries);
        }

        // True when any of this object's values was changed.
        public bool IsChanged(ObjectDef o)
        {
            foreach (List<Param> list in new[] { o.Properties, o.Placement })
                foreach (Param p in list)
                    if (IsChanged(DesignerValues.ObjectPath(o, p), p)) return true;
            return false;
        }

        public void LoadScript()
        {
            if (!GeneratorSource.BridgeAvailable(out BridgeProblem)) return;
            if (Generator == null) Generator = new GeneratorSource();
            Generator.Load(ScriptPath);
            scriptTime = File.Exists(ScriptPath) ? File.GetLastWriteTimeUtc(ScriptPath) : default;
        }

        // True when a level is made and shown (the level page).
        public bool HasLevel => Page == ToolPage.Level && !Report.Level.Empty;

        // Makes the level (Solo) or the run (Roguelite) again from the
        // current values and ID.
        public void Generate()
        {
            if (Generator == null || !Generator.Ready)
            {
                ClearLevel();
                return;
            }
            ulong seed = (ulong)Math.Max(0, Seed);
            if (!Roguelite)
            {
                Run = null;
                // With a player on the square, the guided change loop changes
                // the closest level when no tried level fits (ChangeLoop). A
                // bar shows how far the search is, because it can take seconds.
                try
                {
                    Report = ChangeLoop.Generate(Game, Generator, seed,
                                                 (what, done) => UnityEditor.EditorUtility.DisplayProgressBar("Vanguard", what, done));
                }
                finally
                {
                    UnityEditor.EditorUtility.ClearProgressBar();
                }
                GenerationLoop.AddSideCard(Game, Report);   // what other players do on it, when the square goal is on
                MeasureOffOrders();
                Rescout();
                return;
            }
            Run = Runs.Make(Game, Generator, seed);
            Rescout();
            ShowRunLevel(RunLevel);
        }

        // Roguelite: puts one level of the run on the map.
        public void ShowRunLevel(int index)
        {
            if (Run == null || Run.Levels.Count == 0) return;
            RunLevel = Mathf.Clamp(index, 0, Run.Levels.Count - 1);
            Report = Run.Levels[RunLevel].Report;
            MeasureOffOrders();
        }

        // What the orders that are off would measure on the level on the
        // map, by check id. An order that is off does not throw a level away,
        // but the panel still shows its reading, and the Scout reports even
        // when the survival order is off.
        public readonly Dictionary<string, CheckResult> Measured = new Dictionary<string, CheckResult>();

        void MeasureOffOrders()
        {
            Measured.Clear();
            if (Report.Level.Empty) return;
            foreach (Check c in Game.Goal.Checks)
            {
                if (c.NeedsAgents) continue;
                CheckResult r = ResultOf(c.Id);
                if (r != null && r.Ran) continue;
                Measured[c.Id] = Checks.Measure(Game, Report.Level, c, Report.Seed);
            }
        }

        // The Scout walks the level again with ScoutMode, without making a new
        // level: in One Level the level on the map, in Roguelite every floor
        // of the run with the HP carried from floor to floor.
        public void Rescout()
        {
            ScoutSolve = null;
            if (Roguelite)
            {
                if (Run != null) Runs.Chain(Game, Run, ScoutRandomMode);
                return;
            }
            if (Report.Level.Empty) return;
            ScoutSolve = Solver.Solve(Game, Report.Level, null, ScoutRandomMode, Report.Seed);
        }

        // An order's reading on the level on the map: its result when it ran,
        // else what it measures while off. Null when there is none.
        public CheckResult Reading(string checkId)
        {
            CheckResult r = ResultOf(checkId);
            if (r != null && r.Ran) return r;
            return Measured.TryGetValue(checkId, out CheckResult m) && m.Ran ? m : null;
        }

        // Roguelite: the level of the run on the map, or null.
        public RunLevel CurrentRunLevel => Run != null && RunLevel < Run.Levels.Count ? Run.Levels[RunLevel] : null;

        // True when the script file changed since it was read; it is then read
        // again, so edits to the script show up without a reload button.
        public bool ScriptChanged()
        {
            if (Generator == null || !File.Exists(ScriptPath)) return false;
            DateTime t = File.GetLastWriteTimeUtc(ScriptPath);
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

        // The game's first survival check, or null.
        public Check SurvivalCheck
        {
            get
            {
                foreach (Check c in Game.Goal.Checks)
                    if (c.Kind == CheckKind.Survival && !c.NeedsAgents) return c;
                return null;
            }
        }

        // The Scout's reading of the level on the map: the survival check's
        // result, measured even when the order is off. Null when the game has
        // no survival check or the solver could not work on the level.
        public CheckResult SurvivalResult
        {
            get
            {
                Check c = SurvivalCheck;
                return c == null ? null : Reading(c.Id);
            }
        }

        // The survival check's setting for how random amounts are counted
        // (MiniDungeons calls it "Monster damage"), or null.
        public Param SurvivalSetting
        {
            get
            {
                Check c = SurvivalCheck;
                if (c == null) return null;
                foreach (Param p in c.Settings)
                    if (p.Id == "random" && p.Type == ParamType.Choice && p.Value >= 0 && p.Value < p.Options.Count)
                        return p;
                return null;
            }
        }

        // True when everything the Scout reports is fine: every check that
        // ran passed, and in Roguelite the run can be survived.
        public bool AllGood
        {
            get
            {
                if (!HasLevel || !Report.Passed) return false;
                return !Roguelite || (Run != null && Run.Survivable);
            }
        }

        // ── The original levels, for comparison ─────────────────────────────

        public class OriginalsSummary
        {
            public int Count;          // levels read
            public int Survivable;     // levels the hero can survive
            public float StatLeft;     // the main stat left at the exit, on average over the survivable ones
            public float Steps;        // steps of the solver's way, on average over the survivable ones
        }

        // The solver over the game's original levels, with the current
        // damage setting. Worked out once per setting and kept.
        public OriginalsSummary Originals()
        {
            if (Game.LevelFiles.Count == 0) return null;
            RandomMode mode = Checks.SurvivalMode(Game);
            string key = Game.Id + "/" + mode;
            if (originals.TryGetValue(key, out OriginalsSummary known)) return known;

            var sum = new OriginalsSummary();
            float stat = 0, steps = 0;
            for (int i = 0; i < Game.LevelFiles.Count; ++i)
            {
                LevelLoad load = LevelFile.Load(Game, Path.Combine(RepoRoot, "levels", Game.LevelDir, Game.LevelFiles[i]));
                if (!load.Ok) continue;
                ++sum.Count;
                // With rolled damage (Fate), original level i is played with seed i.
                SolverResult s = Solver.Solve(Game, load.Level, null, mode, (ulong)i);
                if (!s.Ran || !s.Survivable) continue;
                ++sum.Survivable;
                stat += s.StatLeft;
                steps += s.Steps;
            }
            if (sum.Survivable > 0)
            {
                sum.StatLeft = stat / sum.Survivable;
                sum.Steps = steps / sum.Survivable;
            }
            originals[key] = sum;
            return sum;
        }

        // Script errors, unknown params and warnings, as text.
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
            warnings = Generator != null && Generator.Ready ? Generator.Warnings : "";
            return text.TrimEnd('\n');
        }
    }
}
