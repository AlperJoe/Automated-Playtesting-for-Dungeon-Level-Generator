// Part 5 in Unity, the track of the fight scale on the Vanguard tab (see
// ScoutPanel): a bar in two halves, bone towards the coward at 0 and blood
// towards the killer at 100, a notch at each reference player, a bone handle,
// and a brass tag with the number above the handle.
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

        public ScaleTrack(int start, IList<SpectrumPoint> points, Action<int> commit)
        {
            this.commit = commit;
            value = Mathf.Clamp(start, 0, 100);
            AddToClassList("vg-scale__track");
            focusable = true;
            tooltip = "Drag, or click, to choose a player. The arrow keys move it too.";

            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("vg-scale__bar");
            var low = new VisualElement { pickingMode = PickingMode.Ignore };
            low.AddToClassList("vg-scale__half");
            low.AddToClassList("vg-scale__half--low");
            var high = new VisualElement { pickingMode = PickingMode.Ignore };
            high.AddToClassList("vg-scale__half");
            high.AddToClassList("vg-scale__half--high");
            bar.Add(low);
            bar.Add(high);
            Add(bar);

            foreach (SpectrumPoint p in points)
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
}
