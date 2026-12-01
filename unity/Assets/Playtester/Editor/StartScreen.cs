// Part 5 in Unity, the start screen: the first thing the window shows.
//
// Each game a programmer has adapted to the tool is one large card, with a
// small level made by that game's own generator, its name and one line about
// it. Clicking a card opens the tool for that game. A faint last card, "Add a
// game", opens the README section that tells a programmer how to adapt a new
// game. Like the rest of the window, everything here comes from the game
// definitions, so a new game appears here without any change to this file.

using System.Collections.Generic;
using System.IO;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class StartScreen
    {
        public const string AddGameUrl =
            "https://github.com/AlperJoe/Automated-Playtesting-for-Dungeon-Level-Generator#adding-a-game";

        const ulong PreviewSeed = 42;   // the same picture every time the window opens

        // Previews are made once per script reload: making a level takes a
        // moment, and the programmer's defaults do not change while Unity runs.
        static readonly Dictionary<string, Level> previews = new Dictionary<string, Level>();
        static readonly Dictionary<string, string> previewProblems = new Dictionary<string, string>();

        public static void Build(PlaytesterWindow window, VisualElement screen)
        {
            ToolState state = window.State;
            screen.Clear();

            var title = Widgets.Text("Alper's Playtester", "pt-start__title");
            screen.Add(title);
            screen.Add(Widgets.Text("Choose a game", "pt-start__subtitle"));

            // How the tool is used, in three steps. They are a real order, so
            // they are numbered.
            var steps = Widgets.Row("pt-steps");
            string[] stepTexts = { "Change the values", "Generate a level", "Play it" };
            for (int i = 0; i < stepTexts.Length; ++i)
            {
                var step = Widgets.Row("pt-step");
                step.Add(Widgets.Text((i + 1).ToString(), "pt-step__number"));
                step.Add(Widgets.Text(stepTexts[i], "pt-step__text"));
                steps.Add(step);
            }
            screen.Add(steps);

            var cards = Widgets.Row("pt-cards");
            for (int i = 0; i < state.Games.Count; ++i)
                cards.Add(GameCard(window, i));
            cards.Add(AddGameCard());
            screen.Add(cards);
        }

        static VisualElement GameCard(PlaytesterWindow window, int index)
        {
            GameDefinition game = window.State.Defaults[index];

            var card = new VisualElement { tooltip = "Open " + game.Name + "." };
            card.AddToClassList("pt-card");
            card.RegisterCallback<ClickEvent>(e => window.OpenGame(index));

            var preview = new VisualElement();
            preview.AddToClassList("pt-card__preview");
            Level level = Preview(game, out string problem);
            if (level != null)
            {
                var map = new MapView { pickingMode = PickingMode.Ignore };
                map.Show(game, level, new MapMarks(), null);
                preview.Add(map);
            }
            else
            {
                preview.Add(Widgets.Text(problem, "pt-card__placeholder"));
            }
            card.Add(preview);

            card.Add(Widgets.Text(game.Name, "pt-card__name"));
            card.Add(Widgets.Text(game.Description, "pt-card__description"));
            card.Add(Widgets.Spacer());
            card.Add(Widgets.Text("Open this game", "pt-card__open"));
            return card;
        }

        static VisualElement AddGameCard()
        {
            var card = new VisualElement { tooltip = "Opens the README section on adding a game, in your browser." };
            card.AddToClassList("pt-card");
            card.AddToClassList("pt-card--add");
            card.RegisterCallback<ClickEvent>(e => Application.OpenURL(AddGameUrl));
            card.Add(Widgets.Text("+", "pt-card__plus"));
            card.Add(Widgets.Text("Add a game", "pt-card__name"));
            card.Add(Widgets.Text("A programmer adapts a game by writing its definition and its generator " +
                                  "script. Then it appears here.", "pt-card__description--add"));
            return card;
        }

        // A level for the card: made by the game's generator with the
        // programmer's values, or the first original level when there is no
        // generator. Null when neither works; `problem` then says why, calmly.
        static Level Preview(GameDefinition game, out string problem)
        {
            if (previews.TryGetValue(game.Id, out Level cached))
            {
                problem = previewProblems.TryGetValue(game.Id, out string p) ? p : "";
                return cached;
            }
            Level level = MakePreview(game, out problem);
            previews[game.Id] = level;
            previewProblems[game.Id] = problem;
            return level;
        }

        static Level MakePreview(GameDefinition game, out string problem)
        {
            problem = "";
            if (!string.IsNullOrEmpty(game.Generator.Script))
            {
                if (GeneratorSource.BridgeAvailable(out string unused))
                {
                    string script = Path.Combine(ToolState.RepoRoot, "scripts", game.Generator.Script);
                    using (var source = new GeneratorSource())
                    {
                        if (source.Load(script) && source.Ready)
                        {
                            GenerationReport report = GenerationLoop.GenerateUntilPass(game, source, PreviewSeed);
                            if (!report.Level.Empty) return report.Level;
                        }
                    }
                    problem = "No preview: the generator script did not load.";
                }
                else
                {
                    problem = "The preview needs the ls_bridge library. Run build.cmd with Unity closed.";
                }
            }
            if (game.LevelFiles.Count > 0)
            {
                LevelLoad load = LevelFile.Load(game, Path.Combine(ToolState.RepoRoot, "levels", game.LevelDir, game.LevelFiles[0]));
                if (load.Ok)
                {
                    problem = "";
                    return load.Level;
                }
            }
            if (problem.Length == 0) problem = "No preview for this game yet.";
            return null;
        }
    }
}
