using System;

namespace WebsiteMOTD.Arcade
{
    /// <summary>
    /// The toys in the claw machine: where each of them lies and on what, and where it rolls to when it is dropped.
    /// They were poured in one after the other, always in the same way, and the model has them as they came to rest then.
    /// Seen from the front, all lengths are whole millimetres.
    /// </summary>
    internal sealed class Pile
    {
        public const int Count = 68, Kinds = 5;

        // As far as the middle of a toy can be from the middle to the sides, and from the glass in front to the wall behind
        private const int Side = 612, Front = 98, Rear = 1202;
        private const int Glass = 60;           // from the hole's walls to the middle of a toy that leans on them
        private const int Step = 12, Slides = 4;                // it rolls on so far at a time, if it gets so much lower by that

        private static readonly int HoleRight = Whole((CinemaPlan.ClawFrom + CinemaPlan.ClawTo) / 2f - CinemaPlan.ClawHoleZ), HoleBack = Whole(CinemaPlan.ClawHoleX - CinemaPlan.ClawFront), HoleHalf = Whole(CinemaPlan.ClawHoleHalf);

        public struct Toy
        {
            public int Kind, Size;              // how large, in percent
            public int Right, Back, Up;         // the middle of it, and how high over the floor its lowest point is
            public int Hit;                     // how high that was where it came down, before it rolled on
            public int Turn, Tip, Roll;         // degrees
            public bool Lies;                   // on its back or on its face
            public bool Out;                    // somebody has won it
            public int Moved;                   // how many times it has come to lie somewhere else

            public int Tall => (Lies ? 105 : 165) * Size / 100;
            public int Top => Up + Tall;
            /// <summary>What is round about it, and leans on others.</summary>
            public int Round => (Lies ? 52 : 56) * Size / 100;
        }

        private static Toy[] poured;

        public readonly Toy[] Toys;
        /// <summary>The one that isn't among them, because the claw has it. -1: none.</summary>
        public int Lifted = -1;

        public Pile() => Toys = (Toy[])(poured ??= Pour()).Clone();

        private Pile(Toy[] toys) => Toys = toys;

        private static int Whole(float metres) => (int)Math.Round(metres * 1000f);

        private static Toy[] Pour()
        {
            var toys = new Toy[Count];
            for (int i = 0; i < Count; i++) toys[i].Out = true;
            var pile = new Pile(toys);
            for (int i = 0; i < Count; i++)
            {
                bool lies = Odds(i, 1) < 46;
                int across = Odds(i, 2) - 50, far = 100 - Odds(i, 3) * Odds(i, 4) / 100;
                toys[i] = new Toy
                {
                    Kind = (i + i / Kinds * 2) % Kinds, Size = 93 + Odds(i, 5) * 15 / 100, Lies = lies,
                    // Most of them look out to the front.
                    Turn = (Odds(i, 6) - 50) * (lies ? 160 : 90) / 100, Tip = lies ? 74 + Odds(i, 7) / 5 : Odds(i, 7) / 8, Roll = lies ? (Odds(i, 8) - 50) * 4 / 5 : (Odds(i, 8) - 50) / 5,
                    Right = across * Side * 2 / 100, Back = Front + (Rear - Front) * far / 100,
                };
                pile.Rest(i);
            }
            return toys;
        }

        /// <summary>From 0 to 99, always the same for the same two numbers.</summary>
        private static int Odds(int x, int y)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + 977u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)((h ^ (h >> 16)) % 100u);
            }
        }

        private static bool Fits(int right, int back) => Math.Abs(right) <= Side && back >= Front && back <= Rear && (right >= HoleRight + HoleHalf + Glass || back >= HoleBack + HoleHalf + Glass);

        /// <summary>Whether what falls here falls out.</summary>
        public static bool IsHole(int right, int back) => Math.Abs(right - HoleRight) < HoleHalf && Math.Abs(back - HoleBack) < HoleHalf;

        /// <summary>How high it would lie at this place, on the floor or on others.</summary>
        private int Bed(int i, int right, int back)
        {
            int up = 0;
            for (int k = 0; k < Toys.Length; k++)
            {
                if (k == i || k == Lifted || Toys[k].Out) continue;
                int across = Toys[k].Right - right, along = Toys[k].Back - back, touch = Toys[k].Round + Toys[i].Round, away = across * across + along * along;
                // Two balls, one on the shoulder of the other. Toys are soft, and sink in a little.
                if (away < touch * touch) up = Math.Max(up, Toys[k].Top - touch - 8 + (int)Math.Sqrt(touch * touch - away));
            }
            return up;
        }

        /// <summary>Lets it down where it is. It rolls on to where it can't get any lower.</summary>
        private void Rest(int i)
        {
            ref var toy = ref Toys[i];
            int right = Math.Max(-Side, Math.Min(Side, toy.Right)), back = Math.Max(Front, Math.Min(Rear, toy.Back));
            if (!Fits(right, back))
            {
                // Off the edge of the hole, to the nearer side
                int over = HoleRight + HoleHalf + Glass, behind = HoleBack + HoleHalf + Glass;
                if (over - right < behind - back) right = over;
                else back = behind;
            }
            int up = Bed(i, right, back);
            toy.Hit = up;
            for (int turn = 0; turn < 60; turn++)
            {
                int toRight = right, toBack = back, lowest = up - Slides;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0 || !Fits(right + dx * Step, back + dz * Step)) continue;
                        int there = Bed(i, right + dx * Step, back + dz * Step);
                        if (there >= lowest) continue;
                        lowest = there;
                        toRight = right + dx * Step;
                        toBack = back + dz * Step;
                    }
                if (toRight == right && toBack == back) break;
                right = toRight;
                back = toBack;
                up = lowest;
            }
            toy.Right = right;
            toy.Back = back;
            toy.Up = up;
        }

        /// <summary>The claw takes one away. What has lain on it comes down.</summary>
        public void Lift(int i)
        {
            Lifted = i;
            bool changed = true;
            for (int pass = 0; pass < 4 && changed; pass++)
            {
                changed = false;
                for (int k = 0; k < Toys.Length; k++)
                {
                    if (k == i || Toys[k].Out || Toys[k].Up == 0 || Toys[k].Up - Bed(k, Toys[k].Right, Toys[k].Back) < 18) continue;
                    Rest(k);
                    Toys[k].Moved++;
                    changed = true;
                }
            }
        }

        /// <summary>The claw has lost it over this place. Returns whether it is out.</summary>
        public bool Drop(int right, int back, int turn, int roll)
        {
            ref var toy = ref Toys[Lifted];
            int i = Lifted;
            Lifted = -1;
            toy.Moved++;
            if (IsHole(right, back))
            {
                toy.Out = true;
                return true;
            }
            toy.Lies = true;
            toy.Tip = 84;
            toy.Turn = turn;
            toy.Roll = roll;
            toy.Right = right;
            toy.Back = back;
            Rest(i);
            return false;
        }

        public int Left()
        {
            int left = 0;
            foreach (var toy in Toys) if (!toy.Out) left++;
            return left;
        }

        /// <summary>Where the model of it begins, between its feet, in metres: to the right, to the back, and up.</summary>
        public static (float Right, float Back, float Up) Feet(in Toy toy)
        {
            const float degree = (float)Math.PI / 180f;
            float size = toy.Size / 100f, down = 0.075f * size;
            float turnSine = (float)Math.Sin(toy.Turn * degree), turnCosine = (float)Math.Cos(toy.Turn * degree), tipSine = (float)Math.Sin(toy.Tip * degree), tipCosine = (float)Math.Cos(toy.Tip * degree), rollSine = (float)Math.Sin(toy.Roll * degree), rollCosine = (float)Math.Cos(toy.Roll * degree);
            return (toy.Right / 1000f + (tipSine * rollCosine * turnSine - rollSine * turnCosine) * down, toy.Back / 1000f - (tipSine * rollCosine * turnCosine + rollSine * turnSine) * down,
                toy.Up / 1000f + (toy.Lies ? 0.0525f * size - tipCosine * rollCosine * down : 0f));
        }
    }
}
