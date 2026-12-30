using System.Collections.Generic;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// Who holds what, as this player sees it. Their own thing is low on the right in front of their eyes, that of
    /// others beside them: nobody here has arms. The left mouse button eats and drinks, and held down and let go it
    /// throws. What the server has to say about it is in <see cref="CinemaSnacks"/>.
    /// </summary>
    internal static class CinemaHands
    {
        private const float TapSeconds = 0.24f, AllSeconds = 0.85f, StrongSeconds = 1.35f;
        private const float Lens = 55f;             // degrees: what is held is seen as with a camera of that angle
        private const float Nearer = 0.7f;
        private const float HintSeconds = 11f;
        private const float Chewing = 0.46f;        // of the time a bite takes, until it has got to the mouth

        private sealed class Carried
        {
            public ulong Who;
            public Player Player;
            public int What = -1, Kind, Left;
            public readonly List<CinemaProps.Prop> Props = new List<CinemaProps.Prop>();
            public CinemaProps.Prop Corn;
            public CinemaProps.Prop[] Morsels;      // on their way from the tub to the mouth
            public float Ate = -10f, Since;
            public bool Chewed = true, IsMine, Ends;
            public Snack Snack => CinemaSnacks.All[What];
        }

        private static readonly Dictionary<ulong, Carried> people = new Dictionary<ulong, Carried>();
        private static readonly List<ulong> gone = new List<ulong>();

        private static int money = CinemaSnacks.Allowance;
        private static float moneySince;
        private static bool pressed;
        private static float pressedSince;
        private static float charge;                // how far the hand is drawn back
        private static float away;                  // how far it is out of the picture
        private static float stride;
        private static Quaternion lag = Quaternion.identity;

        /// <summary>What this player holds, or null.</summary>
        public static Snack Mine => TryMine(out var mine) ? mine.Snack : null;
        public static bool IsMineEmpty => TryMine(out var mine) && mine.Snack.IsLeftOver && mine.Left <= 0;

        /// <summary>Dollars. The server counts them, and here they come as they do there.</summary>
        public static int Money => money >= CinemaSnacks.Allowance ? money : Mathf.Min(CinemaSnacks.Allowance, money + (int)((Time.time - moneySince) / CinemaSnacks.DollarSeconds));

        /// <summary>The cinema closes, or its things do: they are made again when there are some.</summary>
        public static void Stop()
        {
            foreach (var one in people.Values) Undress(one);
            pressed = false;
            charge = away = 0f;
        }

        /// <summary>Nobody holds anything.</summary>
        public static void Forget()
        {
            Stop();
            people.Clear();
            money = CinemaSnacks.Allowance;
            moneySince = Time.time;
        }

        private static bool TryMine(out Carried mine)
        {
            var me = PlayerRegistry.LocalPlayer;
            mine = null;
            return me && people.TryGetValue(me.NetworkObjectId, out mine) && mine.What >= 0;
        }

        /// <summary>Whoever has this number, or null.</summary>
        public static Player PlayerOf(ulong who)
        {
            foreach (var player in PlayerRegistry.GetPlayers()) if (player && player.NetworkObjectId == who) return player;
            return null;
        }

        public static PlayerBody BodyOf(ulong who)
        {
            var player = PlayerOf(who);
            return player ? player.PlayerBody : null;
        }

        // ---- news from the server ----

        /// <summary>False if it isn't about snacks.</summary>
        public static bool FromServer(string[] parts)
        {
            int Number(int i) => i < parts.Length && int.TryParse(parts[i], out int value) ? value : 0;
            switch (parts[0])
            {
                case "purse":
                    int before = Money;
                    money = Number(1);
                    moneySince = Time.time - Number(2) / 10f;
                    if (money != before) CinemaSound.Say("till", CinemaSound.Till, 0.5f, 3f);
                    return true;
                case "hold" when parts.Length > 4 && ulong.TryParse(parts[1], out ulong who):
                    Give(who, Number(2), Number(3), Number(4));
                    return true;
                case "bite" when parts.Length > 2 && ulong.TryParse(parts[1], out ulong eater):
                    Bite(eater, Number(2));
                    return true;
                case "fling":
                    CinemaLitter.Flung(parts);
                    return true;
                case "lies" when CinemaSnacks.Read(parts, 3, out var at):
                    CinemaLitter.Lies(Number(1), Number(2), at, Number(6));
                    return true;
                case "gone":
                    CinemaLitter.Take(Number(1));
                    return true;
                default:
                    return false;
            }
        }

        private static void Give(ulong who, int what, int kind, int left)
        {
            if (people.TryGetValue(who, out var one)) Undress(one);
            people.Remove(who);
            if (what < 0 || what >= CinemaSnacks.All.Length || kind < 0 || kind >= CinemaSnacks.All[what].Things.Length) return;
            var player = PlayerOf(who);
            people[who] = one = new Carried { Who = who, Player = player, What = what, Kind = kind, Left = left, Since = Time.time, IsMine = player && player.IsLocalPlayer };
            away = one.IsMine ? 1f : away;      // it comes up from below
            if (!CinemaView.IsUp || !player || !player.PlayerBody) return;
            CinemaSound.Say(what == 1 || what == 2 ? "pour" : what == CinemaSnacks.Toy ? "plush" : "serve", player.PlayerBody.transform.position + Vector3.up * 1.1f, 0.5f, 2f);
            if (what != CinemaSnacks.Toy) CinemaStaff.Served(player.PlayerBody.transform.position);
        }

        private static void Bite(ulong who, int left)
        {
            if (!people.TryGetValue(who, out var one) || one.What < 0) return;
            one.Left = left;
            one.Ends = left <= 0 && one.Snack.Eaten == Snack.Way.Bites;
            // One's own has begun with the click.
            if (!one.IsMine || Time.time - one.Ate > 1f) Begin(one);
        }

        private static void Begin(Carried one)
        {
            one.Ate = Time.time;
            one.Chewed = false;
        }

        /// <summary>It flies already.</summary>
        public static void HasThrown(ulong who, bool all, int much)
        {
            if (!people.TryGetValue(who, out var one)) return;
            if (all)
            {
                Undress(one);
                people.Remove(who);
            }
            else one.Left = Mathf.Max(0, one.Left - much);
        }

        // ---- what it is made of ----

        private static void Dress(Carried one)
        {
            var snack = one.Snack;
            Add(snack.Things[one.Kind]);
            // In front of one's own eyes it is finer.
            if (one.What == 0) one.Corn = (one.IsMine ? Add("corn fine") : null) ?? Add("corn");
            if (snack.Eaten == Snack.Way.Handfuls)
            {
                one.Morsels = new CinemaProps.Prop[one.IsMine ? 6 : 3];
                for (int i = 0; i < one.Morsels.Length; i++)
                {
                    one.Morsels[i] = CinemaProps.Make(one.What == 0 ? "kernel " + i % CinemaCrumbs.Kernels : "gummy");
                    one.Morsels[i]?.Show(false);
                }
            }

            CinemaProps.Prop Add(string name)
            {
                var prop = CinemaProps.Make(name);
                if (prop == null) return null;
                one.Props.Add(prop);
                ShowBites(prop, snack, one.Left);
                return prop;
            }
        }

        private static void Undress(Carried one)
        {
            foreach (var prop in one.Props) prop.Remove();
            one.Props.Clear();
            one.Corn = null;
            if (one.Morsels != null) foreach (var morsel in one.Morsels) morsel?.Remove();
            one.Morsels = null;
        }

        private static readonly Vector4[] bites = new Vector4[4];

        /// <summary>Takes away as much of it as has been eaten.</summary>
        public static void ShowBites(CinemaProps.Prop prop, Snack snack, int left)
        {
            if (snack.Eaten != Snack.Way.Bites) return;
            for (int i = 0; i < bites.Length; i++) bites[i] = i < snack.Portions - left ? snack.Bites[i] : Vector4.zero;
            prop.Bite(bites, Color.Lerp(snack.Crumbs, Color.white, 0.35f));
        }

        /// <summary>Where the popcorn is in its tub: it sinks, and a tub is narrower further down.</summary>
        public static Vector3 CornAt(int left, out float wide)
        {
            float eaten = 1f - Mathf.Clamp01(left / 8f);
            wide = 0.92f - 0.09f * eaten;
            return new Vector3(0f, 0.169f - 0.088f * eaten, 0f);
        }

        // ---- every frame ----

        public static void Tick()
        {
            if (TryMine(out var mine)) Use(mine);
            else pressed = false;
        }

        private static bool CanUse => InputUtils.IsGameplayInputAllowed() && !GlobalStateManager.UIState.IsGameMouseInputBlocked && !GlobalStateManager.UIState.IsClickClaimed && !MOTDUI.IsAnyOverlayVisible && !CinemaPlay.IsPlaying;

        private static void Use(Carried mine)
        {
            bool can = CanUse, down = can && InputManager.TrackAction.IsInProgress();
            if (down && !pressed) pressedSince = Time.unscaledTime;
            bool released = pressed && !down && can;
            pressed = down;
            if (!released) return;
            float held = Time.unscaledTime - pressedSince;
            if (held < TapSeconds) Eat(mine);
            else Fling(mine, held);
        }

        private static float BiteSeconds(Snack snack) => snack.Eaten == Snack.Way.Sips ? 1.25f : snack.Eaten == Snack.Way.Hugs ? 0.55f : 0.8f;

        private static void Eat(Carried mine)
        {
            if (Time.time - mine.Ate < BiteSeconds(mine.Snack) * 0.8f || mine.Ends || IsMineEmpty) return;
            Begin(mine);
            Cinema.Ask("bite");
        }

        private static bool ThrowsAll(Carried mine, float held) => mine.Snack.Eaten != Snack.Way.Handfuls || mine.Left <= 0 || held > AllSeconds;

        private static void Fling(Carried mine, float held)
        {
            bool all = ThrowsAll(mine, held);
            var eye = CinemaLook.Eye;
            var ahead = CinemaLook.Ahead;
            var side = Vector3.Cross(Vector3.up, ahead).normalized;
            float from = mine.Snack.Eaten == Snack.Way.Handfuls ? AllSeconds : TapSeconds;
            float strength = all ? Mathf.Lerp(4.5f, CinemaSnacks.Hardest, Mathf.InverseLerp(from, from + StrongSeconds - TapSeconds, held)) : 7.4f;
            var speed = (ahead + Vector3.up * 0.14f).normalized * strength;
            var me = PlayerRegistry.LocalPlayer;
            if (me.PlayerBody && me.PlayerBody.Rigidbody) speed += Vector3.ProjectOnPlane(Moving(me.PlayerBody), Vector3.up) * 0.7f;
            Cinema.Ask("fling|" + (all ? 1 : 0) + "|" + CinemaSnacks.Write(eye + ahead * 0.34f + side * 0.15f + Vector3.down * 0.12f) + "|" + CinemaSnacks.Write(speed));
        }

        private static Vector3 lastPlace, moving;

        // A client's bodies are moved from outside, and have no speed of their own.
        private static Vector3 Moving(PlayerBody body) => moving;

        public static void LateTick()
        {
            float seconds = Time.deltaTime;
            var me = PlayerRegistry.LocalPlayer;
            if (me && me.PlayerBody && seconds > 0f)
            {
                var place = me.PlayerBody.transform.position;
                var step = (place - lastPlace) / seconds;
                moving = step.sqrMagnitude > 150f ? Vector3.zero : Vector3.Lerp(moving, step, 1f - Mathf.Exp(-seconds * 12f));
                lastPlace = place;
            }
            if (!CinemaProps.Any) return;
            foreach (var one in people.Values)
            {
                if (!one.Player) one.Player = PlayerOf(one.Who);
                if (!one.Player) { gone.Add(one.Who); continue; }
                one.IsMine = one.Player.IsLocalPlayer;
                if (one.Props.Count == 0) Dress(one);
                float t = (Time.time - one.Ate) / BiteSeconds(one.Snack);
                if (!one.Chewed && t > Chewing) Chew(one);
                if (one.Ends && t >= 1f) { gone.Add(one.Who); continue; }
                if (one.IsMine) PlaceMine(one, t, seconds);
                else PlaceOther(one, t);
                if (one.Corn != null)
                {
                    // It is gone from the tub a moment after the hand has been in it.
                    one.Corn.Show(one.Left > 0 && one.Props[0].Host.activeSelf);
                    one.Corn.At.position = one.Props[0].At.TransformPoint(CornAt(one.Left, out float wide));
                    one.Corn.At.localScale = new Vector3(wide, 1f, wide);
                }
            }
            foreach (ulong who in gone)
            {
                Undress(people[who]);
                people.Remove(who);
            }
            gone.Clear();
        }

        /// <summary>It has got to the mouth.</summary>
        private static void Chew(Carried one)
        {
            one.Chewed = true;
            var snack = one.Snack;
            var body = one.Player.PlayerBody;
            if (!body) return;
            var mouth = one.IsMine ? CinemaLook.Eye + CinemaLook.Ahead * 0.22f + Vector3.down * 0.1f : body.transform.position + body.transform.rotation * new Vector3(0f, 1.62f, 0.24f);
            CinemaSound.Say(snack.Eaten == Snack.Way.Sips ? "sip" : snack.Eaten == Snack.Way.Hugs ? "squeak" : one.What == 0 ? "crunch" : "chew", mouth, one.IsMine ? 0.5f : 0.7f, 1.2f);
            foreach (var prop in one.Props) ShowBites(prop, snack, one.Left);
            if (snack.Eaten == Snack.Way.Bites) CinemaCrumbs.Crumble(mouth, Vector3.down * 0.3f, 5, 0.25f, snack.Crumbs, body);
            else if (one.What == 0 && Random.value < 0.5f) CinemaCrumbs.Popcorn(mouth, Vector3.down * 0.2f, 1, 0.35f, body);
        }

        // Up to the mouth, there for a moment, and down again
        private static float Lift(Snack snack, float t)
        {
            if (t <= 0f || t >= 1f) return 0f;
            float down = snack.Eaten == Snack.Way.Sips ? 0.74f : 0.6f;
            return t < 0.38f ? Mathf.SmoothStep(0f, 1f, t / 0.38f) : t < down ? 1f : Mathf.SmoothStep(1f, 0f, (t - down) / (1f - down));
        }

        private static void PlaceMine(Carried one, float t, float seconds)
        {
            var camera = CinemaLook.Lens;
            bool seen = camera && one.Player.PlayerBody;
            foreach (var prop in one.Props) prop.Show(seen);
            if (!seen) return;
            var snack = one.Snack;
            var eye = camera.transform;
            float narrower = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2f) / Mathf.Tan(Lens * Mathf.Deg2Rad / 2f);
            float lift = Lift(snack, t);

            // It swings along with every step and comes a little late when one turns.
            float speed = new Vector2(moving.x, moving.z).magnitude;
            stride += speed * seconds * 2.6f;
            float walks = Mathf.Clamp01(speed / 4f);
            lag = Quaternion.Slerp(lag, eye.rotation, 1f - Mathf.Exp(-seconds * 13f));
            var behind = (Quaternion.Inverse(eye.rotation) * lag).eulerAngles;
            var sway = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(0f, behind.y), -12f, 12f), Mathf.Clamp(Mathf.DeltaAngle(0f, behind.x), -12f, 12f));
            var offset = new Vector3(Mathf.Sin(stride) * 0.007f * walks + sway.x * 0.0016f, -Mathf.Abs(Mathf.Cos(stride)) * 0.009f * walks - sway.y * 0.0016f + Mathf.Sin(Time.time * 1.3f) * 0.0015f, 0f);

            // Drawn back to throw. In a seat it is out of the way of the film.
            float held = pressed ? Time.unscaledTime - pressedSince : 0f;
            bool draws = pressed && held > TapSeconds;
            charge = Mathf.MoveTowards(charge, draws ? ThrowsAll(one, held) ? 1f : 0.45f : 0f, seconds * (draws ? 3.2f : 7f));
            bool sits = Cinema.LocalSeat >= 0;
            away = Mathf.MoveTowards(away, CinemaPlay.IsPlaying ? 1f : sits && lift <= 0f && !pressed ? 0.24f : 0f, seconds * 3.4f);
            offset += new Vector3(0.05f, 0.085f, -0.07f) * Mathf.SmoothStep(0f, 1f, charge);
            offset += new Vector3(0.06f, -0.34f, 0f) * Mathf.SmoothStep(0f, 1f, away);

            var at = Vector3.Lerp(snack.View, snack.Mouth, lift) + offset * (1f - lift * 0.8f);
            var turn = Quaternion.Slerp(Quaternion.Euler(snack.ViewTurn), Quaternion.Euler(snack.MouthTurn), lift) * Quaternion.Euler(-24f * charge, 0f, 0f);
            foreach (var prop in one.Props)
            {
                prop.At.SetPositionAndRotation(eye.TransformPoint(at), eye.rotation * turn);
                prop.Hold(narrower, Nearer);
            }
            if (one.Morsels == null) return;
            var top = at + turn * new Vector3(0f, one.What == 0 ? 0.17f : 0.15f, 0f);
            for (int i = 0; i < one.Morsels.Length; i++)
            {
                if (!Morsel(one, i, t, out float share, out float size)) continue;
                // From the tub to under the chin, each on a way of its own
                var way = Vector3.Lerp(top + new Vector3(Odd(i, 1) * 0.05f, 0f, Odd(i, 2) * 0.05f), new Vector3(Odd(i, 3) * 0.018f, -0.125f, 0.15f), share) + Vector3.up * (Mathf.Sin(share * Mathf.PI) * (0.045f + 0.02f * Odd(i, 4)));
                one.Morsels[i].At.SetPositionAndRotation(eye.TransformPoint(way), Quaternion.Euler(share * 300f * Odd(i, 5), i * 70f, share * 200f));
                one.Morsels[i].At.localScale = Vector3.one * size;
                one.Morsels[i].Hold(narrower, Nearer);
            }
        }

        private static void PlaceOther(Carried one, float t)
        {
            var body = one.Player.PlayerBody;
            foreach (var prop in one.Props) prop.Show(body);
            if (!body)
            {
                if (one.Morsels != null) foreach (var morsel in one.Morsels) morsel?.Show(false);
                return;
            }
            var snack = one.Snack;
            float lift = Lift(snack, t);
            var place = body.transform;
            bool sips = snack.Eaten == Snack.Way.Sips, bites = snack.Eaten == Snack.Way.Bites;
            var hand = new Vector3(0.27f, bites ? 1.14f : 1.02f, 0.37f);
            var mouth = sips ? new Vector3(0.05f, 1.37f, 0.35f) : bites ? new Vector3(0.05f, 1.55f, 0.31f) : new Vector3(0.18f, 1.16f, 0.36f);
            var at = place.position + place.rotation * Vector3.Lerp(hand, mouth, lift);
            // A doughnut and a pretzel show their better side to the others.
            var turn = place.rotation * Quaternion.Euler(Mathf.Lerp(one.What == 4 || one.What == 5 ? 62f : 0f, sips ? -18f : bites ? -10f : -8f, lift), one.What == CinemaSnacks.Toy ? 20f : one.What == 3 || one.What == 7 ? 70f : 0f, 0f);
            foreach (var prop in one.Props) prop.At.SetPositionAndRotation(at, turn);
            if (one.Morsels == null) return;
            var top = at + turn * new Vector3(0f, 0.17f, 0f);
            var to = place.position + place.rotation * new Vector3(0f, 1.6f, 0.2f);
            for (int i = 0; i < one.Morsels.Length; i++)
            {
                if (!Morsel(one, i, t, out float share, out float size)) continue;
                one.Morsels[i].At.position = Vector3.Lerp(top, to, share) + Vector3.up * (Mathf.Sin(share * Mathf.PI) * 0.05f) + place.right * (Odd(i, 1) * 0.03f);
                one.Morsels[i].At.localScale = Vector3.one * size;
            }
        }

        /// <summary>A number of its own between -1 and 1.</summary>
        private static float Odd(int i, int k) => Mathf.Repeat(Mathf.Sin(i * 12.99f + k * 78.23f) * 437.58f, 1f) * 2f - 1f;

        private static bool Morsel(Carried one, int i, float t, out float share, out float size)
        {
            share = (t - 0.08f - 0.025f * i) / 0.34f;
            size = 0.0145f;
            bool flies = one.Morsels[i] != null && share > 0f && share < 1f;
            one.Morsels[i]?.Show(flies);
            return flies;
        }

        // ---- what to say about it ----

        /// <summary>What the keys do with it, for as long as that is news. Null: nothing.</summary>
        public static string Hint()
        {
            if (!TryMine(out var mine)) return null;
            var snack = mine.Snack;
            const string key = "{press,press:Track}";
            if (pressed)
            {
                float held = Time.unscaledTime - pressedSince;
                if (held < TapSeconds) return null;
                return ThrowsAll(mine, held) ? "Let go to throw it" : "Let go to throw a handful, or keep holding to throw it all";
            }
            if (snack.IsLeftOver && mine.Left <= 0) return Time.time - mine.Ate < HintSeconds ? "It's empty. Hold " + key + " and let go to throw it" : null;
            if (Time.time - mine.Since > HintSeconds) return null;
            string verb = snack.Eaten == Snack.Way.Sips ? "drink" : snack.Eaten == Snack.Way.Hugs ? "squeeze it" : "eat";
            return key + " to " + verb + ", hold and let go to throw";
        }
    }
}
