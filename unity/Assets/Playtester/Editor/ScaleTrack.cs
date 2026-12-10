// Part 5 in Unity, the track of a scale on the Vanguard tab (see
// ScoutPanel): a bar coloured from the scale's low end to its high end
// (ScaleGradient), a notch at each reference player, a bone handle, and a
// brass tag with the number above the handle.
//
// Dragging or clicking moves the handle in steps of 5, and the arrow keys move
// it one step. While the pointer is down only the handle and the number move;
// letting go reports the point, and the report is built again around the
// player at that point. Playing the level on every small move would rebuild
// the report under the pointer and end the drag.

using System;
using System.Collections.Generic;
using System.Globalization;
using Playtester.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Playtester.Editor
{
    public class ScaleTrack : VisualElement
    {
        const int Step = 5;
        const float TagWidth = 40f, HandleWidth = 14f, PointerWidth = 10f;

        readonly Action<int> commit;
        readonly VisualElement handle, tag, pointer;
        readonly Label number;
        int value;
        bool dragging;

        public ScaleTrack(int start, Spectrum scale, Action<int> commit)
        {
            this.commit = commit;
            value = Mathf.Clamp(start, 0, 100);
            AddToClassList("vg-scale__track");
            focusable = true;
            tooltip = "Drag, or click, to choose a player. The arrow keys move it too.";

            var bar = new ScaleGradient(scale);
            bar.AddToClassList("vg-scale__bar");
            Add(bar);

            foreach (SpectrumPoint p in scale.Points)
            {
                var notch = new VisualElement { pickingMode = PickingMode.Ignore };
                notch.AddToClassList("vg-scale__notch");
                notch.style.left = new Length((float)p.At, LengthUnit.Percent);
                Add(notch);
            }

            pointer = new VisualElement { pickingMode = PickingMode.Ignore };
            pointer.AddToClassList("vg-scale__pointer");
            Add(pointer);
            tag = new VisualElement { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("vg-scale__tag");
            number = Theme.Text("", "vg-stencil", "vg-scale__number");
            number.pickingMode = PickingMode.Ignore;
            tag.Add(number);
            Add(tag);
            handle = new VisualElement { pickingMode = PickingMode.Ignore };
            handle.AddToClassList("vg-scale__handle");
            Add(handle);

            RegisterCallback<GeometryChangedEvent>(e => Place());
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(e => Finish());
            RegisterCallback<KeyDownEvent>(OnKey);
            Place();
        }

        void OnDown(PointerDownEvent e)
        {
            if (e.button != 0) return;
            dragging = true;
            this.CapturePointer(e.pointerId);
            Focus();
            MoveTo(e.localPosition.x);
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (dragging && this.HasPointerCapture(e.pointerId)) MoveTo(e.localPosition.x);
        }

        void OnUp(PointerUpEvent e)
        {
            if (!dragging) return;
            if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
            Finish();
            e.StopPropagation();
        }

        // The pointer let go, or the capture was taken away: report once.
        void Finish()
        {
            if (!dragging) return;
            dragging = false;
            commit(value);
        }

        void OnKey(KeyDownEvent e)
        {
            int step = e.keyCode == KeyCode.LeftArrow || e.keyCode == KeyCode.DownArrow ? -Step
                     : e.keyCode == KeyCode.RightArrow || e.keyCode == KeyCode.UpArrow ? Step : 0;
            if (step == 0) return;
            value = Mathf.Clamp(value + step, 0, 100);
            Place();
            commit(value);
            e.StopPropagation();
        }

        // The point under the pointer, in steps of 5.
        void MoveTo(float x)
        {
            float width = layout.width;
            if (float.IsNaN(width) || width <= 0f) return;
            int point = Mathf.Clamp(Mathf.RoundToInt(x / width * 100f / Step) * Step, 0, 100);
            if (point == value) return;
            value = point;
            Place();
        }

        // The handle, the pointer and the tag over the point. The tag stays
        // inside the track's edges, so 0 and 100 do not stick out.
        void Place()
        {
            number.text = value.ToString(CultureInfo.InvariantCulture);
            float width = layout.width;
            if (float.IsNaN(width) || width <= 0f) return;
            float x = value / 100f * width;
            handle.style.left = x - HandleWidth / 2f;
            pointer.style.left = x - PointerWidth / 2f;
            tag.style.left = Mathf.Clamp(x - TagWidth / 2f, -6f, width - TagWidth + 6f);
        }
    }

    // A bar coloured along its length, from the scale's low colour at 0
    // through a neutral grey at each reference player between the ends to its
    // high colour at 100 (Spectrum.LowColor, HighColor), blended in between.
    // On the fight scale it runs from a calm green-blue (the coward) through
    // grey (the regular player) to blood red (the killer). A vertical bar runs
    // from 0 at the top to 100 at the bottom. UI Toolkit has no gradients in
    // its style sheets, so the bar is a strip of quads whose corners carry
    // the colours, and the graphics card blends them.
    public class ScaleGradient : VisualElement
    {
        // The grey of a reference player between the ends: no wish either way.
        static readonly Color32 Neutral = new Color32(0xC9, 0xC0, 0xB0, 255);

        readonly List<float> at = new List<float>();
        readonly List<Color32> colors = new List<Color32>();
        readonly bool vertical;

        public ScaleGradient(Spectrum scale, bool vertical = false)
        {
            pickingMode = PickingMode.Ignore;
            this.vertical = vertical;
            Stops(scale, at, colors);
            generateVisualContent += Draw;
        }

        // The colour of the low end, of the high end, and of any point.
        public static Color Low(Spectrum scale) => scale.LowColor != 0 ? MapView.ColorOf(scale.LowColor) : Theme.Bone;
        public static Color High(Spectrum scale) => scale.HighColor != 0 ? MapView.ColorOf(scale.HighColor) : Theme.Blood;

        public static Color At(Spectrum scale, double point)
        {
            var at = new List<float>();
            var colors = new List<Color32>();
            Stops(scale, at, colors);
            float p = Mathf.Clamp((float)point, 0f, 100f);
            for (int i = 0; i + 1 < at.Count; ++i)
                if (p <= at[i + 1])
                {
                    float t = at[i + 1] > at[i] ? (p - at[i]) / (at[i + 1] - at[i]) : 1f;
                    return Color.Lerp(colors[i], colors[i + 1], t);
                }
            return colors[colors.Count - 1];
        }

        // One stop at each reference player; the ends always reach 0 and 100.
        static void Stops(Spectrum scale, List<float> at, List<Color32> colors)
        {
            Color32 low = Low(scale), high = High(scale);
            int n = scale.Points.Count;
            if (n == 0 || scale.Points[0].At > 0) { at.Add(0f); colors.Add(low); }
            for (int i = 0; i < n; ++i)
            {
                at.Add(Mathf.Clamp((float)scale.Points[i].At, 0f, 100f));
                colors.Add(i == 0 ? low : i == n - 1 ? high : Neutral);
            }
            if (n == 0 || scale.Points[n - 1].At < 100) { at.Add(100f); colors.Add(high); }
        }

        void Draw(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            int n = at.Count;
            if (n < 2 || float.IsNaN(r.width) || r.width <= 0f || r.height <= 0f) return;
            MeshWriteData mesh = ctx.Allocate(n * 2, (n - 1) * 6);
            for (int i = 0; i < n; ++i)
            {
                float t = at[i] / 100f;
                Vector3 a, b;
                if (vertical)
                {
                    float y = r.yMin + t * r.height;
                    a = new Vector3(r.xMin, y, Vertex.nearZ);
                    b = new Vector3(r.xMax, y, Vertex.nearZ);
                }
                else
                {
                    float x = r.xMin + t * r.width;
                    a = new Vector3(x, r.yMax, Vertex.nearZ);
                    b = new Vector3(x, r.yMin, Vertex.nearZ);
                }
                mesh.SetNextVertex(new Vertex { position = a, tint = colors[i] });
                mesh.SetNextVertex(new Vertex { position = b, tint = colors[i] });
            }
            // Two triangles between each pair of stops, turning the same way
            // as the example in Unity's manual.
            for (int i = 0; i + 1 < n; ++i)
            {
                ushort k = (ushort)(2 * i);
                mesh.SetNextIndex(k);
                mesh.SetNextIndex((ushort)(k + 1));
                mesh.SetNextIndex((ushort)(k + 3));
                mesh.SetNextIndex((ushort)(k + 3));
                mesh.SetNextIndex((ushort)(k + 2));
                mesh.SetNextIndex(k);
            }
        }
    }
}
