// How the ground tiles and the hero's plate look, in one place, so the
// window's map (Editor/MapView.cs) and the game in the Game view
// (LevelGame.cs) draw walls, floor and the hero the same way.
//
// A tile is drawn in its object's colour. A tile that blocks (a wall) gets
// diagonal lines, the drawing sign for solid matter. A walkable tile (the
// floor) gets a 3 by 3 grid of halftone dots and a thin grid line on its
// right and bottom edges, so tiles are easy to count. The hero stands on a
// small tilted plate, the same plate as the emblems in the window's panel.
//
// The window draws these with vector paths at any size. The game uses a
// texture per ground object, made here from the same rules.

using System.Collections.Generic;
using UnityEngine;

namespace Playtester.Runtime
{
    public static class TileStyle
    {
        public static readonly Color GridLine = new Color32(42, 48, 66, 255);
        public static readonly Color Dots = new Color32(18, 16, 22, 90);
        static readonly Color Bone = new Color32(0xED, 0xE3, 0xCF, 255);
        static readonly Color Ink = new Color32(0x12, 0x10, 0x16, 255);

        // Wall lines: the lines x + y = k * HatchStep (in tiles, k = 1 to 7).
        public const int HatchLines = 7;
        public const float HatchStep = 0.25f, HatchWidth = 0.05f;
        // Floor dots: DotsPerSide by DotsPerSide, radius in tiles.
        public const int DotsPerSide = 3;
        public const float DotRadius = 0.035f;

        // The hero's plate: soot with a darker edge, turned a little clockwise.
        public static readonly Color BadgeFill = new Color32(0x1E, 0x1A, 0x20, 255);
        public static readonly Color BadgeEdge = new Color32(0x3A, 0x32, 0x38, 255);
        public const float BadgeShare = 0.84f;     // part of a tile
        public const float BadgeEdgeShare = 0.05f; // part of the plate
        public const float BadgeTurn = 2f;         // degrees, clockwise on screen

        // The wall lines are a little lighter than a dark wall, or a little
        // darker than a light one, so they work for any game's colours.
        public static Color HatchColor(Color tile)
        {
            float light = tile.r * 0.3f + tile.g * 0.59f + tile.b * 0.11f;
            return light < 0.5f ? Color.Lerp(tile, Bone, 0.09f) : Color.Lerp(tile, Ink, 0.15f);
        }

        // A ground tile as a texture `size` pixels wide, with row 0 at the
        // top, made into a sprite one world unit wide. Textures are kept per
        // colour and kind, so a board of 144 tiles makes only two.
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        public static Sprite GroundSprite(Color tile, bool blocks, int size = 64)
        {
            string key = ColorUtility.ToHtmlStringRGBA(tile) + (blocks ? "#" : ".") + size;
            if (sprites.TryGetValue(key, out Sprite s) && s != null) return s;
            Texture2D tex = GroundTexture(tile, blocks, size);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            s.name = key;
            sprites[key] = s;
            return s;
        }

        public static Texture2D GroundTexture(Color tile, bool blocks, int size)
        {
            var pixels = new Color[size * size];
            Color hatch = HatchColor(tile);
            float lineHalf = Mathf.Max(1f, size * HatchWidth) * 0.5f;
            float dotR = Mathf.Max(0.7f, size * DotRadius);
            for (int row = 0; row < size; ++row)          // row 0 is the top of the tile
                for (int col = 0; col < size; ++col)
                {
                    float x = col + 0.5f, y = row + 0.5f;
                    Color c = tile;
                    if (blocks)
                    {
                        // Distance to the nearest line x + y = k * step * size.
                        float best = float.MaxValue;
                        for (int k = 1; k <= HatchLines; ++k)
                            best = Mathf.Min(best, Mathf.Abs(x + y - k * HatchStep * size) / 1.41421356f);
                        float cover = Mathf.Clamp01(lineHalf + 0.5f - best);
                        c = Color.Lerp(c, hatch, cover);
                    }
                    else
                    {
                        for (int dy = 0; dy < DotsPerSide; ++dy)
                            for (int dx = 0; dx < DotsPerSide; ++dx)
                            {
                                float cx = size * (dx + 0.5f) / DotsPerSide, cy = size * (dy + 0.5f) / DotsPerSide;
                                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                                float cover = Mathf.Clamp01(dotR + 0.5f - d) * Dots.a;
                                c = Color.Lerp(c, new Color(Dots.r, Dots.g, Dots.b, 1f), cover);
                            }
                        if (col == size - 1 || row == size - 1) c = GridLine;
                    }
                    c.a = 1f;
                    pixels[(size - 1 - row) * size + col] = c;   // textures start at the bottom row
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
