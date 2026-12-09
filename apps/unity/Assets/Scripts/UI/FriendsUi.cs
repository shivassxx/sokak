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
    /// <summary>
    /// Ahbaplar: mutual friends without accounts, as the web's Friends panel. You ask someone in the
    /// salon (friendAdd); when they ask back you are friends and see each other's salon, and can go
    /// there. The list comes from GET /api/friends; a friendship ends (or a request is turned down)
    /// with POST /api/friends/remove.
    /// </summary>
    public class FriendsUi : MonoBehaviour
    {
        public class Friend { public string code, name, roomId, salon; }
        public class Request { public string code, name; }
        public class View
        {
            public string code;
            public List<Friend> friends = new List<Friend>();
            public List<Request> incoming = new List<Request>();
        }

        public enum Kind { Incoming, Friend, Here }

        public struct Row
        {
            public Kind kind;
            public string name, code, status;
            /// <summary>a player in this salon to ask or accept (friendAdd { id })</summary>
            public string sessionId;
            /// <summary>a friend's salon to go to</summary>
            public string goRoom;
        }

        static string Str(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v as string : null;

        /// <summary>The /api/friends answer; null when there is none (no wallet yet, bad answer).</summary>
        public static View Parse(string json)
        {
            object root;
            try { root = MiniJson.Parse(json ?? ""); } catch (Exception) { return null; }
            if (!(root is Dictionary<string, object> d)) return null;
            var v = new View { code = Str(d, "code") };
            if (d.TryGetValue("friends", out var f) && f is List<object> fl)
                foreach (var o in fl.OfType<Dictionary<string, object>>())
                {
                    var fr = new Friend { code = Str(o, "code"), name = Str(o, "name") };
                    if (o.TryGetValue("online", out var on) && on is Dictionary<string, object> od)
                    {
                        fr.roomId = Str(od, "roomId");
                        fr.salon = Str(od, "salon");
                    }
                    v.friends.Add(fr);
                }
            if (d.TryGetValue("incoming", out var i) && i is List<object> il)
                foreach (var o in il.OfType<Dictionary<string, object>>())
                    v.incoming.Add(new Request { code = Str(o, "code"), name = Str(o, "name") });
            return v;
        }

        /// <summary>What the panel lists: requests, friends (online first), then the people here.</summary>
        public static List<Row> Rows(View v, IEnumerable<(string id, string name)> here, string currentRoom)
        {
            var rows = new List<Row>();
            var people = here.ToList();
            foreach (var r in v.incoming)
            {
                var p = people.FirstOrDefault(x => x.name == r.name);
                rows.Add(new Row
                {
                    kind = Kind.Incoming, name = r.name, code = r.code, sessionId = p.id,
                    status = p.id != null ? "" : "Aynı salona gelince kabul edebilirsin",
                });
            }
            foreach (var f in v.friends.Where(x => x.roomId != null).Concat(v.friends.Where(x => x.roomId == null)))
            {
                var here_ = f.roomId != null && f.roomId == currentRoom;
                rows.Add(new Row
                {
                    kind = Kind.Friend, name = f.name, code = f.code,
                    status = f.roomId == null ? "Çevrimdışı" : here_ ? "Burada" : string.IsNullOrEmpty(f.salon) ? "Bir salonda" : f.salon,
                    goRoom = f.roomId != null && !here_ ? f.roomId : null,
                });
            }
            var names = new HashSet<string>(v.friends.Select(f => f.name));
            foreach (var (id, name) in people)
            {
                var friend = names.Contains(name);
                rows.Add(new Row { kind = Kind.Here, name = name, sessionId = friend ? null : id, status = friend ? "Arkadaşın" : "" });
            }
            return rows;
        }

        public static string ListUrl(string server, string device) =>
            ServerConfig.HttpBase(server) + "/api/friends?device=" + Uri.EscapeDataString(device ?? "");

        public KahveSession Session;
        public View Current { get; private set; }
        /// <summary>friend requests from people here since the last friendUpdate</summary>
        public int Asks { get; private set; }
        Button openBtn;
        RectTransform panel;
        Text header, info;
        readonly List<(Text label, Button a, Button b)> lines = new List<(Text, Button, Button)>();
        float nextFetch;
        bool dirty = true;
        bool going;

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
            Session.Room.OnMessage<IndexedDictionary<string, object>>("friendReq", m =>
            {
                if (this == null) return;
                var name = m.TryGetValue("name", out var n) ? n as string : "Biri";
                Asks++;
                FindFirstObjectByType<ActivityUi>()?.Toast($"{name} seninle ahbap olmak istiyor. Ahbaplar'dan kabul edebilirsin.");
                Fetch();
            });
            Session.Room.OnMessage<IndexedDictionary<string, object>>("friendUpdate", _ =>
            {
                if (this == null) return;
                Asks = 0;
                Fetch();
            });
        }

        // ---------------------------------------------------------------- intents (buttons + tests)
        public void Ask(string sessionId) => _ = Session?.Room?.Send("friendAdd", new Dictionary<string, object> { ["id"] = sessionId });

        public void Fetch() => StartCoroutine(FetchNow());

        public IEnumerator FetchNow()
        {
            using var req = UnityWebRequest.Get(ListUrl(ServerConfig.Url, DeviceToken.Get()));
            req.timeout = 8;
            yield return req.SendWebRequest();
            if (this == null) yield break;
            if (req.result == UnityWebRequest.Result.Success) Current = Parse(req.downloadHandler.text) ?? Current;
            dirty = true;
        }

        public void Remove(string code) => StartCoroutine(RemoveNow(code));

        IEnumerator RemoveNow(string code)
        {
            var body = "{\"device\":\"" + DeviceToken.Get() + "\",\"code\":\"" + (code ?? "").Replace("\"", "") + "\"}";
            using var req = new UnityWebRequest(ServerConfig.HttpBase(ServerConfig.Url) + "/api/friends/remove", "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("content-type", "application/json");
            req.timeout = 8;
            yield return req.SendWebRequest();
            if (this != null) yield return FetchNow();
        }

        /// <summary>Over to a friend's salon: join it first, then hand it to a fresh world (the old
        /// salon is left when this one is torn down).</summary>
        public async void GoTo(string roomId)
        {
            if (going) return;
            going = true;
            try
            {
                var room = await KahveConnection.JoinByIdAsync(roomId, BootScreen.PlayerName());
                if (this == null) { _ = room.Leave(); return; }
                KahveSession.PendingRoom = room;
                UnityEngine.SceneManagement.SceneManager.LoadScene(BootScreen.WorldScene);
            }
            catch (Exception e)
            {
                Debug.LogWarning("join friend failed: " + e.Message);
                if (this != null) FindFirstObjectByType<ActivityUi>()?.Toast("O salona girilemedi (dolu ya da kapanmış olabilir).");
            }
            finally { going = false; }
        }

        public void Toggle()
        {
            var on = !panel.gameObject.activeSelf;
            panel.gameObject.SetActive(on);
            if (on) { dirty = true; Fetch(); nextFetch = Time.unscaledTime + 15; }
        }

        IEnumerable<(string, string)> Here()
        {
            var room = Session?.Room;
            if (room?.State?.players == null) yield break;
            foreach (System.Collections.DictionaryEntry kv in room.State.players.items)
            {
                var p = kv.Value as Net.State.KPlayer;
                if (p == null || p.isBot || (string)kv.Key == room.SessionId) continue;
                yield return ((string)kv.Key, p.name);
            }
        }

        void Update()
        {
            if (openBtn == null) return;
            var on = Session?.Room != null;
            openBtn.gameObject.SetActive(on);
            UiKit.SetLabel(openBtn, Asks > 0 ? $"Ahbaplar ({Asks})" : "Ahbaplar");
            if (!on) { panel.gameObject.SetActive(false); return; }
            if (!panel.gameObject.activeSelf) return;
            if (Time.unscaledTime > nextFetch) { nextFetch = Time.unscaledTime + 15; Fetch(); }
            if (!dirty && Time.frameCount % 30 != 0) return; // the people here change without a fetch
            dirty = false;
            Draw();
        }

        void Draw()
        {
            header.text = "Ahbaplar" + (Current?.code != null ? "      Ahbap kodun: " + Current.code : "");
            var shown = new List<(string text, string a, Action aDo, string b, Action bDo)>();
            if (Current == null) info.text = "Yükleniyor… (liste alınamazsa birazdan yeniden denenir)";
            else
            {
                info.text = "Ahbaplık karşılıklıdır: sen eklersin, o da seni eklerse ahbap olursunuz ve birbirinizin salonunu görürsünüz.";
                var rows = Rows(Current, Here(), Session.Room.RoomId);
                var lastKind = (Kind)(-1);
                foreach (var r in rows)
                {
                    if (r.kind != lastKind)
                    {
                        lastKind = r.kind;
                        var n = rows.Count(x => x.kind == r.kind);
                        shown.Add((r.kind == Kind.Incoming ? "— Seni eklemek isteyenler —" : r.kind == Kind.Friend ? $"— Ahbapların ({n}) —" : "— Bu salondakiler —", null, null, null, null));
                    }
                    var row = r;
                    var text = string.IsNullOrEmpty(r.status) ? r.name : $"{r.name}   ·   {r.status}";
                    switch (r.kind)
                    {
                        case Kind.Incoming:
                            shown.Add((text, row.sessionId != null ? "Kabul et" : null, () => Ask(row.sessionId), "Reddet", () => Remove(row.code)));
                            break;
                        case Kind.Friend:
                            shown.Add((text, row.goRoom != null ? "Yanına git" : null, () => GoTo(row.goRoom), "Çıkar", () => Remove(row.code)));
                            break;
                        default:
                            shown.Add((text, row.sessionId != null ? "Ekle" : null, () => Ask(row.sessionId), null, null));
                            break;
                    }
                }
                if (!rows.Any(r => r.kind == Kind.Friend)) shown.Insert(rows.Count(r => r.kind == Kind.Incoming) > 0 ? rows.Count(r => r.kind == Kind.Incoming) + 1 : 0,
                    ("Henüz ahbabın yok. Bu salondaki birini ekleyebilirsin.", null, null, null, null));
            }
            for (int i = 0; i < lines.Count; i++)
            {
                var (label, a, b) = lines[i];
                var has = i < shown.Count;
                label.text = has ? shown[i].text : "";
                Wire(a, has ? shown[i].a : null, has ? shown[i].aDo : null);
                Wire(b, has ? shown[i].b : null, has ? shown[i].bDo : null);
            }
        }

        static void Wire(Button btn, string label, Action act)
        {
            btn.gameObject.SetActive(label != null);
            if (label == null) return;
            UiKit.SetLabel(btn, label);
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => act());
        }

        void BuildUi()
        {
            var canvas = UiKit.Canvas("FriendsCanvas", transform, 12).transform;
            openBtn = UiKit.Button("Friends", canvas, new Vector2(0, 1), new Vector2(240, 90), new Vector2(300, -220), "Ahbaplar", Toggle, UiKit.Brass, 30);
            panel = UiKit.Box("FriendsPanel", canvas, new Vector2(0.5f, 0.5f), new Vector2(1400, 980), Vector2.zero, new Color(0.12f, 0.07f, 0.03f, 0.96f));
            header = UiKit.Text(UiKit.Box("Header", panel, new Vector2(0.5f, 1), new Vector2(1300, 70), new Vector2(0, -15)), "Ahbaplar", 40, TextAnchor.MiddleLeft, UiKit.Brass);
            info = UiKit.Text(UiKit.Box("Info", panel, new Vector2(0.5f, 1), new Vector2(1300, 70), new Vector2(0, -85)), "", 24, TextAnchor.MiddleLeft, UiKit.Cream);
            for (int i = 0; i < 13; i++)
            {
                var y = -165 - i * 58;
                var label = UiKit.Text(UiKit.Box("Line" + i, panel, new Vector2(0, 1), new Vector2(820, 54), new Vector2(50, y)), "", 28, TextAnchor.MiddleLeft, UiKit.Cream);
                var a = UiKit.Button("A" + i, panel, new Vector2(1, 1), new Vector2(230, 52), new Vector2(-290, y), "", () => { }, UiKit.Brass, 26);
                var b = UiKit.Button("B" + i, panel, new Vector2(1, 1), new Vector2(200, 52), new Vector2(-50, y), "", () => { }, UiKit.Wood, 26);
                lines.Add((label, a, b));
            }
            UiKit.Button("Close", panel, new Vector2(1, 0), new Vector2(220, 80), new Vector2(-30, 25), "Kapat", Toggle, null, 30);
            panel.gameObject.SetActive(false);
        }
    }
}
