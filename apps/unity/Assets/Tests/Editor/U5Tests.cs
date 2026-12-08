using System;
using System.Collections.Generic;
using NUnit.Framework;
using Sokak.Net;
using Sokak.Net.State;
using Sokak.Okey;
using Sokak.UI;

namespace Sokak.Tests.Editor
{
    public class U5Tests
    {
        [TestCase(1, "e", "i")]
        [TestCase(2, "ye", "yi")]
        [TestCase(3, "e", "ü")]
        [TestCase(4, "e", "ü")]
        [TestCase(5, "e", "i")]
        [TestCase(6, "ya", "yı")]
        [TestCase(7, "ye", "yi")]
        [TestCase(8, "e", "i")]
        [TestCase(9, "a", "u")]
        [TestCase(10, "a", "u")]
        public void TurkishNumberEndings(int n, string dative, string accusative)
        {
            Assert.AreEqual(dative, OkeyTableUi.Suffix(n, true));
            Assert.AreEqual(accusative, OkeyTableUi.Suffix(n, false));
        }

        [Test]
        public void TileNames()
        {
            Assert.AreEqual("kırmızı 1", OkeyText.Tile(0));
            Assert.AreEqual("sarı 5", OkeyText.Tile(26 + 4));
            Assert.AreEqual("sahte okey", OkeyText.Tile(104));
        }

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        [Test]
        public void ReplayText()
        {
            var msg = D("table", 0.0, "handNo", 2.0, "finisher", 1.0, "okeyFinish", true,
                "melds", new List<object> { D("tiles", new List<object> { 0.0, 1.0, 2.0 }) },
                "moves", new List<object>
                {
                    D("s", 0.0, "k", "draw", "from", "deck"),
                    D("s", 1.0, "k", "draw", "from", "left", "tile", 3.0),
                    D("s", 1.0, "k", "discard", "tile", 4.0, "islek", true),
                    D("s", 2.0, "k", "open", "mode", "series", "points", 105.0),
                });
            var text = OkeyText.Replay(msg, s => "Oyuncu" + s);
            StringAssert.Contains("El 2: Oyuncu1 bitirdi, okey atarak!", text);
            StringAssert.Contains("per: kırmızı 1, kırmızı 2, kırmızı 3", text);
            StringAssert.Contains("Oyuncu0 desteden çekti", text);
            StringAssert.Contains("Oyuncu1 soldan aldı: kırmızı 4", text);
            StringAssert.Contains("Oyuncu1 attı: kırmızı 5 (işlek!)", text);
            StringAssert.Contains("Oyuncu2 elini açtı (105)", text);
            StringAssert.Contains("deste bitti", OkeyText.Replay(D("handNo", 1.0, "finisher", null), s => "x"));
        }

        [Test]
        public void SpectatorShowsCountsAndPiles()
        {
            var v = TableView.Parse("{\"gosterge\":0,\"okey\":{\"color\":0,\"num\":2},\"deck\":40,\"turn\":2,\"dealer\":0,\"handCounts\":[21,21,22,21],\"discards\":[[5],[],[],[]],\"melds\":[],\"opened\":[null,\"series\",null,null],\"penalties\":[0,0,0,0],\"turnsDone\":[1,1,0,0],\"phase\":\"draw\",\"stealUsed\":[false,false,false,false],\"shown\":[false,false,false,false]}");
            var text = OkeyText.Spectator(v, s => "P" + s, new[] { 0, 10, 0, 0 }, 1, 3);
            StringAssert.Contains("Deste 40", text);
            StringAssert.Contains("P0: 21 taş · attığı kırmızı 6", text);
            StringAssert.Contains("P1: 21 taş · açtı · attığı - · puan 10", text);
            StringAssert.Contains("▶ P2", text);
        }

        [Test]
        public void LevelsAndTitles()
        {
            Assert.AreEqual(1, ProfileUi.Level(0, 0));
            Assert.AreEqual(2, ProfileUi.Level(4, 0));
            Assert.AreEqual("Çaylak", ProfileUi.Title(1));
            Assert.AreEqual("Usta", ProfileUi.Title(9));
            Assert.AreEqual("Efsane", ProfileUi.Title(18));
        }

        [Test]
        public void MissionsCountOnlyToday()
        {
            var json = "{\"day\":\"2026-12-08\",\"progress\":{\"tea\":1,\"gulls\":2}}";
            var p = ProfileUi.Progress(json, "2026-12-08");
            Assert.AreEqual(1, p["tea"]);
            Assert.AreEqual(2, p["gulls"]);
            Assert.AreEqual(0, ProfileUi.Progress(json, "2026-12-09").Count);
            Assert.AreEqual("2026-12-09", ProfileUi.MissionDay(new DateTime(2026, 12, 8, 22, 0, 0, DateTimeKind.Utc)));
            var me = new KPlayer { name = "Ali", money = 30, played = 4, missions = json };
            var text = ProfileUi.Describe(me, new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc));
            StringAssert.Contains("Seviye 2 · Acemi", text);
            StringAssert.Contains("[x] Masana çay ısmarla (1/1) +40 ₺", text);
            StringAssert.Contains("[ ] Martılara 3 kez simit at (2/3)", text);
        }
    }
}
