// Part 2, file source: reads a level drawn as text. Each character is an
// object's symbol from the game definition. A Thing's tile gets the
// definition's default ground under it.

using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Playtester.Core
{
    public class LevelLoad
    {
        public Level Level = new Level();
        public string Error = "";          // empty when the level was read
        public bool Ok => string.IsNullOrEmpty(Error);
    }

    public static class LevelFile
    {
        public static LevelLoad Parse(GameDefinition game, string text)
        {
            var output = new LevelLoad();

            // Rows of the file. '\r' is dropped, because Git on Windows may add it.
            var rows = new List<string>();
            var row = new StringBuilder();
            foreach (char c in (text ?? "") + "\n")
            {
                if (c == '\r') continue;
                if (c == '\n')
                {
                    if (row.Length > 0) rows.Add(row.ToString());
                    row.Clear();
                }
                else
                {
                    row.Append(c);
                }
            }
            if (rows.Count == 0)
            {
                output.Error = "The file has no rows.";
                return output;
            }

            int width = rows[0].Length;
            for (int y = 0; y < rows.Count; ++y)
                if (rows[y].Length != width)
                {
                    output.Error = "Row " + (y + 1) + " has " + rows[y].Length +
                                   " characters, but row 1 has " + width + ".";
                    return output;
                }

            int ground = game.DefaultGround();
            output.Level.Resize(width, rows.Count);
            for (int y = 0; y < output.Level.Height; ++y)
            {
                for (int x = 0; x < width; ++x)
                {
                    char c = rows[y][x];
                    int obj = game.ObjectBySymbol(c);
                    if (obj < 0)
                    {
                        output.Error = "Row " + (y + 1) + ", column " + (x + 1) +
                                       ": unknown symbol '" + c + "'.";
                        return output;
                    }
                    int i = output.Level.Cell(x, y);
                    if (game.Objects[obj].Layer == Layer.Ground)
                    {
                        output.Level.Ground[i] = obj;
                    }
                    else
                    {
                        output.Level.Ground[i] = ground;
                        output.Level.Thing[i] = obj;
                    }
                }
            }
            return output;
        }

        public static LevelLoad Load(GameDefinition game, string path)
        {
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (System.Exception)
            {
                return new LevelLoad { Error = "Cannot open " + path + "." };
            }
            return Parse(game, text);
        }
    }
}
