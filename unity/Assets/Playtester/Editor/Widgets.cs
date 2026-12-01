// Part 5 in Unity, small building blocks: colours, icons, dots, chips,
// option pills, number boxes and the parameter line. They are the Unity
// versions of the widgets in src/ui/main.cpp and src/ui/ui_style.cpp.
//
// Static looks (sizes, spacing, fixed colours) live in Playtester.uss. Only
// colours that change with the state (a passed or failed check, an HP bar)
// are set here in code.

using System;
using System.Collections.Generic;
using Playtester.Core;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    // The tool's colours, the same as in src/ui/ui_style.hpp and Playtester.uss.
    public static class Palette
    {
        public static readonly Color Bg = new Color32(0x12, 0x16, 0x1F, 255);
        public static readonly Color Panel = new Color32(0x1A, 0x1F, 0x2C, 255);
        public static readonly Color Canvas = new Color32(0x16, 0x1B, 0x27, 255);
        public static readonly Color Frame = new Color32(0x23, 0x2A, 0x3C, 255);
        public static readonly Color Text = new Color32(0xF1, 0xEB, 0xDD, 255);
        public static readonly Color Muted = new Color32(0x9A, 0xA0, 0xAE, 255);
        public static readonly Color Faint = new Color32(0x6B, 0x71, 0x84, 255);
        public static readonly Color Good = new Color32(0x7C, 0xC5, 0x76, 255);
        public static readonly Color Warn = new Color32(0xF2, 0xB0, 0x4A, 255);
        public static readonly Color Bad = new Color32(0xE5, 0x53, 0x4B, 255);

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }

    // An object's icon, drawn with the same code as the map, so the panel and
    // the map read as one language.
    public class IconElement : VisualElement
    {
        readonly Look look;
        readonly float alpha;

        public IconElement(Look look, float size, float alpha = 1f)
        {
            this.look = look;
            this.alpha = alpha;
            style.width = size;
            style.height = size;
            style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += ctx =>
            {
                Rect r = contentRect;
                MapView.DrawIcon(ctx.painter2D, this.look, r.center, Mathf.Min(r.width, r.height) * 0.36f, this.alpha);
            };
        }
    }

    public static class Widgets
    {
        public static VisualElement Row(string className = null)
        {
            var row = new VisualElement();
            row.AddToClassList("pt-row");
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
            dot.AddToClassList("pt-dot");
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

        // A small rounded label with a coloured dot, used for check results.
        public static VisualElement Chip(string text, Color color, bool filledDot, string tooltip = "")
        {
            var chip = new VisualElement { tooltip = tooltip };
            chip.AddToClassList("pt-chip");
            chip.style.backgroundColor = Palette.WithAlpha(color, 0.14f);
            chip.Add(Dot(color, filledDot));
            var label = new Label(text);
            label.AddToClassList("pt-chip__text");
            label.style.color = color;
            chip.Add(label);
            return chip;
        }

        public static Button MakeButton(string text, Action onClick, string className = null, string tooltip = "")
        {
            var button = new Button(onClick) { text = text, tooltip = tooltip };
            button.AddToClassList("pt-button");
            if (className != null) button.AddToClassList(className);
            return button;
        }

        // Two or three options side by side. `onPick` gets the chosen index.
        public static VisualElement Pills(IList<string> labels, int selected, Action<int> onPick)
        {
            var row = Row("pt-pills");
            for (int i = 0; i < labels.Count; ++i)
            {
                int index = i;
                var pill = new Button(() => { if (index != selected) onPick(index); }) { text = labels[i] };
                pill.AddToClassList("pt-pill");
                if (i == selected) pill.AddToClassList("pt-pill--on");
                row.Add(pill);
            }
            return row;
        }

        // A number box with − and + buttons, kept inside min..max. `onChange`
        // runs only when the value really changes.
        public static VisualElement NumberBox(int value, int min, int max, Action<int> onChange, string tooltip = "")
        {
            var box = Row("pt-number");
            box.tooltip = tooltip;
            var field = new IntegerField { value = value, isDelayed = true };
            field.AddToClassList("pt-number__field");
            field.RegisterValueChangedCallback(e =>
            {
                int v = Mathf.Clamp(e.newValue, min, max);
                if (v != e.newValue) field.SetValueWithoutNotify(v);
                if (v != value) onChange(v);
            });
            box.Add(field);
            var minus = new Button(() => { if (value > min) onChange(value - 1); }) { text = "−" };
            minus.AddToClassList("pt-number__step");
            box.Add(minus);
            var plus = new Button(() => { if (value < max) onChange(value + 1); }) { text = "+" };
            plus.AddToClassList("pt-number__step");
            box.Add(plus);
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

        // One parameter as a line: its name on the left, its control on the
        // right. A parameter the designer cannot change shows only its value.
        // `changed` runs after the parameter was changed.
        public static VisualElement ParamLine(Param p, Action changed)
        {
            var line = Row("pt-param");
            if (!p.Visible)
            {
                line.style.display = DisplayStyle.None;
                return line;
            }
            var label = Text(p.Label, "pt-param__label");
            label.tooltip = p.Help;
            line.Add(label);

            var control = new VisualElement();
            control.AddToClassList("pt-param__control");
            line.Add(control);

            if (!p.Editable)
            {
                var value = Text(ValueText(p), "pt-param__fixed");
                value.tooltip = p.Help;
                control.Add(value);
                return line;
            }

            switch (p.Type)
            {
                case ParamType.Number:
                    control.Add(NumberBox(p.Value, p.Min, p.Max, v => { p.Value = v; changed(); }, p.Help));
                    break;

                case ParamType.Amount:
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
                        changed();
                    }));
                    if (!p.Random)
                    {
                        control.Add(NumberBox(p.Value, p.Min, p.Max, v => { p.Value = v; changed(); }, p.Help));
                    }
                    else
                    {
                        var range = Row("pt-range");
                        var lo = new IntegerField { value = p.Lo, isDelayed = true };
                        lo.AddToClassList("pt-range__field");
                        lo.RegisterValueChangedCallback(e =>
                        {
                            p.Lo = Mathf.Clamp(e.newValue, p.Min, p.Max);
                            p.Hi = Math.Max(p.Hi, p.Lo);
                            changed();
                        });
                        var hi = new IntegerField { value = p.Hi, isDelayed = true };
                        hi.AddToClassList("pt-range__field");
                        hi.RegisterValueChangedCallback(e =>
                        {
                            p.Hi = Mathf.Clamp(e.newValue, p.Min, p.Max);
                            p.Lo = Math.Min(p.Lo, p.Hi);
                            changed();
                        });
                        range.Add(lo);
                        range.Add(Text("to", "pt-range__to"));
                        range.Add(hi);
                        control.Add(range);
                    }
                    break;

                case ParamType.Choice:
                    if (p.Options.Count <= 3)
                    {
                        control.Add(Pills(p.Options, p.Value, i => { p.Value = i; changed(); }));
                    }
                    else
                    {
                        var dropdown = new DropdownField { choices = new List<string>(p.Options), index = p.Value };
                        dropdown.AddToClassList("pt-dropdown");
                        dropdown.RegisterValueChangedCallback(e =>
                        {
                            int i = p.Options.IndexOf(e.newValue);
                            if (i >= 0 && i != p.Value) { p.Value = i; changed(); }
                        });
                        control.Add(dropdown);
                    }
                    break;

                case ParamType.Toggle:
                {
                    var toggle = new Toggle { value = p.Value != 0 };
                    toggle.AddToClassList("pt-toggle");
                    toggle.RegisterValueChangedCallback(e => { p.Value = e.newValue ? 1 : 0; changed(); });
                    control.Add(toggle);
                    break;
                }
            }
            return line;
        }
    }
}
