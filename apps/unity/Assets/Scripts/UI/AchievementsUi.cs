using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Colyseus;
using GameDevWare.Serialization;
using Sokak.Net;
using Sokak.World;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace Sokak.UI
{
    /// <summary>Başarımlar: the device's achievements (GET /api/achievements, keyed by the anonymous
    /// device token), one group per tab, and a toast when the server says one just unlocked ("ach").
    /// The server counts, unlocks and pays; this only shows it.</summary>
    public class AchievementsUi : MonoBehaviour
    {
        /// <summary>ACHIEVEMENTS in packages/shared/src/achievements.ts (a test keeps them in step).</summary>
        public static readonly (string id, string group, string title, string desc, string counter, int goal, int reward)[] All =
        {
            ("firstMatch", "okey", "İlk maç", "Bir 101 okey maçını sonuna kadar oyna.", "okeyPlayed", 1, 100),
            ("win10", "okey", "Masanın kurdu", "10 okey maçı kazan.", "okeyWon", 10, 300),
            ("win50", "okey", "Kıraathane efsanesi", "50 okey maçı kazan.", "okeyWon", 50, 1000),
            ("okeyFinish", "okey", "Okeyle bitir", "Son taş olarak okeyi atıp eli bitir.", "okeyFinish", 1, 200),
            ("cifte", "okey", "Çifte gidip bitir", "Çiftle açıp eli bitir.", "cifteFinish", 1, 200),
            ("elden", "okey", "Elden bitir", "Açtığın turda eli bitir.", "eldenFinish", 1, 250),
            ("caught", "okey", "Hile yakala", "Taş çalanı suçüstü yakala.", "caught", 1, 150),
            ("esli", "okey", "Eşli zafer", "Eşli 101 maçını ortağınla kazan.", "esliWon", 1, 200),
            ("longMatch", "okey", "Uzun soluklu", "En az 7 elli bir maçı bitir.", "longMatch", 1, 200),
            ("tourChamp", "okey", "Turnuva şampiyonu", "Bir okey turnuvasını kazan.", "tourWon", 1, 300),
            ("tavlaFirst", "tavla", "İlk tavla", "Bir tavla maçını bitir.", "tavlaPlayed", 1, 100),
            ("tavlaMars", "tavla", "Mars!", "Rakibini mars ederek bir oyun kazan.", "tavlaMars", 1, 200),
            ("tavlaWin10", "tavla", "Zar ustası", "10 tavla maçı kazan.", "tavlaWon", 10, 300),
            ("tea20", "kahve", "Çay tiryakisi", "20 çay iç.", "tea", 20, 100),
            ("gulls10", "kahve", "Martıların dostu", "Martılara 10 kez simit at.", "gulls", 10, 100),
            ("fish5", "kahve", "Sahil balıkçısı", "5 balık tut (ayakkabı sayılmaz).", "fish", 5, 150),
            ("vapur", "kahve", "Vapur sefası", "İskeleden vapura bin.", "vapur", 1, 50),
            ("ledge", "kahve", "Kız Kulesi manzarası", "Sahil duvarına oturup manzarayı izle.", "ledge", 1, 50),
            ("tvGoal", "kahve", "Gooool!", "Salondaki televizyonda bir derbi golü gör.", "tvGoal", 1, 50),
            ("market", "kahve", "Bakkal müşterisi", "Köşedeki marketten bir şey al.", "market", 1, 50),
            ("friend", "social", "Ahbap masası", "Davet linkiyle gelen bir arkadaşla aynı masada maç bitir.", "friend", 1, 150),
            ("chat50", "social", "Lafı gediğinde", "50 hazır mesaj gönder.", "chat", 50, 100),
        };

        /// <summary>ACH_GROUPS in packages/shared/src/achievements.ts.</summary>
        public static readonly (string id, string title)[] Groups =
        {
            ("okey", "Okey"), ("tavla", "Tavla"), ("kahve", "Kahvehane hayatı"), ("social", "Ahbaplık"),
        };

        /// <summary>A device's counters and unlocked ids (AchState).</summary>
        public class State
        {
            public readonly Dictionary<string, int> Counters = new Dictionary<string, int>();
            public readonly HashSet<string> Unlocked = new HashSet<string>();
            public int Count(string counter) => Counters.TryGetValue(counter, out var n) ? n : 0;
            public bool Got(string id) => Unlocked.Contains(id);
        }

        /// <summary>The lobby API sits on the game server's host: wss → https, ws → http.</summary>
        public static string ApiUrl(string serverUrl, string device)
        {
            var u = serverUrl.TrimEnd('/');
            if (u.StartsWith("wss://")) u = "https://" + u.Substring(6);
            else if (u.StartsWith("ws://")) u = "http://" + u.Substring(5);
            return u + "/api/achievements?device=" + Uri.EscapeDataString(device ?? "");
        }

        public static State ParseState(string json)
        {
            var s = new State();
            object root;
            try { root = MiniJson.Parse(json ?? ""); } catch (Exception) { return s; }
            if (!(root is Dictionary<string, object> d)) return s;
            if (d.TryGetValue("c", out var c) && c is Dictionary<string, object> cd)
                foreach (var kv in cd) if (kv.Value is double x) s.Counters[kv.Key] = (int)x;
            if (d.TryGetValue("got", out var g) && g is List<object> gl)
                foreach (var id in gl) if (id is string sid) s.Unlocked.Add(sid);
            return s;
        }

        public static int DoneCount(State s) => All.Count(a => s.Got(a.id));

        /// <summary>One group as lines: [x] title (n/goal) +reward ₺, then what to do.</summary>
        public static string Describe(State s, string group)
        {
            var sb = new StringBuilder();
            foreach (var a in All)
            {
                if (a.group != group) continue;
                var done = s.Got(a.id);
                var n = done ? a.goal : Math.Min(a.goal, Math.Max(0, s.Count(a.counter)));
                sb.AppendLine($"{(done ? "[x]" : "[ ]")} {a.title} ({n}/{a.goal}) +{a.reward} ₺");
                sb.AppendLine($"      {a.desc}");
            }
            return sb.ToString().TrimEnd();
        }

        public KahveSession Session;
        State state = new State();
        string group = "okey";
        Button openBtn;
        RectTransform panel;
        Text header, body;
        readonly List<(string id, Button b)> tabs = new List<(string, Button)>();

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
            Session.Room.OnMessage<IndexedDictionary<string, object>>("ach", OnUnlock);
        }

        void OnUnlock(IndexedDictionary<string, object> m)
        {
            if (this == null) return;
            var id = m.TryGetValue("id", out var v) ? v as string : null;
            var reward = m.TryGetValue("reward", out var r) ? Convert.ToInt32(r) : 0;
            var a = All.FirstOrDefault(x => x.id == id);
            if (a.id == null) return;
            state.Unlocked.Add(a.id);
            FindFirstObjectByType<ActivityUi>()?.Toast($"Başarım açıldı: {a.title}! +{reward} ₺");
            Refresh();
        }

        public void Toggle()
        {
            var on = !panel.gameObject.activeSelf;
            panel.gameObject.SetActive(on);
            if (on) { Refresh(); StartCoroutine(Fetch()); }
        }

        IEnumerator Fetch()
        {
            using var req = UnityWebRequest.Get(ApiUrl(ServerConfig.Url, DeviceToken.Get()));
            req.timeout = 8;
            yield return req.SendWebRequest();
            if (this == null || req.result != UnityWebRequest.Result.Success) yield break;
            var s = ParseState(req.downloadHandler.text);
            foreach (var id in state.Unlocked) s.Unlocked.Add(id); // an unlock may beat the request
            state = s;
            Refresh();
        }

        void Show(string g) { group = g; Refresh(); }

        void Refresh()
        {
            if (panel == null) return;
            header.text = $"Başarımlar  {DoneCount(state)}/{All.Length}";
            body.text = Describe(state, group);
            foreach (var (id, b) in tabs) b.GetComponent<Image>().color = id == group ? UiKit.Brass : UiKit.Wood;
        }

        void Update()
        {
            if (openBtn == null) return;
            var on = Session?.Room != null;
            openBtn.gameObject.SetActive(on);
            if (!on) panel.gameObject.SetActive(false);
        }

        void BuildUi()
        {
            var canvas = UiKit.Canvas("AchievementsCanvas", transform, 12).transform;
            openBtn = UiKit.Button("Achievements", canvas, new Vector2(0, 1), new Vector2(240, 90), new Vector2(560, -120), "Başarımlar", Toggle, UiKit.Brass, 30);
            panel = UiKit.Box("AchievementsPanel", canvas, new Vector2(0.5f, 0.5f), new Vector2(1400, 900), Vector2.zero, new Color(0.12f, 0.07f, 0.03f, 0.96f));
            header = UiKit.Text(UiKit.Box("Header", panel, new Vector2(0.5f, 1), new Vector2(1300, 70), new Vector2(0, -15)), "", 40, TextAnchor.MiddleLeft, UiKit.Brass);
            for (int i = 0; i < Groups.Length; i++)
            {
                var g = Groups[i].id;
                tabs.Add((g, UiKit.Button("Tab" + g, panel, new Vector2(0, 1), new Vector2(310, 70), new Vector2(50 + i * 325, -100), Groups[i].title, () => Show(g), UiKit.Wood, 28)));
            }
            body = UiKit.Text(UiKit.Box("Body", panel, new Vector2(0.5f, 1), new Vector2(1300, 600), new Vector2(0, -190)), "", 26, TextAnchor.UpperLeft, UiKit.Cream);
            UiKit.Button("Close", panel, new Vector2(1, 0), new Vector2(220, 80), new Vector2(-30, 25), "Kapat", Toggle, null, 30);
            panel.gameObject.SetActive(false);
        }
    }
}
