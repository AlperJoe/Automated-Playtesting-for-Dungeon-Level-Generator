// The almanac inside the Vanguard window: every research decision behind the
// tool, with its reason. The book button on the expedition page opens it, and
// BACK or Esc closes it.
//
// At the top, the vanguard: Albert the Scout and the three agents, with their
// portraits. Then five stages. Each stage says what it had to build (its
// motivation) and lists its decisions, each with a Decision and a Why. The
// first stage shows the game's rules with the game's pictures, and the third
// shows where each agent stands on its axis, with its portrait at that place.
//
// The words are the same as on the almanac page in the repository
// (docs/almanac/template.html); a change in one belongs in the other too.

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class AlmanacScreen
    {
        class Decision
        {
            public string Id, Text, Why;
            public Decision(string id, string text, string why)
            {
                Id = id;
                Text = text;
                Why = why;
            }
        }

        class Stage
        {
            public string Number, Title, Motivation;
            public Decision[] Decisions;
        }

        static readonly Stage[] Stages =
        {
            new Stage
            {
                Number = "01", Title = "THE GAME",
                Motivation = "The generator only makes maps. Turn them into a game that the agents can play and a solver can check.",
                Decisions = new[]
                {
                    new Decision("1.1", "Use MiniDungeons as the test game.",
                        "I wanted common ground with earlier research. The task was simple, but I still checked the published work, and every article I checked used MiniDungeons."),
                    new Decision("1.2", "Add a solver that checks whether monsters and items block the way to the exit.",
                        "Bojan's generator always makes a way to the exit, but monsters and items can still block it. The solver checks this, so the tool follows the game's mechanics."),
                    new Decision("1.3", "Keep the game's rules, and let the solver count damage in four ways: random, best case (5), average case (9) and worst case (14).",
                        "The tool is made for MiniDungeons, so I kept its rules. Damage is random, so one roll shows only one possible game. The four ways show how much a level depends on luck."),
                },
            },
            new Stage
            {
                Number = "02", Title = "ONE AGENT FOR EVERY PLAYER",
                Motivation = "Build one agent that plays a level the way a kind of player would.",
                Decisions = new[]
                {
                    new Decision("2.1", "The agent sees the whole map, but not the monsters' damage rolls.",
                        "The agent should play with the same view as the player. The player sees the whole map, but learns a monster's damage only in the fight. Liapis et al. (2015) give their personas the same view."),
                    new Decision("2.2", "One agent plays every persona. A persona is one kind of player, written as a list of weights.",
                        "A weight says how much a player values one event, such as a step, killing a monster, taking a treasure, dying or reaching the exit. A player's play sits somewhere between the game's motivations, like a colour mixed from red, green and blue. Mixing the weights in one list gives a mixed player. Mixing the moves of separate agents does not."),
                },
            },
            new Stage
            {
                Number = "03", Title = "PERSONAS ON AXES",
                Motivation = "Give each agent one clear want, so its result says one thing about the level.",
                Decisions = new[]
                {
                    new Decision("3.1", "The personas are the ends of axes. All of them start from one neutral player, and each moves one weight to one end of an axis.",
                        "I want to turn the motivations into spectra, with opposite players at the two ends. On the generated levels, two weights change the play on their own, the fight weight and the treasure weight. The step weight and the death weight change almost nothing on their own, because a player who wants nothing else already takes the shortest way. They change how much a player pays for what it wants. Each axis can later become a designer parameter, tested by its two ends."),
                    new Decision("3.2", "Start with three personas from Holmgård et al. (2014): the shortcut runner, the monster killer and the treasure hunter. The neutral player is their Exit persona, which loses 0.01 for each step and gets 0.5 for the exit.",
                        "These are the motivations I see in MiniDungeons, and the weights come from published work. The coward, the other end of the fight axis, is switched off and kept for later."),
                    new Decision("3.3", "Each agent cares only about its own axis and about staying alive. Everything else costs it nothing.",
                        "Each agent then tests one thing about a level. If the runner also avoided fights, its result would mix speed and fights, and I could not tell which one caused it. A player who cares about two things is a mix of weights."),
                },
            },
            new Stage
            {
                Number = "04", Title = "STAYING ALIVE",
                Motivation = "Make every agent play like a careful player who wants to live.",
                Decisions = new[]
                {
                    new Decision("4.1", "Dying costs every persona 10, more than anything a level can give.",
                        "No persona should trade its life for points. Holmgård et al. (2018) also give every persona a death penalty. On the generated levels, -10 and -1 gave the same results, and -10 also covers a level where a persona could gain more than 1 before dying."),
                    new Decision("4.2", "Every persona gets 0.003 for each HP left at the exit.",
                        "Without it, the HP left at the exit counted for nothing, so the agents walked past potions while they were hurt. A player keeps HP as a margin for what comes later. With 0.003, a potion's 10 HP is worth more than a detour of one tile for the neutral player, and less than that detour for the runner, so the runner keeps its hurry. The treasure hunter then walked past a potion while hurt in 36 of 300 games instead of 84, and no measured result got worse. This weight is my addition."),
                    new Decision("4.3", "Every persona assumes the worst damage, 14, for a monster it has not fought.",
                        "With the average damage, 9, the monster killer died in 118 of 300 levels, every time from a monster that hit harder than 9. Assuming the worst keeps a margin of HP, like a careful player. The killer then died in 5 levels and still killed 6.9 of 8 monsters. All personas keep the same assumption, so they differ only in their weights."),
                },
            },
            new Stage
            {
                Number = "05", Title = "CHOOSING A MOVE",
                Motivation = "Turn the weights into moves without training, fast enough to test many levels.",
                Decisions = new[]
                {
                    new Decision("5.1", "The agent picks its next target by trying the seven strategies of Holmgård et al. (2014) on a copy of the game, and it scores each result with its weights.",
                        "The seven strategies are the nearest monster, and the nearest treasure, potion and exit, each by the shortest way and by the way with the fewest monsters. Holmgård et al. (2014) turned the weights into play by training, and I do not train agents. Trying each strategy on a copy turns the weights into a choice directly, in a few milliseconds per game. A choice is needed in most levels, because 61% of the treasures in the generated levels are behind at least one monster."),
                    new Decision("5.2", "Every persona plans two targets ahead.",
                        "With one target ahead, the monster killer could not see \"a potion first, then more fights\". It killed 5.3 of 8 monsters and drank 2.2 of 4 potions. With two targets ahead, it kills 6.9 and drinks 3.7."),
                    new Decision("5.3", "When two plans score the same, the agent takes the one that loses less HP.",
                        "The agent's goal does not care which plan it takes, and no player takes damage for nothing. Without this rule, the runner and the hunter sometimes took a way past a monster when a way of the same length had none."),
                },
            },
        };

        static readonly string[,] Sources =
        {
            { "Holmgård, Liapis, Togelius and Yannakakis (2014). Evolving Personas for Player Decision Modeling.",
              "https://mail.antoniosliapis.com/papers/evolving_personas_for_player_decision_modeling.pdf" },
            { "Liapis, Holmgård, Yannakakis and Togelius (2015). Procedural Personas as Critics for Dungeon Generation.",
              "https://mail.antoniosliapis.com/papers/procedural_personas_as_critics_for_dungeon_generation.pdf" },
            { "Holmgård, Green, Liapis and Togelius (2018). Automated Playtesting with Procedural Personas through MCTS with Evolved Heuristics.",
              "https://arxiv.org/pdf/1802.06881" },
        };

        // ── The button ──────────────────────────────────────────────────────

        // The book on the expedition page that opens the almanac.
        public static VisualElement Button(PlaytesterWindow window)
        {
            var button = new VisualElement
            {
                tooltip = "The almanac: every decision behind Vanguard, with its reason.",
            };
            button.AddToClassList("vg-book-button");
            button.Add(new BookGlyph(46f));
            button.RegisterCallback<ClickEvent>(e => window.OpenAlmanac());
            Widgets.Pressable(button);
            return button;
        }

        // ── The screen ──────────────────────────────────────────────────────

        public static void Build(PlaytesterWindow window, VisualElement holder)
        {
            holder.Clear();
            GameDefinition game = window.State.Game;

            var bar = Widgets.Row("vg-alm__bar");
            bar.Add(Pages.IconButton(new Glyph(Glyph.Kind.Back, 20f), "BACK", window.CloseAlmanac,
                                     "Back to the tool (Esc).", "vg-icon-button--alm"));
            bar.Add(new BookGlyph(40f));
            bar.Add(Theme.Text("ALMANAC", "vg-stencil", "vg-alm__bar-title"));
            bar.Add(Widgets.Spacer());
            bar.Add(Theme.Text("Every decision behind the tool, with its reason.", "vg-body", "vg-alm__bar-line"));
            holder.Add(bar);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("vg-alm__scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            holder.Add(scroll);
            var column = new VisualElement();
            column.AddToClassList("vg-alm__column");
            scroll.Add(column);

            column.Add(Theme.Text("In an army, the vanguard is the group that goes ahead of everyone else. Vanguard does the same " +
                                  "for a dungeon level: a scout and three agents play it before any player does. This almanac " +
                                  "keeps every decision behind the tool, with its reason. The numbers come from 300 levels made " +
                                  "by the generator, where each persona plays each level once.", "vg-body", "vg-alm__intro"));
            column.Add(Squad(game));

            for (int i = 0; i < Stages.Length; ++i)
            {
                Stage stage = Stages[i];
                column.Add(StageHead(stage));
                if (i == 0) column.Add(GameRules(game));
                foreach (Decision d in stage.Decisions)
                {
                    column.Add(DecisionRow(d));
                    if (d.Id == "2.2") column.Add(Formula());
                }
                if (i == 2) column.Add(Axes());
            }
            column.Add(SourcesBlock());
        }

        // The Scout and the three agents, each with a portrait.
        static VisualElement Squad(GameDefinition game)
        {
            var row = Widgets.Row("vg-alm__squad");
            foreach (ScoutPanel.Member m in ScoutPanel.Members(game))
            {
                var card = new VisualElement();
                card.AddToClassList("vg-alm__member");
                var face = Theme.Picture(m.Portrait, 150, 180, "vg-alm__member-face");
                face.Add(Theme.Halftone("halftone-portrait", 5));
                card.Add(face);
                card.Add(Theme.Text(m.Rank, "vg-heavy", "vg-alm__member-role"));
                card.Add(Theme.Text(m.Name, "vg-stencil", "vg-alm__member-name"));
                card.Add(Theme.Text(m.Motto, "vg-body", "vg-alm__member-want"));
                row.Add(card);
            }
            return row;
        }

        static VisualElement StageHead(Stage stage)
        {
            var head = Widgets.Row("vg-alm__stage");
            var number = new VisualElement();
            number.AddToClassList("vg-alm__stage-number");
            number.Add(Theme.Text("STAGE", "vg-heavy", "vg-alm__stage-label"));
            number.Add(Theme.Text(stage.Number, "vg-stencil", "vg-alm__stage-value"));
            head.Add(number);
            var texts = new VisualElement();
            texts.AddToClassList("vg-alm__stage-texts");
            texts.Add(Theme.Text(stage.Title, "vg-stencil", "vg-alm__stage-title"));
            texts.Add(Theme.Text("MOTIVATION", "vg-heavy", "vg-alm__label", "vg-alm__label--brass"));
            texts.Add(Theme.Text(stage.Motivation, "vg-body", "vg-alm__motivation"));
            head.Add(texts);
            return head;
        }

        static VisualElement DecisionRow(Decision d)
        {
            var row = Widgets.Row("vg-alm__decision");
            row.Add(Theme.Text(d.Id, "vg-heavy", "vg-alm__decision-id"));
            var body = new VisualElement();
            body.AddToClassList("vg-alm__decision-body");
            body.Add(Theme.Text("DECISION", "vg-heavy", "vg-alm__label"));
            body.Add(Theme.Text(d.Text, null, "vg-alm__decision-text"));
            body.Add(Theme.Text("WHY", "vg-heavy", "vg-alm__label", "vg-alm__label--brass", "vg-alm__label--why"));
            body.Add(Theme.Text(d.Why, "vg-body", "vg-alm__why"));
            row.Add(body);
            return row;
        }

        // The score of a game, under decision 2.2.
        static VisualElement Formula()
        {
            var box = new VisualElement();
            box.AddToClassList("vg-alm__formula");
            box.Add(Theme.Text("U = Σ w<sub>i</sub> n<sub>i</sub>", "vg-body", "vg-alm__formula-text"));
            box.Add(Theme.Text("The score of a game. Each event's count n is multiplied by its weight w, and the results are " +
                               "added up. This follows Holmgård et al. (2014).", "vg-body", "vg-alm__formula-line"));
            return box;
        }

        // The game's rules in one strip, with the game's own pictures.
        static VisualElement GameRules(GameDefinition game)
        {
            var box = new VisualElement();
            box.AddToClassList("vg-alm__rules");
            var row = Widgets.Row("vg-alm__rules-row");
            string[,] rules =
            {
                { "hero", "HERO", "Starts with 40 HP. The game is lost at 0 HP." },
                { "monster", "MONSTER", "Hits for 5 to 14 HP, rolled once for each monster when the level loads." },
                { "potion", "POTION", "Heals 10 HP, never above 40." },
                { "treasure", "TREASURE", "Gives 1 point." },
                { "exit", "EXIT", "Reaching it alive wins the level." },
            };
            for (int i = 0; i < rules.GetLength(0); ++i)
            {
                ObjectDef o = game.FindObject(rules[i, 0]);
                var rule = Widgets.Row("vg-alm__rule");
                if (o != null) rule.Add(new IconElement(game.Id, o.Look, 40f));
                var texts = new VisualElement();
                texts.AddToClassList("vg-alm__rule-texts");
                texts.Add(Theme.Text(rules[i, 1], "vg-heavy", "vg-alm__rule-name"));
                texts.Add(Theme.Text(rules[i, 2], "vg-body", "vg-alm__rule-line"));
                rule.Add(texts);
                row.Add(rule);
            }
            box.Add(row);
            box.Add(Theme.Text("Every level is 12 × 12 tiles, with 8 monsters, 7 treasures and 4 potions. The player sees the " +
                               "whole map, but learns a monster's damage only in the fight.", "vg-body", "vg-alm__rules-note"));
            return box;
        }

        // ── Where each agent stands ─────────────────────────────────────────

        static VisualElement Axes()
        {
            var block = new VisualElement();
            block.AddToClassList("vg-alm__axes");
            block.Add(Theme.Text("WHERE EACH AGENT STANDS", "vg-stencil", "vg-alm__axes-title"));
            block.Add(Theme.Text("Every agent starts as the same neutral player, who only wants to reach the exit. Each agent then " +
                                 "changes one weight. Each row below is one weight: the neutral player sits on the left or in " +
                                 "the middle, and the agent sits where its weight is. The question under the weight's name is " +
                                 "what that agent tests in a level.", "vg-body", "vg-alm__axes-lead"));
            block.Add(Axis("FIGHT", "How many fights does the level offer?", "POINTS FOR EACH MONSTER",
                           Stop.Off("Coward", "-0.1 a fight"), Stop.Dot("Neutral", "0"),
                           Stop.Faces("Bruno, the killer", "+1 a kill", "agent-killer")));
            block.Add(Axis("TREASURE", "How much treasure can be reached?", "POINTS FOR EACH TREASURE",
                           Stop.Dot("Neutral", "0"), null, Stop.Faces("Greta, the hunter", "+1 a treasure", "agent-hunter")));
            block.Add(Axis("HURRY", "How fast can the exit be reached?", "POINTS FOR EACH STEP",
                           Stop.Dot("Neutral", "-0.01 a step"), null, Stop.Faces("Rosa, the runner", "-0.02 a step", "agent-runner")));
            block.Add(Axis("CARE", "Can it be done alive?", "POINTS FOR DYING AND FOR HP LEFT",
                           Stop.Dot("Reckless", "dying costs 0"), null,
                           Stop.Faces("Careful, all three", "dying costs 10, +0.003 a HP", "agent-runner", "agent-killer", "agent-hunter")));
            block.Add(Theme.Text("Fight and treasure change where an agent goes. Hurry and care change how much it pays for what " +
                                 "it wants, so on their own they change almost nothing.", "vg-body", "vg-alm__axes-note"));
            return block;
        }

        // One place on an axis: a dot, a switched-off persona, or portraits.
        class Stop
        {
            public string Name, Value;
            public string[] Pictures;   // portraits at this place, or null
            public bool SwitchedOff;    // a persona that is switched off

            public static Stop Dot(string name, string value) => new Stop { Name = name, Value = value };
            public static Stop Off(string name, string value) => new Stop { Name = name, Value = value, SwitchedOff = true };
            public static Stop Faces(string name, string value, params string[] faces) =>
                new Stop { Name = name, Value = value, Pictures = faces };
        }

        static VisualElement Axis(string name, string question, string unit, Stop left, Stop middle, Stop right)
        {
            var row = Widgets.Row("vg-alm__axis");
            var names = new VisualElement();
            names.AddToClassList("vg-alm__axis-names");
            names.Add(Theme.Text(name, "vg-stencil", "vg-alm__axis-name"));
            names.Add(Theme.Text(question, "vg-body", "vg-alm__axis-question"));
            names.Add(Theme.Text(unit, "vg-heavy", "vg-alm__axis-unit"));
            row.Add(names);

            var track = new VisualElement();
            track.AddToClassList("vg-alm__track");
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.AddToClassList("vg-alm__track-line");
            track.Add(line);
            track.Add(StopElement(left, "vg-alm__stop--left"));
            if (middle != null) track.Add(StopElement(middle, "vg-alm__stop--middle"));
            track.Add(StopElement(right, "vg-alm__stop--right"));
            row.Add(track);
            return row;
        }

        static VisualElement StopElement(Stop stop, string place)
        {
            var e = new VisualElement();
            e.AddToClassList("vg-alm__stop");
            e.AddToClassList(place);
            var mark = Widgets.Row("vg-alm__mark");
            if (stop.Pictures != null)
            {
                bool several = stop.Pictures.Length > 1;
                foreach (string face in stop.Pictures)
                {
                    var picture = Theme.Picture(face, several ? 48 : 60, several ? 48 : 60, "vg-alm__face");
                    if (several) picture.AddToClassList("vg-alm__face--small");
                    mark.Add(picture);
                }
            }
            else if (stop.SwitchedOff)
            {
                var off = new VisualElement();
                off.AddToClassList("vg-alm__off");
                off.Add(Theme.Text("OFF", "vg-heavy", "vg-alm__off-text"));
                mark.Add(off);
            }
            else
            {
                var dot = new VisualElement();
                dot.AddToClassList("vg-alm__dot");
                mark.Add(dot);
            }
            e.Add(mark);
            e.Add(Theme.Text(stop.Name, null, "vg-alm__stop-name"));
            e.Add(Theme.Text(stop.Value, "vg-body", "vg-alm__stop-value"));
            return e;
        }

        static VisualElement SourcesBlock()
        {
            var block = new VisualElement();
            block.AddToClassList("vg-alm__sources");
            block.Add(Theme.Text("SOURCES", "vg-stencil", "vg-alm__axes-title"));
            for (int i = 0; i < Sources.GetLength(0); ++i)
            {
                string url = Sources[i, 1];
                var source = Theme.Text(Sources[i, 0], "vg-body", "vg-alm__source");
                source.tooltip = "Opens " + url;
                source.RegisterCallback<ClickEvent>(e => Application.OpenURL(url));
                block.Add(source);
            }
            return block;
        }

        // ── The book ────────────────────────────────────────────────────────

        // A closed book in the poster colours: a red cover with a dark spine,
        // the bone pages showing at the side, a brass frame and chevron on
        // the cover, and a brass ribbon hanging out at the bottom.
        public class BookGlyph : VisualElement
        {
            public BookGlyph(float size)
            {
                style.width = size;
                style.height = size;
                style.flexShrink = 0;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            void Draw(MeshGenerationContext ctx)
            {
                Rect r = contentRect;
                if (r.width <= 0 || r.height <= 0) return;
                Painter2D p = ctx.painter2D;
                float s = Mathf.Min(r.width, r.height);
                Vector2 o = new Vector2(r.x + (r.width - s) / 2f, r.y + (r.height - s) / 2f);
                Vector2 At(float x, float y) => o + new Vector2(x * s, y * s);

                void Fill(Color c, params Vector2[] points)
                {
                    p.fillColor = c;
                    p.BeginPath();
                    p.MoveTo(points[0]);
                    for (int i = 1; i < points.Length; ++i) p.LineTo(points[i]);
                    p.ClosePath();
                    p.Fill();
                }

                // the ribbon, behind the book
                Fill(Theme.Brass, At(0.58f, 0.80f), At(0.68f, 0.80f), At(0.68f, 0.99f), At(0.63f, 0.93f), At(0.58f, 0.99f));
                // the pages, showing at the right and the bottom
                Fill(Theme.Bone, At(0.24f, 0.12f), At(0.86f, 0.12f), At(0.86f, 0.88f), At(0.24f, 0.88f));
                // the cover and its spine
                Fill(Theme.Blood, At(0.14f, 0.06f), At(0.78f, 0.06f), At(0.78f, 0.84f), At(0.14f, 0.84f));
                Fill(Theme.BloodDark, At(0.14f, 0.06f), At(0.25f, 0.06f), At(0.25f, 0.84f), At(0.14f, 0.84f));
                // a brass frame on the cover
                p.strokeColor = Theme.Brass;
                p.lineWidth = Mathf.Max(1.5f, s * 0.035f);
                p.lineJoin = LineJoin.Miter;
                p.BeginPath();
                p.MoveTo(At(0.33f, 0.15f));
                p.LineTo(At(0.70f, 0.15f));
                p.LineTo(At(0.70f, 0.75f));
                p.LineTo(At(0.33f, 0.75f));
                p.ClosePath();
                p.Stroke();
                // two brass chevrons, like the Scout's rank
                for (int k = 0; k < 2; ++k)
                {
                    float y = 0.33f + k * 0.15f;
                    Fill(Theme.Brass, At(0.39f, y + 0.08f), At(0.515f, y), At(0.64f, y + 0.08f), At(0.64f, y + 0.14f),
                         At(0.515f, y + 0.06f), At(0.39f, y + 0.14f));
                }
            }
        }
    }
}
