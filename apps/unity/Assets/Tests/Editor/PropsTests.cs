using NUnit.Framework;
using Sokak.World;
using UnityEngine;

namespace Sokak.Tests.Editor
{
    public class PropsTests
    {
        [Test]
        public void CatchesReadLikeTheWeb()
        {
            Assert.AreEqual("Bir lüfer tuttun!", Props.CatchToast("lufer", null));
            Assert.AreEqual("Ayşe bir çinekop tuttu!", Props.CatchToast("cinekop", "Ayşe"));
            Assert.AreEqual("Denizden eski bir ayakkabı çıkardın!", Props.CatchToast("ayakkabi", null));
            Assert.AreEqual("Ali denizden eski bir ayakkabı çıkardı!", Props.CatchToast("ayakkabi", "Ali"));
            Assert.AreEqual("Çinekop!", Props.CatchBubble("cinekop"), "Turkish capital Ç");
            Assert.AreEqual("İstavrit!", Props.CatchBubble("istavrit"), "Turkish capital İ, not I");
            Assert.IsNull(Props.CatchToast("nope", null));
        }

        [Test]
        public void FishingStatesGuideThePlayer()
        {
            Assert.AreEqual("Olta at", Props.FishVerb(0));
            Assert.AreEqual("Çek", Props.FishVerb(1));
            Assert.AreEqual("Çek", Props.FishVerb(2));
            Assert.IsNull(Props.FishHint(0));
            StringAssert.Contains("bekle", Props.FishHint(1).ToLowerInvariant());
            StringAssert.Contains("Vurdu", Props.FishHint(2));
        }

        [Test]
        public void SeaSideMatchesTheServer()
        {
            // bySea in packages/shared/src/kahve.ts: z > SEA_Z − 3.2 && x < 32
            Assert.IsTrue(Props.BySea(0, 31.5));
            Assert.IsFalse(Props.BySea(0, 30));
            Assert.IsFalse(Props.BySea(33, 33));
        }

        [Test]
        public void BobberLandsOnTheWaterAhead()
        {
            // standing on the sahil edge facing the sea (web +z = Unity −z)
            var body = WebSpace.ToUnity(0, 0, 32);
            var b = Props.BobberAt(body, Quaternion.LookRotation(Vector3.back));
            Assert.AreEqual(Props.SeaY, b.y, 1e-4);
            Assert.Less(b.z, -(float)Props.SeaZ, "out on the water, not on the quay");
            // facing the kahve: still thrown over the water, never behind on land
            var back = Props.BobberAt(body, Quaternion.LookRotation(Vector3.forward));
            Assert.Less(back.z, -(float)Props.SeaZ);
        }

        [Test]
        public void HandheldItemsHaveProps()
        {
            foreach (var it in Sokak.UI.ActivityUi.Items) Assert.IsTrue(Props.PropOf(it.id).HasValue, it.id);
            Assert.IsFalse(Props.PropOf("").HasValue);
        }

        [Test]
        public void UsingAnItemShowsABubble()
        {
            Assert.AreEqual("Oh be!", Sokak.UI.ActivityUi.UseBubble("drink"));
            Assert.AreEqual("Mmm!", Sokak.UI.ActivityUi.UseBubble("eat"));
            Assert.IsNull(Sokak.UI.ActivityUi.UseBubble("fish"), "fishing has its own feedback");
        }

        [Test]
        public void GullsCircleOverTheSahil()
        {
            for (int i = 0; i < Gulls.Count; i++)
                for (float t = 0; t < 60; t += 3.7f)
                {
                    var p = Gulls.CirclePos(i, t);
                    Assert.That(p.y, Is.InRange(6f, 16f), "above the lamps, below the clouds");
                    Assert.Less(p.z, -(float)Props.SeaZ + 12, "over the sahil and the water");
                }
        }
    }
}
