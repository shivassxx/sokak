using UnityEngine;

namespace Sokak.World
{
    /// <summary>Third-person orbit camera that follows the local player (Unity space).
    /// Look input (touch drag / right mouse drag) turns it; walking is relative to its yaw.</summary>
    public class FollowCamera : MonoBehaviour
    {
        public const float MinPitch = -5, MaxPitch = 60;
        public const float Distance = 5.5f;
        const float HeadHeight = 1.6f;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; } = 18;
        public KahveSession Session;
        /// <summary>When it returns a pose (seated at a table), the camera uses it instead of following.</summary>
        public System.Func<(Vector3 pos, Quaternion rot)?> Override;

        public static Vector3 LookAt(Vector3 target) => target + Vector3.up * HeadHeight;

        public static (Vector3 pos, Quaternion rot) Pose(Vector3 target, float yawDeg, float pitchDeg, float distance)
        {
            var rot = Quaternion.Euler(pitchDeg, yawDeg, 0);
            var pos = LookAt(target) - rot * Vector3.forward * distance;
            return (pos, rot);
        }

        public void Orbit(float dYawDeg, float dPitchDeg)
        {
            Yaw = Mathf.Repeat(Yaw + dYawDeg, 360);
            Pitch = Mathf.Clamp(Pitch + dPitchDeg, MinPitch, MaxPitch);
        }

        void LateUpdate()
        {
            var o = Override?.Invoke();
            if (o.HasValue)
            {
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, o.Value.pos, 0.15f), Quaternion.Slerp(transform.rotation, o.Value.rot, 0.15f));
                return;
            }
            if (Session == null || Session.Predictor == null) return;
            var (pos, rot) = Pose(Session.LocalPosition, Yaw, Pitch, Distance);
            // never below the ground
            if (pos.y < 0.3f) pos.y = 0.3f;
            transform.SetPositionAndRotation(pos, rot);
        }
    }
}
