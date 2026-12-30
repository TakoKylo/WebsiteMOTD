using HarmonyLib;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// How the server learns where a player looks: from the angle of their stick. Nobody in the cinema has one, the
    /// game sends that angle as often as it changes, and it goes with the body it was meant for.
    /// </summary>
    internal static class Heading
    {
        /// <param name="yaw">In degrees, 0 towards the screen.</param>
        public static Vector2 Pack(PlayerInput input, float yaw)
        {
            float share = (Mathf.DeltaAngle(0f, yaw) + 180f) / 360f;
            return new Vector2(0f, Mathf.Lerp(input.MinimumStickRaycastOriginAngle.y, input.MaximumStickRaycastOriginAngle.y, share));
        }

        public static float Unpack(PlayerInput input)
        {
            float angle = input.StickRaycastOriginAngleInput.ServerValue.y;
            return Mathf.InverseLerp(input.MinimumStickRaycastOriginAngle.y, input.MaximumStickRaycastOriginAngle.y, angle) * 360f - 180f;
        }
    }

    /// <summary>
    /// Server: how somebody gets about in the cinema, in place of the game's skating. They face where they look, the
    /// keys take them ahead, back and to both sides of that, and they set off and stop at once, as on foot.
    ///
    /// Without this mod a player can't say where they look. They turn with the keys, as on the ice.
    /// </summary>
    internal sealed class Walker
    {
        private const float Normal = 4.2f, Fast = 7f, Crouched = 2.2f;      // metres a second
        private const float Backwards = 0.8f;       // of that
        /// <summary>How quickly that changes, each second. Whoever stands still can be pushed aside.</summary>
        private const float OnFoot = 34f, InTheAir = 9f, Standing = 12f;
        private const float Still = 0.6f;
        private const float TurnedByKeys = 145f;    // degrees a second
        private const float Lean = 0.9f, LeanEase = 8f;     // degrees for every metre a second, and how quickly they come

        private static readonly AccessTools.FieldRef<PlayerBody, float> Stamina = StaminaField();

        private readonly Player player;
        private readonly PlayerBody body;
        private readonly PlayerInput input;

        /// <summary>Where they face, in degrees, 0 towards the screen.</summary>
        public float Yaw;
        private Vector3 leaning;

        public Walker(Player player)
        {
            this.player = player;
            body = player.PlayerBody;
            input = player.PlayerInput;
            Yaw = body.transform.eulerAngles.y;
            body.Movement.enabled = false;
            body.Skate.enabled = false;
            // They are turned below, and by nothing else: not by whom they bump into, nor by another mod's dive.
            body.Rigidbody.maxAngularVelocity = 0f;
            // It would point a stick to where they look.
            if (player.StickPositioner) player.StickPositioner.enabled = false;
            // Physics has fewer steps than a good screen has pictures. Clients smooth that out by themselves.
            if (!Plugin.IsHeadless()) body.Rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            StartFrom(Yaw);
        }

        /// <summary>What the player's own word is measured from, until it comes.</summary>
        public void StartFrom(float yaw)
        {
            Yaw = yaw;
            input.StickRaycastOriginAngleInput.ServerValue = Heading.Pack(input, yaw);
        }

        /// <summary>Before a step of the physics, while they are on their feet.</summary>
        public void Step(float seconds)
        {
            // Nobody gets out of breath in here. Jumping takes some of it, too.
            if (Stamina != null) Stamina(body) = 1f;

            var keys = input.MoveInput.ServerValue;
            float ahead = Mathf.Abs(keys.y) > 0.1f ? keys.y : 0f, aside = Mathf.Abs(keys.x) > 0.1f ? keys.x : 0f;
            if (Cinema.ViewLeads(player)) Yaw = Heading.Unpack(input);
            else if (!player.IsBot)
            {
                Yaw += aside * TurnedByKeys * seconds;
                aside = 0f;
            }

            float speed = body.IsSliding ? Crouched : (input.SprintInput.ServerValue ? Fast : Normal) * (ahead < 0f ? Backwards : 1f);
            var way = Quaternion.AngleAxis(Yaw, Vector3.up) * Vector3.ClampMagnitude(new Vector3(aside, 0f, ahead), 1f) * speed;
            var rigid = body.Rigidbody;
            var now = rigid.linearVelocity;
            var along = new Vector3(now.x, 0f, now.z);
            bool walks = way != Vector3.zero;
            float change = body.Hover.IsGrounded ? walks || along.sqrMagnitude > Still * Still ? OnFoot : Standing : walks ? InTheAir : 0f;
            along = Vector3.MoveTowards(along, way, change * seconds);
            rigid.linearVelocity = new Vector3(along.x, now.y, along.z);

            // Pressed against something low they would tip over it.
            rigid.constraints = RigidbodyConstraints.FreezeRotation;
            leaning = Vector3.Lerp(leaning, along, LeanEase * seconds);
            rigid.rotation = Quaternion.AngleAxis(leaning.magnitude * Lean, Vector3.Cross(Vector3.up, leaning)) * Quaternion.AngleAxis(Yaw, Vector3.up);
        }

        private static AccessTools.FieldRef<PlayerBody, float> StaminaField()
        {
            var field = AccessTools.Field(typeof(PlayerBody), "stamina");
            return field == null || field.FieldType != typeof(float) ? null : AccessTools.FieldRefAccess<PlayerBody, float>(field);
        }

        /// <summary>Tapping a key for a side twice spins a player who jumps. Here it is only two steps to that side.</summary>
        [HarmonyPatch(typeof(PlayerBody), "Twist")]
        private static class NoTwistPatch
        {
            private static bool Prepare() => MOTDPatchGuard.HasMethod(typeof(PlayerBody), "Twist");
            [HarmonyPriority(Priority.First)]
            private static bool Prefix() => CinemaGameMode.Running == null;
        }
    }
}
