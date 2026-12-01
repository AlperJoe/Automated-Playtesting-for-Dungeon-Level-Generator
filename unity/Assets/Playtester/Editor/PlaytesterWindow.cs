// Part 5 in Unity, the screen: a window inside the Unity editor.
// Open it with Tools > Alper's Playtester.
//
// This first version shows the generated level, its ID and the check
// results. The full design of the C++ tool (category strip, object rows,
// linked map, play mode) comes next. Like the C++ screen, it is drawn from the
// game definition only, so a new game needs no change here.

using System;
using System.Collections.Generic;
using System.IO;
using Playtester.Core;
using Playtester.Core.Games;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public class PlaytesterWindow : EditorWindow
    {
        // The tool's colours, the same as in src/ui/ui_style.hpp.
        static readonly Color Bg = new Color32(0x12, 0x16, 0x1F, 255);
        static readonly Color Canvas = new Color32(0x16, 0x1B, 0x27, 255);
        static readonly Color Text = new Color32(0xF1, 0xEB, 0xDD, 255);
        static readonly Color Muted = new Color32(0x9A, 0xA0, 0xAE, 255);
        static readonly Color Good = new Color32(0x7C, 0xC5, 0x76, 255);
        static readonly Color Warn = new Color32(0xF2, 0xB0, 0x4A, 255);
        static readonly Color Bad = new Color32(0xE5, 0x53, 0x4B, 255);

        [SerializeField] long seed = 42;   // kept when Unity reloads scripts

        GameDefinition game;
        GeneratorSource source;
        GenerationReport report;
        DateTime scriptTime;

        MapView map;
        LongField seedField;
        VisualElement checkRow;
        Label message;

        [MenuItem("Tools/Alper's Playtester")]
        public static void Open()
        {
            var window = GetWindow<PlaytesterWindow>();
            window.titleContent = new GUIContent("Playtester");
            window.minSize = new Vector2(560, 480);
        }

        // The repository folder: the Unity project is its "unity" subfolder.
        static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        string ScriptPath => Path.Combine(RepoRoot, "scripts", game.Generator.Script);

        void CreateGUI()
        {
            game = GameList.All()[0];

            VisualElement root = rootVisualElement;
            root.style.backgroundColor = Bg;
            root.style.paddingLeft = root.style.paddingRight = 12;
            root.style.paddingTop = root.style.paddingBottom = 12;

            var title = new Label(game.Name);
            title.style.color = Text;
            title.style.fontSize = 16;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 8;
            root.Add(title);

            // Actions: a new level, or the same level again by its ID.
            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.alignItems = Align.Center;
            var generate = new Button(() => { seed = UnityEngine.Random.Range(0, 100000); seedField.SetValueWithoutNotify(seed); Generate(); })
            {
                text = "Generate new level",
                tooltip = "Makes a new level with a new ID.",
            };
            generate.style.height = 26;
            generate.style.paddingLeft = generate.style.paddingRight = 14;
            actions.Add(generate);
            var idLabel = new Label("ID");
            idLabel.style.color = Muted;
            idLabel.style.marginLeft = 14;
            actions.Add(idLabel);
            seedField = new LongField { value = seed, tooltip = "Every level has an ID. Type an ID to get the same level back." };
            seedField.style.width = 80;
            seedField.RegisterValueChangedCallback(e =>
            {
                seed = Math.Max(0, e.newValue);
                Generate();
            });
            actions.Add(seedField);
            root.Add(actions);

            // The check results, one small label each.
            checkRow = new VisualElement();
            checkRow.style.flexDirection = FlexDirection.Row;
            checkRow.style.flexWrap = Wrap.Wrap;
            checkRow.style.marginTop = 8;
            checkRow.style.marginBottom = 8;
            root.Add(checkRow);

            message = new Label();
            message.style.color = Bad;
            message.style.whiteSpace = WhiteSpace.Normal;
            message.style.display = DisplayStyle.None;
            root.Add(message);

            // The map takes the rest of the window.
            var canvas = new VisualElement();
            canvas.style.flexGrow = 1;
            canvas.style.backgroundColor = Canvas;
            canvas.style.borderTopLeftRadius = canvas.style.borderTopRightRadius = 8;
            canvas.style.borderBottomLeftRadius = canvas.style.borderBottomRightRadius = 8;
            canvas.style.paddingLeft = canvas.style.paddingRight = 12;
            canvas.style.paddingTop = canvas.style.paddingBottom = 12;
            map = new MapView();
            canvas.Add(map);
            root.Add(canvas);

            // Reload the script when its file changes, so edits show up at once.
            root.schedule.Execute(WatchScript).Every(500);

            Generate();
        }

        void OnDisable()
        {
            // The script lives in native memory; give it back before Unity
            // reloads scripts or closes the window.
            source?.Dispose();
            source = null;
        }

        void Generate()
        {
            ShowMessage("");
            if (!GeneratorSource.BridgeAvailable(out string problem))
            {
                ShowMessage(problem + "\nRun build.cmd in the repository folder with Unity closed, then open Unity again.");
                return;
            }
            if (source == null) LoadScript();
            if (!source.Ready)
            {
                ShowMessage("Script error: " + source.Error);
                return;
            }

            report = GenerationLoop.GenerateUntilPass(game, source, (ulong)seed);

            var bad = new List<int>();
            checkRow.Clear();
            foreach (CheckResult r in report.Results)
            {
                if (!r.Ran) continue;
                CheckKind kind = KindOf(r.Id);
                string text = r.Label;
                if (kind == CheckKind.Distance && r.Value >= 0) text += ": " + r.Value + " steps";
                if (kind == CheckKind.ThreatsOnWay && r.Value >= 0) text += ": " + r.Value;
                checkRow.Add(Chip(text, r.Passed ? Good : Bad, r.Reason));
                if (kind == CheckKind.Connectivity && !r.Passed) bad.AddRange(r.Cells);
            }
            if (!report.Passed)
            {
                string tip = "";
                foreach (CheckFailures f in report.Failures)
                    tip += f.Label + " failed in " + f.Count + " of " + report.Tries + " tries. " + f.Hint + "\n";
                checkRow.Add(Chip("No level passed in " + report.TryLimit + " tries", Warn, tip + "The map shows the level of your ID."));
            }
            else if (report.Tries > 1)
            {
                var found = new Label("found on try " + report.Tries);
                found.style.color = Muted;
                found.style.alignSelf = Align.Center;
                checkRow.Add(found);
            }

            map.Show(game, report.Level, bad);
        }

        void LoadScript()
        {
            if (source == null) source = new GeneratorSource();
            source.Load(ScriptPath);
            scriptTime = File.Exists(ScriptPath) ? File.GetLastWriteTimeUtc(ScriptPath) : default;
        }

        void WatchScript()
        {
            if (source == null || game == null || !File.Exists(ScriptPath)) return;
            DateTime t = File.GetLastWriteTimeUtc(ScriptPath);
            if (t == scriptTime) return;
            LoadScript();
            Generate();
        }

        CheckKind KindOf(string id)
        {
            foreach (Check c in game.Goal.Checks)
                if (c.Id == id) return c.Kind;
            return CheckKind.Connectivity;
        }

        void ShowMessage(string text)
        {
            message.text = text;
            message.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // A small rounded label with a coloured dot, used for check results.
        static VisualElement Chip(string text, Color color, string tooltip)
        {
            var chip = new VisualElement { tooltip = tooltip };
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            chip.style.backgroundColor = new Color(color.r, color.g, color.b, 0.14f);
            chip.style.borderTopLeftRadius = chip.style.borderTopRightRadius = 12;
            chip.style.borderBottomLeftRadius = chip.style.borderBottomRightRadius = 12;
            chip.style.paddingLeft = 10;
            chip.style.paddingRight = 10;
            chip.style.height = 24;
            chip.style.marginRight = 6;
            chip.style.marginBottom = 4;

            var dot = new VisualElement();
            dot.style.width = dot.style.height = 8;
            dot.style.backgroundColor = color;
            dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius = 4;
            dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 4;
            dot.style.marginRight = 6;
            chip.Add(dot);

            var label = new Label(text);
            label.style.color = color;
            chip.Add(label);
            return chip;
        }
    }
}
