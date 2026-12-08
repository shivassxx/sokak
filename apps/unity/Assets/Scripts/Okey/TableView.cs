using System;
using System.Collections.Generic;
using Sokak.Net;

namespace Sokak.Okey
{
    /// <summary>Public table state (KTable.view JSON, see TableView in packages/shared/src/kahveProtocol.ts).</summary>
    public class TableView
    {
        public class Meld
        {
            public int id, owner;
            public string kind;
            public int[] tiles;
        }

        public int gosterge, deck, turn, dealer;
        public Face okey;
        public int[] handCounts = new int[4], penalties = new int[4], turnsDone = new int[4];
        public int[][] discards = { new int[0], new int[0], new int[0], new int[0] };
        public List<Meld> melds = new List<Meld>();
        public string[] opened = new string[4];
        public string phase = "draw";
        public bool takenFromLeft, partners;
        public bool[] stealUsed = new bool[4], shown = new bool[4];
        public string variant = "101";

        /// <summary>Normal okey (no melds on the table, finish from the hand).</summary>
        public bool Normal => variant == "okey";

        public int TopDiscard(int seat)
        {
            var p = discards[seat];
            return p.Length > 0 ? p[p.Length - 1] : -1;
        }

        public static TableView Parse(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> d)) return null;
            var v = new TableView
            {
                gosterge = Int(d, "gosterge"),
                deck = Int(d, "deck"),
                turn = Int(d, "turn"),
                dealer = Int(d, "dealer"),
                phase = d.TryGetValue("phase", out var ph) && ph is string s ? s : "draw",
                takenFromLeft = Bool(d, "takenFromLeft"),
                partners = Bool(d, "partners"),
                variant = d.TryGetValue("variant", out var va) && va is string vs ? vs : "101",
            };
            if (d.TryGetValue("okey", out var ok) && ok is Dictionary<string, object> od) v.okey = new Face(Int(od, "color"), Int(od, "num"));
            v.handCounts = Ints(d, "handCounts", 4);
            v.penalties = Ints(d, "penalties", 4);
            v.turnsDone = Ints(d, "turnsDone", 4);
            v.stealUsed = Bools(d, "stealUsed");
            v.shown = Bools(d, "shown");
            if (d.TryGetValue("discards", out var ds) && ds is List<object> dl)
                for (int i = 0; i < 4 && i < dl.Count; i++) v.discards[i] = ToInts(dl[i] as List<object>);
            if (d.TryGetValue("opened", out var op) && op is List<object> ol)
                for (int i = 0; i < 4 && i < ol.Count; i++) v.opened[i] = ol[i] as string;
            if (d.TryGetValue("melds", out var ms) && ms is List<object> ml)
                foreach (var o in ml)
                    if (o is Dictionary<string, object> md)
                        v.melds.Add(new Meld { id = Int(md, "id"), owner = Int(md, "owner"), kind = md.TryGetValue("kind", out var k) ? k as string : null, tiles = Ints(md, "tiles", 0) });
            return v;
        }

        static int Int(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var o) && o is double x ? (int)x : 0;
        static bool Bool(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var o) && o is bool b && b;

        static int[] ToInts(List<object> l)
        {
            if (l == null) return new int[0];
            var a = new int[l.Count];
            for (int i = 0; i < a.Length; i++) a[i] = l[i] is double x ? (int)x : -1;
            return a;
        }

        static int[] Ints(Dictionary<string, object> d, string k, int min)
        {
            var a = d.TryGetValue(k, out var o) ? ToInts(o as List<object>) : new int[0];
            if (a.Length < min) Array.Resize(ref a, min);
            return a;
        }

        static bool[] Bools(Dictionary<string, object> d, string k)
        {
            var a = new bool[4];
            if (d.TryGetValue(k, out var o) && o is List<object> l)
                for (int i = 0; i < 4 && i < l.Count; i++) a[i] = l[i] is bool b && b;
            return a;
        }
    }
}
