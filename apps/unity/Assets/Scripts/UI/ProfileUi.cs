using System;
using System.Collections.Generic;
using System.Text;
using Sokak.Net;
using Sokak.Net.State;
using Sokak.World;
using UnityEngine;
using UnityEngine.UI;

namespace Sokak.UI
{
    /// <summary>Profile: play money (with veresiye when it runs out), level and title, matches,
    /// and today's daily missions. Everything comes from the player's schema; money is play money only.</summary>
    public class ProfileUi : MonoBehaviour
    {
        /// <summary>DAILY_MISSIONS in packages/shared/src/kahve.ts.</summary>
        public static readonly (string id, string text, int goal, int reward)[] Missions =
        {
            ("match", "Bir okey ya da tavla maçı bitir", 1, 150),
            ("tea", "Masana çay ısmarla", 1, 40),
            ("fish", "Sahilde bir balık tut", 1, 60),
            ("gulls", "Martılara 3 kez simit at", 3, 40),
        };

        /// <summary>The server gives veresiye only below this much money.</summary>
        public const int CreditBelow = 50;

        public KahveSession Session;
        Button profileBtn, creditBtn;
        RectTransform panel;
        Text body;

        void Start()
        {
            if (Session == null) Session = FindFirstObjectByType<KahveSession>();
            BuildUi();
        }

        /// <summary>levelOf in packages/shared/src/kahve.ts.</summary>
        public static int Level(int played, int won) => 1 + (int)Math.Floor(Math.Sqrt((played * 10 + won * 25) / 40.0));

        public static string Title(int level) =>
            level >= 18 ? "Efsane" : level >= 12 ? "Okey ağası" : level >= 8 ? "Usta" : level >= 5 ? "Kahve müdavimi" :
            level >= 3 ? "Mahalle oyuncusu" : level >= 2 ? "Acemi" : "Çaylak";

        /// <summary>Today in Istanbul (UTC+3): missions reset at local midnight.</summary>
        public static string MissionDay(DateTime utcNow) => utcNow.AddHours(3).ToString("yyyy-MM-dd");

        /// <summary>Progress per mission id from the schema's JSON; empty if it is another day's.</summary>
        public static Dictionary<string, int> Progress(string json, string today)
        {
            var res = new Dictionary<string, int>();
            if (string.IsNullOrEmpty(json) || !(MiniJson.Parse(json) is Dictionary<string, object> d)) return res;
            if (!(d.TryGetValue("day", out var day) && day as string == today)) return res;
            if (d.TryGetValue("progress", out var p) && p is Dictionary<string, object> pd)
                foreach (var kv in pd) if (kv.Value is double x) res[kv.Key] = (int)x;
            return res;
        }

        public static string Describe(KPlayer me, DateTime utcNow)
        {
            var lvl = Level(me.played, me.won);
            var sb = new StringBuilder();
            sb.AppendLine($"{me.name}");
            sb.AppendLine($"Seviye {lvl} · {Title(lvl)}");
            sb.AppendLine($"Para: {me.money} ₺ (oyun parası)");
            sb.AppendLine($"Maç: {me.played} · Kazandığı: {me.won}");
            sb.AppendLine();
            sb.AppendLine("Günlük görevler");
            var prog = Progress(me.missions, MissionDay(utcNow));
            foreach (var m in Missions)
            {
                prog.TryGetValue(m.id, out var n);
                var done = n >= m.goal;
                sb.AppendLine($"{(done ? "[x]" : "[ ]")} {m.text} ({Math.Min(n, m.goal)}/{m.goal}) +{m.reward} ₺");
            }
            return sb.ToString().TrimEnd();
        }

        KPlayer Me()
        {
            KPlayer me = null;
            Session?.Room?.State?.players?.TryGetValue(Session.Room.SessionId, out me);
            return me;
        }

        public void Credit() { if (Session?.Room != null) _ = Session.Room.Send("credit"); }
        public void Toggle() => panel.gameObject.SetActive(!panel.gameObject.activeSelf);

        void Update()
        {
            if (profileBtn == null) return;
            var me = Me();
            profileBtn.gameObject.SetActive(me != null);
            if (me == null) { panel.gameObject.SetActive(false); return; }
            UiKit.SetLabel(profileBtn, $"{me.money} ₺");
            if (!panel.gameObject.activeSelf) return;
            body.text = Describe(me, DateTime.UtcNow);
            creditBtn.gameObject.SetActive(me.money < CreditBelow);
        }

        void BuildUi()
        {
            var canvas = UiKit.Canvas("ProfileCanvas", transform, 12).transform;
            profileBtn = UiKit.Button("Profile", canvas, new Vector2(0, 1), new Vector2(240, 90), new Vector2(300, -120), "Profil", Toggle, UiKit.Brass, 32);
            panel = UiKit.Box("ProfilePanel", canvas, new Vector2(0.5f, 0.5f), new Vector2(900, 640), Vector2.zero, new Color(0.12f, 0.07f, 0.03f, 0.95f));
            body = UiKit.Text(UiKit.Box("Body", panel, new Vector2(0.5f, 1), new Vector2(840, 480), new Vector2(0, -20)), "", 32, TextAnchor.UpperLeft, UiKit.Cream);
            creditBtn = UiKit.Button("Credit", panel, new Vector2(0, 0), new Vector2(340, 80), new Vector2(30, 25), "Veresiye iste", Credit, UiKit.Wood, 30);
            UiKit.Button("Close", panel, new Vector2(1, 0), new Vector2(220, 80), new Vector2(-30, 25), "Kapat", Toggle, null, 30);
            panel.gameObject.SetActive(false);
        }
    }
}
