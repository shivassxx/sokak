using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameDevWare.Serialization;
using Sokak.Net;
using Sokak.Net.State;
using Sokak.Okey;
using Sokak.World;
using UnityEngine;
using UnityEngine.UI;

namespace Sokak.UI
{
    /// <summary>Okey tables: sit down, the host picks 101 or normal okey, bots fill seats, and the
    /// hand is played on a code-built board. Everything is decided by the server; this only shows
    /// the table (KTable + its view JSON + my private hand) and sends intents.</summary>
    public class OkeyTableUi : MonoBehaviour
    {
        public static readonly int[] BetOptions = { 0, 10, 50, 100, 250 };
        public static readonly int[] HandOptions = { 1, 3, 5, 7, 9 };
        const float SitReach = 3.2f;

        public KahveSession Session;
        public FollowCamera Cam;
        public Hud Hud;
        public TavlaTableUi Tavla;

        // ---------------------------------------------------------------- state (public for tests)
        public int TableIndex { get; private set; } = -1;
        public int Seat { get; private set; } = -1;
        public KTable Table { get; private set; }
        public TableView View { get; private set; }
        public readonly Rack Rack = new Rack();
        public readonly List<int> Hand = new List<int>();
        public int TakenTile { get; private set; } = -1;
        /// <summary>Selected rack slot (−1 = none).</summary>
        public int Selected { get; private set; } = -1;
        public string LastError { get; private set; }
        public bool MyTurn => View != null && Table != null && Table.status == "playing" && View.turn == Seat && View.phase != "ended";
        public bool DrawPhase => MyTurn && View.phase == "draw";
        public bool PlayPhase => MyTurn && View.phase == "play";

        WorldData world;
        bool handlers;
        string viewJson;
        float errorUntil;
        bool suspicious;

        // ---------------------------------------------------------------- ui
        RectTransform walkRoot, lobbyRoot, boardRoot, resultRoot;
        Button sitBtn, tavlaBtn;
        Text lobbyTitle, lobbySeats, lobbyInfo, errorText, infoText, resultText;
        Button var101, varOkey, startBtn;
        readonly List<Button> betBtns = new List<Button>(), handBtns = new List<Button>();
        Button deckBtn, leftBtn, gostergeBtn, myPileBtn;
        readonly Text[] oppText = new Text[3];
        readonly Button[] oppPile = new Button[3];
        readonly Button[] slots = new Button[Rack.Size];
        RectTransform meldsRoot;
        string meldsKey;
        Button discardBtn, finishBtn, openBtn, showBtn, putBackBtn, accuseBtn, stealBtn;
        /// <summary>Taş çalma: pick the tile to give, then tap the right or across pile.</summary>
        public bool StealMode { get; private set; }
        /// <summary>Seyirci: the okey table I watch, −1 if none.</summary>
        public int WatchIndex { get; private set; } = -1;
        /// <summary>The last end-of-hand replay as text, and its table.</summary>
        public string ReplayLines { get; private set; }
        public int ReplayTable { get; private set; } = -1;
        float replayUntil;
        Button watchBtn;
        RectTransform watchRoot, replayRoot;
        Text watchText, replayText;
        string watchJson;
        TableView watchView;

        void Start()
        {
            if (Session == null) Session = FindFirstObjectByType<KahveSession>();
            if (Cam == null) Cam = FindFirstObjectByType<FollowCamera>();
            if (Hud == null) Hud = FindFirstObjectByType<Hud>();
            if (Tavla == null) Tavla = FindFirstObjectByType<TavlaTableUi>();
            world = WorldData.Load();
            BuildUi();
            if (Cam != null) Cam.Override = SeatPose;
        }

        void OnDestroy()
        {
            if (Cam != null && Cam.Override == (Func<(Vector3, Quaternion)?>)SeatPose) Cam.Override = null;
        }

        // ---------------------------------------------------------------- server messages
        void Register()
        {
            var room = Session.Room;
            room.OnMessage<IndexedDictionary<string, object>>(OkeyNet.Hand, OnHand);
            room.OnMessage<string>(OkeyNet.Error, ShowError);
            room.OnMessage<IndexedDictionary<string, object>>(OkeyNet.Event, OnEvent);
            room.OnMessage<IndexedDictionary<string, object>>("replay", OnReplay);
            handlers = true;
        }

        void OnHand(IndexedDictionary<string, object> d)
        {
            if (this == null) return;
            Hand.Clear();
            if (d.TryGetValue("tiles", out var t) && t is IList l)
                foreach (var x in l) Hand.Add(Convert.ToInt32(x));
            TakenTile = d.TryGetValue("taken", out var tk) && tk != null ? Convert.ToInt32(tk) : -1;
            Rack.Sync(Hand);
            if (Selected >= 0 && Rack.Slots[Selected] < 0) Selected = -1;
            RefreshRack();
        }

        void OnEvent(IndexedDictionary<string, object> d)
        {
            if (this == null || !(d.TryGetValue("e", out var e) && e is IDictionary<string, object> ev)) return;
            if (!ev.TryGetValue("type", out var type)) return;
            if ((string)type == "suspicious") suspicious = true;
            if ((string)type == "caught" || (string)type == "falseAccusation" || (string)type == "turn") suspicious = false;
        }

        void OnReplay(IndexedDictionary<string, object> d)
        {
            if (this == null || Session?.Room?.State?.tables == null) return;
            int ti = Convert.ToInt32(d["table"]);
            ReplayTable = ti;
            ReplayLines = OkeyText.Replay(d, s => NameAt(ti, s));
            replayUntil = Time.unscaledTime + 25;
        }

        string NameAt(int ti, int seat)
        {
            var room = Session.Room;
            if (ti < 0 || ti >= room.State.tables.Count) return "?";
            var t = room.State.tables[ti];
            var id = t.seats != null && seat >= 0 && seat < t.seats.Count ? t.seats[seat] : "";
            if (string.IsNullOrEmpty(id)) return "boş";
            return room.State.players.TryGetValue(id, out var p) && p != null ? p.name + (p.isBot ? " (bot)" : "") : "…";
        }

        public void ShowError(string text)
        {
            if (this == null) return;
            LastError = text;
            errorUntil = Time.unscaledTime + 3.5f;
        }

        // ---------------------------------------------------------------- intents (buttons + tests)
        void Send(string type, object payload = null)
        {
            if (Session?.Room == null) return;
            _ = payload == null ? Session.Room.Send(type) : Session.Room.Send(type, payload);
        }

        void Act(Dictionary<string, object> a) => Send(OkeyNet.Action, a);

        public void Sit(int table) => Send(OkeyNet.Sit, new Dictionary<string, object> { ["table"] = table });
        public void QuickSeat() => Send(OkeyNet.QuickSeat, new Dictionary<string, object>());
        public void Stand() => Send(OkeyNet.Stand);
        public void ChooseVariant(string v) => Send(OkeyNet.TableConfig, OkeyNet.Config(variant: v));
        public void ChooseBet(int b) => Send(OkeyNet.TableConfig, OkeyNet.Config(bet: b));
        public void ChooseHands(int h) => Send(OkeyNet.TableConfig, OkeyNet.Config(hands: h));
        public void StartWithBots() => Send(OkeyNet.FillBots);
        public void Watch(int table) => Send("watch", new Dictionary<string, object> { ["kind"] = "okey", ["table"] = table });
        public void Unwatch() => Send("unwatch");

        public void TapDeck()
        {
            if (!DrawPhase) return;
            Act(View.deck > 0 ? OkeyNet.Draw() : OkeyNet.DeckEmpty());
        }

        public void TapLeft()
        {
            if (DrawPhase) Act(OkeyNet.Take());
        }

        public void TapSlot(int i)
        {
            if (i < 0 || i >= Rack.Size) return;
            if (Selected < 0)
            {
                if (Rack.Slots[i] >= 0) Selected = i;
            }
            else if (Selected == i) Selected = -1;
            else
            {
                Rack.Move(Selected, i);
                Selected = -1;
            }
            RefreshRack();
        }

        int SelectedTile => Selected >= 0 ? Rack.Slots[Selected] : -1;

        public void Discard()
        {
            if (!PlayPhase || SelectedTile < 0) return;
            Act(OkeyNet.Discard(SelectedTile));
            Selected = -1;
        }

        public void Finish()
        {
            if (!PlayPhase || SelectedTile < 0) return;
            Act(OkeyNet.Finish(SelectedTile));
            Selected = -1;
        }

        /// <summary>101: open with the rack's groups (or lay them after opening).</summary>
        public void Open()
        {
            if (!PlayPhase || View == null) return;
            var plan = OpenPlan.From(Rack.Groups(), View.okey);
            if (plan.mode == null) { ShowError("Istakada per yok: taşları yan yana diz, araya boşluk bırak."); return; }
            if (View.opened[Seat] != null) foreach (var g in plan.groups) Act(OkeyNet.Lay(g));
            else Act(OkeyNet.Open(plan.groups));
        }

        /// <summary>101 taş çalma, once per hand: piles you may steal from (not yours, not the left one, not your partner's).</summary>
        public bool CanStealFrom(int seat)
        {
            if (View == null || Seat < 0 || seat == Seat || seat == (Seat + 3) % 4) return false;
            if (View.partners && seat == (Seat + 2) % 4) return false;
            return View.TopDiscard(seat) >= 0;
        }

        public void ToggleSteal()
        {
            StealMode = !StealMode && PlayPhase && View != null && !View.Normal && !View.stealUsed[Seat];
        }

        /// <summary>A tap on an opponent's pile: in steal mode, swap the selected tile with its top tile.</summary>
        public void TapPile(int seat)
        {
            if (!StealMode || !PlayPhase || SelectedTile < 0 || !CanStealFrom(seat)) return;
            Act(OkeyNet.Steal(SelectedTile, seat));
            StealMode = false;
            Selected = -1;
        }

        /// <summary>101: put the selected tile on a meld (or take its okey).</summary>
        public void TapMeld(int meldId)
        {
            if (!PlayPhase || SelectedTile < 0 || View == null) return;
            var m = View.melds.FirstOrDefault(x => x.id == meldId);
            if (m == null) return;
            var tile = SelectedTile;
            var plus = m.tiles.Concat(new[] { tile }).ToList();
            bool canAdd = m.kind != "pair" && OkeyRules.SeriesValue(plus, View.okey) >= 0;
            bool hasJoker = m.tiles.Any(t => OkeyRules.IsJoker(t, View.okey));
            Act(!canAdd && hasJoker ? OkeyNet.Swap(tile, meldId) : OkeyNet.Add(tile, meldId));
            Selected = -1;
        }

        // ---------------------------------------------------------------- per frame
        void Update()
        {
            var room = Session != null ? Session.Room : null;
            if (room?.State?.players == null || room.State.tables == null) return;
            if (!handlers) Register();
            room.State.players.TryGetValue(room.SessionId, out var me);
            int ti = me != null ? me.table : -1;
            if (ti != TableIndex)
            {
                TableIndex = ti;
                Selected = -1;
                if (ti < 0) { Hand.Clear(); Rack.Sync(Hand); viewJson = null; View = null; }
            }
            Seat = me != null ? me.seat : -1;
            Table = ti >= 0 && ti < room.State.tables.Count ? room.State.tables[ti] : null;
            if (Table != null && Table.view != viewJson)
            {
                viewJson = Table.view;
                View = TableView.Parse(viewJson);
                RefreshRack(); // okey colouring depends on the view
            }
            if (Table == null) View = null;

            string status = Table?.status;
            bool walking = Table == null && (me == null || me.tavla < 0);
            walkRoot.gameObject.SetActive(walking);
            lobbyRoot.gameObject.SetActive(status == "open");
            boardRoot.gameObject.SetActive(status != null && status != "open" && View != null);
            resultRoot.gameObject.SetActive(status == "between" || status == "result");
            Hud?.SetWalking(walking);

            WatchIndex = me != null ? me.watch : -1;
            watchRoot.gameObject.SetActive(WatchIndex >= 0 && WatchIndex < room.State.tables.Count);
            if (watchRoot.gameObject.activeSelf) UpdateWatch(room);
            replayRoot.gameObject.SetActive(ReplayLines != null && Time.unscaledTime < replayUntil && (ReplayTable == TableIndex || ReplayTable == WatchIndex));
            if (replayRoot.gameObject.activeSelf) replayText.text = "El sonu tekrarı\n" + ReplayLines;
            if (walking) UpdateWalk(me);
            else if (status == "open") UpdateLobby(room);
            else if (View != null) UpdateBoard(room);
            if (status == "between" || status == "result") UpdateResult(room);

            errorText.transform.parent.gameObject.SetActive(Time.unscaledTime < errorUntil);
            errorText.text = LastError;
        }

        /// <summary>Nearest okey table within reach of the local player (web coordinates), −1 if none.</summary>
        public int NearTable()
        {
            if (Session?.Predictor == null || world?.tables == null) return -1;
            var b = Session.Predictor.Body;
            int best = -1;
            double bd = SitReach;
            for (int i = 0; i < world.tables.Length; i++)
            {
                var d = Math.Sqrt((world.tables[i].x - b.x) * (world.tables[i].x - b.x) + (world.tables[i].z - b.z) * (world.tables[i].z - b.z));
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Turkish case ending after a number: dative (1'e, 2'ye, 6'ya) or accusative (1'i, 2'yi, 3'ü, 6'yı).</summary>
        public static string Suffix(int n, bool dative)
        {
            // last vowel of the number's name: bir, iki, üç, dört, beş, altı, yedi, sekiz, dokuz, on
            var last = n % 10 != 0 ? n % 10 : n % 100 != 0 ? 10 : 100;
            char v = last switch { 1 => 'i', 2 => 'i', 3 => 'ü', 4 => 'ö', 5 => 'e', 6 => 'ı', 7 => 'i', 8 => 'i', 9 => 'u', 10 => 'o', _ => 'ü' };
            bool vowelEnd = last == 2 || last == 6 || last == 7;
            string y = vowelEnd ? "y" : "";
            if (dative) return y + ("eiöü".IndexOf(v) >= 0 ? "e" : "a");
            return y + (v switch { 'e' or 'i' => "i", 'ö' or 'ü' => "ü", 'a' or 'ı' => "ı", _ => "u" });
        }

        void UpdateWatch(Colyseus.ColyseusRoom<KahveState> room)
        {
            var t = room.State.tables[WatchIndex];
            if (t.view != watchJson) { watchJson = t.view; watchView = string.IsNullOrEmpty(t.view) ? null : TableView.Parse(t.view); }
            int wi = WatchIndex;
            var totals = t.totals != null ? Enumerable.Range(0, t.totals.Count).Select(i => t.totals[i]).ToList() : null;
            watchText.text = $"Masa {wi + 1} · {VariantName(t.variant)} · seyirci\n" +
                             (watchView != null ? OkeyText.Spectator(watchView, s => NameAt(wi, s), totals, t.handNo, t.hands) : "El arası…");
        }

        void UpdateWalk(KPlayer me)
        {
            int near = me != null && me.tavla < 0 && me.spot < 0 ? NearTable() : -1;
            var nearStatus = near >= 0 ? Session.Room.State.tables[near].status : null;
            bool playing = nearStatus != null && nearStatus != "open";
            sitBtn.gameObject.SetActive(near >= 0 && !playing);
            if (near >= 0) UiKit.SetLabel(sitBtn, $"Masa {near + 1}'{Suffix(near + 1, true)} otur");
            watchBtn.gameObject.SetActive(playing && me.watch != near);
            if (playing) UiKit.SetLabel(watchBtn, $"Masa {near + 1}'{Suffix(near + 1, false)} seyret");
            int tav = Tavla != null && me != null && me.spot < 0 ? Tavla.NearTable() : -1;
            tavlaBtn.gameObject.SetActive(tav >= 0 && near < 0);
            if (near < 0) watchBtn.gameObject.SetActive(false);
        }

        string NameOf(Colyseus.ColyseusRoom<KahveState> room, int seat)
        {
            var id = Table.seats != null && seat < Table.seats.Count ? Table.seats[seat] : "";
            if (string.IsNullOrEmpty(id)) return "boş";
            return room.State.players.TryGetValue(id, out var p) && p != null ? p.name + (p.isBot ? " (bot)" : "") : "…";
        }

        static string VariantName(string v) => v == "okey" ? "Normal Okey" : "101 Okey";

        void UpdateLobby(Colyseus.ColyseusRoom<KahveState> room)
        {
            bool host = Table.hostId == room.SessionId;
            lobbyTitle.text = $"Masa {TableIndex + 1} · {VariantName(Table.variant)}";
            lobbySeats.text = string.Join("\n", Enumerable.Range(0, 4).Select(s => (s == Seat ? "▶ " : "   ") + NameOf(room, s)));
            foreach (var b in new[] { var101, varOkey }) b.interactable = host;
            Paint(var101, Table.variant != "okey");
            Paint(varOkey, Table.variant == "okey");
            for (int i = 0; i < betBtns.Count; i++) { betBtns[i].interactable = host; Paint(betBtns[i], Table.bet == BetOptions[i]); }
            for (int i = 0; i < handBtns.Count; i++) { handBtns[i].interactable = host; Paint(handBtns[i], Table.hands == HandOptions[i]); }
            startBtn.gameObject.SetActive(host);
            lobbyInfo.text = host
                ? (Table.variant == "okey" ? "Normal Okey: 14 taş, yere per açılmaz. 14 taşın per ya da 7 çift olunca bir taşı kapatıp bitirirsin." : "101 Okey: 101 puanla (ya da 5 çiftle) elini açar, perlerini yere indirirsin.")
                : $"{VariantName(Table.variant)} · {Table.hands} el · {(Table.bet > 0 ? Table.bet + " ₺" : "bahissiz")}\nMasa sahibi oyunu başlatınca başlar.";
        }

        static void Paint(Button b, bool on) => b.GetComponent<Image>().color = on ? UiKit.Brass : UiKit.Wood;

        void UpdateBoard(Colyseus.ColyseusRoom<KahveState> room)
        {
            var v = View;
            double now = Session.LastSnapshot != null ? Session.LastSnapshot.t : 0;
            int secs = Table.turnEndsAt > 0 && now > 0 ? Math.Max(0, (int)Math.Ceiling((Table.turnEndsAt - now) / 1000)) : 0;
            string turnName = v.turn == Seat ? "Sıra sende" : $"Sıra: {NameOf(room, v.turn)}";
            infoText.text = $"{VariantName(Table.variant)} · El {Table.handNo}/{Table.hands} · Kasa {Table.pot} ₺\n{turnName} · {secs} sn" +
                            (MyTurn ? (v.phase == "draw" ? " · Desteden çek ya da soldakini al" : " · Bir taş at") : "");
            UiKit.SetLabel(deckBtn, $"Deste\n{v.deck}");
            deckBtn.interactable = DrawPhase;
            PaintTile(gostergeBtn, v.gosterge);
            int left = (Seat + 3) % 4;
            PaintTile(leftBtn, v.TopDiscard(left));
            leftBtn.interactable = DrawPhase && v.TopDiscard(left) >= 0;
            PaintTile(myPileBtn, v.TopDiscard(Seat));
            // opponents: right = next to play, across, left
            for (int k = 0; k < 3; k++)
            {
                int s = (Seat + 1 + k) % 4;
                var total = Table.totals != null && s < Table.totals.Count ? Table.totals[s] : 0;
                string open = v.opened[s] == "pairs" ? " · çiftle açtı" : v.opened[s] != null ? " · açtı" : "";
                oppText[k].text = $"{(v.turn == s ? "▶ " : "")}{NameOf(room, s)}\n{v.handCounts[s]} taş{open} · puan {total}";
                PaintTile(oppPile[k], v.TopDiscard(s));
            }
            UpdateMelds(v);
            bool normal = v.Normal;
            discardBtn.interactable = PlayPhase && SelectedTile >= 0;
            finishBtn.gameObject.SetActive(normal);
            finishBtn.interactable = PlayPhase && SelectedTile >= 0;
            openBtn.gameObject.SetActive(!normal);
            if (!normal)
            {
                var plan = OpenPlan.From(Rack.Groups(), v.okey);
                bool opened = v.opened[Seat] != null;
                UiKit.SetLabel(openBtn, opened ? "Per indir" : plan.mode == "pairs" ? $"Çiftle aç ({plan.pairs})" : $"Elini aç ({plan.points})");
                openBtn.interactable = PlayPhase && plan.mode != null;
            }
            bool canShow = MyTurn && v.turnsDone[Seat] == 0 && !v.shown[Seat] && Hand.Any(t => t < 104 && t != v.gosterge && OkeyRules.Raw(t).Equals(OkeyRules.Raw(v.gosterge)));
            showBtn.gameObject.SetActive(canShow);
            UiKit.SetLabel(showBtn, normal ? "Göstergeyi göster (−1)" : "Göstergeyi göster (−101)");
            putBackBtn.gameObject.SetActive(!normal && MyTurn && TakenTile >= 0);
            accuseBtn.gameObject.SetActive(!normal && suspicious);
            bool canSteal = !normal && PlayPhase && !v.stealUsed[Seat];
            if (!canSteal) StealMode = false;
            stealBtn.gameObject.SetActive(canSteal);
            UiKit.SetLabel(stealBtn, StealMode ? "Çalmaktan vazgeç" : "Taş çal (elde bir kez)");
            for (int k = 0; k < 2; k++)
            {
                int s = (Seat + 1 + k) % 4;
                bool target = StealMode && CanStealFrom(s);
                oppPile[k].interactable = target;
                if (target) oppPile[k].GetComponent<Image>().color = new Color(1f, 0.6f, 0.6f);
            }
            if (StealMode) infoText.text += "\nVereceğin taşı seç, sonra sağdaki ya da karşıdaki yığına dokun.";
        }

        void UpdateMelds(TableView v)
        {
            var key = string.Join(";", v.melds.Select(m => m.id + ":" + string.Join(",", m.tiles)));
            if (key == meldsKey) return;
            meldsKey = key;
            foreach (Transform c in meldsRoot) Destroy(c.gameObject);
            const float tw = 34, th = 48, gap = 14, rowH = 56;
            float x = 0, y = 0, maxW = 1100;
            foreach (var m in v.melds)
            {
                float w = m.tiles.Length * tw + 6;
                if (x + w > maxW) { x = 0; y -= rowH; }
                int id = m.id;
                var group = UiKit.Box("Meld" + id, meldsRoot, new Vector2(0, 1), new Vector2(w, th + 4), new Vector2(x, y), new Color(0, 0, 0, 0.25f));
                group.gameObject.AddComponent<Button>().onClick.AddListener(() => TapMeld(id));
                for (int i = 0; i < m.tiles.Length; i++)
                {
                    var tileBtn = TileBox(group, new Vector2(0, 0.5f), new Vector2(tw - 2, th), new Vector2(3 + i * tw, 0), 26);
                    PaintTile(tileBtn, m.tiles[i]);
                    tileBtn.GetComponent<Image>().raycastTarget = false;
                }
                x += w + gap;
            }
        }

        void UpdateResult(Colyseus.ColyseusRoom<KahveState> room)
        {
            var sb = new System.Text.StringBuilder();
            if (MiniJson.Parse(Table.lastHand) is Dictionary<string, object> h)
            {
                var fin = h.TryGetValue("finisher", out var f) && f is double fd ? (int)fd : -1;
                bool okeyFinish = h.TryGetValue("okeyFinish", out var of) && of is bool ob && ob;
                sb.AppendLine(fin >= 0 ? $"{NameOf(room, fin)} bitirdi{(okeyFinish ? " (okey atarak!)" : "")}" : "Deste bitti, el kapandı.");
                var scores = h.TryGetValue("scores", out var sc) && sc is List<object> sl ? sl : new List<object>();
                for (int s = 0; s < 4 && s < scores.Count; s++)
                    sb.AppendLine($"{NameOf(room, s)}: {((double)scores[s] > 0 ? "+" : "")}{scores[s]}  (toplam {Table.totals[s]})");
            }
            if (Table.status == "result" && MiniJson.Parse(Table.lastMatch) is Dictionary<string, object> m &&
                m.TryGetValue("winners", out var w) && w is List<object> wl)
            {
                var names = wl.Select(x => NameOf(room, (int)(double)x));
                sb.AppendLine();
                sb.AppendLine("Kazanan: " + string.Join(", ", names));
                if (wl.Any(x => (int)(double)x == Seat)) sb.AppendLine("Tebrikler, kazandın!");
            }
            else if (Table.status == "between") sb.AppendLine("\nYeni el dağıtılıyor…");
            resultText.text = sb.ToString();
        }

        // ---------------------------------------------------------------- seated camera
        (Vector3 pos, Quaternion rot)? SeatPose()
        {
            if (Table == null || Session?.Predictor == null || world?.tables == null || TableIndex >= world.tables.Length) return null;
            var c = world.tables[TableIndex];
            var center = WebSpace.ToUnity(c.x, 0.8, c.z);
            var me = Session.LocalPosition;
            var back = new Vector3(me.x - center.x, 0, me.z - center.z);
            back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.back;
            var pos = center + back * 1.6f + Vector3.up * 1.9f;
            return (pos, Quaternion.LookRotation(center - pos + back * 0.3f));
        }

        // ---------------------------------------------------------------- tiles
        static readonly Color[] TileColors =
        {
            new Color(0.82f, 0.1f, 0.1f), new Color(0.85f, 0.55f, 0f), new Color(0.1f, 0.3f, 0.8f), new Color(0.1f, 0.1f, 0.1f),
        };

        void PaintTile(Button b, int id)
        {
            var img = b.GetComponent<Image>();
            var txt = b.GetComponentInChildren<Text>();
            if (id < 0)
            {
                img.color = new Color(1, 1, 1, 0.12f);
                txt.text = "";
                return;
            }
            var okey = View != null ? View.okey : default;
            bool joker = View != null && OkeyRules.IsJoker(id, okey);
            img.color = joker ? new Color(1f, 0.85f, 0.4f) : UiKit.Cream;
            if (OkeyRules.IsFake(id))
            {
                // sahte okey plays as the okey's face (unknown until the table view arrives)
                txt.color = View != null ? TileColors[okey.color] : Color.black;
                txt.text = View != null ? okey.num + "*" : "*";
                return;
            }
            var face = OkeyRules.Raw(id);
            txt.color = TileColors[face.color];
            txt.text = face.num.ToString();
        }

        Button TileBox(Transform parent, Vector2 anchor, Vector2 size, Vector2 pos, int fontSize)
        {
            var rt = UiKit.Box("Tile", parent, anchor, size, pos, UiKit.Cream);
            var b = rt.gameObject.AddComponent<Button>();
            var t = UiKit.Text(rt, "", fontSize, TextAnchor.MiddleCenter, Color.black);
            t.fontStyle = FontStyle.Bold;
            return b;
        }

        void RefreshRack()
        {
            if (slots[0] == null) return;
            for (int i = 0; i < Rack.Size; i++)
            {
                PaintTile(slots[i], Rack.Slots[i]);
                slots[i].transform.localScale = i == Selected ? new Vector3(1.08f, 1.08f, 1) : Vector3.one;
                if (i == Selected) slots[i].GetComponent<Image>().color = new Color(0.7f, 0.95f, 0.7f);
            }
        }

        // ---------------------------------------------------------------- building
        void BuildUi()
        {
            var canvas = UiKit.Canvas("OkeyCanvas", transform, 10).transform;
            var safe = UiKit.Rect("Safe", canvas, Vector2.zero, Vector2.one);

            // walking: sit near a table, or a quick seat anywhere
            walkRoot = UiKit.Rect("Walk", safe, Vector2.zero, Vector2.one);
            sitBtn = UiKit.Button("Sit", walkRoot, new Vector2(0.5f, 0), new Vector2(420, 120), new Vector2(0, 80), "Masaya otur", () => Sit(NearTable()), UiKit.Brass, 40);
            tavlaBtn = UiKit.Button("Tavla", walkRoot, new Vector2(0.5f, 0), new Vector2(420, 120), new Vector2(0, 80), "Tavla oyna", () => Tavla?.Sit(Tavla.NearTable()), UiKit.Brass, 40);
            watchBtn = UiKit.Button("Watch", walkRoot, new Vector2(0.5f, 0), new Vector2(420, 120), new Vector2(0, 80), "Seyret", () => Watch(NearTable()), UiKit.Brass, 40);
            UiKit.Button("Quick", walkRoot, new Vector2(1, 1), new Vector2(300, 100), new Vector2(-40, -30), "Hızlı masa", QuickSeat, UiKit.Wood, 34);

            // lobby: the host picks the game
            lobbyRoot = UiKit.Box("Lobby", safe, new Vector2(0.5f, 0.5f), new Vector2(1200, 820), Vector2.zero, new Color(0.12f, 0.07f, 0.03f, 0.93f));
            lobbyTitle = UiKit.Text(UiKit.Box("Title", lobbyRoot, new Vector2(0.5f, 1), new Vector2(1100, 90), new Vector2(0, -20)), "", 52);
            lobbySeats = UiKit.Text(UiKit.Box("Seats", lobbyRoot, new Vector2(0, 1), new Vector2(420, 260), new Vector2(50, -130)), "", 36, TextAnchor.UpperLeft);
            var right = new Vector2(1, 1);
            UiKit.Text(UiKit.Box("VarLbl", lobbyRoot, right, new Vector2(640, 50), new Vector2(-50, -120)), "Oyun türü", 34, TextAnchor.MiddleLeft, UiKit.Brass);
            var101 = UiKit.Button("V101", lobbyRoot, right, new Vector2(310, 100), new Vector2(-380, -180), "101 Okey", () => ChooseVariant("101"), null, 40);
            varOkey = UiKit.Button("VOkey", lobbyRoot, right, new Vector2(310, 100), new Vector2(-50, -180), "Normal Okey", () => ChooseVariant("okey"), null, 40);
            UiKit.Text(UiKit.Box("BetLbl", lobbyRoot, right, new Vector2(640, 50), new Vector2(-50, -300)), "Bahis (kişi başı)", 30, TextAnchor.MiddleLeft, UiKit.Brass);
            for (int i = 0; i < BetOptions.Length; i++)
            {
                int b = BetOptions[i];
                betBtns.Add(UiKit.Button("Bet" + b, lobbyRoot, right, new Vector2(120, 70), new Vector2(-50 - (BetOptions.Length - 1 - i) * 130, -355), b == 0 ? "Yok" : b + " ₺", () => ChooseBet(b), null, 28));
            }
            UiKit.Text(UiKit.Box("HandLbl", lobbyRoot, right, new Vector2(640, 50), new Vector2(-50, -440)), "El sayısı", 30, TextAnchor.MiddleLeft, UiKit.Brass);
            for (int i = 0; i < HandOptions.Length; i++)
            {
                int h = HandOptions[i];
                handBtns.Add(UiKit.Button("Hands" + h, lobbyRoot, right, new Vector2(120, 70), new Vector2(-50 - (HandOptions.Length - 1 - i) * 130, -495), h + " el", () => ChooseHands(h), null, 28));
            }
            lobbyInfo = UiKit.Text(UiKit.Box("Info", lobbyRoot, new Vector2(0.5f, 0), new Vector2(1100, 110), new Vector2(0, 150)), "", 28);
            startBtn = UiKit.Button("Start", lobbyRoot, new Vector2(1, 0), new Vector2(420, 100), new Vector2(-50, 30), "Botlarla başla", StartWithBots, new Color(0.15f, 0.5f, 0.2f, 1), 38);
            UiKit.Button("Stand", lobbyRoot, new Vector2(0, 0), new Vector2(240, 100), new Vector2(50, 30), "Kalk", Stand, null, 38);

            // board
            boardRoot = UiKit.Rect("Board", safe, Vector2.zero, Vector2.one);
            infoText = UiKit.Text(UiKit.Box("Info", boardRoot, new Vector2(0.5f, 1), new Vector2(1100, 100), new Vector2(0, -10), new Color(0, 0, 0, 0.45f)), "", 32);
            var oppAnchors = new[] { new Vector2(1, 0.62f), new Vector2(0.5f, 1), new Vector2(0, 0.62f) };
            var oppPos = new[] { new Vector2(-30, 0), new Vector2(380, -10), new Vector2(30, 0) };
            for (int k = 0; k < 3; k++)
            {
                var panel = UiKit.Box("Opp" + k, boardRoot, oppAnchors[k], new Vector2(330, 110), oppPos[k], new Color(0, 0, 0, 0.45f));
                oppText[k] = UiKit.Text(panel, "", 28);
                oppPile[k] = TileBox(boardRoot, oppAnchors[k], new Vector2(70, 96), oppPos[k] + (k == 1 ? new Vector2(220, 0) : new Vector2(0, -130)), 44);
                oppPile[k].interactable = false;
                int kk = k;
                if (k < 2) oppPile[k].onClick.AddListener(() => TapPile((Seat + 1 + kk) % 4));
            }
            leftBtn = oppPile[2];
            leftBtn.interactable = true;
            leftBtn.onClick.AddListener(TapLeft);
            var mid = new Vector2(0.5f, 0.62f);
            deckBtn = UiKit.Button("Deck", boardRoot, mid, new Vector2(150, 130), new Vector2(-110, 0), "Deste", TapDeck, UiKit.Felt, 32);
            gostergeBtn = TileBox(boardRoot, mid, new Vector2(80, 110), new Vector2(40, 0), 46);
            gostergeBtn.interactable = false;
            UiKit.Text(UiKit.Box("GLbl", boardRoot, mid, new Vector2(160, 40), new Vector2(40, -80)), "gösterge", 24);
            meldsRoot = UiKit.Box("Melds", boardRoot, new Vector2(0.5f, 0.5f), new Vector2(1100, 170), new Vector2(0, -40));

            // my ıstaka: two rows of slots, tap to select, tap another slot to move
            var rack = UiKit.Box("Rack", boardRoot, new Vector2(0.5f, 0), new Vector2(1620, 270), new Vector2(-100, 10), UiKit.Wood);
            for (int i = 0; i < Rack.Size; i++)
            {
                int row = i / Rack.RowLength, col = i % Rack.RowLength;
                int idx = i;
                slots[i] = TileBox(rack, new Vector2(0, 1), new Vector2(98, 118), new Vector2(15 + col * 106, -10 - row * 128), 56);
                slots[i].onClick.AddListener(() => TapSlot(idx));
            }
            myPileBtn = TileBox(boardRoot, new Vector2(1, 0), new Vector2(80, 110), new Vector2(-20, 300), 46);
            myPileBtn.interactable = false;

            // actions (right column)
            var col0 = new Vector2(1, 0);
            Vector2 P(int n) => new Vector2(-20, 430 + n * 92);
            discardBtn = UiKit.Button("Discard", boardRoot, col0, new Vector2(260, 82), P(0), "Taşı at", Discard, UiKit.Brass, 32);
            finishBtn = UiKit.Button("Finish", boardRoot, col0, new Vector2(260, 82), P(1), "Bitir", Finish, new Color(0.15f, 0.5f, 0.2f, 1), 32);
            openBtn = UiKit.Button("Open", boardRoot, col0, new Vector2(260, 82), P(1), "Elini aç", Open, new Color(0.15f, 0.5f, 0.2f, 1), 28);
            UiKit.Button("Series", boardRoot, col0, new Vector2(125, 70), P(2) + new Vector2(-135, 0), "Seri diz", () => { if (View != null) { Rack.ArrangeSeries(View.okey); Selected = -1; RefreshRack(); } }, null, 24);
            UiKit.Button("Pairs", boardRoot, col0, new Vector2(125, 70), P(2), "Çift diz", () => { if (View != null) { Rack.ArrangePairs(View.okey); Selected = -1; RefreshRack(); } }, null, 24);
            showBtn = UiKit.Button("Show", boardRoot, col0, new Vector2(260, 70), P(3), "Göstergeyi göster", () => Act(OkeyNet.Show()), UiKit.Brass, 24);
            putBackBtn = UiKit.Button("PutBack", boardRoot, col0, new Vector2(260, 70), P(4), "Geri koy", () => Act(OkeyNet.PutBack()), null, 26);
            stealBtn = UiKit.Button("Steal", boardRoot, col0, new Vector2(260, 70), P(5), "Taş çal", ToggleSteal, new Color(0.45f, 0.2f, 0.45f, 1), 24);
            accuseBtn = UiKit.Button("Accuse", boardRoot, new Vector2(0.5f, 0.62f), new Vector2(260, 90), new Vector2(0, 150), "Hile var!", () => { Act(OkeyNet.Accuse()); suspicious = false; }, new Color(0.7f, 0.1f, 0.1f, 1), 34);
            UiKit.Button("Leave", boardRoot, new Vector2(0, 1), new Vector2(160, 70), new Vector2(20, -20), "Kalk", Stand, null, 28);

            resultRoot = UiKit.Box("Result", safe, new Vector2(0.5f, 0.6f), new Vector2(900, 420), Vector2.zero, new Color(0.12f, 0.07f, 0.03f, 0.92f));
            resultText = UiKit.Text(resultRoot, "", 34);

            watchRoot = UiKit.Box("Watching", safe, new Vector2(1, 0.5f), new Vector2(820, 330), new Vector2(-20, 120), new Color(0.12f, 0.07f, 0.03f, 0.88f));
            watchText = UiKit.Text(UiKit.Box("Txt", watchRoot, new Vector2(0.5f, 1), new Vector2(800, 240), new Vector2(0, -5)), "", 24, TextAnchor.UpperLeft, UiKit.Cream);
            UiKit.Button("Unwatch", watchRoot, new Vector2(0.5f, 0), new Vector2(360, 70), new Vector2(0, 10), "Seyretmeyi bırak", Unwatch, null, 28);
            watchRoot.gameObject.SetActive(false);
            replayRoot = UiKit.Box("Replay", safe, new Vector2(0, 1), new Vector2(620, 520), new Vector2(20, -220), new Color(0, 0, 0, 0.7f));
            replayText = UiKit.Text(replayRoot, "", 22, TextAnchor.UpperLeft, UiKit.Cream);
            replayRoot.gameObject.SetActive(false);
            errorText = UiKit.Text(UiKit.Box("Error", safe, new Vector2(0.5f, 1), new Vector2(1200, 80), new Vector2(0, -120), new Color(0.6f, 0.08f, 0.08f, 0.9f)), "", 32);
            errorText.transform.parent.gameObject.SetActive(false);
            lobbyRoot.gameObject.SetActive(false);
            boardRoot.gameObject.SetActive(false);
            resultRoot.gameObject.SetActive(false);
            RefreshRack();
        }
    }
}
