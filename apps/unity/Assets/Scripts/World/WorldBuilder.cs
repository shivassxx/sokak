using System;
using UnityEngine;

namespace Sokak.World
{
    /// <summary>Builds the M2 blockout: one box per exported object, plus ground zones and the sea.
    /// Pure geometry; materials come from the caller (edit-time assets in the Kahve scene).</summary>
    public static class WorldBuilder
    {
        /// <summary>Invisible blockers (the high wall over the sea railing).</summary>
        public static bool IsVisible(string kind) => kind != "seaWall";

        /// <summary>Warm summer-evening blockout palette, by kind.</summary>
        public static Color ColorOf(string kind, int tint) => kind switch
        {
            "wall" => new Color(0.72f, 0.45f, 0.33f),        // brick
            "building" => new Color(0.86f, 0.78f, 0.64f),    // plaster
            "glass" => new Color(0.6f, 0.78f, 0.85f, 0.25f),
            "okeyTable" or "lowTable" or "tavla" => new Color(0.42f, 0.25f, 0.13f),
            "chair" or "stool" or "bench" => new Color(0.55f, 0.36f, 0.2f),
            "counter" or "shelf" or "marketCounter" => new Color(0.5f, 0.3f, 0.16f),
            "car" => tint switch { 0 => new Color(0.75f, 0.1f, 0.1f), 1 => new Color(0.95f, 0.95f, 0.92f), 2 => new Color(0.15f, 0.25f, 0.45f), _ => new Color(0.95f, 0.78f, 0.2f) },
            "railing" or "fence" => new Color(0.2f, 0.22f, 0.24f, 0.8f),
            "lamp" => new Color(0.18f, 0.18f, 0.2f),
            "pier" => new Color(0.8f, 0.75f, 0.68f),
            "ledge" => new Color(0.78f, 0.74f, 0.66f),
            "planter" => new Color(0.35f, 0.5f, 0.25f),
            "tv" => new Color(0.05f, 0.05f, 0.07f),
            _ => new Color(0.6f, 0.58f, 0.55f),
        };

        public static bool IsTransparent(string kind) => kind == "glass" || kind == "railing";

        public const string GroundMaterial = "ground", StreetMaterial = "street", FloorMaterial = "floor", SeaMaterial = "sea";

        public static GameObject Build(WorldData w, Func<string, Material> material)
        {
            var root = new GameObject("World");
            var objs = new GameObject("Objects");
            objs.transform.SetParent(root.transform, false);
            for (int i = 0; i < w.objects.Length; i++)
            {
                var o = w.objects[i];
                if (!IsVisible(o.kind)) continue;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"{o.kind}_{i}";
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>()); // walking uses KPhysics
                go.transform.SetParent(objs.transform, false);
                go.transform.localPosition = new Vector3((float)o.x, (float)(o.y + o.h / 2), (float)o.z);
                go.transform.localScale = new Vector3((float)o.w, (float)o.h, (float)o.d);
                go.GetComponent<MeshRenderer>().sharedMaterial = material(o.kind == "car" ? $"car{o.tint}" : o.kind);
                go.isStatic = true;
            }
            var size = (float)w.half * 2;
            // ground up to the sea, the street, the hall floor, then the sea
            Quad(root, "Ground", 0, 0, ((float)w.seaZ - (float)-w.half) / 2 + (float)-w.half, size, (float)(w.seaZ + w.half), material(GroundMaterial));
            Quad(root, "Street", 0.01f, 0, 13.5f, size, 7, material(StreetMaterial));
            Quad(root, "HallFloor", 0.01f, -3, -12, 34, 24, material(FloorMaterial));
            Quad(root, "Sea", -0.6f, 0, (float)w.seaZ + 100, 600, 200, material(SeaMaterial));
            return root;
        }

        static void Quad(GameObject root, string name, float y, float x, float z, float w, float d, Material m)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Plane);
            q.name = name;
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(root.transform, false);
            q.transform.localPosition = new Vector3(x, y, z);
            q.transform.localScale = new Vector3(w / 10f, 1, d / 10f); // Plane is 10×10
            q.GetComponent<MeshRenderer>().sharedMaterial = m;
            q.isStatic = true;
        }
    }
}
