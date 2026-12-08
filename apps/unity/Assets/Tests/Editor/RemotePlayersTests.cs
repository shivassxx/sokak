using NUnit.Framework;
using Sokak.Net;
using Sokak.World;

namespace Sokak.Tests.Editor
{
    public class RemotePlayersTests
    {
        static RemoteSnap P(string id, double x, double yaw = 0, int flags = 0) => new RemoteSnap { id = id, x = x, z = 1, yaw = yaw, flags = flags };

        [Test]
        public void InterpolatesBetweenSnapshots()
        {
            var r = new RemotePlayers();
            r.Push(0, new[] { P("a", 0) });
            r.Push(50, new[] { P("a", 1) });
            Assert.AreEqual(0.5, r.Sample(25)["a"].x, 1e-9);
            Assert.AreEqual(1, r.Sample(25)["a"].z, 1e-9);
        }

        [Test]
        public void HoldsLatestWithoutExtrapolating()
        {
            var r = new RemotePlayers();
            r.Push(0, new[] { P("a", 0) });
            r.Push(50, new[] { P("a", 1) });
            Assert.AreEqual(1, r.Sample(500)["a"].x, 1e-9);
            Assert.AreEqual(0, r.Sample(-500)["a"].x, 1e-9);
        }

        [Test]
        public void YawTakesShortestArc()
        {
            var r = new RemotePlayers();
            r.Push(0, new[] { P("a", 0, 3.0) });
            r.Push(50, new[] { P("a", 0, -3.0) });
            var yaw = r.Sample(25)["a"].yaw;
            Assert.Greater(System.Math.Abs(yaw), 3.1, $"went through 0: {yaw}");
        }

        [Test]
        public void AboardPlayerIsMarkedForTheDeck()
        {
            var r = new RemotePlayers();
            r.Push(0, new[] { P("a", 0, 0, 8) });
            Assert.IsTrue(r.Sample(0)["a"].aboard);
            Assert.IsTrue(r.Sample(0)["a"].visible);
        }

        [Test]
        public void SeatedFlagKept()
        {
            var r = new RemotePlayers();
            r.Push(0, new[] { P("a", 0, 0, 4) });
            var p = r.Sample(0)["a"];
            Assert.IsTrue(p.seated);
            Assert.IsTrue(p.visible);
        }

        [Test]
        public void LeftPlayerIsRemoved()
        {
            var r = new RemotePlayers();
            r.Push(0, new[] { P("a", 0), P("b", 0) });
            r.Push(50, new[] { P("b", 0) });
            Assert.IsTrue(r.Sample(50).ContainsKey("a"), "one missed snapshot is not a leave");
            r.Push(100, new[] { P("b", 0) });
            Assert.IsFalse(r.Sample(100).ContainsKey("a"));
            Assert.IsTrue(r.Sample(100).ContainsKey("b"));
        }

        [Test]
        public void ClockOffsetTracksServerTime()
        {
            var c = new ServerClock();
            c.Observe(serverT: 10_000, localMs: 1_000);
            Assert.AreEqual(9_000 + 1_500 - RemotePlayers.DelayMs, c.RenderTime(1_500), 1e-6);
        }
    }
}
