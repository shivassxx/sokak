using System;
using Sokak.Net.State;
using Sokak.World;
using UnityEngine;
using UnityEngine.UI;

namespace Sokak.UI
{
    /// <summary>The vapur at the Üsküdar iskele: "Vapura bin" at the pier's sea end while it is docked,
    /// "İn" on board when it is back, and a timetable line near the pier and on the deck.</summary>
    public class VapurUi : MonoBehaviour
    {
        /// <summary>The timetable line shows within this distance of the boarding spot.</summary>
        public const double InfoRange = 30;

        public KahveSession Session;
        Button boardBtn, alightBtn;
        Text info;

        void Start()
        {
            if (Session == null) Session = FindFirstObjectByType<KahveSession>();
            BuildUi();
        }

        public void Board() { if (Session?.Room != null) _ = Session.Room.Send("board"); }
        public void Alight() { if (Session?.Room != null) _ = Session.Room.Send("alight"); }

        /// <summary>Close enough to the boarding spot (the server allows BoardReach + 0.6).</summary>
        public bool NearBoard()
        {
            var p = Session?.Predictor;
            if (p == null || Session.Aboard) return false;
            return Dist(p.Body.x, p.Body.z) <= Vapur.BoardReach;
        }

        static double Dist(double x, double z) => Math.Sqrt((x - Vapur.BoardSpot.x) * (x - Vapur.BoardSpot.x) + (z - Vapur.BoardSpot.z) * (z - Vapur.BoardSpot.z));

        bool Busy()
        {
            KPlayer me = null;
            Session?.Room?.State?.players?.TryGetValue(Session.Room.SessionId, out me);
            return me != null && (me.table >= 0 || me.tavla >= 0 || me.spot >= 0);
        }

        public static string Timetable(VapurState v, bool aboard)
        {
            var s = Mathf.CeilToInt((float)v.eta);
            if (v.boardable) return aboard ? $"Vapur iskelede, {s} sn sonra kalkıyor. İnmek için \"İn\"." : $"Vapur iskelede! {s} sn sonra kalkıyor.";
            return aboard ? $"Seferdeyiz. İskeleye {s} sn." : $"Vapur seferde, {s} sn sonra iskelede.";
        }

        void Update()
        {
            if (boardBtn == null) return;
            var v = Session != null ? Session.Boat : default;
            bool aboard = Session != null && Session.Aboard;
            bool ready = Session?.Predictor != null && !Busy();
            boardBtn.gameObject.SetActive(ready && !aboard && v.boardable && NearBoard());
            alightBtn.gameObject.SetActive(ready && aboard && v.boardable);
            bool near = Session?.Predictor != null && (aboard || Dist(Session.Predictor.Body.x, Session.Predictor.Body.z) <= InfoRange);
            info.transform.parent.gameObject.SetActive(ready && near);
            if (near) info.text = Timetable(v, aboard);
        }

        void BuildUi()
        {
            var canvas = UiKit.Canvas("VapurCanvas", transform, 9).transform;
            boardBtn = UiKit.Button("Board", canvas, new Vector2(0.5f, 0), new Vector2(420, 120), new Vector2(0, 80), "Vapura bin", Board, UiKit.Brass, 40);
            alightBtn = UiKit.Button("Alight", canvas, new Vector2(0.5f, 0), new Vector2(420, 120), new Vector2(0, 80), "İn", Alight, UiKit.Brass, 40);
            var box = UiKit.Box("Timetable", canvas, new Vector2(0.5f, 1), new Vector2(900, 70), new Vector2(0, -60), UiKit.Wood);
            info = UiKit.Text(box, "", 30, TextAnchor.MiddleCenter, UiKit.Cream);
            boardBtn.gameObject.SetActive(false);
            alightBtn.gameObject.SetActive(false);
            box.gameObject.SetActive(false);
        }
    }
}
