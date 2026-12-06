// The game inside the Vanguard window. The big PLAY on the level page opens
// it: the left panel and the page go away, and the window becomes a game
// screen. It plays the same game as Unity's Game view, because both use
// PlayRun and Rules from the core: the arrow keys or W, A, S, D move the
// hero, the level's seed rolls the dice, and a Roguelite run goes through
// its levels with the stats carried from one to the next.
//
// The map (MapView) fills the screen right of the HUD: the hero slides from
// tile to tile, a taken thing pops away, and "-8 HP" rises from the tile.
// The board is square, so the HUD is one column on its left: the game, the
// level's name and, large, which level it is (in Roguelite "3 OF 10"), then
// the hero's stats with HP as a bar, the turn, and QUIT at the bottom. A
// line of keys is at the bottom of the screen. The board has no red shadow
// here, so nothing but the board draws the eye. When the play-through ends, a
// big stamp says how it went (WON, DIED, RUN COMPLETE, RUN OVER) and two
// buttons of the same kind follow: BACK (to the level page) and PLAY AGAIN in
// green. QUIT goes away then, so only one button leads back. Esc goes back to
// the level page at any time.
//
// A member of the vanguard can play instead of the designer: WATCH on the
// Vanguard tab gives this screen a pilot, an agent that chooses its moves or
// the Scout walking his way (IPilot). The pilot makes every move, one step
// every AgentStepMs, with the same rules and the damage counted like the
// damage buttons. The tiles it has walked stay on the board as small dots,
// like a way on the level page. The HUD shows who plays with a small
// portrait, Space pauses, and the keys that move the hero do nothing.
//
// Nothing here knows a particular game: the names, the stats and the
// pictures come from the game definition.

using System.Collections.Generic;
using Playtester.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public class GameScreen
    {
        // In a run, a cleared level stays on screen this long before the next one.
        const long NextLevelMs = 900;
        const double PopupSeconds = 1.2;
        const double VanishSeconds = 0.3;
        const long AgentStepMs = 180;   // an agent's pace: one step this often
        static readonly Color Hurt = new Color32(229, 83, 75, 255);   // a lighter red, easy to read on the map

        readonly PlaytesterWindow window;
        readonly PlayRun play;
        readonly IPilot pilot;          // who plays, or null when the designer plays
        readonly ScoutPanel.Member who; // the pilot's name and portrait
        readonly MapMarks marks = new MapMarks();
        readonly List<Popup> popups = new List<Popup>();
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>();   // one press, one step
        readonly List<int> trail = new List<int>();                // the pilot's tiles so far, the start included

        VisualElement holder, boardHolder, stats, endLayer, buttons;
        Label levelName, levelTag, stamp, endLine;
        Button quit;
        MapView board;
        bool waitingForNext;   // a run level was cleared; the next one comes soon
        bool closed;
        bool paused;           // the agent waits (Space)
        bool stuck;            // the agent found nowhere to go
        IVisualElementScheduledItem ticker;

        public GameScreen(PlaytesterWindow window, PlayRun play, IPilot pilot = null, ScoutPanel.Member who = null)
        {
            this.window = window;
            this.play = play;
            this.pilot = pilot;
            this.who = who;
        }

        // For Tools > Vanguard Screenshots: how many turns the play-through
        // has taken, and a pause like Space.
        public int Turn => play.State.Turn;
        public void Pause() => paused = true;

        // Builds the screen into `holder`, with the first level on the board.
        public void Build(VisualElement holder)
        {
            this.holder = holder;
            holder.Clear();

            // The board is square, so the HUD is one column on its left: the
            // game, the level, the stats and QUIT. The board gets all the rest.
            var middle = Widgets.Row("vg-ingame__middle");

            var leftSide = new VisualElement();
            leftSide.AddToClassList("vg-ingame__side");
            leftSide.AddToClassList("vg-ingame__side--left");
            leftSide.Add(Theme.Text(play.Game.Name.ToUpperInvariant(), "vg-stencil-bold", "vg-ingame__game-name"));
            levelName = Theme.Text("", "vg-stencil", "vg-ingame__level-name");
            leftSide.Add(levelName);
            var floor = new VisualElement();
            floor.AddToClassList("vg-ingame__floor");
            floor.Add(Theme.Text("LEVEL", "vg-heavy", "vg-ingame__floor-label"));
            levelTag = Theme.Text("", "vg-stencil", "vg-ingame__floor-value");
            floor.Add(levelTag);
            leftSide.Add(floor);
            if (pilot != null && who != null)
            {
                // Who is playing: a small portrait, the name, and what it wants.
                var block = new VisualElement { tooltip = who.Motto };
                block.AddToClassList("vg-ingame__floor");
                block.Add(Theme.Text(who.Rank, "vg-heavy", "vg-ingame__floor-label"));
                var row = Widgets.Row("vg-ingame__who");
                var face = Theme.Picture(who.Portrait, 54, 64, "vg-ingame__portrait");
                face.Add(Theme.Halftone("halftone-portrait", 4));
                row.Add(face);
                row.Add(Theme.Text(who.Name, "vg-stencil", "vg-ingame__agent-name"));
                block.Add(row);
                block.Add(Theme.Text(who.Motto.Replace("\n", " "), "vg-body", "vg-ingame__agent-wants"));
                leftSide.Add(block);
            }
            stats = new VisualElement();
            stats.AddToClassList("vg-ingame__stats");
            leftSide.Add(stats);
            leftSide.Add(Widgets.Spacer());
            quit = Widgets.MakeButton("QUIT", window.LeaveGame, "vg-ingame__leave", "Back to the level page.");
            quit.AddToClassList("vg-stencil-bold");
            quit.focusable = false;   // the arrow keys stay with the game
            leftSide.Add(quit);
            middle.Add(leftSide);

            // The board, with the end of the game on top of it.
            boardHolder = new VisualElement();
            boardHolder.AddToClassList("vg-ingame__board");
            board = new MapView { Shadow = false };   // only the board, no red shadow
            boardHolder.Add(board);
            boardHolder.Add(BuildEnd());
            middle.Add(boardHolder);
            holder.Add(middle);

            holder.Add(Theme.Text(pilot != null
                                      ? (who != null ? who.Short.Substring(0, 1) + who.Short.Substring(1).ToLowerInvariant() : "The agent")
                                        + " plays.   Space pauses.   R restarts.   Esc quits."
                                      : "Arrow keys or W, A, S, D move.   R restarts.   Esc quits.",
                                  null, "vg-ingame__help"));

            ShowLevel();
            if (pilot != null) ticker = holder.schedule.Execute(AgentStep).Every(AgentStepMs);
        }

        // The stamp, a line under it and the two buttons. Hidden while playing.
        VisualElement BuildEnd()
        {
            endLayer = new VisualElement();
            endLayer.AddToClassList("vg-ingame__end");
            stamp = Theme.Text("", "vg-stencil", "vg-ingame__stamp");
            endLayer.Add(stamp);
            endLine = Theme.Text("", null, "vg-ingame__end-line");
            endLayer.Add(endLine);

            buttons = Widgets.Row("vg-ingame__buttons");
            buttons.Add(EndButton("BACK", "Back to the level page.", window.LeaveGame, "vg-ingame__main--back"));
            buttons.Add(EndButton(pilot != null ? "WATCH AGAIN" : "PLAY AGAIN",
                                  pilot != null ? "Plays the level again, the same way."
                                  : play.Roguelite ? "Starts the run again." : "Plays the level again.",
                                  Restart, "vg-ingame__main--again"));
            endLayer.Add(buttons);

            endLayer.style.display = DisplayStyle.None;
            return endLayer;
        }

        // A big button at the end: a printed block with a shadow, like the
        // posters. BACK and PLAY AGAIN are the same kind, in their own colours.
        VisualElement EndButton(string text, string tooltip, System.Action action, string className)
        {
            var wrap = new VisualElement();
            wrap.AddToClassList("vg-ingame__main-wrap");
            var shadow = new VisualElement { pickingMode = PickingMode.Ignore };
            shadow.AddToClassList("vg-shadow");
            wrap.Add(shadow);
            var face = new VisualElement { tooltip = tooltip };
            face.AddToClassList("vg-ingame__main");
            face.AddToClassList(className);
            face.Add(Theme.Halftone("halftone-ink", 7));
            face.Add(Theme.Text(text, "vg-stencil", "vg-ingame__main-text"));
            face.RegisterCallback<ClickEvent>(e => action());
            Widgets.Pressable(face, face, wrap);
            wrap.Add(face);
            return wrap;
        }

        // The window is leaving the game: a level waiting to come does not.
        public void Close()
        {
            closed = true;
            waitingForNext = false;
            ticker?.Pause();
        }

        // ── Keys ────────────────────────────────────────────────────────────

        // Returns true when the game used the key.
        public bool KeyDown(KeyCode key)
        {
            if (closed) return false;
            if (key == KeyCode.Escape)
            {
                window.LeaveGame();
                return true;
            }
            if (pilot != null)
            {
                // The agent moves the hero; the designer can pause or restart.
                if (key == KeyCode.Space)
                {
                    if (held.Add(key)) paused = !paused;
                    return true;
                }
                if (key == KeyCode.R)
                {
                    if (held.Add(key)) Restart();
                    return true;
                }
                return false;
            }
            Dir dir;
            switch (key)
            {
                case KeyCode.UpArrow: case KeyCode.W: dir = Dir.Up; break;
                case KeyCode.DownArrow: case KeyCode.S: dir = Dir.Down; break;
                case KeyCode.LeftArrow: case KeyCode.A: dir = Dir.Left; break;
                case KeyCode.RightArrow: case KeyCode.D: dir = Dir.Right; break;
                case KeyCode.R:
                    if (held.Add(key)) Restart();
                    return true;
                default:
                    return false;
            }
            // A held key repeats; like the Game view, one press is one step.
            if (held.Add(key) && !waitingForNext) Move(dir);
            return true;
        }

        public void KeyUp(KeyCode key)
        {
            held.Remove(key);
        }

        // A key held while the window lost focus never sends "up".
        public void ReleaseKeys()
        {
            held.Clear();
        }

        // ── Playing ─────────────────────────────────────────────────────────

        void Restart()
        {
            pilot?.Reset();
            stuck = false;
            paused = false;
            play.Restart();
            ShowLevel();
            Widgets.EnterSoftly(boardHolder);
        }

        // Puts the play-through's current level on the board.
        void ShowLevel()
        {
            waitingForNext = false;
            marks.Hero = play.State.Hero;
            marks.HeroFrom = -1;
            marks.Removed = play.State.Removed;
            marks.Vanishing.Clear();
            trail.Clear();
            if (pilot != null && play.State.Hero >= 0) trail.Add(play.State.Hero);
            marks.Path = trail;   // stays empty when the designer plays
            popups.Clear();
            board.Show(play.Game, play.Level, marks, popups);
            endLayer.style.display = DisplayStyle.None;
            quit.style.display = DisplayStyle.Flex;
            UpdateHud();
            if (play.Over) ShowEnd();   // a level without a start tile ends at once
        }

        // The agent's turn: it looks at the game and makes one move.
        void AgentStep()
        {
            if (closed || paused || stuck || waitingForNext || play.Over || play.LevelCleared) return;
            Dir? d = pilot.NextMove(play.Level, play.State);
            if (d == null)
            {
                stuck = true;
                ShowEnd();
                return;
            }
            Move(d.Value);
        }

        void Move(Dir d)
        {
            PlayState state = play.State;
            int before = state.Hero;
            var removedBefore = (bool[])state.Removed.Clone();
            List<PlayEvent> events = play.Move(d);
            if (state.Hero == before && events.Count == 0) return;   // a wall or the edge

            double now = EditorApplication.timeSinceStartup;
            marks.HeroFrom = before;
            marks.Hero = state.Hero;
            marks.HeroMoved = now;
            marks.Removed = state.Removed;
            if (pilot != null && state.Hero != before) trail.Add(state.Hero);

            // Things that were taken in this step pop away.
            marks.Vanishing.RemoveAll(v => now - v.Start > VanishSeconds);
            for (int i = 0; i < state.Removed.Length && i < removedBefore.Length; ++i)
                if (state.Removed[i] && !removedBefore[i] && play.Level.Thing[i] >= 0)
                    marks.Vanishing.Add(new Vanish { Cell = i, Object = play.Level.Thing[i], Start = now });

            // "-8 HP" rises from the tile where it happened.
            popups.RemoveAll(p => now - p.Start > PopupSeconds);
            foreach (PlayEvent e in events)
                if (e.Stat >= 0 && e.Stat < play.Game.Stats.Count && e.Change != 0 && e.Cell >= 0)
                    popups.Add(new Popup
                    {
                        Cell = e.Cell,
                        Text = (e.Change > 0 ? "+" : "") + e.Change + " " + play.Game.Stats[e.Stat].LabelFor(e.Change),
                        Color = e.Change < 0 ? Hurt : Theme.Alive,
                        Start = now,
                    });

            board.Show(play.Game, play.Level, marks, popups);
            UpdateHud();
            if (play.Over || play.LevelCleared) ShowEnd();
        }

        // ── HUD ─────────────────────────────────────────────────────────────

        void UpdateHud()
        {
            levelName.text = LevelNames.For(play.Seed).ToUpperInvariant();
            // In a run, which level of how many: the main thing to show. One
            // level shows its number, the one that makes it again.
            levelTag.text = play.Roguelite ? (play.LevelIndex + 1) + " OF " + play.LevelCount : "#" + play.Seed;
            levelTag.EnableInClassList("vg-ingame__floor-value--small", !play.Roguelite);

            // The stats with a bar (HP and its maximum) first, then the
            // others, then the turn.
            stats.Clear();
            GameDefinition game = play.Game;
            PlayState state = play.State;
            for (int pass = 0; pass < 2; ++pass)
                for (int i = 0; i < game.Stats.Count && i < state.Stats.Count; ++i)
                {
                    if (IsLimitOfAnother(i)) continue;   // shown as the end of another stat's bar
                    Stat stat = game.Stats[i];
                    int max = game.StatIndex(stat.MaxStat);
                    bool hasBar = max >= 0 && max < state.Stats.Count;
                    if (hasBar != (pass == 0)) continue;
                    var item = new VisualElement();
                    item.AddToClassList("vg-ingame__stat");
                    item.Add(Theme.Text(stat.Label.ToUpperInvariant(), "vg-heavy", "vg-ingame__stat-name"));
                    if (hasBar)
                    {
                        item.Add(Theme.Text(state.Stats[i] + " / " + state.Stats[max], "vg-stencil", "vg-ingame__stat-value"));
                        float f = state.Stats[max] > 0 ? Mathf.Clamp01((float)state.Stats[i] / state.Stats[max]) : 0f;
                        var bar = new VisualElement();
                        bar.AddToClassList("vg-ingame__bar");
                        var fill = new VisualElement();
                        fill.AddToClassList("vg-ingame__bar-fill");
                        fill.style.width = Length.Percent(f * 100f);
                        fill.style.backgroundColor = f > 0.5f ? Theme.Alive : f > 0.25f ? Theme.Brass : Theme.Blood;
                        bar.Add(fill);
                        item.Add(bar);
                    }
                    else
                    {
                        item.Add(Theme.Text(state.Stats[i].ToString(), "vg-stencil", "vg-ingame__stat-value"));
                    }
                    stats.Add(item);
                }
            var turn = new VisualElement();
            turn.AddToClassList("vg-ingame__stat");
            turn.Add(Theme.Text("TURN", "vg-heavy", "vg-ingame__stat-name"));
            turn.Add(Theme.Text(state.Turn.ToString(), "vg-stencil", "vg-ingame__stat-value"));
            stats.Add(turn);
            Theme.ApplyFonts(window.rootVisualElement, stats);
        }

        // A stat that is the upper limit of another (MAX HP for HP) is shown
        // at the end of that stat's bar, not on its own.
        bool IsLimitOfAnother(int stat)
        {
            foreach (Stat s in play.Game.Stats)
                if (play.Game.StatIndex(s.MaxStat) == stat) return true;
            return false;
        }

        // ── The end ─────────────────────────────────────────────────────────

        void ShowEnd()
        {
            bool cleared = play.LevelCleared;
            bool won = play.State.Result == PlayResult.Won;
            int k = play.LevelIndex + 1, n = play.LevelCount;
            if (stuck && !play.Over)
            {
                stamp.text = "STUCK";
                endLine.text = "It found nowhere to go.";
            }
            else if (cleared)
            {
                stamp.text = "LEVEL " + k + " CLEARED";
                endLine.text = "Level " + (k + 1) + " of " + n + " is next.";
            }
            else if (!play.Roguelite)
            {
                stamp.text = won ? "WON" : "DIED";
                endLine.text = play.EndText;
                if (pilot != null) endLine.text += " " + play.State.Turn + " steps.";
            }
            else
            {
                stamp.text = won ? "RUN COMPLETE" : "RUN OVER";
                endLine.text = won ? "All " + n + " levels cleared." : play.EndText + " Level " + k + " of " + n + ".";
            }
            stamp.EnableInClassList("vg-ingame__stamp--lost", !won || stuck);
            buttons.style.display = cleared ? DisplayStyle.None : DisplayStyle.Flex;
            // At the end BACK is the way back, so QUIT goes away.
            quit.style.display = cleared ? DisplayStyle.Flex : DisplayStyle.None;

            endLayer.style.display = DisplayStyle.Flex;
            Widgets.EnterSoftly(endLayer);
            Widgets.EnterSoftly(stamp, "vg-stamp--enter", "vg-stamp--from");
            Theme.ApplyFonts(window.rootVisualElement, endLayer);

            if (!cleared) return;
            // A run goes on: the next level comes in after a short look at this one.
            waitingForNext = true;
            holder.schedule.Execute(() =>
            {
                if (!waitingForNext || closed || !play.LevelCleared) return;
                play.NextLevel();
                ShowLevel();
                Widgets.EnterSoftly(boardHolder);
            }).StartingIn(NextLevelMs);
        }
    }
}
