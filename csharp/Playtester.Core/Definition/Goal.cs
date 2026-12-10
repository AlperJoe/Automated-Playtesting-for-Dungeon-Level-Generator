// Part 1: a game as pure data. This file holds the goal (when the game ends
// and how levels are checked) and the generator settings.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    public enum ConditionKind
    {
        OnObject,     // the hero stands on a tile with this object
        StatAtMost,   // stat <= Value
        StatAtLeast,  // stat >= Value
    }

    [Serializable]
    public class Condition
    {
        public ConditionKind Kind = ConditionKind.OnObject;
        public string Object = "";
        public string Stat = "";
        public int Value;
        public string Label = "";

        public Condition() { }

        public Condition(ConditionKind kind, string obj, string stat, int value, string label)
        {
            Kind = kind;
            Object = obj;
            Stat = stat;
            Value = value;
            Label = label;
        }

        public Condition Clone() => (Condition)MemberwiseClone();
    }

    public enum CheckKind
    {
        Connectivity,   // every Thing can be reached from the hero's start
        Distance,       // shortest path from start to the win object, at least "min"
        ThreatsOnWay,   // Threat objects that must be stepped on to win, in min..max
        Survival,       // the hero can reach a win alive (the solver); setting "random": see Checks.SurvivalModes
        SpectrumEnds,   // the two ends of a spectrum play the level (agents): the end at 100 wins with
                        // its TopMeasure from "min" to "max", the end at 0 wins with its BottomMeasure
                        // at least (or, with BottomAtMost, at most) "keep" (see Checks.SpectrumEnds)
        Cases,          // the hero lives or dies as asked with the best, average and worst case
                        // (settings "best", "average", "worst": 0 any, 1 lives, 2 dies)
    }

    [Serializable]
    public class Check
    {
        public string Id = "";
        public string Label = "";
        public string Help = "";
        public string Hint = "";               // what to change when it fails
        public CheckKind Kind = CheckKind.Connectivity;
        public List<Param> Settings = new List<Param>();   // "enabled" and the check's limits
        // The check plays agents, so it is slower than the others. The
        // generation loop runs it only on a level that passed every other
        // check (Checks.RunChecks with fast).
        public bool NeedsAgents;
        public string Spectrum = "";          // SpectrumEnds: the spectrum whose two ends play
        // SpectrumEnds: what each end is measured by (named measures, see
        // Measures), and the words for its number, "one|many".
        public string TopMeasure = "", TopUnit = "";
        public string BottomMeasure = "", BottomUnit = "";
        public bool BottomAtMost;             // the end at 0 must stay at or under "keep", not reach it
        // A check the programmer keeps always on is a rule of the game, not a
        // choice. The tool lists it with this object's rules (for example
        // "Everything reachable" with the map). Empty lists it with the goal.
        public string RuleOf = "";

        public Check Clone()
        {
            var c = (Check)MemberwiseClone();
            c.Settings = Def.CloneParams(Settings);
            return c;
        }
    }

    [Serializable]
    public class Goal
    {
        public List<Condition> Win = new List<Condition>();
        public List<Condition> Lose = new List<Condition>();
        public List<Check> Checks = new List<Check>();

        public Goal Clone()
        {
            var g = new Goal();
            foreach (var c in Win) g.Win.Add(c.Clone());
            foreach (var c in Lose) g.Lose.Add(c.Clone());
            foreach (var c in Checks) g.Checks.Add(c.Clone());
            return g;
        }
    }

    [Serializable]
    public class Generator
    {
        public string Script = "";              // LevelScript file, relative to the scripts folder
        public string GroundGrid = "level";     // the script's grid for Ground objects
        public string ThingGrid = "entities";   // the script's grid for Thing objects
        public Param TryLimit = new Param();    // how many seeds the generation loop tries

        public Generator Clone()
        {
            var g = (Generator)MemberwiseClone();
            g.TryLimit = TryLimit.Clone();
            return g;
        }
    }
}
