// Part 1: a game as pure data. This file holds the kinds of things in a game
// (ObjectDef), how they look and what they do, and the stats the main
// character carries.
//
// The C++ type is called Object. In C# that name clashes with System.Object
// and UnityEngine.Object, so here it is ObjectDef.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    public enum Shape
    {
        Fill,       // fills the whole tile (ground)
        Circle,
        Diamond,
        Triangle,
        Square,
        None,       // not drawn
    }

    [Serializable]
    public struct Look
    {
        public uint Color;    // 0xRRGGBB
        public Shape Shape;
        // An optional picture of the thing, by name (for example "monster").
        // The screen looks for it among the game's pictures; with no name, or
        // no picture of that name, it draws the shape in the colour as before.
        // A name holds only lower-case letters, digits, '-' and '_', so it is
        // always a safe file name.
        public string Icon;

        public Look(uint color, Shape shape)
        {
            Color = color;
            Shape = shape;
            Icon = "";
        }

        public Look(uint color, Shape shape, string icon)
        {
            Color = color;
            Shape = shape;
            Icon = icon ?? "";
        }

        public bool HasIcon => !string.IsNullOrEmpty(Icon);

        public static bool IsValidIconName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 64) return false;
            foreach (char c in name)
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_')) return false;
            return true;
        }

        public static Look Default => new Look(0x808080, Shape.Fill);
    }

    // Where an object lives on the map.
    public enum Layer
    {
        None,     // not on the map (for example the hero or the map itself)
        Ground,   // the tile itself (for example floor or wall)
        Thing,    // something standing on a tile (for example a monster)
    }

    public enum Trigger { OnEnter }   // the hero enters the object's tile

    public enum EffectKind
    {
        ChangeStat,   // stat += Sign * value of the object's parameter Param
        Remove,       // the object disappears from the map
    }

    [Serializable]
    public class Effect
    {
        public EffectKind Kind = EffectKind.Remove;
        public string Stat = "";    // ChangeStat
        public string Param = "";   // ChangeStat: id of one of the object's properties
        public int Sign = +1;       // ChangeStat: +1 adds, -1 subtracts

        public Effect Clone() => (Effect)MemberwiseClone();
    }

    [Serializable]
    public class Behavior
    {
        public Trigger Trigger = Trigger.OnEnter;
        public List<Effect> Effects = new List<Effect>();

        public Behavior() { }

        public Behavior(Trigger trigger, params Effect[] effects)
        {
            Trigger = trigger;
            Effects = new List<Effect>(effects);
        }

        public Behavior Clone()
        {
            var b = new Behavior { Trigger = Trigger };
            foreach (var e in Effects) b.Effects.Add(e.Clone());
            return b;
        }
    }

    [Serializable]
    public class ObjectDef
    {
        public string Id = "";
        public string Name = "";
        public string Description = "";   // what it does, in words, for the designer
        public string Flavor = "";        // one short line in the game's own voice (for the screen); empty shows nothing
        public Category Category = Category.Environment;
        public Layer Layer = Layer.None;
        public char Symbol = '\0';        // its character in level files, or '\0'
        public Look Look = Look.Default;

        public bool Blocks;               // blocks movement
        public bool HeroStart;            // the hero starts on this object's tile
        public bool DefaultGround;        // the ground under a Thing read from a file

        public List<Param> Properties = new List<Param>();
        public List<Behavior> Behaviors = new List<Behavior>();
        public List<Param> Placement = new List<Param>();

        // The generator tags that produce this object, qualified by their
        // tagset, for example "level.wall". Ground objects are read from the
        // generator's ground grid, Thing objects from its thing grid. When a
        // tile matches several objects, the first one in the definition wins.
        public List<string> GeneratorTags = new List<string>();

        public ObjectDef Clone()
        {
            var o = (ObjectDef)MemberwiseClone();
            o.Properties = Def.CloneParams(Properties);
            o.Placement = Def.CloneParams(Placement);
            o.Behaviors = new List<Behavior>();
            foreach (var b in Behaviors) o.Behaviors.Add(b.Clone());
            o.GeneratorTags = new List<string>(GeneratorTags);
            return o;
        }
    }

    // A counter the main character carries.
    [Serializable]
    public class Stat
    {
        public string Id = "";
        public string Label = "";
        public string StartObject = "";   // object whose property gives the start value
        public string StartParam = "";    // that property's id; empty means start at 0
        public string MaxStat = "";       // another stat that is this stat's upper limit
        public string One = "";           // the label for an amount of one ("Treasure"), when it differs

        // The label for an amount: "+1 Treasure", "+2 Treasures".
        public string LabelFor(int amount) => (amount == 1 || amount == -1) && One.Length > 0 ? One : Label;

        public Stat() { }

        public Stat(string id, string label, string startObject, string startParam, string maxStat)
        {
            Id = id;
            Label = label;
            StartObject = startObject;
            StartParam = startParam;
            MaxStat = maxStat;
        }

        public Stat Clone() => (Stat)MemberwiseClone();
    }
}
