using NUnit.Framework;
using Sokak.UI;
using Sokak.World;
using UnityEngine;

namespace Sokak.Tests.Editor
{
    /// <summary>Reference values from packages/shared/src/vapur.ts (run with tsx).</summary>
    public class VapurTests
    {
        const double Eps = 1e-6;

        [Test]
        public void RouteLengthMatchesTheServer() => Assert.AreEqual(590.4585545045296, Vapur.RouteLength, 1e-9);

        [Test]
        public void DockedAtTheStartOfTheCycle()
        {
            var v = Vapur.State(10000);
            Assert.AreEqual("docked", v.phase);
            Assert.IsTrue(v.boardable);
            Assert.AreEqual(40, v.x, Eps);
            Assert.AreEqual(43, v.z, Eps);
            Assert.AreEqual(-1.0752728908854947, v.y, Eps);
            Assert.AreEqual(20, v.eta, Eps);
        }

        [TestCase(31000, "leaving", 40.24339487656499, 42.99935776101622, 0.0054161458280018605)]
        [TestCase(60000, "cruise", 121.16942996226352, 143.3181652109459, -2.0622627170273824)]
        [TestCase(90000, "cruise", -73.931947214144, 160.20416053889045, 2.3846886045577955)]
        [TestCase(120000, "arriving", 33.91672910437141, 42.87484897768237, -0.03616536064770051)]
        public void SailsTheSameRoute(double t, string phase, double x, double z, double yaw)
        {
            var v = Vapur.State(t);
            Assert.AreEqual(phase, v.phase);
            Assert.IsFalse(v.boardable);
            Assert.AreEqual(x, v.x, 1e-6);
            Assert.AreEqual(z, v.z, 1e-6);
            Assert.AreEqual(yaw, v.yaw, 1e-6);
        }

        [Test]
        public void EpochTimesWork()
        {
            var v = Vapur.State(1700000000123);
            Assert.AreEqual("docked", v.phase);
            Assert.AreEqual(0.123, v.t, 1e-6);
        }

        [Test]
        public void DeckToWorld()
        {
            var w = Vapur.DeckToWorld(new VapurState { x = 10, y = -1, z = 20, yaw = 0.7 }, -13.6, 2.4);
            Assert.AreEqual(1.1442687023014144, w.x, Eps);
            Assert.AreEqual(3.82, w.y, Eps);
            Assert.AreEqual(30.596981795915372, w.z, Eps);
        }

        [Test]
        public void DeckWalkStopsAtTheEdges()
        {
            var p = new DeckPos(-13.6, -2.4);
            for (int i = 0; i < 30; i++) p = Vapur.StepDeck(p, 1, 0.3, 0.05);
            Assert.AreEqual(-10.9, p.x, Eps);
            Assert.AreEqual(-1.2793432462912535, p.z, Eps);
            var q = new DeckPos(-12, 0);
            for (int i = 0; i < 40; i++) q = Vapur.StepDeck(q, 0.2, 1, 0.05);
            Assert.AreEqual(-10.98019609728145, q.x, Eps);
            Assert.AreEqual(3.45, q.z, Eps);
        }

        [Test]
        public void DrawnBoatMatchesTheDeckFrame()
        {
            var v = Vapur.State(60000);
            var go = new GameObject("boat");
            try
            {
                VapurView.Place(go.transform, v);
                // deck-local (lx, lz) is Unity local (lx, DeckY, −lz)
                var drawn = go.transform.TransformPoint(new Vector3(-13.6f, (float)Vapur.DeckY, -2.4f));
                var w = Vapur.DeckToWorld(v, -13.6, 2.4);
                var expected = WebSpace.ToUnity(w.x, w.y, w.z);
                Assert.Less(Vector3.Distance(drawn, expected), 1e-3f, $"{drawn} vs {expected}");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void RiderWalksInTheDeckFrameAndReconciles()
        {
            var pr = new Predictor(new CollisionWorld(new Aabb[0], 100), Body.Create(40, 30));
            pr.ReconcileDeck(0, -12, 0, 0, 0);
            Assert.IsNotNull(pr.Deck);
            // boat heading π/2: web +x input is deck +z
            var sent = pr.Advance(KPhysics.SimDt * 4 + 1e-6, new MoveInput { mx = 1 }, System.Math.PI / 2);
            Assert.AreEqual(4, sent.Count);
            Assert.AreEqual(0, sent[0].input.mx, 1e-9);
            Assert.AreEqual(1, sent[0].input.mz, 1e-9);
            var after = pr.Deck.Value;
            Assert.AreEqual(-12, after.x, 1e-9);
            Assert.Greater(after.z, 0);
            // the server acked the first two steps: replaying the other two lands at the same spot
            var two = new DeckPos(-12, 0);
            for (int i = 0; i < 2; i++) two = Vapur.StepDeck(two, 0, 1, KPhysics.SimDt);
            pr.ReconcileDeck(sent[1].seq, two.x, two.z, 0, 0);
            Assert.AreEqual(0, pr.Corrections);
            pr.LeaveDeck();
            Assert.IsNull(pr.Deck);
        }

        [Test]
        public void TimetableText()
        {
            StringAssert.Contains("iskelede", VapurUi.Timetable(Vapur.State(10000), false));
            StringAssert.Contains("Seferdeyiz", VapurUi.Timetable(Vapur.State(60000), true));
        }
    }
}
