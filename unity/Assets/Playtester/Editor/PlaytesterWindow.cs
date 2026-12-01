// Part 5 in Unity, the screen: a window inside the Unity editor.
// Open it with Tools > Alper's Playtester.
//
// Layout, as in the C++ tool: a strip of categories on the left, the objects
// of the chosen category in the middle, and the level on the right with its
// actions above it. The panel and the map are linked: pointing at an object
// lights up its tiles on the map. Everything is drawn from the game
// definition, so a new game needs no change here.
//
// This file owns the window and its layout. The state is in ToolState, the
// parts of the screen are in StripView, ObjectPanel, GoalPanel, CanvasArea
// and MapView, and the look is in Playtester.uss.
//
// Unity's own Play button plays the level on screen: just before Play mode
// starts, the window writes the level and the designer's values into a play
// session file, and the game (Playtester.Runtime.LevelGame) reads it.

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

        // Kept when Unity reloads scripts, which it also does when Play mode
        // starts. The designer's values are kept as JSON (see ValueSet).
        [SerializeField] long seed = 42;
        [SerializeField] int category = (int)Category.Threat;
        [SerializeField] List<string> openObjects = new List<string>();
        [SerializeField] string designerValues = "";
        [SerializeField] int sourceMode = (int)LevelSourceMode.Generator;
        [SerializeField] int levelFile;

        public ToolState State { get; private set; }

        VisualElement strip, actions, status;
        ScrollView panel;
        MapView map;
        bool refreshQueued;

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

            VisualElement root = rootVisualElement;
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath);
            if (sheet != null) root.styleSheets.Add(sheet);
            else Debug.LogWarning("Playtester: cannot find " + StylePath + ", the window has no styles.");
            root.AddToClassList("pt-root");
            root.focusable = true;
            root.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);

            strip = new VisualElement();
            strip.AddToClassList("pt-strip");
            root.Add(strip);

            panel = new ScrollView(ScrollViewMode.Vertical);
            panel.AddToClassList("pt-panel");
            root.Add(panel);

            var canvas = new VisualElement();
            canvas.AddToClassList("pt-canvas");
            actions = Widgets.Row("pt-actions");
            status = Widgets.Row("pt-status");
            map = new MapView { focusable = true };
            // Clicking the map gives it the keys, so the arrow keys play.
            map.RegisterCallback<PointerDownEvent>(e => map.Focus());
            canvas.Add(actions);
            canvas.Add(status);
            canvas.Add(map);
            root.Add(canvas);

            // Reload the script when its file changes, so edits show up at once.
            root.schedule.Execute(() =>
            {
                if (State != null && State.ScriptChanged()) ValuesChanged();
            }).Every(500);

            State.SelectGame(0);
            if (State.Source == LevelSourceMode.File && levelFile > 0 && levelFile < State.Game.LevelFiles.Count)
            {
                State.File = levelFile;   // SelectGame starts at the first file
                State.Generate();
            }
            Refresh();
        }

        void OnEnable()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            // The script lives in native memory; give it back before Unity
            // reloads scripts or closes the window.
            State?.Dispose();
        }

        // Unity's Play button: hand the level on screen to the game. When Play
        // mode ends, the hand-over file goes away, so a later Play without the
        // window does not replay an old level.
        void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                SaveViewState();
                if (State == null || State.Report.Level.Empty)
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
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                PlaySession.Delete();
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
        }

        // ── What the panels call ────────────────────────────────────────────

        // A value changed: make the level again and redraw.
        public void ValuesChanged()
        {
            State.Generate();
            SaveViewState();   // at once, in case Play is pressed before the next redraw
            QueueRefresh();
        }

        // Only the view changed (another category, a row opened): redraw.
        public void ViewChanged()
        {
            QueueRefresh();
        }

        public void NewLevel()
        {
            State.Seed = Random.Range(0, 100000);   // short IDs are easier to read and type
            ValuesChanged();
        }

        public void StartPlay()
        {
            State.StartPlay();
            QueueRefresh();
            map.Focus();
        }

        public void StopPlay()
        {
            State.Playing = false;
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

        // Rebuilds the screen once, on the next editor update. A rebuild never
        // runs inside the click that caused it, so a button is never removed
        // while it is handling its own click.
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

        void Refresh()
        {
            if (State == null) return;
            SaveViewState();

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

            // A rebuild can remove the focused control. Give the keys back to
            // the map while playing, else to the window, so G and the arrows work.
            var focused = rootVisualElement.focusController?.focusedElement as VisualElement;
            if (State.Playing) map.Focus();
            else if (focused == null || focused.panel == null) rootVisualElement.Focus();
        }

        void UpdateMap()
        {
            var marks = new MapMarks { Highlight = State.HoverObject };
            if (State.Playing && State.Play != null)
            {
                marks.Hero = State.Play.Hero;
                marks.Removed = State.Play.Removed;
            }
            foreach (CheckResult res in State.Report.Results)
            {
                if (!res.Ran) continue;
                CheckKind kind = State.KindOf(res.Id);
                if (kind == CheckKind.Connectivity && !res.Passed) marks.Bad.AddRange(res.Cells);
                // A path appears while its check is pointed at, in the chips or the Goal panel.
                if (kind != CheckKind.Connectivity && State.HoverCheck == res.Id) marks.Path = res.Cells;
            }
            map.Show(State.Game, State.Report.Level, marks, State.Popups);
        }

        // ── Keys ────────────────────────────────────────────────────────────

        void OnKeyDown(KeyDownEvent e)
        {
            if (State == null || InTextField(e.target as VisualElement)) return;
            if (!State.Playing)
            {
                if (e.keyCode == KeyCode.G && State.Source == LevelSourceMode.Generator)
                {
                    NewLevel();
                    e.StopPropagation();
                }
                return;
            }
            Dir? d = null;
            switch (e.keyCode)
            {
                case KeyCode.UpArrow: case KeyCode.W: d = Dir.Up; break;
                case KeyCode.DownArrow: case KeyCode.S: d = Dir.Down; break;
                case KeyCode.LeftArrow: case KeyCode.A: d = Dir.Left; break;
                case KeyCode.RightArrow: case KeyCode.D: d = Dir.Right; break;
            }
            if (d == null) return;
            State.Move(d.Value, EditorApplication.timeSinceStartup);
            UpdateMap();       // the hero moves at once
            QueueRefresh();    // the stats line follows on the next update
            e.StopPropagation();
        }

        // True while the designer types in a number box, so G and W, A, S, D
        // stay plain typing there.
        static bool InTextField(VisualElement e)
        {
            for (; e != null; e = e.parent)
                if (e is IntegerField || e is LongField || e is TextField) return true;
            return false;
        }
    }
}
