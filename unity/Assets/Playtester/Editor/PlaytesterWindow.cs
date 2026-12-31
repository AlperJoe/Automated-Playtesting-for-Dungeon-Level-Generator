// Part 5 in Unity, the screen: Vanguard, a window inside the Unity editor.
// Open it with Tools > Vanguard.
//
// The window opens on the start screen (StartScreen), where the designer
// picks a game. The tool screen then shows that game in two halves.
//
// The left panel (LeftPanel) has two big tabs. GAME RULES (ElementsPanel)
// shows the game's five parts and their rules. VANGUARD (ScoutPanel) is the
// Scout and the agents: each reports on the level (alive or dead, HP at the
// exit, steps, what it took) with monster damage counted the way the designer
// picks, and WATCH lets it play the level inside the window. What the designer changes, the rules for new
// levels, sits under the posters on the expedition page (RulesPanel).
//
// The right side (Pages) has three pages. The first asks for the expedition:
// One level or Roguelite, as two posters. ONE LEVEL opens the square page
// (SquarePage), where the designer picks the player the level is made for and
// what it must pay; GENERATE there makes the level. ROGUELITE makes its run at
// once. The level page shows the level's name and number, the map, a big
// PLAY, a way back and, for a player on the square, its side card.
// Everything is drawn from the game definition, so a new game needs no
// change here.
//
// This file owns the window, its layout, the page flow, the keys and undo.
// The state is in ToolState, the parts of the screen are in the files named
// above and in MapView, the look is in Theme and Vanguard.uss.
// Tools > Vanguard Screenshots (Screenshots) takes the pictures for the
// README with a second window of this kind.
//
// Vanguard fills the Unity window when it opens and again after the game
// stops (FillScreen): a floating window takes the main window's place, a
// docked one is maximized.
//
// The big PLAY plays the level (or the run) inside this window: the window
// becomes a game screen (GameScreen) until the game ends or Esc is pressed,
// and then the level page comes back.
//
// The small PLAY IN UNITY starts Unity's Play mode instead. Just before Play
// mode starts, the window writes the level (or run) on screen and the
// designer's values into a play session file, and the game
// (Playtester.Runtime.LevelGame) reads it. While the game runs, the Game view
// fills the Unity window, and a small window at the top right holds one big
// red STOP: the floating Vanguard shrinks to it, and for a docked Vanguard a
// separate STOP window appears (PlayLayout, StopWindow). Both games use the
// same rules (PlayRun in the core).
//
// Two kinds of redraw. After a value change, only what depends on the values
// is updated in place (the map, the Scout, the markers), so a number field
// or a slider keeps the keyboard focus. The whole screen is built again only when its
// shape changes: another tab or page, a card opened or closed, Reset, Undo.

using System.Collections.Generic;
using System.IO;
using Playtester.Core;
using Playtester.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public class PlaytesterWindow : EditorWindow
    {
        const string StylePath = "Assets/Playtester/Editor/Vanguard.uss";

        static readonly Vector2 FullMinSize = new Vector2(1180, 740);
        static readonly Vector2 PlayingSize = new Vector2(380, 260);

        // A Vanguard in a window of its own closes while the game runs and
        // comes back after it. What it showed waits here in the meantime.
        const string ReopenKey = "Vanguard.ReopenView";

        [System.Serializable]
        class ViewState
        {
            public long seed;
            public int tab, page, openCategory, mode, runLevel, scoutMode, member, gameIndex;
            public string scalePoints = "";
            public List<string> openObjects = new List<string>();
            public string designerValues = "";
            public bool onStartScreen;
        }

        // How long a poster takes to rise before the level page appears, in
        // milliseconds. Vanguard.uss uses the same time for the rise, and the
        // banner then takes 0.12 s to land: under 0.3 s in all.
        const long RiseMs = 150;

        // Kept when Unity reloads scripts, which it also does when Play mode
        // starts. The designer's values are kept as JSON (see ValueSet).
        [SerializeField] long seed = 42;
        [SerializeField] int tab = (int)LeftTab.Elements;
        [SerializeField] int page = (int)ToolPage.Expedition;
        [SerializeField] int openCategory = -1;
        [SerializeField] List<string> openObjects = new List<string>();
        [SerializeField] string designerValues = "";
        [SerializeField] int mode = (int)ToolMode.Solo;
        [SerializeField] int runLevel;
        [SerializeField] int scoutMode;
        [SerializeField] int member;
        [SerializeField] string scalePoints = "";
        [SerializeField] int gameIndex;
        [SerializeField] bool shrunkForPlay;
        [SerializeField] bool onStartScreen = true;
        [SerializeField] PlaytesterUndoState undoState;

        public ToolState State { get; private set; }
        public Binder PanelBinder { get; } = new Binder();   // the controls in the left panel
        public Binder PageBinder { get; } = new Binder();    // the controls on the right page

        VisualElement start, tool, playing, gameRoot, almanacRoot, left, right;

        // On the square page, the VANGUARD tab's content: SquarePage puts the
        // picked player's card here. Null on other pages and on GAME RULES.
        public VisualElement CardHost { get; set; }
        bool almanacOpen;           // the almanac is on screen (AlmanacScreen)
        MapView map;                // on the level page, else null
        GameScreen game;            // the game inside the window, while it runs; not kept over a reload
        public GameScreen RunningGame => game;   // for Tools > Vanguard Screenshots
        bool refreshQueued;
        bool rising;                // a poster is on its way up; clicks wait
        bool bannerEnters;          // the next build of the level page lets the banner land
        bool generateKeyDown;       // G is held; one press makes one level

        // What the last build showed, so a part that changes comes in softly
        // (Widgets.EnterSoftly). After a script reload everything is new.
        int shownScreen = -1, shownPage = -1, shownTab = -1, shownCategory = -1;

        // True while the screen is built, when that part has just changed.
        public bool PageEnters { get; private set; }
        public bool TabEnters { get; private set; }
        public bool CardEnters { get; private set; }

        [MenuItem("Tools/Vanguard")]
        public static void Open()
        {
            var window = GetWindow<PlaytesterWindow>();
            window.titleContent = new GUIContent("Vanguard");
            window.minSize = FullMinSize;
            // One update later, when Unity has placed the window.
            EditorApplication.delayCall += () =>
            {
                if (window != null) window.FillScreen();
            };
        }

        // Vanguard takes the whole Unity window. A floating window takes the
        // main window's place and size. A docked window is maximized, the same
        // as Shift+Space on its tab, and Shift+Space gives the other windows
        // back.
        public void FillScreen()
        {
            minSize = FullMinSize;
            if (docked)
            {
                if (!maximized) maximized = true;
            }
            else
            {
                position = EditorGUIUtility.GetMainWindowPosition();
            }
        }

        void CreateGUI()
        {
            // Also here, not only in Open: a window that was already open
            // before an update keeps its old, smaller minimum size otherwise.
            // While it is shrunk for Play, it keeps the small size.
            minSize = EditorApplication.isPlaying && shrunkForPlay ? PlayingSize : FullMinSize;
            titleContent = new GUIContent("Vanguard");
            // Back after a game that it closed for: the same level and view.
            string saved = SessionState.GetString(ReopenKey, "");
            if (saved.Length > 0 && !EditorApplication.isPlaying)
            {
                SessionState.EraseString(ReopenKey);
                Restore(JsonUtility.FromJson<ViewState>(saved));
            }

            State?.Dispose();
            State = new ToolState
            {
                Seed = seed,
                Mode = (ToolMode)mode,
                RunLevel = runLevel,
                ScoutMode = scoutMode,
                Member = member,
                Tab = (LeftTab)tab,
                Page = (ToolPage)page,
                OpenCategory = openCategory,
            };
            State.ReadScalePoints(scalePoints);
            if (openObjects.Count > 0) State.Open.Add(openObjects[0]);   // one open row at a time
            // The designer's values from before the reload; each game takes only its own.
            foreach (GameDefinition g in State.Games) ValueSet.Apply(g, designerValues);

            VisualElement root = rootVisualElement;
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath);
            if (sheet != null) root.styleSheets.Add(sheet);
            else Debug.LogWarning("Vanguard: cannot find " + StylePath + ", the window has no styles.");
            root.AddToClassList("vg-root");
            root.focusable = true;
            root.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            root.RegisterCallback<KeyUpEvent>(OnKeyUp, TrickleDown.TrickleDown);

            start = new VisualElement();
            start.AddToClassList("vg-start");
            root.Add(start);

            tool = new VisualElement();
            tool.AddToClassList("vg-tool");
            root.Add(tool);
            left = new VisualElement();
            left.AddToClassList("vg-left");
            tool.Add(left);
            right = new VisualElement();
            right.AddToClassList("vg-right");
            tool.Add(right);

            playing = BuildPlaying();
            root.Add(playing);

            gameRoot = new VisualElement();
            gameRoot.AddToClassList("vg-ingame");
            root.Add(gameRoot);

            almanacRoot = new VisualElement();
            almanacRoot.AddToClassList("vg-alm");
            root.Add(almanacRoot);

            // Reload the script when its file changes, so edits show up at once.
            // A script error appears on the level page, so the screen is built again.
            root.schedule.Execute(() =>
            {
                if (State != null && State.ScriptChanged()) Regenerate(true);
            }).Every(500);

            State.SelectGame(gameIndex);
            KeepUndoStateInStep();
            ShowScreen();
        }

        // While the game runs: one huge red STOP (the same screen as StopWindow).
        static VisualElement BuildPlaying()
        {
            return StopWindow.Build("Stop brings the tool back at full size.");
        }

        void OnEnable()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            Undo.undoRedoPerformed -= OnUndoRedo;
            // The script lives in native memory; give it back before Unity
            // reloads scripts or closes the window.
            State?.Dispose();
        }

        void OnDestroy()
        {
            if (undoState != null) DestroyImmediate(undoState);
        }

        // A key that was held while the window lost focus never sends "up".
        void OnLostFocus()
        {
            generateKeyDown = false;
            game?.ReleaseKeys();
        }

        // Unity's Play button, or the window's: hand the level on screen to the
        // game, and make room for it. When Play mode ends, the hand-over file
        // goes away, so a later Play without the window does not replay an old
        // level. PlayLayout then makes the window fill the Unity window again.
        void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                // Unity's own Play button during the window's game: the game
                // here ends, and the level goes to the Game view.
                CloseGame();
                almanacOpen = false;
                SaveViewState();
                if (!InMainWindow())
                {
                    // In a window of its own, Vanguard would cover the game,
                    // and Unity cannot always make that window smaller. So it
                    // closes for the game and comes back after it with the same
                    // view (PlayLayout); the small STOP window stands in for it.
                    WriteSession();
                    SessionState.SetString(ReopenKey, JsonUtility.ToJson(CurrentView()));
                    PlayLayout.Begin(false, true);
                    Close();
                    return;
                }
                bool isDocked = docked;
                // Unity needs its normal layout to show the Game view, so a
                // maximized Vanguard gives the other windows back first.
                if (isDocked && maximized) maximized = false;
                // A floating window shrinks to the STOP window. A docked one
                // cannot, and the full Game view covers it, so PlayLayout
                // opens a separate STOP window for it.
                shrunkForPlay = !isDocked;
                if (shrunkForPlay) Shrink();
                WriteSession();
                PlayLayout.Begin(isDocked);
            }
            else if (change == PlayModeStateChange.EnteredPlayMode)
            {
                if (shrunkForPlay) Shrink();
                ShowScreen();
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                PlaySession.Delete();
                shrunkForPlay = false;
                minSize = FullMinSize;
                ShowScreen();
            }
        }

        void WriteSession()
        {
            // Without a level on screen, Play plays nothing of ours.
            if (State == null || onStartScreen || !State.HasLevel)
            {
                PlaySession.Delete();
                return;
            }
            try
            {
                // Roguelite plays the whole run from level 1, whichever level the map shows.
                PlaySession session = State.Roguelite && State.Run != null
                    ? PlaySession.FromRun(State.Game, State.Run)
                    : PlaySession.From(State.Game, State.Report.Level, State.Report.Seed);
                session.Write();
            }
            catch (IOException e)
            {
                Debug.LogWarning("Vanguard: cannot write the play session: " + e.Message);
            }
        }

        // True when Vanguard is a tab in Unity's main window, not in a window
        // of its own. Unity keeps this in internal classes, so it is read by
        // name; when that fails, Vanguard counts as a window of its own.
        bool InMainWindow()
        {
            try
            {
                const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                object host = typeof(EditorWindow).GetField("m_Parent", any)?.GetValue(this);
                object container = host?.GetType().GetProperty("window", any)?.GetValue(host);
                object showMode = container?.GetType().GetProperty("showMode", any)?.GetValue(container);
                return showMode != null && showMode.ToString() == "MainWindow";
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        ViewState CurrentView()
        {
            return new ViewState
            {
                seed = seed, tab = tab, page = page, openCategory = openCategory, mode = mode, runLevel = runLevel,
                scoutMode = scoutMode, member = member, scalePoints = scalePoints, gameIndex = gameIndex,
                openObjects = new List<string>(openObjects), designerValues = designerValues, onStartScreen = onStartScreen,
            };
        }

        void Restore(ViewState v)
        {
            if (v == null) return;
            seed = v.seed;
            tab = v.tab;
            page = v.page;
            openCategory = v.openCategory;
            mode = v.mode;
            runLevel = v.runLevel;
            scoutMode = v.scoutMode;
            member = v.member;
            scalePoints = v.scalePoints ?? "";
            gameIndex = v.gameIndex;
            openObjects = v.openObjects ?? new List<string>();
            designerValues = v.designerValues ?? "";
            onStartScreen = v.onStartScreen;
        }

        // A small window at the top right of Unity, out of the game's way.
        void Shrink()
        {
            minSize = PlayingSize;
            position = StopWindow.TopRight(PlayingSize);
        }

        // Copies what must survive a script reload into the serialized fields.
        void SaveViewState()
        {
            if (State == null) return;
            seed = State.Seed;
            tab = (int)State.Tab;
            page = (int)State.Page;
            openCategory = State.OpenCategory;
            openObjects = new List<string>(State.Open);
            designerValues = ValueSet.ToJson(State.Game);
            mode = (int)State.Mode;
            runLevel = State.RunLevel;
            scoutMode = State.ScoutMode;
            member = State.Member;
            scalePoints = State.ScalePointsText();
            gameIndex = State.GameIndex;
        }

        // ── Screens ─────────────────────────────────────────────────────────

        void ShowScreen()
        {
            if (playing == null) return;   // not built yet; CreateGUI shows the screen when it is
            bool gameRuns = EditorApplication.isPlaying;
            bool playsHere = !gameRuns && game != null;
            bool reading = !gameRuns && !playsHere && almanacOpen && !onStartScreen;
            bool other = gameRuns || playsHere || reading;
            playing.style.display = gameRuns ? DisplayStyle.Flex : DisplayStyle.None;
            gameRoot.style.display = playsHere ? DisplayStyle.Flex : DisplayStyle.None;
            almanacRoot.style.display = reading ? DisplayStyle.Flex : DisplayStyle.None;
            start.style.display = !other && onStartScreen ? DisplayStyle.Flex : DisplayStyle.None;
            tool.style.display = !other && !onStartScreen ? DisplayStyle.Flex : DisplayStyle.None;

            // Another screen than before comes in softly.
            int screen = gameRuns ? 2 : playsHere ? 3 : reading ? 4 : onStartScreen ? 0 : 1;
            bool screenEnters = screen != shownScreen;
            shownScreen = screen;

            if (gameRuns)
            {
                Theme.ApplyFonts(rootVisualElement, playing);
                if (screenEnters) Widgets.EnterSoftly(playing);
                return;
            }
            if (reading)
            {
                if (screenEnters)
                {
                    AlmanacScreen.Build(this, almanacRoot);
                    Theme.ApplyFonts(rootVisualElement, almanacRoot);
                    Widgets.EnterSoftly(almanacRoot);
                }
                rootVisualElement.Focus();   // Esc goes back
                return;
            }
            if (playsHere)
            {
                if (screenEnters)
                {
                    game.Build(gameRoot);
                    Theme.ApplyFonts(rootVisualElement, gameRoot);
                    Widgets.EnterSoftly(gameRoot);
                }
                rootVisualElement.Focus();   // the arrow keys go to the game
                return;
            }
            if (onStartScreen)
            {
                StartScreen.Build(this, start);
                Theme.ApplyFonts(rootVisualElement, start);
                rootVisualElement.Focus();
                if (screenEnters) Widgets.EnterSoftly(start);
            }
            else
            {
                if (screenEnters)
                {
                    // The whole tool screen comes in, so its parts stay still.
                    shownPage = (int)State.Page;
                    shownTab = (int)State.Tab;
                    shownCategory = State.OpenCategory;
                    Widgets.EnterSoftly(tool);
                }
                Refresh();
            }
        }

        public void ShowStart()
        {
            almanacOpen = false;
            onStartScreen = true;
            ShowScreen();
        }

        // Opens the tool screen for one game. Another game starts on the
        // expedition page with its elements in view.
        public void OpenGame(int index)
        {
            if (State.GameIndex != index)
            {
                State.Page = ToolPage.Expedition;
                State.Tab = LeftTab.Elements;
                State.OpenCategory = -1;
                State.Open.Clear();
                State.HoverObject = -1;
                State.HoverCheck = "";
                State.SelectGame(index);
                KeepUndoStateInStep();
                SaveViewState();
            }
            onStartScreen = false;
            ShowScreen();
        }

        // ── Undo ────────────────────────────────────────────────────────────

        // The undo object holds the values as they are now, without recording
        // a step. Used at the start and after Unity reloads scripts.
        void KeepUndoStateInStep()
        {
            if (undoState == null)
            {
                undoState = CreateInstance<PlaytesterUndoState>();
                undoState.hideFlags = HideFlags.HideAndDontSave;
            }
            undoState.Values = ValueSet.ToJson(State.Game);
        }

        // Records one undo step. The undo object still holds the values from
        // before the change, so Unity remembers those, and then it takes the
        // new ones.
        void RecordUndo(string name)
        {
            if (undoState == null) KeepUndoStateInStep();
            string now = ValueSet.ToJson(State.Game);
            if (now == undoState.Values) return;
            Undo.RecordObject(undoState, name);
            undoState.Values = now;
        }

        // Unity undid or redid a step. When it was one of ours, the undo object
        // now holds older (or newer) values: put them back on the game.
        void OnUndoRedo()
        {
            if (State == null || undoState == null) return;
            if (undoState.Values == ValueSet.ToJson(State.Game)) return;   // someone else's step
            if (GameOf(undoState.Values) != State.Game.Id) return;         // a step made in another game
            State.ResetValues();
            ValueSet.Apply(State.Game, undoState.Values);
            Regenerate(true);
        }

        static string GameOf(string valuesJson)
        {
            try
            {
                ValueSet set = JsonUtility.FromJson<ValueSet>(valuesJson);
                return set != null ? set.GameId : "";
            }
            catch (System.ArgumentException)
            {
                return "";
            }
        }

        // ── What the panels call ────────────────────────────────────────────

        // The designer changed a value: record it for undo, make the level
        // again (on the level page) and update the screen. `rebuild` is true
        // when the change also changes the shape of the panel (a range
        // switched on, a check turned on), so the screen is built again.
        public void ValueChanged(string undoName, bool rebuild)
        {
            RecordUndo(undoName);
            Regenerate(rebuild);
        }

        void Regenerate(bool rebuild)
        {
            if (State.Page == ToolPage.Level) State.Generate();
            SaveViewState();   // at once, in case Play is pressed before the next redraw
            if (rebuild) QueueRefresh();
            else RefreshValues();
        }

        // Only the view changed (another tab, a row opened): build it again.
        public void ViewChanged()
        {
            QueueRefresh();
        }

        public void SetTab(LeftTab newTab)
        {
            if (State.Tab == newTab) return;
            State.Tab = newTab;
            State.HoverCheck = "";
            QueueRefresh();
        }

        public void ResetObject(ObjectDef o)
        {
            State.ResetObject(o);
            ValueChanged("Reset " + o.Name, true);
        }

        // Every level filter back to the game's defaults. The game is copied
        // again from its defaults, so the screen is built again.
        public void ResetAllValues()
        {
            State.ResetValues();
            ValueChanged("Reset filters", true);
        }

        // A poster was clicked: it rises. ROGUELITE: the level page takes its
        // place with a new run. ONE LEVEL: the square page comes first, where
        // the designer picks the player the level is made for (SquarePage).
        public void ChooseExpedition(ToolMode newMode, VisualElement poster)
        {
            if (rising) return;
            rising = true;
            poster.AddToClassList("vg-poster-wrap--rising");
            rootVisualElement.schedule.Execute(() =>
            {
                rising = false;
                State.Mode = newMode;
                State.RunLevel = 0;
                State.HoverCheck = "";
                if (newMode == ToolMode.Solo && State.Game.Square != null && State.Game.Square.Table != null)
                {
                    if (SquareGoal.Picked(State.Game) == null) SquareGoal.Pick(State.Game, StoredPoint());
                    KeepUndoStateInStep();
                    State.Page = ToolPage.Square;
                    State.Tab = LeftTab.Scout;   // the player's card
                    Refresh();
                    return;
                }
                // The player on the square is for One level: a run is made
                // with the other rules, as before. Its point stays stored.
                if (newMode == ToolMode.Roguelite && SquareGoal.Picked(State.Game) != null)
                {
                    SquareGoal.Clear(State.Game);
                    KeepUndoStateInStep();
                }
                State.Seed = Random.Range(0, 100000);   // short numbers are easier to read and type
                State.Page = ToolPage.Level;
                State.Tab = LeftTab.Scout;              // the report is what the designer wants next
                State.Generate();
                bannerEnters = true;
                Refresh();
            }).StartingIn(RiseMs);
        }

        // The point last picked on the square, or, the first time, a player
        // who wants something on both scales, so the page shows a mix and two
        // prices.
        List<double> StoredPoint()
        {
            Check check = SquareGoal.CheckOf(State.Game);
            var at = new List<double>();
            bool moved = false;
            foreach (string scale in State.Game.Square.Scales)
            {
                int h = check != null ? Def.Setting(check, scale, (int)PlayerSquare.Middle) : (int)PlayerSquare.Middle;
                at.Add(h);
                if (h != (int)PlayerSquare.Middle) moved = true;
            }
            return moved ? at : new List<double> { 80, 80 };
        }

        // GENERATE on the square page: a new level for the player there.
        public void GenerateForPlayer()
        {
            State.Mode = ToolMode.Solo;
            State.Seed = Random.Range(0, 100000);
            State.RunLevel = 0;
            State.Page = ToolPage.Level;
            State.Tab = LeftTab.Scout;
            State.Member = 1;   // the picked player's report (ScoutPanel.Roster)
            State.HoverCheck = "";
            State.Generate();
            bannerEnters = true;
            QueueRefresh();
        }

        // Back to the square page from the level, to pick another player or
        // change the ranges. The level goes, like on the way back to the
        // expeditions.
        public void BackToSquare()
        {
            State.Page = ToolPage.Square;
            State.Tab = LeftTab.Scout;   // the player's card
            State.HoverCheck = "";
            State.ClearLevel();
            QueueRefresh();
        }

        // BACK on the level page: One level with a player on the square goes
        // back to the square, everything else to the expeditions.
        public void BackFromLevel()
        {
            if (!State.Roguelite && SquareGoal.Picked(State.Game) != null) BackToSquare();
            else BackToGenerate();
        }

        public void BackToGenerate()
        {
            State.Page = ToolPage.Expedition;
            State.Tab = LeftTab.Elements;
            State.HoverCheck = "";
            State.ClearLevel();
            QueueRefresh();
        }

        // A new level (One level) or run (Roguelite) with a new number.
        public void NewLevel()
        {
            if (State.Page != ToolPage.Level) return;
            State.Seed = Random.Range(0, 100000);
            State.RunLevel = 0;
            Regenerate(true);
        }

        // The designer typed a number.
        public void SeedChanged(long value)
        {
            State.Seed = System.Math.Max(0, value);
            State.RunLevel = 0;
            Regenerate(true);
        }

        // Roguelite: show another floor of the run on the map.
        public void ShowRunLevel(int index)
        {
            State.ShowRunLevel(index);
            SaveViewState();
            QueueRefresh();
        }

        // The big PLAY: the level, or the whole run from level 1, is played
        // inside this window.
        public void PlayHere()
        {
            if (EditorApplication.isPlaying || State == null || !State.HasLevel) return;
            var levels = new List<Level>();
            var seeds = new List<ulong>();
            bool run = State.Roguelite && State.Run != null;
            if (run)
            {
                foreach (RunLevel l in State.Run.Levels)
                {
                    levels.Add(l.Report.Level);
                    seeds.Add(l.Report.Seed);
                }
            }
            else
            {
                levels.Add(State.Report.Level);
                seeds.Add(State.Report.Seed);
            }
            game = new GameScreen(this, new PlayRun(State.Game, levels, seeds, run));
            ShowScreen();
        }

        // A mini button on the Vanguard tab: that member's report opens.
        public void SelectMember(int index)
        {
            if (State.Member == index) return;
            State.Member = index;
            State.HoverCheck = "";
            SaveViewState();
            QueueRefresh();
        }

        // A scale on the Vanguard tab: the player at this point (0 to 100)
        // plays the level on the map, and the report of the player at the
        // top of the scale (the killer, the hunter) is about it.
        public void SetScalePoint(string spectrumId, int point)
        {
            point = Mathf.Clamp(point, 0, 100);
            if (State == null || State.PointOf(spectrumId) == point) return;
            State.ScalePoints[spectrumId] = point;
            State.HoverCheck = "";
            SaveViewState();
            QueueRefresh();
        }

        // WATCH on the Vanguard tab: the member plays the level on the map
        // inside this window (in Roguelite, the floor on the map, from full
        // HP), step by step, with the damage counted like the damage buttons.
        // The Scout walks his way; an agent chooses its moves as it goes.
        public void WatchMember(int index)
        {
            if (EditorApplication.isPlaying || State == null || !State.HasLevel) return;
            List<ScoutPanel.Member> members = ScoutPanel.Roster(State);
            if (index < 0 || index >= members.Count) return;
            ScoutPanel.Member who = members[index];
            IPilot pilot;
            if (who.Persona == null)
            {
                SolverResult walk = State.ScoutWalk;
                if (walk == null || !walk.Ran || !walk.Survivable) return;
                pilot = new PathPilot(walk.Path);
            }
            else
            {
                pilot = new Agent(State.Game, who.Persona);
            }
            var play = new PlayRun(State.Game, new[] { State.Report.Level }, new[] { State.Report.Seed }, false,
                                   new PlaySettings(State.ScoutRandomMode));
            game = new GameScreen(this, play, pilot, who);
            ShowScreen();
        }

        // The book on the expedition page: the almanac fills the window.
        public void OpenAlmanac()
        {
            if (EditorApplication.isPlaying || game != null) return;
            almanacOpen = true;
            ShowScreen();
        }

        // BACK or Esc on the almanac: the tool comes back.
        public void CloseAlmanac()
        {
            if (!almanacOpen) return;
            almanacOpen = false;
            ShowScreen();
        }

        // Esc, QUIT or DONE: the level page comes back.
        public void LeaveGame()
        {
            if (game == null) return;
            CloseGame();
            ShowScreen();
        }

        void CloseGame()
        {
            game?.Close();
            game = null;
        }

        // The small PLAY IN UNITY: the level, or the run, in Unity's Game view.
        public void Play()
        {
            if (EditorApplication.isPlaying || !State.HasLevel) return;
            EditorApplication.EnterPlaymode();
        }

        // Back to the posters with the rules unfolded, to loosen them.
        public void OpenRules()
        {
            State.RulesOpen = true;
            BackToGenerate();
        }

        // Unfolds or folds the rules for new levels under the posters.
        public void ToggleRules()
        {
            State.RulesOpen = !State.RulesOpen;
            QueueRefresh();
        }

        // The Scout counts monster damage another way. The level stays; only
        // the Scout walks it again.
        public void SetScoutMode(int mode)
        {
            if (State.ScoutMode == mode) return;
            State.ScoutMode = mode;
            State.Rescout();
            SaveViewState();
            QueueRefresh();
        }

        public void SetHoverObject(int index)
        {
            if (State.HoverObject == index) return;
            State.HoverObject = index;
            UpdateMap();
        }

        public void SetHoverCheck(string id)
        {
            if (State.HoverCheck == id) return;
            State.HoverCheck = id;
            UpdateMap();
        }

        // ── Drawing ─────────────────────────────────────────────────────────

        // Builds the screen again, once, on the next editor update. A rebuild
        // never runs inside the click that caused it, so a button is never
        // removed while it is handling its own click.
        void QueueRefresh()
        {
            if (refreshQueued) return;
            refreshQueued = true;
            rootVisualElement.schedule.Execute(() =>
            {
                refreshQueued = false;
                Refresh();
            });
        }

        // The whole tool screen, built again.
        void Refresh()
        {
            if (State == null) return;
            SaveViewState();
            if (onStartScreen || EditorApplication.isPlaying) return;   // those screens are built by ShowScreen

            // Another page, another tab or a card just opened comes in softly.
            PageEnters = (int)State.Page != shownPage;
            TabEnters = (int)State.Tab != shownTab;
            CardEnters = State.OpenCategory >= 0 && State.OpenCategory != shownCategory;
            shownPage = (int)State.Page;
            shownTab = (int)State.Tab;
            shownCategory = State.OpenCategory;

            LeftPanel.Build(this, left);
            map = Pages.Build(this, right, bannerEnters);
            bannerEnters = false;
            PageEnters = TabEnters = CardEnters = false;
            UpdateMap();
            Theme.ApplyFonts(rootVisualElement, tool);

            // A rebuild can remove the focused control. Give the keys back to
            // the window, so G still works.
            var focused = rootVisualElement.focusController?.focusedElement as VisualElement;
            if (focused == null || focused.panel == null) rootVisualElement.Focus();
        }

        // After a value change: update in place what depends on the values.
        // The Scout's report is built again inside its binder (it has no text
        // boxes), so its new texts get their faces here too.
        void RefreshValues()
        {
            if (State == null || onStartScreen) return;
            PanelBinder.Run();
            PageBinder.Run();
            UpdateMap();
            Theme.ApplyFonts(rootVisualElement, tool);
        }

        void UpdateMap()
        {
            if (map == null || State == null) return;
            var marks = HoverMarks();
            foreach (CheckResult res in State.Report.Results)
            {
                if (!res.Ran) continue;
                if (State.KindOf(res.Id) == CheckKind.Connectivity && !res.Passed) marks.Bad.AddRange(res.Cells);
            }
            BrokenRuleMarks(marks);
            // A path appears while its order is pointed at, also an order that
            // is off (its reading).
            if (State.HoverCheck.Length > 0)
            {
                CheckResult pointed = State.Reading(State.HoverCheck);
                if (pointed != null && State.KindOf(pointed.Id) != CheckKind.Connectivity) marks.Path = pointed.Cells;
            }
            // The Scout's way: through the level, or through this floor of the
            // run with the HP carried in.
            if (State.HoverCheck == ToolState.ScoutPath)
            {
                SolverResult walk = State.ScoutWalk;
                if (walk != null && walk.Ran && walk.Survivable) marks.Path = walk.Path;
            }
            // An agent's way, the same way: the tiles it walked.
            if (State.HoverCheck.StartsWith(ToolState.AgentPathPrefix, System.StringComparison.Ordinal))
            {
                Playtrace t = State.AgentGameOf(State.HoverCheck.Substring(ToolState.AgentPathPrefix.Length));
                if (t != null) marks.Path = t.Path;
            }
            // The way of the player on the square (or of the guard).
            if (State.HoverCheck.StartsWith(ToolState.SquarePathPrefix, System.StringComparison.Ordinal))
            {
                Playtrace t = State.SquareGame(ToolState.SquareHandles(State.HoverCheck.Substring(ToolState.SquarePathPrefix.Length)));
                if (t != null) marks.Path = t.Path;
            }
            // The way of the player on a scale.
            if (State.HoverCheck.StartsWith(ToolState.ScalePathPrefix, System.StringComparison.Ordinal))
            {
                Playtrace t = State.ScaleGame(State.HoverCheck.Substring(ToolState.ScalePathPrefix.Length));
                if (t != null) marks.Path = t.Path;
            }
            map.Show(State.Game, State.Report.Level, marks, null);
        }

        // A floor of a run can break a rule: when no level number kept every
        // rule within the tries, the run keeps the first one. The map shows
        // it in brass, the colour of the crack on that floor's tile: the
        // frame lights up, the broken rule's path is drawn as brass dots, and
        // the monsters that matter are outlined (the ones on that path, or all
        // of them when the Scout found no way at all).
        void BrokenRuleMarks(MapMarks marks)
        {
            if (!State.Roguelite || !State.HasLevel || State.Report.Passed) return;
            foreach (CheckResult res in State.Report.Results)
            {
                if (!res.Ran || res.Passed) continue;
                CheckKind kind = State.KindOf(res.Id);
                if (kind == CheckKind.Connectivity) continue;   // drawn as red tiles already
                marks.FrameGlow = true;
                marks.Broken = res.Cells;
                Level level = State.Report.Level;
                var onPath = new HashSet<int>(res.Cells);
                bool every = res.Cells.Count == 0;
                for (int cell = 0; cell < level.Thing.Length; ++cell)
                {
                    int t = level.Thing[cell];
                    if (t < 0 || t >= State.Game.Objects.Count || State.Game.Objects[t].Category != Category.Threat) continue;
                    if (every || onPath.Contains(cell)) marks.Bad.Add(cell);
                }
                if (kind == CheckKind.Distance) marks.Bad.Clear();   // the way itself is the point
                return;
            }
        }

        // What pointing at an object's row shows on the map. An object on the
        // map lights its tiles, and the object the hero must reach to win also
        // gets an arrow. The map itself (an object with no tiles) lights the
        // map's frame. The main character lights the tile where it starts.
        MapMarks HoverMarks()
        {
            var marks = new MapMarks();
            GameDefinition g = State.Game;
            int index = State.HoverObject;
            if (index < 0 || index >= g.Objects.Count) return marks;
            ObjectDef o = g.Objects[index];
            if (o.Layer != Layer.None)
            {
                marks.Highlight = index;
                foreach (Condition c in g.Goal.Win)
                    if (c.Kind == ConditionKind.OnObject && c.Object == o.Id) marks.Arrow = true;
            }
            else if (o.Category == Category.MainCharacter)
            {
                marks.Highlight = g.HeroStartObject();
            }
            else
            {
                marks.FrameGlow = true;
            }
            return marks;
        }

        // ── Keys ────────────────────────────────────────────────────────────

        void OnKeyDown(KeyDownEvent e)
        {
            // The game in the window takes the keys it uses, G included.
            if (game != null && !EditorApplication.isPlaying)
            {
                if (game.KeyDown(e.keyCode)) e.StopPropagation();
                return;
            }
            if (almanacOpen && !EditorApplication.isPlaying)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    e.StopPropagation();
                    CloseAlmanac();
                }
                return;
            }
            if (State == null || onStartScreen || InTextField(e.target as VisualElement)) return;
            // Esc steps back: from the level to the square (One level) or the
            // expeditions, from the square to the expeditions, and from there
            // to all games.
            if (e.keyCode == KeyCode.Escape)
            {
                e.StopPropagation();
                if (State.Page == ToolPage.Level) BackFromLevel();
                else if (State.Page == ToolPage.Square) BackToGenerate();
                else ShowStart();
                return;
            }
            if (State.Page != ToolPage.Level || e.keyCode != KeyCode.G) return;
            e.StopPropagation();
            if (generateKeyDown) return;   // the key repeats while held; one press, one level
            generateKeyDown = true;
            NewLevel();
        }

        void OnKeyUp(KeyUpEvent e)
        {
            if (e.keyCode == KeyCode.G) generateKeyDown = false;
            game?.KeyUp(e.keyCode);
        }

        // True while the designer types in a number field, so G stays plain
        // typing there.
        static bool InTextField(VisualElement e)
        {
            for (; e != null; e = e.parent)
                if (e is IntegerField || e is LongField || e is TextField) return true;
            return false;
        }
    }
}
