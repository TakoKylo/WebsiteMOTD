using System.Collections.Generic;
using UnityEngine;
using WebsiteMOTD.Arcade;
using Keys = WebsiteMOTD.Arcade.Keys;

namespace WebsiteMOTD
{
    /// <summary>
    /// The inside of the claw machine: a beam that runs from front to back, a carriage that runs along it, and the claw
    /// on its rope. What they do is in <see cref="ClawMachine"/>.
    /// </summary>
    internal static class CinemaClaw
    {
        private const float Beam = CinemaPlan.ClawFloor + CinemaPlan.ClawGlass - 0.062f;    // how high it runs
        private const float Middle = (CinemaPlan.ClawFrom + CinemaPlan.ClawTo) / 2f;
        private const float Open = -40f, Shut = 5f, Round = -9f;        // degrees of the fingers: open, shut on nothing, and around a toy
        private const float Gravity = 9.81f;
        private const float Tilt = 13f;

        /// <summary>Where a toy comes out.</summary>
        public static readonly Vector3 Chute = new Vector3(CinemaPlan.ClawFront - 0.16f, CinemaPlan.Deck + 0.42f, CinemaPlan.ClawHoleZ);

        private static readonly int ToysGone = Shader.PropertyToID("_ToysGone"), Pointer = Shader.PropertyToID("_ClawPointer"), SparkColor = Shader.PropertyToID("_SparkColor");

        /// <summary>A toy that isn't where the model has it, because the claw took it or because it rolled away.</summary>
        private sealed class Loose
        {
            public CinemaProps.Prop Prop;
            public int Moved;                   // as often as it had when it was last looked at
            public Vector3 At, From, To;
            public Quaternion Turn, FromTurn, ToTurn;
            public float Since = -100f, Falls;  // when it was let go, and how long it falls
            public float Hit;                   // how high it comes down first
            public bool IsOut;
        }

        private static readonly Loose[] loose = new Loose[Pile.Count];
        private static readonly float[] gone = new float[72];
        private static Pile pile;               // that is shown
        private static Pile poured;             // as the model has it

        private static CinemaProps.Prop beam, carriage, cable, hub, stick, ray;
        private static readonly CinemaProps.Prop[] fingers = new CinemaProps.Prop[3];
        private static readonly List<Keys> due = new List<Keys>();
        private static Quaternion upright;
        private static CinemaPlay.Round round;
        private static ClawMachine it;
        private static float owed;              // steps, while nobody plays
        private static CinemaChips.Hum hum;
        private static Vector2 swing, swingSpeed, lastPlace, pushed;
        private static float lean;              // of the player's head
        private static float bend;              // of the fingers
        private static float points;            // how bright the pointer is

        public static void Start()
        {
            if (!CinemaProps.Any) return;
            beam = CinemaProps.Make("claw beam");
            carriage = CinemaProps.Make("claw carriage");
            cable = CinemaProps.Make("claw cable");
            hub = CinemaProps.Make("claw hub");
            for (int i = 0; i < 3; i++) fingers[i] = CinemaProps.Make("claw finger");
            var at = CinemaView.Root.Find("Places/claw stick");
            stick = at ? CinemaProps.Make("stick 2") : null;
            if (stick != null)
            {
                upright = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.right, at.forward), at.forward);
                stick.At.SetPositionAndRotation(at.position, upright);
            }
            ray = CinemaProps.Make("Spark");
            poured = new Pile();
            hum = new CinemaChips.Hum(new Vector3(CinemaPlan.ClawFront + 0.5f, Beam, Middle));
            it = new ClawMachine(1);
            round = null;
            swing = swingSpeed = pushed = Vector2.zero;
            lastPlace = Place(it);
            bend = Open;
            points = 0f;
            Fill();
        }

        public static void Stop()
        {
            foreach (var part in new[] { beam, carriage, cable, hub, stick, ray, fingers[0], fingers[1], fingers[2] }) part?.Remove();
            beam = carriage = cable = hub = stick = ray = null;
            hum?.Remove();
            hum = null;
            Fill();
            Shader.SetGlobalVector(Pointer, Vector4.zero);
            round = null;
            it = null;
        }

        private static bool IsMine => round != null && round.IsMine;

        private static Vector2 Place(ClawMachine machine) => new Vector2(CinemaPlan.ClawFront + machine.Back / 1000f, Middle - machine.Right / 1000f);

        public static void Tick()
        {
            if (it == null) return;
            var now = CinemaPlay.At(CinemaPlay.Claw);
            if (now != round)
            {
                round = now;
                if (round != null) it = (ClawMachine)round.Machine;
            }
            due.Clear();
            if (round != null) round.Take(Time.unscaledDeltaTime, due);
            else if (it.IsBusy)
            {
                // Whoever played has gone, and it does what they have begun.
                owed = Mathf.Min(owed + Time.unscaledDeltaTime * Machine.StepsASecond, 8f);
                for (; owed >= 1f; owed--) due.Add(Keys.None);
            }
            foreach (var keys in due) it.Step(keys);
            // Many at once: somebody who has just come is shown what has happened so far. That isn't for the ears.
            if (due.Count <= 30) foreach (string sound in it.Heard) CinemaChips.Say("claw", sound, hub?.At.position ?? Chute, IsMine);
            it.Heard.Clear();
            hum.Set(it.Hum, IsMine);
            hum.Tick();
            if (IsMine && InputUtils.IsGameplayInputAllowed() && !MOTDUI.IsAnyOverlayVisible)
            {
                float mouse = InputManager.StickAction.ReadValue<Vector2>().x;
                if (!float.IsNaN(mouse)) lean = Mathf.Clamp(lean + mouse * SettingsManager.LookSensitivity * 0.009f, -0.5f, 0.5f);
            }
            else if (!IsMine) lean = 0f;
        }

        public static void LateTick()
        {
            if (it == null || hub == null || CinemaPlan.RoomAt(CinemaLook.Eye.z) == CinemaPlan.Room.Hall) return;
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            var place = Place(it);
            var top = new Vector3(place.x, Beam, place.y);
            beam?.At.SetPositionAndRotation(new Vector3(place.x, Beam, Middle), Quaternion.identity);
            carriage?.At.SetPositionAndRotation(top, Quaternion.identity);

            // The rope lags behind the carriage, and swings out.
            if (seconds > 0f)
            {
                var moved = (place - lastPlace) / seconds;
                lastPlace = place;
                if (moved.sqrMagnitude > 4f) moved = Vector2.zero;
                float rope = Mathf.Max(0.12f, it.Rope / 1000f);
                swingSpeed += (-moved * 0.22f - swing * (Gravity / rope * 0.55f) - swingSpeed * 3.4f) * seconds;
                swing = Vector2.ClampMagnitude(swing + swingSpeed * seconds, 0.09f);
            }
            var hang = top + Vector3.down * 0.05f;
            var end = new Vector3(place.x + swing.x, Beam - it.Rope / 1000f, place.y + swing.y);
            var along = Quaternion.FromToRotation(Vector3.up, hang - end);
            var turn = Quaternion.Slerp(Quaternion.identity, along, 0.8f);
            hub.At.SetPositionAndRotation(end, turn);
            var ring = end + turn * new Vector3(0f, 0.066f, 0f);
            if (cable != null)
            {
                cable.At.SetPositionAndRotation(hang, Quaternion.FromToRotation(Vector3.up, hang - ring));
                cable.At.localScale = new Vector3(1f, Vector3.Distance(hang, ring), 1f);
            }
            bend = Mathf.MoveTowards(bend, Mathf.Lerp(Open, it.IsFull ? Round : Shut, Mathf.SmoothStep(0f, 1f, it.Grip / 256f)), seconds * 220f);
            for (int i = 0; i < 3; i++)
                if (fingers[i] != null)
                {
                    var around = turn * Quaternion.Euler(0f, i * 120f, 0f);
                    fingers[i].At.SetPositionAndRotation(end + around * new Vector3(0f, -0.024f, 0.053f), around * Quaternion.Euler(bend, 0f, 0f));
                }
            ShowToys(end, turn);
            Point(end, seconds);
            MoveStick();
        }

        /// <summary>A thin red light straight down, to see what the claw will come down on. Where it falls on something is up to the shaders.</summary>
        private static void Point(Vector3 end, float seconds)
        {
            points = Mathf.MoveTowards(points, round != null && it.Now == ClawMachine.Phase.Ready ? 1f : 0f, seconds * 6f);
            float from = end.y - 0.05f;
            Shader.SetGlobalVector(Pointer, new Vector4(end.x, end.z, from, points));
            if (ray == null) return;
            ray.Show(points > 0f);
            if (points <= 0f) return;
            var towards = Vector3.ProjectOnPlane(CinemaLook.Eye - end, Vector3.up);
            if (towards.sqrMagnitude > 1e-4f) ray.At.rotation = Quaternion.LookRotation(towards);
            ray.At.position = new Vector3(end.x, (from + CinemaPlan.ClawFloor) / 2f, end.z);
            ray.At.localScale = new Vector3(0.006f, from - CinemaPlan.ClawFloor, 1f);
            ray.Numbers.SetVector(SparkColor, new Vector4(0.20f * points, 0.012f * points, 0.008f * points, 1f));
        }

        /// <summary>All of them as the model has them.</summary>
        private static void Fill()
        {
            for (int i = 0; i < loose.Length; i++)
            {
                loose[i]?.Prop?.Remove();
                loose[i] = null;
            }
            pile = it?.Pile;
            System.Array.Clear(gone, 0, gone.Length);
            Shader.SetGlobalFloatArray(ToysGone, gone);
        }

        /// <summary>How one lies in the heap.</summary>
        private static void Lie(in Pile.Toy toy, out Vector3 at, out Quaternion turn)
        {
            var (right, back, up) = Pile.Feet(toy);
            at = new Vector3(CinemaPlan.ClawFront + back, CinemaPlan.ClawFloor + up, Middle - right);
            turn = Quaternion.Euler(-toy.Tip, 270f - toy.Turn, toy.Roll);
        }

        private static void ShowToys(Vector3 end, Quaternion turn)
        {
            if (it.Pile != pile) Fill();
            float now = Time.time;
            bool changed = false;
            for (int i = 0; i < loose.Length; i++)
            {
                ref var toy = ref pile.Toys[i];
                bool held = pile.Lifted == i;
                var one = loose[i];
                if (one == null)
                {
                    if (!held && toy.Moved == 0) continue;
                    loose[i] = one = new Loose { Prop = CinemaProps.Make("toy " + toy.Kind) };
                    if (one.Prop != null) one.Prop.At.localScale = Vector3.one * (toy.Size / 100f);
                    Lie(poured.Toys[i], out one.At, out one.Turn);
                    one.To = one.At;
                    one.ToTurn = one.Turn;
                    gone[i] = 1f;
                    changed = true;
                }
                if (one.Prop == null) continue;
                if (held) Hang(one, toy, end, turn);
                else if (one.Moved != toy.Moved)
                {
                    // Down from where it is now
                    one.Moved = toy.Moved;
                    one.From = one.At;
                    one.FromTurn = one.Turn;
                    one.IsOut = toy.Out;
                    if (toy.Out)
                    {
                        one.To = new Vector3(Mathf.Lerp(one.At.x, CinemaPlan.ClawHoleX, 0.5f), CinemaPlan.ClawFloor - 0.75f, Mathf.Lerp(one.At.z, CinemaPlan.ClawHoleZ, 0.5f));
                        one.ToTurn = one.Turn * Quaternion.Euler(70f, 0f, 40f);
                    }
                    else Lie(toy, out one.To, out one.ToTurn);
                    one.Hit = one.To.y + (toy.Out ? 0f : Mathf.Max(0, toy.Hit - toy.Up) / 1000f);
                    one.Falls = Mathf.Sqrt(2f * Mathf.Max(0.005f, one.From.y - one.Hit) / Gravity);
                    one.Since = now;
                }
                float since = now - one.Since;
                bool falls = !held && since < one.Falls + 0.35f;
                one.Prop.Moves = held || falls;
                if (falls)
                {
                    // It comes down on the others, and rolls off them to where it stays.
                    float rolls = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(one.Falls * 0.6f, one.Falls + 0.35f, since));
                    one.At = Vector3.Lerp(one.From, one.To, rolls);
                    one.At.y = Mathf.Max(Mathf.Lerp(one.Hit, one.To.y, rolls), one.From.y - Gravity / 2f * since * since);
                    one.Turn = Quaternion.Slerp(one.FromTurn, one.ToTurn, rolls);
                }
                else if (!held)
                {
                    one.At = one.To;
                    one.Turn = one.ToTurn;
                }
                one.Prop.Show(!one.IsOut || falls);
                one.Prop.At.SetPositionAndRotation(one.At, one.Turn);
            }
            if (changed) Shader.SetGlobalFloatArray(ToysGone, gone);
        }

        /// <summary>In the claw: pulled up from where it lay, until it hangs by its head.</summary>
        private static void Hang(Loose one, in Pile.Toy toy, Vector3 end, Quaternion turn)
        {
            float size = toy.Size / 100f, up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.17f, end.y - (CinemaPlan.ClawFloor + toy.Top / 1000f + 0.052f)));
            var hangs = turn * Quaternion.Euler(0f, 270f - toy.Turn, 0f);
            var held = end + turn * new Vector3(0f, -0.115f, 0f) - hangs * new Vector3(0f, 0.125f * size, 0f);
            var lay = one.To + Vector3.up * Mathf.Max(0f, end.y - (CinemaPlan.ClawFloor + toy.Top / 1000f + 0.052f));
            one.At = Vector3.Lerp(lay, held, up);
            one.Turn = Quaternion.Slerp(one.ToTurn, hangs, up);
        }

        private static void MoveStick()
        {
            if (stick == null) return;
            var keys = round == null ? Keys.None : it.Keys;
            var to = new Vector2(((keys & Keys.Right) != 0 ? 1f : 0f) - ((keys & Keys.Left) != 0 ? 1f : 0f), ((keys & Keys.Up) != 0 ? 1f : 0f) - ((keys & Keys.Down) != 0 ? 1f : 0f));
            pushed = Vector2.MoveTowards(pushed, to, Time.unscaledDeltaTime * 12f);
            stick.At.rotation = upright * Quaternion.Euler(pushed.y * Tilt, 0f, -pushed.x * Tilt);
        }

        /// <summary>In front of the glass, and with the mouse a little to the side, to see how far back the claw is.</summary>
        public static void View(out Vector3 eye, out Quaternion look, out float field)
        {
            eye = new Vector3(CinemaPlan.ClawFront - 0.62f + Mathf.Abs(lean) * 0.25f, CinemaPlan.ClawFloor + 0.80f, Middle - lean * 1.3f);
            look = Quaternion.LookRotation(new Vector3(CinemaPlan.ClawFront + 0.55f, CinemaPlan.ClawFloor + 0.34f, Middle - lean * 0.15f) - eye);
            field = 62f;
        }
    }
}
