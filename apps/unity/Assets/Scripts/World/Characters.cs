using UnityEngine;

namespace Sokak.World
{
    /// <summary>
    /// The realistic avatars (Microsoft Rocketbox, MIT; see Docs/ThirdPartyAssets.md) and their animator.
    /// Prefabs live in Resources/Characters/&lt;id&gt; (built by Sokak.Editor.CharacterAssets) with one
    /// shared humanoid controller: Speed (m/s) drives idle/walk/run, Sit holds the chair pose, and
    /// Emote + Act play a one-shot gesture.
    /// </summary>
    public static class Characters
    {
        /// <summary>Same order as AVATARS in packages/shared/src/protocol.ts: the server stores the index.</summary>
        public static readonly string[] AvatarIds = { "m05", "m01", "f01", "m14", "m02", "m03", "m08", "f04", "f09" };
        public const string ResourceDir = "Characters";
        public const string SpeedParam = "Speed", SitParam = "Sit", EmoteParam = "Emote", ActTrigger = "Act";
        /// <summary>walking pace (WALK_SPEED in packages/shared/src/physics.ts) and the jump that counts as a teleport</summary>
        public const float WalkSpeed = 3.4f, TeleportSpeed = 12f;

        public static string IdOf(int avatar) =>
            AvatarIds[avatar >= 0 && avatar < AvatarIds.Length ? avatar : 0];

        /// <summary>Emote id (ChatUi.Emotes) → animator Emote value; 0 for none.</summary>
        public static int EmoteIndex(string e) => e switch
        {
            "wave" => 1,
            "laugh" => 2,
            "dance" => 3,
            "point" => 4,
            _ => 0,
        };

        /// <summary>Horizontal metres per second between two frames; a jump faster than a sprint
        /// (sitting down, boarding, respawning) reads as standing still.</summary>
        public static float Pace(Vector3 from, Vector3 to, float dt)
        {
            if (dt <= 0) return 0;
            var d = to - from;
            d.y = 0;
            var v = d.magnitude / dt;
            return v > TeleportSpeed ? 0 : v;
        }

        /// <summary>Eases the animator speed toward the measured pace (network samples are jumpy).</summary>
        public static float EaseSpeed(float current, float target, float dt) =>
            Mathf.Lerp(current, target, 1 - Mathf.Exp(-dt * 6f));

        static readonly System.Collections.Generic.Dictionary<string, GameObject> prefabs = new System.Collections.Generic.Dictionary<string, GameObject>();

        /// <summary>The avatar's prefab, or null when the characters are not imported (tests fall back to a capsule).</summary>
        public static GameObject Prefab(int avatar)
        {
            var id = IdOf(avatar);
            if (!prefabs.TryGetValue(id, out var p)) prefabs[id] = p = Resources.Load<GameObject>($"{ResourceDir}/{id}");
            return p;
        }
    }
}
