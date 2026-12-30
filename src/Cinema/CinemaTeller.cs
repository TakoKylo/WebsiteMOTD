using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace WebsiteMOTD
{
    /// <summary>
    /// The All-Seeing Goalie, in the corner beside the entrance. Whoever asks is looked at, then the ball is, and then a
    /// card comes out of the slot with what was in it. Everybody there sees the same, and whoever asked gets the card
    /// before their eyes. The goalie is one of the game's own, made as the staff are (see <see cref="CinemaStaff"/>).
    ///
    ///   client to server:   fortune
    ///   server to clients:  fortune|who asked|which one|number of the card
    /// </summary>
    internal static class CinemaTeller
    {
        private const float Looks = 1f, Sees = 4.5f, Drops = 5.3f;                      // seconds: from here on into the ball, the flash, the card
        private const float Taken = 1.1f, ReachSeconds = 0.55f, ReadSeconds = 14f;      // after it has come out: when it is taken, how long that takes, how long it is held
        private const float Busy = Drops + Taken + ReachSeconds;                        // then the next can ask

        private const int Each = 5;
        private static readonly string[] Pictures = { "The Hat Trick", "The Five-Hole", "The Hero", "The Wall", "The Penguin", "The Box", "The Ghost", "The Breakaway" };

        /// <summary>Five for each picture. A card has room for about ninety letters.</summary>
        private static readonly string[] Fortunes =
        {
            "Good things come in threes. So will your goals.",
            "Hats will rain on you. Bring a big bag.",
            "Your third try will be the one. Don't stop after two.",
            "Somebody will throw their hat for you. They will want it back.",
            "Two are in your stick. The third is in your heart.",

            "Look low and in the middle. That is where your luck is.",
            "Something will slip between your pads. With luck it isn't the puck.",
            "A small gap will open. Don't think. Shoot.",
            "A goalie will open a door for you. Go through it.",
            "Keep your pads together this week.",

            "Late in the third, everybody will look at you.",
            "A stranger will shout your name. They will get it wrong.",
            "You will win it in overtime, in off your own helmet.",
            "Great deeds await you. Practice first.",
            "Your next pass will be better than your next shot.",

            "Nothing will get past you today, not even a rumor.",
            "You will stop something important with your face.",
            "Stand still and good things will hit you.",
            "Your goalie thinks highly of you. Skate back and say thanks.",
            "A puck is coming. Don't duck.",

            "You will slide further than you planned.",
            "It will be cold. You will love it.",
            "Waddle now. Fly later.",
            "Somebody in black and white is watching your popcorn.",
            "You are very graceful, but only on ice.",

            "Two quiet minutes are coming. You have earned them.",
            "It was a clean hit. Nobody will believe you.",
            "The referee saw that.",
            "You will make a friend in the penalty box.",
            "Keep your stick down and your chin up.",

            "There is somebody behind you. It's the backcheck.",
            "You will lose the puck and find it in the net.",
            "Your ping will come to haunt you.",
            "Seat F13 only looks empty.",
            "An old teammate will come back from the bench.",

            "The ice will open before you. Skate.",
            "Soon you will be alone with a goalie. Be nice.",
            "Don't look back. They are closer than you think.",
            "A long pass will find you when you least expect it.",
            "When in doubt, shoot high.",
        };

        /// <summary>A place in the cabinet or on it: to the right, up from the floor, and out of the glass, as one sees it from the front.</summary>
        private static Vector3 At(float right, float up, float before) => new Vector3(CinemaPlan.TellerFront + before, CinemaPlan.Deck + up, CinemaPlan.TellerZ + right);

        private static readonly Vector3 StandAt = At(0f, 0f, 0.72f), Ball = At(0f, CinemaPlan.TellerBallUp, -CinemaPlan.TellerBallBack), Feet = At(0f, 0.17f, -0.64f);

        // ---- server ----

        private const float ServerReach = 3.5f;

        private static readonly List<int> told = new List<int>();       // what has been told lately
        private static float busyUntil;
        private static int cards;

        public static void ServerStop()
        {
            told.Clear();
            busyUntil = 0f;
            cards = 0;
        }

        public static void FromClient(Player player)
        {
            float now = Time.unscaledTime;
            var body = player.PlayerBody;
            if (now < busyUntil || !body || (body.transform.position - StandAt).sqrMagnitude > ServerReach * ServerReach) return;
            busyUntil = now + Busy;
            int which;
            do which = Random.Range(0, Fortunes.Length);
            while (told.Contains(which) || told.Count > 0 && told[told.Count - 1] / Each == which / Each);
            told.Add(which);
            if (told.Count > Fortunes.Length * 2 / 3) told.RemoveAt(0);
            Cinema.ServerTell("fortune|" + player.NetworkObjectId + "|" + which + "|" + ++cards);
        }

        // ---- on this machine ----

        private const float Reach = 1.35f, Facing = 62f, Hears = 4.2f;      // metres to ask from, degrees, and metres to hear what others are told
        private const float Notices = 5.5f, Away = 2.7f;                    // metres: who the goalie looks up for, and how far one gets with a card before it is put away

        /// <summary>One that is out, or was. There are two: while one is still being read, the next comes out.</summary>
        private sealed class Card
        {
            public CinemaCanvas Print;
            public CinemaProps.Prop Prop;
            public ulong Who;
            public int Which = -1;
            public float Since;             // when it comes out of the slot
            public float AwayAt = -1f;      // when it was put away, -1 before that
            public bool HasDropped;
        }

        private static readonly Card[] deck = { new Card(), new Card() };
        private static float askedAt = -100f, leftAt = -100f;
        private static ulong asker;
        private static int which;
        private static bool hasFlashed;

        private static float Since => Time.unscaledTime - askedAt;
        private static bool IsRunning => Since < Busy;

        private static bool IsMine(ulong who) => PlayerRegistry.LocalPlayer && PlayerRegistry.LocalPlayer.NetworkObjectId == who;

        public static void FromServer(string[] parts)
        {
            if (parts.Length < 4 || !ulong.TryParse(parts[1], out ulong who) || !int.TryParse(parts[2], out int one) || !int.TryParse(parts[3], out int number) || one < 0 || one >= Fortunes.Length) return;
            asker = who;
            which = one;
            askedAt = Time.unscaledTime;
            hasFlashed = false;
            if (!IsReady) return;
            var card = deck[number & 1];
            card.Who = who;
            card.Which = one;
            card.Since = askedAt + Drops;
            card.AwayAt = -1f;
            card.HasDropped = false;
            card.Prop.Show(false);
            Print(card, number);
            CinemaSound.Say("teller-shimmer", Ball, 0.5f, 1.6f);
        }

        /// <summary>Nobody has asked for anything.</summary>
        public static void Forget()
        {
            askedAt = -100f;
            foreach (var card in deck)
            {
                card.Which = -1;
                card.Prop?.Show(false);
            }
        }

        // ---- what it is made of ----

        private const float Small = 0.76f;          // so much of the game's own goalies fits into the cabinet
        private const int CardW = 800, CardH = 1280;        // dots, one side

        private static readonly int Printed = Shader.PropertyToID("_Color"), More = Shader.PropertyToID("_More");
        private static readonly Color Cream = new Color(0.955f, 0.915f, 0.81f), Violet = new Color(0.29f, 0.12f, 0.47f), Gold = new Color(0.72f, 0.51f, 0.17f), Ink = new Color(0.12f, 0.08f, 0.16f), Red = new Color(0.74f, 0.13f, 0.14f);
        private static readonly Vector3 Ice = new Vector3(0.34f, 0.72f, 1f);

        private static CinemaStaff.Worker goalie;
        private static bool hiring;
        private static CinemaProps.Prop puck, sparks, eye;
        private static Renderer[] glow;
        private static MaterialPropertyBlock block;
        private static Texture prints;              // the sheet with the pictures on the cards
        private static readonly Rect[] cells = new Rect[CinemaPlan.Tarots + 1];

        private static bool IsReady => deck[0].Prop != null;

        public static void Start()
        {
            if (!CinemaProps.Any || !CinemaProps.Piece("Backdrop", out var square, out var paint)) return;
            for (int i = 0; i < cells.Length; i++)
            {
                if (!CinemaProps.Piece(i < CinemaPlan.Tarots ? "tarot " + i : "fortune back", out var mesh, out var material)) return;
                prints = material.GetTexture(Printed);
                var at = mesh.uv;
                cells[i] = Rect.MinMaxRect(at.Min(p => p.x), at.Min(p => p.y), at.Max(p => p.x), at.Max(p => p.y));
            }
            puck = CinemaProps.Make("crystal puck");
            sparks = CinemaProps.Make("crystal sparks");
            eye = CinemaProps.Make("seeing eye");
            foreach (var card in deck)
            {
                card.Prop = CinemaProps.Make("fortune card");
                if (card.Prop == null) return;
                card.Print = new CinemaCanvas("fortune", CardW * 2, CardH, square, paint);
                card.Prop.Numbers.SetTexture(Printed, card.Print.Sheet);
                card.Prop.Show(false);
            }
            block ??= new MaterialPropertyBlock();
            glow = CinemaView.Root.Find("Lobby/Teller glow") is { } halos && halos ? halos.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            power = 0f;
            hiring = true;
            Hire();
        }

        public static void Stop()
        {
            hiring = false;
            goalie?.Leave();
            goalie = null;
            foreach (var card in deck)
            {
                card.Print?.Remove();
                card.Print = null;
                card.Prop = null;
            }
            puck = sparks = eye = null;
            glow = null;
            prints = null;
            guest = null;
        }

        private static void Hire()
        {
            // Cut to the pattern of a player. Who has only just joined may not have seen one yet.
            var pattern = PlayerRegistry.LocalPlayer ? PlayerRegistry.LocalPlayer : PlayerRegistry.GetPlayers().FirstOrDefault(player => player);
            if (!pattern) return;
            hiring = false;
            try
            {
                var gold = CinemaStaff.Color(0xc8962e);
                goalie = CinemaStaff.Make(pattern, CinemaStaff.Color(0xa3182e), CinemaStaff.Color(0x1a1440), -1, 1030, CinemaStaff.Color(0xf2efe6), 526, 1540, Light);
                CinemaStaff.Dye(goalie, "Helmet", gold, 0.7f);
                CinemaStaff.Dye(goalie, "Cage", CinemaStaff.Color(0xefe8d8), 0.7f);
                CinemaStaff.Button(goalie, gold);
                // A collar
                CinemaStaff.Patch(goalie, 0.007f, gold, 0.6f, new Vector4(0f, 1f, 0f, -0.545f));
                goalie.Size = Small;
                goalie.Body.localScale = Vector3.one * Small;
                goalie.Yaw = Yaw;
                CinemaStaff.Wear(goalie, "wear 14", goalie.Head, new Vector3(0f, 0.035f, 0f), Quaternion.Euler(-4f, 0f, 0f), 1.25f);     // over a helmet
                // Behind glass, in a box: the rink's lamp would throw their shadow through its walls.
                foreach (var part in goalie.Body.GetComponentsInChildren<Renderer>(true)) part.shadowCastingMode = ShadowCastingMode.Off;
                foreach (var worn in goalie.Clothes) foreach (var part in worn.Prop.Host.GetComponentsInChildren<Renderer>(true)) part.shadowCastingMode = ShadowCastingMode.Off;
                Pose(0f);
            }
            catch (Exception e)
            {
                // Another build of the game may have other players. The ball sees everything without one, too.
                Plugin.LogError("Cinema: the fortune teller's cabinet is empty: " + e.Message);
                goalie?.Leave();
                goalie = null;
            }
        }

        // ---- the card ----

        private const float LineWide = 670f;

        private static void Print(Card card, int number)
        {
            var on = card.Print;
            const float mid = CardW / 2f;
            int picture = card.Which / Each;
            on.Begin();
            on.Picture(prints, new Rect(CardW, 0f, CardW, CardH), cells[CinemaPlan.Tarots], Color.white);
            on.Plain(new Rect(0f, 0f, CardW, CardH), Cream);
            Frame(22f, 5f, Gold, 26f);
            Frame(36f, 2.5f, Violet, 16f);
            on.Write("THE ALL-SEEING GOALIE", mid, 58f, 37f, Violet, 0.5f, 640f);
            on.Picture(prints, new Rect(mid - 312f, 114f, 624f, 643f), cells[picture], Color.white, 14f);

            string text = CinemaLetters.Spell(Fortunes[card.Which]);
            float size = 64f;
            var lines = Wrap(text, LineWide / size);
            if (lines.Count > 3) lines = Wrap(text, LineWide / (size = 52f));
            float y = 912f - lines.Count * size * 0.6f + size * 0.1f;
            foreach (string line in lines)
            {
                on.Write(line, mid, y, size, Ink, 0.5f, LineWide);
                y += size * 1.2f;
            }

            on.Plain(new Rect(mid - 250f, 1063f, 500f, 3f), Gold);
            on.Write("YOUR LUCKY NUMBERS", mid, 1082f, 25f, Violet, 0.5f);
            // The same for everybody who sees this card
            var luck = new System.Random(number * 7919 + card.Which);
            var numbers = Enumerable.Range(1, 99).OrderBy(_ => luck.Next()).Take(3).OrderBy(n => n).ToArray();
            for (int i = 0; i < numbers.Length; i++) on.Write(numbers[i].ToString(), mid + (i - 1) * 150f, 1119f, 62f, Red, 0.5f);
            on.Write("PUCK PALACE  -  NO. " + number.ToString("0000"), mid, 1204f, 20f, Violet, 0.5f);
            on.End();

            void Frame(float from, float thick, Color color, float corner)
            {
                on.Plain(new Rect(from, from, CardW - 2f * from, CardH - 2f * from), color, corner);
                on.Plain(new Rect(from + thick, from + thick, CardW - 2f * (from + thick), CardH - 2f * (from + thick)), Cream, corner - thick);
            }
        }

        /// <summary>Into as few lines as there have to be, and none much shorter than the others. most: for letters of height 1.</summary>
        private static List<string> Wrap(string text, float most)
        {
            var words = text.Split(' ');
            var best = Lines(most);
            for (float wide = most * 0.97f; wide > most * 0.4f; wide *= 0.97f)
            {
                var narrower = Lines(wide);
                if (narrower.Count > best.Count) break;
                best = narrower;
            }
            return best;

            List<string> Lines(float wide)
            {
                var lines = new List<string>();
                foreach (string word in words)
                    if (lines.Count > 0 && CinemaCanvas.Width(lines[lines.Count - 1] + " " + word) <= wide) lines[lines.Count - 1] += " " + word;
                    else lines.Add(word);
                return lines;
            }
        }

        // ---- every frame ----

        private const float Yaw = 90f;              // out of the glass
        private static PlayerBody guest;            // who the goalie looks at
        private static float power, awake;          // of the ball, and of the goalie
        private static float turned;                // of the puck in the ball, in degrees

        public static void LateTick()
        {
            if (hiring) Hire();
            if (!IsReady) return;
            float seconds = Mathf.Min(Time.unscaledDeltaTime, 0.1f), since = Since;
            if (!hasFlashed && since >= Sees && since < Busy)
            {
                hasFlashed = true;
                if (goalie != null) goalie.NodSince = Time.time + 0.35f;
                CinemaSound.Say("teller-ding", Ball, 0.5f, 1.6f);
            }
            foreach (var card in deck) if (card.Which >= 0) Place(card, seconds);
            if (!CinemaLook.Eye.SeesLobby()) return;

            FindGuest();
            awake = Mathf.MoveTowards(awake, guest || since < Busy ? 1f : 0f, seconds / 0.7f);
            float to = since < Looks ? 0.5f : since < Sees ? 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 5f, 0.3f) + 0.35f * Mathf.InverseLerp(Looks, Sees, since) : Mathf.Lerp(0.1f, 0.3f, awake);
            power = Mathf.Lerp(power, to, 1f - Mathf.Exp(-seconds * 4f));
            Pose(seconds);
            ShineBall(seconds);
            Roll();
        }

        /// <summary>What there is of the flash.</summary>
        private static float Flash => Since >= Sees && Since < Sees + 1.5f ? Mathf.Exp(-(Since - Sees) / 0.2f) : 0f;

        private static void FindGuest()
        {
            PlayerBody next = null;
            float least = Notices;
            foreach (var body in PlayerRegistry.GetPlayerBodies())
            {
                if (!body) continue;
                float away = (body.transform.position - StandAt).magnitude - (body == guest ? 0.8f : 0f);
                if (away >= least) continue;
                least = away;
                next = body;
            }
            guest = next;
        }

        private static void Pose(float seconds)
        {
            if (goalie == null) return;
            float since = Since;
            bool sees = since >= Looks && since < Sees;
            var who = IsRunning ? CinemaHands.BodyOf(asker) : null;
            if (!who) who = guest;
            // Not quite down to the ball, or the hat would be before the face. Nobody there: asleep over it.
            var eyes = sees ? Ball + new Vector3(0.45f, 0.18f, 0f) : who ? who.transform.position + Vector3.up * 1.75f : Ball;
            goalie.Stoop = Mathf.Lerp(goalie.Stoop, sees ? 5f : who ? 0f : 13f, 1f - Mathf.Exp(-seconds * (who ? 5f : 1.6f)));
            CinemaStaff.Pose(goalie, Feet, Yaw, eyes, sees ? 1.3f * Mathf.Sin((since - Looks) * 2.7f) : 0f, seconds);
        }

        /// <summary>The light of the cabinet, and that of the ball from below.</summary>
        private static void Light(Vector4[] into)
        {
            var face = Feet + Vector3.up * (1.6f * Small);
            CinemaLight.LightAt(face, into);
            var from = (Ball - face).normalized;
            float strength = 0.75f * power + 1.5f * Flash;
            for (int c = 0; c < 3; c++) into[c] += new Vector4(from.x, from.y, from.z, 0.3f) * (Ice[c] * strength);
        }

        private static void ShineBall(float seconds)
        {
            float flash = Flash, bright = power + 2.2f * flash;
            turned = Mathf.Repeat(turned + seconds * (18f + 620f * power * power), 3600f);
            puck?.At.SetPositionAndRotation(Ball, Quaternion.Euler(24f * Mathf.Sin(Time.time * 0.7f), turned, 20f + 8f * Mathf.Sin(Time.time * 0.9f)));
            if (puck != null) puck.Glow = Ice * (0.9f * bright);
            if (sparks != null)
            {
                sparks.At.SetPositionAndRotation(Ball, Quaternion.Euler(14f * Mathf.Sin(Time.time * 1.1f), -turned * 0.6f, 0f));
                sparks.At.localScale = Vector3.one * Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, power * 1.2f));
                sparks.Glow = (Ice + Vector3.one * 0.5f) * (2.2f * bright);
            }
            block.SetFloat(More, 0.15f + 1.1f * power + 3.2f * flash);
            foreach (var halo in glow) if (halo) halo.SetPropertyBlock(block);
        }

        // The white of the eye on the roof: half as wide, high and deep as it is
        private static readonly Vector3 White = new Vector3(0.112f, 0.062f, 0.03f);

        /// <summary>The eye on the roof looks at whoever looks at it. While the goalie sees something, it goes round.</summary>
        private static void Roll()
        {
            if (eye == null) return;
            var middle = At(0f, CinemaPlan.TellerEyeUp, -CinemaPlan.TellerEyeBack);
            var to = (CinemaLook.Eye - middle).normalized;
            float since = Since, round = since > Looks && since < Sees ? Mathf.SmoothStep(0f, 1f, Mathf.Min(since - Looks, Sees - since) / 0.4f) : 0f, a = (since - Looks) * 7.2f;
            float x = Mathf.Lerp(Mathf.Clamp(to.z * 0.075f, -0.056f, 0.056f), 0.05f * Mathf.Sin(a), round), y = Mathf.Lerp(Mathf.Clamp(to.y * 0.03f, -0.014f, 0.012f), 0.013f * Mathf.Cos(a), round);
            rolled = Vector2.Lerp(rolled, new Vector2(x, y), 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
            float deep = White.z * Mathf.Sqrt(Mathf.Max(0.05f, 1f - rolled.x * rolled.x / (White.x * White.x) - rolled.y * rolled.y / (White.y * White.y)));
            var straight = new Vector3(deep / (White.z * White.z), rolled.y / (White.y * White.y), rolled.x / (White.x * White.x));
            eye.At.SetPositionAndRotation(middle + new Vector3(deep - 0.004f, rolled.y, rolled.x), Quaternion.LookRotation(straight));
        }

        private static Vector2 rolled;

        // ---- a card on its way ----

        private const float Out = 0.15f, Slopes = 9f;       // metres that stick out of the slot, and degrees down to the tray
        private const float Lens = 55f, Nearer = 0.7f;      // as CinemaHands holds things
        private static readonly Vector3 InSight = new Vector3(-0.012f, -0.016f, 0.375f);        // from the eye
        private static readonly Vector3 ToRead = new Vector3(0.20f, 0.29f, 0.27f);              // the light in this corner is dim and red

        private static Quaternion lag = Quaternion.identity;

        private static void Place(Card card, float seconds)
        {
            float now = Time.unscaledTime, since = now - card.Since;
            var body = CinemaHands.BodyOf(card.Who);
            bool isMine = IsMine(card.Who);
            var camera = isMine ? CinemaLook.Lens : null;
            if (since < 0f)
            {
                card.Prop.Show(false);
                return;
            }
            if (!card.HasDropped)
            {
                card.HasDropped = true;
                CinemaSound.Say("booth-drop", SlotAt, 0.55f, 1.5f);
            }
            if (card.AwayAt < 0f && since > Taken && (since > Taken + ReadSeconds || !body || (body.transform.position - StandAt).sqrMagnitude > Away * Away)) card.AwayAt = now;
            float gone = card.AwayAt < 0f ? 0f : (now - card.AwayAt) / 0.3f;
            if (gone >= 1f || isMine && !camera && since > Taken)
            {
                card.Which = -1;
                card.Prop.Show(false);
                return;
            }

            // Out of the slot with a jerk, face down, onto the edge of the tray
            float share = Mathf.Clamp01(since / 0.2f), wobble = since > 0.2f ? Mathf.Exp(-(since - 0.2f) * 10f) * Mathf.Sin((since - 0.2f) * 40f) : 0f;
            float slope = (Slopes + 2.5f * wobble) * Mathf.Deg2Rad;
            var ahead = new Vector3(Mathf.Cos(slope), -Mathf.Sin(slope), 0f);
            var at = SlotAt + ahead * (Out * (1f - (1f - share) * (1f - share)) - CinemaPlan.FortuneHigh / 2f);
            var turn = Quaternion.LookRotation(new Vector3(-Mathf.Sin(slope), -Mathf.Cos(slope), 0f), -ahead);
            float reach = Mathf.Clamp01((since - Taken) / ReachSeconds), held = Mathf.SmoothStep(0f, 1f, reach);
            float narrower = 1f, nearer = 0f;
            if (held > 0f && isMine)
            {
                var view = camera.transform;
                lag = reach < 1f ? view.rotation : Quaternion.Slerp(lag, view.rotation, 1f - Mathf.Exp(-seconds * 13f));
                var behind = (Quaternion.Inverse(view.rotation) * lag).eulerAngles;
                var sway = new Vector3(Mathf.Clamp(Mathf.DeltaAngle(0f, behind.y), -12f, 12f) * 0.0016f, -Mathf.Clamp(Mathf.DeltaAngle(0f, behind.x), -12f, 12f) * 0.0016f + Mathf.Sin(Time.time * 1.3f) * 0.0015f, 0f);
                var inSight = InSight + sway + new Vector3(0f, -0.34f * Mathf.SmoothStep(0f, 1f, gone), 0f);
                at = Vector3.Lerp(at, view.TransformPoint(inSight), held);
                turn = Quaternion.Slerp(turn, view.rotation * Quaternion.Euler(0f, 180f, 1.2f), held);
                narrower = Mathf.Lerp(1f, Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2f) / Mathf.Tan(Lens * Mathf.Deg2Rad / 2f), held);
                nearer = Nearer * held;
            }
            else if (held > 0f && body)
            {
                // The others see its back. Nobody here has arms, so it is before whoever reads it, on the left: on the right is their popcorn.
                var place = body.transform;
                var hand = place.position + place.rotation * new Vector3(-0.2f, 1.36f - 0.4f * gone, 0.42f);
                at = Vector3.Lerp(at, hand, held);
                turn = Quaternion.Slerp(turn, Quaternion.LookRotation(place.position + Vector3.up * 1.75f - hand), held);
            }
            card.Prop.Show(true);
            card.Prop.At.SetPositionAndRotation(at, turn);
            if (!isMine) return;
            card.Prop.Hold(narrower, nearer);
            card.Prop.Glow = ToRead * held;
        }

        private static readonly Vector3 SlotAt = At(CinemaPlan.TellerSlot, CinemaPlan.TellerSlotUp, 0f);

        // ---- what to say about it ----

        /// <summary>For somebody who is close enough. Null: nothing.</summary>
        public static string Offer(Vector3 at, bool pressed)
        {
            if (!IsReady) return null;
            float now = Time.unscaledTime, away = (at - StandAt).magnitude;
            foreach (var card in deck)
            {
                if (card.Which < 0 || card.AwayAt >= 0f || now - card.Since < Taken || !IsMine(card.Who)) continue;
                if (pressed)
                {
                    card.AwayAt = leftAt = now;
                    return null;
                }
                return "{press,press:Use} to put the card away";
            }
            if (away > Hears) return null;
            if (IsRunning)
            {
                if (Since >= Sees) return null;
                return "The **All-Seeing Goalie** is looking into " + (IsMine(asker) ? "your" : Name(asker) + "'s") + " future";
            }
            var ahead = CinemaLook.Ahead;
            if (away < Reach && Vector3.Angle(new Vector3(ahead.x, 0f, ahead.z), Vector3.left) < Facing)
            {
                if (pressed && now - leftAt > 0.3f) Cinema.Ask("fortune");
                return "{press,press:Use} to ask the **All-Seeing Goalie**";
            }
            foreach (var card in deck)
                if (card.Which >= 0 && card.AwayAt < 0f && now - card.Since > Taken) return Name(card.Who) + " drew **" + Pictures[card.Which / Each] + "**: " + Fortunes[card.Which];
            return null;
        }

        private static string Name(ulong who)
        {
            var player = CinemaHands.PlayerOf(who);
            return "**" + (player ? CinemaScores.Clean(player.Username) : "Somebody") + "**";
        }
    }
}
