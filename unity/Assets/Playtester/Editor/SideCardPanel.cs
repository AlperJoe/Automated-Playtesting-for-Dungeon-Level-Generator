// Part 5 in Unity, the side card on the level page: for a level made for a
// player on the square (One level), what that player did and paid, and what
// the other players did (decision 10). Only the player at the point decides
// whether the level is kept; the rest is information and changes nothing.
//   - the player: its portrait, its name, how much of each end player's wish
//     it has, and KEPT;
//   - ON THE WAY: HP at the exit, steps, and what it took of what the level has;
//   - WHAT IT PAID: each deciding price on this level, with the range it was
//     asked for, and where this level stands among the development levels
//     (PriceRange with a marker);
//   - HOW IT WAS MADE: the label of the guided change loop (ChangeLoop):
//     generated as it is, changed by moving things, changed in damage as
//     well, or no fit; each change it kept, with what the games showed; and
//     on how many other damage rolls on the same map the player still fits;
//   - ALSO ON THIS LEVEL: its other prices, how many of the players around
//     the point pay within the same ranges, and deaths.
// Everything comes from the check's result (CheckResult.Square) and the side
// card (GenerationReport.SideCard); the bars come from the point table.

using System.Collections.Generic;
using System.Globalization;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class SideCardPanel
    {
        // The card, or null when the level was not made for a player on the square.
        public static VisualElement Build(PlaytesterWindow window)
        {
            ToolState state = window.State;
            GameDefinition game = state.Game;
            List<double> at = SquareGoal.Picked(game);
            Check check = SquareGoal.CheckOf(game);
            if (at == null || check == null || game.Square == null || game.Square.Table == null || state.Report.Level.Empty) return null;
            CheckResult result = state.ResultOf(check.Id);
            if (result == null || !result.Ran || result.Square.Count == 0) return null;
            SquarePlayer player = result.Square[0];

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("vg-sidecard");
            VisualElement card = scroll.contentContainer;
            card.Add(Header(game, at, result.Passed));
            if (player.Game != null) card.Add(OnTheWay(state, player.Game));
            card.Add(Paid(game, at, player));
            if (state.Report.Loop != null) card.Add(Made(state.Report));
            if (state.Report.SideCard != null) card.Add(Also(game, state.Report.SideCard));
            return scroll;
        }

        static VisualElement Header(GameDefinition game, List<double> at, bool kept)
        {
            Spectrum fight = SquareLook.Scale(game, 0), treasure = SquareLook.Scale(game, 1);
            var row = Widgets.Row("vg-sidecard__who");
            var face = new BlendFace("vg-sidecard__portrait");
            face.Show(game, at);
            Color edge = SquareLook.CellColour(game, at[0], at[1]);
            face.style.borderTopColor = edge;
            face.style.borderBottomColor = edge;
            face.style.borderLeftColor = edge;
            face.style.borderRightColor = edge;
            row.Add(face);
            var words = new VisualElement();
            words.AddToClassList("vg-sidecard__who-words");
            words.Add(Theme.Text(SquareLook.NameOf(game, at), "vg-stencil", "vg-sidecard__name"));
            words.Add(Theme.Text(fight.Name.ToUpperInvariant() + " " + SquareLook.Whole(at[0]) + " · " +
                                 treasure.Name.ToUpperInvariant() + " " + SquareLook.Whole(at[1]), null, "vg-square__point"));
            var mix = Widgets.Row("vg-sidecard__mix");
            AddShare(mix, game, fight, at[0]);
            AddShare(mix, game, treasure, at[1]);
            words.Add(mix);
            row.Add(words);
            row.Add(Widgets.Spacer());
            var stamp = Theme.Text(kept ? "KEPT" : "NOT KEPT", "vg-stencil", "vg-sidecard__stamp");
            stamp.AddToClassList(kept ? "vg-sidecard__stamp--kept" : "vg-sidecard__stamp--not");
            row.Add(stamp);
            return row;
        }

        // "22% BRUNO" in the colour of the end, or nothing at the middle.
        static void AddShare(VisualElement row, GameDefinition game, Spectrum s, double handle)
        {
            SpectrumPoint end = SquareLook.EndOf(s, handle);
            if (end == null) return;
            var label = Theme.Text(Mathf.RoundToInt(SquareLook.Share(s, handle) * 100f) + "% " + SquareLook.Nickname(game, end), null,
                                   "vg-sidecard__share");
            label.style.color = SquareLook.TextColour(SquareLook.SideColour(s, handle));
            row.Add(label);
        }

        static VisualElement Section(string title, string note)
        {
            var block = new VisualElement();
            block.AddToClassList("vg-square__section");
            var head = Widgets.Row("vg-square__section-head");
            head.Add(Theme.Text(title, "vg-heavy", "vg-square__section-title"));
            head.Add(Widgets.Spacer());
            if (!string.IsNullOrEmpty(note)) head.Add(Theme.Text(note, "vg-body", "vg-square__note"));
            block.Add(head);
            return block;
        }

        // HP at the exit, steps, and what it took of each kind of thing.
        static VisualElement OnTheWay(ToolState state, Playtrace t)
        {
            GameDefinition game = state.Game;
            Level level = state.Report.Level;
            var block = Section("ON THE WAY", null);
            var row = Widgets.Row("vg-sidecard__way");
            int main = Solver.MainStat(game, out _);
            if (main >= 0 && main < t.Stats.Count)
            {
                Stat s = game.Stats[main];
                Param start = game.FindParam(s.StartObject, s.StartParam);
                row.Add(Tile(null, t.Stats[main].ToString(CultureInfo.InvariantCulture), start != null ? " / " + start.Value : "",
                             s.Label + " at the exit"));
            }
            row.Add(Tile(null, t.Steps.ToString(CultureInfo.InvariantCulture), "", "steps"));
            for (int i = 0; i < game.Objects.Count; ++i)
            {
                ObjectDef obj = game.Objects[i];
                if (!ScoutPanel.Takeable(game, obj)) continue;
                int onLevel = 0;
                for (int c = 0; c < level.Thing.Length; ++c)
                    if (level.Thing[c] == i) ++onLevel;
                if (onLevel == 0) continue;
                int taken = i < t.Taken.Length ? t.Taken[i] : 0;
                row.Add(Tile(new IconElement(game.Id, obj.Look, 24f), taken.ToString(CultureInfo.InvariantCulture), " / " + onLevel,
                             obj.Id + (obj.Category == Category.Threat ? " killed" : " taken")));
            }
            block.Add(row);
            return block;
        }

        static VisualElement Tile(VisualElement icon, string value, string of, string what)
        {
            var tile = new VisualElement();
            tile.AddToClassList("vg-sidecard__tile");
            var top = Widgets.Row("vg-sidecard__tile-top");
            if (icon != null) top.Add(icon);
            top.Add(Theme.Text(value, "vg-stencil", "vg-sidecard__tile-value"));
            if (of.Length > 0) top.Add(Theme.Text(of, "vg-heavy", "vg-sidecard__tile-of"));
            tile.Add(top);
            tile.Add(Theme.Text(what, "vg-body", "vg-sidecard__tile-what"));
            return tile;
        }

        // Each deciding price on this level, with its range and where the
        // level stands among the development levels.
        static VisualElement Paid(GameDefinition game, List<double> at, SquarePlayer player)
        {
            PlayerSquare q = game.Square;
            Spectrum fight = SquareLook.Scale(game, 0), treasure = SquareLook.Scale(game, 1);
            var block = Section("WHAT IT PAID", "the bone mark: this level among the development levels");
            PointRow row = q.Table.At(at);
            foreach (PriceReading r in player.Prices)
            {
                var price = new VisualElement();
                price.AddToClassList("vg-price");
                var top = Widgets.Row("vg-price__top");
                top.Add(Theme.Text(r.Label, "vg-body", "vg-price__label"));
                top.Add(Widgets.Spacer());
                top.Add(Theme.Text("asked " + (r.Min == r.Max ? r.Min.ToString(CultureInfo.InvariantCulture) : r.Min + "–" + r.Max),
                                   "vg-body", "vg-price__vs"));
                var value = Theme.Text(r.Value + " " + SquareLook.Unit(r.Unit, r.Value), "vg-stencil-bold", "vg-price__range");
                if (!r.InRange) value.AddToClassList("vg-price__range--out");
                top.Add(value);
                price.Add(top);

                int[] all = null;
                if (r.IsFact) q.Table.Facts.TryGetValue(r.Id, out all);
                else if (row != null) row.Prices.TryGetValue(r.Id, out all);
                if (all != null && row != null)
                {
                    var counted = new List<int>();
                    for (int i = 0; i < all.Length; ++i)
                        if (row.Reached[i]) counted.Add(all[i]);
                    PointMeasure m = q.Measures.Find(x => x.Id == r.Id);
                    bool isPrice = m != null && Measures.IsCompared(game, m.Measure);
                    Color colour = m != null ? SquareLook.SideColour(m.Scale == fight.Id ? fight : treasure, m.Scale == fight.Id ? at[0] : at[1])
                                             : SquareLook.SideColour(treasure, at[1]);
                    var range = new Param { Id = "min", Value = r.Min };
                    var rangeHigh = new Param { Id = "max", Value = r.Max };
                    price.Add(new PriceRange(counted, isPrice, colour, range, rangeHigh, null, r.Value));
                }
                block.Add(price);
            }
            return block;
        }

        // How the level was made (ChangeLoop).
        static VisualElement Made(GenerationReport report)
        {
            ChangeReport loop = report.Loop;
            var block = Section("HOW IT WAS MADE", "the guided change loop");
            string stampText = loop.Label == FitLabel.Generated ? "GENERATED"
                             : loop.Label == FitLabel.Positions ? "CHANGED · POSITIONS"
                             : loop.Label == FitLabel.Damage ? "CHANGED · DAMAGE" : "NO FIT";
            var stamp = Theme.Text(stampText, "vg-stencil", "vg-sidecard__made");
            stamp.AddToClassList("vg-sidecard__made--" + loop.Label.ToString().ToLowerInvariant());
            block.Add(stamp);
            block.Add(Theme.Text(ChangeLoop.LabelWords(loop.Label), "vg-body", "vg-sidecard__line"));

            if (loop.Changes.Count > 0)
            {
                var box = new VisualElement();
                box.AddToClassList("vg-sidecard__box");
                box.Add(Theme.Text("CHANGES IT KEPT", "vg-heavy", "vg-sidecard__box-title"));
                for (int i = 0; i < loop.Changes.Count; ++i)
                    box.Add(Theme.Text((i + 1) + ". " + loop.Changes[i].Reason, "vg-body", "vg-sidecard__change"));
                block.Add(box);
            }

            string counts = report.Tries + (report.Tries == 1 ? " level tried" : " levels tried");
            if (loop.Candidates > 0) counts += ", then " + loop.Candidates + " changes tried and " + loop.Changes.Count + " kept";
            if (loop.DamageTotal > 0) counts += ". Damage changed by " + loop.DamageTotal + " HP in all";
            counts += ". " + loop.Seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s.";
            block.Add(Theme.Text(counts, "vg-body", "vg-sidecard__line"));
            if (loop.OtherRolls > 0)
                block.Add(Theme.Text("With " + loop.OtherRolls + " other damage rolls on this map, the player still fits on " +
                                     loop.OtherRollsFit + ".", "vg-body", "vg-sidecard__line"));
            return block;
        }

        // The other prices, the players around the point, and deaths.
        static VisualElement Also(GameDefinition game, SideCard card)
        {
            var block = Section("ALSO ON THIS LEVEL", "information only");
            if (card.Others.Count > 0)
            {
                var others = new VisualElement();
                others.AddToClassList("vg-sidecard__box");
                others.Add(Theme.Text("ITS OTHER PRICES", "vg-heavy", "vg-sidecard__box-title"));
                foreach (PriceReading r in card.Others) others.Add(Line(r));
                block.Add(others);
            }

            string near = card.SamePrices == 0
                ? "None of the " + card.Neighbours + " players around the point pays the same prices."
                : card.InRange + " of the " + card.SamePrices + " players around the point who pay the same prices stay within the ranges.";
            block.Add(Theme.Text(near, "vg-body", "vg-sidecard__line"));

            if (card.Deaths.Count == 0)
            {
                var none = Theme.Text("No one died: not the player or the players around it.", "vg-body", "vg-sidecard__line");
                none.AddToClassList("vg-sidecard__state--alive");
                block.Add(none);
            }
            else
            {
                var names = new List<string>();
                foreach (List<double> d in card.Deaths) names.Add(SquareLook.NameOf(game, d) + " " + SquareLook.At(d));
                var died = Theme.Text("Died: " + string.Join(", ", names) + ".", "vg-body", "vg-sidecard__line");
                died.AddToClassList("vg-sidecard__state--dead");
                block.Add(died);
            }
            return block;
        }

        static VisualElement Line(PriceReading r)
        {
            var line = Widgets.Row("vg-sidecard__reading");
            line.Add(Theme.Text(r.Label, "vg-body", "vg-sidecard__reading-label"));
            line.Add(Widgets.Spacer());
            line.Add(Theme.Text(r.Value + " " + SquareLook.Unit(r.Unit, r.Value), "vg-heavy", "vg-sidecard__reading-value"));
            return line;
        }
    }
}
