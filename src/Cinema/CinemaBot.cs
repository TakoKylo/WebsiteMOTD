using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// What a bot does in the cinema: goes in, through the lobby and down the aisle, or up the stairs to the balcony,
    /// and takes a seat. Most get something at the snack bar on the way, and have eaten it before the film is over.
    /// </summary>
    internal sealed class CinemaBot
    {
        private const float Reached = 0.7f;
        private const float StuckSeconds = 5f;
        private const float Ease = 6f, MostTurn = 240f;     // how they turn to where they are going: per second, and at most so many degrees

        private readonly CinemaGameMode mode;
        private readonly Player player;
        private readonly Walker walker;
        private readonly List<Vector3> path = new List<Vector3>();
        private int seat = -1;
        private float lastProgress, closest;

        // At the counter
        private const float Hungry = 0.65f;
        private static readonly int[] Likes = { 0, 0, 0, 0, 0, 1, 1, 1, 2, 2, 3, 4, 5, 6, 7 };      // see CinemaSnacks.All
        private int wants = Random.value < Hungry ? Likes[Random.Range(0, Likes.Length)] : -1;
        private float served = -1f;             // when it is their turn
        private bool isAtBar;                   // or on the way there: the first stops of the path lead to it
        private float nextBite;

        public CinemaBot(CinemaGameMode mode, Player player, Walker walker)
        {
            this.mode = mode;
            this.player = player;
            this.walker = walker;
        }

        /// <summary>Before a step of the physics.</summary>
        public void Step(float seconds)
        {
            if (mode.IsSitting(player))
            {
                Enjoy();
                return;
            }
            var here = player.PlayerBody.transform.position;
            var input = player.PlayerInput;
            if (served >= 0f)
            {
                WaitAtBar(here, seconds);
                return;
            }
            if (seat < 0 || mode.IsTaken(seat)) Choose(here);
            if (seat < 0)
            {
                input.MoveInput.ServerValue = Vector2.zero;     // a full house
                return;
            }

            var to = path[0] - here;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance < closest - 0.3f)
            {
                closest = distance;
                lastProgress = Time.time;
            }
            if (distance < Reached || Time.time - lastProgress > StuckSeconds)
            {
                bool stuck = distance >= Reached;
                closest = float.MaxValue;
                lastProgress = Time.time;
                if (stuck)
                {
                    // Too many people there
                    if (isAtBar) wants = -1;
                    Choose(here);
                }
                else if (isAtBar && path.Count == toBar) served = Time.time + Random.Range(1.2f, 3f);
                else if (path.Count > 1) path.RemoveAt(0);
                else if (mode.Sit(player, seat) != null) seat = -1;
                return;
            }
            float angle = Mathf.DeltaAngle(walker.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            walker.Yaw += Mathf.Clamp(angle * Ease, -MostTurn, MostTurn) * seconds;
            // Around corners they turn first, and then go.
            input.MoveInput.ServerValue = Mathf.Abs(angle) < 50f ? Vector2.up : Vector2.zero;
        }

        private int toBar;                      // how many stops there are from the counter on

        private void WaitAtBar(Vector3 here, float seconds)
        {
            player.PlayerInput.MoveInput.ServerValue = Vector2.zero;
            walker.Yaw += Mathf.Clamp(Mathf.DeltaAngle(walker.Yaw, 0f) * Ease, -MostTurn, MostTurn) * seconds;
            if (Time.time < served) return;
            CinemaSnacks.ServerServe(player, wants);
            wants = -1;
            served = -1f;
            Choose(here);
        }

        /// <summary>A bite now and then. Sometimes a handful goes to those further in front.</summary>
        private void Enjoy()
        {
            if (Time.time < nextBite) return;
            bool begins = nextBite == 0f;
            nextBite = Time.time + Random.Range(4f, 15f);
            if (begins || !CinemaSnacks.ServerHolds(player, out int what, out int left) || left <= 0 || what == CinemaSnacks.Toy) return;
            if (what == 0 && Random.value < 0.05f)
                CinemaSnacks.ServerFling(player, false, player.PlayerBody.transform.position + new Vector3(0.1f, 1.7f, 0.4f), new Vector3(Random.Range(-2f, 2f), 2.6f, Random.Range(4f, 6.5f)));
            else CinemaSnacks.ServerBite(player);
        }

        private void Choose(Vector3 here)
        {
            closest = float.MaxValue;
            lastProgress = Time.time;
            isAtBar = false;
            // Nobody comes back from the hall to go upstairs, or down again.
            bool up = here.IsStairwell() || here.IsUpstairs(), anywhere = !up && here.z < CinemaPlan.LobbyTo;
            var free = Enumerable.Range(0, CinemaPlan.Seats.Length).Where(i => !mode.IsTaken(i) && (anywhere || CinemaPlan.IsBalcony(CinemaPlan.Seats[i].Row) == up)).ToList();
            seat = free.Count == 0 ? -1 : free[Random.Range(0, free.Count)];
            path.Clear();
            if (seat < 0) return;
            if (wants >= 0 && here.z < CinemaPlan.BarFront - 1.5f)
            {
                // Along the counter, and between the sofa and a column to it
                float side = CinemaPlan.Seats[seat].X < 0f || CinemaPlan.IsBalcony(CinemaPlan.Seats[seat].Row) ? -1f : 1f, at = side * (0.6f + 0.8f * Random.Range(0, 4));
                var bar = new Vector3(at, 0f, CinemaPlan.BarFront - 0.95f);
                foreach (var stop in new[] { new Vector2(3.65f, CinemaPlan.Facade + 0.6f), new Vector2(3.65f, CinemaPlan.LobbyFrom + 1.2f), new Vector2(3.4f, CinemaPlan.SofaZ + 3f) })
                    if (stop.y > here.z + 0.5f) path.Add(new Vector3(side * stop.x, 0f, stop.y));
                path.Add(bar);
                int before = path.Count;
                path.Add(new Vector3(side * 5.6f, 0f, CinemaPlan.BarFront - 0.9f));
                path.AddRange(Way(bar, CinemaPlan.Seats[seat]));
                isAtBar = true;
                toBar = path.Count - before + 1;
                return;
            }
            path.AddRange(Way(here, CinemaPlan.Seats[seat]));
        }

        /// <summary>The way from anywhere in the building to a seat, as places to walk through.</summary>
        internal static IEnumerable<Vector3> Way(Vector3 from, CinemaPlan.Seat to)
        {
            int row = from.Row();
            bool betweenSeats = row >= 0 && Mathf.Abs(Mathf.Abs(from.x) - CinemaPlan.AisleX) > CinemaPlan.AisleHalf, upstairs = CinemaPlan.IsBalcony(to.Row);
            float walkway = CinemaPlan.WalkwayZ(to.Row);
            // Down the aisle on the seat's side, or once among the seats the closer one: a row goes all the way across.
            // The way up to the balcony is on the left, and there one comes out in the aisle on that side.
            float side = (row >= 0 ? from.x : upstairs ? -1f : to.X) < 0f ? -1f : 1f, aisle = side * CinemaPlan.AisleX;
            if (row < 0)
            {
                var stops = new List<Vector2>();
                bool climbs = from.IsStairwell();
                if (!climbs)
                {
                    stops.Add(new Vector2(side * 3.65f, CinemaPlan.Facade + 0.6f));
                    stops.Add(new Vector2(side * 3.65f, CinemaPlan.LobbyFrom + 1.2f));
                    stops.Add(new Vector2(aisle, CinemaPlan.LobbyTo - 5f));
                    stops.Add(upstairs ? new Vector2(CinemaPlan.StairMiddle, CinemaPlan.StairFrom - 1.2f) : new Vector2(aisle, CinemaPlan.Terraces));
                    stops.RemoveAll(stop => stop.y <= from.z + 0.5f);
                }
                if (upstairs && from.z < 0f)
                {
                    const float landing = (CinemaPlan.LandingFrom + CinemaPlan.WellTo) / 2f;
                    if (from.x < CinemaPlan.SecondFrom || !climbs) stops.Add(new Vector2(CinemaPlan.StairMiddle, landing));
                    if (from.x < CinemaPlan.SecondTo || !climbs) stops.Add(new Vector2(CinemaPlan.SecondTo + 0.6f, landing));
                    stops.Add(new Vector2(CinemaPlan.BalconyDoorX, landing));
                    stops.Add(new Vector2(CinemaPlan.BalconyDoorX, 0.8f));
                }
                foreach (var stop in stops) yield return new Vector3(stop.x, 0f, stop.y);
            }
            else if (betweenSeats && row != to.Row) yield return new Vector3(aisle, 0f, CinemaPlan.WalkwayZ(row));
            if (!betweenSeats || row != to.Row) yield return new Vector3(aisle, 0f, walkway);
            yield return new Vector3(to.X, 0f, walkway);
        }
    }
}
