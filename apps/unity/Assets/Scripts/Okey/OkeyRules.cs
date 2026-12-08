using System;
using System.Collections.Generic;
using System.Linq;

namespace Sokak.Okey
{
    /// <summary>Printed (or played) face of a tile: colour 0 red, 1 yellow, 2 blue, 3 black; 1..13.</summary>
    public readonly struct Face : IEquatable<Face>
    {
        public readonly int color, num;
        public Face(int color, int num) { this.color = color; this.num = num; }
        public bool Equals(Face o) => o.color == color && o.num == num;
        public override bool Equals(object o) => o is Face f && Equals(f);
        public override int GetHashCode() => color * 16 + num;
        public override string ToString() => $"{color}/{num}";
    }

    /// <summary>Client copy of packages/okey/src/tiles.ts + the arrangement helpers of ai.ts
    /// (for the rack and the "Aç" button; the server checks every move again).</summary>
    public static class OkeyRules
    {
        public static readonly string[] ColorNames = { "kırmızı", "sarı", "mavi", "siyah" };

        public static bool IsFake(int id) => id >= 104;
        public static Face Raw(int id) => new Face(id / 26, id % 13 + 1);

        public static Face OkeyFace(int gosterge)
        {
            var g = Raw(gosterge);
            return new Face(g.color, g.num % 13 + 1);
        }

        public static bool IsJoker(int id, Face okey) => !IsFake(id) && Raw(id).Equals(okey);

        /// <summary>Face the tile plays as; null = okey (wild).</summary>
        public static Face? Play(int id, Face okey) => IsFake(id) ? okey : IsJoker(id, okey) ? (Face?)null : Raw(id);

        /// <summary>Points of a run or set, −1 if the tiles are neither.</summary>
        public static int SeriesValue(IList<int> tiles, Face okey)
        {
            var r = RunValue(tiles, okey);
            return r >= 0 ? r : SetValue(tiles, okey);
        }

        public static int SetValue(IList<int> tiles, Face okey)
        {
            if (tiles.Count < 3 || tiles.Count > 4) return -1;
            var real = tiles.Select(t => Play(t, okey)).Where(f => f.HasValue).Select(f => f.Value).ToList();
            if (real.Count == 0) return -1;
            int num = real[0].num;
            var colors = new HashSet<int>();
            foreach (var f in real)
                if (f.num != num || !colors.Add(f.color)) return -1;
            return num * tiles.Count;
        }

        public static int RunValue(IList<int> tiles, Face okey)
        {
            if (tiles.Count < 3 || tiles.Count > 13) return -1;
            var real = tiles.Select(t => Play(t, okey)).Where(f => f.HasValue).Select(f => f.Value).ToList();
            int jokers = tiles.Count - real.Count;
            if (real.Count == 0) return -1;
            int color = real[0].color;
            if (real.Any(f => f.color != color)) return -1;
            foreach (var aceHigh in new[] { false, true })
            {
                var vals = real.Select(f => aceHigh && f.num == 1 ? 14 : f.num).ToList();
                if (vals.Distinct().Count() != vals.Count) continue;
                int lo = vals.Min(), hi = vals.Max();
                int gaps = hi - lo + 1 - real.Count;
                if (gaps > jokers) continue;
                int extra = jokers - gaps, top = hi, bottom = lo, maxTop = aceHigh ? 14 : 13;
                while (extra > 0 && top < maxTop) { top++; extra--; }
                while (extra > 0 && bottom > 1) { bottom--; extra--; }
                if (extra > 0) continue;
                if (aceHigh && bottom <= 1) continue;
                int value = 0;
                for (int v = bottom; v <= top; v++) value += v == 14 ? 1 : v;
                return value;
            }
            return -1;
        }

        public static bool IsPair(IList<int> tiles, Face okey)
        {
            if (tiles.Count != 2) return false;
            var a = Play(tiles[0], okey);
            var b = Play(tiles[1], okey);
            return !(a.HasValue && b.HasValue && !a.Value.Equals(b.Value));
        }

        /// <summary>All runs/sets buildable from the tiles (as ai.ts candidateMelds).</summary>
        public static List<List<int>> CandidateMelds(IList<int> tiles, Face okey)
        {
            var jokers = tiles.Where(t => !Play(t, okey).HasValue).ToList();
            var real = tiles.Where(t => Play(t, okey).HasValue).ToList();
            var outList = new List<List<int>>();
            var seen = new HashSet<string>();
            void Push(List<int> m)
            {
                var k = string.Join(",", m.OrderBy(x => x));
                if (!seen.Add(k)) return;
                if (SeriesValue(m, okey) >= 0) outList.Add(m);
            }
            foreach (var group in real.GroupBy(t => Play(t, okey).Value.num))
            {
                var uniq = group.GroupBy(t => Play(t, okey).Value.color).Select(g => g.First()).ToList();
                for (int mask = 1; mask < (1 << uniq.Count); mask++)
                {
                    var sub = uniq.Where((_, i) => (mask & (1 << i)) != 0).ToList();
                    for (int j = 0; j <= jokers.Count && sub.Count + j <= 4; j++)
                        if (sub.Count + j >= 3) Push(sub.Concat(jokers.Take(j)).ToList());
                }
            }
            for (int c = 0; c < 4; c++)
            {
                var byVal = new Dictionary<int, int>();
                foreach (var t in real)
                {
                    var f = Play(t, okey).Value;
                    if (f.color != c) continue;
                    if (!byVal.ContainsKey(f.num)) byVal[f.num] = t;
                    if (f.num == 1 && !byVal.ContainsKey(14)) byVal[14] = t;
                }
                for (int lo = 1; lo <= 12; lo++)
                {
                    for (int hi = lo + 2; hi <= 14; hi++)
                    {
                        if (lo == 1 && hi == 14) continue;
                        var run = new List<int>();
                        int need = 0;
                        bool ok = true;
                        for (int v = lo; v <= hi; v++)
                        {
                            if (byVal.TryGetValue(v, out var t) && !run.Contains(t)) run.Add(t);
                            else need++;
                            if (need > jokers.Count) { ok = false; break; }
                        }
                        if (!ok) break;
                        if (run.Count == 0) continue;
                        Push(run.Concat(jokers.Take(need)).ToList());
                    }
                }
            }
            return outList;
        }

        /// <summary>Disjoint melds with the most points (depth-first, bounded).</summary>
        public static List<List<int>> BestArrangement(IList<int> tiles, Face okey, int budget = 20000)
        {
            var cands = CandidateMelds(tiles, okey).Select(m => (m, v: SeriesValue(m, okey))).OrderByDescending(x => x.v).ToList();
            var best = new List<List<int>>();
            int bestPts = 0, nodes = 0;
            var used = new HashSet<int>();
            var chosen = new List<List<int>>();
            void Dfs(int start, int pts)
            {
                if (++nodes > budget) return;
                if (pts > bestPts) { bestPts = pts; best = chosen.Select(m => m.ToList()).ToList(); }
                for (int i = start; i < cands.Count; i++)
                {
                    var c = cands[i];
                    if (c.m.Any(used.Contains)) continue;
                    foreach (var t in c.m) used.Add(t);
                    chosen.Add(c.m);
                    Dfs(i + 1, pts + c.v);
                    chosen.RemoveAt(chosen.Count - 1);
                    foreach (var t in c.m) used.Remove(t);
                }
            }
            Dfs(0, 0);
            return best;
        }

        /// <summary>Identical pairs; okeys complete the highest singles.</summary>
        public static List<List<int>> BestPairs(IList<int> tiles, Face okey)
        {
            var jokers = tiles.Where(t => !Play(t, okey).HasValue).ToList();
            var real = tiles.Where(t => Play(t, okey).HasValue).ToList();
            var pairs = new List<List<int>>();
            var used = new HashSet<int>();
            foreach (var a in real)
            {
                if (used.Contains(a)) continue;
                var fa = Play(a, okey).Value;
                int bi = real.FindIndex(x => x != a && !used.Contains(x) && Play(x, okey).Value.Equals(fa));
                if (bi < 0) continue;
                int b = real[bi];
                used.Add(a);
                used.Add(b);
                pairs.Add(new List<int> { a, b });
            }
            var singles = real.Where(t => !used.Contains(t)).OrderByDescending(t => Play(t, okey).Value.num).ToList();
            foreach (var j in jokers)
            {
                if (singles.Count == 0) break;
                pairs.Add(new List<int> { singles[0], j });
                singles.RemoveAt(0);
            }
            return pairs;
        }
    }

    /// <summary>What "Aç" would send for the rack's groups: all valid series (101 points) or all pairs.</summary>
    public class OpenPlan
    {
        public string mode; // "series" | "pairs" | null
        public int points, pairs;
        public List<List<int>> groups = new List<List<int>>();

        public static OpenPlan From(List<List<int>> rackGroups, Face okey)
        {
            var series = rackGroups.Where(g => g.Count >= 3 && OkeyRules.SeriesValue(g, okey) >= 0).ToList();
            var pairList = rackGroups.Where(g => g.Count == 2 && OkeyRules.IsPair(g, okey)).ToList();
            var p = new OpenPlan();
            if (series.Count > 0 && series.Count >= pairList.Count)
            {
                p.mode = "series";
                p.groups = series;
                p.points = series.Sum(g => OkeyRules.SeriesValue(g, okey));
            }
            else if (pairList.Count > 0)
            {
                p.mode = "pairs";
                p.groups = pairList;
                p.pairs = pairList.Count;
            }
            return p;
        }
    }
}
