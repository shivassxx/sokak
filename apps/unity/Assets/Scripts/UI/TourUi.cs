using System;
using System.Collections.Generic;
using System.Text;
using Sokak.Net;
using Sokak.World;
using UnityEngine;
using UnityEngine.UI;

namespace Sokak.UI
{
    /// <summary>Okey turnuvası (one per salon, packages/shared/src/tournament.ts): open one with an entry fee,
    /// join or leave while it is open, the host starts it; the server seats everyone (bots fill up), plays
    /// the semis and the final and pays the podium from the humans' fees. Also shows the server's notices.</summary>
    public class TourUi : MonoBehaviour
    {
        /// <summary>TOUR_FEES and TOUR_SIZE in packages/shared/src/tournament.ts.</summary>
        public static readonly int[] Fees = { 0, 100, 250, 500 };
        public const int Size = 8;

        public class Entrant { public string id, name; public bool bot; }
        public class Table { public int table; public List<Entrant> players = new List<Entrant>(); public List<int> totals; }
        public class Place { public string name; public bool bot; public int prize; }

        /// <summary>TourView: the salon's turnuva as the server publishes it (KahveState.tour).</summary>
        public class View
        {
            public string phase = "idle", host = "";
            public int fee, pool;
            public List<Entrant> entrants = new List<Entrant>();
            public List<Table> semis = new List<Table>();
            public Table final;
            public List<Place> podium = new List<Place>();
        }

        [Flags]
        public enum Act { None = 0, Open = 1, Join = 2, Leave = 4, Start = 8 }

        static string Str(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && v is string s ? s : "";
        static int Num(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && v is double x ? (int)x : 0;
        static bool Flag(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && v is bool b && b;
        static IEnumerable<Dictionary<string, object>> Rows(Dictionary<string, object> d, string k)
        {
            if (d.TryGetValue(k, out var v) && v is List<object> l)
                foreach (var o in l) if (o is Dictionary<string, object> r) yield return r;
        }

        static Entrant EntrantOf(Dictionary<string, object> r) => new Entrant { id = Str(r, "id"), name = Str(r, "name"), bot = Flag(r, "bot") };

        static Table TableOf(Dictionary<string, object> r)
        {
            var t = new Table { table = Num(r, "table") };
            foreach (var p in Rows(r, "players")) t.players.Add(EntrantOf(p));
            if (r.TryGetValue("totals", out var tv) && tv is List<object> tl)
            {
                t.totals = new List<int>();
                foreach (var x in tl) t.totals.Add(x is double n ? (int)n : 0);
            }
            return t;
        }

        public static View Parse(string json)
        {
            var v = new View();
            object root;
            try { root = string.IsNullOrEmpty(json) ? null : MiniJson.Parse(json); } catch (Exception) { return v; }
            if (!(root is Dictionary<string, object> d)) return v;
            v.phase = Str(d, "phase") is var ph && ph != "" ? ph : "idle";
            v.host = Str(d, "host");
            v.fee = Num(d, "fee");
            v.pool = Num(d, "pool");
            foreach (var r in Rows(d, "entrants")) v.entrants.Add(EntrantOf(r));
            foreach (var r in Rows(d, "semis")) v.semis.Add(TableOf(r));
            if (d.TryGetValue("final", out var f) && f is Dictionary<string, object> fd) v.final = TableOf(fd);
            foreach (var r in Rows(d, "podium")) v.podium.Add(new Place { name = Str(r, "name"), bot = Flag(r, "bot"), prize = Num(r, "prize") });
            return v;
        }

        static bool In(View v, string me) => v.entrants.Exists(e => e.id == me);

        /// <summary>What the player may do now (the server checks money and seats again).</summary>
        public static Act Actions(View v, string me)
        {
            if (v.phase == "idle" || v.phase == "done") return Act.Open;
            if (v.phase != "open") return Act.None;
            if (!In(v, me)) return v.entrants.Count < Size ? Act.Join : Act.None;
            return v.host == me ? Act.Leave | Act.Start : Act.Leave;
        }

        static string Who(Entrant e, View v, string me) =>
            e.name + (e.bot ? " (bot)" : "") + (e.id == me ? " (sen)" : e.id == v.host ? " (kurucu)" : "");

        static void TableLines(StringBuilder sb, string title, Table t, View v, string me)
        {
            sb.AppendLine($"{title} (masa {t.table + 1})");
            for (int i = 0; i < t.players.Count; i++)
            {
                var score = t.totals != null && i < t.totals.Count ? $"  {t.totals[i]} puan" : "";
                sb.AppendLine($"   {Who(t.players[i], v, me)}{score}");
            }
        }

        public static string Describe(View v, string me)
        {
            var sb = new StringBuilder();
            string fee = v.fee == 0 ? "Giriş ücretsiz" : $"Giriş {v.fee} ₺";
            switch (v.phase)
            {
                case "open":
                    sb.AppendLine($"Turnuva kayıtları açık · {fee} · Ödül havuzu {v.pool} ₺");
                    sb.AppendLine($"Katılanlar {v.entrants.Count}/{Size} (boş yerlere bot oturur):");
                    foreach (var e in v.entrants) sb.AppendLine("   " + Who(e, v, me));
                    sb.AppendLine("Kurucu başlatınca iki yarı final masası kurulur; her masadan en iyi iki kişi finale kalır.");
                    break;
                case "semis":
                case "final":
                    sb.AppendLine(v.phase == "semis" ? $"Yarı finaller oynanıyor · Ödül havuzu {v.pool} ₺" : $"Final oynanıyor · Ödül havuzu {v.pool} ₺");
                    for (int i = 0; i < v.semis.Count; i++) TableLines(sb, $"Yarı final {i + 1}", v.semis[i], v, me);
                    if (v.final != null) TableLines(sb, "Final", v.final, v, me);
                    break;
                case "done":
                    sb.AppendLine("Son turnuva bitti. Kürsü:");
                    for (int i = 0; i < v.podium.Count; i++)
                    {
                        var p = v.podium[i];
                        sb.AppendLine($"   {i + 1}. {p.name}{(p.bot ? " (bot)" : "")}{(p.prize > 0 ? $"  +{p.prize} ₺" : "")}");
                    }
                    sb.AppendLine();
                    sb.AppendLine("Yeni bir turnuva açmak için giriş ücretini seç. Ödülleri yalnız insanların ücretleri öder (oyun parası).");
                    break;
                default:
                    sb.AppendLine("Salonda turnuva yok. Giriş ücretini seçip bir okey turnuvası aç:");
                    sb.AppendLine("8 kişi, iki yarı final, bir final. Ödüller: 1. %50 · 2. %30 · 3. %20 (oyun parası).");
                    break;
            }
            return sb.ToString().TrimEnd();
        }

        public KahveSession Session;
        Button openBtn, joinBtn, leaveBtn, startBtn;
        readonly List<Button> feeBtns = new List<Button>();
        RectTransform panel;
        Text body;
        string lastJson;
        View view = new View();

        void Start()
        {
            if (Session == null) Session = FindFirstObjectByType<KahveSession>();
            BuildUi();
            Hook();
        }

        async void Hook()
        {
            while (this != null && Session?.Room == null) await System.Threading.Tasks.Task.Yield();
            if (this == null) return;
            // turnuva calls, gifts and refunds come as plain notices (KMSG.notice)
            Session.Room.OnMessage<string>("notice", n => { if (this != null) FindFirstObjectByType<ActivityUi>()?.Toast(n); });
        }

        void Send(string type, object msg = null)
        {
            if (Session?.Room == null) return;
            _ = msg == null ? Session.Room.Send(type) : Session.Room.Send(type, msg);
        }

        public void OpenTour(int fee) => Send("tourOpen", new Dictionary<string, object> { ["fee"] = fee });
        public void Join() => Send("tourJoin");
        public void Leave() => Send("tourLeave");
        public void StartTour() => Send("tourStart");
        /// <summary>The turnuva as last drawn.</summary>
        public View Current => view;

        public void Toggle() => panel.gameObject.SetActive(!panel.gameObject.activeSelf);

        void Update()
        {
            if (openBtn == null) return;
            var state = Session?.Room?.State;
            openBtn.gameObject.SetActive(state != null);
            if (state == null) { panel.gameObject.SetActive(false); return; }
            if (state.tour != lastJson) { lastJson = state.tour; view = Parse(lastJson); }
            UiKit.SetLabel(openBtn, view.phase == "open" ? $"Turnuva {view.entrants.Count}/{Size}" : view.phase == "semis" || view.phase == "final" ? "Turnuva (canlı)" : "Turnuva");
            if (!panel.gameObject.activeSelf) return;
            var me = Session.Room.SessionId;
            body.text = Describe(view, me);
            var acts = Actions(view, me);
            foreach (var b in feeBtns) b.gameObject.SetActive((acts & Act.Open) != 0);
            joinBtn.gameObject.SetActive((acts & Act.Join) != 0);
            UiKit.SetLabel(joinBtn, view.fee == 0 ? "Katıl" : $"Katıl ({view.fee} ₺)");
            leaveBtn.gameObject.SetActive((acts & Act.Leave) != 0);
            startBtn.gameObject.SetActive((acts & Act.Start) != 0);
        }

        void BuildUi()
        {
            var canvas = UiKit.Canvas("TourCanvas", transform, 12).transform;
            openBtn = UiKit.Button("Tour", canvas, new Vector2(0, 1), new Vector2(240, 90), new Vector2(820, -120), "Turnuva", Toggle, UiKit.Brass, 30);
            panel = UiKit.Box("TourPanel", canvas, new Vector2(0.5f, 0.5f), new Vector2(1300, 860), Vector2.zero, new Color(0.12f, 0.07f, 0.03f, 0.96f));
            body = UiKit.Text(UiKit.Box("Body", panel, new Vector2(0.5f, 1), new Vector2(1200, 600), new Vector2(0, -25)), "", 30, TextAnchor.UpperLeft, UiKit.Cream);
            for (int i = 0; i < Fees.Length; i++)
            {
                var fee = Fees[i];
                feeBtns.Add(UiKit.Button("Fee" + fee, panel, new Vector2(0, 0), new Vector2(230, 80), new Vector2(30 + i * 245, 125), fee == 0 ? "Ücretsiz" : fee + " ₺",
                    () => OpenTour(fee), UiKit.Wood, 30));
            }
            joinBtn = UiKit.Button("Join", panel, new Vector2(0, 0), new Vector2(320, 80), new Vector2(30, 25), "Katıl", Join, new Color(0.15f, 0.5f, 0.2f, 1), 30);
            leaveBtn = UiKit.Button("Leave", panel, new Vector2(0, 0), new Vector2(260, 80), new Vector2(30, 25), "Ayrıl", Leave, UiKit.Wood, 30);
            startBtn = UiKit.Button("Start", panel, new Vector2(0, 0), new Vector2(320, 80), new Vector2(310, 25), "Başlat", StartTour, new Color(0.15f, 0.5f, 0.2f, 1), 30);
            UiKit.Button("Close", panel, new Vector2(1, 0), new Vector2(220, 80), new Vector2(-30, 25), "Kapat", Toggle, null, 30);
            panel.gameObject.SetActive(false);
        }
    }
}
