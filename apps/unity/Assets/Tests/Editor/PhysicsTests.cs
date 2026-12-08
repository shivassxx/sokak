using System;
using System.IO;
using NUnit.Framework;
using Sokak.World;
using UnityEngine;

namespace Sokak.Tests.Editor
{
    public class PhysicsTests
    {
        [Serializable] class GBody { public double x, y, z, vy, stamina; public bool onGround, tired; }
        [Serializable] class GInput { public double mx, mz; public bool jump, crouch, sprint; }
        [Serializable] class GCase { public string name; public GBody start; public GInput[] inputs; public GBody[] after; }
        [Serializable] class Golden { public GCase[] cases; }

        static CollisionWorld World()
        {
            var w = WorldData.Load();
            return new CollisionWorld(w.ToColliders(), w.half);
        }

        [Test]
        public void GoldenTracesMatch()
        {
            var g = JsonUtility.FromJson<Golden>(File.ReadAllText("Assets/Tests/Editor/Fixtures/physics-golden.json"));
            Assert.AreEqual(6, g.cases.Length);
            var world = World();
            foreach (var c in g.cases)
            {
                var b = new Body { x = c.start.x, y = c.start.y, z = c.start.z, vy = c.start.vy, onGround = c.start.onGround, stamina = c.start.stamina, tired = c.start.tired };
                for (int i = 0; i < c.inputs.Length; i++)
                {
                    var gi = c.inputs[i];
                    KPhysics.StepBody(b, new MoveInput { mx = gi.mx, mz = gi.mz, jump = gi.jump, crouch = gi.crouch, sprint = gi.sprint }, KPhysics.SimDt, world);
                    var e = c.after[i];
                    var at = $"{c.name} step {i}";
                    Assert.AreEqual(e.x, b.x, 1e-6, at + " x");
                    Assert.AreEqual(e.y, b.y, 1e-6, at + " y");
                    Assert.AreEqual(e.z, b.z, 1e-6, at + " z");
                    Assert.AreEqual(e.vy, b.vy, 1e-6, at + " vy");
                    Assert.AreEqual(e.stamina, b.stamina, 1e-6, at + " stamina");
                    Assert.AreEqual(e.onGround, b.onGround, at + " onGround");
                    Assert.AreEqual(e.tired, b.tired, at + " tired");
                }
            }
        }

        [Test]
        public void StaysInsideBounds()
        {
            var world = World();
            var b = Body.Create(0, 18);
            for (int i = 0; i < 400; i++) KPhysics.StepBody(b, new MoveInput { mx = 1 }, KPhysics.SimDt, world);
            Assert.LessOrEqual(b.x, 48 - KPhysics.PlayerRadius + 1e-9);
        }
    }
}
