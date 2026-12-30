using System;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// The light in the air of each room, worked out by tools\cinema along with the light on the walls: on a grid
    /// at chest height, how much comes from where. For each place there are seven kinds of light: the house lights'
    /// red, green and blue, then what the left, middle and right of the screen throw, and the lamps that never go
    /// out. Each is a Vector4: a surface that faces n gets dot(xyz, n) + w of it.
    ///
    /// The claw machine is a box with a lamp of its own. Inside it counts what there is at a few heights.
    /// </summary>
    internal sealed class CinemaAir
    {
        public const int Kinds = 7;
        public const int Red = 0, Green = 1, Blue = 2, Film = 3, Always = 6;

        private const float Blend = 0.9f;       // from one room to the next, on both sides of the door
        private const int Street = 0, Lobby = 1, Hall = 2, Stairs = 3, Balcony = 4;     // as Air.cs in tools\cinema has them

        private sealed class Area
        {
            public float X, Z, Step;
            public int Wide, Long;
            public Vector4[] Light;             // Kinds for each place, along x first
        }

        private sealed class Box
        {
            public Vector3 Low, High;
            public int Levels;
            public Vector4[] Light;             // Kinds for each height, from the bottom
        }

        private readonly Area[] areas;
        private readonly Box[] boxes;

        private CinemaAir(Area[] areas, Box[] boxes)
        {
            this.areas = areas;
            this.boxes = boxes;
        }

        /// <summary>Null if these are not the bytes of one.</summary>
        public static CinemaAir Read(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 4) return null;
            int at = 0;
            int Whole() { int value = BitConverter.ToInt32(bytes, at); at += 4; return value; }
            float Number() { float value = BitConverter.ToSingle(bytes, at); at += 4; return value; }
            float Half() { float value = Mathf.HalfToFloat(BitConverter.ToUInt16(bytes, at)); at += 2; return value; }
            try
            {
                if (Whole() != Balcony + 1) return null;
                var areas = new Area[Balcony + 1];
                for (int i = 0; i < areas.Length; i++)
                {
                    var area = new Area { X = Number(), Z = Number(), Step = Number(), Wide = Whole(), Long = Whole() };
                    area.Light = new Vector4[area.Wide * area.Long * Kinds];
                    for (int k = 0; k < area.Light.Length; k++) area.Light[k] = new Vector4(Half(), Half(), Half(), Half());
                    areas[i] = area;
                }
                var boxes = new Box[at < bytes.Length ? Whole() : 0];
                for (int i = 0; i < boxes.Length; i++)
                {
                    var box = new Box { Low = new Vector3(Number(), Number(), Number()), High = new Vector3(Number(), Number(), Number()), Levels = Whole() };
                    box.Light = new Vector4[box.Levels * Kinds];
                    for (int k = 0; k < box.Light.Length; k++) box.Light[k] = new Vector4(Half(), Half(), Half(), Half());
                    boxes[i] = box;
                }
                return new CinemaAir(areas, boxes);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private readonly Vector4[] other = new Vector4[Kinds];

        /// <summary>The light at a place.</summary>
        public void Sample(Vector3 at, Vector4[] into)
        {
            // Through a door the light of one room goes over into that of the next.
            int here = Door(at, out int next, out float past);
            float share = here == next ? 0f : Mathf.SmoothStep(0f, 1f, (past + Blend) / (2f * Blend));
            Sample(areas[share < 1f ? here : next], at, into);
            if (share > 0f && share < 1f)
            {
                Sample(areas[next], at, other);
                for (int k = 0; k < Kinds; k++) into[k] = Vector4.Lerp(into[k], other[k], share);
                return;
            }
            foreach (var box in boxes)
            {
                if (at.x < box.Low.x || at.y < box.Low.y || at.z < box.Low.z || at.x > box.High.x || at.y > box.High.y || at.z > box.High.z) continue;
                float level = Mathf.Clamp((at.y - box.Low.y) / (box.High.y - box.Low.y) * box.Levels - 0.6f, 0f, box.Levels - 1.001f);
                int from = (int)level;
                for (int k = 0; k < Kinds; k++) into[k] = Vector4.Lerp(box.Light[from * Kinds + k], box.Light[(from + 1) * Kinds + k], level - from);
            }
        }

        /// <summary>The closest door between two rooms: which they are, and how many metres through it a place is.</summary>
        private static int Door(Vector3 at, out int next, out float past)
        {
            bool foot = at.x > CinemaPlan.StairLeft - Blend && at.x < CinemaPlan.StairRight + Blend && at.y < CinemaPlan.LandingY && at.z < CinemaPlan.LobbyTo + Blend;
            if (at.z < (CinemaPlan.Doors + CinemaPlan.LobbyTo) / 2f)
            {
                next = Lobby;
                past = at.z - CinemaPlan.Doors;
                return Street;
            }
            if (!foot && (at.IsStairwell() || at.IsUpstairs()))
            {
                next = Balcony;
                past = at.z;
                return Stairs;
            }
            past = at.z - CinemaPlan.LobbyTo;
            // Beside the doors is a wall.
            bool wall = past < 0f && Mathf.Abs(Mathf.Abs(at.x) - CinemaPlan.AisleX) > CinemaPlan.PassHalf + Blend;
            next = foot ? Stairs : wall ? Lobby : Hall;
            return Lobby;
        }

        private static void Sample(Area area, Vector3 at, Vector4[] into)
        {
            float x = Mathf.Clamp((at.x - area.X) / area.Step, 0f, area.Wide - 1.001f), z = Mathf.Clamp((at.z - area.Z) / area.Step, 0f, area.Long - 1.001f);
            int column = (int)x, row = (int)z;
            x -= column;
            z -= row;
            int a = (row * area.Wide + column) * Kinds, b = a + Kinds, c = a + area.Wide * Kinds, d = c + Kinds;
            for (int k = 0; k < Kinds; k++)
                into[k] = Vector4.Lerp(Vector4.Lerp(area.Light[a + k], area.Light[b + k], x), Vector4.Lerp(area.Light[c + k], area.Light[d + k], x), z);
        }
    }
}
