using System;
using Colyseus;
using Sokak.Net;
using Sokak.Net.State;
using UnityEngine;
using UnityEngine.UI;

namespace Sokak.UI
{
    public enum BootState { Connecting, Joined, Failed }

    /// <summary>M1 boot screen: joins the salon and shows how many people are in the kahve.</summary>
    public class BootScreen : MonoBehaviour
    {
        public const string NameKey = "sokak.name";

        public BootState State { get; private set; }
        public string StatusText { get; private set; } = "";
        public bool RetryVisible => retry != null && retry.gameObject.activeSelf;
        /// <summary>Load the Kahve scene once joined (tests turn it off).</summary>
        public bool EnterWorld = true;
        public const string WorldScene = "Kahve";

        Text status;
        Button retry;
        ColyseusRoom<KahveState> room;

        void Awake() => BuildUi();
        void Start() => Connect();

        public static string PlayerName()
        {
            var n = PlayerPrefs.GetString(NameKey, "");
            return string.IsNullOrWhiteSpace(n) ? "Misafir" + UnityEngine.Random.Range(1000, 10000) : n;
        }

        async void Connect()
        {
            Show(BootState.Connecting, "Bağlanıyor…");
            try
            {
                room = await KahveConnection.JoinAsync(PlayerName());
                if (this == null) { _ = room.Leave(); return; }
                room.OnStateChange += (_, __) => UpdateCount();
                room.OnLeave += code => { if (this != null) Show(BootState.Failed, "Sunucuya bağlanılamadı"); };
                UpdateCount();
                if (EnterWorld)
                {
                    // hand the room to the world; this screen must not leave it on destroy
                    Sokak.World.KahveSession.PendingRoom = room;
                    room = null;
                    UnityEngine.SceneManagement.SceneManager.LoadScene(WorldScene);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("join failed: " + e.Message);
                if (this != null) Show(BootState.Failed, "Sunucuya bağlanılamadı");
            }
        }

        void UpdateCount()
        {
            if (this == null || room == null) return;
            var n = room.State?.players?.Count ?? 0;
            Show(BootState.Joined, $"{Math.Max(n, 1)} kişi kahvede");
        }

        void Show(BootState s, string text)
        {
            State = s;
            StatusText = text;
            if (status != null) status.text = text;
            if (retry != null) retry.gameObject.SetActive(s == BootState.Failed);
        }

        void OnDestroy()
        {
            if (room != null) _ = room.Leave();
        }

        void BuildUi()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            status = MakeText(canvas.transform, font, "Bağlanıyor…", new Vector2(0, 60), 64);

            var b = new GameObject("Retry", typeof(Image), typeof(Button));
            b.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)b.transform;
            rt.sizeDelta = new Vector2(420, 120);
            rt.anchoredPosition = new Vector2(0, -100);
            b.GetComponent<Image>().color = new Color(0.55f, 0.27f, 0.07f);
            retry = b.GetComponent<Button>();
            retry.onClick.AddListener(Connect);
            MakeText(b.transform, font, "Tekrar dene", Vector2.zero, 48).color = Color.white;
            b.SetActive(false);
        }

        static Text MakeText(Transform parent, Font font, string text, Vector2 pos, int size)
        {
            var go = new GameObject("Text", typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.text = text;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(1400, 160);
            rt.anchoredPosition = pos;
            return t;
        }
    }
}
