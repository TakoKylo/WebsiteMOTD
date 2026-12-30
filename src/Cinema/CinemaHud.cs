using System;
using HarmonyLib;
using UI;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace WebsiteMOTD
{
    /// <summary>
    /// What the cinema adds to the screen: a black card with its name while it is put up and taken down, what you
    /// can do where you stand, and what is on when a film begins. The rink's own displays are put away for as
    /// long, since there are no goals, no clock and no ice.
    /// </summary>
    internal static class CinemaHud
    {
        private const float CardIn = 0.12f, CardOut = 0.9f, CardOutPlain = 0.45f;
        private const float CardLeast = 1.3f, CardSettle = 0.3f;
        private const float Bottom = 118f;
        private const float WelcomeSeconds = 11f, SeatedSeconds = 9f, CaptionSeconds = 7f, FadeSeconds = 0.25f;
        private const float SeatReach = 1.9f, MachineReach = 2.3f, OfficeReach = 3.1f;
        private const float AimReach = CinemaGameMode.SeatReach - 0.3f, AimWithin = 9f;    // metres and degrees
        private const float TakenWithin = 0.45f;
        private const float LookEvery = 0.08f;
        private const float FlashStrength = 0.55f;

        private const string BrowserKeys = "**CTRL + F2**";

        // The first line of text takes the game up to a twelfth of a second to draw. So one with all that the others
        // are made of is written behind the black card, where nobody sees the picture stop.
        private const string Rehearsal = "{press,press:Use} {press,press:Jump} {press,press:Look} {press,press:Track} **$0123456789** abcdefghijklmnopqrstuvwxyz";

        private static readonly Color Gold = new Color(0.95f, 0.76f, 0.42f);

        private static VisualElement root, card, cardWords, stack, flash;
        private static Pane caption, prompt;

        private static bool started;
        private static bool cardUp, cardReady, cardNamed, cardMakesRoom, rehearsed;
        private static float cardShade, cardSince, cardReadySince;

        private static float welcomeUntil, seatedSince, captionUntil;
        private static int lastSeat = -1;
        private static bool filmWasOn;

        private static int nearSeat = -1;
        private static float nextLook;
        private static float flashSince = -100f;

        /// <summary>One line on the game's glass, that fades in and out.</summary>
        private sealed class Pane
        {
            public readonly VisualElement Glass = new VisualElement { pickingMode = PickingMode.Ignore };
            private readonly ControlText text = new ControlText();
            private float shown;

            public Pane(float size)
            {
                GameGlass.Make(Glass);
                Glass.style.flexDirection = FlexDirection.Row;
                Glass.style.alignItems = Align.Center;
                Glass.style.justifyContent = Justify.Center;
                Glass.style.paddingLeft = Glass.style.paddingRight = 18f;
                Glass.style.paddingTop = Glass.style.paddingBottom = 9f;
                Glass.style.marginTop = 8f;
                Glass.style.maxWidth = 1100f;
                Glass.style.display = DisplayStyle.None;
                text.style.fontSize = size;
                text.style.flexWrap = Wrap.Wrap;
                text.style.justifyContent = Justify.Center;
                text.style.color = Color.white;
                Glass.Add(text);
            }

            /// <summary>Null takes it away.</summary>
            public void Say(string line)
            {
                shown = Mathf.MoveTowards(shown, line == null ? 0f : 1f, Time.unscaledDeltaTime / FadeSeconds);
                if (line != null) text.Text = line;
                Set();
            }

            /// <summary>Says something without fading in, or nothing at once.</summary>
            public void Show(string line)
            {
                shown = line == null ? 0f : 1f;
                if (line != null) text.Text = line;
                Set();
            }

            private void Set()
            {
                Glass.style.opacity = shown;
                Glass.style.display = shown > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        public static void Start()
        {
            if (started) return;
            started = true;
            CinemaRunner.Ticked += Tick;
        }

        public static void Stop()
        {
            started = false;
            cardUp = false;
            cardShade = 0f;
            HideRinkDisplays(false);
            root?.RemoveFromHierarchy();
            root = null;
        }

        // ---- the card ----

        /// <summary>Black, with the name of the house, until <see cref="LiftTitleCard"/>.</summary>
        /// <param name="atOnce">For somebody who has just joined: they were never at the rink.</param>
        public static void ShowTitleCard(bool atOnce)
        {
            if (atOnce) cardShade = 1f;
            cardUp = cardNamed = true;
            cardReady = cardMakesRoom = false;
            cardSince = Time.unscaledTime;
        }

        /// <summary>The cinema is up. The card goes when it has been there long enough to read it.</summary>
        public static void LiftTitleCard()
        {
            cardReady = true;
            cardReadySince = Time.unscaledTime;
        }

        /// <summary>The cinema is gone: black at once, and then the rink again.</summary>
        public static void DropTitleCard()
        {
            if (!started) return;
            bool playing = GlobalStateManager.UIPhase == UIPhase.Playing;
            if (!cardUp && playing) cardNamed = false;
            cardShade = playing ? 1f : 0f;
            cardUp = false;
        }

        private static void ShowCard(float step)
        {
            if (cardUp)
            {
                cardShade = Mathf.MoveTowards(cardShade, 1f, step / CardIn);
                // Somebody who has just joined is picking a team in the middle of the screen.
                cardMakesRoom |= GlobalStateManager.UIState.IsMouseRequired;
                float now = Time.unscaledTime;
                if (cardReady && now - cardSince > CardLeast && now - cardReadySince > CardSettle)
                {
                    cardUp = false;
                    welcomeUntil = now + WelcomeSeconds;
                }
            }
            else cardShade = Mathf.MoveTowards(cardShade, 0f, step / (cardNamed ? CardOut : CardOutPlain));
            card.style.display = cardShade > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            card.style.opacity = Mathf.SmoothStep(0f, 1f, cardShade);
            cardWords.style.display = cardNamed ? DisplayStyle.Flex : DisplayStyle.None;
            cardWords.style.top = Length.Percent(cardMakesRoom ? -20f : 0f);
        }

        /// <summary>In the photo booth, for one who sits in it.</summary>
        public static void Flash() => flashSince = Time.unscaledTime;

        // ---- every frame ----

        private static void Tick()
        {
            var screen = PuckCompat.RootVisualElement;
            if (screen == null) return;
            bool up = CinemaView.IsUp, needed = up || cardUp || cardShade > 0f;
            if (!needed)
            {
                if (root != null)
                {
                    root.RemoveFromHierarchy();
                    root = null;
                    HideRinkDisplays(false);
                }
                return;
            }
            // The game rebuilds its interface now and then.
            if (root == null || root.parent != screen)
            {
                root?.RemoveFromHierarchy();
                Build();
                screen.Insert(0, root);     // under the game's own menus
            }
            ShowCard(Time.unscaledDeltaTime);
            float dazzled = up ? FlashStrength * Mathf.Exp((flashSince - Time.unscaledTime) / 0.12f) : 0f;
            flash.style.display = dazzled > 0.005f ? DisplayStyle.Flex : DisplayStyle.None;
            flash.style.opacity = dazzled;
            HideRinkDisplays(HidesRink);

            bool rehearses = cardUp && cardShade >= 1f, speaks = up && !cardUp && GlobalStateManager.UIPhase == UIPhase.Playing && SettingsManager.ShowGameUserInterface && !MOTDUI.IsAnyOverlayVisible;
            stack.style.display = speaks || rehearses ? DisplayStyle.Flex : DisplayStyle.None;
            if (rehearses != rehearsed) prompt.Show(rehearses ? Rehearsal : null);
            rehearsed = rehearses;
            if (!speaks) nearSeat = -1;
            CinemaUsher.Point(speaks && Cinema.LocalSeat < 0 ? nearSeat : -1);
            if (!speaks) return;
            prompt.Say(Prompt());
            caption.Say(Caption());
        }

        private static void Build()
        {
            rehearsed = false;
            root = new VisualElement { name = "MOTD_Cinema", pickingMode = PickingMode.Ignore };
            PanelTheme.Cover(root);
            flash = new VisualElement { pickingMode = PickingMode.Ignore };
            PanelTheme.Cover(flash);
            flash.style.backgroundColor = Color.white;
            root.Add(flash);

            stack = new VisualElement { pickingMode = PickingMode.Ignore };
            stack.style.position = Position.Absolute;
            stack.style.left = stack.style.right = 0f;
            stack.style.bottom = Bottom;
            stack.style.alignItems = Align.Center;
            caption = new Pane(24f);
            prompt = new Pane(20f);
            stack.Add(caption.Glass);
            stack.Add(prompt.Glass);
            root.Add(stack);

            card = new VisualElement { pickingMode = PickingMode.Ignore };
            PanelTheme.Cover(card);
            card.style.backgroundColor = Color.black;
            card.style.alignItems = Align.Center;
            card.style.justifyContent = Justify.Center;
            card.style.display = DisplayStyle.None;
            cardWords = new VisualElement { pickingMode = PickingMode.Ignore };
            cardWords.style.alignItems = Align.Center;
            Line();
            Words("PUCK PALACE", 72f, 18f, Gold);
            Words("CINEMA", 24f, 14f, new Color(1f, 1f, 1f, 0.75f));
            Line();
            card.Add(cardWords);
            root.Add(card);

            void Words(string text, float size, float spacing, Color color)
            {
                var label = new Label(text) { pickingMode = PickingMode.Ignore };
                label.style.fontSize = size;
                label.style.letterSpacing = spacing;
                label.style.color = color;
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                // The space after the last letter would push it off the middle.
                label.style.paddingLeft = spacing;
                cardWords.Add(label);
            }

            void Line()
            {
                var line = new VisualElement { pickingMode = PickingMode.Ignore };
                line.style.width = 420f;
                line.style.height = 2f;
                line.style.backgroundColor = Gold;
                line.style.marginTop = line.style.marginBottom = 22f;
                cardWords.Add(line);
            }
        }

        // ---- what to say ----

        private static string Caption()
        {
            bool on = CinemaShow.IsFilmOn;
            if (on && !filmWasOn) captionUntil = Time.unscaledTime + CaptionSeconds;
            filmWasOn = on;
            var current = Plugin.Current;
            if (!on || current == null || Time.unscaledTime > captionUntil || !CinemaLook.Eye.IsInHall()) return null;
            string title = CinemaShow.Title;
            if (title == null) return null;     // some pages take a moment to say
            return "Now showing **" + Plain(title) + "**" + (string.IsNullOrEmpty(current.Username) ? "" : ", picked by " + Plain(current.Username));
        }

        // Braces and stars mean something to the game's text.
        private static string Plain(string text)
        {
            text = text.Replace('{', '(').Replace('}', ')').Replace("**", "*").Trim();
            return text.Length > 70 ? text.Substring(0, 67).TrimEnd() + "..." : text;
        }

        private static string Prompt()
        {
            float now = Time.unscaledTime;
            var me = PlayerRegistry.LocalPlayer;
            var body = me ? me.PlayerBody : null;
            int seat = Cinema.LocalSeat;
            if (seat != lastSeat)
            {
                lastSeat = seat;
                seatedSince = now;
            }
            if (CinemaPlay.IsPlaying) return CinemaPlay.Hint();
            if (seat >= 0)
            {
                string without = CinemaHands.Hint() ?? WhyNoFilm();
                if (without != null) return without;
                return now - seatedSince < SeatedSeconds ? "{press,press:Jump} or any move key to stand up, {press,press:Look} to face the screen, mouse wheel to zoom" : null;
            }
            if (body && me.Phase == PlayerPhase.Play)
            {
                var at = body.transform.position;
                bool pressed = InputUtils.IsGameplayInputAllowed() && InputManager.UseAction.WasPressedThisFrame();
                if (at.IsInHall())
                {
                    if (now >= nextLook)
                    {
                        nextLook = now + LookEvery;
                        nearSeat = FindSeat(at);
                    }
                    if (nearSeat >= 0)
                    {
                        if (pressed) Cinema.AskForSeat(nearSeat);
                        return "{press,press:Use} to take seat **" + CinemaPlan.Seats[nearSeat].Name + "**";
                    }
                }
                else
                {
                    nearSeat = -1;
                    string offer = CinemaPlay.Offer(at, pressed) ?? Counter(at, pressed, false);
                    if (offer != null) return offer;
                    if (Near(at, 0f, FilmMachineZ, MachineReach) || Near(at, 0f, CinemaPlan.BoxOfficeZ, OfficeReach) && at.z < CinemaPlan.BoxOfficeZ)
                    {
                        if (pressed) MOTDUI.OnHotkeyPressed();
                        return "{press,press:Use} to pick a film";
                    }
                }
                int toy = CinemaLitter.ToyAt(CinemaLook.Eye, CinemaLook.Ahead, ToyReach, ToyWithin);
                if (toy != 0 && (CinemaHands.Mine == null || CinemaHands.IsMineEmpty))
                {
                    if (pressed) Cinema.Ask("take|" + toy);
                    return "{press,press:Use} to pick it up";
                }
                string ahead = at.IsInHall() ? null : Counter(at, pressed, true);
                if (ahead != null) return ahead;
                string hint = CinemaHands.Hint();
                if (hint != null) return hint;
            }
            else nearSeat = -1;
            if (now < welcomeUntil && CinemaLook.Eye.z < CinemaPlan.LobbyTo)
                return "Welcome to the Puck Palace. Go on in and find a seat. " + BrowserKeys + " picks what's on";
            if (CinemaLook.Eye.IsInHall()) return WhyNoFilm();
            return null;
        }

        private const float FilmMachineZ = -24.2f;
        private const float ToyReach = 2.8f, ToyWithin = 13f;
        private const float CounterReach = 3.5f, CounterWithin = 15f, CounterBeside = 40f, AtTheBar = 1.8f;      // metres and degrees

        private static readonly System.Collections.Generic.List<(Vector3 at, int what)> sold = new System.Collections.Generic.List<(Vector3, int)>();
        private static Transform soldIn;

        /// <summary>What the player looks at on the counter, and what it costs.</summary>
        /// <param name="ahead">Whoever stands there and looks at the seller, or at the prices, means what is in front of them.</param>
        private static string Counter(Vector3 at, bool pressed, bool ahead)
        {
            if (!CinemaProps.Any || !CinemaSnacks.IsNearBar(at)) return null;
            if (soldIn != CinemaView.Root)
            {
                soldIn = CinemaView.Root;
                sold.Clear();
                var places = soldIn.Find("Places");
                if (places)
                    foreach (Transform place in places)
                        for (int i = 0; i < CinemaSnacks.Toy; i++) if (place.name == "sold " + CinemaSnacks.All[i].Place) sold.Add((place.position, i));
            }
            int best = -1;
            float least = ahead ? CounterBeside : CounterWithin;
            foreach (var (place, what) in sold)
            {
                var to = place - CinemaLook.Eye;
                if (to.sqrMagnitude > CounterReach * CounterReach) continue;
                float off = ahead ? Beside(to) : Vector3.Angle(CinemaLook.Ahead, to);
                if (off >= least) continue;
                least = off;
                best = what;
            }
            int money = CinemaHands.Money;
            bool full = CinemaHands.Mine != null && !CinemaHands.IsMineEmpty;
            if (best < 0)
            {
                // In the middle, in front of the seller, is where people walk up to, and there is nothing.
                float away = CinemaPlan.BarFront - at.z;
                bool waits = ahead && !full && away > 0f && away < AtTheBar && Mathf.Abs(at.x) < CinemaPlan.BarHalf && CinemaLook.Ahead.z > 0.7f;
                return waits ? "Look at something on the counter to buy it. You have $" + money : null;
            }
            var snack = CinemaSnacks.All[best];
            if (full) return CinemaHands.Hint() ?? (ahead ? null : "**" + Capital(snack.Name) + "** is $" + snack.Price + ", but your hands are full. Finish what you have, or throw it");
            if (money < snack.Price) return "**" + Capital(snack.Name) + "** is $" + snack.Price + ", and you have $" + money + ". Wait a little: you find a dollar every " + CinemaSnacks.DollarSeconds + " seconds";
            if (pressed) Cinema.Ask("buy|" + best);
            return "{press,press:Use} to buy **" + snack.Name + "** for $" + snack.Price + ". You have $" + money;
        }

        /// <summary>How far something is to the side of where the player looks. How far up or down hardly counts.</summary>
        private static float Beside(Vector3 to)
        {
            var look = CinemaLook.Ahead;
            float up = Mathf.Abs(Mathf.Asin(Mathf.Clamp(look.y, -1f, 1f)) - Mathf.Asin(to.normalized.y)) * Mathf.Rad2Deg;
            return up > 65f ? 360f : Vector2.Angle(new Vector2(look.x, look.z), new Vector2(to.x, to.z)) + 0.1f * up;
        }

        private static string Capital(string name) => char.ToUpperInvariant(name[0]) + name.Substring(1);

        private static bool Near(Vector3 at, float x, float z, float reach) => (at.x - x) * (at.x - x) + (at.z - z) * (at.z - z) < reach * reach;

        /// <summary>For somebody who sits in front of the house's slides while others watch a film.</summary>
        private static string WhyNoFilm()
        {
            if (Plugin.Current == null || CinemaShow.CanShowFilms) return null;
            if (!WebViewGate.Allowed) return "There is a film on, but the in-game browser is off on your side. Type **/motd webview on** to see it";
            if (MOTDUI.IsOptedOut) return "There is a film on, but you have web pages switched off. " + BrowserKeys + " opens the browser and switches them back on";
            return "There is a film on, but you have cinema screens switched off. " + BrowserKeys + " opens the browser, and the switch is in its settings";
        }

        /// <summary>
        /// The free seat that is meant: the one you look at, up to a few metres away, and without one the closest in
        /// the row you stand in, rather ahead of you than behind.
        /// </summary>
        private static int FindSeat(Vector3 at)
        {
            int best = -1;
            float least = AimWithin;
            bool upstairs = at.IsUpstairs();
            for (int i = 0; i < CinemaPlan.Seats.Length; i++)
            {
                var seat = CinemaPlan.Seats[i];
                if (CinemaPlan.IsBalcony(seat.Row) != upstairs) continue;
                var place = new Vector3(seat.X, seat.Y, seat.Z);
                if ((place - at).sqrMagnitude > AimReach * AimReach) continue;
                float off = Vector3.Angle(CinemaLook.Ahead, place + Vector3.up * 0.7f - CinemaLook.Eye) - (i == nearSeat ? 1f : 0f);
                if (off >= least || IsTaken(seat)) continue;
                least = off;
                best = i;
            }
            if (best >= 0) return best;
            int row = at.Row();
            if (row < 0) row = CinemaPlan.Rows + 1;     // behind the balcony's last row
            var ahead = Vector3.ProjectOnPlane(CinemaLook.Ahead, Vector3.up).normalized;
            least = float.MaxValue;
            for (int i = 0; i < CinemaPlan.Seats.Length; i++)
            {
                var seat = CinemaPlan.Seats[i];
                if (seat.Row != row) continue;
                var to = new Vector3(seat.X - at.x, 0f, seat.Z - at.z);
                float away = to.magnitude;
                if (away > SeatReach) continue;
                float cost = away - 0.5f * Vector3.Dot(ahead, to / Mathf.Max(0.01f, away)) - (i == nearSeat ? 0.15f : 0f);
                if (cost >= least || IsTaken(seat)) continue;
                least = cost;
                best = i;
            }
            return best;
        }

        private static bool IsTaken(CinemaPlan.Seat seat)
        {
            foreach (var body in PlayerRegistry.GetPlayerBodies())
            {
                if (!body || body.Player && body.Player.IsLocalPlayer) continue;
                var at = body.transform.position;
                if (Near(at, seat.X, seat.Z, TakenWithin) && at.IsUpstairs() == CinemaPlan.IsBalcony(seat.Row)) return true;
            }
            return false;
        }

        // ---- the rink's displays ----

        private static UIHUD display;
        private static bool hidden;

        /// <summary>From when it gets dark until the rink is there again.</summary>
        private static bool HidesRink => CinemaView.IsUp || cardUp || cardShade > 0.4f;

        /// <summary>Stamina, speed and the team. The map and the score go through the patches below.</summary>
        private static void HideRinkDisplays(bool hide)
        {
            if (!hide && !hidden) return;
            if (!display) display = Object.FindAnyObjectByType<UIHUD>();
            if (!display || display.View == null) return;
            foreach (var name in new[] { "StaminaProgressBar", "Speed", "TeamColorBar", "TeamIndicator" })
            {
                var part = display.View.Q(name);
                if (part == null) continue;
                // Set again and again: a rebuilt interface has new ones.
                part.style.display = hide ? DisplayStyle.None : (StyleEnum<DisplayStyle>)StyleKeyword.Null;
            }
            hidden = hide;
        }

        [HarmonyPatch(typeof(UIMinimap), "ShouldBeVisible", MethodType.Getter)]
        private static class NoMapPatch
        {
            private static bool Prepare() => MOTDPatchGuard.HasMethod(typeof(UIMinimap), "get_ShouldBeVisible");
            private static void Postfix(ref bool __result) => __result &= !HidesRink;
        }

        [HarmonyPatch(typeof(UIGameState), "ShouldBeVisible", MethodType.Getter)]
        private static class NoScorePatch
        {
            private static bool Prepare() => MOTDPatchGuard.HasMethod(typeof(UIGameState), "get_ShouldBeVisible");
            private static void Postfix(ref bool __result) => __result &= !HidesRink;
        }
    }
}
