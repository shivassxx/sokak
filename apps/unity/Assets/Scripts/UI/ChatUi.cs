using System;
using System.Collections.Generic;
using GameDevWare.Serialization;
using Sokak.Net.State;
using UnityEngine;
using UnityEngine.UI;

namespace Sokak.UI
{
    /// <summary>Quick chat and emotes (no free text, child-safety rule): preset lines by index into
    /// QUICK_CHAT_OKEY and the four EMOTES; everybody's shows as a bubble over the head.</summary>
    public class ChatUi : MonoBehaviour
    {
        /// <summary>QUICK_CHAT_OKEY in packages/shared/src/kahve.ts, same order (the server checks the index);
        /// the two emoji are left out because the UI font has none.</summary>
        public static readonly string[] Phrases =
        {
            "Çaylar benden!", "Hadi oyna!", "Okey bende!", "Bu el benim!", "Hile var!", "Bir el daha!", "Eyvallah!",
            "Sahile inelim mi?", "Manzaraya bak!", "Rastgele!", "Simit alan var mı?", "Hadi bir çay daha!", "Gooool!",
            "Hakem nerede?!", "Ben olsam onu atmazdım…", "Okey sende mi?", "Bu el bitti sayılır!",
        };

        /// <summary>EMOTES in packages/shared/src/protocol.ts.</summary>
        public static readonly (string id, string label, string bubble)[] Emotes =
        {
            ("wave", "El salla", "*el sallıyor*"),
            ("laugh", "Gül", "Ha ha ha!"),
            ("dance", "Oyna", "*oynuyor*"),
            ("point", "Göster", "*işaret ediyor*"),
        };

        public World.KahveSession Session;
        RectTransform panel;
        /// <summary>The last line heard (tests): "id: text".</summary>
        public string LastHeard { get; private set; }

        void Start()
        {
            if (Session == null) Session = FindFirstObjectByType<World.KahveSession>();
            BuildUi();
            Hook();
        }

        async void Hook()
        {
            while (this != null && Session?.Room == null) await System.Threading.Tasks.Task.Yield();
            if (this == null) return;
            Session.Room.OnMessage<IndexedDictionary<string, object>>("chat", m =>
            {
                var q = Convert.ToInt32(m["q"]);
                if (q >= 0 && q < Phrases.Length) Heard(m["id"] as string, Phrases[q]);
            });
            Session.Room.OnMessage<IndexedDictionary<string, object>>("emote", m =>
            {
                var e = m["e"] as string;
                foreach (var x in Emotes) if (x.id == e) { Heard(m["id"] as string, x.bubble); Session.ViewOf(m["id"] as string)?.Emote(e); }
            });
        }

        void Heard(string id, string text)
        {
            if (this == null || id == null) return;
            LastHeard = id + ": " + text;
            Session.ViewOf(id)?.Say(text);
        }

        public void Say(int q) { if (Session?.Room != null) _ = Session.Room.Send("chat", q); Close(); }
        public void Emote(string e) { if (Session?.Room != null) _ = Session.Room.Send("emote", e); Close(); }
        void Close() { if (panel != null) panel.gameObject.SetActive(false); }

        void BuildUi()
        {
            var canvas = UiKit.Canvas("ChatCanvas", transform, 12).transform;
            UiKit.Button("Chat", canvas, new Vector2(0, 1), new Vector2(240, 90), new Vector2(40, -120), "Sohbet", () => panel.gameObject.SetActive(!panel.gameObject.activeSelf), UiKit.Wood, 32);
            int rows = (Phrases.Length + 1) / 2;
            panel = UiKit.Box("ChatPanel", canvas, new Vector2(0, 1), new Vector2(1040, 120 + (rows + 1) * 74), new Vector2(40, -220), new Color(0.12f, 0.07f, 0.03f, 0.93f));
            for (int i = 0; i < Phrases.Length; i++)
            {
                int q = i;
                UiKit.Button("Q" + i, panel, new Vector2(0, 1), new Vector2(490, 64), new Vector2(20 + (i % 2) * 510, -20 - (i / 2) * 74), Phrases[i], () => Say(q), UiKit.Wood, 28);
            }
            for (int i = 0; i < Emotes.Length; i++)
            {
                var e = Emotes[i].id;
                UiKit.Button("E" + e, panel, new Vector2(0, 1), new Vector2(235, 70), new Vector2(20 + i * 255, -40 - rows * 74), Emotes[i].label, () => Emote(e), UiKit.Brass, 28);
            }
            panel.gameObject.SetActive(false);
        }
    }
}
