using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// What has been thrown: how it flies, what it does where it hits, and what is left of it for a while. Tubs lose
    /// their popcorn, cups burst, and toys lie there until somebody picks them up.
    ///
    /// Every machine works out a flight by itself, from the same beginning and in the same small steps, so it goes the
    /// same way for all. It can still end elsewhere, when it hits somebody who isn't quite in the same place there.
    /// For the crumbs that doesn't matter, and for a toy the server has the last word.
    /// </summary>
    internal static class CinemaLitter
    {
        private const float Step = 1f / 120f, Gravity = 9.81f;
        private const float LieSeconds = 100f, ShrinkSeconds = 0.6f, SettleSeconds = 0.22f, ComeSeconds = 0.35f;
        private const int MostThings = 60, MostStains = 40;

        private sealed class Thing
        {
            public int Number;              // toys only
            public int What, Kind, Left;
            public Snack Snack;
            public Vector3 At, Speed, Spin; // its middle; degrees a second around an axis
            public Quaternion Turn = Quaternion.identity;
            public PlayerBody From;
            public float Late, Age;
            public bool Rests, HasHit;
            public float Dies = float.MaxValue;
            public Quaternion FromTurn, ToTurn;
            public Vector3 FromAt, ToAt;
            public float Settled = 1f, SettleIn = SettleSeconds;
            public readonly List<CinemaProps.Prop> Props = new List<CinemaProps.Prop>();
            public CinemaProps.Prop Corn;
            public System.Random Lots;
        }

        private sealed class Stain
        {
            public CinemaProps.Prop Prop;
            public Vector4 Color;
            public float Born, Size, Own;
        }

        private static readonly List<Thing> things = new List<Thing>();
        private static readonly List<Stain> stains = new List<Stain>();

        private static readonly int StainColor = Shader.PropertyToID("_StainColor"), StainShape = Shader.PropertyToID("_StainShape");

        public static void Stop()
        {
            things.Clear();
            stains.Clear();
        }

        // ---- news ----

        /// <summary>Somebody has thrown something: the parts of the message in <see cref="CinemaSnacks"/>.</summary>
        public static void Flung(string[] parts)
        {
            var whole = CultureInfo.InvariantCulture;
            if (parts.Length < 14 || !ulong.TryParse(parts[1], out ulong who) || !int.TryParse(parts[2], out int what) || !int.TryParse(parts[3], out int kind) || !int.TryParse(parts[4], out int much)
                || !int.TryParse(parts[6], NumberStyles.Integer, whole, out int number) || !int.TryParse(parts[7], out int lots) || !CinemaSnacks.Read(parts, 8, out var from) || !CinemaSnacks.Read(parts, 11, out var speed)) return;
            if (what < 0 || what >= CinemaSnacks.All.Length || kind < 0 || kind >= CinemaSnacks.All[what].Things.Length) return;
            bool all = parts[5] == "1";
            var body = CinemaHands.BodyOf(who);
            CinemaHands.HasThrown(who, all, much);
            // The start is where the hand is, not where the thrower's machine says the eye was
            if (all) Throw(what, kind, much, number, lots, from, speed, body);
            else Handful(what, much, from, speed, body);
        }

        private static void Handful(int what, int much, Vector3 from, Vector3 speed, PlayerBody body)
        {
            if (!CinemaView.IsUp) return;
            if (CinemaSnacks.All[what].Place == "popcorn") CinemaCrumbs.Popcorn(from, speed, 20 * much, 0.85f, body);
            else CinemaCrumbs.Gummies(from, speed, 6 * much, 0.55f, body);
            CinemaSound.Say("throw", from, 0.35f, 1.5f);
        }

        private static void Throw(int what, int kind, int left, int number, int lots, Vector3 from, Vector3 speed, PlayerBody body)
        {
            var snack = CinemaSnacks.All[what];
            var chance = new System.Random(lots);
            float Lot(float a, float b) => a + (b - a) * (float)chance.NextDouble();
            var ahead = new Vector3(speed.x, 0f, speed.z);
            var across = ahead.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, ahead).normalized : Vector3.right;
            var thing = new Thing
            {
                Number = number, What = what, Kind = kind, Left = left, Snack = snack, At = from, Speed = speed, From = body, Lots = chance,
                // Over its top, and a little askew
                Spin = across * Lot(200f, 420f) + Vector3.up * Lot(-120f, 120f) + new Vector3(Lot(-60f, 60f), 0f, Lot(-60f, 60f)),
                Turn = Quaternion.LookRotation(ahead.sqrMagnitude > 0.01f ? ahead : Vector3.forward),
            };
            Dress(thing);
            things.Add(thing);
            CinemaSound.Say("throw", from, 0.45f, 1.5f);
            // Not more than anybody would look at
            if (things.Count(one => one.Number == 0) > MostThings) things.First(one => one.Number == 0).Dies = Time.time;
        }

        private static void Dress(Thing thing)
        {
            if (!CinemaView.IsUp) return;
            Add(thing.Snack.Things[thing.Kind]);
            if (thing.What == 0 && thing.Left > 0) thing.Corn = Add("corn");
            foreach (var bitten in thing.Props) CinemaHands.ShowBites(bitten, thing.Snack, thing.Left);
            Show(thing);

            CinemaProps.Prop Add(string name)
            {
                var prop = CinemaProps.Make(name);
                if (prop != null) thing.Props.Add(prop);
                return prop;
            }
        }

        /// <summary>The server says where a toy lies: one that was thrown a moment ago, or long before one came.</summary>
        public static void Lies(int number, int kind, Vector3 at, float yaw)
        {
            if (kind < 0 || kind >= CinemaSnacks.All[CinemaSnacks.Toy].Things.Length) return;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var known = things.Find(one => one.Number == number);
            if (known == null)
            {
                known = new Thing { Number = number, What = CinemaSnacks.Toy, Kind = kind, Snack = CinemaSnacks.All[CinemaSnacks.Toy], At = at, Turn = turn, Rests = true };
                Dress(known);
                things.Add(known);
                return;
            }
            if (known.Rests && (known.ToAt - at).sqrMagnitude < 0.0025f) return;
            Settle(known, at, turn, ComeSeconds);
        }

        public static void Take(int number)
        {
            var thing = things.Find(one => one.Number == number);
            if (thing == null || number == 0) return;
            foreach (var prop in thing.Props) prop.Remove();
            things.Remove(thing);
        }

        /// <summary>The toy that is meant: one that lies close to where the player looks. 0 for none.</summary>
        public static int ToyAt(Vector3 eye, Vector3 ahead, float reach, float within)
        {
            int best = 0;
            foreach (var thing in things)
            {
                if (thing.Number == 0 || !thing.Rests || (thing.At - eye).sqrMagnitude > reach * reach) continue;
                float off = Vector3.Angle(ahead, thing.At - eye);
                if (off >= within) continue;
                within = off;
                best = thing.Number;
            }
            return best;
        }

        // ---- every frame ----

        /// <summary>The flights. A server without a screen has some too, for its toys.</summary>
        public static void Tick()
        {
            for (int i = things.Count - 1; i >= 0; i--)
            {
                var thing = things[i];
                if (thing.Props.Count == 0 && CinemaProps.Any) Dress(thing);
                if (thing.Settled < 1f) Settling(thing);
                else if (thing.Rests && CinemaTouch.IsKicked(thing.At, out var kick))
                {
                    thing.Rests = false;
                    thing.Late = 0f;
                    thing.Speed = kick + new Vector3(Lot(thing) * 0.5f, 0f, 0f);
                    thing.Spin = new Vector3(Mathf.Sign(kick.z) * 380f, Lot(thing) * 200f, Lot(thing) * 90f);
                    CinemaSound.Say(Knock(thing), thing.At, 0.6f, 2f);
                    if (thing.Number != 0 && Unity.Netcode.NetworkManager.Singleton is { IsServer: true }) CinemaSnacks.ServerStirs(thing.Number);
                }
                else if (!thing.Rests)
                {
                    thing.Late = Mathf.Min(thing.Late + Time.deltaTime, 0.1f);
                    while (thing.Late >= Step && !thing.Rests)
                    {
                        thing.Late -= Step;
                        Fly(thing);
                    }
                }
                float left = thing.Dies - Time.time;
                if (left <= 0f || thing.At.y < -3f)
                {
                    foreach (var prop in thing.Props) prop.Remove();
                    things.RemoveAt(i);
                    continue;
                }
                Show(thing);
                if (left < ShrinkSeconds) foreach (var prop in thing.Props) prop.At.localScale = Vector3.one * (left / ShrinkSeconds);
            }
            Dry();
        }

        private static void Show(Thing thing)
        {
            bool moves = !thing.Rests || thing.Settled < 1f;
            var foot = thing.At - thing.Turn * thing.Snack.Middle;
            foreach (var prop in thing.Props)
            {
                prop.Moves = moves;
                if (!prop.At) continue;
                if (prop == thing.Corn)
                {
                    prop.At.SetPositionAndRotation(foot + thing.Turn * CinemaHands.CornAt(thing.Left, out float wide), thing.Turn);
                    prop.At.localScale = new Vector3(wide, 1f, wide);
                }
                else prop.At.SetPositionAndRotation(foot, thing.Turn);
            }
        }

        private static void Fly(Thing thing)
        {
            var snack = thing.Snack;
            thing.Age += Step;
            thing.Speed.y -= Gravity * Step;
            thing.Speed /= 1f + 0.035f * thing.Speed.magnitude * Step;
            float spin = thing.Spin.magnitude;
            if (spin > 0.1f) thing.Turn = Quaternion.AngleAxis(spin * Step, thing.Spin / spin) * thing.Turn;
            // Full of corn, it loses some on the way.
            if (thing.What == 0 && thing.Left > 0 && CinemaView.IsUp && (int)(thing.Age / 0.045f) != (int)((thing.Age - Step) / 0.045f))
                CinemaCrumbs.Popcorn(thing.At + thing.Turn * Vector3.up * 0.1f, thing.Speed * 0.86f + thing.Turn * Vector3.up * 0.7f, 2, 0.5f, thing.From);

            var move = thing.Speed * Step;
            if (!CinemaTouch.Find(thing.At, move, snack.Radius, thing.Age < 0.35f ? thing.From : null, out var hit))
            {
                thing.At += move;
                return;
            }
            thing.At = hit.At;
            float into = -Vector3.Dot(thing.Speed, hit.Normal);
            var before = thing.Speed;
            var along = thing.Speed + hit.Normal * into;
            thing.Speed = along * (hit.IsSoft ? 0.55f : 0.72f) + hit.Normal * (into * snack.Bounce * (hit.IsSoft ? 0.55f : 1f));
            thing.Spin = Vector3.Cross(hit.Normal, thing.Speed) / snack.Radius * Mathf.Rad2Deg * 0.6f + new Vector3(Lot(thing), Lot(thing), Lot(thing)) * into * 25f;
            if (hit.Who) thing.Speed += CinemaTouch.Off(hit) * 0.5f + Vector3.up * 0.05f;
            if (!thing.HasHit && into > 1.2f)
            {
                thing.HasHit = true;
                Burst(thing, hit, before);
            }
            if (into > 0.5f) CinemaSound.Say(Knock(thing), thing.At, Mathf.Clamp01(into / 6f) * 0.8f + 0.1f, 2f);
            if (hit.Who || hit.Normal.y < 0.7f || thing.Speed.sqrMagnitude > 0.3f) return;

            // Down on its side, or flat
            var up = thing.Turn * snack.Face;
            Vector3 way;
            if (snack.Rolls)
            {
                way = Vector3.ProjectOnPlane(up, hit.Normal);
                way = way.sqrMagnitude < 0.01f ? Vector3.ProjectOnPlane(Vector3.forward, hit.Normal).normalized : way.normalized;
            }
            else way = thing.What == CinemaSnacks.Toy || Vector3.Dot(up, hit.Normal) >= 0f ? hit.Normal : -hit.Normal;
            var turn = Quaternion.FromToRotation(up, way) * thing.Turn;
            var at = thing.At + hit.Normal * (snack.Height - snack.Radius);
            if (thing.What == CinemaSnacks.Toy)
            {
                // They sit up. Where the middle of one is then is where the server says it lies.
                turn = Quaternion.Euler(0f, turn.eulerAngles.y, 0f);
                at = thing.At + hit.Normal * (snack.Middle.y - snack.Radius);
            }
            Settle(thing, at, turn, SettleSeconds);
            if (thing.Number != 0 && Unity.Netcode.NetworkManager.Singleton is { IsServer: true }) CinemaSnacks.ServerRests(thing.Number, at, turn.eulerAngles.y);
        }

        private static float Lot(Thing thing) => thing.Lots == null ? 0f : (float)thing.Lots.NextDouble() * 2f - 1f;

        private static void Settle(Thing thing, Vector3 at, Quaternion turn, float seconds)
        {
            thing.Rests = true;
            thing.From = null;
            thing.Speed = thing.Spin = Vector3.zero;
            thing.FromAt = thing.At;
            thing.FromTurn = thing.Turn;
            thing.ToAt = at;
            thing.ToTurn = turn;
            thing.Settled = 0f;
            thing.SettleIn = seconds;
            if (thing.Number == 0) thing.Dies = Time.time + LieSeconds;
        }

        private static void Settling(Thing thing)
        {
            thing.Settled = Mathf.MoveTowards(thing.Settled, 1f, Time.deltaTime / thing.SettleIn);
            float share = 1f - (1f - thing.Settled) * (1f - thing.Settled);
            thing.At = Vector3.Lerp(thing.FromAt, thing.ToAt, share);
            thing.Turn = Quaternion.Slerp(thing.FromTurn, thing.ToTurn, share);
        }

        // ---- where it hits ----

        private static string Knock(Thing thing) => thing.What == CinemaSnacks.Toy ? "plush" : thing.Snack.Eaten == Snack.Way.Sips ? "cup" : thing.What == 0 ? "tub" : "food";

        private static void Burst(Thing thing, CinemaTouch.Hit hit, Vector3 speed)
        {
            if (!CinemaView.IsUp) return;
            var snack = thing.Snack;
            var away = Vector3.Reflect(speed, hit.Normal) * 0.32f;
            if (thing.What == 0)
            {
                if (thing.Left > 0) CinemaCrumbs.Popcorn(hit.At, away + Vector3.up * 0.6f, Mathf.Min(150, 18 * thing.Left), 1.5f, null);
                thing.Left = 0;
                thing.Corn?.Show(false);
            }
            else if (snack.Eaten == Snack.Way.Handfuls)
            {
                if (thing.Left > 0) CinemaCrumbs.Gummies(hit.At, away + Vector3.up * 0.5f, 6 * thing.Left, 1.1f, null);
                thing.Left = 0;
            }
            else if (snack.Eaten == Snack.Way.Sips && thing.Left > 0)
            {
                var tint = Liquid(thing.What, thing.Kind);
                bool slush = thing.What == 2;
                CinemaCrumbs.Splash(hit.At, hit.Normal, speed, 26 + thing.Left * 5, slush ? 14 : 6, new Color(tint.x, tint.y, tint.z), null);
                if (!hit.Who) Spill(hit, tint, 0.55f + 0.09f * thing.Left);
                CinemaSound.Say("splash", hit.At, 0.7f, 2.5f);
                thing.Left = 0;
            }
            else if (snack.Eaten == Snack.Way.Bites) CinemaCrumbs.Crumble(hit.At, away, 9, 0.8f, snack.Crumbs, null);
        }

        /// <summary>The colour of a drink, and how much of the floor a puddle of it hides.</summary>
        public static Vector4 Liquid(int what, int kind) => what == 1 ? new Vector4(0.055f, 0.018f, 0.006f, 0.82f) : kind == 0 ? new Vector4(0.52f, 0.012f, 0.035f, 0.78f) : new Vector4(0.01f, 0.16f, 0.60f, 0.78f);

        private static void Spill(CinemaTouch.Hit hit, Vector4 color, float size)
        {
            bool level = hit.Normal.y > 0.9f;
            // On something narrow it would hang over the edge.
            if (!level) size *= 0.55f;
            else if (!CinemaTouch.IsWide(hit.At, size * 0.4f)) size *= 0.35f;
            var prop = CinemaProps.Make("Stain");
            if (prop == null) return;
            var up = Mathf.Abs(hit.Normal.y) > 0.9f ? Vector3.forward : Vector3.up;
            // The street's carpet is thicker than the floor it lies on.
            float over = hit.At.z < CinemaPlan.Facade + 0.7f ? 0.018f : 0.004f;
            float down = CinemaTouch.Below(hit.At, hit.Normal, 0.3f);
            prop.At.SetPositionAndRotation(hit.At - hit.Normal * (down - over), Quaternion.LookRotation(hit.Normal, up));
            prop.At.localScale = Vector3.one * size;
            prop.Moves = false;
            stains.Add(new Stain { Prop = prop, Color = color, Born = Time.time, Size = size, Own = Random.value });
            if (stains.Count <= MostStains) return;
            stains[0].Prop.Remove();
            stains.RemoveAt(0);
        }

        /// <summary>Puddles spread at first, and then dry.</summary>
        private static void Dry()
        {
            for (int i = stains.Count - 1; i >= 0; i--)
            {
                var stain = stains[i];
                float age = Time.time - stain.Born, left = 1f - Mathf.InverseLerp(LieSeconds * 0.7f, LieSeconds, age);
                if (left <= 0f || !stain.Prop.Host)
                {
                    stain.Prop.Remove();
                    stains.RemoveAt(i);
                    continue;
                }
                if (age > 1.5f && Time.frameCount % 20 != i % 20) continue;
                float spread = 1f - Mathf.Exp(-age * 5f), wet = 1f - Mathf.InverseLerp(18f, LieSeconds * 0.75f, age);
                var numbers = stain.Prop.Numbers;
                numbers.SetVector(StainColor, new Vector4(stain.Color.x, stain.Color.y, stain.Color.z, stain.Color.w * left));
                numbers.SetVector(StainShape, new Vector4(Mathf.Lerp(0.25f, 1f, spread) * Mathf.Lerp(0.9f, 1f, left), wet, stain.Own, 0f));
            }
        }
    }
}
