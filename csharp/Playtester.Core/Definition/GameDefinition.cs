// Part 1: a game as pure data. This file holds the whole game and its lookups.
//
// A definition holds everything that is specific to one game: its objects,
// their values, what they do, how the generator places them, and the goal.
// The programmer writes one definition per game. Every other part of the tool
// only reads definitions, so the rest of the code has no game-specific code.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    [Serializable]
    public class GameDefinition
    {
        public string Id = "";
        public string Name = "";
        public string Description = "";
        public string Tagline = "";       // one short line for the game's card on the start screen; empty uses Description
        // One short line in the game's own voice for each part (environment,
        // main character, threat, supplement, goal), shown under the part's
        // title. A part without a line shows the names of its objects.
        public Dictionary<Category, string> PartLines = new Dictionary<Category, string>();

        public List<ObjectDef> Objects = new List<ObjectDef>();
        public List<Stat> Stats = new List<Stat>();
        public Goal Goal = new Goal();
        public Generator Generator = new Generator();

        // The kinds of player an agent can play as (Persona.cs).
        public List<Persona> Personas = new List<Persona>();

        // Axes of play a designer sets with one number from 0 to 100, each
        // made from reference personas (Spectrum.cs).
        public List<Spectrum> Spectra = new List<Spectrum>();

        // The points a designer can choose on two scales at once, and what
        // each is measured by (PlayerSquare.cs). Null when the game has none.
        public PlayerSquare Square;

        public string LevelDir = "";                          // ready-made level files, relative to the levels folder
        public List<string> LevelFiles = new List<string>();

        // ── Lookups. They return -1 or null when nothing matches. ───────────

        public int ObjectIndex(string id)
        {
            for (int i = 0; i < Objects.Count; ++i)
                if (Objects[i].Id == id) return i;
            return -1;
        }

        public int ObjectBySymbol(char symbol)
        {
            if (symbol == '\0') return -1;
            for (int i = 0; i < Objects.Count; ++i)
                if (Objects[i].Symbol == symbol && Objects[i].Layer != Layer.None) return i;
            return -1;
        }

        // C++: object(id). The name Object would clash with System.Object.
        public ObjectDef FindObject(string id)
        {
            int i = ObjectIndex(id);
            return i < 0 ? null : Objects[i];
        }

        public int StatIndex(string id)
        {
            for (int i = 0; i < Stats.Count; ++i)
                if (Stats[i].Id == id) return i;
            return -1;
        }

        public int DefaultGround()
        {
            for (int i = 0; i < Objects.Count; ++i)
                if (Objects[i].DefaultGround) return i;
            return -1;
        }

        public int HeroStartObject()
        {
            for (int i = 0; i < Objects.Count; ++i)
                if (Objects[i].HeroStart) return i;
            return -1;
        }

        public Param FindParam(string objectId, string paramId)
        {
            ObjectDef o = FindObject(objectId);
            if (o == null) return null;
            foreach (var p in o.Properties)
                if (p.Id == paramId) return p;
            foreach (var p in o.Placement)
                if (p.Id == paramId) return p;
            return null;
        }

        public Persona FindPersona(string id)
        {
            foreach (var p in Personas)
                if (p.Id == id) return p;
            return null;
        }

        public Spectrum FindSpectrum(string id)
        {
            foreach (var s in Spectra)
                if (s.Id == id) return s;
            return null;
        }

        // The personas the tool shows and plays (Persona.Active), in order.
        public List<Persona> ActivePersonas()
        {
            var active = new List<Persona>();
            foreach (var p in Personas)
                if (p.Active) active.Add(p);
            return active;
        }

        public Param CheckSetting(string checkId, string paramId)
        {
            foreach (var c in Goal.Checks)
                if (c.Id == checkId)
                    foreach (var p in c.Settings)
                        if (p.Id == paramId) return p;
            return null;
        }

        // A deep copy, so the designer's values and the programmer's
        // defaults can live side by side (C++ copies by value).
        public GameDefinition Clone()
        {
            var g = (GameDefinition)MemberwiseClone();
            g.Objects = new List<ObjectDef>();
            foreach (var o in Objects) g.Objects.Add(o.Clone());
            g.Stats = new List<Stat>();
            foreach (var s in Stats) g.Stats.Add(s.Clone());
            g.Goal = Goal.Clone();
            g.Generator = Generator.Clone();
            g.Personas = new List<Persona>();
            foreach (var p in Personas) g.Personas.Add(p.Clone());
            g.Spectra = new List<Spectrum>();
            foreach (var s in Spectra) g.Spectra.Add(s.Clone());
            g.Square = Square?.Clone();
            g.LevelFiles = new List<string>(LevelFiles);
            g.PartLines = new Dictionary<Category, string>(PartLines);
            return g;
        }
    }
}
