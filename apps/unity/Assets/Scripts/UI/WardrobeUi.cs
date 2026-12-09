using System.Collections.Generic;
using System.Linq;
using Sokak.World;
using UnityEngine;
using UnityEngine.UI;

namespace Sokak.UI
{
    /// <summary>
    /// Dolap: buy accessories with play money (never real money) and put them on or take them off,
    /// as the web's Wardrobe. Owned and worn sets come from the player state (accOwned, acc); the
    /// server checks every purchase and keeps one item per slot.
    /// </summary>
    public class WardrobeUi : MonoBehaviour
    {
        public enum Act { None, Buy, Wear, TakeOff }

        public struct Row
        {
            public string id, name, slot, status;
            public Act act;
        }

        /// <summary>Every item with what can be done with it now.</summary>
        public static IEnumerable<Row> Rows(int owned, int worn, int money)
        {
            foreach (var (slot, title) in Accessories.Slots)
                foreach (var a in Accessories.All.Where(x => x.slot == slot))
                {
                    var r = new Row { id = a.id, name = a.name, slot = title };
                    if (Accessories.Has(worn, a.id)) { r.status = "Üstünde"; r.act = Act.TakeOff; }
                    else if (Accessories.Has(owned, a.id)) { r.status = "Senin"; r.act = Act.Wear; }
                    else if (a.ach != null)
                    {
                        var ach = AchievementsUi.All.FirstOrDefault(x => x.id == a.ach);
                        r.status = (ach.title ?? a.ach) + " başarımıyla";
                    }
                    else if (money < a.price) r.status = Accessories.Money(a.price) + " (paran yetmiyor)";
                    else { r.status = Accessories.Money(a.price); r.act = Act.Buy; }
                    yield return r;
                }
        }

        public KahveSession Session;
        Button openBtn;
        RectTransform panel;
        Text header;
        readonly List<(Text label, Button button)> lines = new List<(Text, Button)>();
        (int, int, int) shown = (-1, -1, -1);

        void Start()
        {
            if (Session == null) Session = FindFirstObjectByType<KahveSession>();
            BuildUi();
        }

        Net.State.KPlayer Me()
        {
            var room = Session?.Room;
            Net.State.KPlayer me = null;
            if (room != null) room.State?.players?.TryGetValue(room.SessionId, out me);
            return me;
        }

        // ---------------------------------------------------------------- intents (buttons + tests)
        public void Buy(string id) => _ = Session?.Room?.Send("accBuy", new Dictionary<string, object> { ["id"] = id });
        public void Wear(string id, bool on) => _ = Session?.Room?.Send("accWear", new Dictionary<string, object> { ["id"] = id, ["on"] = on });

        public void Toggle()
        {
            panel.gameObject.SetActive(!panel.gameObject.activeSelf);
            shown = (-1, -1, -1);
        }

        void Update()
        {
            if (openBtn == null) return;
            var me = Me();
            openBtn.gameObject.SetActive(me != null);
            if (me == null) { panel.gameObject.SetActive(false); return; }
            if (!panel.gameObject.activeSelf) return;
            var now = (me.accOwned, me.acc, me.money);
            if (now == shown) return;
            shown = now;
            header.text = "Dolap      Cebinde: " + Accessories.Money(me.money);
            var rows = Rows(me.accOwned, me.acc, me.money).ToList();
            for (int i = 0; i < lines.Count; i++)
            {
                var (label, button) = lines[i];
                if (i >= rows.Count) { label.gameObject.SetActive(false); button.gameObject.SetActive(false); continue; }
                var r = rows[i];
                label.text = $"{r.name}  ({r.slot})      {r.status}";
                button.gameObject.SetActive(r.act != Act.None);
                button.onClick.RemoveAllListeners();
                var id = r.id;
                switch (r.act)
                {
                    case Act.Buy: UiKit.SetLabel(button, "Al"); button.onClick.AddListener(() => Buy(id)); break;
                    case Act.Wear: UiKit.SetLabel(button, "Tak"); button.onClick.AddListener(() => Wear(id, true)); break;
                    case Act.TakeOff: UiKit.SetLabel(button, "Çıkar"); button.onClick.AddListener(() => Wear(id, false)); break;
                }
                button.GetComponent<Image>().color = r.act == Act.TakeOff ? UiKit.Wood : UiKit.Brass;
            }
        }

        void BuildUi()
        {
            var canvas = UiKit.Canvas("WardrobeCanvas", transform, 12).transform;
            openBtn = UiKit.Button("Wardrobe", canvas, new Vector2(0, 1), new Vector2(240, 90), new Vector2(40, -220), "Dolap", Toggle, UiKit.Brass, 32);
            panel = UiKit.Box("WardrobePanel", canvas, new Vector2(0.5f, 0.5f), new Vector2(1400, 980), Vector2.zero, new Color(0.12f, 0.07f, 0.03f, 0.96f));
            header = UiKit.Text(UiKit.Box("Header", panel, new Vector2(0.5f, 1), new Vector2(1300, 70), new Vector2(0, -15)), "Dolap", 40, TextAnchor.MiddleLeft, UiKit.Brass);
            for (int i = 0; i < Accessories.All.Length; i++)
            {
                var y = -100 - i * 88;
                var label = UiKit.Text(UiKit.Box("Item" + i, panel, new Vector2(0, 1), new Vector2(1000, 76), new Vector2(60, y)), "", 30, TextAnchor.MiddleLeft, UiKit.Cream);
                var button = UiKit.Button("Do" + i, panel, new Vector2(1, 1), new Vector2(220, 76), new Vector2(-50, y), "", () => { }, UiKit.Brass, 30);
                lines.Add((label, button));
            }
            UiKit.Text(UiKit.Box("Hint", panel, new Vector2(0, 0), new Vector2(1000, 80), new Vector2(60, 25)),
                "Oyun parasıyla alınır, gerçek parayla satılmaz. Her yere bir tane takılır.", 24, TextAnchor.MiddleLeft, UiKit.Cream);
            UiKit.Button("Close", panel, new Vector2(1, 0), new Vector2(220, 80), new Vector2(-30, 25), "Kapat", Toggle, null, 30);
            panel.gameObject.SetActive(false);
        }
    }
}
