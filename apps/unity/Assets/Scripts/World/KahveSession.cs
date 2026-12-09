using System;
using Colyseus;
using GameDevWare.Serialization;
using Sokak.Net;
using Sokak.Net.State;
using Sokak.UI;
using UnityEngine;

namespace Sokak.World
{
    /// <summary>
    /// Runs the walking part of the kahve: owns the room, predicts the local player with KPhysics,
    /// sends one input per SimDt ('i'), reconciles with every snapshot ('s') and obeys teleports ('tp').
    /// Simulation is in web coordinates; WebSpace converts for drawing.
    /// </summary>
    public class KahveSession : MonoBehaviour
    {
        /// <summary>Handed over by the boot screen when it has joined.</summary>
        public static ColyseusRoom<KahveState> PendingRoom;

        public ColyseusRoom<KahveState> Room { get; private set; }
        public Predictor Predictor { get; private set; }
        public double[] LastServerMe { get; private set; }
        public Snapshot LastSnapshot { get; private set; }
        public CollisionWorld World { get; private set; }
        /// <summary>Web-space facing yaw of the local player.</summary>
        public double Facing { get; private set; }
        /// <summary>Tests: a fixed input instead of the HUD.</summary>
        public Func<MoveInput> InputOverride;
        /// <summary>The HUD/camera input (Task 6); null = stand still.</summary>
        public Func<MoveInput> InputSource;
        public event Action<Snapshot> SnapshotReceived;
        /// <summary>The vapur now (server clock).</summary>
        public VapurState Boat { get; private set; } = Vapur.State(0);
        public bool Aboard => Predictor?.Deck != null;
        /// <summary>Server epoch ms now (local clock until the first snapshot).</summary>
        public double ServerNow => clock.Now(NowMs) ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        Transform localView;
        public readonly RemotePlayers Remotes = new RemotePlayers();
        readonly ServerClock clock = new ServerClock();
        readonly System.Collections.Generic.Dictionary<string, PlayerView> views = new System.Collections.Generic.Dictionary<string, PlayerView>();
        readonly System.Collections.Generic.List<string> stale = new System.Collections.Generic.List<string>();
        static double NowMs => Time.realtimeSinceStartupAsDouble * 1000;

        void Awake()
        {
            var w = WorldData.Load();
            World = new CollisionWorld(w.ToColliders(), w.half);
        }

        async void Start()
        {
            Room = PendingRoom;
            PendingRoom = null;
            if (Room == null)
            {
                // scene opened directly (editor): join on our own
                try { Room = await KahveConnection.JoinAsync(BootScreen.PlayerName()); }
                catch (Exception e) { Debug.LogWarning("join failed: " + e.Message); return; }
                if (this == null) { _ = Room.Leave(); return; }
            }
            Room.OnMessage<IndexedDictionary<string, object>>(Msg.Snapshot, OnSnapshot);
            Room.OnMessage<IndexedDictionary<string, object>>(Msg.Teleport, OnTeleport);
        }

        void OnSnapshot(IndexedDictionary<string, object> d)
        {
            if (this == null) return;
            var s = SnapshotParser.Parse(d);
            LastSnapshot = s;
            clock.Observe(s.t, NowMs);
            Remotes.Push(s.t, s.players);
            if (s.me != null)
            {
                LastServerMe = s.me;
                if (Predictor == null) Predictor = new Predictor(World, new Body { x = s.me[0], y = s.me[1], z = s.me[2], vy = s.me[3], onGround = s.me[4] == 1, stamina = s.me[5], tired = s.me[6] == 1 });
                if (s.me.Length > 9)
                {
                    // riding the vapur: [.., deckX, deckZ]
                    Predictor.MirrorBody(s.me);
                    Predictor.ReconcileDeck(s.ack, s.me[8], s.me[9], Facing, Boat.yaw);
                }
                else
                {
                    if (Predictor.Deck != null) Predictor.LeaveDeck();
                    Predictor.Reconcile(s.ack, s.me);
                }
            }
            SnapshotReceived?.Invoke(s);
        }

        void OnTeleport(IndexedDictionary<string, object> d)
        {
            if (this == null || Predictor == null) return;
            Predictor.Teleport(Convert.ToDouble(d["x"]), Convert.ToDouble(d["y"]), Convert.ToDouble(d["z"]));
            Facing = Convert.ToDouble(d["yaw"]);
        }

        /// <summary>Seated at a table, a tavla board or a bench: the server holds the body still.</summary>
        bool Seated()
        {
            var players = Room?.State?.players;
            if (players == null || !players.TryGetValue(Room.SessionId, out var me) || me == null) return false;
            return me.table >= 0 || me.tavla >= 0 || me.spot >= 0;
        }

        void Update()
        {
            Boat = Vapur.State(ServerNow);
            DrawRemotes();
            if (Predictor == null || Room == null) return;
            Predictor.Frozen = Seated();
            var input = InputOverride != null ? InputOverride() : InputSource != null ? InputSource() : default;
            if (Aboard)
            {
                foreach (var (seq, inp) in Predictor.Advance(Time.deltaTime, input, Boat.yaw))
                    _ = Room.Send(Msg.Input, InputMessage.ToDict(seq, inp, Predictor.DeckFacing));
                Facing = Predictor.DeckFacing + Boat.yaw;
            }
            else
            {
                if (Math.Sqrt(input.mx * input.mx + input.mz * input.mz) > 0.1) Facing = WebSpace.FacingOf(input.mx, input.mz);
                foreach (var (seq, inp) in Predictor.Advance(Time.deltaTime, input))
                    _ = Room.Send(Msg.Input, InputMessage.ToDict(seq, inp, Facing));
            }
            DrawLocal();
        }

        /// <summary>The drawn character of a player (the local one too); null if not drawn yet.</summary>
        public PlayerView ViewOf(string id)
        {
            if (Room != null && id == Room.SessionId) return localView != null ? localView.GetComponent<PlayerView>() : null;
            return views.TryGetValue(id, out var v) ? v : null;
        }

        /// <summary>Where the local player is drawn this frame (Unity space).</summary>
        public Vector3 LocalPosition
        {
            get
            {
                var a = Math.Min(1, Predictor.Alpha);
                if (Predictor.Deck is DeckPos d)
                {
                    var pd = Predictor.PrevDeck;
                    var w = Vapur.DeckToWorld(Boat, pd.x + (d.x - pd.x) * a, pd.z + (d.z - pd.z) * a);
                    return WebSpace.ToUnity(w.x, w.y, w.z);
                }
                var p = Predictor.Previous; var b = Predictor.Body;
                return WebSpace.ToUnity(p.x + (b.x - p.x) * a, p.y + (b.y - p.y) * a, p.z + (b.z - p.z) * a);
            }
        }

        void DrawLocal()
        {
            var me = Player(Room?.SessionId);
            if (localView == null)
            {
                // wait for our own state so the avatar is the one we chose
                if (me == null) return;
                localView = PlayerView.Create("Ben", Color.white, true, me.avatar).transform;
            }
            localView.SetPositionAndRotation(LocalPosition, WebSpace.YawToUnity(Facing));
            var lv = localView.GetComponent<PlayerView>();
            lv.Seated = IsSeated(me);
            lv.SetHolding(me.holding);
            lv.SetFishing(me.fish);
            lv.SetAccessories(me.acc);
        }

        void DrawRemotes()
        {
            var poses = Remotes.Sample(clock.RenderTime(NowMs));
            stale.Clear();
            foreach (var id in views.Keys) if (!poses.ContainsKey(id)) stale.Add(id);
            foreach (var id in stale) { Destroy(views[id].gameObject); views.Remove(id); }
            foreach (var kv in poses)
            {
                var kp = Player(kv.Key);
                views.TryGetValue(kv.Key, out var v);
                // a pose can arrive before the player's state (bots filling a table): wait for it,
                // or the avatar and name would be the defaults for good
                if (kp == null) { if (v != null) v.gameObject.SetActive(false); continue; }
                if (v != null && !Matches(v, kp)) { Destroy(v.gameObject); views.Remove(kv.Key); v = null; }
                if (v == null)
                {
                    var (name, color) = Look(kv.Key);
                    views[kv.Key] = v = PlayerView.Create(name, color, false, kp.avatar);
                }
                var p = kv.Value;
                v.Seated = IsSeated(kp);
                v.SetHolding(kp.holding);
                v.SetFishing(kp.fish);
                v.SetAccessories(kp.acc);
                v.gameObject.SetActive(p.visible);
                if (p.aboard)
                {
                    var w = Vapur.DeckToWorld(Boat, p.x, p.z);
                    v.transform.SetPositionAndRotation(WebSpace.ToUnity(w.x, w.y, w.z), WebSpace.YawToUnity(p.yaw + Boat.yaw));
                }
                else v.transform.SetPositionAndRotation(WebSpace.ToUnity(p.x, p.y, p.z), WebSpace.YawToUnity(p.yaw));
            }
        }

        KPlayer Player(string id)
        {
            KPlayer kp = null;
            if (id != null) Room?.State?.players?.TryGetValue(id, out kp);
            return kp;
        }

        /// <summary>In a chair: at an okey table, a tavla board or a bench/stool spot.</summary>
        public static bool IsSeated(KPlayer kp) => kp != null && (kp.seat >= 0 || kp.tavla >= 0 || kp.spot >= 0);

        /// <summary>A drawn player still shows the avatar and name it has in the state.</summary>
        public static bool Matches(PlayerView v, KPlayer kp) => v.Avatar == kp.avatar && v.Plate.text == Label(kp);

        static string Label(KPlayer kp) => kp.isBot ? kp.name + " (bot)" : kp.name;

        (string, Color) Look(string id)
        {
            KPlayer kp = null;
            Room?.State?.players?.TryGetValue(id, out kp);
            if (kp == null) return ("…", Color.gray);
            var c = ColorUtility.TryParseHtmlString(kp.color, out var col) ? col : Color.gray;
            return (Label(kp), c);
        }

        void OnDestroy()
        {
            foreach (var v in views.Values) if (v != null) Destroy(v.gameObject);
            if (localView != null) Destroy(localView.gameObject);
            if (Room != null) _ = Room.Leave();
        }
    }
}
