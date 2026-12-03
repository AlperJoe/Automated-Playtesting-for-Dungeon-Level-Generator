// Part 5 in Unity, the VANGUARD tab: the Scout and the agents, each with a
// report on the level on the right. In an army the vanguard is the group
// that goes ahead of everyone; here it is the four who play the level before
// any player does.
//
// At the top, one mini button per member: Albert the Scout, then one per
// active persona (Rosa the shortcut runner, Bruno the monster killer, Greta
// the treasure hunter; the persona's Nickname). Each shows the member's face,
// role and, as a coloured edge, how its game ends: green when it reaches the
// exit, red when it dies. A click opens that member's report below. Every
// member has the same report, so they can be compared at a glance:
//   - the portrait with a stamp on it (SURVIVED, DIED or STUCK), and the name
//     plate;
//   - the HP at the exit with a bar, and the steps of its way (pointing at
//     the steps shows that way on the map);
//   - ON THE WAY: what it took, for each kind of thing, out of how many the
//     level has (monsters killed, treasure, potions);
//   - WATCH: it plays the level inside the window, step by step.
// The Scout walks every way and takes the one that leaves the most HP (the
// solver); an agent plays as its persona and chooses as it goes (Agent).
//
// Under the reports is how monster damage is counted: RANDOM (each monster
// rolled once, like the game), BEST CASE, AVERAGE CASE and WORST CASE, each
// with the number a monster hits. It counts for all four members and for
// WATCH. It is a way of looking at the level: it never makes a new level
// (ToolState.ScoutMode). In Roguelite the HP after each floor of the run
// follows the Scout's report, and a click shows that floor; the agents play
// only the floor on the map, from full HP.
//
// The report has no text boxes, so after every change it is simply built
// again (its rebuild is in the panel's binder).

using System.Collections.Generic;
using System.Globalization;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class ScoutPanel
    {
        public enum Verdict { Waiting, Survived, Died, NoCheck }

        // One member of the vanguard: the Scout (no persona) or an agent.
        public class Member
        {
            public Persona Persona;      // null for the Scout
            public string Short = "";    // on the mini button: "SCOUT", "RUNNER"
            public string Rank = "";     // on the red strip: "THE SCOUT", "AGENT"
            public string Name = "";     // big on the plate: "ALBERT", "RUNNER"
            public string Motto = "";    // under the name: what it wants
            public string Portrait = ""; // a picture in Editor/Art
        }

        // The Scout, then the game's active personas in order.
        public static List<Member> Members(GameDefinition game)
        {
            var members = new List<Member>
            {
                new Member
                {
                    Short = "SCOUT", Rank = "THE SCOUT", Name = "ALBERT",
                    Motto = "Tries every way, and takes the one that leaves the most HP.", Portrait = "scout",
                },
            };
            foreach (Persona p in game.ActivePersonas())
            {
                string[] words = p.Name.Split(' ');
                string shortName = words[words.Length - 1].ToUpperInvariant();
                string portrait = "agent-" + p.Id;
                members.Add(new Member
                {
                    Persona = p, Short = shortName, Rank = "THE " + shortName,
                    Name = string.IsNullOrEmpty(p.Nickname) ? shortName : p.Nickname.ToUpperInvariant(),
                    Motto = p.Description,
                    Portrait = Theme.Art(portrait) != null ? portrait : "scout",
                });
            }
            return members;
        }

        // How one member's game on the level on the map went.
        class Outcome
        {
            public bool Known;          // there is a game to report on
            public bool Alive;          // it reached the exit
            public bool Stuck;          // an agent found nowhere to go
            public int Hp = -1;         // the main stat at the end
            public int Steps;
            public int CameIn = -1;     // Roguelite, the Scout: the HP carried in
            public int[] Taken;         // per object: how many it took, or null
        }

        // The stamp on screen now ("SURVIVED", "DIED" or none), so a new
        // verdict lands and the same one stays still.
        static string shownStamp = "";

        public static Verdict VerdictOf(ToolState state)
        {
            if (!state.HasLevel) return Verdict.Waiting;
            // No level kept the rules: there is nothing to report on.
            if (!state.Roguelite && !state.Report.Passed) return Verdict.Waiting;
            if (state.Roguelite && state.Run != null) return state.Run.Survivable ? Verdict.Survived : Verdict.Died;
            SolverResult s = state.ScoutSolve;
            if (s == null || !s.Ran) return Verdict.NoCheck;
            return s.Survivable ? Verdict.Survived : Verdict.Died;
        }

        // The words on the tab: the Scout's verdict on the level.
        public static string TagText(Verdict v)
        {
            switch (v)
            {
                case Verdict.Survived: return "Survived";
                case Verdict.Died:     return "Died";
                case Verdict.NoCheck:  return "Report ready";
            }
            return "Waiting for a level";
        }

        public static void Build(PlaytesterWindow window, VisualElement into)
        {
            into.Clear();
            var panel = new VisualElement();
            panel.AddToClassList("vg-scout");
            into.Add(panel);
            var report = new VisualElement();
            panel.Add(report);
            BuildReport(window, report);
            window.PanelBinder.Add(() => BuildReport(window, report));
        }

        static void BuildReport(PlaytesterWindow window, VisualElement report)
        {
            ToolState state = window.State;
            report.Clear();
            List<Member> members = Members(state.Game);
            int index = Mathf.Clamp(state.Member, 0, members.Count - 1);
            Member who = members[index];
            bool ready = state.HasLevel && (state.Roguelite || state.Report.Passed);

            report.Add(Roster(window, members, index, ready));
            Outcome outcome = ready ? OutcomeOf(state, who) : new Outcome();
            report.Add(Top(state, who, outcome, ready));
            if (!state.HasLevel)
            {
                report.Add(Theme.Text("Choose an expedition on the right.", "vg-body", "vg-scout__waiting"));
                return;
            }
            if (!ready)
            {
                report.Add(Theme.Text("No level kept the rules, so there is nothing to walk.", "vg-body", "vg-scout__waiting"));
                return;
            }
            // The answer first, right under the stamp; then what it took and
            // the way to watch it; then how damage was counted.
            report.Add(Numbers(window, who, outcome, index));
            VisualElement took = Took(state, outcome);
            if (took != null) report.Add(took);
            report.Add(Watch(window, who, outcome, index));
            VisualElement damage = Damage(window);
            if (damage != null) report.Add(damage);
            if (who.Persona == null && state.Roguelite && state.Run != null) report.Add(Chain(window));
            if (who.Persona != null && state.Roguelite)
                report.Add(Theme.Text("Agents play only floor " + (state.RunLevel + 1) + ", from full HP.", "vg-body",
                                      "vg-scout__note"));
        }

        static Outcome OutcomeOf(ToolState state, Member who)
        {
            var o = new Outcome();
            int main = Solver.MainStat(state.Game, out _);
            if (who.Persona == null)
            {
                SolverResult s = state.ScoutWalk;
                o.Known = s != null && s.Ran;
                o.Alive = o.Known && s.Survivable;
                if (o.Alive)
                {
                    o.Hp = s.StatLeft;
                    o.Steps = s.Steps;
                    Playtrace walked = state.ScoutGame();
                    if (walked != null) o.Taken = walked.Taken;
                }
                RunLevel level = state.Roguelite ? state.CurrentRunLevel : null;
                if (level != null && main >= 0 && level.StartStats.Count > main) o.CameIn = level.StartStats[main];
                return o;
            }
            Playtrace t = state.AgentGameOf(who.Persona.Id);
            if (t == null) return o;
            o.Known = true;
            o.Alive = t.Result == PlayResult.Won;
            o.Stuck = t.Stuck && t.Result != PlayResult.Lost;
            o.Hp = main >= 0 && main < t.Stats.Count ? t.Stats[main] : -1;
            o.Steps = t.Steps;
            o.Taken = t.Taken;
            return o;
        }

        // ── The mini buttons ────────────────────────────────────────────────

        static VisualElement Roster(PlaytesterWindow window, List<Member> members, int selected, bool ready)
        {
            ToolState state = window.State;
            var row = Widgets.Row("vg-roster");
            for (int i = 0; i < members.Count; ++i)
            {
                int index = i;
                Member m = members[i];
                Outcome o = ready ? OutcomeOf(state, m) : new Outcome();
                var cell = new VisualElement();
                cell.AddToClassList("vg-roster__member");
                if (i == selected) cell.AddToClassList("vg-roster__member--on");
                if (o.Known) cell.AddToClassList(o.Alive ? "vg-roster__member--won" : "vg-roster__member--died");
                var face = Theme.Picture(m.Portrait, 50, 60, "vg-roster__face");
                face.Add(Theme.Halftone("halftone-portrait", 4));
                cell.Add(face);
                cell.Add(Theme.Text(m.Short, "vg-stencil-bold", "vg-roster__name"));
                cell.tooltip = (m.Persona == null ? "Albert the Scout" : m.Persona.Nickname + " the " + m.Persona.Name.ToLowerInvariant()) + ". " +
                               m.Motto.Replace("\n", " ") + (o.Known ? "\n" + Line(o) : "");
                cell.RegisterCallback<ClickEvent>(e => window.SelectMember(index));
                Widgets.Pressable(cell);
                row.Add(cell);
            }
            return row;
        }

        // A member's game in one sentence, for the mini button's tooltip.
        static string Line(Outcome o)
        {
            if (o.Alive) return "Reaches the exit in " + o.Steps + " steps with " + o.Hp + " HP.";
            if (o.Stuck) return "Finds nowhere to go after " + o.Steps + " steps.";
            return o.Steps > 0 ? "Dies after " + o.Steps + " steps." : "Finds no way out alive.";
        }

        // ── The portrait, the name plate and the stamp ──────────────────────

        static VisualElement Top(ToolState state, Member who, Outcome o, bool ready)
        {
            var top = Widgets.Row("vg-scout__top");

            // The portrait: an ink frame and halftone dots over the picture.
            // The stamp sits on its lower edge, like a stamp on a photo, so
            // the name plate beside it stays clear.
            var portrait = new VisualElement { pickingMode = PickingMode.Ignore };
            portrait.AddToClassList("vg-portrait");
            var frame = Theme.Picture(who.Portrait, 104, 124, "vg-portrait__frame");
            frame.Add(Theme.Halftone("halftone-portrait", 5));
            portrait.Add(frame);
            top.Add(portrait);

            // A name plate like a poster's: the rank on a red strip, the name
            // big, the motto under a thin rule.
            var texts = new VisualElement();
            texts.AddToClassList("vg-scout__texts");
            var plate = new VisualElement();
            plate.AddToClassList("vg-scout__plate");
            plate.Add(Theme.Text(who.Rank, "vg-heavy", "vg-scout__rank"));
            plate.Add(Theme.Text(who.Name, "vg-stencil", "vg-scout__name"));
            var rule = new VisualElement { pickingMode = PickingMode.Ignore };
            rule.AddToClassList("vg-scout__rule");
            plate.Add(rule);
            plate.Add(Theme.Text(who.Motto, "vg-body", "vg-scout__motto"));
            texts.Add(plate);

            string word = !ready || !o.Known ? "" : o.Alive ? "SURVIVED" : o.Stuck ? "STUCK" : "DIED";
            // The Scout in Roguelite: the stamp is about the whole run.
            if (ready && who.Persona == null && state.Roguelite && state.Run != null)
                word = state.Run.Survivable ? "SURVIVED" : "DIED";
            if (word.Length > 0)
            {
                var stamp = Theme.Text(word, "vg-stencil", "vg-photo-stamp");
                if (word != "SURVIVED") stamp.AddToClassList("vg-photo-stamp--died");
                // The stamp lands only when the verdict or the member is new.
                // The report is built again after every value change, and a
                // stamp that kept landing would be noise.
                string key = who.Short + word;
                if (key != shownStamp) Widgets.EnterSoftly(stamp, "vg-stamp--enter", "vg-stamp--from");
                shownStamp = key;
                portrait.Add(stamp);
            }
            else
            {
                shownStamp = "";
            }
            if (ready && !o.Known && who.Persona == null)
                texts.Add(Theme.Text("The solver could not work on this level.", "vg-body", "vg-scout__note"));
            top.Add(texts);
            return top;
        }

        // A small title with a short red slash before it, like the page headings.
        static VisualElement SectionTitle(string text)
        {
            var row = Widgets.Row("vg-section-head");
            var slash = new VisualElement { pickingMode = PickingMode.Ignore };
            slash.AddToClassList("vg-section-head__slash");
            row.Add(slash);
            row.Add(Theme.Text(text, "vg-stencil-bold", "vg-section-title"));
            return row;
        }

        // ── HP at the goal, and the steps ───────────────────────────────────

        static VisualElement Numbers(PlaytesterWindow window, Member who, Outcome o, int index)
        {
            ToolState state = window.State;
            GameDefinition game = state.Game;
            int main = Solver.MainStat(game, out _);
            string goal = Checks.GoalName(game).ToUpperInvariant();

            var row = Widgets.Row("vg-numbers");
            if (main >= 0)
            {
                int max = StatMax(game, main);
                var box = NumberBox(game.Stats[main].Label.ToUpperInvariant() + " AT " + goal,
                                    !o.Known ? "?" : o.Alive ? o.Hp + " / " + max : "0");
                var bar = new VisualElement();
                bar.AddToClassList("vg-bar");
                var fill = new VisualElement();
                fill.AddToClassList("vg-bar__fill");
                float share = o.Alive && max > 0 ? Mathf.Clamp01(o.Hp / (float)max) : 0f;
                fill.style.width = new Length(share * 100f, LengthUnit.Percent);
                fill.style.backgroundColor = share > 0.5f ? Theme.Alive : share > 0.25f ? Theme.Brass : Theme.Blood;
                bar.Add(fill);
                box.Add(bar);
                if (o.CameIn >= 0) box.Add(Theme.Text("Came in with " + o.CameIn + ".", "vg-body", "vg-number__sub"));
                row.Add(box);
            }

            // The member's way. The Scout's is the safest way, so it can be
            // longer than the shortest way. Pointing at the box shows the way
            // on the map; an agent that died shows the way to where it died.
            bool hasWay = o.Known && (o.Alive || (who.Persona != null && o.Steps > 0));
            var stepsBox = NumberBox(who.Name + "'S WAY", hasWay ? o.Steps.ToString(CultureInfo.InvariantCulture) : "–",
                                     hasWay ? "steps" : null);
            if (!o.Alive)
                stepsBox.Add(Theme.Text(!o.Known ? (state.Roguelite ? "Never got this far" : "Not measured")
                                        : o.Stuck ? "Found nowhere to go"
                                        : who.Persona != null ? "Died on the way" : "No way out alive",
                                        "vg-body", "vg-number__sub"));
            if (hasWay)
            {
                string hover = who.Persona == null ? ToolState.ScoutPath : ToolState.AgentPathPrefix + who.Persona.Id;
                stepsBox.tooltip = "Point here to see the way on the map.";
                stepsBox.AddToClassList("vg-number--hover");
                stepsBox.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(hover));
                stepsBox.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));
            }
            row.Add(stepsBox);

            // A flash when the answer is new: the boxes light up brass and
            // fade back, so the designer sees that something changed. Another
            // member is not news, so it does not flash.
            string shown = index + "|" + o.Known + "|" + o.Alive + "|" + o.Hp + "|" + o.Steps + "|" + state.ScoutMode + "|" +
                           state.Seed;
            if (shownNumbers.Length > 0 && shown != shownNumbers && shownMember == index)
            {
                row.AddToClassList("vg-numbers--changed");
                row.schedule.Execute(() => row.RemoveFromClassList("vg-numbers--changed")).StartingIn(60);
            }
            shownNumbers = shown;
            shownMember = index;
            return row;
        }

        // The numbers on screen now, so a new answer flashes and the same one stays still.
        static string shownNumbers = "";
        static int shownMember = -1;

        // A title over a big number, with a small unit after the number ("28 steps").
        static VisualElement NumberBox(string title, string value, string unit = null)
        {
            var box = new VisualElement();
            box.AddToClassList("vg-number");
            box.Add(Theme.Text(title, "vg-heavy", "vg-number__title"));
            var row = Widgets.Row("vg-number__row");
            row.Add(Theme.Text(value, "vg-stencil", "vg-number__value"));
            if (!string.IsNullOrEmpty(unit)) row.Add(Theme.Text(unit, "vg-body", "vg-number__unit"));
            box.Add(row);
            return box;
        }

        // The top of the bar: the stat's limit (Max HP) when it has one, else
        // its start value.
        static int StatMax(GameDefinition game, int stat)
        {
            Stat s = game.Stats[stat];
            int limit = string.IsNullOrEmpty(s.MaxStat) ? -1 : game.StatIndex(s.MaxStat);
            return StartValue(game, limit >= 0 ? limit : stat);
        }

        static int StartValue(GameDefinition game, int stat)
        {
            Stat s = game.Stats[stat];
            Param p = game.FindParam(s.StartObject, s.StartParam);
            return p != null ? p.Value : 0;
        }

        // ── What it took on the way ─────────────────────────────────────────

        // One box per kind of thing the hero can take (MiniDungeons: monsters,
        // treasure, potions): its picture and "taken / on the level".
        static VisualElement Took(ToolState state, Outcome o)
        {
            GameDefinition game = state.Game;
            Level level = state.Report.Level;
            var block = new VisualElement();
            block.AddToClassList("vg-took");
            block.Add(SectionTitle("ON THE WAY"));
            var row = Widgets.Row("vg-took__row");
            int shown = 0;
            for (int i = 0; i < game.Objects.Count; ++i)
            {
                ObjectDef obj = game.Objects[i];
                if (!Takeable(game, obj)) continue;
                int onLevel = 0;
                for (int c = 0; c < level.Thing.Length; ++c)
                    if (level.Thing[c] == i) ++onLevel;
                if (onLevel == 0) continue;
                int taken = o.Taken != null && i < o.Taken.Length ? o.Taken[i] : 0;
                var item = Widgets.Row("vg-took__item");
                item.tooltip = obj.Name + ": took " + taken + " of the " + onLevel + " on the level.";
                item.Add(new IconElement(game.Id, obj.Look, 30f));
                item.Add(Theme.Text(o.Taken != null ? taken.ToString(CultureInfo.InvariantCulture) : "–", "vg-stencil",
                                    "vg-took__value"));
                item.Add(Theme.Text("/ " + onLevel, "vg-heavy", "vg-took__of"));
                row.Add(item);
                ++shown;
            }
            if (shown == 0) return null;
            block.Add(row);
            return block;
        }

        // A thing on the map the hero can step on and take: not a wall, not
        // where it starts, not the goal.
        static bool Takeable(GameDefinition game, ObjectDef o)
        {
            if (o.Layer != Layer.Thing || o.HeroStart || o.Blocks) return false;
            foreach (Condition c in game.Goal.Win)
                if (c.Kind == ConditionKind.OnObject && c.Object == o.Id) return false;
            return true;
        }

        // ── WATCH ───────────────────────────────────────────────────────────

        static VisualElement Watch(PlaytesterWindow window, Member who, Outcome o, int index)
        {
            bool can = o.Known && (who.Persona != null || o.Alive);
            var button = new VisualElement
            {
                tooltip = who.Persona == null
                    ? "Albert walks his way here, step by step. Space pauses, Esc goes back."
                    : "The " + who.Persona.Name.ToLowerInvariant() + " plays the level here, step by step. Space pauses, Esc goes back.",
            };
            button.AddToClassList("vg-watch");
            button.Add(new Glyph(Glyph.Kind.Play, 18f));
            button.Add(Theme.Text("WATCH " + who.Name, "vg-stencil", "vg-watch__text"));
            button.RegisterCallback<ClickEvent>(e =>
            {
                if (button.enabledInHierarchy) window.WatchMember(index);
            });
            button.SetEnabled(can);
            Widgets.Pressable(button);
            return button;
        }

        // ── How monsters hit ────────────────────────────────────────────────

        // Four buttons: the way of counting, with the number a monster hits
        // that way. It changes only how the level is counted, never the level.
        static VisualElement Damage(PlaytesterWindow window)
        {
            ToolState state = window.State;
            GameDefinition game = state.Game;
            Param amount = RandomAmount(game, out int sign);
            Param setting = state.SurvivalSetting;   // the game's words for it, when it has them
            if (amount == null && setting == null) return null;
            string title = setting != null ? setting.Label : "Random amounts";

            var block = new VisualElement();
            block.AddToClassList("vg-filter");
            block.Add(SectionTitle(title.ToUpperInvariant()));
            var row = Widgets.Row("vg-filter__row");
            for (int i = 0; i < Checks.SurvivalModes.Length; ++i)
            {
                int index = i;
                RandomMode mode = Checks.SurvivalModes[i];
                bool named = setting != null && i < setting.Options.Count;
                string name = named ? setting.Options[i] : ModeName(mode);
                string help = setting != null && i < setting.OptionHelp.Count && setting.OptionHelp[i].Length > 0
                    ? setting.OptionHelp[i] : ModeHelp(mode);
                var button = new VisualElement { tooltip = help + " It counts for the Scout, the agents and WATCH." };
                button.AddToClassList("vg-mode");
                if (i == state.ScoutMode) button.AddToClassList("vg-mode--on");
                if (amount != null)
                    button.Add(Theme.Text(HitText(amount, sign, mode), "vg-stencil", "vg-mode__value"));
                button.Add(Theme.Text(name.ToUpperInvariant(), "vg-heavy", "vg-mode__name"));
                button.RegisterCallback<ClickEvent>(e => window.SetScoutMode(index));
                Widgets.Pressable(button);
                row.Add(button);
            }
            block.Add(row);
            return block;
        }

        // The first random amount of the game (MiniDungeons: monster damage),
        // and whether it takes away (-1) or adds (+1), or null.
        static Param RandomAmount(GameDefinition game, out int sign)
        {
            sign = -1;
            foreach (ObjectDef o in game.Objects)
                foreach (Param p in o.Properties)
                {
                    if (p.Type != ParamType.Amount || !p.Random) continue;
                    foreach (Behavior b in o.Behaviors)
                        foreach (Effect e in b.Effects)
                            if (e.Kind == EffectKind.ChangeStat && e.Param == p.Id) sign = e.Sign;
                    return p;
                }
            return null;
        }

        // The number counted for an amount, the same way as the rules do.
        static string HitText(Param p, int sign, RandomMode mode)
        {
            if (mode == RandomMode.Seeded) return p.Lo + "–" + p.Hi;
            return Rules.Resolve(p, sign, mode, null).ToString(CultureInfo.InvariantCulture);
        }

        static string ModeName(RandomMode m)
        {
            switch (m)
            {
                case RandomMode.Seeded:    return "Random";
                case RandomMode.BestCase:  return "Best case";
                case RandomMode.Fixed:     return "Average case";
                case RandomMode.WorstCase: return "Worst case";
            }
            return "";
        }

        static string ModeHelp(RandomMode m)
        {
            switch (m)
            {
                case RandomMode.Seeded:    return "Each amount is rolled once, like the game.";
                case RandomMode.BestCase:  return "Every amount at its best for the hero.";
                case RandomMode.Fixed:     return "Every amount at its average.";
                case RandomMode.WorstCase: return "Every amount at its worst for the hero.";
            }
            return "";
        }

        // ── The run (Roguelite) ─────────────────────────────────────────────

        static VisualElement Chain(PlaytesterWindow window)
        {
            ToolState state = window.State;
            RunReport run = state.Run;
            string stat = run.Stat >= 0 ? state.Game.Stats[run.Stat].Label.ToUpperInvariant() : "RESULT";

            var block = new VisualElement();
            block.AddToClassList("vg-chain");
            block.Add(SectionTitle(stat + " AFTER EACH FLOOR"));
            var row = Widgets.Row("vg-chain__row");
            for (int i = 0; i < run.Levels.Count; ++i)
            {
                int index = i;
                bool reached = i < run.Chain.Count;
                bool died = i == run.FailedAt;
                var cell = new VisualElement();
                cell.AddToClassList("vg-chain__cell");
                if (died) cell.AddToClassList("vg-chain__cell--died");
                else if (!reached) cell.AddToClassList("vg-chain__cell--never");
                if (i == state.RunLevel) cell.AddToClassList("vg-chain__cell--on");
                cell.Add(Theme.Text(reached ? run.Chain[i].ToString(CultureInfo.InvariantCulture) : died ? "×" : "–",
                                    "vg-stencil", "vg-chain__value"));
                cell.tooltip = "Floor " + (i + 1) + ": " +
                               (reached ? "the Scout leaves with " + run.Chain[i] + "."
                                : died ? "the Scout dies here."
                                : "the Scout never gets here.");
                cell.RegisterCallback<ClickEvent>(e => window.ShowRunLevel(index));
                Widgets.Pressable(cell);
                row.Add(cell);
            }
            block.Add(row);
            return block;
        }
    }
}
