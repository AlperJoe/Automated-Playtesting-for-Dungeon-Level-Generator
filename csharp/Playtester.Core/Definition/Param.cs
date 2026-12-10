// Part 1: a game as pure data. This file holds one setting, the Param.
//
// The programmer decides per value whether the designer can see it
// (Visible) and change it (Editable). The tool itself fixes nothing.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    public enum ParamType
    {
        Number,   // one number
        Amount,   // a fixed number or a random range; the designer can switch
        Choice,   // one of a list of options (Value is the option's index)
        Toggle,   // on or off (Value is 0 or 1)
    }

    [Serializable]
    public class Param
    {
        public string Id = "";
        public string Label = "";
        public string Help = "";
        public ParamType Type = ParamType.Number;

        public int Value;                 // Number, Choice, Toggle; Amount when fixed
        public bool Random;               // Amount: true means the range Lo..Hi
        public int Lo, Hi;                // Amount: the random range
        public int Min = 0, Max = 100;    // limits for the designer's controls
        public List<string> Options = new List<string>();   // Choice
        public List<string> OptionHelp = new List<string>(); // Choice: one short line per option, or empty

        public bool Visible = true;       // the designer can see it
        public bool Editable = true;      // the designer can change it
        // A detail of its rule. The tool shows it small, under the rule's main
        // values, and the rule uses its value whether or not the designer
        // ever changes it (the coward's HP in Monsters for a monster killer).
        public bool Quiet;

        // The generator parameter this value sets, or empty. A Number, Choice
        // or Toggle sets GeneratorParam. An Amount sets "<name>_min" and
        // "<name>_max" (both equal when it is fixed).
        public string GeneratorParam = "";

        // A deep copy. C++ copies definitions by value; in C# the tool asks
        // for a copy, for example to keep the programmer's defaults.
        public Param Clone()
        {
            var p = (Param)MemberwiseClone();
            p.Options = new List<string>(Options);
            p.OptionHelp = new List<string>(OptionHelp);
            return p;
        }
    }
}
