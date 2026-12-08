using UnityEngine;

namespace Sokak.World
{
    /// <summary>The Şehir Hatları vapur drawn on the shared timeline (Session.Boat): a blockout of
    /// hull, main cabin, open upper deck with its cabin and the funnel. Realistic model in U6.</summary>
    public class VapurView : MonoBehaviour
    {
        public KahveSession Session;
        Transform boat;

        void Start()
        {
            if (Session == null) Session = FindFirstObjectByType<KahveSession>();
            boat = Build().transform;
        }

        /// <summary>Deck frame (web): bow +x, starboard +z. Unity local z = −web z.</summary>
        public static GameObject Build()
        {
            var root = new GameObject("Vapur");
            var mat = Resources.Load<Material>(PlayerView.MaterialPath);
            void Box(string name, float x0, float x1, float y0, float y1, float z0, float z1, Color c)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = name;
                Object.DestroyImmediate(b.GetComponent<Collider>());
                b.transform.SetParent(root.transform, false);
                b.transform.localPosition = new Vector3((x0 + x1) / 2, (y0 + y1) / 2, -(z0 + z1) / 2);
                b.transform.localScale = new Vector3(x1 - x0, y1 - y0, z1 - z0);
                var r = b.GetComponent<Renderer>();
                if (mat != null) r.sharedMaterial = mat;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }
            var white = new Color(0.95f, 0.95f, 0.93f);
            var navy = new Color(0.12f, 0.16f, 0.3f);
            var wood = new Color(0.55f, 0.38f, 0.22f);
            var glass = new Color(0.25f, 0.35f, 0.42f);
            Box("Hull", -18, 18, -0.6f, 1.2f, -4, 4, navy);
            Box("HullTop", -18, 18, 1.2f, 2.6f, -4, 4, white);
            Box("MainCabin", -15, 13, 2.6f, 4.8f, -3.8f, 3.8f, white);
            Box("MainWindows", -14.5f, 12.5f, 3.3f, 4.2f, -3.85f, 3.85f, glass);
            Box("UpperDeck", -14.3f, 9.4f, 4.7f, 4.82f, -3.45f, 3.45f, wood);
            Box("UpperCabin", -10.6f, 9.2f, 4.82f, 6.9f, -3.0f, 3.0f, white);
            Box("UpperWindows", -10.4f, 9.0f, 5.5f, 6.3f, -3.05f, 3.05f, glass);
            Box("Bridge", 9.2f, 12f, 4.82f, 7.2f, -2.4f, 2.4f, white);
            Box("Funnel", -2.5f, 0.5f, 6.9f, 9.6f, -1.1f, 1.1f, white);
            Box("FunnelBand", -2.55f, 0.55f, 8.6f, 9.1f, -1.15f, 1.15f, navy);
            Box("SternRail", -14.4f, -14.2f, 4.82f, 5.85f, -3.45f, 3.45f, white);
            Box("StarboardRail", -14.3f, 9.4f, 4.82f, 5.85f, 3.45f, 3.55f, white);
            Box("PortRail", -14.3f, 9.4f, 4.82f, 5.85f, -3.55f, -3.45f, white);
            return root;
        }

        void LateUpdate()
        {
            if (Session == null || boat == null) return;
            Place(boat, Session.Boat);
        }

        /// <summary>Web pose (rotation.y = yaw in three.js) → Unity: z mirrored, so the angle flips sign.</summary>
        public static void Place(Transform t, VapurState v)
        {
            t.SetPositionAndRotation(WebSpace.ToUnity(v.x, v.y, v.z), Quaternion.Euler(0, (float)(-v.yaw * Mathf.Rad2Deg), 0));
        }
    }
}
