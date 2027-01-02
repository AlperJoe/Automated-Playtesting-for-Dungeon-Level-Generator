// Part 2: the shared map format.
//
// Every tile holds a ground object and at most one thing on top of it. Both
// are indexes into the game definition's objects, or -1 for none. The later
// parts read only Levels, so they do not know whether a level came from a
// file or from a generator.

using System;
using System.Collections.Generic;
using System.Text;

namespace Playtester.Core
{
    // A random amount that a level fixes: the number an object's amount takes
    // on its tile, in place of the number rolled from the level's number
    // (Rules.RollAmounts). Slot is the amount's place in its object
    // (properties first, then placement).
    [Serializable]
    public class FixedAmount
    {
        public int Cell, Layer, Slot, Value;

        public FixedAmount Clone() => (FixedAmount)MemberwiseClone();
    }

    [Serializable]
    public class Level
    {
        public int Width;
        public int Height;
        public int[] Ground = new int[0];   // Width * Height, row by row
        public int[] Thing = new int[0];    // Width * Height, row by row

        // The amounts this level fixes. A generated level fixes none, so every
        // random amount is rolled from the level's number. The guided change
        // loop (ChangeLoop) fixes them all before it changes a level, so a
        // monster keeps its damage when it moves and a damage it changes
        // stays changed.
        public List<FixedAmount> Amounts = new List<FixedAmount>();

        public bool Empty => Width <= 0 || Height <= 0;
        public int Cell(int x, int y) => y * Width + x;
        public bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        public void Resize(int w, int h)
        {
            Width = w;
            Height = h;
            int n = Math.Max(0, w) * Math.Max(0, h);
            Ground = new int[n];
            Thing = new int[n];
            Amounts.Clear();
            for (int i = 0; i < n; ++i)
            {
                Ground[i] = -1;
                Thing[i] = -1;
            }
        }

        // Tiles where this object is the ground or the thing.
        public int Count(int obj)
        {
            if (obj < 0) return 0;
            int n = 0;
            for (int i = 0; i < Ground.Length; ++i)
                n += (Ground[i] == obj ? 1 : 0) + (Thing[i] == obj ? 1 : 0);
            return n;
        }

        // First tile with this object, or -1.
        public int Find(int obj)
        {
            if (obj < 0) return -1;
            for (int i = 0; i < Ground.Length; ++i)
                if (Ground[i] == obj || Thing[i] == obj) return i;
            return -1;
        }

        // A copy (C++ copies levels by value).
        public Level Clone()
        {
            return new Level
            {
                Width = Width,
                Height = Height,
                Ground = (int[])Ground.Clone(),
                Thing = (int[])Thing.Clone(),
                Amounts = Amounts.ConvertAll(a => a.Clone()),
            };
        }

        // The fixed amount of the thing on `cell` at its place `slot`, or null.
        public FixedAmount AmountAt(int cell, int layer, int slot) =>
            Amounts.Find(a => a.Cell == cell && a.Layer == layer && a.Slot == slot);

        // Moves the thing on `from` to the empty tile `to`, with the amounts
        // it fixes.
        public void MoveThing(int from, int to)
        {
            Thing[to] = Thing[from];
            Thing[from] = -1;
            foreach (FixedAmount a in Amounts)
                if (a.Cell == from && a.Layer == 1) a.Cell = to;
        }

        // One character per tile: the thing's symbol, else the ground's
        // symbol, else '-'. Each row ends with '\n'.
        public string ToText(GameDefinition game)
        {
            var text = new StringBuilder();
            for (int y = 0; y < Height; ++y)
            {
                for (int x = 0; x < Width; ++x)
                {
                    int i = Cell(x, y);
                    char c = '-';
                    if (Ground[i] >= 0 && game.Objects[Ground[i]].Symbol != '\0')
                        c = game.Objects[Ground[i]].Symbol;
                    if (Thing[i] >= 0 && game.Objects[Thing[i]].Symbol != '\0')
                        c = game.Objects[Thing[i]].Symbol;
                    text.Append(c);
                }
                text.Append('\n');
            }
            return text.ToString();
        }
    }

    // Part 2: where levels come from. The generator is one source; tests use
    // fake sources, so the generation loop can be tested without LevelScript.
    public interface ILevelSource
    {
        Level Generate(GameDefinition game, ulong seed);
    }
}
