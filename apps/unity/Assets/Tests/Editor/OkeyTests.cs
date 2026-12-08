using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sokak.Net;
using Sokak.Okey;

namespace Sokak.Tests.Editor
{
    public class OkeyTests
    {
        static int T(int color, int num, int copy = 0) => color * 26 + copy * 13 + (num - 1);
        static readonly Face Okey = new Face(0, 6); // red 6

        [Test]
        public void MiniJsonParsesNestedValues()
        {
            var o = (Dictionary<string, object>)MiniJson.Parse("{\"a\":[1,-2.5,null,true],\"b\":{\"c\":\"ş\\\"x\"},\"d\":[]}");
            var a = (List<object>)o["a"];
            Assert.AreEqual(1.0, a[0]);
            Assert.AreEqual(-2.5, a[1]);
            Assert.IsNull(a[2]);
            Assert.AreEqual(true, a[3]);
            Assert.AreEqual("ş\"x", ((Dictionary<string, object>)o["b"])["c"]);
            Assert.AreEqual(0, ((List<object>)o["d"]).Count);
        }

        [Test]
        public void FacesAndOkey()
        {
            Assert.AreEqual(new Face(2, 13), OkeyRules.Raw(T(2, 13, 1)));
            Assert.AreEqual(new Face(3, 1), OkeyRules.OkeyFace(T(3, 13)));
            Assert.IsNull(OkeyRules.Play(T(0, 6), Okey));
            Assert.AreEqual(Okey, OkeyRules.Play(104, Okey));
            Assert.IsTrue(OkeyRules.IsJoker(T(0, 6, 1), Okey));
            Assert.IsFalse(OkeyRules.IsJoker(104, Okey));
        }

        [Test]
        public void SeriesValues()
        {
            Assert.AreEqual(1 + 2 + 3, OkeyRules.SeriesValue(new[] { T(1, 1), T(1, 2), T(1, 3) }, Okey));
            Assert.AreEqual(12 + 13 + 1, OkeyRules.SeriesValue(new[] { T(3, 12), T(3, 13), T(3, 1) }, Okey));
            Assert.AreEqual(-1, OkeyRules.SeriesValue(new[] { T(3, 13), T(3, 1), T(3, 2) }, Okey));
            Assert.AreEqual(4 + 5 + 6, OkeyRules.SeriesValue(new[] { T(1, 4), T(0, 6), T(1, 6) }, Okey)); // okey fills the 5
            Assert.AreEqual(27, OkeyRules.SeriesValue(new[] { T(0, 9), T(1, 9), T(2, 9) }, Okey));
            Assert.AreEqual(-1, OkeyRules.SeriesValue(new[] { T(0, 9), T(0, 9, 1), T(2, 9) }, Okey));
            Assert.IsTrue(OkeyRules.IsPair(new[] { T(2, 3), T(2, 3, 1) }, Okey));
            Assert.IsTrue(OkeyRules.IsPair(new[] { T(2, 3), T(0, 6) }, Okey));
            Assert.IsFalse(OkeyRules.IsPair(new[] { T(2, 3), T(2, 4) }, Okey));
        }

        [Test]
        public void BestArrangementFindsTheMelds()
        {
            var hand = new[] { T(1, 1), T(1, 2), T(1, 3), T(0, 9), T(1, 9), T(2, 9), T(3, 5), T(2, 12) };
            var melds = OkeyRules.BestArrangement(hand, Okey);
            Assert.AreEqual(2, melds.Count);
            Assert.AreEqual(6 + 27, melds.Sum(m => OkeyRules.SeriesValue(m, Okey)));
            var pairs = OkeyRules.BestPairs(new[] { T(2, 3), T(2, 3, 1), T(1, 7), T(0, 6), T(3, 2) }, Okey);
            Assert.AreEqual(2, pairs.Count);
        }

        [Test]
        public void TableViewParses()
        {
            var json = "{\"gosterge\":4,\"okey\":{\"color\":0,\"num\":6},\"deck\":40,\"handCounts\":[15,14,14,14],\"discards\":[[1,2],[],[],[7]]," +
                       "\"melds\":[{\"id\":3,\"owner\":1,\"kind\":\"run\",\"tiles\":[1,2,3]}],\"opened\":[null,\"series\",null,null],\"penalties\":[0,0,-1,0]," +
                       "\"turn\":2,\"phase\":\"draw\",\"takenFromLeft\":false,\"stealUsed\":[false,true,false,false],\"dealer\":1,\"shown\":[false,false,true,false]," +
                       "\"turnsDone\":[1,1,0,0],\"partners\":false,\"variant\":\"okey\"}";
            var v = TableView.Parse(json);
            Assert.AreEqual(4, v.gosterge);
            Assert.AreEqual(Okey, v.okey);
            Assert.AreEqual(40, v.deck);
            CollectionAssert.AreEqual(new[] { 15, 14, 14, 14 }, v.handCounts);
            Assert.AreEqual(7, v.TopDiscard(3));
            Assert.AreEqual(-1, v.TopDiscard(1));
            Assert.AreEqual("run", v.melds[0].kind);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, v.melds[0].tiles);
            Assert.IsNull(v.opened[0]);
            Assert.AreEqual("series", v.opened[1]);
            Assert.AreEqual(-1, v.penalties[2]);
            Assert.AreEqual(2, v.turn);
            Assert.AreEqual("draw", v.phase);
            Assert.IsTrue(v.stealUsed[1]);
            Assert.IsTrue(v.Normal);
            Assert.IsFalse(TableView.Parse("{\"okey\":{\"color\":1,\"num\":2}}").Normal);
            Assert.IsNull(TableView.Parse(""));
        }

        [Test]
        public void RackSyncKeepsPlacesAndAddsNewTiles()
        {
            var r = new Rack();
            r.Sync(new[] { 10, 11, 12 });
            CollectionAssert.AreEqual(new[] { 10, 11, 12 }, r.Slots.Take(3));
            r.Move(0, 5);
            r.Sync(new[] { 10, 12, 40 }); // 11 left, 40 arrived
            Assert.AreEqual(10, r.Slots[5]);
            Assert.AreEqual(-1, r.Slots[1]);
            Assert.AreEqual(12, r.Slots[2]);
            Assert.AreEqual(40, r.Slots[6]); // after the last tile
            CollectionAssert.AreEquivalent(new[] { 10, 12, 40 }, r.Tiles);
        }

        [Test]
        public void RackMoveSwapsAndIgnoresBadSlots()
        {
            var r = new Rack();
            r.Sync(new[] { 1, 2 });
            r.Move(0, 1);
            CollectionAssert.AreEqual(new[] { 2, 1 }, r.Slots.Take(2));
            r.Move(0, 99);
            r.Move(-1, 0);
            CollectionAssert.AreEqual(new[] { 2, 1 }, r.Slots.Take(2));
        }

        [Test]
        public void RackGroupsSplitOnGapsAndRows()
        {
            var r = new Rack();
            r.Layout(new List<List<int>> { new List<int> { 1, 2, 3 }, new List<int> { 7, 8, 9 } }, new[] { 50 });
            var g = r.Groups();
            Assert.AreEqual(3, g.Count);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, g[0]);
            CollectionAssert.AreEqual(new[] { 7, 8, 9 }, g[1]);
            CollectionAssert.AreEqual(new[] { 50 }, g[2]);
            // a group never straddles the two rows of the ıstaka
            var r2 = new Rack();
            r2.Slots[Rack.RowLength - 1] = 4;
            r2.Slots[Rack.RowLength] = 5;
            Assert.AreEqual(2, r2.Groups().Count);
        }

        [Test]
        public void RackArrangeSeriesPutsMeldsFirst()
        {
            var r = new Rack();
            var hand = new[] { T(3, 5), T(1, 1), T(0, 9), T(1, 2), T(1, 9), T(1, 3), T(2, 9) };
            r.Sync(hand);
            r.ArrangeSeries(Okey);
            var g = r.Groups();
            Assert.AreEqual(3, g.Count);
            Assert.IsTrue(OkeyRules.SeriesValue(g[0], Okey) > 0);
            Assert.IsTrue(OkeyRules.SeriesValue(g[1], Okey) > 0);
            CollectionAssert.AreEqual(new[] { T(3, 5) }, g[2]);
            CollectionAssert.AreEquivalent(hand, r.Tiles);
        }

        [Test]
        public void OpenPlanFromRackGroups()
        {
            var r = new Rack();
            r.Layout(new List<List<int>> { new List<int> { T(1, 11), T(1, 12), T(1, 13) }, new List<int> { T(0, 10), T(1, 10), T(2, 10), T(3, 10) } }, new[] { T(3, 2) });
            var p = OpenPlan.From(r.Groups(), Okey);
            Assert.AreEqual("series", p.mode);
            Assert.AreEqual(36 + 40, p.points);
            Assert.AreEqual(2, p.groups.Count);
        }

        [Test]
        public void ActionsUseTheServerShape()
        {
            Assert.AreEqual("finish", OkeyNet.Finish(12)["t"]);
            Assert.AreEqual(12, OkeyNet.Finish(12)["tile"]);
            var open = OkeyNet.Open(new List<List<int>> { new List<int> { 1, 2, 3 } });
            Assert.AreEqual("open", open["t"]);
            Assert.IsInstanceOf<int[][]>(open["groups"]);
            var cfg = OkeyNet.Config("okey", 50, 1);
            Assert.AreEqual("okey", cfg["variant"]);
            Assert.AreEqual(50, cfg["bet"]);
        }
    }
}
