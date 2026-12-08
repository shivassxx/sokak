using Sokak.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace Sokak.UI
{
    /// <summary>Walking HUD: on-screen joystick (bottom left), sprint button (bottom right) and the
    /// player count, all inside the safe area. Keyboard/mouse in the editor: WASD, Shift, Space,
    /// right-drag to look. Touch-drag on the free screen turns the camera.</summary>
    public class Hud : MonoBehaviour
    {
        public RectTransform SafeArea { get; private set; }
        public RectTransform Joystick { get; private set; }
        public RectTransform SprintButton { get; private set; }
        public Text CountText { get; private set; }
        public KahveSession Session;
        public FollowCamera Cam;

        InputAction move, sprintKey, jump, mouseLook;
        bool sprintHeld;
        Rect lastSafe;

        public static (Vector2 min, Vector2 max) SafeAreaAnchors(Rect safe, Vector2 screen) =>
            (new Vector2(safe.xMin / screen.x, safe.yMin / screen.y), new Vector2(safe.xMax / screen.x, safe.yMax / screen.y));

        void Awake()
        {
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick"); // the on-screen stick drives a virtual gamepad
            sprintKey = new InputAction("Sprint", binding: "<Keyboard>/leftShift");
            jump = new InputAction("Jump", binding: "<Keyboard>/space");
            mouseLook = new InputAction("Look", binding: "<Mouse>/delta");
            if (SafeArea == null) BuildUi();
        }

        void OnEnable() { move.Enable(); sprintKey.Enable(); jump.Enable(); mouseLook.Enable(); }
        void OnDisable() { move.Disable(); sprintKey.Disable(); jump.Disable(); mouseLook.Disable(); }

        void Start()
        {
            if (Session == null) Session = FindFirstObjectByType<KahveSession>();
            if (Cam == null) Cam = FindFirstObjectByType<FollowCamera>();
            if (Session != null) Session.InputSource = ReadMove;
        }

        public MoveInput ReadMove()
        {
            var v = move.ReadValue<Vector2>();
            var (mx, mz) = WebSpace.MoveFromCamera(Cam != null ? Cam.Yaw : 0, v.x, v.y);
            return new MoveInput { mx = mx, mz = mz, sprint = sprintHeld || sprintKey.IsPressed(), jump = jump.IsPressed() };
        }

        void Update()
        {
            if (Screen.safeArea != lastSafe) ApplySafeArea();
            if (Cam != null && Mouse.current != null && Mouse.current.rightButton.isPressed)
            {
                var d = mouseLook.ReadValue<Vector2>();
                Cam.Orbit(d.x * 0.2f, -d.y * 0.2f);
            }
            var players = Session != null && Session.Room != null ? Session.Room.State?.players : null;
            if (players != null) CountText.text = $"{players.Count} kişi kahvede";
        }

        void ApplySafeArea()
        {
            lastSafe = Screen.safeArea;
            var (min, max) = SafeAreaAnchors(lastSafe, new Vector2(Screen.width, Screen.height));
            SafeArea.anchorMin = min;
            SafeArea.anchorMax = max;
        }

        /// <summary>Joystick and sprint only while walking (hidden at a table).</summary>
        public void SetWalking(bool on)
        {
            if (Joystick == null) return;
            Joystick.parent.gameObject.SetActive(on);
            SprintButton.gameObject.SetActive(on);
        }

        public void BuildUi()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasGo = new GameObject("HudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1;

            // free screen behind the controls: drag to look
            var look = Rect("LookArea", canvasGo.transform, Vector2.zero, Vector2.one);
            look.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
            look.gameObject.AddComponent<LookArea>().Hud = this;

            SafeArea = Rect("SafeArea", canvasGo.transform, Vector2.zero, Vector2.one);

            var stickBase = Rect("StickBase", SafeArea, Vector2.zero, Vector2.zero);
            stickBase.pivot = Vector2.zero;
            stickBase.sizeDelta = new Vector2(300, 300);
            stickBase.anchoredPosition = new Vector2(70, 50);
            stickBase.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.18f);
            Joystick = Rect("Stick", stickBase, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            Joystick.sizeDelta = new Vector2(130, 130);
            Joystick.gameObject.AddComponent<Image>().color = new Color(1, 0.85f, 0.65f, 0.75f);
            var stick = Joystick.gameObject.AddComponent<OnScreenStick>();
            stick.controlPath = "<Gamepad>/leftStick";
            stick.movementRange = 110;

            SprintButton = Rect("Sprint", SafeArea, new Vector2(1, 0), new Vector2(1, 0));
            SprintButton.pivot = new Vector2(1, 0);
            SprintButton.sizeDelta = new Vector2(190, 190);
            SprintButton.anchoredPosition = new Vector2(-80, 70);
            SprintButton.gameObject.AddComponent<Image>().color = new Color(0.55f, 0.27f, 0.07f, 0.8f);
            SprintButton.gameObject.AddComponent<HoldButton>().OnHold = held => sprintHeld = held;
            Label(SprintButton, font, "Koş", 44);

            var count = Rect("Count", SafeArea, new Vector2(0, 1), new Vector2(0, 1));
            count.pivot = new Vector2(0, 1);
            count.sizeDelta = new Vector2(700, 80);
            count.anchoredPosition = new Vector2(40, -30);
            CountText = count.gameObject.AddComponent<Text>();
            CountText.font = font;
            CountText.fontSize = 40;
            CountText.color = Color.white;
            CountText.text = "";
        }

        static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static void Label(RectTransform parent, Font font, string text, int size)
        {
            var t = Rect("Label", parent, Vector2.zero, Vector2.one).gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.text = text;
        }

        internal void LookDrag(Vector2 delta)
        {
            if (Cam != null) Cam.Orbit(delta.x * 0.15f, -delta.y * 0.1f);
        }
    }

    /// <summary>Drag anywhere outside the controls to turn the camera.</summary>
    public class LookArea : MonoBehaviour, IDragHandler
    {
        public Hud Hud;
        public void OnDrag(PointerEventData e) => Hud.LookDrag(e.delta);
    }

    /// <summary>A button that reports press and release (hold to sprint).</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public System.Action<bool> OnHold;
        public void OnPointerDown(PointerEventData e) => OnHold?.Invoke(true);
        public void OnPointerUp(PointerEventData e) => OnHold?.Invoke(false);
    }
}
