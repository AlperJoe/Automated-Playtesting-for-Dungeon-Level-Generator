// Part 5 in Unity, the square page: after ONE LEVEL, the designer picks the
// player the level is made for (the decisions of 29 and 30 December).
//
// The page is the square of the game's two scales (SquarePad), as large as
// the window allows. Its axes are
// the two scale bars of the Vanguard tab (ScaleGradient), with the reference
// players on them as round portraits: the fight scale along the bottom
// (Otto, Brad, Bruno), the treasure scale up the side (Rosa, Chad, Greta).
// The ones the point leans to are bright, the others dark. Behind the square,
// the player's portrait and rays in the colour of the point.
//
// The left panel's VANGUARD tab is the card of the player at the point, with
// what the tool knows about it:
//   - its portrait, its name and what it does in plain words;
//   - WHAT IT WANTS: the points it gets for each thing in a game, as the
//     regular player's, plus the part each scale adds, so the designer sees
//     what is mixed and how much (after the scale's bend: fight 80 adds 22%
//     of Bruno's wish). The weights every player shares are one line under it;
//   - WHAT IT MUST PAY: the deciding price of each side (SquareGoal), with
//     what it was on the development levels (PriceRange). The designer drags
//     the range's ends; each end stops where too few levels would be left;
//   - the opposite player, which can be made a guard;
//   - how many of the development levels keep the ranges, and GENERATE.
//
// Moving the point picks it at once (SquareGoal.Pick, with the point's
// default ranges), so everything on the page reads the game. Letting go
// records one undo step.

using System;
using System.Collections.Generic;
using System.Globalization;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public static class SquarePage
    {
        public static void Build(PlaytesterWindow window, VisualElement right)
        {
            ToolState state = window.State;
            GameDefinition game = state.Game;
            var page = new VisualElement();
            page.AddToClassList("vg-page");
            page.AddToClassList("vg-page--square");

            var head = Widgets.Row("vg-square__head");
            head.Add(Pages.Heading("PICK YOUR PLAYER", "vg-heading"));
            head.Add(Widgets.Spacer());
            head.Add(Pages.IconButton(new Glyph(Glyph.Kind.Back, 22f), "BACK", window.BackToGenerate,
                                      "Back to the expeditions (Esc).", "vg-icon-button--square"));
            page.Add(head);

            PlayerSquare q = game.Square;
            if (q == null || q.Table == null || q.Scales.Count != 2 || SquareGoal.CheckOf(game) == null)
            {
                page.Add(Theme.Text("This game has no point table, so no player can be picked here. " +
                                    "Make it with Playtester.Tests --table.", "vg-body", "vg-problem"));
                right.Add(page);
                return;
            }
            List<double> picked = SquareGoal.Picked(game);
            if (picked == null)
            {
                SquareGoal.Pick(game, new[] { 80.0, 80.0 });
                picked = SquareGoal.Picked(game);
            }
            // The card goes into the VANGUARD tab; with GAME RULES open it is
            // built but not shown.
            var view = new View(window, picked[0], picked[1], window.CardHost ?? new VisualElement());
            page.Add(view.Root);
            window.PageBinder.Add(view.Refresh);
            right.Add(page);
            if (window.PageEnters) Widgets.EnterSoftly(page);
        }

        class View
        {
            const float Medal = 44f, BarWidth = 10f, Side = 112f, Right = 52f, Below = 140f, Above = 30f, Gap = 14f;

            readonly PlaytesterWindow window;
            readonly GameDefinition game;
            readonly Spectrum fightScale, treasureScale;
            readonly VisualElement stage, board, info;
            readonly BlendFace backdrop;
            readonly Rays rays;
            readonly SquarePad pad;
            readonly ScaleGradient fightBar, treasureBar;
            readonly Label fightAxis, treasureAxis;
            readonly List<MedalView> medals = new List<MedalView>();
            readonly List<Action> updates = new List<Action>();
            double fight, treasure;
            float padSize, boardX, boardY;

            public readonly VisualElement Root;

            class MedalView
            {
                public VisualElement Root, Face, Shade;
                public int Scale;            // 0 fight, 1 treasure
                public double At;            // its place on the scale
            }

            public View(PlaytesterWindow window, double fight, double treasure, VisualElement cardHost)
            {
                this.window = window;
                game = window.State.Game;
                fightScale = SquareLook.Scale(game, 0);
                treasureScale = SquareLook.Scale(game, 1);
                this.fight = fight;
                this.treasure = treasure;

                Root = Widgets.Row("vg-square__body");
                stage = new VisualElement();
                stage.AddToClassList("vg-square__stage");
                backdrop = new BlendFace("vg-square__backdrop");
                stage.Add(backdrop);
                rays = new Rays();
                stage.Add(rays);
                var veil = new VisualElement { pickingMode = PickingMode.Ignore };
                veil.AddToClassList("vg-square__veil");
                stage.Add(veil);

                board = new VisualElement();
                board.AddToClassList("vg-square__board");
                fightBar = new ScaleGradient(fightScale, false, 20);
                fightBar.AddToClassList("vg-square__bar");
                treasureBar = new ScaleGradient(treasureScale, true, 20) { Flip = true };
                treasureBar.AddToClassList("vg-square__bar");
                board.Add(fightBar);
                board.Add(treasureBar);
                fightAxis = Theme.Text(fightScale.Name.ToUpperInvariant() + " →", null, "vg-square__axis");
                treasureAxis = Theme.Text("↑ " + treasureScale.Name.ToUpperInvariant(), null, "vg-square__axis");
                board.Add(fightAxis);
                board.Add(treasureAxis);
                pad = new SquarePad(game, fight, treasure);
                board.Add(pad);
                AddMedals(fightScale, 0);
                AddMedals(treasureScale, 1);
                stage.Add(board);
                Root.Add(stage);

                // The player's card, in the left panel.
                var scroll = new ScrollView(ScrollViewMode.Vertical);
                scroll.AddToClassList("vg-player");
                scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                info = scroll.contentContainer;
                cardHost.Add(scroll);

                pad.Moved += (f, t) => MoveTo(f, t);
                pad.Committed += Commit;
                stage.RegisterCallback<GeometryChangedEvent>(e => Layout());
                Show();
            }

            void AddMedals(Spectrum scale, int k)
            {
                foreach (SpectrumPoint p in scale.Points)
                {
                    var m = new MedalView { Scale = k, At = p.At };
                    m.Root = new VisualElement { tooltip = "Move to " + SquareLook.Nickname(game, p) + " on the " + scale.Name.ToLowerInvariant() + " scale." };
                    m.Root.AddToClassList("vg-medal");
                    m.Face = new VisualElement { pickingMode = PickingMode.Ignore };
                    m.Face.AddToClassList("vg-medal__face");
                    Texture2D art = Theme.Art(ScoutPanel.PortraitOf(p.Persona));
                    if (art != null) m.Face.style.backgroundImage = new StyleBackground(art);
                    m.Shade = new VisualElement { pickingMode = PickingMode.Ignore };
                    m.Shade.AddToClassList("vg-medal__shade");
                    m.Face.Add(m.Shade);
                    m.Root.Add(m.Face);
                    m.Root.Add(Theme.Text(SquareLook.Nickname(game, p), "vg-heavy", "vg-medal__name"));
                    var role = Theme.Text(SquareLook.Role(game, p), "vg-stencil-bold", "vg-medal__role");
                    role.style.color = SquareLook.TextColour(ScaleGradient.At(scale, p.At));
                    m.Root.Add(role);
                    MedalView mv = m;
                    m.Root.RegisterCallback<ClickEvent>(e =>
                    {
                        if (mv.Scale == 0) MoveTo(Math.Round(mv.At), treasure);
                        else MoveTo(fight, Math.Round(mv.At));
                        pad.Set(fight, treasure);
                        Commit();
                    });
                    Widgets.Pressable(m.Root);
                    medals.Add(m);
                    board.Add(m.Root);
                }
            }

            // The square as large as the stage allows, with room for the
            // portraits on the left and below, and for half a portrait on the
            // right (the last one on the fight scale stands at the edge).
            void Layout()
            {
                float w = stage.layout.width, h = stage.layout.height;
                if (float.IsNaN(w) || w <= 0f || h <= 0f) return;
                float size = Mathf.Min(w - Side - Right - 24f, h - Below - Above - 24f);
                size = Mathf.Max(SquareLook.Cells * 10f, Mathf.Floor(size / SquareLook.Cells) * SquareLook.Cells);
                padSize = size;
                float bw = Side + size + Right, bh = Above + size + Below;
                board.style.width = bw;
                board.style.height = bh;
                boardX = Mathf.Max(0f, (w - bw) / 2f);
                boardY = Mathf.Max(0f, (h - bh) / 2f);
                board.style.left = boardX;
                board.style.top = boardY;

                Place(pad, Side, Above, size, size);
                Place(treasureBar, Side - Gap - BarWidth, Above, BarWidth, size);
                Place(fightBar, Side, Above + size + Gap, size, BarWidth);
                fightAxis.style.left = Side;
                fightAxis.style.width = size;
                fightAxis.style.top = Above + size + Below - 16f;
                treasureAxis.style.left = Side - Gap - BarWidth;
                treasureAxis.style.top = 4f;
                float cell = size / SquareLook.Cells;
                foreach (MedalView m in medals)
                {
                    float along = (float)(Math.Round(m.At) / SquareLook.Step) * cell + cell / 2f;
                    if (m.Scale == 0)
                    {
                        m.Root.style.left = Side + along - 48f;
                        m.Root.style.top = Above + size + Gap + BarWidth + 10f;
                    }
                    else
                    {
                        m.Root.style.left = 0f;
                        m.Root.style.top = Above + size - along - Medal / 2f;
                    }
                }
                PlaceRays();
            }

            static void Place(VisualElement e, float x, float y, float w, float h)
            {
                e.style.left = x;
                e.style.top = y;
                e.style.width = w;
                e.style.height = h;
            }

            void PlaceRays()
            {
                float cell = padSize / SquareLook.Cells;
                var at = new Vector2(boardX + Side + (float)(fight / SquareLook.Step) * cell + cell / 2f,
                                     boardY + Above + (float)((100 - treasure) / SquareLook.Step) * cell + cell / 2f);
                if (padSize <= 0f) at = new Vector2(float.NaN, float.NaN);   // before the first layout: the middle
                rays.Set(SquareLook.CellColour(game, fight, treasure), at);
            }

            // The point moves: it is picked at once, so every part reads the
            // game, and the page follows.
            void MoveTo(double f, double t)
            {
                fight = f;
                treasure = t;
                SquareGoal.Pick(game, new[] { f, t });
                Show();
            }

            // Letting go: one undo step, and the rest of the screen follows.
            void Commit()
            {
                window.ValueChanged("Pick " + SquareLook.NameOf(game, new[] { fight, treasure }), false);
            }

            // Everything that depends on the point.
            void Show()
            {
                var at = new[] { fight, treasure };
                backdrop.Show(game, at);
                PlaceRays();
                fightBar.SetLit((float)Math.Min(PlayerSquare.Middle, fight), (float)Math.Max(PlayerSquare.Middle, fight));
                treasureBar.SetLit((float)Math.Min(PlayerSquare.Middle, treasure), (float)Math.Max(PlayerSquare.Middle, treasure));
                foreach (MedalView m in medals)
                {
                    double handle = m.Scale == 0 ? fight : treasure;
                    bool lit = Math.Abs(m.At - PlayerSquare.Middle) < 1 ? handle == PlayerSquare.Middle
                             : (m.At < PlayerSquare.Middle) == (handle < PlayerSquare.Middle) && handle != PlayerSquare.Middle;
                    float strength = Math.Abs(m.At - PlayerSquare.Middle) < 1 ? (lit ? 1f : 0f) : (lit ? SquareLook.Lean(handle) : 0f);
                    m.Shade.style.opacity = 0.72f * (1f - strength);
                    Color edge = lit ? ScaleGradient.At(m.Scale == 0 ? fightScale : treasureScale, m.At) : Theme.Line;
                    m.Face.style.borderTopColor = edge;
                    m.Face.style.borderBottomColor = edge;
                    m.Face.style.borderLeftColor = edge;
                    m.Face.style.borderRightColor = edge;
                }
                BuildInfo();
            }

            // The binder's call after a change elsewhere (a range let go, undo
            // is handled by a rebuild): the numbers follow.
            public void Refresh()
            {
                foreach (Action a in updates) a();
            }

            // ── The player's card (left panel) ───────────────────────────────

            void BuildInfo()
            {
                info.Clear();
                updates.Clear();
                var at = new List<double> { fight, treasure };
                info.Add(Header(at));
                info.Add(Wants());
                info.Add(Pays(at));
                info.Add(Guard(at));
                info.Add(Passing());
                var go = new VisualElement { tooltip = "Makes a level that this player keeps (G on the next page makes another)." };
                go.AddToClassList("vg-square__go");
                go.Add(Theme.Text("GENERATE", "vg-stencil", "vg-square__go-text"));
                go.RegisterCallback<ClickEvent>(e => window.GenerateForPlayer());
                Widgets.Pressable(go);
                info.Add(go);
                Theme.ApplyFonts(window.rootVisualElement, info);
            }

            VisualElement Header(List<double> at)
            {
                var row = Widgets.Row("vg-square__who");
                var face = new BlendFace("vg-square__portrait");
                face.Show(game, at);
                Color edge = SquareLook.CellColour(game, fight, treasure);
                face.style.borderTopColor = edge;
                face.style.borderBottomColor = edge;
                face.style.borderLeftColor = edge;
                face.style.borderRightColor = edge;
                row.Add(face);
                var words = new VisualElement();
                words.AddToClassList("vg-square__who-words");
                words.Add(Theme.Text(SquareLook.NameOf(game, at), "vg-stencil", "vg-square__name"));
                words.Add(Theme.Text(fightScale.Name.ToUpperInvariant() + " " + SquareLook.Whole(fight) + " · " +
                                     treasureScale.Name.ToUpperInvariant() + " " + SquareLook.Whole(treasure), null, "vg-square__point"));
                words.Add(Theme.Text(Says(), "vg-body", "vg-square__says"));
                row.Add(words);
                return row;
            }

            // What the player does, in plain words, from where it leans.
            string Says()
            {
                var parts = new List<string>();
                if (fight > PlayerSquare.Middle) parts.Add("Seeks fights");
                if (fight < PlayerSquare.Middle) parts.Add("Keeps away from monsters");
                if (treasure > PlayerSquare.Middle) parts.Add(parts.Count == 0 ? "Detours for treasure" : "detours for treasure");
                if (treasure < PlayerSquare.Middle) parts.Add(parts.Count == 0 ? "Hurries to the exit" : "hurries to the exit");
                return parts.Count == 0 ? "Wants only the exit, like a regular player. There is nothing to test." : string.Join(", ", parts) + ".";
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

            // The points the player gets for each thing in a game: the regular
            // player's, the part each scale adds, and the sum.
            VisualElement Wants()
            {
                var block = Section("WHAT IT WANTS", "points for each thing in a game");
                Persona fAt = fightScale.AtHandle(game, fight), fMid = fightScale.AtHandle(game, PlayerSquare.Middle);
                Persona tAt = treasureScale.AtHandle(game, treasure), tMid = treasureScale.AtHandle(game, PlayerSquare.Middle);
                if (fAt == null || fMid == null || tAt == null || tMid == null) return block;

                SpectrumPoint middle = SquareLook.MiddleOf(fightScale);
                Color fColour = SquareLook.TextColour(SquareLook.SideColour(fightScale, fight));
                Color tColour = SquareLook.TextColour(SquareLook.SideColour(treasureScale, treasure));
                block.Add(TableRow("", middle != null ? SquareLook.Nickname(game, middle) : "REGULAR",
                                   PartHead(fightScale, fight), PartHead(treasureScale, treasure), "= PLAYER",
                                   Theme.Faint, fColour, tColour, true));

                var rows = new List<(string Label, Func<Persona, double> Weight)>
                {
                    ("A step", p => p.Step),
                };
                var objects = new List<string>();
                foreach (Spectrum s in new[] { fightScale, treasureScale })
                    foreach (SpectrumPoint sp in s.Points)
                    {
                        Persona ref_ = game.FindPersona(sp.Persona);
                        if (ref_ == null) continue;
                        foreach (ObjectWeight w in ref_.Takes)
                            if (!objects.Contains(w.Object)) objects.Add(w.Object);
                    }
                foreach (string id in objects)
                {
                    ObjectDef o = game.FindObject(id);
                    string what = o != null && o.Category == Category.Threat ? "A " + id + " killed" : "A " + id + " taken";
                    string objectId = id;
                    rows.Add((what, p => p.WeightOf(objectId)));
                }
                rows.Add(("Each HP left at the exit", p => p.HpLeft));
                rows.Add(("A step beside a monster", p => p.NearThreat));
                foreach (var r in rows)
                {
                    double baseValue = r.Weight(fMid), fp = r.Weight(fAt) - baseValue, tp = r.Weight(tAt) - r.Weight(tMid);
                    block.Add(TableRow(r.Label, SquareLook.Number(baseValue, false), SquareLook.Number(fp, true),
                                       SquareLook.Number(tp, true), SquareLook.Number(baseValue + fp + tp, false),
                                       Theme.Faint, Math.Abs(fp) >= 0.0005 ? fColour : Theme.Line,
                                       Math.Abs(tp) >= 0.0005 ? tColour : Theme.Line, false));
                }
                string risk = fMid.Risk >= 1 ? "expects the worst damage" : "expects " + Mathf.RoundToInt((float)fMid.Risk * 100) + "% of the worst damage";
                block.Add(Theme.Text("Same for every player: dying " + SquareLook.Number(fMid.Death, false) + ", the exit +" +
                                     SquareLook.Number(fMid.Win, false) + ", " + risk + ", plans " + fMid.Depth + " targets ahead.",
                                     "vg-body", "vg-square__note"));
                return block;
            }

            // "+22% BRUNO": how much of the end player's wish the scale adds.
            string PartHead(Spectrum s, double handle)
            {
                SpectrumPoint end = SquareLook.EndOf(s, handle);
                if (end == null) return s.Name.ToUpperInvariant() + " 50";
                return "+" + Mathf.RoundToInt(SquareLook.Share(s, handle) * 100f) + "% " + SquareLook.Nickname(game, end);
            }

            static VisualElement TableRow(string label, string a, string b, string c, string sum, Color ca, Color cb, Color cc,
                                          bool head)
            {
                var row = Widgets.Row(head ? "vg-wants__head" : "vg-wants__row");
                row.Add(Theme.Text(label, "vg-body", "vg-wants__label"));
                string face = head ? null : "vg-body";
                var cells = new[] { (a, ca), (b, cb), (c, cc) };
                foreach (var (text, colour) in cells)
                {
                    var cell = Theme.Text(text, face, "vg-wants__cell");
                    cell.style.color = colour;
                    row.Add(cell);
                }
                row.Add(Theme.Text(sum, head ? null : "vg-heavy", "vg-wants__cell", "vg-wants__sum"));
                return row;
            }

            // The deciding price of each side, with what it was on the
            // development levels and the range to drag.
            VisualElement Pays(List<double> at)
            {
                var block = Section("WHAT IT MUST PAY", "on the " + game.Square.Table.Levels + " development levels");
                List<DecidingPrice> deciding = SquareGoal.Deciding(game.Square, at);
                if (deciding.Count == 0)
                {
                    block.Add(Theme.Text("This player wants nothing extra, so no price can be measured here. GENERATE makes a level " +
                                         "with the other rules only.", "vg-body", "vg-square__note"));
                    return block;
                }
                foreach (DecidingPrice d in deciding) block.Add(PriceBlock(d, at));
                block.Add(Theme.Text("Coloured: the range asked for. Drag the brass handles; the thin brass lines show how far " +
                                     "each end can go and still find levels.", "vg-body", "vg-square__note"));
                return block;
            }

            VisualElement PriceBlock(DecidingPrice d, List<double> at)
            {
                PlayerSquare q = game.Square;
                var block = new VisualElement();
                block.AddToClassList("vg-price");
                if (!d.Offered) block.AddToClassList("vg-price--off");
                Param low = d.Range.Find(p => p.Id == "min"), high = d.Range.Find(p => p.Id == "max");

                var top = Widgets.Row("vg-price__top");
                top.Add(Theme.Text(d.Label, "vg-body", "vg-price__label"));
                top.Add(Theme.Text("· " + Against(d, at), "vg-body", "vg-price__vs"));
                top.Add(Widgets.Spacer());
                var range = Theme.Text("", "vg-stencil-bold", "vg-price__range");
                void ShowRange()
                {
                    if (!d.Offered || low == null || high == null)
                    {
                        range.text = d.ShowsUp == 0 ? "never paid here" : d.DefaultMin + "–" + d.DefaultMax + " " + SquareLook.Unit(d.Unit, d.DefaultMax);
                        return;
                    }
                    range.text = (low.Value == high.Value ? low.Value.ToString(CultureInfo.InvariantCulture) : low.Value + "–" + high.Value) +
                                 " " + SquareLook.Unit(d.Unit, high.Value);
                }
                ShowRange();
                updates.Add(ShowRange);
                top.Add(range);
                block.Add(top);

                PointRow row = q.Table.At(at);
                int[] all = d.Fact != null ? q.Table.Facts[d.Id] : row.Prices[d.Id];
                var counted = new List<int>();
                for (int i = 0; i < all.Length; ++i)
                    if (row.Reached[i]) counted.Add(all[i]);
                bool price = d.Measure != null && Measures.IsCompared(game, d.Measure.Measure);
                Color colour = d.Measure != null ? SquareLook.SideColour(d.Measure.Scale == fightScale.Id ? fightScale : treasureScale,
                                                                          d.Measure.Scale == fightScale.Id ? fight : treasure)
                                                 : SquareLook.SideColour(treasureScale, treasure);
                OfferedRange offered = d.Offered ? SquareGoal.Offers(game, d.Id) : null;
                var bars = new PriceRange(counted, price, colour, d.Offered ? low : null, d.Offered ? high : null, offered);
                string name = SquareLook.NameOf(game, at);
                bars.Changed += final =>
                {
                    if (final) window.ValueChanged("Change what " + name + " must pay", false);
                    else Refresh();
                };
                updates.Add(bars.MarkDirtyRepaint);
                block.Add(bars);

                var ends = Widgets.Row("vg-price__ends");
                ends.Add(Theme.Text(bars.Lowest.ToString(CultureInfo.InvariantCulture), "vg-body", "vg-price__end"));
                ends.Add(Widgets.Spacer());
                if (!d.Offered)
                    ends.Add(Theme.Text(d.ShowsUp == 0 ? "never paid at this point" : "too few levels, not asked for here", "vg-body", "vg-price__end"));
                ends.Add(Widgets.Spacer());
                ends.Add(Theme.Text(bars.Highest.ToString(CultureInfo.InvariantCulture), "vg-body", "vg-price__end"));
                block.Add(ends);
                return block;
            }

            // What the price is measured against: the same point with that
            // wish at 50, the player's own game, or the map.
            string Against(DecidingPrice d, List<double> at)
            {
                if (d.Fact != null) return "read from the map";
                if (!Measures.IsCompared(game, d.Measure.Measure)) return "its own game";
                List<double> other = game.Square.Counterpart(at, d.Measure.Scale);
                return "vs " + SquareLook.NameOf(game, other) + " at " + SquareLook.At(other);
            }

            // The opposite player, and the switch that makes it a guard. With
            // the guard on, what it must pay is listed under it.
            VisualElement Guard(List<double> at)
            {
                var block = new VisualElement();
                block.AddToClassList("vg-square__guard");
                Check check = SquareGoal.CheckOf(game);
                Param guard = check.Settings.Find(p => p.Id == SquareGoal.Guard);
                List<double> opposite = PlayerSquare.Opposite(at);
                var row = Widgets.Row("vg-square__guard-row");
                var face = new BlendFace("vg-blend--round");
                face.AddToClassList("vg-square__guard-face");
                face.Show(game, opposite);
                row.Add(face);
                var words = new VisualElement();
                words.AddToClassList("vg-square__guard-words");
                words.Add(Theme.Text(SquareLook.NameOf(game, opposite), "vg-heavy", "vg-square__guard-name"));
                words.Add(Theme.Text("The opposite player. As a guard, it must keep the level too.", "vg-body", "vg-square__note"));
                row.Add(words);
                row.Add(Widgets.Spacer());
                if (guard != null)
                {
                    var localBinder = new Binder();
                    row.Add(Widgets.Switch(() => guard.Value != 0, on =>
                    {
                        guard.Value = on ? 1 : 0;
                        window.ValueChanged(on ? "Make the opposite a guard" : "No guard", false);
                        // Built again on the next update, never inside the
                        // click of the switch that is being replaced.
                        info.schedule.Execute(BuildInfo);
                    }, localBinder, "Makes the opposite player a guard: it must reach the exit and pay its own prices too."));
                    updates.Add(localBinder.Run);
                }
                block.Add(row);
                if (guard != null && guard.Value != 0)
                    foreach (DecidingPrice d in SquareGoal.Used(game.Square, opposite))
                        block.Add(Theme.Text("Must also pay: " + d.Label.ToLowerInvariant() + " " + d.DefaultMin + "–" + d.DefaultMax + " " +
                                             SquareLook.Unit(d.Unit, d.DefaultMax), "vg-body", "vg-square__note"));
                return block;
            }

            // How many of the development levels keep the ranges, as they
            // are set now, with the guard when it is on.
            VisualElement Passing()
            {
                var row = Widgets.Row("vg-square__passing");
                var number = Theme.Text("", "vg-stencil", "vg-square__passing-number");
                var track = new VisualElement();
                track.AddToClassList("vg-square__passing-track");
                var fill = new VisualElement();
                fill.AddToClassList("vg-square__passing-fill");
                track.Add(fill);
                var words = new VisualElement();
                words.AddToClassList("vg-square__passing-words");
                words.Add(track);
                var line = Theme.Text("", "vg-body", "vg-square__note");
                words.Add(line);
                row.Add(number);
                row.Add(words);
                int levels = game.Square.Table.Levels;
                void Update()
                {
                    int n = SquareGoal.Passing(game);
                    number.text = n < 0 ? "–" : n.ToString(CultureInfo.InvariantCulture);
                    fill.style.width = new Length(levels > 0 ? Mathf.Clamp01(Math.Max(0, n) / (float)levels) * 100f : 0f, LengthUnit.Percent);
                    line.text = n >= 0 && n < SquareGoal.LevelsNeeded
                        ? "of " + levels + " levels keep these ranges: too few, a search may find none. Widen a range."
                        : "of " + levels + " levels keep these ranges";
                    fill.EnableInClassList("vg-square__passing-fill--few", n >= 0 && n < SquareGoal.LevelsNeeded);
                }
                Update();
                updates.Add(Update);
                return row;
            }
        }
    }
}
