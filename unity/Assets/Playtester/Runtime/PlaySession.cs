// The hand-over from the editor window to the game: what to play.
//
// When the designer presses Unity's Play button, Unity reloads all scripts
// and forgets everything the window had in memory. So just before that, the
// window writes the level on screen and the designer's values into a small
// file in the project's Library folder, and the game reads it when it
// starts. The Library folder is Unity's own and is never committed.

using System;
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

    [Serializable]
    public class PlaySession
    {
        public string GameId = "";
        public long Seed;                 // the seed that made the level; the game's dice start from it
        public int Width, Height;
        public int[] Ground = new int[0]; // object index per tile, row by row, or -1
        public int[] Thing = new int[0];
        public ValueEntry[] Values = new ValueEntry[0];

        // <project>/Library/Playtester/PlaySession.json
        public static string FilePath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "Playtester", "PlaySession.json"));

        public static PlaySession From(GameDefinition game, Level level, ulong seed)
        {
            return new PlaySession
            {
                GameId = game.Id,
                Seed = (long)seed,
                Width = level.Width,
                Height = level.Height,
                Ground = (int[])level.Ground.Clone(),
                Thing = (int[])level.Thing.Clone(),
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
                Debug.LogWarning("Playtester: cannot read " + FilePath + ": " + e.Message);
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

        // The game with the designer's values, and the level. On a problem
        // both are null and `error` says what is wrong in words.
        public bool Rebuild(out GameDefinition game, out Level level, out string error)
        {
            game = null;
            level = null;
            error = "";
            foreach (GameDefinition g in GameList.All())
                if (g.Id == GameId) game = g;
            if (game == null)
            {
                error = "The tool has no game with the id '" + GameId + "'.";
                return false;
            }
            DesignerValues.Apply(game, Values);

            int n = Width * Height;
            if (Width <= 0 || Height <= 0 || Ground == null || Thing == null || Ground.Length != n || Thing.Length != n)
            {
                error = "The level in the session file is empty or broken.";
                game = null;
                return false;
            }
            var result = new Level();
            result.Resize(Width, Height);
            for (int i = 0; i < n; ++i)
            {
                if (Ground[i] >= game.Objects.Count || Thing[i] >= game.Objects.Count)
                {
                    error = "The level uses objects the game does not have. Generate it again in the window.";
                    game = null;
                    return false;
                }
                result.Ground[i] = Ground[i] < 0 ? -1 : Ground[i];
                result.Thing[i] = Thing[i] < 0 ? -1 : Thing[i];
            }
            level = result;
            return true;
        }
    }
}
