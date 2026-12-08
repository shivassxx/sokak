using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace Sokak.Okey
{
    /// <summary>Turkish text for the spectator panel and the end-of-hand replay ("El sonu tekrarı").</summary>
    public static class OkeyText
    {
        public static string Tile(int id)
        {
            if (id < 0) return "-";
            if (OkeyRules.IsFake(id)) return "sahte okey";
            var f = OkeyRules.Raw(id);
            return OkeyRules.ColorNames[f.color] + " " + f.num;
        }

        static int I(object o) => Convert.ToInt32(o);
        static IList L(IDictionary<string, object> d, string k) => d.TryGetValue(k, out var o) && o is IList l ? l : Array.Empty<object>();

        /// <summary>One ReplayMove (packages/shared/src/kahveProtocol.ts) as a line.</summary>
        public static string Move(IDictionary<string, object> m, Func<int, string> name)
        {
            var who = name(I(m["s"]));
            var k = m["k"] as string;
            switch (k)
            {
                case "draw":
                    return m.TryGetValue("from", out var from) && (from as string) == "left" && m.TryGetValue("tile", out var t) && t != null
                        ? $"{who} soldan aldı: {Tile(I(t))}"
                        : $"{who} desteden çekti";
                case "discard":
                    return $"{who} attı: {Tile(I(m["tile"]))}" + (m.TryGetValue("islek", out var isl) && isl is bool b && b ? " (işlek!)" : "");
                case "open":
                    return (m["mode"] as string) == "pairs" ? $"{who} çiftle açtı" : $"{who} elini açtı ({I(m["points"])})";
                case "lay":
                    return $"{who} per indirdi: " + string.Join(", ", L(m, "tiles").Cast<object>().Select(x => Tile(I(x))));
                case "add":
                    return $"{who} işledi: {Tile(I(m["tile"]))}";
                case "swap":
                    return $"{who} perdeki okeyi aldı";
                case "show":
                    return $"{who} göstergeyi gösterdi";
                default:
                    return who + " " + k;
            }
        }

        /// <summary>HandReplayMsg → a few lines: who finished, the finisher's melds, the last moves.</summary>
        public static string Replay(IDictionary<string, object> msg, Func<int, string> name, int maxMoves = 8)
        {
            var lines = new List<string>();
            var hand = msg.TryGetValue("handNo", out var h) ? I(h) : 0;
            if (msg.TryGetValue("finisher", out var f) && f != null)
                lines.Add($"El {hand}: {name(I(f))} bitirdi" + (msg.TryGetValue("okeyFinish", out var ok) && ok is bool o && o ? ", okey atarak!" : "."));
            else lines.Add($"El {hand}: deste bitti, kimse bitiremedi.");
            foreach (var mo in L(msg, "melds"))
                if (mo is IDictionary<string, object> md)
                    lines.Add("  per: " + string.Join(", ", L(md, "tiles").Cast<object>().Select(x => Tile(I(x)))));
            var moves = L(msg, "moves").Cast<object>().OfType<IDictionary<string, object>>().ToList();
            if (moves.Count > 0) lines.Add("Son hamleler:");
            foreach (var m in moves.Skip(Math.Max(0, moves.Count - maxMoves))) lines.Add("  " + Move(m, name));
            return string.Join("\n", lines);
        }

        /// <summary>The public table as a spectator sees it.</summary>
        public static string Spectator(TableView v, Func<int, string> name, IList<int> totals, int handNo, int hands)
        {
            var lines = new List<string>
            {
                $"El {handNo}/{hands} · Deste {v.deck} · Gösterge {Tile(v.gosterge)}",
            };
            for (int s = 0; s < 4; s++)
            {
                var open = v.opened[s] == "pairs" ? " · çiftle açtı" : v.opened[s] != null ? " · açtı" : "";
                var tot = totals != null && s < totals.Count ? totals[s] : 0;
                lines.Add($"{(v.turn == s ? "▶ " : "   ")}{name(s)}: {v.handCounts[s]} taş{open} · attığı {Tile(v.TopDiscard(s))} · puan {tot}");
            }
            return string.Join("\n", lines);
        }
    }
}
