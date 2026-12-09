using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sokak.Net;
using Sokak.UI;
using Sokak.World;
using UnityEngine;

namespace Sokak.Tests.Editor
{
    public class WardrobeFriendsTests
    {
        static string Repo(string rel) => Path.GetFullPath(Path.Combine(Application.dataPath, "../../..", rel));

        static int Bit(string id) => 1 << Accessories.Index(id);

        [Test]
        public void AccessoryListMatchesShared()
        {
            // the list is append-only: an item's index is its bit in every mask
            var ts = File.ReadAllText(Repo("packages/shared/src/accessories.ts"));
            var rows = Regex.Matches(ts, @"\{ id: '(\w+)', slot: '(\w+)', emoji: '[^']*', name: '([^']*)', price: (\d+)(?:, ach: '(\w+)')? \}")
                .Cast<Match>().Select(m => (m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, int.Parse(m.Groups[4].Value), m.Groups[5].Success ? m.Groups[5].Value : null)).ToArray();
            Assert.AreEqual(8, rows.Length, "parsed the shared list");
            CollectionAssert.AreEqual(rows, Accessories.All.Select(a => (a.id, a.slot, a.name, a.price, a.ach)).ToArray());
            Assert.AreEqual(rows.Select(r => r.Item2).Distinct().OrderBy(s => s), Accessories.Slots.Select(s => s.id).OrderBy(s => s));
        }

        [Test]
        public void ServerHttpBaseFollowsTheSocket()
        {
            Assert.AreEqual("https://okey.shivassai.com", ServerConfig.HttpBase("wss://okey.shivassai.com"));
            Assert.AreEqual("http://127.0.0.1:2567", ServerConfig.HttpBase("ws://127.0.0.1:2567/"));
        }

        [Test]
        public void WardrobeRowsSayWhatEachItemCanDo()
        {
            var owned = Bit("kasket") | Bit("gunes");
            var worn = Bit("kasket");
            var rows = WardrobeUi.Rows(owned, worn, 1000).ToDictionary(r => r.id);
            Assert.AreEqual(Accessories.All.Length, rows.Count);
            Assert.AreEqual(WardrobeUi.Act.TakeOff, rows["kasket"].act);
            Assert.AreEqual("Üstünde", rows["kasket"].status);
            Assert.AreEqual(WardrobeUi.Act.Wear, rows["gunes"].act);
            Assert.AreEqual("Senin", rows["gunes"].status);
            Assert.AreEqual(WardrobeUi.Act.Buy, rows["biyik"].act);
            Assert.AreEqual("200 ₺", rows["biyik"].status);
            Assert.AreEqual(WardrobeUi.Act.None, rows["fotr"].act, "1500 ₺ with 1000 in the pocket");
            Assert.AreEqual("1.500 ₺ (paran yetmiyor)", rows["fotr"].status);
            Assert.AreEqual(WardrobeUi.Act.None, rows["tespih"].act, "not for sale");
            Assert.AreEqual("Masanın kurdu başarımıyla", rows["tespih"].status);
        }

        [Test]
        public void AchievementItemsOnceEarnedCanBeWorn()
        {
            var rows = WardrobeUi.Rows(Bit("tespih"), 0, 0).ToDictionary(r => r.id);
            Assert.AreEqual(WardrobeUi.Act.Wear, rows["tespih"].act);
        }

        [Test]
        public void WornAccessoriesAreDrawnAndRemoved()
        {
            var v = PlayerView.Create("Ayşe", Color.white);
            try
            {
                v.SetAccessories(Bit("kasket") | Bit("biyik"));
                Assert.IsNotNull(v.transform.Find("Acc_kasket") ?? FindDeep(v.transform, "Acc_kasket"));
                Assert.IsNotNull(FindDeep(v.transform, "Acc_biyik"));
                v.SetAccessories(Bit("biyik"));
                Assert.IsNull(FindDeep(v.transform, "Acc_kasket"), "taken off");
                Assert.IsNotNull(FindDeep(v.transform, "Acc_biyik"));
                v.SetAccessories(0);
                Assert.IsNull(FindDeep(v.transform, "Acc_biyik"));
            }
            finally { Object.DestroyImmediate(v.gameObject); }
        }

        [Test]
        public void AccessoriesSitOnTheAvatarsHead()
        {
            if (!Sokak.Editor.CharacterAssets.Present) Assert.Ignore("Rocketbox avatars not imported");
            var v = PlayerView.Create("Ayşe", Color.white, false, 0);
            try
            {
                v.SetAccessories(Bit("kasket"));
                var hat = FindDeep(v.transform, "Acc_kasket");
                Assert.IsNotNull(hat);
                var head = v.Anim.GetBoneTransform(HumanBodyBones.Head);
                Assert.IsTrue(hat.IsChildOf(head), "follows the head");
                Assert.That(hat.position.y, Is.InRange(1.55f, 2.0f), "on top of an adult's head");
                Assert.That(hat.lossyScale.x, Is.InRange(0.1f, 0.4f), "metre sizes whatever the bone scale");
            }
            finally { Object.DestroyImmediate(v.gameObject); }
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var f = FindDeep(c, name);
                if (f != null) return f;
            }
            return null;
        }

        const string FriendsJson = "{\"code\":\"MYCODE\",\"friends\":[" +
            "{\"code\":\"C1\",\"name\":\"Veli\",\"online\":null}," +
            "{\"code\":\"C2\",\"name\":\"Ayşe\",\"online\":{\"roomId\":\"room2\",\"salon\":\"Sahil\"}}," +
            "{\"code\":\"C3\",\"name\":\"Can\",\"online\":{\"roomId\":\"here\",\"salon\":\"Kahve\"}}]," +
            "\"incoming\":[{\"code\":\"R1\",\"name\":\"Ali\"},{\"code\":\"R2\",\"name\":\"Zeki\"}]}";

        [Test]
        public void FriendsViewFromTheApi()
        {
            var v = FriendsUi.Parse(FriendsJson);
            Assert.IsNotNull(v);
            Assert.AreEqual("MYCODE", v.code);
            Assert.AreEqual(3, v.friends.Count);
            Assert.IsNull(v.friends[0].roomId, "offline");
            Assert.AreEqual("room2", v.friends[1].roomId);
            Assert.AreEqual("Sahil", v.friends[1].salon);
            Assert.AreEqual(2, v.incoming.Count);
            Assert.AreEqual("R1", v.incoming[0].code);
            Assert.IsNull(FriendsUi.Parse("null"), "no wallet yet");
            Assert.IsNull(FriendsUi.Parse("<html>"));
        }

        [Test]
        public void FriendRowsOfferWhatCanBeDone()
        {
            var v = FriendsUi.Parse(FriendsJson);
            var here = new[] { ("s1", "Ali"), ("s2", "Can"), ("s3", "Deniz") };
            var rows = FriendsUi.Rows(v, here, "here");

            var ali = rows.Single(r => r.kind == FriendsUi.Kind.Incoming && r.name == "Ali");
            Assert.AreEqual("s1", ali.sessionId, "here: can be accepted");
            var zeki = rows.Single(r => r.kind == FriendsUi.Kind.Incoming && r.name == "Zeki");
            Assert.IsNull(zeki.sessionId, "not here: accept when in the same salon");
            Assert.AreEqual("R2", zeki.code);

            var friends = rows.Where(r => r.kind == FriendsUi.Kind.Friend).ToList();
            CollectionAssert.AreEqual(new[] { "Ayşe", "Can", "Veli" }, friends.Select(f => f.name), "online first");
            Assert.AreEqual("Sahil", friends[0].status);
            Assert.AreEqual("room2", friends[0].goRoom);
            Assert.AreEqual("Burada", friends[1].status);
            Assert.IsNull(friends[1].goRoom, "already together");
            Assert.AreEqual("Çevrimdışı", friends[2].status);
            Assert.IsNull(friends[2].goRoom);

            var people = rows.Where(r => r.kind == FriendsUi.Kind.Here).ToList();
            CollectionAssert.AreEqual(new[] { "Ali", "Can", "Deniz" }, people.Select(p => p.name));
            Assert.AreEqual("Arkadaşın", people[1].status);
            Assert.IsNull(people[1].sessionId, "a friend is not asked again");
            Assert.AreEqual("s3", people[2].sessionId);
        }
    }
}
