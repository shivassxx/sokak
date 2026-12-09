using UnityEngine;

namespace Sokak.World
{
    /// <summary>
    /// The photo surfaces (Poly Haven CC0, see Docs/ThirdPartyAssets.md), the same nine slices the web
    /// packs into public/textures/surf_*.jpg, and which world kind uses which. Surfaces tile in metres:
    /// world meshes carry UVs in metres and the material scales them by 1 / Scale.
    /// </summary>
    public static class Surfaces
    {
        public static readonly string[] Slices = { "plaster", "brick", "tiles", "asphalt", "planks", "setts", "oak", "marble", "sandstone" };
        /// <summary>metres covered by one tile of each slice (SURF_SCALE in apps/client/src/game/surfaces.ts)</summary>
        public static readonly float[] Scale = { 2.4f, 1.8f, 2.4f, 5f, 2.4f, 2.2f, 1.4f, 1.8f, 3.2f };

        /// <summary>Slice for a world kind or ground key, null for plain colour.</summary>
        public static string SliceOf(string kind) => kind switch
        {
            "building" => "plaster",
            "wall" => "brick",
            "okeyTable" or "lowTable" or "tavla" or "chair" or "stool" or "bench" or "counter" or "shelf" or "marketCounter" or "marketShelf" or "crates" or "cart" => "oak",
            "pier" or "ledge" or "planter" => "sandstone",
            WorldBuilder.GroundMaterial => "setts",
            WorldBuilder.StreetMaterial => "asphalt",
            WorldBuilder.FloorMaterial => "planks",
            _ => null,
        };

        public static float ScaleOf(string slice)
        {
            var i = System.Array.IndexOf(Slices, slice);
            return i >= 0 ? Scale[i] : 1;
        }

        /// <summary>A w × h × d box (centre at the origin) with UVs in metres on every face, so a tiled
        /// texture keeps its real size whatever the box's shape. Normals and tangents included.</summary>
        public static Mesh Box(float w, float h, float d)
        {
            float x = w / 2, y = h / 2, z = d / 2;
            var v = new Vector3[24];
            var n = new Vector3[24];
            var uv = new Vector2[24];
            var tri = new int[36];
            int k = 0, t = 0;
            void Face(Vector3 c, Vector3 right, Vector3 up, float rw, float uh)
            {
                var normal = Vector3.Cross(right, up).normalized;
                var corners = new[] { c - right * (rw / 2) - up * (uh / 2), c + right * (rw / 2) - up * (uh / 2), c + right * (rw / 2) + up * (uh / 2), c - right * (rw / 2) + up * (uh / 2) };
                var uvs = new[] { new Vector2(0, 0), new Vector2(rw, 0), new Vector2(rw, uh), new Vector2(0, uh) };
                for (int i = 0; i < 4; i++) { v[k + i] = corners[i]; n[k + i] = normal; uv[k + i] = uvs[i]; }
                // front side = Cross(v1 − v0, v2 − v0) = Cross(right, up) = the normal
                tri[t++] = k; tri[t++] = k + 1; tri[t++] = k + 2;
                tri[t++] = k; tri[t++] = k + 2; tri[t++] = k + 3;
                k += 4;
            }
            Face(new Vector3(0, 0, -z), Vector3.left, Vector3.up, w, h);    // front (−z)
            Face(new Vector3(0, 0, z), Vector3.right, Vector3.up, w, h);    // back (+z)
            Face(new Vector3(-x, 0, 0), Vector3.forward, Vector3.up, d, h); // left (−x)
            Face(new Vector3(x, 0, 0), Vector3.back, Vector3.up, d, h);     // right (+x)
            Face(new Vector3(0, y, 0), Vector3.right, Vector3.back, w, d);    // top
            Face(new Vector3(0, -y, 0), Vector3.right, Vector3.forward, w, d); // bottom
            var m = new Mesh { name = $"Box {w:0.##}x{h:0.##}x{d:0.##}", vertices = v, normals = n, uv = uv, triangles = tri };
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A flat w × d quad facing up, UVs in metres.</summary>
        public static Mesh Quad(float w, float d)
        {
            float x = w / 2, z = d / 2;
            var m = new Mesh
            {
                name = $"Quad {w:0.##}x{d:0.##}",
                vertices = new[] { new Vector3(-x, 0, -z), new Vector3(x, 0, -z), new Vector3(x, 0, z), new Vector3(-x, 0, z) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                uv = new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, d), new Vector2(0, d) },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
            };
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }
}
