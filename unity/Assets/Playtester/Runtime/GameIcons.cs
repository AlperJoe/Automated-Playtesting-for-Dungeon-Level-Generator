// The games' pictures: an object's Look can name a picture (Look.Icon, for
// example "monster"). The pictures live in
// Resources/GameIcons/<game id>/<name>.png, so the editor window and the game
// load them the same way, and a new game brings its own folder. A Look without
// a name, or a name with no picture, gives null: the caller then draws the
// shape in its colour, as for any game without pictures.

using System.Collections.Generic;
using Playtester.Core;
using UnityEngine;

namespace Playtester.Runtime
{
    public static class GameIcons
    {
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        static string Key(string gameId, Look look)
        {
            if (!look.HasIcon || !Look.IsValidIconName(look.Icon)) return null;
            if (!Look.IsValidIconName(gameId)) return null;   // a game id is a folder name too
            return gameId + "/" + look.Icon;
        }

        // The picture, or null when there is none.
        public static Texture2D Texture(string gameId, Look look)
        {
            string key = Key(gameId, look);
            if (key == null) return null;
            if (textures.TryGetValue(key, out Texture2D tex) && tex != null) return tex;
            tex = Resources.Load<Texture2D>("GameIcons/" + key);
            textures[key] = tex;
            return tex;
        }

        // The picture as a sprite one world unit wide, centred, or null.
        public static Sprite SpriteOf(string gameId, Look look)
        {
            string key = Key(gameId, look);
            if (key == null) return null;
            if (sprites.TryGetValue(key, out Sprite sprite) && sprite != null) return sprite;
            Texture2D tex = Texture(gameId, look);
            if (tex == null) return null;
            sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f),
                                               Mathf.Max(tex.width, tex.height));
            sprite.hideFlags = HideFlags.DontSave;
            sprites[key] = sprite;
            return sprite;
        }
    }
}
