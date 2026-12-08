using System;
using System.Collections.Generic;
using System.Linq;
using Sokak.Net;
using Sokak.Net.State;
using Sokak.Tavla;
using Sokak.World;
using UnityEngine;
using UnityEngine.UI;

namespace Sokak.UI
{
    /// <summary>Tavla tables: sit (near a tavla table), the host picks bet and match length, a bot
    /// fills the other seat, and the board is played by tapping a checker, then a lit target.
    /// The server checks every move; the C# rules only light up the legal ones.</summary>
    public class TavlaTableUi : MonoBehaviour
    {
        public static readonly int[] BetOptions = { 0, 10, 50, 100, 250 };
        public static readonly int[] MatchOptions = { 1, 3, 5 };
        public const float SitReach = 2.2f;

        public KahveSession Session;
        public FollowCamera Cam;

        public int TableIndex { get; private set; } = -1;
        public int Side { get; private set; } = -1;
        public TTable Table { get; private set; }
        public TavlaView View { get; private set; }
        /// <summary>Selected source point (0..23, 24 = bar, −1 = none).</summary>
        public int Selected { get; private set; } = -1;
        public bool MyTurn => View != null && Table != null && Table.status == "playing" && View.turn == Side && View.phase != "ended";
        public List<TavlaMove> Legal => MyTurn && View.phase == "move" ? TavlaRules.LegalMoves(View.pos, Side, View.dice) : new List<TavlaMove>();

        WorldData world;
        string viewJson;
        float endAt = -1;

        RectTransform lobbyRoot, boardRoot, resultRoot;
        Text lobbyTitle, lobbySeats, infoText, diceText, resultText, barText, offText;
        Button startBtn, rollBtn, undoBtn, barBtn, offBtn;
        readonly List<Button> betBtns = new List<Button>(), matchBtns = new List<Button>();
        readonly Button[] points = new Button[24];

        void Start()
        {
            if (Session == null) Session = FindFirstObjectByType<KahveSession>();
            if (Cam == null) Cam = FindFirstObjectByType<FollowCamera>();
            world = WorldData.Load();
            BuildUi();
        }

        void Send(string type, object payload = null)
        {
            if (Session?.Room == null) return;
            _ = payload == null ? Session.Room.Send(type) : Session.Room.Send(type, payload);
        }

        static Dictionary<string, object> A(string t) => new Dictionary<string, object> { ["t"] = t };

        public void Sit(int table) => Send("tavlaSit", new Dictionary<string, object> { ["table"] = table });
        public void Stand() => Send("stand");
        public void ChooseBet(int b) => Send("tableConfig", new Dictionary<string, object> { ["bet"] = b });
        public void ChooseMatch(int n) => Send("tableConfig", new Dictionary<string, object> { ["points"] = n });
        public void StartWithBot() => Send("fillBots");
        public void Roll() { if (MyTurn && View.phase == "roll") Send("tavla", A("roll")); }
        public void Undo() { if (MyTurn) Send("tavla", A("undo")); }
        public void EndTurn() { if (MyTurn) Send("tavla", A("end")); }

        public void Move(int from, int to)
        {
            var d = A("move");
            d["from"] = from;
            d["to"] = to;
            Send("tavla", d);
            Selected = -1;
        }

        /// <summary>Tap a point (0..23), the bar (24) or the off tray (25).</summary>
        public void Tap(int i)
        {
            if (!MyTurn || View.phase != "move") return;
            var legal = Legal;
            if (Selected >= 0 && legal.Any(m => m.from == Selected && m.to == i)) { Move(Selected, i); return; }
            Selected = legal.Any(m => m.from == i) ? i : -1;
        }

        /// <summary>Nearest tavla table within reach (web coordinates), −1 if none.</summary>
        public int NearTable()
        {
            if (Session?.Predictor == null || world?.tavla == null) return -1;
            var b = Session.Predictor.Body;
            int best = -1;
            double bd = SitReach;
            for (int i = 0; i < world.tavla.Length; i++)
            {
                var d = Math.Sqrt((world.tavla[i].x - b.x) * (world.tavla[i].x - b.x) + (world.tavla[i].z - b.z) * (world.tavla[i].z - b.z));
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        void Update()
        {
            var room = Session != null ? Session.Room : null;
            if (room?.State?.players == null || room.State.tavla == null) return;
            room.State.players.TryGetValue(room.SessionId, out var me);
            int ti = me != null ? me.tavla : -1;
            if (ti != TableIndex) { TableIndex = ti; Selected = -1; viewJson = null; View = null; }
            Side = me != null ? me.seat : -1;
            Table = ti >= 0 && ti < room.State.tavla.Count ? room.State.tavla[ti] : null;
            if (Table != null && Table.view != viewJson) { viewJson = Table.view; View = TavlaView.Parse(viewJson); Selected = -1; }
            string status = Table?.status;
            lobbyRoot.gameObject.SetActive(status == "open");
            boardRoot.gameObject.SetActive(status != null && status != "open" && View != null);
            resultRoot.gameObject.SetActive(status == "between" || status == "result");
            if (Table == null) return;
            if (status == "open") UpdateLobby(room);
            else if (View != null) UpdateBoard(room);
            if (status == "between" || status == "result") UpdateResult(room);
        }

        string NameOf(Colyseus.ColyseusRoom<KahveState> room, int seat)
        {
            var id = seat < Table.seats.Count ? Table.seats[seat] : "";
            if (string.IsNullOrEmpty(id)) return "boş";
            return room.State.players.TryGetValue(id, out var p) && p != null ? p.name + (p.isBot ? " (bot)" : "") : "…";
        }

        static void Paint(Button b, bool on) => b.GetComponent<Image>().color = on ? UiKit.Brass : UiKit.Wood;

        void UpdateLobby(Colyseus.ColyseusRoom<KahveState> room)
        {
            bool host = Table.hostId == room.SessionId;
            lobbyTitle.text = $"Tavla masası {TableIndex + 1}";
            lobbySeats.text = $"Beyaz: {NameOf(room, 0)}\nSiyah: {NameOf(room, 1)}";
            for (int i = 0; i < betBtns.Count; i++) { betBtns[i].interactable = host; Paint(betBtns[i], Table.bet == BetOptions[i]); }
            for (int i = 0; i < matchBtns.Count; i++) { matchBtns[i].interactable = host; Paint(matchBtns[i], Table.target == MatchOptions[i]); }
            startBtn.gameObject.SetActive(host);
        }

        /// <summary>Screen slot of point i for the viewer: near-right corner is the viewer's own first point.</summary>
        int Slot(int i) => Side == 1 ? 23 - i : i;

        void UpdateBoard(Colyseus.ColyseusRoom<KahveState> room)
        {
            var v = View;
            var legal = Legal;
            var targets = Selected >= 0 ? legal.Where(m => m.from == Selected).Select(m => m.to).ToList() : new List<int>();
            var sources = legal.Select(m => m.from).Distinct().ToList();
            for (int i = 0; i < 24; i++)
            {
                var b = points[Slot(i)];
                int n = v.pos.board[i];
                var t = b.GetComponentInChildren<Text>();
                t.text = n == 0 ? "" : Math.Abs(n).ToString();
                t.color = n > 0 ? Color.white : Color.black;
                var img = b.GetComponent<Image>();
                img.color = i == Selected ? new Color(0.5f, 0.85f, 0.5f)
                    : targets.Contains(i) ? new Color(0.95f, 0.8f, 0.3f)
                    : sources.Contains(i) ? new Color(0.75f, 0.55f, 0.35f)
                    : (Slot(i) % 2 == 0 ? new Color(0.45f, 0.25f, 0.12f) : new Color(0.62f, 0.45f, 0.28f));
            }
            barText.text = $"Kırık\nbeyaz {v.pos.bar[0]} · siyah {v.pos.bar[1]}";
            barBtn.GetComponent<Image>().color = Selected == TavlaRules.Bar ? new Color(0.5f, 0.85f, 0.5f) : sources.Contains(TavlaRules.Bar) ? new Color(0.75f, 0.55f, 0.35f) : UiKit.Wood;
            offText.text = $"Toplanan\nbeyaz {v.pos.off[0]} · siyah {v.pos.off[1]}";
            offBtn.GetComponent<Image>().color = targets.Contains(TavlaRules.Off) ? new Color(0.95f, 0.8f, 0.3f) : UiKit.Wood;
            string me = Side == 0 ? "beyaz" : "siyah";
            infoText.text = $"Tavla · {Table.score[0]}-{Table.score[1]} / {Table.target} · Kasa {Table.pot} ₺\n" +
                            (MyTurn ? $"Sıra sende ({me})" + (v.phase == "roll" ? " · zar at" : " · taşına dokun, sonra yanan yere") : $"Sıra: {NameOf(room, v.turn)}");
            diceText.text = v.dice.Length > 0 ? "Zar: " + string.Join(" ", v.dice) : v.rolled.Length > 0 ? "Atılan: " + string.Join(" ", v.rolled) : "";
            rollBtn.gameObject.SetActive(MyTurn && v.phase == "roll");
            undoBtn.gameObject.SetActive(MyTurn && v.phase == "move");
            // nothing left to play: hand the turn over by itself
            if (MyTurn && v.phase == "move" && legal.Count == 0)
            {
                if (endAt < 0) endAt = Time.unscaledTime + 0.8f;
                else if (Time.unscaledTime >= endAt) { EndTurn(); endAt = Time.unscaledTime + 2f; }
            }
            else endAt = -1;
        }

        void UpdateResult(Colyseus.ColyseusRoom<KahveState> room)
        {
            var sb = new System.Text.StringBuilder();
            if (MiniJson.Parse(Table.lastGame) is Dictionary<string, object> g && g.TryGetValue("winner", out var w) && w is double wd)
            {
                bool mars = g.TryGetValue("mars", out var m) && m is bool mb && mb;
                sb.AppendLine($"{NameOf(room, (int)wd)} kazandı{(mars ? " — MARS!" : "")}");
            }
            sb.AppendLine($"Skor {Table.score[0]}-{Table.score[1]} (hedef {Table.target})");
            if (Table.status == "result" && MiniJson.Parse(Table.lastMatch) is Dictionary<string, object> mm && mm.TryGetValue("winner", out var mw) && mw is double mwd)
                sb.AppendLine((int)mwd == Side ? "\nTebrikler, maçı kazandın!" : $"\nMaçı {NameOf(room, (int)mwd)} kazandı.");
            else if (Table.status == "between") sb.AppendLine("\nYeni oyun başlıyor…");
            resultText.text = sb.ToString();
        }

        void BuildUi()
        {
            var canvas = UiKit.Canvas("TavlaCanvas", transform, 11).transform;
            var safe = UiKit.Rect("Safe", canvas, Vector2.zero, Vector2.one);

            lobbyRoot = UiKit.Box("Lobby", safe, new Vector2(0.5f, 0.5f), new Vector2(1100, 700), Vector2.zero, new Color(0.12f, 0.07f, 0.03f, 0.93f));
            lobbyTitle = UiKit.Text(UiKit.Box("Title", lobbyRoot, new Vector2(0.5f, 1), new Vector2(1000, 90), new Vector2(0, -20)), "", 52);
            lobbySeats = UiKit.Text(UiKit.Box("Seats", lobbyRoot, new Vector2(0, 1), new Vector2(420, 160), new Vector2(50, -130)), "", 36, TextAnchor.UpperLeft);
            var right = new Vector2(1, 1);
            UiKit.Text(UiKit.Box("BetLbl", lobbyRoot, right, new Vector2(640, 50), new Vector2(-50, -120)), "Bahis (kişi başı)", 30, TextAnchor.MiddleLeft, UiKit.Brass);
            for (int i = 0; i < BetOptions.Length; i++)
            {
                int b = BetOptions[i];
                betBtns.Add(UiKit.Button("Bet" + b, lobbyRoot, right, new Vector2(120, 70), new Vector2(-50 - (BetOptions.Length - 1 - i) * 130, -175), b == 0 ? "Yok" : b + " ₺", () => ChooseBet(b), null, 28));
            }
            UiKit.Text(UiKit.Box("MatchLbl", lobbyRoot, right, new Vector2(640, 50), new Vector2(-50, -270)), "Kaç sayıya", 30, TextAnchor.MiddleLeft, UiKit.Brass);
            for (int i = 0; i < MatchOptions.Length; i++)
            {
                int n = MatchOptions[i];
                matchBtns.Add(UiKit.Button("Match" + n, lobbyRoot, right, new Vector2(150, 70), new Vector2(-50 - (MatchOptions.Length - 1 - i) * 160, -325), n + " sayı", () => ChooseMatch(n), null, 28));
            }
            startBtn = UiKit.Button("Start", lobbyRoot, new Vector2(1, 0), new Vector2(380, 100), new Vector2(-50, 30), "Botla başla", StartWithBot, new Color(0.15f, 0.5f, 0.2f, 1), 38);
            UiKit.Button("Stand", lobbyRoot, new Vector2(0, 0), new Vector2(240, 100), new Vector2(50, 30), "Kalk", Stand, null, 38);

            boardRoot = UiKit.Rect("Board", safe, Vector2.zero, Vector2.one);
            infoText = UiKit.Text(UiKit.Box("Info", boardRoot, new Vector2(0.5f, 1), new Vector2(1100, 100), new Vector2(0, -10), new Color(0, 0, 0, 0.45f)), "", 32);
            var board = UiKit.Box("Board", boardRoot, new Vector2(0.5f, 0.45f), new Vector2(1500, 720), Vector2.zero, new Color(0.25f, 0.13f, 0.05f, 0.95f));
            // slots 0..11 along the bottom right → left, 12..23 along the top left → right; the bar in the middle
            const float w = 105, h = 320, barW = 120;
            for (int s = 0; s < 24; s++)
            {
                bool top = s >= 12;
                int k = top ? s - 12 : 11 - s; // column from the left
                float x = 30 + k * w + (k >= 6 ? barW : 0);
                var pos = top ? new Vector2(x, -20) : new Vector2(x, -720 + 20 + h);
                var rt = UiKit.Box("P" + s, board, new Vector2(0, 1), new Vector2(w - 8, h), pos, Color.gray);
                var b = rt.gameObject.AddComponent<Button>();
                var t = UiKit.Text(rt, "", 56, top ? TextAnchor.UpperCenter : TextAnchor.LowerCenter);
                t.fontStyle = FontStyle.Bold;
                int slot = s;
                b.onClick.AddListener(() => Tap(Side == 1 ? 23 - slot : slot));
                points[s] = b;
            }
            barBtn = UiKit.Button("Bar", board, new Vector2(0, 0.5f), new Vector2(barW - 10, 260), new Vector2(30 + 6 * w, 0), "", () => Tap(TavlaRules.Bar), null, 24);
            barText = barBtn.GetComponentInChildren<Text>();
            offBtn = UiKit.Button("Off", boardRoot, new Vector2(1, 0.45f), new Vector2(200, 200), new Vector2(-20, 0), "", () => Tap(TavlaRules.Off), null, 26);
            offText = offBtn.GetComponentInChildren<Text>();
            diceText = UiKit.Text(UiKit.Box("Dice", boardRoot, new Vector2(0, 0.45f), new Vector2(200, 120), new Vector2(20, 0), new Color(0, 0, 0, 0.45f)), "", 36);
            rollBtn = UiKit.Button("Roll", boardRoot, new Vector2(0.5f, 0), new Vector2(320, 100), new Vector2(0, 20), "Zar at", Roll, UiKit.Brass, 40);
            undoBtn = UiKit.Button("Undo", boardRoot, new Vector2(1, 0), new Vector2(240, 90), new Vector2(-20, 20), "Geri al", Undo, null, 32);
            UiKit.Button("Leave", boardRoot, new Vector2(0, 1), new Vector2(160, 70), new Vector2(20, -20), "Kalk", Stand, null, 28);

            resultRoot = UiKit.Box("Result", safe, new Vector2(0.5f, 0.6f), new Vector2(900, 360), Vector2.zero, new Color(0.12f, 0.07f, 0.03f, 0.92f));
            resultText = UiKit.Text(resultRoot, "", 36);
            lobbyRoot.gameObject.SetActive(false);
            boardRoot.gameObject.SetActive(false);
            resultRoot.gameObject.SetActive(false);
        }
    }
}
