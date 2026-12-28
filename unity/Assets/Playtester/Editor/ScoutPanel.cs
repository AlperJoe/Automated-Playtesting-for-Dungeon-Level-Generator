// Part 5 in Unity, the VANGUARD tab: the Scout and the agents, each with a
// report on the level on the right. In an army the vanguard is the group
// that goes ahead of everyone; here it is the ones who play the level before
// any player does.
//
// At the top, one mini button per member: Albert the Scout, then one per
// active persona. In MiniDungeons these are the tops of the two scales,
// Bruno the monster killer on the fight scale and Greta the treasure hunter
// on the treasure scale; the coward, the regular player and Rosa the runner
// are reached by moving a scale's handle. Each button shows the member's
// face, role and, as a coloured edge, how its game ends: green when it
// reaches the exit, red when it dies. A scale's button also has a thin strip
// in the scale's colours with a tick where the player stands. A click opens
// that member's report below. Every member has the same report, so they can
// be compared at a glance:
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
// A scale's report has the scale under the name plate, for example the
// fight scale from the coward (0) through the regular player (50) to the
// killer (100), drawn in the scale's colours. The player at the chosen point
// plays the level, and the whole report, WATCH too, is about that player.
// Between two reference players the portrait shows both of them side by
// side, split where the player stands, and the mini button and the name
// plate say "FIGHT 75". At 100 it is Bruno, the killer. Dragging moves only
// the number and the handle; letting go plays the level again
// (ToolState.ScaleGame). Pointing at the "i" beside the player's name opens
// a card with the scale's reference players.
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
            public string Short = "";    // on the mini button: "SCOUT", "KILLER", "FIGHT 75"
            public string Rank = "";     // on the red strip: "THE SCOUT", "AGENT"
            public string Name = "";     // big on the plate: "ALBERT", "BRUNO", "FIGHT 75"
            public string Motto = "";    // under the name: what it wants
            public string Portrait = ""; // a picture in Editor/Art
            public string Tip = "";      // the mini button's words

            // The player on a scale; Scale is null for the Scout and any persona on no scale.
            public Spectrum Scale;
            public int Point;                                  // its place on the scale, 0 to 100
            public string PortraitLo = "", PortraitHi = "";    // the two reference players beside it
            public float Share;                                // how far from the lower one to the upper one, 0 to 1
        }

        // The Scout, then the game's active personas in order. The persona at
        // the top of each spectrum (MiniDungeons: the killer for fight, the
        // hunter for treasure) is the player at that spectrum's point, from
        // `points` by the spectrum's id; a spectrum not in it stands at 100.
        public static List<Member> Members(GameDefinition game, IReadOnlyDictionary<string, int> points = null)
        {
            var members = new List<Member>
            {
                new Member
                {
                    Short = "SCOUT", Rank = "THE SCOUT", Name = "ALBERT",
                    Motto = "Tries every way, and takes the one that leaves the most HP.", Portrait = "scout",
                    Tip = "Albert the Scout. Tries every way, and takes the one that leaves the most HP.",
                },
            };
            foreach (Persona p in game.ActivePersonas())
            {
                Spectrum scale = null;
                if (game.Spectra != null)
                    foreach (Spectrum s in game.Spectra)
                        if (s.Points.Count > 1 && s.Points[s.Points.Count - 1].Persona == p.Id) { scale = s; break; }
                int point = 100;
                if (scale != null && points != null && points.TryGetValue(scale.Id, out int at)) point = at;
                Member onScale = scale != null ? ScaleMember(game, scale, point) : null;
                if (onScale != null)
                {
                    members.Add(onScale);
                    continue;
                }
                string shortName = ShortName(p);
                members.Add(new Member
                {
                    Persona = p, Short = shortName, Rank = "THE " + shortName,
                    Name = string.IsNullOrEmpty(p.Nickname) ? shortName : p.Nickname.ToUpperInvariant(),
                    Motto = p.Description,
                    Portrait = PortraitOf(p.Id),
                    Tip = Called(p) + ". " + p.Description,
                });
            }
            return members;
        }

        // The player at `point` on `scale`. At a reference point it carries
        // that reference player's own words. Between two it is "FIGHT 75",
        // and its portrait is the two reference players side by side.
        static Member ScaleMember(GameDefinition game, Spectrum scale, int point)
        {
            point = Mathf.Clamp(point, 0, 100);
            Persona persona = scale.AtHandle(game, point);
            if (persona == null) return null;
            int i = 0;
            while (i + 1 < scale.Points.Count - 1 && point > scale.Points[i + 1].At) ++i;
            SpectrumPoint lo = scale.Points[i], hi = scale.Points[Mathf.Min(i + 1, scale.Points.Count - 1)];
            Persona loP = game.FindPersona(lo.Persona), hiP = game.FindPersona(hi.Persona);
            float share = hi.At > lo.At ? (float)((point - lo.At) / (hi.At - lo.At)) : 0f;
            var m = new Member
            {
                Persona = persona, Scale = scale, Point = point, Share = share,
                PortraitLo = PortraitOf(lo.Persona), PortraitHi = PortraitOf(hi.Persona),
            };
            m.Portrait = share >= 0.5f ? m.PortraitHi : m.PortraitLo;
            Persona exact = share <= 0f ? loP : share >= 1f ? hiP : null;
            SpectrumPoint exactPoint = share <= 0f ? lo : hi;
            string place = ", at " + point.ToString(CultureInfo.InvariantCulture) + " on the " +
                           scale.Name.ToLowerInvariant() + " scale. ";
            if (exact != null)
            {
                string shortName = ShortName(exact);
                m.Short = shortName;
                m.Rank = "THE " + shortName;
                string nickname = NicknameAt(exactPoint, exact);
                m.Name = string.IsNullOrEmpty(nickname) ? shortName : nickname.ToUpperInvariant();
                m.Motto = exact.Description;
                m.Tip = CalledAt(exactPoint, exact) + place + exact.Description;
            }
            else
            {
                string at = point.ToString(CultureInfo.InvariantCulture);
                m.Short = scale.Name.ToUpperInvariant() + " " + at;
                m.Rank = "THE " + scale.Name.ToUpperInvariant() + " SCALE";
                m.Name = m.Short;
                m.Motto = "Between the " + loP.Name.ToLowerInvariant() + " (" + Whole(lo.At) + ") and the " +
                          hiP.Name.ToLowerInvariant() + " (" + Whole(hi.At) + ").";
                m.Tip = "A player" + place + m.Motto;
            }
            return m;
        }

        // The word on a mini button: the last word of the persona's name
        // ("Monster Killer" gives KILLER), or the first when the last is
        // "Player", which says nothing ("Regular Player" gives REGULAR).
        internal static string ShortName(Persona p)
        {
            string[] words = p.Name.Split(' ');
            string last = words[words.Length - 1];
            if (words.Length > 1 && last.Equals("Player", System.StringComparison.OrdinalIgnoreCase)) last = words[0];
            return last.ToUpperInvariant();
        }

        // "Bruno the monster killer", or "The coward" without a nickname.
        internal static string Called(Persona p)
        {
            return string.IsNullOrEmpty(p.Nickname)
                ? "The " + p.Name.ToLowerInvariant()
                : p.Nickname + " the " + p.Name.ToLowerInvariant();
        }

        // The name of the player at a point of a scale: the point's own name
        // when it has one (the regular player is Brad on the fight scale and
        // Chad on the treasure scale), else the persona's nickname.
        internal static string NicknameAt(SpectrumPoint point, Persona p) =>
            point != null && !string.IsNullOrEmpty(point.Nickname) ? point.Nickname : p.Nickname;

        // "Brad the regular player", as Called, with the point's own name.
        internal static string CalledAt(SpectrumPoint point, Persona p)
        {
            string nickname = NicknameAt(point, p);
            return string.IsNullOrEmpty(nickname)
                ? "The " + p.Name.ToLowerInvariant()
                : nickname + " the " + p.Name.ToLowerInvariant();
        }

        // A persona's picture in Editor/Art, or the Scout's when it has none.
        internal static string PortraitOf(string personaId)
        {
            string portrait = "agent-" + personaId;
            return Theme.Art(portrait) != null ? portrait : "scout";
        }

        static string Whole(double x) => ((int)System.Math.Round(x)).ToString(CultureInfo.InvariantCulture);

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
            List<Member> members = Members(state.Game, state.ScalePoints);
            int index = Mathf.Clamp(state.Member, 0, members.Count - 1);
            Member who = members[index];
            bool ready = state.HasLevel && (state.Roguelite || state.Report.Passed);

            // The rule that played agents, first: did the level keep it, and
            // how did each agent do.
            if (ready)
                foreach (CheckResult rule in state.AgentRules())
                {
                    VisualElement block = RuleResult(window, rule);
                    if (block != null) report.Add(block);
                }
            report.Add(Roster(window, members, index, ready));
            Outcome outcome = ready ? OutcomeOf(state, who) : new Outcome();
            // A player on a scale has an "i" beside its name, with a card
            // about the scale behind it, while the scale is shown.
            VisualElement info = ready && who.Scale != null ? ScaleInfo(state.Game, who.Scale, report) : null;
            var plate = new PlateView();
            report.Add(Top(state, who, outcome, ready, info, plate));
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
            if (who.Scale != null) report.Add(ScaleBlock(window, who, plate));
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

        // ── The rule that plays agents ──────────────────────────────────────

        // A designer's rule that plays agents (Monsters for a monster killer,
        // Treasure worth a detour) on the level on the map: whether the level kept it,
        // and each agent's game, with a green or red mark for each thing the
        // rule asked. These are the rule's own games, with damage rolled like
        // the game, so they can differ from the reports below when the Scout
        // counts damage another way. Pointing at an agent shows its way on the
        // map and what it went for.
        static VisualElement RuleResult(PlaytesterWindow window, CheckResult r)
        {
            ToolState state = window.State;
            Check check = state.Game.Goal.Checks.Find(c => c.Id == r.Id);
            if (check == null) return null;
            int min = Def.Setting(check, "min", 0), max = Def.Setting(check, "max", int.MaxValue);
            int keep = Def.Setting(check, "keep", 0);
            int stat = Solver.MainStat(state.Game, out _);
            string statName = stat >= 0 ? state.Game.Stats[stat].Label : "";
            string goal = Checks.GoalName(state.Game);

            var block = new VisualElement();
            block.AddToClassList("vg-rule-result");
            var head = Widgets.Row("vg-rule-result__head");
            head.Add(Theme.Text(r.Label.ToUpperInvariant(), "vg-stencil-bold", "vg-rule-result__title"));
            head.Add(Widgets.Spacer());
            var tag = Theme.Text(r.Passed ? "KEPT" : "BROKEN", "vg-stencil-bold", "vg-rule-result__tag");
            tag.AddToClassList(r.Passed ? "vg-rule-result__tag--kept" : "vg-rule-result__tag--broken");
            head.Add(tag);
            block.Add(head);
            if (r.RollsHeld >= 0)
            {
                var rolls = Theme.Text("Holds on " + r.RollsHeld + " of " + r.Rolls + " other damage rolls.", "vg-body",
                                       "vg-rule-result__rolls");
                rolls.tooltip = "The rule plays the level once, with the level's own damage roll. This counts how many of " +
                                r.Rolls + " other rolls it would also keep, so you can see how much the level rests on luck.";
                block.Add(rolls);
            }

            for (int i = 0; i < r.Agents.Count; ++i)
            {
                AgentResult a = r.Agents[i];
                Persona p = state.Game.FindPersona(a.Persona);
                var row = Widgets.Row("vg-rule-result__agent");
                row.Add(Theme.Picture(PortraitOf(a.Persona), 30, 36, "vg-rule-result__face"));
                var lines = new VisualElement();
                lines.AddToClassList("vg-rule-result__lines");
                lines.Add(Theme.Text(p != null ? ShortName(p) : a.Name.ToUpperInvariant(), "vg-stencil", "vg-rule-result__name"));
                string end = a.Won ? "Reached " + goal : a.Died ? "Died" : "Did not reach " + goal;
                if (check.Kind == CheckKind.Players && i < check.Players.Count)
                {
                    // A rule with a list of players: each player has its own
                    // measure and range (Methodology 3.5.5 and 3.5.6).
                    PlayerGoal pg = check.Players[i];
                    int lo = string.IsNullOrEmpty(pg.MinSetting) ? int.MinValue : Def.Setting(check, pg.MinSetting, int.MinValue);
                    int hi = string.IsNullOrEmpty(pg.MaxSetting) ? int.MaxValue : Def.Setting(check, pg.MaxSetting, int.MaxValue);
                    string range = lo == int.MinValue ? "at most " + hi : hi == int.MaxValue ? "at least " + lo : lo + " to " + hi;
                    lines.Add(RuleLine(a.Won, end));
                    if (a.Won) lines.Add(RuleLine(a.Value >= lo && a.Value <= hi, Checks.Unit(pg.Unit, a.Value) + " (" + range + ")"));
                }
                else if (i == 0)
                {
                    string asked = max == int.MaxValue ? "at least " + min : min + " to " + max;
                    lines.Add(RuleLine(a.Value >= min && a.Value <= max, TopLine(check, a) + " (" + asked + ")"));
                    lines.Add(RuleLine(a.Won, a.Won && stat >= 0 ? end + " with " + a.StatLeft + " " + statName : end));
                }
                else
                {
                    lines.Add(RuleLine(a.Won, end));
                    if (a.Won)
                    {
                        bool within = check.BottomAtMost ? a.Value <= keep : a.Value >= keep;
                        lines.Add(RuleLine(within, Checks.Unit(check.BottomUnit, a.Value) +
                                                   (check.BottomAtMost ? ", at most " + keep : ", " + keep + " needed")));
                        int full = stat >= 0 ? StatMax(state.Game, stat) : 0;
                        if (check.BottomMeasure == "stat_left" && full > 0) lines.Add(LimitBar(a.Value, keep, full, within));
                    }
                }
                row.Add(lines);
                row.tooltip = a.Reason;
                string hover = ToolState.RuleAgentPrefix + r.Id + ":" + i;
                row.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(hover));
                row.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));
                block.Add(row);
            }
            block.Add(Theme.Text("Point at a hero to see where it walked and what it went for, in order.", "vg-body",
                                 "vg-rule-result__hint"));
            return block;
        }

        // What the low-end player had left, as a small bar from 0 to the
        // stat's top (StatMax), with a bone notch at the limit: the coward's 34 HP of 40 and
        // the 30 it must keep, at a glance. Green when the limit is kept.
        static VisualElement LimitBar(int value, int limit, int full, bool ok)
        {
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("vg-rule-result__bar");
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("vg-rule-result__bar-fill");
            fill.AddToClassList(ok ? "vg-rule-result__bar-fill--ok" : "vg-rule-result__bar-fill--no");
            fill.style.width = new Length(Mathf.Clamp01((float)value / full) * 100f, LengthUnit.Percent);
            bar.Add(fill);
            var notch = new VisualElement { pickingMode = PickingMode.Ignore };
            notch.AddToClassList("vg-rule-result__bar-notch");
            notch.style.left = new Length(Mathf.Clamp01((float)limit / full) * 100f, LengthUnit.Percent);
            bar.Add(notch);
            return bar;
        }

        // What the top agent measured. When the measure counts extras, the
        // whole comes first: "6 fights, 4 extra", "82 steps, 48 extra". The
        // words come from the rule's unit ("extra fight|extra fights").
        static string TopLine(Check check, AgentResult a)
        {
            const string extra = "extra ";
            string units = check.TopUnit ?? "";
            int all = check.TopMeasure == "extra_threats" ? a.Fights.Count
                    : check.TopMeasure == "extra_steps" && a.Game != null ? a.Game.Steps : -1;
            if (all < 0 || !units.StartsWith(extra, System.StringComparison.Ordinal)) return Checks.Unit(units, a.Value);
            string[] words = units.Split('|');
            for (int w = 0; w < words.Length; ++w)
                if (words[w].StartsWith(extra, System.StringComparison.Ordinal)) words[w] = words[w].Substring(extra.Length);
            return Checks.Unit(string.Join("|", words), all) + ", " + a.Value + " extra";
        }

        // One thing the rule asked: a green mark when it holds, a red one
        // when it does not.
        static VisualElement RuleLine(bool ok, string text)
        {
            var line = Widgets.Row("vg-rule-result__line");
            var mark = new VisualElement { pickingMode = PickingMode.Ignore };
            mark.AddToClassList("vg-rule-result__mark");
            mark.AddToClassList(ok ? "vg-rule-result__mark--ok" : "vg-rule-result__mark--no");
            line.Add(mark);
            line.Add(Theme.Text(text, "vg-body", "vg-rule-result__text"));
            return line;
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
            Playtrace t = who.Scale != null ? state.ScaleGame(who.Scale.Id) : state.AgentGameOf(who.Persona.Id);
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
                VisualElement face = Face(m, 50, 60, "vg-roster__face", 2f);
                face.Add(Theme.Halftone("halftone-portrait", 4));
                cell.Add(face);
                cell.Add(ScaleStrip(m));
                cell.Add(Theme.Text(m.Short, "vg-stencil-bold", "vg-roster__name"));
                cell.tooltip = m.Tip.Replace("\n", " ") + (o.Known ? "\n" + Line(o) : "");
                cell.RegisterCallback<ClickEvent>(e => window.SelectMember(index));
                Widgets.Pressable(cell);
                row.Add(cell);
            }
            return row;
        }

        // A thin strip in the scale's colours under a scale member's face, with
        // a tick at its point, so the button shows where the player stands.
        // The Scout gets an empty strip, so every name sits at one height.
        static VisualElement ScaleStrip(Member m)
        {
            var strip = new VisualElement { pickingMode = PickingMode.Ignore };
            strip.AddToClassList("vg-roster__strip");
            if (m.Scale == null) return strip;
            var bar = new ScaleGradient(m.Scale);
            bar.AddToClassList("vg-roster__strip-bar");
            strip.Add(bar);
            var tick = new VisualElement { pickingMode = PickingMode.Ignore };
            tick.AddToClassList("vg-roster__strip-tick");
            tick.style.left = new Length(m.Point, LengthUnit.Percent);
            strip.Add(tick);
            return strip;
        }

        // A member's game in one sentence, for the mini button's tooltip.
        static string Line(Outcome o)
        {
            if (o.Alive) return "Reaches the exit in " + o.Steps + " steps with " + o.Hp + " HP.";
            if (o.Stuck) return "Finds nowhere to go after " + o.Steps + " steps.";
            return o.Steps > 0 ? "Dies after " + o.Steps + " steps." : "Finds no way out alive.";
        }

        // ── The portrait, the name plate and the stamp ──────────────────────

        // The parts of the portrait and the name plate that a scale's handle
        // changes while it is dragged (ScaleBlock), before the report is
        // built again.
        class PlateView
        {
            public VisualElement Frame;
            public Label Rank, Name, Motto;
        }

        static VisualElement Top(ToolState state, Member who, Outcome o, bool ready, VisualElement info, PlateView view)
        {
            var top = Widgets.Row("vg-scout__top");

            // The portrait: an ink frame and halftone dots over the picture.
            // The stamp sits on its lower edge, like a stamp on a photo, so
            // the name plate beside it stays clear.
            var portrait = new VisualElement { pickingMode = PickingMode.Ignore };
            portrait.AddToClassList("vg-portrait");
            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.AddToClassList("vg-portrait__frame");
            ShowPortrait(frame, who);
            portrait.Add(frame);
            view.Frame = frame;
            top.Add(portrait);

            // A name plate like a poster's: the rank on a red strip, the name
            // big, the motto under a thin rule.
            var texts = new VisualElement();
            texts.AddToClassList("vg-scout__texts");
            var plate = new VisualElement();
            plate.AddToClassList("vg-scout__plate");
            view.Rank = Theme.Text(who.Rank, "vg-heavy", "vg-scout__rank");
            plate.Add(view.Rank);
            var nameRow = Widgets.Row("vg-scout__name-row");
            Label name = Theme.Text(who.Name, "vg-stencil", "vg-scout__name");
            view.Name = name;
            nameRow.Add(name);
            if (info != null) nameRow.Add(info);
            plate.Add(nameRow);
            // A long name ("TREASURE 85") gets smaller, so the "i" still fits.
            name.RegisterCallback<GeometryChangedEvent>(e => FitName(name, plate, info));
            plate.RegisterCallback<GeometryChangedEvent>(e => FitName(name, plate, info));
            var rule = new VisualElement { pickingMode = PickingMode.Ignore };
            rule.AddToClassList("vg-scout__rule");
            plate.Add(rule);
            view.Motto = Theme.Text(who.Motto, "vg-body", "vg-scout__motto");
            plate.Add(view.Motto);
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

        const float NameSize = 44f, NameSizeLeast = 26f;   // vg-scout__name's size, and the smallest it may get

        // The name as big as the plate allows beside the "i": its own size
        // when it fits, else smaller, down to NameSizeLeast. It is measured at
        // its present size, so a shorter name grows back.
        static void FitName(Label name, VisualElement plate, VisualElement info)
        {
            float room = plate.layout.width;
            if (info != null) room -= info.layout.width + info.resolvedStyle.marginLeft;
            float now = name.resolvedStyle.fontSize;
            if (float.IsNaN(room) || room <= 0f || float.IsNaN(now) || now <= 0f) return;
            Vector2 need = name.MeasureTextSize(name.text, 0f, VisualElement.MeasureMode.Undefined,
                                                0f, VisualElement.MeasureMode.Undefined);
            if (need.x <= 0f) return;
            float atFull = need.x * NameSize / now;
            float size = atFull <= room ? NameSize : Mathf.Max(NameSizeLeast, Mathf.Floor(NameSize * room / atFull * 0.97f));
            if (Mathf.Abs(size - now) > 0.5f) name.style.fontSize = size;
        }

        // The portrait in its frame: the member's picture, or for a player
        // between two reference players both of them, split where it stands,
        // with halftone dots over it. Called again while a scale's handle is
        // dragged.
        static void ShowPortrait(VisualElement frame, Member who)
        {
            frame.Clear();
            bool split = who.Scale != null && who.Share > 0f && who.Share < 1f;
            Texture2D t = Theme.Art(split ? who.PortraitLo : who.Portrait);
            frame.style.backgroundImage = t != null ? new StyleBackground(t) : new StyleBackground(StyleKeyword.None);
            if (split) AddUpperPortrait(frame, who, 104, 124, 3f);
            frame.Add(Theme.Halftone("halftone-portrait", 5));
        }

        // A member's face at any size, split like the portrait when the member
        // stands between two reference players on a scale (the mini buttons,
        // the tab). `border` is the width of the element's own border.
        internal static VisualElement Face(Member m, float width, float height, string className, float border)
        {
            bool split = m.Scale != null && m.Share > 0f && m.Share < 1f;
            VisualElement face = Theme.Picture(split ? m.PortraitLo : m.Portrait, width, height, className);
            if (split) AddUpperPortrait(face, m, width, height, border);
            return face;
        }

        // The upper reference player over the right part of a picture, as
        // wide as the player is far along from the lower one, with a brass
        // seam where the two meet. `width` and `height` are the picture's,
        // with a border of `border` on each side.
        static void AddUpperPortrait(VisualElement frame, Member who, float width, float height, float border)
        {
            float inner = width - 2f * border, innerHeight = height - 2f * border;
            float cut = Mathf.Round(inner * (1f - who.Share));
            var clip = new VisualElement { pickingMode = PickingMode.Ignore };
            clip.AddToClassList("vg-portrait__clip");
            clip.style.left = cut;
            var upper = Theme.Picture(who.PortraitHi, inner, innerHeight, "vg-portrait__upper");
            upper.style.left = -cut;
            clip.Add(upper);
            frame.Add(clip);
            var seam = new VisualElement { pickingMode = PickingMode.Ignore };
            seam.AddToClassList("vg-portrait__seam");
            seam.style.left = cut - 1f;
            frame.Add(seam);
        }

        // ── The scale ───────────────────────────────────────────────────────

        // The scale on its plate: soot under a faint wash of the scale's own
        // colours, edged on the left in its low colour and on the right in
        // its high colour, so it stands out from the report. There is no title: the name plate above
        // already says which scale this is, and its "i" explains it
        // (ScaleInfo). While the handle is dragged, the portrait and the name
        // plate follow it (PlateView); letting go plays the level again.
        static VisualElement ScaleBlock(PlaytesterWindow window, Member who, PlateView view)
        {
            GameDefinition game = window.State.Game;
            Spectrum scale = who.Scale;
            string scaleId = scale.Id;
            var block = new VisualElement();
            block.AddToClassList("vg-scale");
            block.style.borderLeftColor = ScaleGradient.Low(scale);
            block.style.borderRightColor = ScaleGradient.High(scale);
            var wash = new ScaleGradient(scale);
            wash.AddToClassList("vg-scale__wash");
            block.Add(wash);
            var track = new ScaleTrack(game, scale, who.Point, point => window.SetScalePoint(scaleId, point));
            track.Moved += point =>
            {
                Member m = ScaleMember(game, scale, point);
                if (m == null || view.Frame == null) return;
                ShowPortrait(view.Frame, m);
                view.Rank.text = m.Rank;
                view.Name.text = m.Name;
                view.Motto.text = m.Motto;
            };
            block.Add(track);
            return block;
        }

        // The "i" beside a scale player's name: a brass disc with an ink "i"
        // and a red copy a little to the side, like two print plates that do
        // not quite line up. Pointing at it opens the scale's card
        // (ScaleCard), added to `report` so it lies over the blocks below.
        static VisualElement ScaleInfo(GameDefinition game, Spectrum scale, VisualElement report)
        {
            var badge = new VisualElement();
            badge.AddToClassList("vg-info");
            var shadow = new VisualElement { pickingMode = PickingMode.Ignore };
            shadow.AddToClassList("vg-info__shadow");
            badge.Add(shadow);
            var disc = new VisualElement { pickingMode = PickingMode.Ignore };
            disc.AddToClassList("vg-info__disc");
            var letter = Theme.Text("i", "vg-stencil-bold", "vg-info__letter");
            letter.pickingMode = PickingMode.Ignore;
            disc.Add(letter);
            badge.Add(disc);
            VisualElement card = ScaleCard(game, scale);
            report.Add(card);
            badge.RegisterCallback<PointerEnterEvent>(e => ShowCard(card, badge, report));
            badge.RegisterCallback<PointerLeaveEvent>(e => card.style.display = DisplayStyle.None);
            return badge;
        }

        const float CardWidth = 340f;

        // The card under the "i", from the "i"'s left edge, kept inside the
        // report, and on top of everything else in it.
        static void ShowCard(VisualElement card, VisualElement info, VisualElement report)
        {
            Rect b = info.worldBound;
            Vector2 corner = report.WorldToLocal(new Vector2(b.xMin, b.yMax));
            float room = report.layout.width;
            if (float.IsNaN(room) || room <= 0f) return;
            float width = Mathf.Min(CardWidth, room);
            card.style.width = width;
            card.style.left = Mathf.Clamp(corner.x - 12f, 0f, room - width);
            card.style.top = corner.y + 8f;
            card.style.display = DisplayStyle.Flex;
            card.BringToFront();
        }

        // The card behind the scale's "i": what the scale is about, its
        // reference players from 0 down to 100 beside a bar in the scale's
        // colours, each with its face, its point and what it wants, and how
        // the handle works.
        static VisualElement ScaleCard(GameDefinition game, Spectrum scale)
        {
            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.AddToClassList("vg-scale-card");
            card.style.display = DisplayStyle.None;
            card.Add(Theme.Text(scale.Name.ToUpperInvariant() + " SCALE", "vg-stencil-bold", "vg-scale-card__title"));
            if (!string.IsNullOrEmpty(scale.Description))
                card.Add(Theme.Text(scale.Description, "vg-body", "vg-scale-card__lead"));

            var body = Widgets.Row("vg-scale-card__body");
            var line = new ScaleGradient(scale, true);
            line.AddToClassList("vg-scale-card__line");
            body.Add(line);
            var players = new VisualElement();
            players.AddToClassList("vg-scale-card__players");
            foreach (SpectrumPoint p in scale.Points)
            {
                Persona reference = game.FindPersona(p.Persona);
                if (reference == null) continue;
                var row = Widgets.Row("vg-scale-card__player");
                row.Add(Theme.Picture(PortraitOf(p.Persona), 30, 36, "vg-scale-card__face"));
                var texts = new VisualElement();
                texts.AddToClassList("vg-scale-card__texts");
                var head = Widgets.Row("vg-scale-card__head");
                var name = Theme.Text(ShortName(reference), "vg-stencil-bold", "vg-scale-card__name");
                name.style.color = ScaleGradient.At(scale, p.At);
                head.Add(name);
                head.Add(Theme.Text(Whole(p.At), "vg-stencil", "vg-scale-card__at"));
                texts.Add(head);
                texts.Add(Theme.Text(reference.Description, "vg-body", "vg-scale-card__want"));
                row.Add(texts);
                players.Add(row);
            }
            body.Add(players);
            card.Add(body);
            card.Add(Theme.Text(HandleHelp(scale), "vg-body", "vg-scale-card__foot"));
            foreach (VisualElement e in card.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            return card;
        }

        // How the handle works, under the reference players.
        static string HandleHelp(Spectrum scale)
        {
            string text = "A point between two players mixes them.";
            if (scale.Bend.Count == 21) text += " The handle is bent, so equal moves change the play about equally.";
            return text + " The player plays the level again when you let go.";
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
                string hover = who.Persona == null ? ToolState.ScoutPath
                             : who.Scale != null ? ToolState.ScalePathPrefix + who.Scale.Id
                             : ToolState.AgentPathPrefix + who.Persona.Id;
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
                    : (who.Scale != null ? "The player at " + who.Point + " on the " + who.Scale.Name.ToLowerInvariant() + " scale"
                                         : "The " + who.Persona.Name.ToLowerInvariant()) +
                      " plays the level here, step by step. Space pauses, Esc goes back.",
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
