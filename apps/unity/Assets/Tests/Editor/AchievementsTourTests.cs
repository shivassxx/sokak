using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sokak.UI;

namespace Sokak.Tests.Editor
{
    public class AchievementsTourTests
    {
        static string Repo(string rel) => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../../..", rel));

        [Test]
        public void AchievementListMatchesShared()
        {
            var ts = File.ReadAllText(Repo("packages/shared/src/achievements.ts"));
            var rows = Regex.Matches(ts, @"\{ id: '(\w+)', group: '(\w+)', emoji: '[^']*', title: '([^']*)', desc: '[^']*', counter: '(\w+)', goal: (\d+), reward: (\d+) \}")
                .Cast<Match>().Select(m => (m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, m.Groups[4].Value, int.Parse(m.Groups[5].Value), int.Parse(m.Groups[6].Value))).ToArray();
            Assert.Greater(rows.Length, 15, "parsed the shared list");
            CollectionAssert.AreEqual(rows, AchievementsUi.All.Select(a => (a.id, a.group, a.title, a.counter, a.goal, a.reward)).ToArray());
        }

        [Test]
        public void ApiUrlFollowsTheServer()
        {
            Assert.AreEqual("https://okey.shivassai.com/api/achievements?device=abc", AchievementsUi.ApiUrl("wss://okey.shivassai.com", "abc"));
            Assert.AreEqual("http://127.0.0.1:2567/api/achievements?device=a%20b", AchievementsUi.ApiUrl("ws://127.0.0.1:2567/", "a b"));
        }

        [Test]
        public void AchievementProgressFromTheApi()
        {
            var s = AchievementsUi.ParseState("{\"c\":{\"okeyWon\":4,\"tea\":25},\"got\":[\"tea20\"],\"total\":21}");
            Assert.AreEqual(4, s.Count("okeyWon"));
            Assert.AreEqual(0, s.Count("fish"));
            Assert.IsTrue(s.Got("tea20"));
            var okey = AchievementsUi.Describe(s, "okey");
            StringAssert.Contains("[ ] Masanın kurdu (4/10) +300 ₺", okey);
            StringAssert.Contains("[x] Çay tiryakisi (20/20)", AchievementsUi.Describe(s, "kahve"), "done shows the goal, not the raw counter");
            Assert.AreEqual(1, AchievementsUi.DoneCount(s));
            Assert.AreEqual(0, AchievementsUi.DoneCount(AchievementsUi.ParseState("not json")));
        }

        const string OpenTour = "{\"phase\":\"open\",\"fee\":100,\"host\":\"h1\",\"entrants\":[{\"id\":\"h1\",\"name\":\"Ayşe\",\"bot\":false},{\"id\":\"me\",\"name\":\"Can\",\"bot\":false}],\"pool\":200,\"semis\":[],\"final\":null,\"podium\":[]}";

        [Test]
        public void TourParsesTheServerView()
        {
            var t = TourUi.Parse(OpenTour);
            Assert.AreEqual("open", t.phase);
            Assert.AreEqual(100, t.fee);
            Assert.AreEqual(2, t.entrants.Count);
            Assert.AreEqual("Can", t.entrants[1].name);
            Assert.IsNull(t.final);
            Assert.AreEqual("idle", TourUi.Parse("").phase, "no turnuva yet");
            var done = TourUi.Parse("{\"phase\":\"done\",\"fee\":0,\"host\":\"\",\"entrants\":[],\"pool\":0,\"semis\":[{\"table\":0,\"players\":[{\"id\":\"a\",\"name\":\"Ali\",\"bot\":false}],\"totals\":[12]}],\"final\":{\"table\":1,\"players\":[],\"totals\":null},\"podium\":[{\"name\":\"Ali\",\"bot\":false,\"prize\":150}]}");
            Assert.AreEqual(12, done.semis[0].totals[0]);
            Assert.IsNull(done.final.totals);
            Assert.AreEqual(150, done.podium[0].prize);
        }

        [Test]
        public void TourOffersTheRightActions()
        {
            var t = TourUi.Parse(OpenTour);
            Assert.AreEqual(TourUi.Act.Leave | TourUi.Act.Start, TourUi.Actions(t, "h1"), "the host can leave and start");
            Assert.AreEqual(TourUi.Act.Leave, TourUi.Actions(t, "me"));
            Assert.AreEqual(TourUi.Act.Join, TourUi.Actions(t, "x"));
            Assert.AreEqual(TourUi.Act.Open, TourUi.Actions(TourUi.Parse(""), "x"));
            var text = TourUi.Describe(t, "me");
            StringAssert.Contains("Giriş 100 ₺", text);
            StringAssert.Contains("Ödül havuzu 200 ₺", text);
            StringAssert.Contains("Ayşe (kurucu)", text);
            StringAssert.Contains("Can (sen)", text);
        }
    }
}
