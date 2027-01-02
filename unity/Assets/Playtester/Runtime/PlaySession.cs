// The hand-over from the editor window to the game: what to play.
//
// When the designer presses Unity's Play button, Unity reloads all scripts
// and forgets everything the window had in memory. So just before that, the
// window writes the level on screen (or, in Roguelite, every level of the
// run) and the designer's values into a small file in the project's Library
// folder, and the game reads it when it starts. The Library folder is
// Unity's own and is never committed.

using System;
using System.Collections.Generic;
using System.IO;
using Playtester.Core;
using Playtester.Core.Games;
using UnityEngine;

namespace Playtester.Runtime
{
    // The designer's values for one game, in a form JsonUtility can write.
    // The window keeps this across script reloads.
    [Serializable]
    public class ValueSet
    {
        public string GameId = "";
        public ValueEntry[] Entries = new ValueEntry[0];

        public static string ToJson(GameDefinition game)
        {
            var set = new ValueSet { GameId = game.Id, Entries = DesignerValues.Capture(game).ToArray() };
            return JsonUtility.ToJson(set);
        }

        // Puts saved values onto the game when they belong to it. Returns
        // false when there was nothing to apply.
        public static bool Apply(GameDefinition game, string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            ValueSet set;
            try { set = JsonUtility.FromJson<ValueSet>(json); }
            catch (ArgumentException) { return false; }
            if (set == null || set.GameId != game.Id) return false;
            DesignerValues.Apply(game, set.Entries);
            return true;
        }
    }

    // One level to play: its seed (the game's dice start from it) and its tiles.
    [Serializable]
    public class SessionLevel
    {
        public long Seed;
        public int Width, Height;
        public int[] Ground = new int[0]; // object index per tile, row by row, or -1
        public int[] Thing = new int[0];
        // The amounts the level fixes (Level.Amounts): a level the guided
        // change loop changed keeps its monsters' damage in play mode too.
        public FixedAmount[] Amounts = new FixedAmount[0];

        public static SessionLevel From(Level level, ulong seed)
        {
            return new SessionLevel
            {
                Seed = (long)seed,
                Width = level.Width,
                Height = level.Height,
                Ground = (int[])level.Ground.Clone(),
                Thing = (int[])level.Thing.Clone(),
                Amounts = level.Amounts.ConvertAll(a => a.Clone()).ToArray(),
            };
        }
    }

    [Serializable]
    public class PlaySession
    {
        public string GameId = "";
        public bool Roguelite;            // false: one level; true: the levels of a run, in order
        public SessionLevel[] Levels = new SessionLevel[0];
        public ValueEntry[] Values = new ValueEntry[0];

        // <project>/Library/Playtester/PlaySession.json
        public static string FilePath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "Playtester", "PlaySession.json"));

        // Solo: one level.
        public static PlaySession From(GameDefinition game, Level level, ulong seed)
        {
            return new PlaySession
            {
                GameId = game.Id,
                Levels = new[] { SessionLevel.From(level, seed) },
                Values = DesignerValues.Capture(game).ToArray(),
            };
        }

        // Roguelite: every level of the run, in order.
        public static PlaySession FromRun(GameDefinition game, RunReport run)
        {
            var levels = new List<SessionLevel>();
            foreach (RunLevel l in run.Levels) levels.Add(SessionLevel.From(l.Report.Level, l.Report.Seed));
            return new PlaySession
            {
                GameId = game.Id,
                Roguelite = true,
                Levels = levels.ToArray(),
                Values = DesignerValues.Capture(game).ToArray(),
            };
        }

        public void Write()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, JsonUtility.ToJson(this));
        }

        // The session the window wrote, or null when there is none (or it
        // cannot be read).
        public static PlaySession Read()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                return JsonUtility.FromJson<PlaySession>(File.ReadAllText(FilePath));
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Vanguard: cannot read " + FilePath + ": " + e.Message);
                return null;
            }
        }

        public static void Delete()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
            }
            catch (IOException) { }
        }

        // The game with the designer's values, and the levels with their
        // seeds. On a problem `error` says what is wrong in words and the
        // result is false.
        public bool Rebuild(out GameDefinition game, out List<Level> levels, out List<long> seeds, out string error)
        {
            game = null;
            levels = new List<Level>();
            seeds = new List<long>();
            error = "";
            foreach (GameDefinition g in GameList.All())
                if (g.Id == GameId) game = g;
            if (game == null)
            {
                error = "The tool has no game with the id '" + GameId + "'.";
                return false;
            }
            DesignerValues.Apply(game, Values);
            if (Levels == null || Levels.Length == 0)
            {
                error = "The session file has no level.";
                game = null;
                return false;
            }
            foreach (SessionLevel l in Levels)
            {
                if (!ToLevel(game, l, out Level level, out error))
                {
                    game = null;
                    levels.Clear();
                    seeds.Clear();
                    return false;
                }
                levels.Add(level);
                seeds.Add(l.Seed);
            }
            return true;
        }

        static bool ToLevel(GameDefinition game, SessionLevel l, out Level level, out string error)
        {
            level = null;
            error = "";
            int n = l == null ? 0 : l.Width * l.Height;
            if (l == null || l.Width <= 0 || l.Height <= 0 || l.Ground == null || l.Thing == null ||
                l.Ground.Length != n || l.Thing.Length != n)
            {
                error = "A level in the session file is empty or broken.";
                return false;
            }
            var result = new Level();
            result.Resize(l.Width, l.Height);
            for (int i = 0; i < n; ++i)
            {
                if (l.Ground[i] >= game.Objects.Count || l.Thing[i] >= game.Objects.Count)
                {
                    error = "The level uses objects the game does not have. Generate it again in the window.";
                    return false;
                }
                result.Ground[i] = l.Ground[i] < 0 ? -1 : l.Ground[i];
                result.Thing[i] = l.Thing[i] < 0 ? -1 : l.Thing[i];
            }
            foreach (FixedAmount a in l.Amounts ?? new FixedAmount[0])
                if (a != null && a.Cell >= 0 && a.Cell < n) result.Amounts.Add(a.Clone());
            level = result;
            return true;
        }
    }
}
