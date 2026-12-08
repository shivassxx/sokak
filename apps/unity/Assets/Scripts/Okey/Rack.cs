using System.Collections.Generic;
using System.Linq;

namespace Sokak.Okey
{
    /// <summary>The player's ıstaka: two rows of slots, −1 = empty. The order is the player's own;
    /// the server only knows the hand. Groups of neighbouring tiles are what "Aç" lays down.</summary>
    public class Rack
    {
        public const int RowLength = 15;
        public const int Size = RowLength * 2;
        public readonly int[] Slots = Enumerable.Repeat(-1, Size).ToArray();

        public IEnumerable<int> Tiles => Slots.Where(t => t >= 0);

        /// <summary>Match the server's hand: tiles that left are removed, new ones go after the last tile.</summary>
        public void Sync(IList<int> hand)
        {
            var set = new HashSet<int>(hand);
            for (int i = 0; i < Size; i++)
                if (Slots[i] >= 0 && !set.Contains(Slots[i])) Slots[i] = -1;
            var have = new HashSet<int>(Tiles);
            foreach (var t in hand)
            {
                if (have.Contains(t)) continue;
                int last = System.Array.FindLastIndex(Slots, s => s >= 0);
                int at = -1;
                for (int k = 1; k <= Size && at < 0; k++)
                {
                    int i = (last + k + Size) % Size;
                    if (Slots[i] < 0) at = i;
                }
                if (at < 0) return; // full (cannot happen with ≤ 22 tiles)
                Slots[at] = t;
                have.Add(t);
            }
        }

        public void Move(int from, int to)
        {
            if (from < 0 || to < 0 || from >= Size || to >= Size || from == to) return;
            (Slots[from], Slots[to]) = (Slots[to], Slots[from]);
        }

        public int IndexOf(int tile) => System.Array.IndexOf(Slots, tile);

        /// <summary>Runs of neighbouring tiles; a gap or the row break ends a group.</summary>
        public List<List<int>> Groups()
        {
            var outList = new List<List<int>>();
            List<int> cur = null;
            for (int i = 0; i < Size; i++)
            {
                if (i == RowLength) cur = null;
                if (Slots[i] < 0) { cur = null; continue; }
                if (cur == null) { cur = new List<int>(); outList.Add(cur); }
                cur.Add(Slots[i]);
            }
            return outList;
        }

        /// <summary>Put `groups` first (one gap after each, never across the row break), then `rest` together.</summary>
        public void Layout(List<List<int>> groups, IEnumerable<int> rest)
        {
            for (int i = 0; i < Size; i++) Slots[i] = -1;
            int cur = 0;
            foreach (var g in groups)
            {
                if (cur < RowLength && cur + g.Count > RowLength) cur = RowLength;
                if (cur + g.Count > Size) break;
                foreach (var t in g) Slots[cur++] = t;
                cur++;
            }
            var left = rest.Concat(groups.SelectMany(g => g)).Where(t => System.Array.IndexOf(Slots, t) < 0).ToList();
            foreach (var t in left)
            {
                while (cur < Size && Slots[cur] >= 0) cur++;
                if (cur >= Size) cur = System.Array.IndexOf(Slots, -1);
                if (cur < 0) return;
                Slots[cur] = t;
            }
        }

        /// <summary>"Seri diz": the best runs/sets first, the rest sorted by colour and number.</summary>
        public void ArrangeSeries(Face okey)
        {
            var hand = Tiles.ToList();
            var melds = OkeyRules.BestArrangement(hand, okey, 8000);
            var used = new HashSet<int>(melds.SelectMany(m => m));
            Layout(melds, Sorted(hand.Where(t => !used.Contains(t)), okey));
        }

        /// <summary>"Çift diz": pairs side by side, the rest after them.</summary>
        public void ArrangePairs(Face okey)
        {
            var hand = Tiles.ToList();
            var pairs = OkeyRules.BestPairs(hand, okey);
            var used = new HashSet<int>(pairs.SelectMany(m => m));
            Layout(pairs, Sorted(hand.Where(t => !used.Contains(t)), okey));
        }

        static IEnumerable<int> Sorted(IEnumerable<int> tiles, Face okey) =>
            tiles.OrderBy(t => { var f = OkeyRules.Play(t, okey); return f.HasValue ? f.Value.color * 20 + f.Value.num : 999; }).ThenBy(t => t);
    }
}
