// Part 5 in Unity, small building blocks: colours, icons, dots, chips,
// option pills, number boxes and the parameter line. They are the Unity
// versions of the widgets in src/ui/main.cpp and src/ui/ui_style.cpp. At the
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

        // A number box with − and + buttons, kept inside min..max. It reads
        // the value with `get` and changes it with `set`; `set` runs only when
        // the value really changes.
        public static VisualElement NumberBox(Func<int> get, Action<int> set, int min, int max, Binder binder, string tooltip = "")
        {
            var box = Row("vg-number");
            box.tooltip = tooltip;
            var field = new IntegerField { value = get(), isDelayed = true };
            field.AddToClassList("vg-number__field");
            field.RegisterValueChangedCallback(e =>
            {
                int v = Mathf.Clamp(e.newValue, min, max);
                if (v != e.newValue) field.SetValueWithoutNotify(v);
                if (v != get()) set(v);
            });
            box.Add(field);
            var minus = new Button(() => { if (get() > min) set(get() - 1); }) { text = "−" };
            minus.AddToClassList("vg-number__step");
            box.Add(minus);
            var plus = new Button(() => { if (get() < max) set(get() + 1); }) { text = "+" };
            plus.AddToClassList("vg-number__step");
            box.Add(plus);
            binder.Add(() => field.SetValueWithoutNotify(get()));
            return box;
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

        // One parameter as a line: a changed marker, its name on the left, its
        // control on the right. A game rule shows a lock and its value only.
        // `path` is where the value lives (DesignerValues), `undoName` what
        // Edit > Undo calls this change.
        public static VisualElement ParamLine(PlaytesterWindow window, Param p, string path, string undoName)
        {
            var line = Row("vg-param");
            if (!p.Visible)
            {
                line.style.display = DisplayStyle.None;
                return line;
            }
            ToolState state = window.State;
            Binder binder = window.PanelBinder;

            if (p.Editable)
                line.Add(ChangedMarker(() => state.IsChanged(path, p), binder));
            else
                line.Add(new LockIcon());

            var label = Text(p.Label, p.Editable ? "vg-param__label" : "vg-param__label--rule");
            // One short line: the value's help, or for a rule without help, why
            // it cannot change (the lock says it too).
            label.tooltip = p.Help.Length > 0 || p.Editable ? p.Help : RuleNote;
            line.Add(label);

            var control = new VisualElement();
            control.AddToClassList("vg-param__control");
            line.Add(control);

            if (!p.Editable)
            {
                var value = Text(ValueText(p), "vg-param__fixed");
                value.tooltip = label.tooltip;
                control.Add(value);
                return line;
            }

            switch (p.Type)
            {
                case ParamType.Number:
                    control.Add(NumberBox(() => p.Value, v => { p.Value = v; window.ValueChanged(undoName, false); },
                                          p.Min, p.Max, binder, p.Help));
                    break;

                case ParamType.Amount:
                    // Switching between a fixed number and a range changes the
                    // controls, so that change builds the panel again.
                    control.Add(Pills(new[] { "Fixed", "Random" }, p.Random ? 1 : 0, mode =>
                    {
                        if (mode == 1)   // start the range around the fixed value
                        {
                            p.Lo = Math.Max(p.Min, p.Value - 3);
                            p.Hi = Math.Min(p.Max, p.Value + 3);
                        }
                        else
                        {
                            p.Value = (p.Lo + p.Hi) / 2;
                        }
                        p.Random = mode == 1;
                        window.ValueChanged(undoName, true);
                    }));
                    if (!p.Random)
                    {
                        control.Add(NumberBox(() => p.Value, v => { p.Value = v; window.ValueChanged(undoName, false); },
                                              p.Min, p.Max, binder, p.Help));
                    }
                    else
                    {
                        var range = Row("vg-range");
                        var lo = new IntegerField { value = p.Lo, isDelayed = true };
                        lo.AddToClassList("vg-range__field");
                        lo.RegisterValueChangedCallback(e =>
                        {
                            int v = Mathf.Clamp(e.newValue, p.Min, p.Max);
                            if (v == p.Lo) { lo.SetValueWithoutNotify(v); return; }
                            p.Lo = v;
                            p.Hi = Math.Max(p.Hi, p.Lo);
                            window.ValueChanged(undoName, false);
                        });
                        var hi = new IntegerField { value = p.Hi, isDelayed = true };
                        hi.AddToClassList("vg-range__field");
                        hi.RegisterValueChangedCallback(e =>
                        {
                            int v = Mathf.Clamp(e.newValue, p.Min, p.Max);
                            if (v == p.Hi) { hi.SetValueWithoutNotify(v); return; }
                            p.Hi = v;
                            p.Lo = Math.Min(p.Lo, p.Hi);
                            window.ValueChanged(undoName, false);
                        });
                        binder.Add(() =>
                        {
                            lo.SetValueWithoutNotify(p.Lo);
                            hi.SetValueWithoutNotify(p.Hi);
                        });
                        range.Add(lo);
                        range.Add(Text("to", "vg-range__to"));
                        range.Add(hi);
                        control.Add(range);
                    }
                    break;

                case ParamType.Choice:
                    if (p.Options.Count <= 3)
                    {
                        control.Add(Pills(p.Options, p.Value, i => { p.Value = i; window.ValueChanged(undoName, true); }));
                    }
                    else
                    {
                        var dropdown = new DropdownField { choices = new List<string>(p.Options), index = p.Value };
                        dropdown.AddToClassList("vg-dropdown");
                        dropdown.RegisterValueChangedCallback(e =>
                        {
                            int i = p.Options.IndexOf(e.newValue);
                            if (i >= 0 && i != p.Value) { p.Value = i; window.ValueChanged(undoName, false); }
                        });
                        binder.Add(() =>
                        {
                            if (p.Value >= 0 && p.Value < p.Options.Count) dropdown.SetValueWithoutNotify(p.Options[p.Value]);
                        });
                        control.Add(dropdown);
                    }
                    break;

                case ParamType.Toggle:
                {
                    var toggle = new Toggle { value = p.Value != 0 };
                    toggle.AddToClassList("vg-toggle");
                    toggle.RegisterValueChangedCallback(e => { p.Value = e.newValue ? 1 : 0; window.ValueChanged(undoName, false); });
                    binder.Add(() => toggle.SetValueWithoutNotify(p.Value != 0));
                    control.Add(toggle);
                    break;
                }
            }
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
