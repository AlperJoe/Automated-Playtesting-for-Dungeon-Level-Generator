// Part 5 in Unity, THE SCOUT tab: Albert the Scout's report on the level on
// the right.
//
// The Scout is the one who goes in first. The solver walks every way through
// the level and the Scout reports what it found: a stamp (SURVIVED or DIED),
// the main stat at the goal with a bar ("HP AT EXIT"), and the steps of his
// way (ALBERT'S WAY), the safest way he found; pointing at it shows that way
// on the map. These numbers come right under the stamp and flash when they
// change, so a change is seen at once.
//
// Under the numbers is how he counts random amounts, for MiniDungeons the
// monster damage: RANDOM (each monster rolled once, like the game), BEST
// CASE, AVERAGE CASE and WORST CASE, each with the number a monster hits.
// It is a way of looking at the level on the map: picking one never makes a
// new level, so the designer sees how the same level goes with stronger or
// weaker monsters (ToolState.ScoutMode). In Roguelite, the HP after each
// floor of the run follows, and a click shows that floor. THE SQUAD, at the
// bottom, lists the checks that need agents, where agents will join.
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

        // The stamp on screen now ("SURVIVED", "DIED" or none), so a new
        // verdict lands and the same one stays still.
        static string shownStamp = "";

        public static Verdict VerdictOf(ToolState state)
        {
            if (!state.HasLevel) return Verdict.Waiting;
            if (state.Roguelite && state.Run != null) return state.Run.Survivable ? Verdict.Survived : Verdict.Died;
            SolverResult s = state.ScoutSolve;
            if (s == null || !s.Ran) return Verdict.NoCheck;
            return s.Survivable ? Verdict.Survived : Verdict.Died;
        }

        // The words on the Scout's tab.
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
            var scout = new VisualElement();
            scout.AddToClassList("vg-scout");
            into.Add(scout);
            var report = new VisualElement();
            scout.Add(report);
            BuildReport(window, report);
            window.PanelBinder.Add(() => BuildReport(window, report));
            VisualElement squad = Squad(window.State.Game);
            if (squad != null) scout.Add(squad);
        }

        static void BuildReport(PlaytesterWindow window, VisualElement report)
        {
            ToolState state = window.State;
            report.Clear();
            report.Add(Top(state));
            if (!state.HasLevel)
            {
                report.Add(Theme.Text("Choose an expedition on the right.", null, "vg-scout__waiting"));
                return;
            }
            // The answer first, right under the stamp; then how it was counted.
            report.Add(Numbers(window));
            VisualElement damage = Damage(window);
            if (damage != null) report.Add(damage);
            if (state.Roguelite && state.Run != null) report.Add(Chain(window));
        }

        // ── The portrait, the name plate and the stamp ──────────────────────

        static VisualElement Top(ToolState state)
        {
            var top = Widgets.Row("vg-scout__top");

            // The portrait: an ink frame, halftone dots over the picture and
            // a red shadow beside it (two layers, because USS has no box shadow).
            var portrait = new VisualElement { pickingMode = PickingMode.Ignore };
            portrait.AddToClassList("vg-portrait");
            var shadow = new VisualElement { pickingMode = PickingMode.Ignore };
            shadow.AddToClassList("vg-portrait__shadow");
            portrait.Add(shadow);
            var frame = Theme.Picture("scout", 118, 140, "vg-portrait__frame");
            frame.Add(Theme.Halftone("halftone-portrait", 5));
            portrait.Add(frame);
            top.Add(portrait);

            // A name plate like a poster's: the rank on a red strip, the name
            // big, the motto under a thin rule.
            var texts = new VisualElement();
            texts.AddToClassList("vg-scout__texts");
            var plate = new VisualElement();
            plate.AddToClassList("vg-scout__plate");
            plate.Add(Theme.Text("THE SCOUT", "vg-heavy", "vg-scout__rank"));
            plate.Add(Theme.Text("ALBERT", "vg-stencil", "vg-scout__name"));
            var rule = new VisualElement { pickingMode = PickingMode.Ignore };
            rule.AddToClassList("vg-scout__rule");
            plate.Add(rule);
            plate.Add(Theme.Text("Goes in first.\nComes back with the truth.", null, "vg-scout__motto"));
            texts.Add(plate);

            Verdict v = VerdictOf(state);
            if (v == Verdict.Survived || v == Verdict.Died)
            {
                var stamp = Theme.Text(v == Verdict.Survived ? "SURVIVED" : "DIED", "vg-stencil", "vg-stamp");
                if (v == Verdict.Died) stamp.AddToClassList("vg-stamp--died");
                // The stamp lands only when the verdict is new. The report is
                // built again after every value change, and a stamp that kept
                // landing would be noise.
                if (stamp.text != shownStamp) Widgets.EnterSoftly(stamp, "vg-stamp--enter", "vg-stamp--from");
                shownStamp = stamp.text;
                texts.Add(stamp);
            }
            else
            {
                shownStamp = "";
            }
            if (v == Verdict.NoCheck)
                texts.Add(Theme.Text("The solver could not work on this level.", null, "vg-scout__note"));
            top.Add(texts);
            return top;
        }

        // ── How monsters hit ────────────────────────────────────────────────

        // Four buttons: the way of counting, with the number a monster hits
        // that way. It changes only how the Scout counts, never the level.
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
            block.Add(Theme.Text(title.ToUpperInvariant(), "vg-heavy", "vg-section-title"));
            var row = Widgets.Row("vg-filter__row");
            for (int i = 0; i < Checks.SurvivalModes.Length; ++i)
            {
                int index = i;
                RandomMode mode = Checks.SurvivalModes[i];
                bool named = setting != null && i < setting.Options.Count;
                string name = named ? setting.Options[i] : ModeName(mode);
                string help = setting != null && i < setting.OptionHelp.Count && setting.OptionHelp[i].Length > 0
                    ? setting.OptionHelp[i] : ModeHelp(mode);
                var button = new VisualElement { tooltip = help };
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

        // One line for the readout beside the map: "28 steps, 31 HP left."
        public static string ShortLine(ToolState state)
        {
            SolverResult s = state.Roguelite ? state.CurrentRunLevel?.Solve : state.ScoutSolve;
            if (s == null || !s.Ran) return state.Roguelite ? "The Scout never gets to this floor." : "Not measured.";
            if (!s.Survivable) return "No way out alive.";
            int main = Solver.MainStat(state.Game, out _);
            string hp = main >= 0 ? ", " + s.StatLeft + " " + state.Game.Stats[main].Label + " left" : "";
            return s.Steps + " steps" + hp + ".";
        }

        // The name of the chosen way of counting, for example "Worst case".
        public static string ModeLabel(ToolState state)
        {
            Param setting = state.SurvivalSetting;
            int i = Mathf.Clamp(state.ScoutMode, 0, Checks.SurvivalModes.Length - 1);
            string name = setting != null && i < setting.Options.Count ? setting.Options[i] : ModeName(Checks.SurvivalModes[i]);
            string title = setting != null ? setting.Label : "Random amounts";
            return title + ": " + name;
        }

        // ── HP at the goal, and the steps ───────────────────────────────────

        static VisualElement Numbers(PlaytesterWindow window)
        {
            ToolState state = window.State;
            GameDefinition game = state.Game;
            int main = Solver.MainStat(game, out _);
            string goal = Checks.GoalName(game).ToUpperInvariant();

            // What to show: the level alone (One level), or this floor with
            // the HP carried in (Roguelite).
            SolverResult s;
            int cameIn = -1;
            if (state.Roguelite && state.Run != null)
            {
                RunLevel level = state.CurrentRunLevel;
                s = level != null ? level.Solve : null;
                if (level != null && main >= 0 && level.StartStats.Count > main) cameIn = level.StartStats[main];
            }
            else
            {
                s = state.ScoutSolve;
            }
            bool known = s != null && s.Ran;
            bool alive = known && s.Survivable;
            int left = alive ? s.StatLeft : -1, steps = alive ? s.Steps : -1;

            var row = Widgets.Row("vg-numbers");
            if (main >= 0)
            {
                int max = StatMax(game, main);
                var box = NumberBox(game.Stats[main].Label.ToUpperInvariant() + " AT " + goal,
                                    !known ? "?" : alive ? left + " / " + max : "0");
                var bar = new VisualElement();
                bar.AddToClassList("vg-bar");
                var fill = new VisualElement();
                fill.AddToClassList("vg-bar__fill");
                float share = alive && max > 0 ? Mathf.Clamp01(left / (float)max) : 0f;
                fill.style.width = new Length(share * 100f, LengthUnit.Percent);
                fill.style.backgroundColor = share > 0.5f ? Theme.Alive : share > 0.25f ? Theme.Brass : Theme.Blood;
                bar.Add(fill);
                box.Add(bar);
                if (cameIn >= 0) box.Add(Theme.Text("Came in with " + cameIn + ".", null, "vg-number__sub"));
                row.Add(box);
            }

            // Albert's way is the safest way, so it can be longer than the
            // shortest way. Pointing at the box shows it on the map.
            var stepsBox = NumberBox("ALBERT'S WAY", alive ? steps.ToString(CultureInfo.InvariantCulture) : "–",
                                     alive ? "steps" : null);
            if (!alive)
                stepsBox.Add(Theme.Text(!known ? (state.Roguelite ? "Never got this far" : "Not measured")
                                               : "No way out alive", null, "vg-number__sub"));
            else
            {
                stepsBox.tooltip = "Point here to see Albert's way on the map.";
                stepsBox.AddToClassList("vg-number--hover");
                stepsBox.RegisterCallback<PointerEnterEvent>(e => window.SetHoverCheck(ToolState.ScoutPath));
                stepsBox.RegisterCallback<PointerLeaveEvent>(e => window.SetHoverCheck(""));
            }
            row.Add(stepsBox);

            // A flash when the answer is new: the boxes light up brass and
            // fade back, so the designer sees that something changed.
            string shown = known + "|" + alive + "|" + left + "|" + steps + "|" + state.ScoutMode + "|" + state.Seed;
            if (shownNumbers.Length > 0 && shown != shownNumbers)
            {
                row.AddToClassList("vg-numbers--changed");
                row.schedule.Execute(() => row.RemoveFromClassList("vg-numbers--changed")).StartingIn(60);
            }
            shownNumbers = shown;
            return row;
        }

        // The numbers on screen now, so a new answer flashes and the same one stays still.
        static string shownNumbers = "";

        // A title over a big number, with a small unit after the number ("28 steps").
        static VisualElement NumberBox(string title, string value, string unit = null)
        {
            var box = new VisualElement();
            box.AddToClassList("vg-number");
            box.Add(Theme.Text(title, "vg-heavy", "vg-number__title"));
            var row = Widgets.Row("vg-number__row");
            row.Add(Theme.Text(value, "vg-stencil", "vg-number__value"));
            if (!string.IsNullOrEmpty(unit)) row.Add(Theme.Text(unit, null, "vg-number__unit"));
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

        // ── The run (Roguelite) ─────────────────────────────────────────────

        static VisualElement Chain(PlaytesterWindow window)
        {
            ToolState state = window.State;
            RunReport run = state.Run;
            string stat = run.Stat >= 0 ? state.Game.Stats[run.Stat].Label.ToUpperInvariant() : "RESULT";

            var block = new VisualElement();
            block.AddToClassList("vg-chain");
            block.Add(Theme.Text(stat + " AFTER EACH FLOOR", "vg-heavy", "vg-section-title"));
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


        // ── The squad: checks that need agents ──────────────────────────────

        static VisualElement Squad(GameDefinition game)
        {
            var later = new List<Check>();
            foreach (Check c in game.Goal.Checks)
                if (c.NeedsAgents) later.Add(c);
            if (later.Count == 0) return null;

            var block = new VisualElement();
            block.AddToClassList("vg-squad");
            block.Add(Theme.Text("THE SQUAD", "vg-heavy", "vg-section-title"));
            block.Add(Theme.Text("Agents join the Scout here, each with its own goals to test.", null, "vg-orders__intro"));
            foreach (Check c in later)
            {
                var card = new VisualElement { tooltip = c.Help };
                card.AddToClassList("vg-check");
                card.AddToClassList("vg-check--later");
                var header = Widgets.Row("vg-check__header");
                header.Add(Theme.Text(c.Label, "vg-heavy", "vg-check__name"));
                header.Add(Widgets.Spacer());
                header.Add(Theme.Text("comes with agents", null, "vg-check__agents"));
                card.Add(header);
                block.Add(card);
            }
            return block;
        }
    }
}
