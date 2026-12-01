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
        public static VisualElement ParamLine(PlaytesterWindow window, Param p, string path, string undoName)
        {
            if (!p.Visible)
            {
                var none = new VisualElement();
                none.style.display = DisplayStyle.None;
                return none;
            }
            if (!p.Editable) return RuleLine(p);

            ToolState state = window.State;
            Binder binder = window.PanelBinder;
            var block = new VisualElement();
            block.AddToClassList("vg-set");
            var top = Row("vg-set__top");
            block.Add(top);
            top.Add(ChangedMarker(() => state.IsChanged(path, p), binder));
            var name = Text(p.Label, "vg-set__name");
            name.tooltip = p.Help;
            top.Add(name);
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

        // A game rule: the programmer fixed it, so it is one quiet line with
        // a lock, its name and its value, and nothing to click.
        static VisualElement RuleLine(Param p)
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
