// Part 5 in Unity, small building blocks: colours, icons, dots, chips,
// option pills, the ON | OFF switch and the setting line with its slider.
// They grew from the widgets in src/ui/main.cpp and src/ui/ui_style.cpp. At the
// end are the two small motions every screen uses: a press (Pressable) and a
// soft entrance (EnterSoftly).
//
// Static looks (sizes, spacing, fixed colours) live in Vanguard.uss. Only
// colours that change with the state (a passed or failed check) are set here
// in code.
//
// A control does not hold a copy of its value. It reads the value from the
// definition whenever the window asks it to (see Binder), so after a change
// the window can update every control in place instead of building the panel
// again. That keeps the keyboard focus where the designer left it.

using System;
using System.Collections.Generic;
using Playtester.Core;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    // The colours the widgets use, by what they mean. They are the Vanguard
    // colours of Theme and Vanguard.uss.
    public static class Palette
    {
        public static readonly Color Bg = Theme.Ink;
        public static readonly Color Panel = Theme.Soot;
        public static readonly Color Canvas = Theme.Ink;
        public static readonly Color Frame = Theme.Raised;
        public static readonly Color Text = Theme.Bone;
        public static readonly Color Muted = Theme.Muted;
        public static readonly Color Faint = Theme.Faint;
        public static readonly Color Good = Theme.Alive;
        public static readonly Color Warn = Theme.Brass;
        public static readonly Color Bad = Theme.Blood;
        public static readonly Color Changed = Theme.Brass;   // a value the designer changed

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }

    // The list of "update yourself" actions of the controls on screen. After a
    // value change the window runs them all; when it builds a part again it
    // starts a fresh list for that part.
    public class Binder
    {
        readonly List<Action> actions = new List<Action>();

        public void Add(Action update) => actions.Add(update);
        public void Clear() => actions.Clear();

        public void Run()
        {
            foreach (Action a in actions) a();
        }
    }

    // An object's icon, the same as on the map, so the panel and the map read
    // as one language: the game's picture when its Look names one, else the
    // shape drawn in the printed style.
    public class IconElement : VisualElement
    {
        readonly Look look;
        readonly float alpha;

        public IconElement(string gameId, Look look, float size, float alpha = 1f)
        {
            this.look = look;
            this.alpha = alpha;
            style.width = size;
            style.height = size;
            style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
            Texture2D picture = Playtester.Runtime.GameIcons.Texture(gameId, look);
            if (picture != null)
            {
                style.backgroundImage = new StyleBackground(picture);
                style.opacity = alpha;
                return;
            }
            generateVisualContent += ctx =>
            {
                Rect r = contentRect;
                MapView.DrawPrintedIcon(ctx.painter2D, this.look, r.center, Mathf.Min(r.width, r.height) * 0.34f, this.alpha);
            };
        }
    }

    // A tiny picture of the level on the map, for an object that has no tiles
    // of its own (the map itself). Each tile is one small square in its
    // object's colour, inside the same ink frame and red shadow as the map.
    // With no level yet it shows an empty grid. It draws the level it finds
    // when it repaints, so MarkDirtyRepaint() is enough after a new level.
    public class MiniMapIcon : VisualElement
    {
        readonly ToolState state;

        public MiniMapIcon(ToolState state, float size)
        {
            this.state = state;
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
            GameDefinition game = state.Game;
            Level level = state.HasLevel ? state.Report.Level : null;
            int cols = level != null ? level.Width : 6, rows = level != null ? level.Height : 6;
            const float frame = 1.5f, shadow = 2.5f;
            float cell = Mathf.Max(1f, Mathf.Floor(Mathf.Min((r.width - 2 * frame - shadow) / cols,
                                                              (r.height - 2 * frame - shadow) / rows)));
            float w = cell * cols, h = cell * rows;
            var a = new Vector2(Mathf.Floor(r.x + (r.width - w - shadow) * 0.5f), Mathf.Floor(r.y + (r.height - h - shadow) * 0.5f));
            Fill(p, a + new Vector2(shadow - frame, shadow - frame), a + new Vector2(w + shadow + frame, h + shadow + frame), Theme.Blood);
            Fill(p, a - new Vector2(frame, frame), a + new Vector2(w + frame, h + frame), Theme.InkDeep);
            for (int y = 0; y < rows; ++y)
                for (int x = 0; x < cols; ++x)
                {
                    Color c = new Color32(0x36, 0x3E, 0x54, 255);   // an empty grid: floor-coloured tiles
                    if (level != null)
                    {
                        int i = level.Cell(x, y);
                        int t = level.Thing[i], g = level.Ground[i];
                        if (t >= 0) c = MapView.ColorOf(game.Objects[t].Look.Color);
                        else if (g >= 0) c = MapView.ColorOf(game.Objects[g].Look.Color);
                        else continue;
                    }
                    else if ((x + y) % 2 == 0) continue;
                    var tile = a + new Vector2(x * cell, y * cell);
                    Fill(p, tile, tile + new Vector2(cell, cell), c);
                }
        }

        static void Fill(Painter2D p, Vector2 a, Vector2 b, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(new Vector2(b.x, a.y));
            p.LineTo(b);
            p.LineTo(new Vector2(a.x, b.y));
            p.ClosePath();
            p.Fill();
        }
    }

    // A small drawn icon in the bone colour: an arrow back, a cross that
    // closes, or a play triangle.
    public class Glyph : VisualElement
    {
        public enum Kind { Back, Close, Play }

        readonly Kind kind;

        public Glyph(Kind kind, float size = 22f)
        {
            this.kind = kind;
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
            float s = Mathf.Min(r.width, r.height), x = r.x, y = r.y;
            p.strokeColor = Theme.Bone;
            p.fillColor = Theme.Bone;
            p.lineWidth = Mathf.Max(2f, s * 0.13f);
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            switch (kind)
            {
                case Kind.Back:
                    p.MoveTo(new Vector2(x + s * 0.85f, y + s * 0.5f));
                    p.LineTo(new Vector2(x + s * 0.2f, y + s * 0.5f));
                    p.MoveTo(new Vector2(x + s * 0.45f, y + s * 0.22f));
                    p.LineTo(new Vector2(x + s * 0.17f, y + s * 0.5f));
                    p.LineTo(new Vector2(x + s * 0.45f, y + s * 0.78f));
                    p.Stroke();
                    break;
                case Kind.Close:
                    p.MoveTo(new Vector2(x + s * 0.22f, y + s * 0.22f));
                    p.LineTo(new Vector2(x + s * 0.78f, y + s * 0.78f));
                    p.MoveTo(new Vector2(x + s * 0.78f, y + s * 0.22f));
                    p.LineTo(new Vector2(x + s * 0.22f, y + s * 0.78f));
                    p.Stroke();
                    break;
                case Kind.Play:
                    p.MoveTo(new Vector2(x + s * 0.28f, y + s * 0.18f));
                    p.LineTo(new Vector2(x + s * 0.82f, y + s * 0.5f));
                    p.LineTo(new Vector2(x + s * 0.28f, y + s * 0.82f));
                    p.ClosePath();
                    p.Fill();
                    break;
            }
        }
    }

    // A small padlock: the mark of a game rule, a value the programmer fixed.
    public class LockIcon : VisualElement
    {
        public LockIcon(float size = 10f)
        {
            AddToClassList("vg-lock");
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
            Color c = Palette.Faint;
            float w = r.width, h = r.height;
            float bodyTop = r.y + h * 0.45f;

            // The body.
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(r.x + w * 0.12f, bodyTop));
            p.LineTo(new Vector2(r.x + w * 0.88f, bodyTop));
            p.LineTo(new Vector2(r.x + w * 0.88f, r.y + h));
            p.LineTo(new Vector2(r.x + w * 0.12f, r.y + h));
            p.ClosePath();
            p.Fill();

            // The shackle: half a circle on top of the body.
            p.strokeColor = c;
            p.lineWidth = Mathf.Max(1.2f, w * 0.13f);
            float radius = w * 0.26f, cx = r.x + w * 0.5f, cy = bodyTop;
            p.BeginPath();
            const int steps = 10;
            for (int i = 0; i <= steps; ++i)
            {
                float a = Mathf.PI * i / steps;   // from the right side over the top to the left side
                var point = new Vector2(cx + Mathf.Cos(a) * radius, cy - Mathf.Sin(a) * radius * 1.25f);
                if (i == 0) p.MoveTo(point);
                else p.LineTo(point);
            }
            p.Stroke();
        }
    }

    public static class Widgets
    {
        public const string RuleNote = "Fixed by the game's programmer.";

        public static VisualElement Row(string className = null)
        {
            var row = new VisualElement();
            row.AddToClassList("vg-row");
            if (className != null) row.AddToClassList(className);
            return row;
        }

        public static VisualElement Spacer()
        {
            var s = new VisualElement();
            s.style.flexGrow = 1;
            return s;
        }

        public static Label Text(string text, string className = null)
        {
            var label = new Label(text);
            if (className != null) label.AddToClassList(className);
            return label;
        }

        // A small round dot: filled for a result, a ring for "not running".
        public static VisualElement Dot(Color color, bool filled, float size = 8f)
        {
            var dot = new VisualElement();
            dot.AddToClassList("vg-dot");
            dot.style.width = size;
            dot.style.height = size;
            dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius = size * 0.5f;
            dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = size * 0.5f;
            if (filled)
            {
                dot.style.backgroundColor = color;
            }
            else
            {
                dot.style.borderTopWidth = dot.style.borderBottomWidth = 1.5f;
                dot.style.borderLeftWidth = dot.style.borderRightWidth = 1.5f;
                dot.style.borderTopColor = dot.style.borderBottomColor = color;
                dot.style.borderLeftColor = dot.style.borderRightColor = color;
            }
            return dot;
        }

        // The mark of a value the designer changed from the game's default.
        // It keeps its place when hidden, so lines do not jump.
        public static VisualElement ChangedMarker(Func<bool> isChanged, Binder binder)
        {
            var marker = Dot(Palette.Changed, true, 6f);
            marker.AddToClassList("vg-changed");
            marker.tooltip = "Changed from the game's default.";
            void Update() => marker.style.visibility = isChanged() ? Visibility.Visible : Visibility.Hidden;
            Update();
            binder.Add(Update);
            return marker;
        }

        // A small rounded label with a coloured dot, used for check results.
        public static VisualElement Chip(string text, Color color, bool filledDot, string tooltip = "")
        {
            var chip = new VisualElement { tooltip = tooltip };
            chip.AddToClassList("vg-chip");
            chip.style.backgroundColor = Palette.WithAlpha(color, 0.14f);
            chip.Add(Dot(color, filledDot));
            var label = new Label(text);
            label.AddToClassList("vg-chip__text");
            label.style.color = color;
            chip.Add(label);
            return chip;
        }

        public static Button MakeButton(string text, Action onClick, string className = null, string tooltip = "")
        {
            var button = new Button(onClick) { text = text, tooltip = tooltip };
            button.AddToClassList("vg-button");
            if (className != null) button.AddToClassList(className);
            return button;
        }

        // Two or three options side by side. `onPick` gets the chosen index.
        public static VisualElement Pills(IList<string> labels, int selected, Action<int> onPick)
        {
            var row = Row("vg-pills");
            for (int i = 0; i < labels.Count; ++i)
            {
                int index = i;
                var pill = new Button(() => { if (index != selected) onPick(index); }) { text = labels[i].ToUpperInvariant() };
                pill.AddToClassList("vg-pill");
                pill.AddToClassList("vg-stencil-bold");
                if (i == selected) pill.AddToClassList("vg-pill--on");
                row.Add(pill);
            }
            return row;
        }

        // An ON | OFF switch. It reads the value with `get`, and `set` runs
        // only when the designer picks the other side.
        public static VisualElement Switch(Func<bool> get, Action<bool> set, Binder binder, string tooltip = "")
        {
            var row = Row("vg-pills");
            row.AddToClassList("vg-switch");
            row.tooltip = tooltip;
            var on = new Button(() => { if (!get()) set(true); }) { text = "ON" };
            var off = new Button(() => { if (get()) set(false); }) { text = "OFF" };
            foreach (Button side in new[] { on, off })
            {
                side.AddToClassList("vg-pill");
                side.AddToClassList("vg-stencil-bold");
                row.Add(side);
            }
            void Update()
            {
                on.EnableInClassList("vg-pill--on", get());
                off.EnableInClassList("vg-pill--on", !get());
            }
            Update();
            binder.Add(Update);
            return row;
        }

        // A value in large stencil numbers, which can also be typed. It is
        // kept inside min..max, and `set` runs only when the value changes.
        static IntegerField BigNumber(Func<int> get, Action<int> set, int min, int max, Binder binder)
        {
            var field = new IntegerField { value = get(), isDelayed = true };
            field.AddToClassList("vg-set__value");
            field.AddToClassList("vg-stencil");
            field.RegisterValueChangedCallback(e =>
            {
                int v = Mathf.Clamp(e.newValue, min, max);
                if (v != e.newValue) field.SetValueWithoutNotify(v);
                if (v != get()) set(v);
            });
            binder.Add(() => field.SetValueWithoutNotify(get()));
            return field;
        }

        // How long a slider must rest before its value counts. One drag then
        // makes one undo step and one new level, not one for every tick.
        const long SettleMs = 150;

        // Returns an action that tells the window about a change once the
        // slider has rested. The timer lives on the window, so it still runs
        // when the panel is built again in between.
        static Action AfterSettling(PlaytesterWindow window, string undoName)
        {
            IVisualElementScheduledItem pending = null;
            return () =>
            {
                // A new tick cancels the waiting one and starts the wait again.
                pending?.Pause();
                pending = window.rootVisualElement.schedule.Execute(() => window.ValueChanged(undoName, false))
                                .StartingIn(SettleMs);
            };
        }

        // A parameter's value in words, for summaries and fixed values.
        public static string ValueText(Param p)
        {
            switch (p.Type)
            {
                case ParamType.Number: return p.Value.ToString();
                case ParamType.Amount: return p.Random ? p.Lo + " to " + p.Hi : p.Value.ToString();
                case ParamType.Choice: return p.Value >= 0 && p.Value < p.Options.Count ? p.Options[p.Value] : "";
                case ParamType.Toggle: return p.Value != 0 ? "On" : "Off";
            }
            return "";
        }

        // One parameter, the full width of the panel. A value the designer
        // can change has its name on the left and its value in large numbers
        // on the right, with a slider under them:
        //   a number has one slider;
        //   an amount has a FIXED | RANDOM switch beside its name, and when it
        //   is random, a slider with two handles and both numbers;
        //   a choice shows its options under the name;
        //   an on/off value is one line with an ON | OFF switch.
        // A game rule is one calm line: a lock, its name and its value.
        // `path` is where the value lives (DesignerValues), `undoName` what
        // Edit > Undo calls this change.
        // `binder` is the one that keeps it up to date: the left panel's by
        // default, the page's for a line on a page. `hideName` leaves out the
        // name, for a card whose title already says it.
        public static VisualElement ParamLine(PlaytesterWindow window, Param p, string path, string undoName,
                                              Binder binder = null, bool hideName = false)
        {
            if (!p.Visible)
            {
                var none = new VisualElement();
                none.style.display = DisplayStyle.None;
                return none;
            }
            if (!p.Editable) return RuleLine(p);

            ToolState state = window.State;
            binder = binder ?? window.PanelBinder;
            var block = new VisualElement();
            block.AddToClassList("vg-set");
            var top = Row("vg-set__top");
            block.Add(top);
            top.Add(ChangedMarker(() => state.IsChanged(path, p), binder));
            var name = Text(p.Label, "vg-set__name");
            name.tooltip = p.Help;
            if (!hideName) top.Add(name);
            Action settle = AfterSettling(window, undoName);
            void ChangeNow() => window.ValueChanged(undoName, false);

            switch (p.Type)
            {
                case ParamType.Number:
                    top.Add(Spacer());
                    AddNumber(top, block, p, binder, ChangeNow, settle);
                    break;

                case ParamType.Amount:
                    // Switching between a fixed number and a range changes the
                    // controls, so that change builds the panel again.
                    var mode = Pills(new[] { "Fixed", "Random" }, p.Random ? 1 : 0, pick =>
                    {
                        if (pick == 1)   // start the range around the fixed value
                        {
                            p.Lo = Math.Max(p.Min, p.Value - 3);
                            p.Hi = Math.Min(p.Max, p.Value + 3);
                        }
                        else
                        {
                            p.Value = (p.Lo + p.Hi) / 2;
                        }
                        p.Random = pick == 1;
                        window.ValueChanged(undoName, true);
                    });
                    mode.AddToClassList("vg-set__mode");
                    top.Add(mode);
                    top.Add(Spacer());
                    if (p.Random) AddRange(top, block, p, binder, ChangeNow, settle);
                    else AddNumber(top, block, p, binder, ChangeNow, settle);
                    break;

                case ParamType.Choice:
                    if (p.Options.Count <= 3)
                    {
                        var options = Pills(p.Options, p.Value, i => { p.Value = i; window.ValueChanged(undoName, true); });
                        options.AddToClassList("vg-set__options");
                        block.Add(options);
                    }
                    else
                    {
                        var dropdown = new DropdownField { choices = new List<string>(p.Options), index = p.Value };
                        dropdown.AddToClassList("vg-dropdown");
                        dropdown.RegisterValueChangedCallback(e =>
                        {
                            int i = p.Options.IndexOf(e.newValue);
                            if (i >= 0 && i != p.Value) { p.Value = i; ChangeNow(); }
                        });
                        binder.Add(() =>
                        {
                            if (p.Value >= 0 && p.Value < p.Options.Count) dropdown.SetValueWithoutNotify(p.Options[p.Value]);
                        });
                        block.Add(dropdown);
                    }
                    break;

                case ParamType.Toggle:
                    top.Add(Spacer());
                    top.Add(Switch(() => p.Value != 0, on => { p.Value = on ? 1 : 0; ChangeNow(); }, binder));
                    break;
            }
            return block;
        }

        // A single number: the large value on the top row, a slider under it.
        static void AddNumber(VisualElement top, VisualElement block, Param p, Binder binder, Action changeNow, Action settle)
        {
            IntegerField value = BigNumber(() => p.Value, v => { p.Value = v; changeNow(); }, p.Min, p.Max, binder);
            top.Add(value);
            if (p.Max <= p.Min) return;
            var slider = new SliderInt(p.Min, p.Max) { value = p.Value };
            slider.AddToClassList("vg-set__slider");
            slider.RegisterValueChangedCallback(e =>
            {
                if (e.newValue == p.Value) return;
                p.Value = e.newValue;
                value.SetValueWithoutNotify(p.Value);
                settle();
            });
            binder.Add(() => slider.SetValueWithoutNotify(p.Value));
            block.Add(slider);
        }

        // A random amount: both numbers on the top row, a slider with two
        // handles under them.
        static void AddRange(VisualElement top, VisualElement block, Param p, Binder binder, Action changeNow, Action settle)
        {
            IntegerField lo = BigNumber(() => p.Lo, v => { p.Lo = v; p.Hi = Math.Max(p.Hi, p.Lo); changeNow(); },
                                        p.Min, p.Max, binder);
            IntegerField hi = BigNumber(() => p.Hi, v => { p.Hi = v; p.Lo = Math.Min(p.Lo, p.Hi); changeNow(); },
                                        p.Min, p.Max, binder);
            top.Add(lo);
            top.Add(Text("–", "vg-set__dash"));
            top.Add(hi);
            if (p.Max <= p.Min) return;
            var slider = new MinMaxSlider(p.Lo, p.Hi, p.Min, p.Max);
            slider.AddToClassList("vg-set__slider");
            slider.RegisterValueChangedCallback(e =>
            {
                // The slider works in fractions; the amount is whole numbers.
                int a = Mathf.Clamp(Mathf.RoundToInt(e.newValue.x), p.Min, p.Max);
                int b = Mathf.Clamp(Mathf.RoundToInt(e.newValue.y), a, p.Max);
                slider.SetValueWithoutNotify(new Vector2(a, b));
                if (a == p.Lo && b == p.Hi) return;
                p.Lo = a;
                p.Hi = b;
                lo.SetValueWithoutNotify(a);
                hi.SetValueWithoutNotify(b);
                settle();
            });
            binder.Add(() => slider.SetValueWithoutNotify(new Vector2(p.Lo, p.Hi)));
            block.Add(slider);
        }

        // A rule's two ends ("at least" and "at most") as one range: both
        // numbers on the top row and one slider with two handles. The slider
        // runs over both ends' limits, and each handle stays inside its own
        // end's limits (the values that were measured to still find levels).
        public static VisualElement RangePairLine(PlaytesterWindow window, Param low, Param high, string lowPath,
                                                  string highPath, string undoName, Binder binder)
        {
            ToolState state = window.State;
            var block = new VisualElement();
            block.AddToClassList("vg-set");
            var top = Row("vg-set__top");
            block.Add(top);
            top.Add(ChangedMarker(() => state.IsChanged(lowPath, low) || state.IsChanged(highPath, high), binder));
            var name = Text("Allowed", "vg-set__name");
            name.tooltip = JoinLines(low.Help, high.Help);
            top.Add(name);
            top.Add(Spacer());
            Action settle = AfterSettling(window, undoName);
            void ChangeNow() => window.ValueChanged(undoName, false);

            int LowOf(int v) => Mathf.Clamp(v, low.Min, low.Max);
            int HighOf(int v) => Mathf.Clamp(v, high.Min, high.Max);
            IntegerField lo = BigNumber(() => low.Value, v =>
            {
                low.Value = LowOf(v);
                high.Value = HighOf(Math.Max(high.Value, low.Value));
                ChangeNow();
            }, low.Min, low.Max, binder);
            IntegerField hi = BigNumber(() => high.Value, v =>
            {
                high.Value = HighOf(v);
                low.Value = LowOf(Math.Min(low.Value, high.Value));
                ChangeNow();
            }, high.Min, high.Max, binder);
            top.Add(lo);
            top.Add(Text("–", "vg-set__dash"));
            top.Add(hi);

            int from = Math.Min(low.Min, high.Min), to = Math.Max(low.Max, high.Max);
            if (to <= from) return block;
            var slider = new MinMaxSlider(low.Value, high.Value, from, to);
            slider.AddToClassList("vg-set__slider");
            slider.RegisterValueChangedCallback(e =>
            {
                // The slider works in fractions; the rule takes whole numbers.
                int a = LowOf(Mathf.RoundToInt(e.newValue.x));
                int b = HighOf(Math.Max(Mathf.RoundToInt(e.newValue.y), a));
                a = Math.Min(a, b);
                slider.SetValueWithoutNotify(new Vector2(a, b));
                if (a == low.Value && b == high.Value) return;
                low.Value = a;
                high.Value = b;
                lo.SetValueWithoutNotify(a);
                hi.SetValueWithoutNotify(b);
                settle();
            });
            binder.Add(() => slider.SetValueWithoutNotify(new Vector2(low.Value, high.Value)));
            block.Add(slider);
            return block;
        }

        // A game rule: the programmer fixed it, so it is one quiet line with
        // a lock, its name and its value, and nothing to click.
        // A value the designer sets somewhere else, shown here as a fact: its
        // name and value, no lock, and a tooltip that says where to change it.
        // The value follows changes through `binder`.
        public static VisualElement InfoLine(Param p, string where, Binder binder)
        {
            var line = Row("vg-param");
            line.tooltip = where;
            line.Add(Text(p.Label, "vg-param__label--rule"));
            var value = Text(ValueText(p), "vg-param__fixed");
            binder.Add(() => value.text = ValueText(p));
            line.Add(value);
            return line;
        }

        // A game rule as a line: a lock, its name and its value.
        public static VisualElement RuleLine(Param p)
        {
            var line = Row("vg-param");
            line.tooltip = p.Help.Length > 0 ? p.Help : RuleNote;
            line.Add(new LockIcon());
            line.Add(Text(p.Label, "vg-param__label--rule"));
            line.Add(Text(ValueText(p), "vg-param__fixed"));
            return line;
        }

        public static string JoinLines(string a, string b)
        {
            if (string.IsNullOrEmpty(a)) return b ?? "";
            if (string.IsNullOrEmpty(b)) return a;
            return a + "\n" + b;
        }

        // ── Pressing and coming in ──────────────────────────────────────────

        // Makes a clickable element feel like a button. Under the mouse,
        // Vanguard.uss lifts `face` 2 px and moves the holder's shadow
        // (vg-shadow) 2 px down, so the shadow looks bigger. While the mouse
        // button is down on `target`, `holder` gets the class vg-press--down,
        // and the face moves 3 px down and the shadow up, so the shadow gets
        // smaller, as if the poster were pressed onto the wall. The face and the holder are the target itself
        // when they are not given. Unity's own buttons get the same look from
        // their :active state in Vanguard.uss, so they need no call here.
        public static void Pressable(VisualElement target, VisualElement face = null, VisualElement holder = null)
        {
            face = face ?? target;
            holder = holder ?? target;
            face.AddToClassList("vg-press-face");
            holder.AddToClassList("vg-press");
            void Release() => holder.RemoveFromClassList("vg-press--down");
            target.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0 && target.enabledInHierarchy) holder.AddToClassList("vg-press--down");
            }, TrickleDown.TrickleDown);
            target.RegisterCallback<PointerUpEvent>(e => Release(), TrickleDown.TrickleDown);
            target.RegisterCallback<PointerCancelEvent>(e => Release(), TrickleDown.TrickleDown);
            // Not trickle-down: the target hears only its own leave, not a child's.
            target.RegisterCallback<PointerLeaveEvent>(e => Release());
        }

        // Lets a part of the screen come in softly when it appears. It starts
        // with `fromClass` (a little low and see-through), and the transition
        // of `baseClass` in Vanguard.uss brings it to its place in about
        // 0.15 s. The class goes away one update after the first layout, so
        // the start look is drawn once. A timer is the safety net, so a part
        // never stays see-through.
        public static void EnterSoftly(VisualElement e, string baseClass = "vg-enter", string fromClass = "vg-enter--from")
        {
            e.AddToClassList(baseClass);
            e.AddToClassList(fromClass);
            void Land() => e.RemoveFromClassList(fromClass);
            EventCallback<GeometryChangedEvent> onLayout = null;
            onLayout = ev =>
            {
                e.UnregisterCallback(onLayout);
                e.schedule.Execute(Land);
            };
            e.RegisterCallback(onLayout);
            e.schedule.Execute(Land).StartingIn(250);
        }
    }
}
