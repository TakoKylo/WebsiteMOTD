using System;
using System.Collections.Generic;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// What small things bump into when they are thrown: the house as it looks. <see cref="CinemaShell"/> is the house
    /// as players walk through it, with invisible walls at the ends of the street and nothing on the counter. The
    /// game's physics has no part in this, so nothing that is thrown can ever get in anybody's way.
    ///
    /// The server and every client work out the same flight from the same throw.
    /// </summary>
    internal static class CinemaTouch
    {
        public struct Hit
        {
            public Vector3 At, Normal;      // where the middle of the thing is, and away from what it hit
            public bool IsSoft;             // carpet, plush, somebody
            public PlayerBody Who;
        }

        private sealed class Shape
        {
            public Vector3 Middle, Half;
            public Quaternion Turn, Back;
            public bool IsTurned, IsRound, IsSoft, IsFloor;
            public float Mesh;              // what is smaller than this falls through it
            public Func<bool> IsThere;      // for doors. Null: always
        }

        private const int From = -56, To = 50;      // metres along the house
        private const float Wide = 60f, Deep = 1.5f;

        // Walls that only players bump into, and what looks different from the box around it
        private static readonly HashSet<string> Not = new HashSet<string>
        {
            "road", "deck", "street back", "street end right", "street end left", "ropes right", "ropes left", "behind the curtain", "arcade", "air hockey",
            "sofa 0", "sofa 1", "sofa 2", "sofa 3", "stairs", "stairs up", "balcony steps", "lounge front", "balcony rail", "foosball", "photo booth", "old projector",
        };

        private static List<Shape>[] near;

        private static void Build()
        {
            near = new List<Shape>[To - From];
            for (int i = 0; i < near.Length; i++) near[i] = new List<Shape>();
            foreach (var solid in CinemaPlan.Solids())
            {
                if (solid.Kind == CinemaPlan.Kind.Unseen || Not.Contains(solid.Name)) continue;
                Add(new Shape
                {
                    Middle = new Vector3(solid.X, solid.Y, solid.Z), Half = new Vector3(solid.SizeX, solid.SizeY, solid.SizeZ) / 2f, IsRound = solid.Round,
                    Turn = Quaternion.Euler(solid.Pitch, solid.Yaw, 0f), IsTurned = solid.Yaw != 0f || solid.Pitch != 0f, IsFloor = solid.Kind == CinemaPlan.Kind.Floor,
                    IsSoft = solid.Name.StartsWith("cushions", StringComparison.Ordinal) || solid.Name.StartsWith("backs", StringComparison.Ordinal),
                });
            }

            const float deck = CinemaPlan.Deck, front = CinemaPlan.BarFront, top = deck + CinemaPlan.BarHeight, wall = CinemaPlan.LobbyHalf;
            // The street goes on, and across it are the shops
            Floor(-Wide, Wide, CinemaPlan.Road, -54f, CinemaPlan.Kerb);
            Floor(-Wide, Wide, deck, CinemaPlan.Kerb, CinemaPlan.Facade);
            Floor(-Wide, Wide, deck, -54f, -49.4f);
            Floor(-25f, 25f, deck, CinemaPlan.Facade, CinemaPlan.Terraces);
            Box(-Wide, Wide, deck, deck + 14f, -54f, -52.4f);
            // Over the heads: the marquee, the ceilings and the balcony
            Box(-8.1f, 8.1f, CinemaPlan.MarqueeUnder, CinemaPlan.MarqueeUnder + 2.35f, CinemaPlan.MarqueeFront, CinemaPlan.Facade);
            Box(-CinemaPlan.RecessHalf, CinemaPlan.RecessHalf, CinemaPlan.MarqueeUnder, CinemaPlan.MarqueeUnder + 1f, CinemaPlan.Facade, CinemaPlan.LobbyFrom);
            foreach (int side in new[] { -1, 1 }) Box(side * 14.4f - 5.2f, side * 14.4f + 5.2f, deck + 5f, deck + 6f, CinemaPlan.LobbyFrom, CinemaPlan.LobbyTo);
            Box(-9.2f, 9.2f, deck + 8.4f, deck + 9.4f, CinemaPlan.LobbyFrom, CinemaPlan.LobbyTo);
            Box(-9.2f, 9.2f, deck + CinemaPlan.PassHeight, deck + 5f, CinemaPlan.LobbyTo, 0f);
            // Upstairs: steps, the wall with the window, the ceiling, and the balcony's rail
            const float over = CinemaPlan.StepIn / 2f, landing = CinemaPlan.LandingFrom, stairs = CinemaPlan.StairFrom, second = CinemaPlan.SecondFrom, left = CinemaPlan.WellLeft, right = CinemaPlan.WellRight;
            for (int i = 0; i < CinemaPlan.FirstSteps; i++) Floor(left, second, deck + (i + 1) * CinemaPlan.StepUp, stairs + i * CinemaPlan.StepIn, stairs + (i + 1) * CinemaPlan.StepIn + over);
            for (int i = 0; i < CinemaPlan.SecondSteps; i++) Floor(second + i * CinemaPlan.StepIn, second + (i + 1) * CinemaPlan.StepIn + over, CinemaPlan.LandingY + (i + 1) * CinemaPlan.StepUp, landing, CinemaPlan.WellTo);
            for (int i = 0; i < 3; i++)
                foreach (int side in new[] { -1, 1 })
                    Floor(side * CinemaPlan.AisleX - CinemaPlan.AisleHalf, side * CinemaPlan.AisleX + CinemaPlan.AisleHalf, Mathf.Lerp(CinemaPlan.Upstairs, CinemaPlan.BalconyFront, i / 3f),
                        i == 0 ? 0f : CinemaPlan.BalconyStepsFrom + (i - 1) * CinemaPlan.BalconyStepIn, CinemaPlan.BalconyStepsFrom + i * CinemaPlan.BalconyStepIn);
            Box(second, CinemaPlan.WindowFrom, deck + 4.2f, CinemaPlan.WellTop, CinemaPlan.LobbyTo, CinemaPlan.WellFrom);
            Box(CinemaPlan.WindowTo, right, deck + 4.2f, CinemaPlan.WellTop, CinemaPlan.LobbyTo, CinemaPlan.WellFrom);
            Box(CinemaPlan.WindowFrom, CinemaPlan.WindowTo, deck + 4.2f, CinemaPlan.WindowSill, CinemaPlan.LobbyTo, CinemaPlan.WellFrom);
            Box(CinemaPlan.WindowFrom, CinemaPlan.WindowTo, CinemaPlan.WindowTop, CinemaPlan.WellTop, CinemaPlan.LobbyTo, CinemaPlan.WellFrom);
            Box(left, right, CinemaPlan.WellTop, CinemaPlan.WellTop + 1f, CinemaPlan.LobbyTo, 0f);
            Box(-wall, wall, CinemaPlan.BalconyUnder, CinemaPlan.BalconyRail, CinemaPlan.BalconyEdge - 0.16f, CinemaPlan.BalconyEdge + 0.14f);
            // The machines of the arcade: below, the board with the sticks, the back and the hood
            float z0 = CinemaPlan.CabinetsFrom, z1 = z0 + CinemaPlan.Cabinets * CinemaPlan.CabinetStep;
            Box(wall - 0.72f, wall, deck, deck + 0.8f, z0, z1);
            Box(wall - 0.89f, wall, deck + 0.8f, deck + 0.98f, z0, z1);
            Box(wall - 0.56f, wall, deck + 0.98f, deck + 1.55f, z0, z1);
            Box(wall - 0.71f, wall, deck + 1.55f, deck + 1.88f, z0, z1);
            // Air hockey: what the puck slides on, and the rail around it
            const float hx = CinemaPlan.HockeyHalfX, hz = CinemaPlan.HockeyHalfZ, ice = CinemaPlan.HockeyTop, rail = 0.07f, lip = ice + 0.048f;
            Around(CinemaPlan.HockeyX, CinemaPlan.HockeyZ, hx + rail - 0.02f, hz + rail - 0.02f, ice - 0.38f, ice);
            foreach (int side in new[] { -1, 1 })
            {
                Around(CinemaPlan.HockeyX + side * (hx + rail / 2f), CinemaPlan.HockeyZ, rail / 2f, hz + rail, ice - 0.1f, lip);
                Around(CinemaPlan.HockeyX, CinemaPlan.HockeyZ + side * (hz + rail / 2f), hx, rail / 2f, ice - 0.1f, lip);
            }
            // Foosball: the pitch and the walls around it. A tub stays on the rods, and popcorn falls between them
            const float fx = CinemaPlan.FoosHalfWide, fz = CinemaPlan.FoosHalfLong, pitch = CinemaPlan.FoosTop, foot = deck + 0.48f, brim = pitch + CinemaPlan.FoosWall;
            Around(CinemaPlan.FoosX, CinemaPlan.FoosZ, fx, fz, foot, pitch);
            foreach (int side in new[] { -1, 1 })
            {
                Around(CinemaPlan.FoosX + side * (fx + CinemaPlan.FoosRim / 2f), CinemaPlan.FoosZ, CinemaPlan.FoosRim / 2f, fz + CinemaPlan.FoosEnd, foot, brim);
                Around(CinemaPlan.FoosX, CinemaPlan.FoosZ + side * (fz + CinemaPlan.FoosEnd / 2f), fx, CinemaPlan.FoosEnd / 2f, foot, brim);
            }
            Around(CinemaPlan.FoosX, CinemaPlan.FoosZ, fx, fz, pitch, pitch + CinemaPlan.FoosRodUp + 0.008f).Mesh = 0.02f;
            // The photo booth: its floor, walls and roof, the stools, and the curtain in the way in while somebody sits there
            const float b0 = CinemaPlan.BoothFrom, b1 = CinemaPlan.BoothTo, booth = CinemaPlan.BoothFront, sill = deck + 0.12f, roof = deck + 2.1f;
            Floor(-wall, booth, sill, b0, b1);
            Box(-wall, booth, roof, deck + CinemaPlan.BoothHeight, b0, b1);
            Box(-wall, booth, sill, roof, b0, b0 + 0.06f);
            Box(-wall, booth, sill, roof, CinemaPlan.BoothGlassZ, b1);
            Box(booth - 0.06f, booth, sill, roof, b0, CinemaPlan.BoothInFrom);
            Box(booth - 0.06f, booth, sill, roof, CinemaPlan.BoothInTo, b1);
            foreach (int side in new[] { -1, 1 })
                Add(new Shape { Middle = new Vector3(CinemaPlan.BoothX + side * CinemaPlan.BoothApart, sill + 0.165f, CinemaPlan.BoothSeatZ), Half = new Vector3(0.18f, 0.165f, 0.18f), IsRound = true, IsSoft = true });
            var drape = Box(booth - 0.055f, booth - 0.015f, deck + 0.48f, roof, CinemaPlan.BoothInFrom, CinemaPlan.BoothInTo);
            drape.IsSoft = true;
            drape.IsThere = () => CinemaBooth.IsShut;
            // The old projector in the lounge, turned to whoever comes up: what it stands on, its foot, its case and the two reels
            foreach (var (x, z, halfX, halfZ, y0, y1) in new[]
                { (0f, 0f, 0.42f, 0.46f, 0f, 0.16f), (0f, 0f, 0.06f, 0.06f, 0.16f, 0.83f), (0.05f, 0f, 0.35f, 0.13f, 0.83f, 1.19f), (-0.09f, 0.02f, 0.17f, 0.03f, 1.19f, 1.69f), (0.14f, 0.1f, 0.17f, 0.03f, 0.39f, 0.79f) })
                Around(right - 0.62f + 0.387f * x - 0.922f * z, -3.55f - 0.922f * x - 0.387f * z, halfX, halfZ, CinemaPlan.Upstairs + y0, CinemaPlan.Upstairs + y1, 67.2f);
            // The sofa's seat and its back
            Add(new Shape { Middle = new Vector3(0f, deck + 0.23f, CinemaPlan.SofaZ), Half = new Vector3(CinemaPlan.SofaRadius, 0.23f, CinemaPlan.SofaRadius), IsRound = true, IsSoft = true });
            Add(new Shape { Middle = new Vector3(0f, deck + 0.53f, CinemaPlan.SofaZ), Half = new Vector3(0.92f, 0.53f, 0.92f), IsRound = true, IsSoft = true });
            // On the counter: sweets, the till, the grill, cakes, slush, corn, the fountain
            Around(-2.2f, front + 0.4f, 0.87f, 0.27f, top, top + 0.46f);
            Around(0f, front + 0.46f, 0.24f, 0.2f, top, top + 0.42f);
            Around(0.92f, front + 0.42f, 0.32f, 0.2f, top, top + 0.4f);
            Around(2.32f, front + 0.4f, 0.87f, 0.27f, top, top + 0.46f);
            Around(3.66f, front + 0.94f, 0.28f, 0.22f, top, top + 0.72f, -45f);
            Around(-3.98f, -10.35f, 0.22f, 0.24f, top, top + 1.05f);
            Around(4.08f, -10.62f, 0.26f, 0.56f, top, top + 0.8f);
            // The doors, while they are shut, and the curtain
            foreach (int side in new[] { -1, 1 })
            {
                float middle = side * (CinemaPlan.WayInFrom + CinemaPlan.WayInTo) / 2f, half = (CinemaPlan.WayInTo - CinemaPlan.WayInFrom) / 2f;
                Around(middle, CinemaPlan.Doors, half, 0.04f, deck, deck + CinemaPlan.WayInHeight).IsThere = () => CinemaView.IsUp && CinemaDoors.EntranceOpen < 0.3f;
                Around(side * CinemaPlan.AisleX, CinemaPlan.LobbyTo + 0.1f, CinemaPlan.PassDoorHalf, 0.04f, deck, deck + CinemaPlan.PassDoorHeight).IsThere = () => CinemaView.IsUp && CinemaDoors.HallOpen < 0.3f;
            }
            Box(-20f, 20f, 0f, 20f, CinemaPlan.ScreenZ - 0.05f, CinemaPlan.ScreenZ + 3f);
            var curtain = Around(0f, CinemaPlan.StageEnd - 0.4f, 16f, 0.15f, 0f, 19f);
            curtain.IsSoft = true;
            curtain.IsThere = () => CinemaView.IsUp && CinemaShow.Curtain < 0.5f;

            void Floor(float x0, float x1, float y, float za, float zb) => Box(x0, x1, y - Deep, y, za, zb).IsFloor = true;
        }

        private static Shape Around(float x, float z, float halfX, float halfZ, float y0, float y1, float yaw = 0f) => Add(new Shape
        {
            Middle = new Vector3(x, (y0 + y1) / 2f, z), Half = new Vector3(halfX, (y1 - y0) / 2f, halfZ), Turn = Quaternion.Euler(0f, yaw, 0f), IsTurned = yaw != 0f,
        });

        private static Shape Box(float x0, float x1, float y0, float y1, float z0, float z1) => Around((x0 + x1) / 2f, (z0 + z1) / 2f, (x1 - x0) / 2f, (z1 - z0) / 2f, y0, y1);

        private static Shape Add(Shape shape)
        {
            shape.Back = Quaternion.Inverse(shape.Turn);
            float reach = shape.IsTurned ? shape.Half.magnitude : shape.Half.z;
            int from = Cell(shape.Middle.z - reach - 0.2f), to = Cell(shape.Middle.z + reach + 0.2f);
            for (int i = from; i <= to; i++) near[i].Add(shape);
            return shape;
        }

        private static int Cell(float z) => Mathf.Clamp(Mathf.FloorToInt(z) - From, 0, To - From - 1);

        /// <summary>
        /// The first thing in the way of a ball. A box is taken to be larger by the ball's radius instead, which is a
        /// little too much at its edges.
        /// </summary>
        /// <param name="move">From here to where it would be next.</param>
        /// <param name="except">Whoever has thrown it.</param>
        public static bool Find(Vector3 from, Vector3 move, float radius, PlayerBody except, out Hit hit)
        {
            if (near == null) Build();
            hit = default;
            float first = 1.0001f;
            int a = Cell(from.z), b = Cell(from.z + move.z);
            for (int i = Mathf.Min(a, b); i <= Mathf.Max(a, b); i++)
                foreach (var shape in near[i])
                {
                    if (radius < shape.Mesh || shape.IsThere != null && !shape.IsThere()) continue;
                    if (!(shape.IsRound ? Post(shape.Middle, shape.Half, from, move, radius, ref first, out var normal) : Box(shape, from, move, radius, ref first, out normal))) continue;
                    hit.Normal = normal;
                    hit.Who = null;
                    hit.IsSoft = shape.IsSoft || shape.IsFloor && CinemaPlan.IsSoft(from.x + move.x * first, from.y + move.y * first, from.z + move.z * first);
                }
            foreach (var body in PlayerRegistry.GetPlayerBodies())
            {
                if (!body || body == except) continue;
                var at = body.transform.position;
                if ((new Vector2(at.x, at.z) - new Vector2(from.x, from.z)).sqrMagnitude > 4f) continue;
                bool isHit = Post(at + Vector3.up * 0.84f, new Vector3(0.27f, 0.79f, 0.27f), from, move, radius, ref first, out var normal);
                if (Post(at + Vector3.up * 1.86f, new Vector3(0.16f, 0.24f, 0.16f), from, move, radius, ref first, out var head))
                {
                    isHit = true;
                    normal = head;
                }
                if (!isHit) continue;
                hit.Normal = normal;
                hit.Who = body;
                hit.IsSoft = true;
            }
            if (first > 1f) return false;
            hit.At = from + move * Mathf.Max(0f, first) + hit.Normal * 0.0005f;
            return true;
        }

        /// <summary>To which side it slides off somebody: away from the middle of them, and over their face if it came down right on that.</summary>
        public static Vector3 Off(in Hit hit)
        {
            var aside = Vector3.ProjectOnPlane(hit.At - hit.Who.transform.position, Vector3.up);
            return aside.sqrMagnitude > 0.0004f ? aside.normalized : hit.Who.transform.forward;
        }

        /// <summary>
        /// Nothing stays on the foosball table while somebody plays there, or they would look for the ball among
        /// popcorn. It is kicked off over the closer end, where nobody stands.
        /// </summary>
        public static bool IsKicked(Vector3 at, out Vector3 speed)
        {
            speed = default;
            float ahead = at.z - CinemaPlan.FoosZ, up = at.y - CinemaPlan.FoosTop;
            if (Mathf.Abs(ahead) > CinemaPlan.FoosHalfLong || Mathf.Abs(at.x - CinemaPlan.FoosX) > CinemaPlan.FoosHalfWide || up < -0.02f || up > 0.5f || !CinemaFoosball.IsBusy) return false;
            float left = CinemaPlan.FoosHalfLong + CinemaPlan.FoosEnd + 0.15f - Mathf.Abs(ahead);
            speed = new Vector3(0f, 2.7f, (ahead < 0f ? -1f : 1f) * (0.5f + 2f * left));
            return true;
        }

        /// <summary>How far it is from here to what lies under it, or beside it: against the direction it faces. At most so far.</summary>
        public static float Below(Vector3 at, Vector3 normal, float most) => Find(at, -normal * most, 0f, null, out var hit) && !hit.Who ? Vector3.Distance(at, hit.At) : 0f;

        /// <summary>Whether the floor goes on so far to all sides at the same height.</summary>
        public static bool IsWide(Vector3 at, float reach)
        {
            float here = Below(at, Vector3.up, 0.3f);
            foreach (var aside in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                if (Mathf.Abs(Below(at + aside * reach, Vector3.up, 0.3f) - here) > 0.09f) return false;
            return true;
        }

        private static bool Box(Shape shape, Vector3 from, Vector3 move, float radius, ref float first, out Vector3 normal)
        {
            normal = default;
            var o = from - shape.Middle;
            var d = move;
            if (shape.IsTurned)
            {
                o = shape.Back * o;
                d = shape.Back * d;
            }
            float enter = float.MinValue, leave = float.MaxValue, least = float.MaxValue;
            int axis = 0, closest = 0;
            for (int k = 0; k < 3; k++)
            {
                float half = shape.Half[k] + radius, at = o[k], by = d[k], inside = half - Mathf.Abs(at);
                if (inside < least) { least = inside; closest = k; }
                if (Mathf.Abs(by) < 1e-7f)
                {
                    if (inside <= 0f) return false;
                    continue;
                }
                float t0 = (-half - at) / by, t1 = (half - at) / by;
                if (t0 > t1) (t0, t1) = (t1, t0);
                if (t0 > enter) { enter = t0; axis = k; }
                leave = Mathf.Min(leave, t1);
                if (enter > leave) return false;
            }
            if (leave < 0f || enter >= first) return false;
            if (enter < 0f)
            {
                // It begins inside of it, by a hair or because the thing was thrown from there: out where it is closest, unless it is on its way.
                if (least < 0f) return false;
                axis = closest;
                if (d[axis] * Mathf.Sign(o[axis]) >= 0f) return false;
                enter = 0f;
                if (first <= 0f) return false;
                normal[axis] = Mathf.Sign(o[axis]);
            }
            else normal[axis] = -Mathf.Sign(d[axis]);
            if (shape.IsTurned) normal = shape.Turn * normal;
            first = enter;
            return true;
        }

        /// <summary>A post that stands upright.</summary>
        private static bool Post(Vector3 middle, Vector3 half, Vector3 from, Vector3 move, float radius, ref float first, out Vector3 normal)
        {
            normal = default;
            float wide = half.x + radius, high = half.y + radius;
            var o = from - middle;
            float a = move.x * move.x + move.z * move.z, b = o.x * move.x + o.z * move.z, c = o.x * o.x + o.z * o.z - wide * wide;
            // From the side
            if (c > 0f && a > 1e-12f && b < 0f)
            {
                float under = b * b - a * c;
                if (under > 0f)
                {
                    float t = (-b - Mathf.Sqrt(under)) / a;
                    if (t >= 0f && t < first && Mathf.Abs(o.y + move.y * t) < high)
                    {
                        first = t;
                        normal = new Vector3(o.x + move.x * t, 0f, o.z + move.z * t).normalized;
                        return true;
                    }
                }
            }
            // From above or below
            if (Mathf.Abs(move.y) > 1e-7f)
            {
                float side = -Mathf.Sign(move.y), t = (side * high - o.y) / move.y;
                float x = o.x + move.x * t, z = o.z + move.z * t;
                if (t >= 0f && t < first && x * x + z * z < wide * wide)
                {
                    first = t;
                    normal = Vector3.up * side;
                    return true;
                }
            }
            // From inside
            if (c >= 0f || Mathf.Abs(o.y) >= high || first <= 0f) return false;
            float up = high - o.y, out_ = wide - Mathf.Sqrt(o.x * o.x + o.z * o.z);
            normal = up < out_ ? Vector3.up : new Vector3(o.x, 0f, o.z).normalized;
            if (normal == Vector3.zero) normal = Vector3.up;
            if (Vector3.Dot(move, normal) >= 0f) return false;
            first = 0f;
            return true;
        }
    }
}
