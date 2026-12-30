using System;

namespace WebsiteMOTD.Arcade
{
    /// <summary>
    /// The claw over the heap of toys. It goes where the stick is pushed, and down when the button is. Then it does the
    /// rest by itself, and whether it holds what it has grabbed depends on how well it came down on it, and on luck.
    /// All lengths are whole millimetres.
    /// </summary>
    internal sealed class ClawMachine : Machine
    {
        public enum Phase { Ready, Down, Shut, Up, Home, Open }

        // How far the claw can go: from the front to the back, and to the right from the middle
        private const int FrontMost = 120, BackMost = 1185, SideMost = 585;
        private const int Speed = 4, DownSpeed = 6, UpSpeed = 5, HomeSpeed = 5;
        /// <summary>The middle of the hub hangs so far under the carriage when it is all the way up.</summary>
        public const int Rest = 150;
        /// <summary>And the carriage so high over what the toys lie on.</summary>
        public const int CarriageUp = 905;
        /// <summary>The hub's middle over the top of the toy it sits on.</summary>
        private const int Over = 52, Lowest = 180;
        private const int Few = 5;              // of the toys left: somebody fills it up again
        private const int Reach = 78, ShutSteps = 34, OpenSteps = 40;

        private static readonly int HoleBack = Whole(CinemaPlan.ClawHoleX - CinemaPlan.ClawFront), HoleRight = Whole(CinemaPlan.ClawFrom + (CinemaPlan.ClawTo - CinemaPlan.ClawFrom) / 2f - CinemaPlan.ClawHoleZ);

        public ClawMachine(int seed) : base(seed)
        {
            Back = HoleBack;
            Right = HoleRight;
            Rope = Rest;
        }

        public override string Name => "THE GLOVE SAVE";
        public override int Hum => Now == Phase.Ready ? moves ? 74 : 0 : Now == Phase.Down ? 58 : Now == Phase.Up ? 66 : Now == Phase.Home ? 74 : 0;

        public Phase Now { get; private set; } = Phase.Ready;
        /// <summary>It is about something, and will bring it to an end without anybody.</summary>
        public bool IsBusy => Now != Phase.Ready || falling >= 0;
        /// <summary>Where the claw is, from the front of the machine and from its middle.</summary>
        public int Back { get; private set; }
        public int Right { get; private set; }
        /// <summary>From the carriage down to the middle of the hub.</summary>
        public int Rope { get; private set; }
        /// <summary>How far its fingers are shut, 0 to 256.</summary>
        public int Grip { get; private set; }
        /// <summary>Whether they shut around something.</summary>
        public bool IsFull { get; private set; }
        public Pile Pile { get; private set; } = new Pile();
        /// <summary>Which of the toys it has, or -1.</summary>
        public int Holds => Pile.Lifted;
        /// <summary>How many toys have come out, and what kind the last one was.</summary>
        public int Wins { get; private set; }
        public int Won { get; private set; } = -1;
        /// <summary>How often it was filled up.</summary>
        public int Fills { get; private set; }

        private bool moves, slips;
        private int steps, depth, slipAt, falling = -1, fallen;

        private static int Whole(float metres) => (int)Math.Round(metres * 1000f);

        private void Turn(Phase to)
        {
            Now = to;
            steps = 0;
        }

        protected override void Next()
        {
            steps++;
            // One that falls through the hole is out when it has got to the bottom.
            if (falling >= 0 && ++fallen > 32)
            {
                Won = Pile.Toys[falling].Kind;
                Wins++;
                falling = -1;
            }
            switch (Now)
            {
                case Phase.Ready:
                    int right = (Down(Keys.Right) ? Speed : 0) - (Down(Keys.Left) ? Speed : 0), back = (Down(Keys.Up) ? Speed : 0) - (Down(Keys.Down) ? Speed : 0);
                    int wasRight = Right, wasBack = Back;
                    Right = Math.Max(-SideMost, Math.Min(SideMost, Right + right));
                    Back = Math.Max(FrontMost, Math.Min(BackMost, Back + back));
                    moves = Right != wasRight || Back != wasBack;
                    if (!Pressed(Keys.Fire) || steps < 20) break;
                    depth = Landing();
                    Turn(Phase.Down);
                    Say("drop");
                    break;
                case Phase.Down:
                    Rope = Math.Min(depth, Rope + DownSpeed);
                    if (Rope < depth) break;
                    IsFull = Under() >= 0;
                    Turn(Phase.Shut);
                    Say("grab");
                    break;
                case Phase.Shut:
                    Grip = Math.Min(256, steps * 256 / ShutSteps);
                    if (steps < ShutSteps + 6) break;
                    Catch();
                    Turn(Phase.Up);
                    break;
                case Phase.Up:
                    Rope = Math.Max(Rest, Rope - UpSpeed);
                    if (Holds >= 0 && slips && Rope <= slipAt) LetSlip();
                    if (Rope == Rest) Turn(Phase.Home);
                    break;
                case Phase.Home:
                    Right += Math.Max(-HomeSpeed, Math.Min(HomeSpeed, HoleRight - Right));
                    Back += Math.Max(-HomeSpeed, Math.Min(HomeSpeed, HoleBack - Back));
                    if (Holds >= 0 && slips && slipAt < Rest && steps > Rest - slipAt) LetSlip();
                    if (Right != HoleRight || Back != HoleBack || steps < 20) break;
                    Turn(Phase.Open);
                    if (Holds >= 0) Let();
                    break;
                case Phase.Open:
                    Grip = Math.Max(0, 256 - steps * 256 / 14);
                    if (steps < OpenSteps) break;
                    if (Pile.Left() < Few)
                    {
                        Pile = new Pile();
                        Fills++;
                    }
                    Turn(Phase.Ready);
                    break;
            }
        }

        private int Away(int toy)
        {
            int across = Pile.Toys[toy].Right - Right, along = Pile.Toys[toy].Back - Back;
            return (int)Math.Sqrt(across * across + along * along);
        }

        /// <summary>The toy right under the claw: of those within reach the one that lies highest.</summary>
        private int Under()
        {
            int best = -1, highest = 0;
            for (int i = 0; i < Pile.Toys.Length; i++)
            {
                if (Pile.Toys[i].Out) continue;
                int away = Away(i);
                if (away > Reach) continue;
                int top = Pile.Toys[i].Top - away / 2;
                if (top > highest) { highest = top; best = i; }
            }
            return best;
        }

        /// <summary>How far the rope has to come down.</summary>
        private int Landing()
        {
            int under = Under(), up = Lowest;
            if (under >= 0) up = Math.Max(up, Pile.Toys[under].Top + Over);
            else
                // On the shoulders of those around
                for (int i = 0; i < Pile.Toys.Length; i++)
                    if (!Pile.Toys[i].Out && Away(i) < 130) up = Math.Max(up, Pile.Toys[i].Top + Over - 40);
            return CarriageUp - up;
        }

        private void Catch()
        {
            int under = Under();
            if (under < 0) return;
            // Right over its middle it holds in three of four times, at the edge hardly ever.
            int away = Away(under), chance = 78 - away * 62 / Reach;
            Pile.Lift(under);
            slips = Lot(100) >= chance;
            if (!slips) return;
            // On the way up, or worse, on the way home
            slipAt = Lot(5) < 3 ? Rest + 30 + Lot(Math.Max(1, Rope - Rest - 60)) : Rest - 20 - Lot(90);
        }

        private void LetSlip()
        {
            if (!Pile.IsHole(Right, Back)) Say("slip");
            IsFull = false;
            Let();
        }

        /// <summary>It falls back among the others, or, with some luck also when it slips, through the hole.</summary>
        private void Let()
        {
            int toy = Holds;
            if (!Pile.Drop(Right, Back, Lot(360), Lot(60) - 30)) return;
            falling = toy;
            fallen = 0;
            Say("win");
        }

        // ---- for tests ----

        /// <summary>What somebody would press who has a good eye.</summary>
        public static Keys Robot(ClawMachine it, int aim, int off)
        {
            if (it.Now != Phase.Ready) return Keys.None;
            for (int i = 0; i < Pile.Count && it.Pile.Toys[aim % Pile.Count].Out; i++) aim++;
            int right = it.Pile.Toys[aim % Pile.Count].Right + off, back = it.Pile.Toys[aim % Pile.Count].Back;
            var keys = Keys.None;
            if (it.Right < right - 3) keys |= Keys.Right;
            else if (it.Right > right + 3) keys |= Keys.Left;
            if (it.Back < back - 3) keys |= Keys.Up;
            else if (it.Back > back + 3) keys |= Keys.Down;
            return keys == Keys.None || it.steps > 400 ? Keys.Fire : keys;
        }
    }
}
