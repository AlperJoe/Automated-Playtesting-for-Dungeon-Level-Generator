// The methodology inside the Vanguard window: every research decision behind
// the tool, with its reason. The book button on the expedition page opens it,
// and BACK or Esc closes it. On screen it is the Methodology; the code keeps
// its first name, the almanac.
//
// At the top, a claim and the vanguard: Albert the Scout and the agents, the
// coward among them, with their portraits. Then fourteen stages. Each stage says what it had to build (its
// motivation) and lists its decisions, each with a Decision and a Why. The
// first stage shows the game's rules with the game's pictures, and the third
// shows where each agent stands on its axis, with its portrait at that place.
// The sixth starts with the fight scale and its three reference players, and
// the seventh with how the designer asks for a level. The eighth and ninth
// have charts of the scales, made from the measurements. Future work comes
// before the sources.
//
// The words are the same as on the build log page in the repository
// (docs/almanac/log-template.html); a change in one belongs in the other too.

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class AlmanacScreen
    {
        // A decision and its reason. Each can have several paragraphs, split
        // by an empty line; the first paragraph of the decision is its
        // headline. A paragraph "[strategies]" or "[depth]" is a table.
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
                        "I wanted common ground with earlier research. The closest earlier work, Liapis et al. (2015), used personas to judge generated MiniDungeons levels. Their levels have the same size and the same 8 monsters, 7 treasures and 4 potions as mine, so my results can be compared with theirs."),
                    new Decision("1.2", "Add a solver that checks whether a level can be completed alive.",
                        "The generator guarantees a path to the exit, but having a path does not mean the player can survive it. The solver checks whether the player can reach the exit under the game's rules. In the tool, the solver is the Scout, Albert."),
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
                    new Decision("3.2",
                        "Start with three personas from Holmgård et al. (2014): the shortcut runner, the monster killer and the treasure hunter. The neutral player is their Exit persona, which loses 0.01 for each step and gets 0.5 for the exit.",
                        "These are the motivations I see in MiniDungeons, and the weights come from published work. The coward, the other end of the fight axis, joined later as the 0 end of the fight scale (stage 06). The killer moved to the other end of that scale, and its weight changed from 1 to 0.75 a kill. The runner and the hunter later became the two ends of the treasure scale (stage 08). The runner then lost 0.03 a step and expected 14 damage, and the hunter got 0.75 a treasure."),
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
                    new Decision("4.2",
                        "Every persona gets 0.003 for each HP left at the exit. The coward gets 0.05.",
                        "Without it, the HP left at the exit counted for nothing, so the agents walked past potions while they were hurt. A player keeps HP as a margin for what comes later. With 0.003, a potion's 10 HP is worth more than a detour of one tile for the neutral player, and less than that detour for the runner, so the runner keeps its hurry. The treasure hunter then walked past a potion while hurt in 36 of 300 games instead of 84, and no measured result got worse. This weight is my addition.\n\n" +
                        "The coward gets 0.05, because it heals when it is hurt (6.4)."),
                    new Decision("4.3",
                        "Each persona expects one amount of damage from a monster it has not fought. Every persona expects the worst, 14, except the killer (6.6).",
                        "With the average damage, 9, the monster killer died in 118 of 300 levels, every time from a monster that hit harder than 9. Expecting the worst keeps a margin of HP, like a careful player.\n\n" +
                        "The damage a persona expects is a number called Risk. It runs from the best case (0, damage 5) to the worst case (1, damage 14). Damage is a whole number, so Risk changes the agent only at whole steps of damage. This lets a player on the fight scale expect less or more."),
                    new Decision("4.4",
                        "When every plan ends in death with the agent's own damage guess, the agent asks the solver for a way to the exit that it survives with the same guess. It walks that way to the next thing on it and then chooses again. Only when there is no such way does it hope for less damage.",
                        "All 5 deaths of the old killer came after this kind of dead end. In 4 of them, the solver could survive the level even when every monster hit 14. With this rule the killer, still expecting 14 at the time, died in 2 of 300 levels instead of 5. No way survives those two levels at 14. The time per game did not change.\n\n" +
                        "Planning three targets ahead everywhere also cut the deaths, to 3, but it made each game about three times slower."),
                },
            },
            new Stage
            {
                Number = "05", Title = "CHOOSING A MOVE",
                Motivation = "Turn the weights into moves without training, fast enough to test many levels.",
                Decisions = new[]
                {
                    new Decision("5.1",
                        "Before moving, the agent evaluates different targets in the dungeon. A target can be a monster, a treasure, a potion or the exit.\n\n" +
                        "However, choosing a target is not enough. There can be different ways to reach the same target. For example, the shortest path to a treasure may pass through a monster, while a longer path may avoid it.\n\n" +
                        "To consider these possibilities, the agent uses seven strategies:\n\n" +
                        "[strategies]\n\n" +
                        "The agent simulates each strategy on a copy of the current game without changing the real game. It then evaluates the predicted outcome using its persona weights.",
                        "The same path can have a different value for each persona. Fighting a monster may be beneficial for the monster killer, but the runner may prefer to avoid spending extra steps.\n\n" +
                        "This approach allows the same decision-making system to produce different play styles by changing the weights rather than creating a separate algorithm for each persona.\n\n" +
                        "The seven strategies come from Holmgård et al. (2014). Instead of training agents, I evaluate the possible outcomes directly."),
                    new Decision("5.2",
                        "The agent evaluates sequences of two targets instead of evaluating each target in isolation.\n\n" +
                        "For example, rather than only considering whether to collect a potion, the agent also considers what it could do after collecting that potion.",
                        "An action may not be particularly valuable on its own, but it can make another action possible.\n\n" +
                        "Consider a monster killer with 10 HP. There is a potion nearby and a monster that could deal 14 damage.\n\n" +
                        "Fighting the monster immediately would be too dangerous. Collecting the potion restores 10 HP, but does not directly contribute to the monster killer's main goal of killing monsters.\n\n" +
                        "By planning two targets ahead, the agent can evaluate collecting the potion and then fighting the monster as a single plan. It can recognise that collecting the potion helps it achieve its main goal.\n\n" +
                        "This improvement was also visible in the test results:\n\n" +
                        "[depth]\n\n" +
                        "Planning two targets ahead allows the agent to consider not only the immediate value of an action, but also what that action makes possible."),
                    new Decision("5.3", "When two plans score the same, the agent takes the one that loses less HP.",
                        "The agent's goal does not care which plan it takes, and no player takes damage for nothing. Without this rule, the runner and the hunter sometimes took a way past a monster when a way of the same length had none."),
                    new Decision("5.4",
                        "A thing that would change nothing now is no target, and the agent's ways go around it when they can. A potion at full HP is such a thing. When the potion lies on every way, the agent walks over it.",
                        "The agents drank potions at full HP because the potions lay on their way. In 3 of the old killer's 5 deaths, it had drunk a potion at 40 HP earlier. Now every persona drinks fewer potions at full HP, and most of the rest cannot be walked around. A hurt agent still takes a nearby potion, through the value of HP left.\n\n" +
                        "I rejected a reward for each potion, because it pays for drinking at full HP. With 0.05 a potion, the coward's potions drunk at full HP doubled."),
                },
            },
            new Stage
            {
                Number = "06", Title = "FROM COWARD TO KILLER",
                Motivation = "Turn the fight axis into one scale, so that any player from a coward to a killer can play a level.",
                Decisions = new[]
                {
                    new Decision("6.1",
                        "The fight scale runs from 0 to 100, with three reference players. The coward is at 0, the regular player at 50 and the killer at 100. A player between two of them moves every weight in a straight line between those two.",
                        "So the player at 25 has every weight halfway between the coward's and the regular player's. Three reference players give the middle of the scale a player of its own, and each half only blends two neighbours.\n\n" +
                        "An extra fight is a fight beyond the fewest needed to reach the exit. On the 300 levels, the extra fights never drop and the HP at the exit never rises as the point goes up:\n\n" +
                        "[scale]\n\n" +
                        "The two halves change different things. Few monsters can be avoided on these levels, so between 0 and 50 the fights hardly change. That half changes how much the player heals and how far it walks. Between 50 and 100, most of the change in fights comes between 50 and 70. At 75 the expected damage drops from 14 to 13, and the deaths go from 2 to 7."),
                    new Decision("6.2",
                        "Each reference player is built from its purpose, and is described by behaviour a person can recognise. A weight changes along the scale only when it adds such behaviour.",
                        "The aim is levels that players with different behaviours play in humanlike ways. A count such as half of the fights says what an agent does, and nothing about who it is. Without games played by people, I cannot measure whether an agent plays like a person. What I can measure is that the behaviours differ from each other and can be described.\n\n" +
                        "The step (-0.01), the exit (0.5), treasure (0), dying (-10) and the planning depth (2) stay the same along the scale. So the scale changes how a player plays and keeps how well it plans. Zhao et al. (2020) call these two sides of a player its style and its skill. For the coward, dying at -1, -10 and -100 gave the same games."),
                    new Decision("6.3",
                        "An end of the scale sits where turning a want up changes nothing more. When turning it up starts a sudden jump against the player's character, the end stops just before the jump.",
                        "Past that point the scale would have a part that does nothing. The killer's fight weight stops at 0.75, because 0.75, 1 and 2 gave the same games. The coward's keep-away weight stops at -0.3. Up to there, its extra fights rose slowly, to 13 in 300 games. At -0.5 they jumped to 31, because the coward began to fight monsters to clear its way."),
                    new Decision("6.4",
                        "The coward fears monsters. It avoids every fight it can (-0.1 a fight), keeps away from monsters (-0.3 for each step beside one) and heals when it is hurt (0.05 for each HP left at the exit). It expects 14 damage.",
                        "In MiniDungeons, monsters are the only thing that takes HP, and potions are the only thing that gives it. So fear of monsters can show in four ways. The player fights less, keeps away, heals, or expects harder hits. Of the monsters on the runner's way, only about 33 in 300 levels can be avoided. But the runner walks right beside a monster in 240 of 300 levels, and every level has 4 potions. So keeping away and healing show the most. Expecting harder hits changed nothing once the coward healed, so it expects 14 like the regular player.\n\n" +
                        "Keeping away is a new weight. The score recorded for a game counts it the same way the agent's planning does. The coward walks beside a monster 3.30 times per game, slightly less than the runner (3.34), although it walks further. It has 13 extra fights in 300 games, fewer than half of the runner's 33."),
                    new Decision("6.5",
                        "The regular player has no wish about monsters. It fights what is on its way when a way around costs more than the fight. It expects 14 damage.",
                        "The regular player is the neutral player of stage 3 with the care of stage 4, so dying costs it 10 and each HP left gives it 0.003. The scale runs from fear to desire, so its middle wants neither, and each want of the axis is at 0. It has 0.08 extra fights per game and walks the runner's way in 262 of 300 levels. In these levels, a player who wants nothing else already takes short ways."),
                    new Decision("6.6",
                        "The killer hunts almost every monster, far ones too (0.75 a kill). It drinks potions to keep fighting, and it expects 14 damage.",
                        "0.75 is where fighting stops growing (6.3). Without a value for HP left, the killer drank fewer potions and fought less, because a potion is worth something only through HP left. So it keeps 0.003. It expects 14, like every persona, so the scales differ only in what each player wants. How bold a player is could become a scale of its own later. The killer then dies in 2 of 300 levels."),
                    new Decision("6.7",
                        "On the Vanguard tab, the killer's report has the fight scale. The player at any point from 0 to 100 plays the level, with its own report, its way on the map and WATCH.",
                        "The Vanguard tab is where the agents already play the level, so a designer can see in the same place how a more careful or a braver player gets through. Between two reference players the portrait shows both of them, split where the player stands. The player plays the level when the handle is let go, so dragging stays smooth."),
                },
            },
            new Stage
            {
                Number = "07", Title = "ONE SETTING FOR THE DESIGNER",
                Motivation = "Choose one thing a designer asks for. Decide which agents test it and which of their results count. The generator uses this rule from the next stage on.",
                Decisions = new[]
                {
                    new Decision("7.1",
                        "The designer sets how many extra fights a fighter finds, as a range, for example 3 to 5. Extra fights are fights beyond the fewest needed to reach the exit.",
                        "It comes from a designer idea, a level with a lot of fighting that a coward can still play. The rule Monsters you must fight already counts the fewest fights, without any agent. How many fights a fighter finds while it manages its HP and potions can only be learned by playing.\n\n" +
                        "The other rules with a lowest and a highest number already use a range, so this one does too. A range three numbers wide, such as 3 to 5, is a target of 4 give or take one. On the 300 levels, with the coward keeping 30 HP (7.2), these ranges pass this many levels. The last column says how often 50 tries find such a level:\n\n" +
                        "[targets]\n\n" +
                        "Low numbers are rare, because the generator puts 8 monsters in every level. So the highest number starts at 3. Like the other rules, a number is offered when 50 tries find a level at least 70% of the time. A highest number of 2 finds one in 57% of searches, and 3 in 96%. Every lowest number up to 8 is offered."),
                    new Decision("7.2",
                        "The killer and the coward play every new level. The level passes when the killer finds that many extra fights and reaches the exit, and the coward reaches the exit with at least 30 of 40 HP.",
                        "The two ends of the scale test the two sides of the idea. The level offers fights to a player who wants them, and it lets a player who fears monsters get through. Both games together take about 15 ms per level. The setting always uses these two ends. The fight scale on the Vanguard tab (6.7) only shows how a player at another point plays the level.\n\n" +
                        "The coward's limit is there so that a level made for fights still lets a coward through. It keeps 30 of its 40 HP, three quarters. With 20, the limit removed only 9 of the 300 levels. With 30 it removes 66. The coward's HP at the exit falls with the fights the hero must fight, from 40.0 on average with none to 31.0 with three and 25.7 with four. So the limit mostly removes levels that force fights. The designer can change the number. It sits small on the rule, and the rule uses 30 when the designer leaves it.\n\n" +
                        "[chart-coward]\n\n" +
                        "Liapis et al. (2015) also let personas judge generated MiniDungeons levels. There, one persona at a time pushes the levels towards its highest score, such as the most kills. Here the designer sets the target, and two opposite players test each level together.\n\n" +
                        "I rejected two other settings. How much the player must fight needs no agent, so the agents would add nothing. Different games for different players needs a threshold for how different, and it is harder for a designer to picture."),
                    new Decision("7.3",
                        "Each level is played once, with damage rolled from the level's own number.",
                        "The tool promises one level that meets the target, and chance plays a part, as in the game. With 10 rolls per level, the killer's kill count changed in 295 of 300 levels. Playing 10 rolls would make the search ten times slower. Liapis et al. (2015) play each level 10 times, because they score a level by its average over games."),
                    new Decision("7.4",
                        "The agents play last. In the search, they play only on a level that keeps every other rule, and the coward plays only when the killer passed. On the level the tool shows, both always play.",
                        "Playing costs more than the other rules. Over 100 searches with the rule at 3 to 5, a search took 3.3 tries and 125 ms on average, against 1 try and 26 ms with the rule off. A level that already broke a rule is thrown away, so its games would say nothing. The designer still sees both games on the level that is shown."),
                },
            },
            new Stage
            {
                Number = "08", Title = "FROM RUNNER TO HUNTER",
                Motivation = "Turn the treasure axis into a second scale with the same shape, so that any player from a runner to a hunter can play a level.",
                Decisions = new[]
                {
                    new Decision("8.1",
                        "The treasure scale runs from the runner (0) through the regular player (50) to the hunter (100). It is built like the fight scale.",
                        "Fight and treasure are the only two weights that change the play on their own (3.1). Hurry alone changes little, because the regular player already takes the shortest way (6.5). So hurry becomes the low end of the treasure scale. The scale runs from a player who goes out of its way for nothing to one who goes out of its way for every treasure."),
                    new Decision("8.2",
                        "The runner loses 0.03 a step and expects 14 damage. Its other weights are the regular player's.",
                        "Hurry stops changing anything at -0.03 a step, because -0.03 to -0.3 gave the same games. At -0.03 the runner skips the potion detours the regular player takes. Valuing HP left at 0 gave exactly the same games, so healing is not a separate want.\n\n" +
                        "It expects 14, like every persona, so it does not cut through monsters to save steps. How bold a player is could become a scale of its own later.\n\n" +
                        "[runner]"),
                    new Decision("8.3",
                        "The hunter gets 0.75 a treasure.",
                        "0.75, 1, 2 and 4 a treasure gave the same games. So the end stops at 0.75, by the same rule that stopped the killer at 0.75 a kill (6.3)."),
                    new Decision("8.4",
                        "On the Vanguard tab, the hunter's report has the treasure scale, as the killer's report has the fight scale. Each scale keeps its own point. The tab shows three members: the Scout, the fight scale and the treasure scale.",
                        "The reasons are the same as for the fight scale (6.7). The runner is the 0 end of the treasure scale, so the designer reaches it by moving that handle, as the coward is reached on the fight scale. A separate runner member would show the same player twice."),
                },
            },
            new Stage
            {
                Number = "09", Title = "A HANDLE THAT MOVES EVENLY",
                Motivation = "Make every move of a scale's handle change the play, so the designer sees that it has an effect.",
                Decisions = new[]
                {
                    new Decision("9.1",
                        "Each scale's handle is bent. Each step of 5 of the handle gets the point where the play has made the same share of its change in that half. Below 50 the change is read from what that half is about, the HP at the exit on the fight scale and the steps on the treasure scale. Above 50 it is read from the extra fights and the treasures. The reference players stay at 0, 50 and 100.",
                        "With a straight mix, the fight scale had made 84% of its change in extra fights by 70, and the treasure scale 97% of its change in treasure. The last 30 points of the handle changed almost nothing. With the bend, the extra fights grow by about 0.5 for each step of 5 of the handle, and the treasures by about 0.6 from 70 on. The dashed lines are the straight mix, and the red lines the bent handle, both on the 300 levels.\n\n" +
                        "[chart-fight]\n\n" +
                        "[chart-treasure]\n\n" +
                        "Le Pelletier de Woillemont et al. (2022) give their agent the target value of a measured behaviour instead of its weights, so that each control matches one measure. The bend does the same with the weights kept: the designer moves a handle in steps of play, and the tool finds the weights."),
                    new Decision("9.2",
                        "The bend is measured on the 300 levels. The point for each step is first placed between two whole points, then found by halving that gap six times, playing the levels each time.",
                        "The change can jump inside one point, because many levels change their way at the same weight. On the treasure scale the treasure went from 1.15 at 51 to 2.36 at 52. A straight line between whole points missed these jumps.\n\n" +
                        "Some jumps cannot be split at all. A treasure becomes worth a detour of 2 more steps about every 1.33 points above 50, and the expected damage moves only in whole steps (4.3), at 8.3, 25 and 41.7 on the runner's half. So a few steps of the handle change more than others, and on the runner's half some steps change nothing. That half moves only 1.3 steps in all.\n\n" +
                        "The bend fits the generator's average level, so on one level the change can come a little earlier or later. A new generator must be measured again (Playtester.Tests --scales)."),
                },
            },
            new Stage
            {
                Number = "10", Title = "A RULE FOR EACH SCALE",
                Motivation = "Give the treasure scale a designer setting like the fight rule, and build the rules so that the next one needs no new code. The rules of this stage were replaced by the square on 30 December (stage 12).",
                Decisions = new[]
                {
                    new Decision("10.1",
                        "A rule that plays agents names its measures in the game definition. The fight rule names the extra fights for the killer and the HP left for the coward. A new rule is a new entry in the definition.",
                        "A game is data and a level generator. The agents, the scales and the rules read the same named measures, so the tool's code knows nothing about MiniDungeons. The same code already runs a second definition that is not MiniDungeons, in the tests. Before this, the fight rule's two measures were written in the code, so every new rule would have needed new code."),
                    new Decision("10.2",
                        "The designer sets how many extra steps the hunter walks for treasure, as a range, for example 30 to 60. An extra step is a step beyond the shortest way to the exit. The hunter must also reach the exit.",
                        "The hunter takes all 7 treasures in 267 of the 300 levels, so a range of treasures would pass almost every level. The extra steps spread from 10 to 98, and half of the levels give 34 to 60. The extra fights for treasure spread too, but they would measure the fight axis a second time, and each scale should test its own want (3.3).\n\n" +
                        "[chart-treasure-measures]\n\n" +
                        "It comes from a designer idea of its own, a level where treasure lures a hunter far from the shortest way."),
                    new Decision("10.3",
                        "The runner's way passes at most one treasure. Like the coward's HP, this is a quiet setting that the rule uses when the designer leaves it.",
                        "The runner walks the shortest way in 273 of 300 levels and reaches the exit in 299, so \"the runner gets through\" would say almost nothing. Few treasures on its way say that treasure is a choice. A player who does not go for it gets little. 206 of the 300 levels keep this."),
                    new Decision("10.4",
                        "The highest number of extra steps starts at 25, and the lowest number goes up to 80. With nothing changed the range is 30 to 60.",
                        "The limits are measured like the other rules. A number is offered when 50 tries find a level at least 70% of the time. A highest number of 20 finds one in 28% of searches and 25 in 74%. A lowest number of 80 finds one in 85% and 85 in 69%.\n\n" +
                        "Over 100 searches, a search took 2.5 tries and 92 ms with the treasure rule, 3.3 tries and 126 ms with the fight rule, and 7.4 tries and 311 ms with both. All searches found a level. With both rules, the treasure rule waits while the fight rule fails (7.4)."),
                    new Decision("10.5",
                        "Vanguard works for turn-based grid games whose objects change the hero's stats when the hero steps on them.",
                        "The agent plans over objects by their category on a grid with four directions, and the game's rules act when the hero steps on a tile. A game outside this family needs a new planner. Its rules and measures would still be data."),
                },
            },
            new Stage
            {
                Number = "11", Title = "DOES IT WORK?",
                Motivation = "Check, on levels the rules have not seen, that the rules deliver levels that play as intended, and find where they do not. This evaluation measured the rules of stage 10. The evaluation of the square is still open.",
                Decisions = new[]
                {
                    new Decision("11.1",
                        "The rules are evaluated on 100 searches for each setting, from new level numbers (200000 + i·97), with the command Playtester.Tests --evaluate.",
                        "The rules and the scales were measured on the 300 levels from 1000. New numbers show how the rules work on levels they have not seen. Every setting found a level in at least 96 of 100 searches.\n\n" +
                        "[evalrun]"),
                    new Decision("11.2",
                        "The first question is whether the levels change. It is answered without agents, from where the monsters and the treasures lie.",
                        "A high fight target picks levels where fights are a choice. With 6 to 8, 1.0 monster stands on every way, against 1.7 on the generator's levels, and 4.6 stand 3 or more steps off the way. A low target picks levels where monsters block the way, with 2.9 on every way. The treasure rule picks levels whose treasure lies farther from the way, 4.5 steps with 60 to 80 against 3.5, and fewer treasures lie on the way.\n\n" +
                        "[chart-eval-levels]\n\n" +
                        "These counts alone do not pick the same levels as the agents. On the generator's levels, the monsters that are not on every way match the killer's extra fights in only 38 of 100. Picking 3 to 5 by that count would find 22 levels, while the killer finds 3 to 5 extra fights in 45. The hunter's extra steps follow the treasures' distance only loosely (a correlation of 0.55). So the agents see what the counts miss."),
                    new Decision("11.3",
                        "The second question is whether players other than the two testers feel the change.",
                        "On the fight scale, the player at 75 has 1.2, 2.0 and 3.6 extra fights on levels made for 0 to 3, 3 to 5 and 6 to 8, against 2.7 on the generator's levels. Cautious players keep more HP on levels made for many fights, because fewer fights are forced. The player at 25 ends with 28.9 HP on 0 to 3 and 37.5 on 6 to 8.\n\n" +
                        "On the treasure scale, the player at 75 takes fewer treasures as the detours grow, 4.4, 3.7 and 3.4 against 4.1. Its steps hardly change, because it leaves the far treasures.\n\n" +
                        "[chart-eval-players]"),
                    new Decision("11.4",
                        "The third question is whether a rule's promise holds when the damage is rolled again. Each delivered level is checked again with 10 other rolls.",
                        "The treasure rule (30 to 60) holds on 9.3 of 10 other rolls on average, and on all 10 in 82 of 100 levels. The fight rule (3 to 5) holds on 6.1 of 10, and on all 10 in only 23. The killer's extra fights depend on the damage it takes, so the fight rule's promise is tied to the level's own roll (7.3). With 6 to 8 it holds on 7.3 of 10, and with 0 to 3 on 3.1.\n\n" +
                        "[chart-eval-rolls]\n\n" +
                        "A rule that must hold on most rolls would play several rolls for each level, and the search would take about ten times as long. It is in Future work."),
                    new Decision("11.5",
                        "The fourth question is whether a rule leaves the other scale alone.",
                        "With the fight rule on, the hunter's extra steps stay between 48.7 and 52.0, against 49.8 on the generator's levels. With the treasure rule on, the killer's extra fights stay between 4.9 and 5.4, against 5.4. Each rule changes its own axis and leaves the other one about where it was.\n\n" +
                        "[chart-eval-apart]"),
                    new Decision("11.6",
                        "On the level the tool shows, each rule that plays agents is checked once more with 10 other damage rolls, and its result says on how many of them it holds.",
                        "Requiring the rule on most rolls during the search would make each search about ten times slower, because every try would play ten times. Counting it once for the level that is shown costs about 0.1 s for each rule. The designer then sees how much the level rests on luck, and can ask for another level when the count is low. The tool claims to find a level whose play meets the target with the level's own roll. A search that also needed most other rolls would serve a claim the tool does not make, so it would be slower for nothing."),
                },
            },
            new Stage
            {
                Number = "12", Title = "THE PLAYER ON THE SQUARE",
                Motivation = "Let the designer ask for a level for one kind of player, anywhere between the reference players, and keep a level only when the player's wishes cost it what the designer asked.",
                Decisions = new[]
                {
                    new Decision("12.1",
                        "The designer picks one point on the square of the fight scale and the treasure scale. The point is the player the level is made for. The four rules of stage 10 are removed.",
                        "A point is a persona variant, so one pick covers every mix of the two wishes. The players that test the level are built from the point. The square has 441 points, in steps of 5 on each scale. Decided on 29 and 30 December."),
                    new Decision("12.2",
                        "A goal is a range on the price of the player's wish: what the wish costs it on this level. The price is measured against the same point with that wish moved to 50, on the same level and with the same damage.",
                        "A test of a persona proves something only when its result cannot be read from the map. Map counts explained 58% of the killer's extra fights, but only 5% of the hunter's extra steps.\n\n" +
                        "Measured against the regular player, the treasure-loving killer gave up 20.1 HP and the killer 20.5, so the price showed only the fighting. Against the point without the wish the two prices separate: at (100, 100), fighting costs 16.4 HP and treasure costs 31.9 steps."),
                    new Decision("12.3",
                        "Each side of the point has one deciding price with a range. On the fight side above 50 it is the HP the player gives up for fighting. On the other sides it is the price that shows up in the most development levels. The default range is the middle half of the levels where the price shows up.",
                        "With every price of a point on at once, most points found no level. The HP at the exit decided on the fight side until 2 January. On the same maps played with 10 other damage rolls, 86% of the spread of the killer's HP at the exit changes with the roll alone, against 26% of the HP it gives up.\n\n" +
                        "A range is offered when at least 8 of the 300 development levels pass, because a search of 50 tries then finds a level in at least 70 of 100 searches. The killer's default, at (100, 50), is 14 to 27 HP given up."),
                    new Decision("12.4",
                        "Every player expects the worst damage, 14, from a monster it has not fought. It never gets the real damage that the Scout knows.",
                        "In MiniDungeons the player sees everything on the level except the monsters' damage (Liapis et al., 2015). The expected damage is how a player decides without that information, so it is the same for every player.\n\n" +
                        "With the real damage, the killer would die in 0 of 300 levels instead of 2, and end with 5 HP or less in 158 instead of 76. A range measured on that player would describe a player that no person can be."),
                    new Decision("12.5",
                        "On the runner's side no agent plays. The tool uses a map fact: the most treasures that any shortest way passes, at most 1 by default.",
                        "The runner and the regular player play the same in 225 of the 300 levels, because heading to the exit and hurrying are the same on these levels. At most 1 treasure holds in 203 levels."),
                    new Decision("12.6",
                        "Only the chosen point decides whether a level is kept. The side card shows its other prices, how many of the 8 players around it pay prices in the same ranges, and any deaths.",
                        "Extra players do not change whether a level can be passed: one of the 121 points tested dies in only 2 of 300 levels. As information they throw away no level.\n\n" +
                        "The opposite player and a guard on it were removed on 2 January. The price is already measured against the point without the wish, and the guard cut the levels that keep the defaults at (80, 80) from 86 to 13."),
                    new Decision("12.7",
                        "The point table holds what the player at every point paid on the 300 development levels. The ranges, the offered values and the bars on the player's card all read it.",
                        "Measuring a point takes games, and the designer should not wait for them. The table is made again with the command --table after any change to a persona, a bend or a measure, and a test fails when it is out of date."),
                },
            },
            new Stage
            {
                Number = "13", Title = "CHANGING THE CLOSEST LEVEL",
                Motivation = "When no tried level fits the player, change the closest level step by step, and let the player's own game choose each change.",
                Decisions = new[]
                {
                    new Decision("13.1",
                        "A search has three stages, and the level gets the label of the stage that made it fit: generated, positions or damage. When none fits, the closest level is shown as no fit.",
                        "Generate and test finds no level for a narrow range. The labels keep the research apart from the product. The development levels, the point table and the ranges are measured on generated levels with their own damage, and a study can count each label on its own. Decided on 2 January."),
                    new Decision("13.2",
                        "One thing moves at a time. Which thing and where come from the games of the player and its counterpart, for the price that lies furthest from its range. A change is kept when every rule without agents still holds and the level is not further from fitting.",
                        "So the player's results lead every change. For example, when the killer gives up too little HP, a potion it drank moves away from its way. A monster keeps its damage when it moves, because the level fixes its damages first. After every change the players play the level again."),
                    new Decision("13.3",
                        "A monster's damage changes only when a price paid in HP is still out of range, only for a monster the player fought and its counterpart did not, and by 1 at a time inside 5 to 14.",
                        "The steps a player adds hardly change with damage: 13% of the spread of the hunter's steps added changes with the roll alone. A fight that both players take costs both the same, so it does not move the price. The players still expect 14, so a damage change gives them no information (12.4)."),
                    new Decision("13.4",
                        "Each level records every kept change with its reason, and on how many of 10 other damage rolls of the same map the player still fits.",
                        "Liapis et al. (2015) also play a persona on several damage rolls and use the spread as a measure of risk. With the default ranges, generated levels still fit on 4.3 to 10 of 10 rolls. With a range of two HP values a fighter fits on about 1 of 10."),
                    new Decision("13.5",
                        "The loop is measured with the command --loop: 20 searches at each of 7 points.",
                        "With 1 try and the default ranges, 45 of 140 searches fit as generated, 70 after moves and 8 after damage changes, and 17 did not fit. Damage was needed only at fighter points.\n\n" +
                        "With the tool's 50 tries, every search with the default ranges fit as generated. With ranges narrowed to two values the loop ran in 17 of 140 searches, and 16 of them fit."),
                },
            },
            new Stage
            {
                Number = "14", Title = "THE SAME RESULTS, FASTER",
                Motivation = "A search made the designer wait. Make it faster without changing anything the tool decides.",
                Decisions = new[]
                {
                    new Decision("14.1",
                        "The agent finds its ways with a heap, in the same order as before, and remembers the ways of a state it has met in the same game.",
                        "Finding ways took 80% of a game. A game now takes 1 to 2 ms instead of 5 to 10."),
                    new Decision("14.2",
                        "The Scout's solver works out each tile's effects once per search, keeps its best states in chains, and reuses its tables.",
                        "A search takes about 7 ms instead of 23. Reusing the tables leaves no garbage behind, which matters because the garbage collector in the Unity editor is slow."),
                    new Decision("14.3",
                        "The speed work counts only when every result stays the same.",
                        "The point table came out the same line for line, the solver's answers on 300 levels were the same, and the loop gave the same labels and changes at all 14 settings. A search with the loop now takes 0.2 to 1.8 s on average instead of 1.2 to 7.5. Done on 2 January."),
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
            { "Zhao, Borovikov, de Mesentier Silva, Beirami et al. (2020). Winning Is Not Everything: Enhancing Game Development with Intelligent Agents.",
              "https://arxiv.org/pdf/1903.10545" },
            { "Le Pelletier de Woillemont, Labory and Corruble (2022). Automated Play-Testing through RL Based Human-Like Play-Styles Generation.",
              "https://arxiv.org/pdf/2211.17188" },
        };

        // ── The button ──────────────────────────────────────────────────────

        // The book on the expedition page that opens the almanac.
        public static VisualElement Button(PlaytesterWindow window)
        {
            var button = new VisualElement
            {
                tooltip = "The methodology: every decision behind Vanguard, with its reason.",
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
            bar.Add(Theme.Text("METHODOLOGY", "vg-stencil", "vg-alm__bar-title"));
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

            column.Add(Theme.Text("ONLY THE LEVELS THAT PLAY AS INTENDED GET THROUGH.", "vg-heavy", "vg-alm__claim"));
            column.Add(Theme.Text("Vanguard is a filter for a level generator. In an army, the vanguard is the group that goes " +
                                  "ahead of everyone else. Vanguard does the same for a dungeon level. A scout and its agents " +
                                  "play the level before any player does. This page keeps every decision behind the tool, " +
                                  "with its reason. The numbers come from 300 levels made by the generator, where each persona " +
                                  "plays each level once.", "vg-body", "vg-alm__intro"));
            column.Add(Squad(game));

            for (int i = 0; i < Stages.Length; ++i)
            {
                Stage stage = Stages[i];
                column.Add(StageHead(stage));
                if (i == 0) column.Add(GameRules(game));
                if (i == 5) column.Add(ScaleAxis());
                if (i == 6) column.Add(DesignerRules());
                foreach (Decision d in stage.Decisions)
                {
                    column.Add(DecisionRow(d));
                    if (d.Id == "2.2") column.Add(Formula());
                }
                if (i == 2) column.Add(Axes());
            }
            column.Add(FutureBlock());
            column.Add(SourcesBlock());
        }

        // The Scout and the agents, each with a portrait. Both ends of each
        // scale stand here, the low end before the top (the coward before
        // the killer, the runner before the hunter), because each designer
        // rule (stages 07 and 10) plays both ends.
        static VisualElement Squad(GameDefinition game)
        {
            var row = Widgets.Row("vg-alm__squad");
            List<ScoutPanel.Member> members = ScoutPanel.Members(game);
            if (game.Spectra != null)
                foreach (Spectrum s in game.Spectra)
                {
                    int top = members.FindIndex(m => m.Scale != null && m.Scale.Id == s.Id);
                    if (top < 0) continue;
                    List<ScoutPanel.Member> low = ScoutPanel.Members(game, new Dictionary<string, int> { { s.Id, 0 } });
                    ScoutPanel.Member end = low.Find(m => m.Scale != null && m.Scale.Id == s.Id);
                    if (end != null) members.Insert(top, end);
                }
            foreach (ScoutPanel.Member m in members)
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

        // How the designer asks for a level: the rules and the generation
        // loop, which stage 07 builds on.
        static VisualElement DesignerRules()
        {
            var block = new VisualElement();
            block.AddToClassList("vg-alm__axes");
            block.Add(Theme.Text("HOW THE DESIGNER ASKS FOR A LEVEL", "vg-stencil", "vg-alm__axes-title"));
            block.Add(Theme.Text("The designer asks for a level through rules. Each rule checks one thing about a new level, such as whether everything can be reached or how many monsters the hero must fight. Most rules take a lowest and a highest number. The generator makes one level after another and keeps the first one that passes every rule that is on. If none passes within the tries the designer sets, 50 by default, the tool shows the first level and the rules it failed. Until this stage, no rule used the agents.", "vg-body", "vg-alm__axes-lead"));
            return block;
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
            string[] text = d.Text.Split(new[] { "\n\n" }, System.StringSplitOptions.None);
            body.Add(Theme.Text(text[0], null, "vg-alm__decision-text"));
            for (int i = 1; i < text.Length; ++i) body.Add(Paragraph(text[i], "vg-alm__para"));
            body.Add(Theme.Text("WHY", "vg-heavy", "vg-alm__label", "vg-alm__label--brass", "vg-alm__label--why"));
            string[] why = d.Why.Split(new[] { "\n\n" }, System.StringSplitOptions.None);
            for (int i = 0; i < why.Length; ++i)
            {
                VisualElement p = Paragraph(why[i], "vg-alm__why");
                if (i > 0) p.AddToClassList("vg-alm__why--next");
                body.Add(p);
            }
            row.Add(body);
            return row;
        }

        // A paragraph, or a table when it names one.
        static VisualElement Paragraph(string text, string className)
        {
            if (text == "[strategies]")
                return Table(new[] { "TARGET", "SHORTEST PATH", "PATH WITH THE FEWEST MONSTERS" }, new[]
                {
                    new[] { "Nearest monster", "yes", "no" },
                    new[] { "Nearest treasure", "yes", "yes" },
                    new[] { "Nearest potion", "yes", "yes" },
                    new[] { "Exit", "yes", "yes" },
                });
            if (text == "[depth]")
                return Table(new[] { "", "ONE TARGET AHEAD", "TWO TARGETS AHEAD" }, new[]
                {
                    new[] { "Average monsters killed (out of 8)", "5.3", "6.9" },
                    new[] { "Average potions consumed (out of 4)", "2.2", "3.7" },
                });
            if (text == "[scale]")
                return Table(new[] { "POINT", "0", "50", "60", "70", "75", "100" }, new[]
                {
                    new[] { "Extra fights per game", "0.04", "0.08", "2.87", "4.30", "4.76", "5.08" },
                    new[] { "Potions per game", "1.93", "1.27", "2.25", "3.20", "3.48", "3.69" },
                    new[] { "HP at the exit", "34.6", "29.4", "15.4", "11.3", "9.3", "8.2" },
                    new[] { "Deaths (of 300)", "0", "0", "2", "2", "7", "8" },
                });
            if (text == "[evalrun]")
                return Table(new[] { "SETTING", "FOUND (OF 100)", "TRIES PER SEARCH", "MS PER SEARCH" }, new[]
                {
                    new[] { "Generator alone", "100", "1.0", "26" },
                    new[] { "Fight 0 to 3", "96", "16.7", "556" },
                    new[] { "Fight 3 to 5", "100", "2.9", "100" },
                    new[] { "Fight 6 to 8", "100", "2.3", "74" },
                    new[] { "Treasure 25 to 40", "100", "5.7", "176" },
                    new[] { "Treasure 30 to 60", "100", "2.5", "81" },
                    new[] { "Treasure 60 to 80", "100", "5.7", "192" },
                    new[] { "Both, 3 to 5 and 30 to 60", "100", "6.4", "234" },
                });
            if (text == "[runner]")
                return Table(new[] { "", "REGULAR", "CHOSEN" }, new[]
                {
                    new[] { "Steps per game", "22.1", "21.7" },
                    new[] { "Potions per game", "1.27", "1.13" },
                    new[] { "HP at the exit", "29.4", "27.6" },
                    new[] { "Extra fights per game", "0.08", "0.14" },
                    new[] { "Deaths (of 300)", "0", "0" },
                    new[] { "Same way as the regular player (of 300)", "300", "255" },
                });
            if (text.StartsWith("[chart-", System.StringComparison.Ordinal))
            {
                string name = "chart-" + text.Substring(7, text.Length - 8) + (text == "[chart-coward]" ? "-limit" : text == "[chart-fight]" || text == "[chart-treasure]" ? "-scale" : "");
                int high = text == "[chart-eval-apart]" ? 258
                         : text == "[chart-coward]" || text == "[chart-treasure-measures]" || text == "[chart-eval-rolls]" ? 274 : 289;
                return Theme.Picture(name, 760, high, "vg-alm__chart");
            }
            if (text == "[targets]")
                return Table(new[] { "RANGE OF EXTRA FIGHTS", "LEVELS THAT PASS (OF 300)", "FOUND IN 50 TRIES" }, new[]
                {
                    new[] { "0 to 1", "0", "0%" },
                    new[] { "0 to 2", "5", "57%" },
                    new[] { "1 to 3", "19", "96%" },
                    new[] { "2 to 4", "45", "100%" },
                    new[] { "3 to 5", "103", "100%" },
                    new[] { "4 to 6", "157", "100%" },
                    new[] { "5 to 7", "167", "100%" },
                    new[] { "6 to 8", "118", "100%" },
                });
            return Theme.Text(text, "vg-body", className);
        }

        // A small table: a header row, then rows. "yes" is a brass tick and
        // "no" a dash.
        static VisualElement Table(string[] head, string[][] rows)
        {
            var table = new VisualElement();
            table.AddToClassList("vg-alm__table");
            var top = Widgets.Row("vg-alm__table-row");
            top.AddToClassList("vg-alm__table-row--head");
            for (int c = 0; c < head.Length; ++c) top.Add(Cell(head[c], c, true));
            table.Add(top);
            foreach (string[] r in rows)
            {
                var row = Widgets.Row("vg-alm__table-row");
                for (int c = 0; c < r.Length; ++c) row.Add(Cell(r[c], c, false));
                table.Add(row);
            }
            return table;
        }

        static VisualElement Cell(string text, int column, bool head)
        {
            var cell = new VisualElement();
            cell.AddToClassList("vg-alm__table-cell");
            if (column == 0) cell.AddToClassList("vg-alm__table-cell--first");
            if (!head && text == "yes") cell.Add(new TickGlyph(16f));
            else if (!head && text == "no") cell.Add(Theme.Text("–", "vg-heavy", "vg-alm__table-dash"));
            else cell.Add(Theme.Text(text, head ? "vg-heavy" : (column == 0 ? "vg-body" : "vg-stencil-bold"),
                                     head ? "vg-alm__table-head" : column == 0 ? "vg-alm__table-text" : "vg-alm__table-number"));
            return cell;
        }

        // A brass tick for a yes in a table.
        class TickGlyph : VisualElement
        {
            public TickGlyph(float size)
            {
                style.width = size;
                style.height = size;
                style.flexShrink = 0;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += ctx =>
                {
                    Rect r = contentRect;
                    if (r.width <= 0 || r.height <= 0) return;
                    Painter2D p = ctx.painter2D;
                    float s = Mathf.Min(r.width, r.height);
                    p.strokeColor = Theme.Brass;
                    p.lineWidth = Mathf.Max(2f, s * 0.16f);
                    p.lineCap = LineCap.Round;
                    p.lineJoin = LineJoin.Round;
                    p.BeginPath();
                    p.MoveTo(new Vector2(r.x + s * 0.15f, r.y + s * 0.55f));
                    p.LineTo(new Vector2(r.x + s * 0.40f, r.y + s * 0.80f));
                    p.LineTo(new Vector2(r.x + s * 0.88f, r.y + s * 0.22f));
                    p.Stroke();
                };
            }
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
                           Stop.Faces("Otto, the coward", "-0.1 a fight", "agent-coward"), Stop.Dot("Neutral", "0"),
                           Stop.Faces("Bruno, the killer", "+0.75 a kill", "agent-killer")));
            block.Add(Axis("TREASURE", "How much treasure can be reached?", "POINTS FOR EACH TREASURE",
                           Stop.Dot("Neutral", "0"), null, Stop.Faces("Greta, the hunter", "+0.75 a treasure", "agent-hunter")));
            block.Add(Axis("HURRY", "How fast can the exit be reached?", "POINTS FOR EACH STEP",
                           Stop.Dot("Neutral", "-0.01 a step"), null, Stop.Faces("Rosa, the runner", "-0.03 a step", "agent-runner")));
            block.Add(Axis("CARE", "Can it be done alive?", "POINTS FOR DYING AND FOR HP LEFT",
                           Stop.Dot("Reckless", "dying costs 0"), null,
                           Stop.Faces("Careful, all three", "dying costs 10, +0.003 a HP", "agent-runner", "agent-killer", "agent-hunter")));
            block.Add(Theme.Text("Fight and treasure change where an agent goes. Hurry and care change how much it pays for what " +
                                 "it wants, so on their own they change almost nothing.", "vg-body", "vg-alm__axes-note"));
            return block;
        }

        // At the top of stage 06: the fight scale, with its three reference
        // players at their points.
        static VisualElement ScaleAxis()
        {
            var block = new VisualElement();
            block.AddToClassList("vg-alm__axes");
            block.Add(Axis("FIGHT SCALE", "Who plays the level?", "FROM FEAR TO DESIRE",
                           Stop.Faces("Otto, the coward", "0", "agent-coward"),
                           Stop.Faces("Brad, the regular player", "50", "agent-regular"),
                           Stop.Faces("Bruno, the killer", "100", "agent-killer")));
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

        // What is left for later, each with its reason.
        static readonly string[,] Future =
        {
            { "A check with human players", "Without it, the claim covers only the agents. It can say that agents modelling kinds of players finish a level and that their behaviour differs as intended, but not that people can play it. Holmgård et al. (2014) compared their personas with games played by people, decision by decision." },
            { "A coward's own kind of level", "A level could suit a coward because it leaves places to go away from the monsters it meets. For now, the coward's HP at the exit and its way of playing stand in for this (7.2)." },
            { "MCTS agents", "Holmgård et al. (2018) play MiniDungeons 2 with Monte Carlo tree search. The planner here is fast enough for the generation loop (7.4), so it stays." },
            { "A whole Roguelite run", "The agents play one level at a time. Roguelite makes its run of 10 levels without the square goal, because the research does not need it (decided on 2 January)." },
            { "A limit on the chance of death", "Each level is played once (7.3), so the rule cannot say how often an agent would die over many rolls." },
            { "A rule that holds on most rolls", "A level is kept with its own damage roll. The final check counts the other rolls for every level the tool returns (13.4). Requiring most rolls during the search would make it about ten times slower." },
            { "Levels with many monsters, reduced", "Low fight targets are rare because every level has 8 monsters (7.1). A generator that starts with more monsters and removes some could reach them." },
            { "A measure of what the agents add", "Part of a player's price comes from the map and from the damage roll. How other studies measure what agents add beyond them, without bias, is still being read." },
            { "A bold player", "A player who bets its life on a fight would be a preference of its own, a third scale (12.4)." },
            { "The rest of the screens", "Where the advanced panel for researchers lives, the coward's and the regular player's portraits, which are stand-ins, and small polish. These wait until the end of the project." },
        };

        static VisualElement FutureBlock()
        {
            var block = new VisualElement();
            block.AddToClassList("vg-alm__sources");
            block.Add(Theme.Text("FUTURE WORK", "vg-stencil", "vg-alm__axes-title"));
            block.Add(Theme.Text("Things left for later, each with the reason. They are not part of the tool yet, and nothing above depends on them.", "vg-body", "vg-alm__axes-lead"));
            for (int i = 0; i < Future.GetLength(0); ++i)
                block.Add(Theme.Text(Future[i, 0] + ". " + Future[i, 1], "vg-body", "vg-alm__future"));
            return block;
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
