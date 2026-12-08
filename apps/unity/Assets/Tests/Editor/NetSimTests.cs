using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sokak.Net;
using Sokak.World;
using UnityEngine;

namespace Sokak.Tests.Editor
{
    public class MessagesTests
    {
        [Test]
        public void ParsesSnapshot()
        {
            // shaped like the msgpack decode: mixed integer/float types, lists of lists
            var d = new Dictionary<string, object>
            {
                ["t"] = 1733650000123L,
                ["a"] = (byte)7,
                ["me"] = new List<object> { 1.5, 0, -2.25f, 0, 1, 0.8, 0, -1 },
                ["p"] = new List<object>
                {
                    new List<object> { "abc", 3, 0, 4.5, 1.25, (sbyte)4 },
                    new List<object> { "bot1", -1.0, 0.0, 2, -3.1, 8 },
                },
            };
            var s = SnapshotParser.Parse(d);
            Assert.AreEqual(1733650000123.0, s.t);
            Assert.AreEqual(7, s.ack);
            Assert.AreEqual(1.5, s.me[0]);
            Assert.AreEqual(-2.25, s.me[2]);
            Assert.AreEqual(2, s.players.Length);
            Assert.AreEqual("abc", s.players[0].id);
            Assert.AreEqual(4.5, s.players[0].z);
            Assert.AreEqual(4, s.players[0].flags);
            Assert.IsTrue(s.players[1].Aboard);
        }

        [Test]
        public void SnapshotWithoutMeIsNull() =>
            Assert.IsNull(SnapshotParser.Parse(new Dictionary<string, object> { ["t"] = 1, ["a"] = 0, ["p"] = new List<object>() }).me);

        [Test]
        public void InputDictHasProtocolKeys()
        {
            var d = InputMessage.ToDict(12, new MoveInput { mx = 0.5, mz = -1, jump = true, sprint = true }, 1.25);
            CollectionAssert.AreEquivalent(new[] { "s", "mx", "mz", "j", "c", "y", "r" }, d.Keys.ToArray());
            Assert.AreEqual(12, d["s"]);
            Assert.AreEqual(1, d["j"]);
            Assert.AreEqual(0, d["c"]);
            Assert.AreEqual(1, d["r"]);
            Assert.AreEqual(1.25, d["y"]);
        }
    }

    public class WebSpaceTests
    {
        [Test]
        public void FlipsZ() => Assert.AreEqual(new Vector3(1, 2, -3), WebSpace.ToUnity(1, 2, 3));

        [Test]
        public void YawZeroFacesWebMinusZ()
        {
            // web yaw 0 faces web -z, which is Unity +z
            var f = WebSpace.YawToUnity(0) * Vector3.forward;
            Assert.That(Vector3.Distance(f, Vector3.forward), Is.LessThan(1e-5f));
            // web yaw π/2 faces web -x (forward = (-sin, -cos))
            f = WebSpace.YawToUnity(Mathf.PI / 2) * Vector3.forward;
            Assert.That(Vector3.Distance(f, Vector3.left), Is.LessThan(1e-5f));
        }

        [Test]
        public void CameraRelativeMove()
        {
            // camera looking along Unity +x (yaw 90°), stick up: walk Unity +x = web +x
            var (mx, mz) = WebSpace.MoveFromCamera(90, 0, 1);
            Assert.AreEqual(1, mx, 1e-6);
            Assert.AreEqual(0, mz, 1e-6);
            // camera looking along Unity +z, stick right: Unity +x
            (mx, mz) = WebSpace.MoveFromCamera(0, 1, 0);
            Assert.AreEqual(1, mx, 1e-6);
            // camera looking along Unity +z, stick up: Unity +z = web -z
            (mx, mz) = WebSpace.MoveFromCamera(0, 0, 1);
            Assert.AreEqual(-1, mz, 1e-6);
        }

        [Test]
        public void FacingMatchesWebFormula() => Assert.AreEqual(Mathf.Atan2(-0.6f, -0.8f), WebSpace.FacingOf(0.6, 0.8), 1e-6);
    }

    public class PredictorTests
    {
        static CollisionWorld World()
        {
            var w = WorldData.Load();
            return new CollisionWorld(w.ToColliders(), w.half);
        }

        static readonly MoveInput East = new MoveInput { mx = 1 };

        [Test]
        public void AdvanceProducesOneStepPerSimDt()
        {
            var p = new Predictor(World(), Body.Create(-20, 13.5));
            Assert.AreEqual(0, p.Advance(0.03, East).Count());
            Assert.AreEqual(1, p.Advance(0.03, East).Count());
            Assert.AreEqual(2, p.Advance(0.1, East).Count());
            Assert.AreEqual(3, p.Pending);
        }

        [Test]
        public void ReconcileReplaysPending()
        {
            var w = World();
            var p = new Predictor(w, Body.Create(-20, 13.5));
            var sent = p.Advance(0.25, East).ToList(); // 5 steps
            Assert.AreEqual(5, sent.Count);
            // server agrees up to step 2 but its body is 0.1 m further east
            var server = Body.Create(-20, 13.5);
            KPhysics.StepBody(server, East, KPhysics.SimDt, w);
            KPhysics.StepBody(server, East, KPhysics.SimDt, w);
            server.x += 0.1;
            p.Reconcile(sent[1].seq, new[] { server.x, server.y, server.z, server.vy, 1, server.stamina, 0, -1 });
            var expect = server.Clone();
            for (int i = 0; i < 3; i++) KPhysics.StepBody(expect, East, KPhysics.SimDt, w);
            Assert.AreEqual(expect.x, p.Body.x, 1e-9);
            Assert.AreEqual(3, p.Pending);
            Assert.AreEqual(1, p.Corrections);
        }

        [Test]
        public void MatchingServerIsNotACorrection()
        {
            var w = World();
            var p = new Predictor(w, Body.Create(-20, 13.5));
            var sent = p.Advance(0.1, East).ToList();
            var server = Body.Create(-20, 13.5);
            KPhysics.StepBody(server, East, KPhysics.SimDt, w);
            p.Reconcile(sent[0].seq, new[] { server.x, server.y, server.z, server.vy, 1, server.stamina, 0, -1 });
            Assert.AreEqual(0, p.Corrections);
        }

        [Test]
        public void LongFrameCapsSteps()
        {
            var p = new Predictor(World(), Body.Create(-20, 13.5));
            Assert.AreEqual(Predictor.MaxStepsPerFrame, p.Advance(3.0, East).Count());
            // the leftover time is dropped, not carried into the next frame
            Assert.AreEqual(0, p.Advance(0.01, East).Count());
        }

        [Test]
        public void TeleportClearsPending()
        {
            var p = new Predictor(World(), Body.Create(-20, 13.5));
            p.Advance(0.2, East).ToList();
            p.Teleport(-3, 0, -2.6);
            Assert.AreEqual(0, p.Pending);
            Assert.AreEqual(-3, p.Body.x);
            Assert.AreEqual(-2.6, p.Body.z);
        }

        [Test]
        public void FrozenDoesNotStep()
        {
            var p = new Predictor(World(), Body.Create(-20, 13.5)) { Frozen = true };
            Assert.AreEqual(0, p.Advance(0.5, East).Count());
            Assert.AreEqual(-20, p.Body.x);
        }
    }
}
