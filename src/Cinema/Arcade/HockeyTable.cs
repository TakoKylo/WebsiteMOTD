using System;

namespace WebsiteMOTD.Arcade
{
    /// <summary>
    /// The air hockey table seen from above: a puck, two mallets, four walls and two slots. x goes across and z along
    /// it, from the middle, in metres and seconds. Side 0 stands at the end with the smaller z and defends it.
    /// </summary>
    internal sealed class HockeyTable
    {
        public const float HalfX = CinemaPlan.HockeyHalfX, HalfZ = CinemaPlan.HockeyHalfZ, Slot = CinemaPlan.HockeyGoal, PuckR = CinemaPlan.PuckRadius, MalletR = CinemaPlan.MalletRadius;
        public const float Fastest = 5.6f;
        private const float StepSeconds = 1f / 240f;
        private const float OffWall = 0.88f, OffMallet = 0.78f;     // how much of its speed it keeps
        private const float Air = 0.11f, Rub = 0.02f;               // what slows it down: a share each second, and metres a second each second
        private const float Handiest = 7.5f;                        // how fast a mallet can be moved
        private const float MostSpin = 40f;
        /// <summary>How far from the middle a mallet is that nobody holds.</summary>
        public const float Home = HalfZ - 0.3f;

        public struct Disc
        {
            public float X, Z, SpeedX, SpeedZ;
            public float Speed => (float)Math.Sqrt(SpeedX * SpeedX + SpeedZ * SpeedZ);
        }

        public Disc Puck;
        public readonly Disc[] Mallets = new Disc[2];
        /// <summary>How the puck is turned, in degrees, and how fast it turns.</summary>
        public float Angle, Spin;
        /// <summary>Into whose slot it has gone, or -1. It stays there until <see cref="Serve"/>.</summary>
        public int InGoal { get; private set; } = -1;
        /// <summary>The puck stays where it is, and only the mallets move.</summary>
        public bool Lies;
        /// <summary>The hardest blow of each kind since it was last asked, in metres a second.</summary>
        public float OnMallet, OnRail;

        private float left;

        public HockeyTable()
        {
            Mallets[0] = new Disc { Z = -Home };
            Mallets[1] = new Disc { Z = Home };
        }

        /// <summary>The puck lies still in front of one of them, or in the middle for -1.</summary>
        public void Serve(int side)
        {
            Puck = new Disc { Z = side < 0 ? 0f : (side == 0 ? -1f : 1f) * 0.45f };
            Spin = 0f;
            InGoal = -1;
        }

        public void PutPuck(Disc puck)
        {
            Puck = puck;
            InGoal = -1;
        }

        /// <summary>It has gone into a slot.</summary>
        public void Sink(int into)
        {
            Puck.SpeedX = Puck.SpeedZ = 0f;
            InGoal = into;
        }

        /// <summary>A mallet stays on its own half and inside the rail.</summary>
        public static void Keep(int side, ref float x, ref float z)
        {
            x = Clamp(x, -HalfX + MalletR, HalfX - MalletR);
            z = side == 0 ? Clamp(z, -HalfZ + MalletR, -0.012f) : Clamp(z, 0.012f, HalfZ - MalletR);
        }

        private static float Clamp(float v, float from, float to) => v < from ? from : v > to ? to : v;

        /// <summary>On by so much time.</summary>
        /// <param name="aimX">Where the hand wants each mallet to be. Those of the others only go along.</param>
        /// <param name="counts">Which of the mallets the puck bounces off.</param>
        public void Go(float seconds, float[] aimX, float[] aimZ, bool[] counts)
        {
            left = Math.Min(left + seconds, 0.1f);
            while (left >= StepSeconds)
            {
                left -= StepSeconds;
                for (int side = 0; side < 2; side++) Move(side, aimX[side], aimZ[side]);
                if (Lies) continue;
                Slide();
                for (int side = 0; side < 2; side++) if (counts[side]) Hit(side);
            }
        }

        private void Move(int side, float x, float z)
        {
            Keep(side, ref x, ref z);
            ref var mallet = ref Mallets[side];
            float dx = x - mallet.X, dz = z - mallet.Z, far = (float)Math.Sqrt(dx * dx + dz * dz), most = Handiest * StepSeconds;
            if (far > most) { dx *= most / far; dz *= most / far; }
            mallet.X += dx;
            mallet.Z += dz;
            // A hand doesn't change its speed from one moment to the next
            mallet.SpeedX += (dx / StepSeconds - mallet.SpeedX) * 0.35f;
            mallet.SpeedZ += (dz / StepSeconds - mallet.SpeedZ) * 0.35f;
        }

        private void Slide()
        {
            if (InGoal >= 0) return;
            float speed = Puck.Speed;
            if (speed > 0f)
            {
                float slower = Math.Max(0f, speed - (speed * Air + Rub) * StepSeconds) / speed;
                Puck.SpeedX *= slower;
                Puck.SpeedZ *= slower;
            }
            Spin *= 1f - 0.35f * StepSeconds;
            Angle = (Angle + Spin * 57.29578f * StepSeconds) % 360f;
            Puck.X += Puck.SpeedX * StepSeconds;
            Puck.Z += Puck.SpeedZ * StepSeconds;
            Rails();
        }

        private void Rails()
        {
            const float wide = HalfX - PuckR, far = HalfZ - PuckR;
            if (Math.Abs(Puck.X) > wide)
            {
                float side = Math.Sign(Puck.X);
                Puck.X = side * wide;
                if (Puck.SpeedX * side > 0f) Bounce(-side, 0f);
            }
            if (Math.Abs(Puck.Z) <= far) return;
            float end = Math.Sign(Puck.Z);
            if (Math.Abs(Puck.X) < Slot)
            {
                // In the mouth of the slot: past its corners, or off them
                foreach (float corner in new[] { -Slot, Slot })
                {
                    float dx = Puck.X - corner, dz = Puck.Z - end * HalfZ, away = (float)Math.Sqrt(dx * dx + dz * dz);
                    if (away >= PuckR || away < 1e-5f) continue;
                    dx /= away;
                    dz /= away;
                    Puck.X = corner + dx * PuckR;
                    Puck.Z = end * HalfZ + dz * PuckR;
                    if (Puck.SpeedX * dx + Puck.SpeedZ * dz < 0f) Bounce(dx, dz);
                }
                if (Math.Abs(Puck.Z) < HalfZ + PuckR * 0.4f) return;
                Sink(end < 0f ? 0 : 1);
                return;
            }
            Puck.Z = end * far;
            if (Puck.SpeedZ * end > 0f) Bounce(0f, -end);
        }

        /// <summary>Off something that doesn't move, whose surface looks this way.</summary>
        private void Bounce(float nx, float nz)
        {
            float into = -(Puck.SpeedX * nx + Puck.SpeedZ * nz), along = Puck.SpeedX * nz - Puck.SpeedZ * nx;
            OnRail = Math.Max(OnRail, into);
            Puck.SpeedX += (1f + OffWall) * into * nx;
            Puck.SpeedZ += (1f + OffWall) * into * nz;
            Turn(along);
        }

        private void Turn(float along) => Spin = Clamp(Spin * 0.6f + along / PuckR * 0.22f, -MostSpin, MostSpin);

        private void Hit(int side)
        {
            if (InGoal >= 0) return;
            ref var mallet = ref Mallets[side];
            const float touch = PuckR + MalletR;
            float dx = Puck.X - mallet.X, dz = Puck.Z - mallet.Z, away = (float)Math.Sqrt(dx * dx + dz * dz);
            if (away >= touch) return;
            if (away < 1e-4f) { dx = 0f; dz = side == 0 ? 1f : -1f; away = 1f; }
            float nx = dx / away, nz = dz / away;
            float closing = (Puck.SpeedX - mallet.SpeedX) * nx + (Puck.SpeedZ - mallet.SpeedZ) * nz;
            if (closing < 0f)
            {
                float along = (Puck.SpeedX - mallet.SpeedX) * nz - (Puck.SpeedZ - mallet.SpeedZ) * nx;
                OnMallet = Math.Max(OnMallet, -closing);
                Puck.SpeedX -= (1f + OffMallet) * closing * nx;
                Puck.SpeedZ -= (1f + OffMallet) * closing * nz;
                float speed = Puck.Speed;
                if (speed > Fastest) { Puck.SpeedX *= Fastest / speed; Puck.SpeedZ *= Fastest / speed; }
                Turn(along);
            }
            Puck.X = mallet.X + nx * touch;
            Puck.Z = mallet.Z + nz * touch;
            float x = Puck.X, z = Puck.Z;
            Rails();
            // Between the mallet and the rail there is no room for it: the hand has to give way.
            dx = Puck.X - mallet.X;
            dz = Puck.Z - mallet.Z;
            away = (float)Math.Sqrt(dx * dx + dz * dz);
            if (InGoal >= 0 || Math.Abs(Puck.X - x) + Math.Abs(Puck.Z - z) < 1e-6f || away >= touch || away < 1e-4f) return;
            mallet.X = Puck.X - dx / away * touch;
            mallet.Z = Puck.Z - dz / away * touch;
            mallet.SpeedX = mallet.SpeedZ = 0f;
        }

        // ---- somebody to play against ----

        /// <summary>A player who isn't there: good at waiting, not so good at aiming.</summary>
        internal sealed class Robot
        {
            private readonly int side;
            private readonly Random random;
            private float x, z, errorX, errorAim, nextThought, strikes;

            public Robot(int side, int seed)
            {
                this.side = side;
                random = new Random(seed);
                x = 0f;
                z = Way * Home;
            }

            private float Way => side == 0 ? -1f : 1f;

            /// <summary>Where the mallet wants to be next.</summary>
            public void Think(HockeyTable table, float seconds, out float toX, out float toZ)
            {
                nextThought -= seconds;
                if (nextThought <= 0f)
                {
                    nextThought = 0.25f + 0.35f * (float)random.NextDouble();
                    errorX = ((float)random.NextDouble() - 0.5f) * 0.13f;
                    errorAim = ((float)random.NextDouble() - 0.5f) * 0.7f;
                }
                var puck = table.Puck;
                float home = Way * (HalfZ - 0.24f), wantX, wantZ, quick;
                bool mine = puck.Z * Way > 0f, comes = puck.SpeedZ * Way > 0.15f;
                strikes = Math.Max(0f, strikes - seconds);
                if (table.InGoal >= 0)
                {
                    wantX = 0f;
                    wantZ = home;
                    quick = 0.8f;
                }
                else if (mine && (puck.Speed < 1.5f || strikes > 0f) && Math.Abs(puck.Z) < HalfZ - 0.05f)
                {
                    // Round behind the puck, and then through it towards the other slot
                    if (strikes <= 0f) strikes = 0.45f;
                    float goalX = Clamp(errorAim * 0.35f, -0.22f, 0.22f), dx = goalX - puck.X, dz = -Way * HalfZ - puck.Z, far = (float)Math.Sqrt(dx * dx + dz * dz);
                    dx /= far;
                    dz /= far;
                    float behindX = puck.X - dx * 0.17f, behindZ = puck.Z - dz * 0.17f, offX = behindX - x, offZ = behindZ - z;
                    bool behind = (puck.Z - z) * -Way > 0.07f && Math.Abs(offX) < 0.09f;
                    wantX = behind ? puck.X + dx * 0.12f : behindX;
                    wantZ = behind ? puck.Z + dz * 0.12f : behindZ;
                    // Not by pushing it into the own slot
                    if (!behind && (puck.Z - z) * -Way < 0.02f) wantX = puck.X + (x < puck.X ? -0.2f : 0.2f);
                    quick = behind ? 3.1f : 1.9f;
                }
                else if (comes)
                {
                    // To where it will come through, off the rails and all
                    float seconds2 = Math.Abs(home - puck.Z) / Math.Max(0.3f, Math.Abs(puck.SpeedZ)), at = puck.X + puck.SpeedX * Math.Min(1.4f, seconds2);
                    const float wide = HalfX - PuckR;
                    for (int i = 0; i < 6 && Math.Abs(at) > wide; i++) at = Math.Sign(at) * 2f * wide - at;
                    wantX = Clamp(at + errorX, -Slot - 0.05f, Slot + 0.05f);
                    wantZ = home;
                    quick = 1.75f;
                }
                else
                {
                    wantX = Clamp(puck.X * 0.4f + errorX * 0.4f, -Slot, Slot);
                    wantZ = Way * (HalfZ - 0.36f);
                    quick = 1.1f;
                }
                float moveX = wantX - x, moveZ = wantZ - z, away = (float)Math.Sqrt(moveX * moveX + moveZ * moveZ), most = quick * seconds;
                if (away > most) { moveX *= most / away; moveZ *= most / away; }
                x += moveX;
                z += moveZ;
                Keep(side, ref x, ref z);
                toX = x;
                toZ = z;
            }
        }
    }
}
