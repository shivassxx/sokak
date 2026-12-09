using NUnit.Framework;
using Sokak.World;

namespace Sokak.Tests.Editor
{
    public class CharacterTests
    {
        [Test]
        public void AvatarOrderMatchesTheWeb()
        {
            // packages/shared/src/protocol.ts AVATARS: the server stores the index
            CollectionAssert.AreEqual(new[] { "m05", "m01", "f01", "m14", "m02", "m03", "m08", "f04", "f09" }, Characters.AvatarIds);
            Assert.AreEqual("f01", Characters.IdOf(2));
            Assert.AreEqual("m05", Characters.IdOf(9), "out of range wraps");
            Assert.AreEqual("m05", Characters.IdOf(-1));
        }

        [Test]
        public void EmotesHaveClips()
        {
            Assert.AreEqual(1, Characters.EmoteIndex("wave"));
            Assert.AreEqual(2, Characters.EmoteIndex("laugh"));
            Assert.AreEqual(3, Characters.EmoteIndex("dance"));
            Assert.AreEqual(4, Characters.EmoteIndex("point"));
            Assert.AreEqual(0, Characters.EmoteIndex("nope"));
            foreach (var (id, _, _) in Sokak.UI.ChatUi.Emotes) Assert.Greater(Characters.EmoteIndex(id), 0, id);
        }

        [Test]
        public void SpeedEasesTowardTheMeasuredPace()
        {
            float s = 0;
            for (int i = 0; i < 30; i++) s = Characters.EaseSpeed(s, 3.4f, 1 / 60f);
            Assert.That(s, Is.InRange(2.5f, 3.4f), "about half a second to reach walking pace");
            for (int i = 0; i < 60; i++) s = Characters.EaseSpeed(s, 0, 1 / 60f);
            Assert.Less(s, 0.1f);
            Assert.AreEqual(0, Characters.EaseSpeed(0, 50, 1 / 60f) > 50 ? 1 : 0, "never overshoots");
        }

        [Test]
        public void TeleportsDoNotRun()
        {
            Assert.AreEqual(0, Characters.Pace(new UnityEngine.Vector3(0, 0, 0), new UnityEngine.Vector3(20, 0, 0), 1 / 60f), "a jump (seat, boat, respawn) is not a sprint");
            Assert.AreEqual(3, Characters.Pace(new UnityEngine.Vector3(0, 5, 0), new UnityEngine.Vector3(0.05f, 0, 0), 1 / 60f), 1e-3, "height changes do not count");
        }
    
        [Test]
        public void RemoteRebuiltWhenStateDiffers()
        {
            // a pose that arrives before the state draws defaults; once the state is there it must be rebuilt
            var v = PlayerView.Create("…", UnityEngine.Color.gray, false, -1);
            try
            {
                var kp = new Sokak.Net.State.KPlayer { name = "Bakkal Remzi", isBot = true, avatar = 3 };
                Assert.IsFalse(KahveSession.Matches(v, kp));
                var w = PlayerView.Create("Bakkal Remzi (bot)", UnityEngine.Color.gray, false, 3);
                Assert.IsTrue(KahveSession.Matches(w, kp));
                UnityEngine.Object.DestroyImmediate(w.gameObject);
            }
            finally { UnityEngine.Object.DestroyImmediate(v.gameObject); }
        }
}
}
