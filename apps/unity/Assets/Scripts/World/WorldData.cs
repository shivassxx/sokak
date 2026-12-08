using System;
using UnityEngine;

namespace Sokak.World
{
    /// <summary>The kahve layout exported from packages/shared (pnpm gen:unity-world).</summary>
    [Serializable]
    public class WorldData
    {
        [Serializable] public class Point { public double x, z; }
        [Serializable] public class Spot { public double x, z, yaw, h; }
        [Serializable] public class Shop { public string id; public double x, z; }
        [Serializable]
        public class Obj
        {
            public string kind;
            public double x, z, w, d, y, h;
            public bool solid, opaque;
            public int tint;
        }

        public double half, seaZ;
        public Point spawn, cayci;
        public Obj[] objects;
        public Point[] tables, tavla;
        public Shop[] shops;
        public Spot[] spots;

        public const string ResourcePath = "World/kahve";

        public static WorldData Load()
        {
            var text = Resources.Load<TextAsset>(ResourcePath);
            if (text == null) throw new InvalidOperationException("Resources/World/kahve.json missing: run pnpm gen:unity-world");
            return JsonUtility.FromJson<WorldData>(text.text);
        }

        public Aabb[] ToColliders()
        {
            var a = new Aabb[objects.Length];
            for (int i = 0; i < objects.Length; i++)
            {
                var o = objects[i];
                a[i] = new Aabb
                {
                    minX = o.x - o.w / 2, maxX = o.x + o.w / 2,
                    minY = o.y, maxY = o.y + o.h,
                    minZ = o.z - o.d / 2, maxZ = o.z + o.d / 2,
                    solid = o.solid, opaque = o.opaque,
                };
            }
            return a;
        }
    }
}
