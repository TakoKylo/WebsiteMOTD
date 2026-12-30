using System;
using System.Collections.Generic;

namespace WebsiteMOTD.Arcade
{
    [Flags]
    internal enum Keys
    {
        None = 0, Left = 1, Right = 2, Up = 4, Down = 8, Fire = 16,
    }

    /// <summary>
    /// Something in the arcade that is played with keys. It goes in steps, sixty a second, and what it does depends on
    /// nothing but the number it was begun with and the keys that were held in each step. So everybody sees the same,
    /// when only the keys go over the network, and the server plays along to know how it ends. That is why it counts in
    /// whole numbers: these come out the same on every computer.
    /// </summary>
    internal abstract class Machine
    {
        public const int StepsASecond = 60;

        /// <summary>What there is to be heard since it was last asked.</summary>
        public readonly List<string> Heard = new List<string>();

        protected int Clock;            // how many steps there were
        protected Keys Held, Before;
        private uint chance;

        protected Machine(int seed) => chance = (uint)seed * 2654435761u + 88172645u | 1u;

        public abstract string Name { get; }
        /// <summary>What hums all the time, as a tone: a motor. 0: nothing does.</summary>
        public virtual int Hum => 0;
        /// <summary>The keys of the last step.</summary>
        public Keys Keys => Held;

        protected bool Pressed(Keys key) => (Held & key) != 0 && (Before & key) == 0;
        protected bool Down(Keys key) => (Held & key) != 0;

        /// <summary>A whole number from 0 up to one less than this.</summary>
        protected int Lot(int below)
        {
            chance ^= chance << 13;
            chance ^= chance >> 17;
            chance ^= chance << 5;
            return (int)(chance % (uint)below);
        }

        protected void Say(string sound)
        {
            if (Heard.Count < 12) Heard.Add(sound);
        }

        public void Step(Keys held)
        {
            Before = Held;
            Held = held;
            Clock++;
            Next();
        }

        protected abstract void Next();
    }
}
