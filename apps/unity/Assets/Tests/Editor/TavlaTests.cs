using System.Linq;
using NUnit.Framework;
using Sokak.Tavla;

namespace Sokak.Tests.Editor
{
    public class TavlaTests
    {
        static TavlaPosition Start() => TavlaPosition.Start();

        [Test]
        public void StartPositionHas15EachSide()
        {
            var p = Start();
            Assert.AreEqual(15, p.board.Where(v => v > 0).Sum());
            Assert.AreEqual(15, -p.board.Where(v => v < 0).Sum());
            Assert.AreEqual(2, p.board[23]);
            Assert.AreEqual(-2, p.board[0]);
        }

        [Test]
        public void WhiteMovesDownBlackMovesUp()
        {
            var p = Start();
            var w = TavlaRules.LegalMoves(p, 0, new[] { 3, 1 });
            Assert.IsTrue(w.All(m => m.to < m.from), "white moves 23 → 0");
            Assert.IsTrue(w.Any(m => m.from == 7 && m.to == 4 && m.die == 3));
            var b = TavlaRules.LegalMoves(p, 1, new[] { 3, 1 });
            Assert.IsTrue(b.All(m => m.to > m.from), "black moves 0 → 23");
        }

        [Test]
        public void BlockedPointsAreNotTargets()
        {
            var p = Start();
            // white 6 → black's 5-stack on 11? white from 12 (5 checkers) with 1 lands on 11 (black 5) → blocked
            var w = TavlaRules.LegalMoves(p, 0, new[] { 1, 1 });
            Assert.IsFalse(w.Any(m => m.from == 12 && m.to == 11));
        }

        [Test]
        public void BarMustEnterFirst()
        {
            var p = Start();
            p.board[23] = 1;
            p.bar[0] = 1;
            var w = TavlaRules.LegalMoves(p, 0, new[] { 2, 5 });
            Assert.IsTrue(w.Count > 0);
            Assert.IsTrue(w.All(m => m.from == TavlaRules.Bar));
            Assert.IsTrue(w.Any(m => m.to == 22 && m.die == 2));
        }

        [Test]
        public void BearOffWhenAllHome()
        {
            var p = new TavlaPosition();
            p.board[0] = 2;
            p.board[3] = 13;
            p.board[20] = -15;
            var w = TavlaRules.LegalMoves(p, 0, new[] { 4, 6 });
            Assert.IsTrue(w.Any(m => m.from == 3 && m.to == TavlaRules.Off && m.die == 4));
            Assert.IsTrue(w.Any(m => m.from == 3 && m.to == TavlaRules.Off && m.die == 6), "a bigger die bears off from the highest point");
        }

        [Test]
        public void OnlyOneDiePlayableMustBeTheLargerOne()
        {
            // white's single checker on 7, black blocks 1 (7-6) — 6 blocked, 2 open, then 6 from 5 blocked too
            var p = new TavlaPosition();
            p.board[7] = 1;
            p.board[1] = -2;
            p.board[3] = -2; // 5-2=3 blocked
            p.board[5] = 0;
            p.board[20] = -11;
            p.off[0] = 14;
            var w = TavlaRules.LegalMoves(p, 0, new[] { 2, 6 });
            Assert.IsTrue(w.All(m => m.die == 6 || m.die == 2));
            Assert.AreEqual(1, w.Count);
        }

        [Test]
        public void ApplyMoveHitsABlot()
        {
            var p = new TavlaPosition();
            p.board[10] = 1;
            p.board[8] = -1;
            var q = TavlaRules.Apply(p, 0, new TavlaMove(10, 8, 2, true));
            Assert.AreEqual(1, q.board[8]);
            Assert.AreEqual(1, q.bar[1]);
            Assert.AreEqual(0, p.board[8] + 1, "the original is unchanged");
        }

        [Test]
        public void ViewParses()
        {
            var v = TavlaView.Parse("{\"board\":[2,0,0,0,0,-5,0,-3,0,0,0,5,-5,0,0,0,3,0,5,0,0,0,0,-2],\"bar\":[0,1],\"off\":[0,0],\"turn\":1,\"phase\":\"move\",\"dice\":[3,5],\"rolled\":[3,5],\"moved\":[],\"winner\":null,\"value\":1,\"opening\":[2,4]}");
            Assert.AreEqual(24, v.pos.board.Length);
            Assert.AreEqual(-5, v.pos.board[5]);
            Assert.AreEqual(1, v.pos.bar[1]);
            Assert.AreEqual(1, v.turn);
            Assert.AreEqual("move", v.phase);
            CollectionAssert.AreEqual(new[] { 3, 5 }, v.dice);
            Assert.AreEqual(-1, v.winner);
        }
    }
}
