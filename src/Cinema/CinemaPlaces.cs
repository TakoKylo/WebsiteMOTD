using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>What the floor plan knows about a place, asked with one of Unity's.</summary>
    internal static class CinemaPlaces
    {
        public static CinemaPlan.Room Room(this Vector3 at) => CinemaPlan.RoomAt(at.x, at.y, at.z);
        public static bool IsInHall(this Vector3 at) => Room(at) == CinemaPlan.Room.Hall;
        public static bool IsUpstairs(this Vector3 at) => CinemaPlan.IsUpstairs(at.y, at.z);
        public static bool IsStairwell(this Vector3 at) => CinemaPlan.IsStairwell(at.x, at.y, at.z);
        public static int Row(this Vector3 at) => CinemaPlan.RowAt(at.y, at.z);

        /// <summary>Metres into the hall, from the doors downstairs or the one to the balcony. Below 0 it is still ahead.</summary>
        public static float IntoHall(this Vector3 at) => at.z - (IsUpstairs(at) || IsStairwell(at) ? 0f : CinemaPlan.LobbyTo);

        /// <summary>From the lobby one can't see far into the hall, and nobody in there sees the lobby. From the lounge upstairs one does.</summary>
        public static bool SeesLobby(this Vector3 at) => at.z < CinemaPlan.LobbyTo + 3f || IsStairwell(at);
    }
}
