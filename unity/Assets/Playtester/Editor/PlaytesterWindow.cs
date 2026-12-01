// Part 5 in Unity, the screen: a window inside the Unity editor.
// Open it with Tools > Alper's Playtester.
//
// The window has two screens. It opens on the start screen (StartScreen),
// where the designer picks a game. The tool screen then shows that game;
// clicking the game's name at the top of its strip goes back.
//
// Tool screen layout, as in the C++ tool: a strip of categories on the left, the objects
// of the chosen category in the middle, and the level on the right with its
// actions above it. The panel and the map are linked: pointing at an object
// lights up its tiles on the map. Everything is drawn from the game
// definition, so a new game needs no change here.
//
// This file owns the window, its layout, the keys and undo. The state is in
// ToolState, the parts of the screen are in StripView, ObjectPanel,
// GoalPanel, CanvasArea and MapView, and the look is in Playtester.uss.
//
// The window's Play button starts Unity's Play mode. Just before Play mode
// starts, the window writes the level on screen and the designer's values
// into a play session file, and the game (Playtester.Runtime.LevelGame)
// reads it.
//
// Two kinds of redraw. After a value change, only what depends on the values
// is updated in place (the map, the check results, the markers), so a number
// box keeps the keyboard focus. The whole screen is built again only when its
// shape changes: another category, a row opened or closed, Reset, Undo.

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
        const string StylePath = "Assets/Playtester/Editor/Playtester.uss";
        const string FontFolder = "Assets/Playtester/Editor/Fonts/";

        // Text in these classes uses the semi-bold font.
        static readonly string[] BoldClasses =
        {
            "pt-strip__game", "pt-panel__title", "pt-object__name", "pt-goal__checks", "pt-check__name",
            "pt-check__name--agents", "pt-button--primary", "pt-button--stop", "pt-group-title", "pt-chip__text",
            "pt-start__title", "pt-card__name", "pt-step__number",
        };

        // Kept when Unity reloads scripts, which it also does when Play mode
        // starts. The designer's values are kept as JSON (see ValueSet).
        [SerializeField] long seed = 42;
        [SerializeField] int category = (int)Category.Threat;
        [SerializeField] List<string> openObjects = new List<string>();
        [SerializeField] string designerValues = "";
        [SerializeField] int sourceMode = (int)LevelSourceMode.Generator;
        [SerializeField] int levelFile;
        [SerializeField] int gameIndex;
        [SerializeField] bool onStartScreen = true;
        [SerializeField] PlaytesterUndoState undoState;

        public ToolState State { get; private set; }
        public Binder PanelBinder { get; } = new Binder();    // the controls in the middle panel
        public Binder ActionBinder { get; } = new Binder();   // the controls in the action row

        VisualElement start, tool, strip, actions, status;
        ScrollView panel;
        MapView map;
        bool refreshQueued;
        bool generateKeyDown;   // G is held; one press makes one level
        Font regularFont, boldFont;

        [MenuItem("Tools/Alper's Playtester")]
        public static void Open()
        {
            var window = GetWindow<PlaytesterWindow>();
            window.titleContent = new GUIContent("Playtester");
            window.minSize = new Vector2(1000, 560);
        }

        void CreateGUI()
        {
            // Also here, not only in Open: a window that was already open
            // before an update keeps its old, smaller minimum size otherwise.
            minSize = new Vector2(1000, 560);

            State?.Dispose();
            State = new ToolState { Seed = seed, Category = category };
            foreach (string id in openObjects) State.Open.Add(id);
            // The designer's values from before the reload; each game takes only its own.
            foreach (GameDefinition g in State.Games) ValueSet.Apply(g, designerValues);
            State.Source = (LevelSourceMode)sourceMode;
            State.File = levelFile;

            VisualElement root = rootVisualElement;
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath);
            if (sheet != null) root.styleSheets.Add(sheet);
            else Debug.LogWarning("Playtester: cannot find " + StylePath + ", the window has no styles.");
            root.AddToClassList("pt-root");
            root.focusable = true;
            root.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            root.RegisterCallback<KeyUpEvent>(OnKeyUp, TrickleDown.TrickleDown);
            regularFont = AssetDatabase.LoadAssetAtPath<Font>(FontFolder + "Inter-Regular.otf");
            boldFont = AssetDatabase.LoadAssetAtPath<Font>(FontFolder + "Inter-SemiBold.otf");

            start = new ScrollView(ScrollViewMode.Vertical);
            start.AddToClassList("pt-start");
            root.Add(start);

            tool = new VisualElement();
            tool.AddToClassList("pt-tool");
            root.Add(tool);

            strip = new VisualElement();
            strip.AddToClassList("pt-strip");
            tool.Add(strip);

            panel = new ScrollView(ScrollViewMode.Vertical);
            panel.AddToClassList("pt-panel");
            tool.Add(panel);

            var canvas = new VisualElement();
            canvas.AddToClassList("pt-canvas");
            actions = Widgets.Row("pt-actions");
            status = Widgets.Row("pt-status");
            map = new MapView();
            canvas.Add(actions);
            canvas.Add(status);
            canvas.Add(map);
            tool.Add(canvas);

            // Reload the script when its file changes, so edits show up at once.
            // A script error appears in the panel, so the panel is built again.
            root.schedule.Execute(() =>
            {
                if (State != null && State.ScriptChanged()) Regenerate(true);
            }).Every(500);

            State.SelectGame(gameIndex);
            KeepUndoStateInStep();
            ShowScreen();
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
        }

        // Unity's Play button, or the window's: hand the level on screen to the
        // game. When Play mode ends, the hand-over file goes away, so a later
        // Play without the window does not replay an old level.
        void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                SaveViewState();
                // On the start screen no game is chosen, so Play plays nothing of ours.
                if (State == null || onStartScreen || State.Report.Level.Empty)
                {
                    PlaySession.Delete();
                    return;
                }
                try
                {
                    PlaySession.From(State.Game, State.Report.Level, State.Report.Seed).Write();
                }
                catch (IOException e)
                {
                    Debug.LogWarning("Playtester: cannot write the play session: " + e.Message);
                }
            }
            else if (change == PlayModeStateChange.EnteredPlayMode)
            {
                QueueRefresh();   // Play becomes Stop
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                PlaySession.Delete();
                QueueRefresh();   // Stop becomes Play
            }
        }

        // Copies what must survive a script reload into the serialized fields.
        void SaveViewState()
        {
            if (State == null) return;
            seed = State.Seed;
            category = State.Category;
            openObjects = new List<string>(State.Open);
            designerValues = ValueSet.ToJson(State.Game);
            sourceMode = (int)State.Source;
            levelFile = State.File;
            gameIndex = State.GameIndex;
        }

        // ── Screens ─────────────────────────────────────────────────────────

        void ShowScreen()
        {
            start.style.display = onStartScreen ? DisplayStyle.Flex : DisplayStyle.None;
            tool.style.display = onStartScreen ? DisplayStyle.None : DisplayStyle.Flex;
            if (onStartScreen)
            {
                StartScreen.Build(this, start);
                ApplyFonts(start);
                rootVisualElement.Focus();
            }
            else
            {
                Refresh();
            }
        }

        public void ShowStart()
        {
            onStartScreen = true;
            ShowScreen();
        }

        // Opens the tool screen for one game.
        public void OpenGame(int index)
        {
            if (State.GameIndex != index)
            {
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
        // again and update the screen. `rebuild` is true when the change also
        // changes the shape of the panel (a range switched on, a check turned
        // on), so the panel is built again.
        public void ValueChanged(string undoName, bool rebuild)
        {
            RecordUndo(undoName);
            Regenerate(rebuild);
        }

        void Regenerate(bool rebuild)
        {
            State.Generate();
            SaveViewState();   // at once, in case Play is pressed before the next redraw
            if (rebuild) QueueRefresh();
            else RefreshValues();
        }

        // Only the view changed (another category, a row opened): build it again.
        public void ViewChanged()
        {
            QueueRefresh();
        }

        public void ResetAll()
        {
            State.ResetValues();
            ValueChanged("Reset all values", true);
        }

        public void ResetObject(ObjectDef o)
        {
            State.ResetObject(o);
            ValueChanged("Reset " + o.Name, true);
        }

        // A new generated level with a new ID. When an original level was on
        // screen, this goes back to generated levels.
        public void NewLevel()
        {
            bool wasOriginal = State.ShowingOriginal;
            State.Seed = Random.Range(0, 100000);   // short IDs are easier to read and type
            State.Source = LevelSourceMode.Generator;
            Regenerate(wasOriginal);
        }

        // The designer typed a level ID.
        public void SeedChanged(long value)
        {
            bool wasOriginal = State.ShowingOriginal;
            State.Seed = System.Math.Max(0, value);
            State.Source = LevelSourceMode.Generator;
            Regenerate(wasOriginal);
        }

        public void ShowOriginal(int file)
        {
            State.Source = LevelSourceMode.File;
            State.File = file;
            Regenerate(true);
        }

        public void ShowGenerated()
        {
            if (!State.ShowingOriginal) return;
            State.Source = LevelSourceMode.Generator;
            Regenerate(true);
        }

        public void Play()
        {
            if (EditorApplication.isPlaying || State.Report.Level.Empty) return;
            EditorApplication.EnterPlaymode();
        }

        public void StopPlaying()
        {
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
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

        // The whole screen, built again.
        void Refresh()
        {
            if (State == null) return;
            SaveViewState();
            if (onStartScreen) return;   // the start screen is built by ShowScreen

            Vector2 scroll = panel.scrollOffset;
            StripView.Build(this, strip);
            ObjectPanel.Build(this, panel);
            // The new content is measured on the next update, so the scroll
            // position is put back then too.
            panel.scrollOffset = scroll;
            panel.schedule.Execute(() => panel.scrollOffset = scroll);
            CanvasArea.BuildActions(this, actions);
            CanvasArea.BuildStatus(this, status);
            UpdateMap();
            ApplyFonts(rootVisualElement);

            // A rebuild can remove the focused control. Give the keys back to
            // the window, so G still works.
            var focused = rootVisualElement.focusController?.focusedElement as VisualElement;
            if (focused == null || focused.panel == null) rootVisualElement.Focus();
        }

        // After a value change: update in place what depends on the values.
        void RefreshValues()
        {
            if (State == null || onStartScreen) return;
            PanelBinder.Run();
            ActionBinder.Run();
            StripView.Build(this, strip);      // the goal dot; the strip has no text boxes
            CanvasArea.BuildStatus(this, status);
            UpdateMap();
            ApplyFonts(strip);
            ApplyFonts(status);
        }

        void UpdateMap()
        {
            var marks = new MapMarks { Highlight = State.HoverObject };
            foreach (CheckResult res in State.Report.Results)
            {
                if (!res.Ran) continue;
                CheckKind kind = State.KindOf(res.Id);
                if (kind == CheckKind.Connectivity && !res.Passed) marks.Bad.AddRange(res.Cells);
                // A path appears while its check is pointed at, in the chips or the Goal panel.
                if (kind != CheckKind.Connectivity && State.HoverCheck == res.Id) marks.Path = res.Cells;
            }
            map.Show(State.Game, State.Report.Level, marks, null);
        }

        // Inter, the same font as the C++ tool. Set here in code because the
        // editor's own theme sets a font that wins over a font set in USS.
        void ApplyFonts(VisualElement part)
        {
            if (regularFont == null) return;
            rootVisualElement.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(regularFont));
            if (boldFont == null) return;
            var bold = new StyleFontDefinition(FontDefinition.FromFont(boldFont));
            foreach (string className in BoldClasses)
                part.Query<VisualElement>(className: className).ForEach(e =>
                {
                    e.style.unityFontDefinition = bold;
                    e.style.unityFontStyleAndWeight = FontStyle.Normal;   // the font is already semi-bold
                });
        }

        // ── Keys ────────────────────────────────────────────────────────────

        void OnKeyDown(KeyDownEvent e)
        {
            if (State == null || onStartScreen || e.keyCode != KeyCode.G || InTextField(e.target as VisualElement)) return;
            e.StopPropagation();
            if (generateKeyDown) return;   // the key repeats while held; one press, one level
            generateKeyDown = true;
            NewLevel();
        }

        void OnKeyUp(KeyUpEvent e)
        {
            if (e.keyCode == KeyCode.G) generateKeyDown = false;
        }

        // True while the designer types in a number box, so G stays plain
        // typing there.
        static bool InTextField(VisualElement e)
        {
            for (; e != null; e = e.parent)
                if (e is IntegerField || e is LongField || e is TextField) return true;
            return false;
        }
    }
}
