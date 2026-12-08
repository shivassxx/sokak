using System.IO;
using System.Linq;
using NUnit.Framework;
using Sokak.World;
using UnityEngine;

namespace Sokak.Tests.Editor
{
    public class WorldTests
    {
        [Test]
        public void CharactersUseAUrpMaterialThatShipsInTheBuild()
        {
            // the built-in default material of primitives is not in a URP player build (magenta on the phone)
            Assert.IsNotNull(Resources.Load<Material>(PlayerView.MaterialPath), "Resources material missing");
            var v = PlayerView.Create("Test", Color.red);
            try
            {
                foreach (var r in v.GetComponentsInChildren<MeshRenderer>())
                    if (r.GetComponent<TextMesh>() == null) // the name plate keeps the font's own text shader
                        StringAssert.StartsWith("Universal Render Pipeline", r.sharedMaterial.shader.name, r.name);
            }
            finally { Object.DestroyImmediate(v.gameObject); }
        }

        [Test]
        public void LoadsAllObjects()
        {
            var raw = File.ReadAllText("Assets/Resources/World/kahve.json");
            var w = WorldData.Load();
            Assert.Greater(w.objects.Length, 100);
            Assert.AreEqual(raw.Split("\"kind\"").Length - 1, w.objects.Length);
        }

        [Test]
        public void BuildCreatesOneBoxPerVisibleObject()
        {
            var w = WorldData.Load();
            var root = WorldBuilder.Build(w, kind => new Material(Shader.Find("Hidden/InternalErrorShader")));
            try
            {
                var boxes = root.transform.Find("Objects").GetComponentsInChildren<MeshRenderer>();
                Assert.AreEqual(w.objects.Count(o => WorldBuilder.IsVisible(o.kind)), boxes.Length);
                Assert.IsNotNull(root.transform.Find("Ground"));
                Assert.IsNotNull(root.transform.Find("Sea"));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void SpawnIsWalkable()
        {
            var w = WorldData.Load();
            var world = new CollisionWorld(w.ToColliders(), w.half);
            Assert.AreEqual(0, KPhysics.GroundHeight(w.spawn.x, w.spawn.z, 0.5, world));
            var b = Body.Create(w.spawn.x, w.spawn.z);
            KPhysics.StepBody(b, default, KPhysics.SimDt, world);
            Assert.AreEqual(w.spawn.x, b.x, 1e-9, "spawn overlaps a collider and got pushed out");
            Assert.AreEqual(w.spawn.z, b.z, 1e-9);
        }

        [Test]
        public void SeaWallIsInvisible() => Assert.IsFalse(WorldBuilder.IsVisible("seaWall"));
    }
}
