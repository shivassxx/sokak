using System;
using System.Collections.Generic;
using Colyseus;
using GameDevWare.Serialization;
using Sokak.Net.State;
using Sokak.World;
using UnityEngine;
using UnityEngine.UI;

namespace Sokak.UI
{
    /// <summary>Things to do between hands: buy at the market, the simitçi or the vapur çaycısı, carry
    /// and use what you bought, sit on a bench / stool / the sahil ledge, and order from çaycı Rıza.
    /// The server checks reach, money and seats; this only offers what is close.</summary>
    public class ActivityUi : MonoBehaviour
    {
        public const double ShopReach = 2.4, SpotReach = 1.8;

        public struct Item
        {
            public string id, name, use;
            public int price;
            public Item(string id, string name, int price, string use) { this.id = id; this.name = name; this.price = price; this.use = use; }
        }

        /// <summary>SHOP_ITEMS in packages/shared/src/kahve.ts.</summary>
        public static readonly Item[] Items =
        {
            new Item("sigara", "Sigara (paket)", 60, "smoke"),
            new Item("su", "Su", 5, "drink"),
            new Item("gazoz", "Gazoz", 10, "drink"),
            new Item("cekirdek", "Çekirdek", 15, "eat"),
            new Item("cikolata", "Çikolata", 12, "eat"),
            new Item("dondurma", "Dondurma", 20, "eat"),
            new Item("gazete", "Gazete", 8, "read"),
            new Item("simit", "Simit", 7, "eat"),
            new Item("cay", "Çay", 5, "drink"),
            new Item("olta", "Olta", 30, "fish"),
        };

        /// <summary>SHOPS: id, name, items (the vapur's is deck-local, at x −12.6, z 0).</summary>
        public static readonly (string id, string name, string[] items)[] Shops =
        {
            ("market", "Market", new[] { "sigara", "su", "gazoz", "cekirdek", "cikolata", "dondurma", "gazete", "olta" }),
            ("simitci", "Simitçi", new[] { "simit", "cay", "su" }),
            ("vapur", "Vapur çaycısı", new[] { "cay", "simit", "su" }),
        };
        static readonly DeckPos VapurShop = new DeckPos(-12.6, 0);

        /// <summary>MENU: çaycı Rıza's orders.</summary>
        public static readonly (string id, string name, int price)[] Menu =
        {
            ("cay", "Çay", 5), ("oralet", "Oralet", 5), ("kahve", "Türk kahvesi", 12), ("gazoz", "Gazoz", 10),
            ("ayran", "Ayran", 8), ("simit", "Simit", 7), ("tost", "Kaşarlı tost", 15),
        };

        public const string SmokeNote = "Sigara içmek sağlığa zararlıdır. Sadece oyun içi, sanal bir eşyadır.";

        public KahveSession Session;
        WorldData world;
        Button shopBtn, spotBtn, standBtn, useBtn, dropBtn, teaBtn;
        RectTransform shopPanel, menuPanel, holdRoot;
        Text holdText, toast;
        float toastUntil;
        string openShop;
        readonly List<GameObject> shopRows = new List<GameObject>();

        void Start()
        {
            if (Session == null) Session = FindFirstObjectByType<KahveSession>();
            world = WorldData.Load();
            BuildUi();
            Hook();
        }

        async void Hook()
        {
            // the room arrives after the session's join
            while (this != null && Session?.Room == null) await System.Threading.Tasks.Task.Yield();
            if (this == null) return;
            Session.Room.OnMessage<IndexedDictionary<string, object>>("served", OnServed);
            Session.Room.OnMessage<IndexedDictionary<string, object>>("used", OnUsed);
        }

        /// <summary>The last catch toast (tests read it).</summary>
        public string LastCatch { get; private set; }

        /// <summary>Someone used their item: a catch, a simit for the gulls, or a little bubble.</summary>
        void OnUsed(IndexedDictionary<string, object> m)
        {
            if (this == null || Session?.Room == null) return;
            var id = m.TryGetValue("id", out var i) ? i as string : null;
            var item = m.TryGetValue("item", out var it) ? it as string : null;
            var fish = m.TryGetValue("fish", out var f) ? f as string : null;
            var view = Session.ViewOf(id);
            bool mine = id == Session.Room.SessionId;
            KPlayer who = null;
            if (id != null) Session.Room.State.players.TryGetValue(id, out who);
            if (item == "olta")
            {
                var text = fish != null ? Props.CatchToast(fish, mine ? null : who?.name ?? "Biri") : null;
                if (text == null) return; // just a cast: the bobber shows it
                LastCatch = text;
                Toast(text);
                view?.Say(Props.CatchBubble(fish));
                view?.Emote(fish == "ayakkabi" ? "laugh" : "wave");
                return;
            }
            if (view == null) return;
            var pos = view.transform.position;
            if (item == "simit" && (Props.BySea(pos.x, -pos.z) || (who != null && who.aboard)))
            {
                view.Emote("point");
                if (gulls == null) gulls = FindFirstObjectByType<Gulls>();
                if (gulls != null) gulls.Feed(pos + view.transform.forward * 2.5f);
                view.Say("Martılara simit!", 3);
                return;
            }
            var bubble = UseBubble(ItemOf(item)?.use);
            if (bubble != null) view.Say(bubble, 2.5f);
        }

        Gulls gulls;

        public static string UseBubble(string use) => use switch
        {
            "drink" => "Oh be!",
            "eat" => "Mmm!",
            "smoke" => "Fuu...",
            "read" => "Hmm...",
            _ => null,
        };

        KPlayer Me()
        {
            KPlayer me = null;
            Session?.Room?.State?.players?.TryGetValue(Session.Room.SessionId, out me);
            return me;
        }

        void Send(string type, object payload = null)
        {
            if (Session?.Room == null) return;
            _ = payload == null ? Session.Room.Send(type) : Session.Room.Send(type, payload);
        }

        // ------------------------------------------------------------ hooks (tests use them too)
        public void Buy(string shop, string item) => Send("buy", new Dictionary<string, object> { ["shop"] = shop, ["item"] = item });
        public void Use() => Send("use");
        public void Drop() => Send("drop");
        public void SitSpot(int i) => Send("sitSpot", new Dictionary<string, object> { ["spot"] = i });
        public void Stand() => Send("stand");
        /// <summary>to: my id, "table" or "all".</summary>
        public void Order(string item, string to) => Send("order", new Dictionary<string, object> { ["item"] = item, ["to"] = to });

        static double Dist(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

        /// <summary>The shop within reach (null if none): world shops on foot, the vapur çaycısı on the deck.</summary>
        public string NearShop()
        {
            var p = Session?.Predictor;
            if (p == null) return null;
            if (p.Deck is DeckPos d) return Dist(d.x, d.z, VapurShop.x, VapurShop.z) <= ShopReach ? "vapur" : null;
            foreach (var s in world.shops)
                if (Dist(p.Body.x, p.Body.z, s.x, s.z) <= ShopReach) return s.id;
            return null;
        }

        /// <summary>The nearest free sit spot within reach, −1 if none.</summary>
        public int NearSpot()
        {
            var p = Session?.Predictor;
            if (p == null || p.Deck != null) return -1;
            var taken = new HashSet<int>();
            var players = Session.Room?.State?.players;
            players?.ForEach((string _, KPlayer o) => { if (o.spot >= 0) taken.Add(o.spot); });
            int best = -1;
            double bd = SpotReach;
            for (int i = 0; i < world.spots.Length; i++)
            {
                if (taken.Contains(i)) continue;
                var d = Dist(p.Body.x, p.Body.z, world.spots[i].x, world.spots[i].z);
                if (d <= bd) { bd = d; best = i; }
            }
            return best;
        }

        public static string SpotLabel(double h) => h <= 0.35 ? "Tabure" : h >= 0.5 ? "Sahil duvarı" : "Bank";

        public static string SitPrompt(double h) => SpotLabel(h) switch
        {
            "Tabure" => "Tabureye otur",
            "Sahil duvarı" => "Sahil duvarına otur",
            _ => "Banka otur",
        };

        public static string ShopName(string id)
        {
            foreach (var s in Shops) if (s.id == id) return s.name;
            return id;
        }

        public static Item? ItemOf(string id)
        {
            foreach (var i in Items) if (i.id == id) return i;
            return null;
        }

        public static string UseVerb(string use) => use switch
        {
            "smoke" => "Yak",
            "eat" => "Ye",
            "drink" => "İç",
            "read" => "Oku",
            "fish" => "Olta at",
            _ => "Kullan",
        };

        public void Toast(string text)
        {
            toast.text = text;
            toast.transform.parent.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + 3.5f;
        }

        void OnServed(IndexedDictionary<string, object> m)
        {
            if (this == null) return;
            var from = m.TryGetValue("from", out var f) ? f as string : null;
            var item = m.TryGetValue("item", out var it) ? it as string : null;
            var count = m.TryGetValue("to", out var to) && to is System.Collections.IList l ? l.Count : 0;
            var name = "";
            foreach (var x in Menu) if (x.id == item) name = x.name;
            KPlayer who = null;
            if (from != null) Session.Room.State.players.TryGetValue(from, out who);
            var by = from == Session.Room.SessionId ? "Sen" : who?.name ?? "Biri";
            Toast(count > 1 ? $"{by} {count} kişiye {name} ısmarladı!" : $"Çaycı Rıza: {name} geldi! ({by})");
        }

        void Update()
        {
            if (shopBtn == null) return;
            var me = Me();
            bool ready = Session?.Predictor != null && me != null;
            bool busy = me != null && (me.table >= 0 || me.tavla >= 0);
            bool sitting = me != null && me.spot >= 0;
            var shop = ready && !busy && !sitting ? NearShop() : null;
            shopBtn.gameObject.SetActive(shop != null);
            if (shop != null) UiKit.SetLabel(shopBtn, ShopName(shop));
            if (shop == null && openShop != null) CloseShop();
            var spot = ready && !busy && !sitting ? NearSpot() : -1;
            spotBtn.gameObject.SetActive(spot >= 0 && shop == null);
            if (spot >= 0) UiKit.SetLabel(spotBtn, SitPrompt(world.spots[spot].h));
            standBtn.gameObject.SetActive(sitting);
            teaBtn.gameObject.SetActive(ready && !Session.Aboard);
            if (Session != null && Session.Aboard && menuPanel.gameObject.activeSelf) menuPanel.gameObject.SetActive(false);
            var holding = ready && !string.IsNullOrEmpty(me.holding) ? ItemOf(me.holding) : null;
            holdRoot.gameObject.SetActive(holding != null);
            if (holding is Item h)
            {
                var hint = h.id == "olta" ? Props.FishHint(me.fish) : null;
                holdText.text = $"{h.name} ({me.uses})" + (h.id == "sigara" ? "\n" + SmokeNote : "") + (hint != null ? "\n" + hint : "");
                UiKit.SetLabel(useBtn, h.id == "olta" ? Props.FishVerb(me.fish) : UseVerb(h.use));
            }
            if (toast.transform.parent.gameObject.activeSelf && Time.unscaledTime > toastUntil) toast.transform.parent.gameObject.SetActive(false);
        }

        void OpenShop(string id)
        {
            CloseShop();
            openShop = id;
            shopPanel.gameObject.SetActive(true);
            string[] items = Array.Empty<string>();
            foreach (var s in Shops) if (s.id == id) items = s.items;
            for (int i = 0; i < items.Length; i++)
            {
                var it = ItemOf(items[i]).Value;
                var item = it.id;
                var b = UiKit.Button("Item" + item, shopPanel, new Vector2(0.5f, 1), new Vector2(520, 80), new Vector2(0, -100 - i * 90), $"{it.name}  {it.price} ₺", () => Buy(id, item), UiKit.Wood, 32);
                shopRows.Add(b.gameObject);
            }
            shopPanel.sizeDelta = new Vector2(600, 200 + items.Length * 90);
        }

        void CloseShop()
        {
            openShop = null;
            foreach (var r in shopRows) Destroy(r);
            shopRows.Clear();
            shopPanel.gameObject.SetActive(false);
        }

        void BuildUi()
        {
            var canvas = UiKit.Canvas("ActivityCanvas", transform, 8).transform;
            shopBtn = UiKit.Button("Shop", canvas, new Vector2(0.5f, 0), new Vector2(420, 110), new Vector2(0, 220), "Market", () => OpenShop(NearShop()), UiKit.Brass, 38);
            spotBtn = UiKit.Button("Spot", canvas, new Vector2(0.5f, 0), new Vector2(420, 110), new Vector2(0, 220), "Otur", () => SitSpot(NearSpot()), UiKit.Brass, 38);
            standBtn = UiKit.Button("StandUp", canvas, new Vector2(0.5f, 0), new Vector2(300, 110), new Vector2(0, 80), "Kalk", Stand, UiKit.Brass, 38);
            teaBtn = UiKit.Button("Cayci", canvas, new Vector2(1, 1), new Vector2(300, 100), new Vector2(-40, -140), "Çaycı", () => menuPanel.gameObject.SetActive(!menuPanel.gameObject.activeSelf), UiKit.Wood, 34);

            shopPanel = UiKit.Box("ShopPanel", canvas, new Vector2(0.5f, 0.5f), new Vector2(600, 400), Vector2.zero, new Color(0.12f, 0.07f, 0.03f, 0.93f));
            UiKit.Button("Close", shopPanel, new Vector2(0.5f, 0), new Vector2(240, 80), new Vector2(0, 20), "Kapat", CloseShop, null, 32);
            UiKit.Text(UiKit.Box("Title", shopPanel, new Vector2(0.5f, 1), new Vector2(560, 60), new Vector2(0, -15)), "Ne alırsın?", 36, TextAnchor.MiddleCenter, UiKit.Brass);
            shopPanel.gameObject.SetActive(false);

            // çaycı Rıza: for me, my table, or the whole salon
            menuPanel = UiKit.Box("Menu", canvas, new Vector2(1, 1), new Vector2(760, 100 + Menu.Length * 86), new Vector2(-40, -250), new Color(0.12f, 0.07f, 0.03f, 0.93f));
            UiKit.Text(UiKit.Box("Title", menuPanel, new Vector2(0.5f, 1), new Vector2(700, 60), new Vector2(0, -10)), "Çaycı Rıza: ne içersin?", 32, TextAnchor.MiddleCenter, UiKit.Brass);
            for (int i = 0; i < Menu.Length; i++)
            {
                var m = Menu[i];
                var y = -80 - i * 86;
                UiKit.Text(UiKit.Box("N" + m.id, menuPanel, new Vector2(0, 1), new Vector2(300, 76), new Vector2(20, y)), $"{m.name} {m.price} ₺", 28, TextAnchor.MiddleLeft, UiKit.Cream);
                UiKit.Button("Me" + m.id, menuPanel, new Vector2(1, 1), new Vector2(130, 70), new Vector2(-300, y), "Bana", () => Order(m.id, Session.Room.SessionId), UiKit.Wood, 26);
                UiKit.Button("Tb" + m.id, menuPanel, new Vector2(1, 1), new Vector2(130, 70), new Vector2(-160, y), "Masaya", () => Order(m.id, "table"), UiKit.Wood, 26);
                UiKit.Button("All" + m.id, menuPanel, new Vector2(1, 1), new Vector2(130, 70), new Vector2(-20, y), "Herkese", () => Order(m.id, "all"), UiKit.Wood, 26);
            }
            menuPanel.gameObject.SetActive(false);

            // what I am holding
            holdRoot = UiKit.Box("Holding", canvas, new Vector2(1, 0), new Vector2(560, 210), new Vector2(-40, 360), new Color(0, 0, 0, 0.5f));
            holdText = UiKit.Text(UiKit.Box("Txt", holdRoot, new Vector2(0.5f, 1), new Vector2(540, 100), new Vector2(0, -5)), "", 26, TextAnchor.MiddleCenter, UiKit.Cream);
            useBtn = UiKit.Button("Use", holdRoot, new Vector2(0, 0), new Vector2(250, 86), new Vector2(15, 12), "Kullan", Use, UiKit.Brass, 32);
            dropBtn = UiKit.Button("Drop", holdRoot, new Vector2(1, 0), new Vector2(250, 86), new Vector2(-15, 12), "Bırak", Drop, null, 32);
            holdRoot.gameObject.SetActive(false);

            var tb = UiKit.Box("Toast", canvas, new Vector2(0.5f, 1), new Vector2(1000, 70), new Vector2(0, -140), UiKit.Wood);
            toast = UiKit.Text(tb, "", 30, TextAnchor.MiddleCenter, UiKit.Cream);
            tb.gameObject.SetActive(false);
        }
    }
}
