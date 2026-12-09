using UnityEngine;

namespace Sokak.World
{
    /// <summary>Gulls circling over the sahil, flapping now and then; Feed(at) sends the nearest one
    /// down to a thrown simit and back up (the web's feedGulls). Purely visual, nothing networked.</summary>
    public class Gulls : MonoBehaviour
    {
        public const int Count = 7;
        Transform[] birds;
        Transform[] wings;
        int diver = -1;
        float diveStart;
        Vector3 diveTo;
        const float DiveTime = 2.6f;

        /// <summary>Unity-space circling position of gull i at time t: loose rings over the water's edge.</summary>
        public static Vector3 CirclePos(int i, float t)
        {
            float r = 6f + (i % 4) * 2.2f;
            float speed = 0.22f + (i % 3) * 0.05f;
            float a = t * speed * (i % 2 == 0 ? 1 : -1) + i * 1.7f;
            var centre = WebSpace.ToUnity(4 + (i % 3) * 7, 0, Props.SeaZ + 4);
            float y = 9f + (i % 3) * 1.6f + Mathf.Sin(t * 0.5f + i) * 1.2f;
            return new Vector3(centre.x + Mathf.Cos(a) * r, y, centre.z + Mathf.Sin(a) * r * 0.7f);
        }

        void Start()
        {
            var mat = Resources.Load<Material>(PlayerView.MaterialPath);
            birds = new Transform[Count];
            wings = new Transform[Count * 2];
            for (int i = 0; i < Count; i++)
            {
                var b = new GameObject("Gull" + i).transform;
                b.SetParent(transform, false);
                Part(b, PrimitiveType.Sphere, new Vector3(0.16f, 0.14f, 0.45f), Vector3.zero, mat, Color.white);
                Part(b, PrimitiveType.Sphere, new Vector3(0.1f, 0.1f, 0.12f), new Vector3(0, 0.05f, 0.24f), mat, Color.white);
                Part(b, PrimitiveType.Cube, new Vector3(0.03f, 0.03f, 0.08f), new Vector3(0, 0.04f, 0.33f), mat, new Color(0.95f, 0.75f, 0.2f));
                for (int s = 0; s < 2; s++)
                {
                    var pivot = new GameObject(s == 0 ? "L" : "R").transform;
                    pivot.SetParent(b, false);
                    var w = Part(pivot, PrimitiveType.Cube, new Vector3(0.55f, 0.02f, 0.2f), new Vector3((s == 0 ? -1 : 1) * 0.3f, 0, 0), mat, new Color(0.8f, 0.82f, 0.85f));
                    wings[i * 2 + s] = pivot;
                }
                birds[i] = b;
            }
        }

        static Transform Part(Transform parent, PrimitiveType t, Vector3 size, Vector3 at, Material mat, Color c)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", c);
            r.SetPropertyBlock(block);
            return go.transform;
        }

        /// <summary>A simit thrown at a Unity-space point: the nearest gull dives for it.</summary>
        public void Feed(Vector3 at)
        {
            if (birds == null) return;
            float best = float.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                var d = (birds[i].position - at).sqrMagnitude;
                if (d < best) { best = d; diver = i; }
            }
            diveStart = Time.time;
            diveTo = at + new Vector3(0, 1.4f, 0);
        }

        void Update()
        {
            if (birds == null) return;
            float t = Time.time;
            for (int i = 0; i < Count; i++)
            {
                var p = CirclePos(i, t);
                var ahead = CirclePos(i, t + 0.2f);
                if (i == diver)
                {
                    float k = (t - diveStart) / DiveTime;
                    if (k >= 1) diver = -1;
                    else
                    {
                        // down and back up along a smooth arc
                        float dip = Mathf.Sin(k * Mathf.PI);
                        p = Vector3.Lerp(p, diveTo, dip);
                        ahead = Vector3.Lerp(ahead, diveTo, Mathf.Sin(Mathf.Min(1, k + 0.05f) * Mathf.PI));
                    }
                }
                birds[i].position = p;
                var dir = ahead - p;
                if (dir.sqrMagnitude > 1e-6f) birds[i].rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, Mathf.Sin(t + i) * 15);
                // flap in bursts, glide in between
                float flap = Mathf.Sin(t * 0.7f + i * 2.1f) > 0.2f || i == diver ? Mathf.Sin(t * 9f + i) * 35f : 6f;
                wings[i * 2].localRotation = Quaternion.Euler(0, 0, flap);
                wings[i * 2 + 1].localRotation = Quaternion.Euler(0, 0, -flap);
            }
        }
    }
}
