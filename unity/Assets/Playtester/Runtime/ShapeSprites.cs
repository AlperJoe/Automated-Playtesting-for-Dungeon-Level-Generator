// The game's pictures: one white sprite per Shape, drawn in code.
//
// The game draws every object from its Look, like the editor window's map:
// a white shape tinted with the object's colour. The shapes are made here
// once, with soft edges, so no image files are needed. A later design pass
// can swap them for real art.

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine;

namespace Playtester.Runtime
{
    public class ShapeSprites
    {
        // A shape's picture covers -Extent..Extent in "r units", where 1 is the
        // icon's half-size in the window (r). The diamond reaches 1.1.
        public const float Extent = 1.2f;
        const int Size = 128;

        readonly Dictionary<Shape, Sprite> sprites = new Dictionary<Shape, Sprite>();
        readonly List<Object> made = new List<Object>();

        // A sprite one world unit wide. Fill is a plain square tile; the
        // others are icons whose r is 1 / (2 * Extent) of the sprite's width.
        public Sprite Get(Shape shape)
        {
            if (sprites.TryGetValue(shape, out Sprite s)) return s;
            s = shape == Shape.Fill || shape == Shape.None ? MakeTile() : MakeIcon(shape);
            sprites[shape] = s;
            return s;
        }

        // Gives the textures and sprites back when the game ends.
        public void Destroy()
        {
            foreach (Object o in made)
                if (o != null) Object.Destroy(o);
            made.Clear();
            sprites.Clear();
        }

        Sprite MakeTile()
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; ++i) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            tex.Apply();
            return Keep(tex, Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f));
        }

        Sprite MakeIcon(Shape shape)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[Size * Size];
            float pixel = 2f * Extent / Size;   // one pixel, in r units
            for (int y = 0; y < Size; ++y)
                for (int x = 0; x < Size; ++x)
                {
                    var p = new Vector2((x + 0.5f) * pixel - Extent, (y + 0.5f) * pixel - Extent);
                    float d = Distance(shape, p);
                    // Soft edge: fully on inside, fading over one pixel at the border.
                    float a = Mathf.Clamp01(0.5f - d / pixel);
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Keep(tex, Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size));
        }

        Sprite Keep(Texture2D tex, Sprite sprite)
        {
            sprite.hideFlags = HideFlags.DontSave;
            made.Add(tex);
            made.Add(sprite);
            return sprite;
        }

        // How far p is outside the shape (negative inside), in r units. The
        // shapes match MapView.DrawIcon in the editor; y points up here.
        static float Distance(Shape shape, Vector2 p)
        {
            switch (shape)
            {
                case Shape.Circle:
                    return p.magnitude - 1f;
                case Shape.Diamond:
                    return (Mathf.Abs(p.x) + Mathf.Abs(p.y) - 1.1f) / Mathf.Sqrt(2f);
                case Shape.Triangle:
                    return ConvexDistance(p, new Vector2(0f, 1f), new Vector2(-1f, -0.8f), new Vector2(1f, -0.8f));
                case Shape.Square:
                {
                    // A rounded square: half-size 0.75, corner radius 0.25.
                    const float half = 0.75f, round = 0.25f;
                    float qx = Mathf.Abs(p.x) - (half - round), qy = Mathf.Abs(p.y) - (half - round);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - round;
                }
            }
            return 1f;
        }

        // For a convex polygon given counter-clockwise: the largest distance
        // past any of its edges. Exact inside, close enough outside for a soft edge.
        static float ConvexDistance(Vector2 p, params Vector2[] corners)
        {
            float d = float.MinValue;
            for (int i = 0; i < corners.Length; ++i)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % corners.Length];
                Vector2 edge = b - a;
                Vector2 outward = new Vector2(edge.y, -edge.x).normalized;
                d = Mathf.Max(d, Vector2.Dot(p - a, outward));
            }
            return d;
        }
    }
}
