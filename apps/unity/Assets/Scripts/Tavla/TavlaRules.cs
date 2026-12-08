using System;
using System.Collections.Generic;
using System.Linq;
using Sokak.Net;

namespace Sokak.Tavla
{
    /// <summary>Board: 24 points; &gt; 0 white (side 0) moves 23 → 0, &lt; 0 black (side 1) moves 0 → 23.</summary>
    public class TavlaPosition
    {
        public int[] board = new int[24];
        public int[] bar = new int[2];
        public int[] off = new int[2];

        public static TavlaPosition Start()
        {
            var p = new TavlaPosition();
            p.board[23] = 2; p.board[12] = 5; p.board[7] = 3; p.board[5] = 5;
            p.board[0] = -2; p.board[11] = -5; p.board[16] = -3; p.board[18] = -5;
            return p;
        }

        public TavlaPosition Clone() => new TavlaPosition { board = (int[])board.Clone(), bar = (int[])bar.Clone(), off = (int[])off.Clone() };
        public string Key() => string.Join(",", board) + "|" + bar[0] + "," + bar[1] + "|" + off[0] + "," + off[1];
    }

    public readonly struct TavlaMove
    {
        public readonly int from, to, die;
        public readonly bool hit;
        public TavlaMove(int from, int to, int die, bool hit) { this.from = from; this.to = to; this.die = die; this.hit = hit; }
    }

    /// <summary>C# copy of packages/tavla/src/game.ts move rules, used to highlight legal moves
    /// (the server checks every move again).</summary>
    public static class TavlaRules
    {
        public const int Bar = 24, Off = 25, Points = 24;

        public static int CountAt(TavlaPosition p, int side, int i)
        {
            int v = p.board[i];
            return side == 0 ? (v > 0 ? v : 0) : (v < 0 ? -v : 0);
        }

        public static bool IsHome(int side, int i) => side == 0 ? i <= 5 : i >= 18;

        public static bool AllHome(TavlaPosition p, int side)
        {
            if (p.bar[side] > 0) return false;
            for (int i = 0; i < Points; i++) if (!IsHome(side, i) && CountAt(p, side, i) > 0) return false;
            return true;
        }

        public static int EntryPoint(int side, int die) => side == 0 ? Points - die : die - 1;

        public static List<TavlaMove> SingleMoves(TavlaPosition p, int side, int die)
        {
            int opp = 1 - side;
            var res = new List<TavlaMove>();
            void Target(int to, int from)
            {
                int o = CountAt(p, opp, to);
                if (o < 2) res.Add(new TavlaMove(from, to, die, o == 1));
            }
            if (p.bar[side] > 0)
            {
                Target(EntryPoint(side, die), Bar);
                return res;
            }
            bool home = AllHome(p, side);
            for (int i = 0; i < Points; i++)
            {
                if (CountAt(p, side, i) == 0) continue;
                int t = side == 0 ? i - die : i + die;
                if (t >= 0 && t < Points) { Target(t, i); continue; }
                if (!home) continue;
                int need = side == 0 ? i + 1 : Points - i;
                if (die == need) { res.Add(new TavlaMove(i, Off, die, false)); continue; }
                bool higher = false;
                if (side == 0) for (int j = i + 1; j <= 5 && !higher; j++) higher = CountAt(p, side, j) > 0;
                else for (int j = 18; j < i && !higher; j++) higher = CountAt(p, side, j) > 0;
                if (!higher) res.Add(new TavlaMove(i, Off, die, false));
            }
            return res;
        }

        public static TavlaPosition Apply(TavlaPosition p, int side, TavlaMove m)
        {
            var q = p.Clone();
            int sign = side == 0 ? 1 : -1;
            if (m.from == Bar) q.bar[side]--;
            else q.board[m.from] -= sign;
            if (m.to == Off) q.off[side]++;
            else
            {
                if (m.hit)
                {
                    q.board[m.to] = 0;
                    q.bar[1 - side]++;
                }
                q.board[m.to] += sign;
            }
            return q;
        }

        static int[] Without(IList<int> dice, int d)
        {
            var l = dice.ToList();
            l.Remove(d);
            return l.ToArray();
        }

        static int MaxDiceUse(TavlaPosition p, int side, int[] dice, Dictionary<string, int> memo)
        {
            if (dice.Length == 0) return 0;
            var key = p.Key() + "#" + string.Join("", dice.OrderBy(x => x));
            if (memo.TryGetValue(key, out var hit)) return hit;
            int best = 0;
            foreach (var d in dice.Distinct())
            {
                foreach (var m in SingleMoves(p, side, d))
                {
                    best = Math.Max(best, 1 + MaxDiceUse(Apply(p, side, m), side, Without(dice, d), memo));
                    if (best == dice.Length) break;
                }
                if (best == dice.Length) break;
            }
            memo[key] = best;
            return best;
        }

        /// <summary>Moves allowed now: each starts a play of as many dice as possible; with only one of
        /// two different dice playable, it must be the larger one.</summary>
        public static List<TavlaMove> LegalMoves(TavlaPosition p, int side, IList<int> diceIn)
        {
            var dice = diceIn.ToArray();
            var memo = new Dictionary<string, int>();
            int total = MaxDiceUse(p, side, dice, memo);
            var moves = new List<TavlaMove>();
            if (total == 0) return moves;
            foreach (var d in dice.Distinct())
                foreach (var m in SingleMoves(p, side, d))
                    if (1 + MaxDiceUse(Apply(p, side, m), side, Without(dice, d), memo) == total) moves.Add(m);
            if (total == 1 && dice.Length == 2 && dice[0] != dice[1])
            {
                int big = Math.Max(dice[0], dice[1]);
                if (moves.Any(m => m.die == big)) moves = moves.Where(m => m.die == big).ToList();
            }
            return moves;
        }
    }

    /// <summary>TTable.view JSON (TavlaView in packages/tavla/src/game.ts).</summary>
    public class TavlaView
    {
        public TavlaPosition pos = new TavlaPosition();
        public int turn, value, winner = -1;
        public string phase = "roll";
        public int[] dice = new int[0], rolled = new int[0];

        public static TavlaView Parse(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> d)) return null;
            var v = new TavlaView();
            v.pos.board = Ints(d, "board", 24);
            v.pos.bar = Ints(d, "bar", 2);
            v.pos.off = Ints(d, "off", 2);
            v.turn = d.TryGetValue("turn", out var t) && t is double td ? (int)td : 0;
            v.value = d.TryGetValue("value", out var va) && va is double vd ? (int)vd : 1;
            v.winner = d.TryGetValue("winner", out var w) && w is double wd ? (int)wd : -1;
            v.phase = d.TryGetValue("phase", out var ph) && ph is string ps ? ps : "roll";
            v.dice = Ints(d, "dice", 0);
            v.rolled = Ints(d, "rolled", 0);
            return v;
        }

        static int[] Ints(Dictionary<string, object> d, string k, int min)
        {
            var list = d.TryGetValue(k, out var o) && o is List<object> l ? l : new List<object>();
            var a = new int[Math.Max(min, list.Count)];
            for (int i = 0; i < list.Count; i++) a[i] = list[i] is double x ? (int)x : 0;
            return a;
        }
    }
}
