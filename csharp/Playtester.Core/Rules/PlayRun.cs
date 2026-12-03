// Part 3, the rules: one play-through, of one level or of a Roguelite run.
//
// Rules plays one step on one level. A play-through also needs the order of
// the levels: in a run, clearing a level leads to the next one, with the
// stats carried over (the HP the hero has left, the treasures found), and
// dying ends the run. This class is that flow. The game in Unity's Game view
// and the game inside the Vanguard window both use it, so they play the same
// game, step by step, as the Scout counted it.
//
// It knows nothing about the screen. The screen asks it what to draw (the
// level, the state, which level of how many) and tells it the moves.

using System.Collections.Generic;

namespace Playtester.Core
{
    public class PlayRun
    {
        readonly List<Level> levels;
        readonly List<ulong> seeds;
        readonly bool roguelite;
        readonly PlaySettings settings;

        public GameDefinition Game { get; }
        public int LevelIndex { get; private set; }
        public Level Level { get; private set; }
        public PlayState State { get; private set; }

        // The win or lose condition that ended the level, in words
        // ("Reached the exit."), or "" while it is still being played.
        public string EndText { get; private set; } = "";

        // `levels` and `seeds` go together: the seed starts the level's dice.
        // With `roguelite` and more than one level, the levels are a run;
        // otherwise only the first level is played.
        // `settings` counts random amounts (null: rolled from the seed, like
        // the game); the tool can show a game with the best, middle or worst
        // damage this way.
        public PlayRun(GameDefinition game, IList<Level> levels, IList<ulong> seeds, bool roguelite,
                       PlaySettings settings = null)
        {
            Game = game;
            this.settings = settings;
            this.levels = new List<Level>(levels);
            this.seeds = new List<ulong>(seeds);
            this.roguelite = roguelite;
            Restart();
        }

        public int LevelCount => levels.Count;

        // The seed of the level being played. The level's name comes from it.
        public ulong Seed => LevelIndex < seeds.Count ? seeds[LevelIndex] : 0;
        public bool Roguelite => roguelite && levels.Count > 1;
        public bool HasNextLevel => Roguelite && LevelIndex + 1 < levels.Count;

        // The level was cleared and the run goes on: the screen shows that for
        // a moment and then calls NextLevel.
        public bool LevelCleared => State.Result == PlayResult.Won && HasNextLevel;

        // The play-through is over: the hero died, or cleared the last level.
        public bool Over => State.Result == PlayResult.Lost || (State.Result == PlayResult.Won && !HasNextLevel);
        public bool Won => Over && State.Result == PlayResult.Won;

        // From the first level, with the game's start values.
        public void Restart()
        {
            Load(0, null);
        }

        // The next level of the run, with the stats carried from this one.
        public void NextLevel()
        {
            if (!LevelCleared) return;
            Load(LevelIndex + 1, new List<int>(State.Stats));
        }

        // One move. Returns what happened; an empty list when the hero cannot
        // move that way or the level is over.
        public List<PlayEvent> Move(Dir d)
        {
            if (State.Result != PlayResult.Playing) return new List<PlayEvent>();
            List<PlayEvent> events = Rules.Step(Game, Level, State, d, settings);
            foreach (PlayEvent e in events)
                if (State.Result != PlayResult.Playing && e.Stat < 0) EndText = WithoutResult(e.Text);
            return events;
        }

        void Load(int index, List<int> carried)
        {
            LevelIndex = index;
            Level = levels[index];
            ulong seed = index < seeds.Count ? seeds[index] : 0;
            State = Rules.Start(Game, Level, seed);
            if (carried != null)
                for (int i = 0; i < State.Stats.Count && i < carried.Count; ++i) State.Stats[i] = carried[i];
            EndText = State.Result == PlayResult.Playing ? "" : "The level has no start tile.";
        }

        // Rules says "Won: reach the exit."; the screen says WON itself, so
        // only "Reach the exit." is kept.
        static string WithoutResult(string text)
        {
            foreach (string prefix in new[] { "Won: ", "Lost: " })
                if (text.StartsWith(prefix, System.StringComparison.Ordinal))
                {
                    string rest = text.Substring(prefix.Length);
                    return rest.Length > 0 ? char.ToUpperInvariant(rest[0]) + rest.Substring(1) : rest;
                }
            return text;
        }
    }
}
