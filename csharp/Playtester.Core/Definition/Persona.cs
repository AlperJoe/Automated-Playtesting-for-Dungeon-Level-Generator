// Part 1: a game as pure data. This file holds the personas: the kinds of
// player an agent can play as.
//
// A persona is a weight list. Each weight says how much the persona values
// one thing that can happen in a game: a step, taking a thing (stepping on
// it so that it goes away, for example killing a monster or picking up a
// treasure), dying, winning, and each point of HP left when it wins. A game's
// score for the persona is the count of each of these times its weight, added
// up. This follows Holmgård et al. (2014), "Evolving Personas for Player
// Decision Modeling"; the weight on HP left is this tool's own.
//
// All personas use the same agent code (Agents/Agent.cs), so a new persona,
// or a mix of two, is new data and not new code. A mixed player is a mix of
// the weights in one list; an opposite persona is a negative weight.
//
// Two settings say how the persona plays, not what it wants:
//   - Risk: the damage it assumes for a monster it has not fought yet, as a
//     share of the way from the best end of the range to the worst end
//     (0 the best case, 1 the worst case). It never sees the number rolled
//     for the level, like the player.
//   - Depth: how many targets ahead it plans before the way to the win.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    // How much a persona values taking one kind of thing.
    [Serializable]
    public class ObjectWeight
    {
        public string Object = "";   // the object's id
        public double Weight;        // added each time the hero takes one

        public ObjectWeight() { }

        public ObjectWeight(string obj, double weight)
        {
            Object = obj;
            Weight = weight;
        }

        public ObjectWeight Clone() => (ObjectWeight)MemberwiseClone();
    }

    [Serializable]
    public class Persona
    {
        public string Id = "";
        public string Name = "";
        public string Description = "";   // what it wants, in words, for the designer
        public string Nickname = "";      // a character's name for the screen ("Rosa"), or empty

        // False keeps the persona in the definition but out of the tool's
        // screens: it is not played there, and it can be switched on again.
        public bool Active = true;

        public double Step;      // added for every step; it must be below 0, or the agent never ends the game
        public double Death;     // added when the game is lost
        public double Win;       // added when the game is won
        // Added for each point of HP left when the game is won (HP is the
        // stat the game's lose condition watches). It makes HP worth keeping,
        // so the agent drinks a potion near its way when it is hurt.
        public double HpLeft;
        public List<ObjectWeight> Takes = new List<ObjectWeight>();

        // What a step on a tile beside a threat that is still there is worth
        // (the two tiles share a side). Below 0 the persona keeps away from
        // monsters, like a player who fears them; 0 ignores them. It changes
        // nothing in the game itself: a MiniDungeons monster does nothing to
        // the tiles beside it.
        public double NearThreat;

        // The damage it assumes for monsters it has not fought, as a share of
        // the way from the best end of each random range to the worst end
        // (Rules.AtShare): 0 is the best case (a MiniDungeons monster hits 5),
        // 0.5 the middle, 1 the worst case (14). More than 1 assumes more
        // than the worst. It is a guess, so it never reads the numbers rolled
        // for the level. The personas on a spectrum all have the same Risk: it
        // says how a player decides under hidden information, not what it wants.
        public double Risk = 1;

        // How many targets ahead it plans: 1 is "one target, then the win",
        // 2 is "one target, a second one, then the win".
        public int Depth = 1;

        // The weight of taking one of this object, or 0.
        public double WeightOf(string objectId)
        {
            foreach (ObjectWeight w in Takes)
                if (w.Object == objectId) return w.Weight;
            return 0;
        }

        public Persona Clone()
        {
            var p = (Persona)MemberwiseClone();
            p.Takes = new List<ObjectWeight>();
            foreach (ObjectWeight w in Takes) p.Takes.Add(w.Clone());
            return p;
        }
    }
}
