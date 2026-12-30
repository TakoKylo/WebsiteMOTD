using System;

namespace WebsiteMOTD.Arcade
{
    /// <summary>
    /// The foosball table seen from above: a ball, eight rods with men on them, four walls and two goals. x goes along the
    /// table, from the goal of side 0 to that of side 1, and y across it, from where side 0 stands to where side 1 does.
    /// Metres and seconds.
    ///
    /// A player has one hand for all rods of their side, as with a mouse there is only one: pushed away, all their men
    /// go across, each rod as far as it can. What a hand can't do in time the men do by themselves: only those close to
    /// the ball kick, and those in the way of a shot from behind lift their feet.
    /// </summary>
    internal sealed class FoosTable
    {
        public const float HalfX = CinemaPlan.FoosHalfLong, HalfY = CinemaPlan.FoosHalfWide, Goal = CinemaPlan.FoosGoal, BallR = CinemaPlan.FoosBall;
        public const float RodUp = CinemaPlan.FoosRodUp, Leg = CinemaPlan.FoosLeg, Pitch = HalfX / 4f;
        public const int Rods = 8;
        /// <summary>Half a foot along the table.</summary>
        public const float FootThick = 0.010f;
        public const float Fastest = 5.2f, MostTilt = 1.25f;
        private const float StepSeconds = 1f / 240f;
        private const float OffWall = 0.72f, OffFoot = 0.5f;        // how much of its speed it keeps
        private const float Drag = 0.16f, Roll = 0.13f;             // what slows it down: a share each second, and metres a second each second
        private const float Handiest = 2.6f, Wrist = 34f;           // how fast a rod can be pushed (metres a second) and turned (radians a second)
        private const float Up = 1.3f, Back = -0.95f, Through = 1.15f;      // angles: feet out of the way, before a kick, after it
        private const float WindSpeed = 42f, KickSpeed = 25f, ReturnSpeed = 9f, LiftSpeed = 30f;
        private const float KickReach = 0.125f;     // of the rod's middle, for a kick to be meant for it

        private static readonly int[] sides = { 0, 0, 1, 0, 1, 0, 1, 1 }, men = { 1, 2, 3, 5, 5, 3, 2, 1 };
        private static readonly float[] between = { 0f, 0.36f, 0.24f, 0.155f, 0.155f, 0.24f, 0.36f, 0f };

        /// <summary>Whose rod it is, how many men are on it, how far apart, and where it runs across.</summary>
        public static int SideOf(int rod) => sides[rod];
        public static int MenOn(int rod) => men[rod];
        public static float RodX(int rod) => (rod - 3.5f) * Pitch;
        /// <summary>1 if this side plays towards larger x.</summary>
        public static int Way(int side) => side == 0 ? 1 : -1;
        /// <summary>How far a rod can be pushed from its middle, each way. The goalkeeper stays before the goal.</summary>
        public static float Range(int rod) => men[rod] == 1 ? Goal + 0.005f : HalfY - 0.04f - between[rod] * (men[rod] - 1) / 2f;
        /// <summary>Where a man stands on a rod that isn't pushed.</summary>
        public static float ManY(int rod, int man) => (man - (men[rod] - 1) / 2f) * between[rod];
        /// <summary>Half a foot across the table, without its round ends. A goalkeeper has pads on.</summary>
        public static float FootWide(int rod) => men[rod] == 1 ? 0.028f : 0.014f;
        /// <summary>Whether a rod is one of the back two of its side: the goalkeeper's and the one before it.</summary>
        public static bool IsDefence(int rod) => rod < 2 || rod > 5;

        public struct Disc
        {
            public float X, Y, SpeedX, SpeedY;
            public float Speed => (float)Math.Sqrt(SpeedX * SpeedX + SpeedY * SpeedY);
        }

        /// <summary>One rod: how far it is pushed, how it is turned (0: the men stand, more: their feet are up in front), and how fast both change.</summary>
        public struct Rod
        {
            public float Slide, Angle, SlideSpeed, Turn;
            internal int Swing;         // 0: none, 1: back, 2: kick, 3: down again
            internal bool Lifted;
        }

        /// <summary>What somebody wants the rods to do: where the hand is (-1 to 1, 1 is at y's end) and how far the wrist is turned.</summary>
        public struct Hand
        {
            public float Across, Tilt;
        }

        public Disc Ball;
        public readonly Rod[] All = new Rod[Rods];
        /// <summary>How the ball is turned, as how far it has rolled along both ways.</summary>
        public float RolledX, RolledY;
        /// <summary>Into whose goal it has gone, or -1. It stays there until <see cref="Serve"/>.</summary>
        public int InGoal { get; private set; } = -1;
        /// <summary>There is no ball, and only the rods move.</summary>
        public bool Lies = true;
        /// <summary>The hardest blow of each kind since it was last asked, in metres a second.</summary>
        public float OnFoot, OnWall;
        /// <summary>The side that touched it last, and the rod that has touched it since it was last asked (-1: none).</summary>
        public int Last, Touched = -1;

        private float left, still;

        /// <summary>It comes in through the hole in the middle of one long side and rolls over to the other, a little towards one goal.</summary>
        public void Serve(int side, int chance)
        {
            var random = new Random(chance);
            int from = random.Next(2) == 0 ? -1 : 1;
            Ball = new Disc { X = -Way(side) * 0.012f, Y = from * (HalfY - BallR - 0.002f), SpeedX = -Way(side) * (0.015f + 0.035f * (float)random.NextDouble()), SpeedY = -from * (0.62f + 0.22f * (float)random.NextDouble()) };
            InGoal = -1;
            Last = side;
            still = 0f;
        }

        public void PutBall(Disc ball)
        {
            Ball = ball;
            InGoal = -1;
        }

        /// <summary>It has gone into a goal.</summary>
        public void Sink(int into)
        {
            Ball.SpeedX = Ball.SpeedY = 0f;
            InGoal = into;
        }

        private static float Clamp(float v, float from, float to) => v < from ? from : v > to ? to : v;

        private static float Towards(float v, float to, float most) => Math.Abs(to - v) <= most ? to : v + Math.Sign(to - v) * most;

        /// <summary>A kick with all rods of a hand that can reach the ball, or else the one that is closest.</summary>
        public void Kick(bool[] rods)
        {
            int close = -1;
            for (int i = 0; i < Rods; i++) if (rods[i] && (close < 0 || Math.Abs(Ball.X - RodX(i)) < Math.Abs(Ball.X - RodX(close)))) close = i;
            for (int i = 0; i < Rods; i++)
            {
                if (!rods[i] || i != close && Math.Abs(Ball.X - RodX(i)) > KickReach) continue;
                ref var rod = ref All[i];
                if (rod.Swing == 1 || rod.Swing == 2) continue;
                // With the ball already in front there is no need to swing back first
                rod.Swing = (Ball.X - RodX(i)) * Way(sides[i]) > BallR + 0.004f + Math.Max(0f, Leg * (float)Math.Sin(rod.Angle)) ? 2 : 1;
            }
        }

        /// <summary>On by so much time.</summary>
        /// <param name="hands">For each rod what its player wants, see <see cref="Hand"/>.</param>
        /// <param name="drives">Rods that go where the hand wants. The others are put where they are by somebody else.</param>
        /// <param name="counts">Rods the ball bounces off.</param>
        public void Go(float seconds, Hand[] hands, bool[] drives, bool[] counts)
        {
            left = Math.Min(left + seconds, 0.1f);
            while (left >= StepSeconds)
            {
                left -= StepSeconds;
                for (int i = 0; i < Rods; i++)
                {
                    var before = All[i];
                    if (drives[i]) Drive(i, hands[i]);
                    if (Lies || !counts[i] || InGoal >= 0) continue;
                    if (Hit(i)) continue;
                    // Between a foot and a wall there is no room for the ball: the hand has to give way
                    before.SlideSpeed = before.Turn = 0f;
                    before.Swing = 0;
                    All[i] = before;
                }
                if (!Lies) RollOn();
            }
        }

        private void Drive(int i, Hand hand)
        {
            ref var rod = ref All[i];
            float range = Range(i), slide = Towards(rod.Slide, Clamp(hand.Across, -1f, 1f) * range, Handiest * StepSeconds), angle;
            // A hand doesn't change its speed from one moment to the next
            rod.SlideSpeed += ((slide - rod.Slide) / StepSeconds - rod.SlideSpeed) * 0.3f;
            rod.Slide = slide;
            float tilt = Clamp(hand.Tilt, -MostTilt, MostTilt);
            if (rod.Swing > 0)
            {
                float to = rod.Swing == 1 ? Back : rod.Swing == 2 ? Through : tilt;
                angle = Towards(rod.Angle, to, (rod.Swing == 1 ? WindSpeed : rod.Swing == 2 ? KickSpeed : ReturnSpeed) * StepSeconds);
                if (angle == to) rod.Swing = (rod.Swing + 1) % 4;
            }
            else
            {
                rod.Lifted = Lifts(i, rod.Lifted);
                angle = Towards(rod.Angle, rod.Lifted ? Up : tilt, (rod.Lifted ? LiftSpeed : Math.Abs(tilt) < 0.05f ? ReturnSpeed : Wrist) * StepSeconds);
            }
            rod.Turn = (angle - rod.Angle) / StepSeconds;
            rod.Angle = angle;
        }

        /// <summary>A shot of one's own that comes from behind may go through under the men's feet.</summary>
        private bool Lifts(int i, bool does)
        {
            int side = sides[i], way = Way(side);
            float ahead = (RodX(i) - Ball.X) * way, speed = Ball.SpeedX * way;
            return !Lies && InGoal < 0 && Last == side && speed > (does ? 0.45f : 0.75f) && ahead > -0.11f && ahead < 0.75f && ahead < speed * 0.3f + 0.09f && ahead > (does ? -0.11f : 0.02f);
        }

        /// <summary>Where the middle of a foot is along the table at the height of the ball, for a rod turned that far, and how close the ball gets to it. Below 0: it passes under.</summary>
        public static float FootAt(float angle, out float touch)
        {
            const float all = BallR + FootThick;
            float sin = (float)Math.Sin(angle), cos = (float)Math.Cos(angle), over = RodUp - cos * Leg - BallR;
            touch = all;
            if (over <= 0f) return sin / cos * (RodUp - BallR);
            touch = over >= all ? -1f : (float)Math.Sqrt(all * all - over * over);
            return sin * Leg;
        }

        /// <summary>False if the ball can't get out of a foot's way.</summary>
        private bool Hit(int i)
        {
            ref var rod = ref All[i];
            if (rod.Swing == 1 || rod.Swing == 3 && rod.Angle > 0.3f) return true;      // before and after a kick it goes round the ball
            int way = Way(sides[i]);
            float at = RodX(i) + way * FootAt(rod.Angle, out float touch), dx = Ball.X - at;
            if (touch <= 0f || Math.Abs(dx) >= touch) return true;
            float wide = FootWide(i);
            for (int man = 0; man < men[i]; man++)
            {
                float middle = ManY(i, man) + rod.Slide, off = Ball.Y - middle, dy = off - Clamp(off, -wide, wide), away = (float)Math.Sqrt(dx * dx + dy * dy);
                if (away >= touch) continue;
                float cos = (float)Math.Cos(rod.Angle), foot = way * rod.Turn * (RodUp - cos * Leg > BallR ? cos * Leg : (RodUp - BallR) / (cos * cos)), nx, ny;
                if (away < 1e-4f) { nx = foot != 0f ? Math.Sign(foot) : way; ny = 0f; away = 1f; }
                else { nx = dx / away; ny = dy / away; }
                // The front of a foot is a little round, so who hits it beside the middle sends it to that side
                float bx = nx, by = ny + (dy == 0f ? off / wide * 0.3f : 0f), long1 = (float)Math.Sqrt(bx * bx + by * by);
                bx /= long1;
                by /= long1;
                float closing = (Ball.SpeedX - foot) * bx + (Ball.SpeedY - rod.SlideSpeed) * by;
                if (closing < 0f)
                {
                    float along = (Ball.SpeedX - foot) * by - (Ball.SpeedY - rod.SlideSpeed) * bx, keep = OffFoot * Clamp(-closing * 0.6f + 0.15f, 0.15f, 1f);
                    OnFoot = Math.Max(OnFoot, -closing);
                    Ball.SpeedX -= (1f + keep) * closing * bx + 0.28f * along * by;
                    Ball.SpeedY -= (1f + keep) * closing * by - 0.28f * along * bx;
                    float speed = Ball.Speed;
                    if (speed > Fastest) { Ball.SpeedX *= Fastest / speed; Ball.SpeedY *= Fastest / speed; }
                    Last = sides[i];
                    Touched = i;
                }
                Ball.X = at + nx * touch;
                Ball.Y = middle + Clamp(off, -wide, wide) + ny * touch;
                float x = Ball.X, y = Ball.Y;
                Walls();
                if (InGoal >= 0 || Math.Abs(Ball.X - x) + Math.Abs(Ball.Y - y) < 1e-6f) return true;
                off = Ball.Y - middle;
                dx = Ball.X - at;
                dy = off - Clamp(off, -wide, wide);
                return dx * dx + dy * dy >= (touch - 0.002f) * (touch - 0.002f);
            }
            return true;
        }

        private void RollOn()
        {
            if (InGoal >= 0) return;
            // The pitch goes up a little into the corners and along the ends, so it comes out again where no foot reaches
            float end = Math.Abs(Ball.X) - (HalfX - 0.14f), side = Math.Abs(Ball.Y) - Goal - 0.03f;
            if (end > 0f && side > 0f)
            {
                Ball.SpeedX -= Math.Sign(Ball.X) * 0.9f * StepSeconds;
                Ball.SpeedY -= Math.Sign(Ball.Y) * 0.7f * StepSeconds;
            }
            float speed = Ball.Speed;
            if (speed > 0f)
            {
                float slower = Math.Max(0f, speed - (speed * Drag + Roll) * StepSeconds) / speed;
                Ball.SpeedX *= slower;
                Ball.SpeedY *= slower;
            }
            // And a little down to the rods, or it would come to rest where hardly a foot gets to
            if (speed < 0.3f)
            {
                float off = Ball.X - RodX((int)Clamp((float)Math.Round(Ball.X / Pitch + 3.5f), 0f, Rods - 1f));
                if (Math.Abs(off) > 0.035f) Ball.SpeedX -= Math.Sign(off) * 0.26f * StepSeconds;
            }
            still = speed < 0.04f ? still + StepSeconds : 0f;
            // Somebody has fallen asleep: the table gets a knock
            if (still > 9f)
            {
                still = 0f;
                Ball.SpeedX = Way(Last) * 0.7f;
                Ball.SpeedY = Ball.Y > 0f ? -0.3f : 0.3f;
            }
            Ball.X += Ball.SpeedX * StepSeconds;
            Ball.Y += Ball.SpeedY * StepSeconds;
            RolledX += Ball.SpeedX * StepSeconds;
            RolledY += Ball.SpeedY * StepSeconds;
            Walls();
        }

        private void Walls()
        {
            const float wide = HalfY - BallR, far = HalfX - BallR;
            if (Math.Abs(Ball.Y) > wide)
            {
                float side = Math.Sign(Ball.Y);
                Ball.Y = side * wide;
                if (Ball.SpeedY * side > 0f) Bounce(0f, -side);
            }
            if (Math.Abs(Ball.X) <= far) return;
            float end = Math.Sign(Ball.X);
            if (Math.Abs(Ball.Y) < Goal)
            {
                // In the mouth of the goal: past its posts, or off them
                for (int post = -1; post <= 1; post += 2)
                {
                    float dx = Ball.X - end * HalfX, dy = Ball.Y - post * Goal, away = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (away >= BallR || away < 1e-5f) continue;
                    dx /= away;
                    dy /= away;
                    Ball.X = end * HalfX + dx * BallR;
                    Ball.Y = post * Goal + dy * BallR;
                    if (Ball.SpeedX * dx + Ball.SpeedY * dy < 0f) Bounce(dx, dy);
                }
                if (Math.Abs(Ball.X) < HalfX + BallR * 0.5f) return;
                Sink(end < 0f ? 0 : 1);
                return;
            }
            Ball.X = end * far;
            if (Ball.SpeedX * end > 0f) Bounce(-end, 0f);
        }

        /// <summary>Off something that doesn't move, whose surface looks this way.</summary>
        private void Bounce(float nx, float ny)
        {
            float into = -(Ball.SpeedX * nx + Ball.SpeedY * ny);
            OnWall = Math.Max(OnWall, into);
            Ball.SpeedX += (1f + OffWall) * into * nx;
            Ball.SpeedY += (1f + OffWall) * into * ny;
        }

        // ---- somebody to play against ----

        /// <summary>A player who isn't there: sees a shot coming, but late, and aims badly now and then.</summary>
        internal sealed class Robot
        {
            private readonly int side;
            private readonly Random random;
            private readonly bool[] rods = new bool[Rods];
            private const int Late = 9;         // it sees everything so many looks later, of which there are sixty a second
            private readonly Disc[] seen = new Disc[Late];
            private int looks;
            private float across, error, aim, nextThought, patience, waits = 0.4f, nextSight;

            public Robot(int side, int seed)
            {
                this.side = side;
                random = new Random(seed);
                for (int i = 0; i < Rods; i++) rods[i] = SideOf(i) == side;
            }

            private float Chance => (float)random.NextDouble();

            /// <summary>What it wants its rods to do. It kicks by itself.</summary>
            public Hand Think(FoosTable table, float seconds)
            {
                nextThought -= seconds;
                if (nextThought <= 0f)
                {
                    nextThought = 0.22f + 0.4f * Chance;
                    error = (Chance - 0.5f) * 0.05f;
                    aim = (Chance - 0.5f) * 0.022f;
                }
                for (nextSight -= seconds; nextSight <= 0f; nextSight += 1f / 60f) seen[looks++ % Late] = table.Ball;
                var ball = seen[looks % Late];
                // What it has at its own feet it knows without looking
                int way = Way(side);
                if (SideOf((int)Clamp((float)Math.Round(table.Ball.X / Pitch + 3.5f), 0f, Rods - 1f)) == side && table.Ball.Speed < 1.2f) ball = table.Ball;
                float want = 0f, quick = 0.9f;
                if (!table.Lies && table.InGoal < 0)
                {
                    float speed = ball.SpeedX * way;
                    // The rod it will come past next: behind the ball when it is shot at the own goal, otherwise the closest
                    int next = -1;
                    float least = float.MaxValue;
                    for (int i = 0; i < Rods; i++)
                    {
                        if (!rods[i]) continue;
                        float ahead = (RodX(i) - ball.X) * way, far = Math.Abs(ahead) + (speed < -0.5f && ahead > 0.02f ? 1f : 0f);
                        if (far >= least) continue;
                        least = far;
                        next = i;
                    }
                    float seconds2 = Math.Abs(speed) > 0.3f ? Clamp((RodX(next) - ball.X) / (speed * way), 0f, 0.6f) : 0f, y = ball.Y + ball.SpeedY * seconds2;
                    const float wide = HalfY - BallR;
                    for (int k = 0; k < 4 && Math.Abs(y) > wide; k++) y = Math.Sign(y) * 2f * wide - y;
                    // Whoever of the men gets there with the least movement
                    float range = Range(next), best = float.MaxValue, now = across * range;
                    y += speed < -0.5f ? error : aim;
                    for (int man = 0; man < MenOn(next); man++)
                    {
                        float slide = y - ManY(next, man);
                        if (Math.Abs(slide) > range + 0.02f || Math.Abs(slide - now) >= best) continue;
                        best = Math.Abs(slide - now);
                        want = Clamp(slide / range, -1f, 1f);
                    }
                    quick = (speed < -0.5f ? 0.85f : 0.62f) / range;
                    // Has it, takes a moment, and shoots
                    float at = (ball.X - RodX(next)) * way;
                    bool has = Math.Abs(at) < 0.085f && best < 0.02f && ball.Speed < 1.3f;
                    patience = has ? patience + seconds : 0f;
                    if (patience > waits || at > 0f && at < 0.09f && best < 0.015f && speed < -0.4f && Chance < seconds * 5f)
                    {
                        table.Kick(rods);
                        patience = 0f;
                        waits = 0.12f + 0.55f * Chance;
                    }
                }
                across = Towards(across, want, quick * seconds);
                return new Hand { Across = across };
            }
        }
    }
}
