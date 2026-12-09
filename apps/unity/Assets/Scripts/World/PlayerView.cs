using UnityEngine;

namespace Sokak.World
{
    /// <summary>A player: the realistic avatar (Characters), animated from how fast it moves, whether it
    /// sits and its emotes, with a name plate and a speech bubble. Without imported avatars (tests) it is
    /// a 1.8 m capsule with a nose for facing.</summary>
    public class PlayerView : MonoBehaviour
    {
        /// <summary>URP material in Resources (created by ProjectSetup), so it ships in the player build.</summary>
        public const string MaterialPath = "Materials/Character";
        static Material baseMaterial;

        public TextMesh Plate { get; private set; }
        /// <summary>Speech bubble (quick chat, emotes) above the name plate.</summary>
        public TextMesh Bubble { get; private set; }
        /// <summary>the avatar's animator, null for the capsule</summary>
        public Animator Anim { get; private set; }
        /// <summary>at a table, a tavla board or a bench: the chair pose</summary>
        public bool Seated { get; set; }
        /// <summary>the avatar index it was built with (-1 = the capsule)</summary>
        public int Avatar { get; private set; } = -1;
        Renderer body;
        float bubbleUntil;
        Vector3 lastPos;
        float speed;

        public static PlayerView Create(string name, Color color, bool local = false, int avatar = -1)
        {
            var root = new GameObject(local ? "LocalPlayer" : "Player " + name);
            var v = root.AddComponent<PlayerView>();
            v.Avatar = avatar;
            var prefab = avatar >= 0 ? Characters.Prefab(avatar) : null;
            if (prefab != null)
            {
                var model = Instantiate(prefab, root.transform, false);
                model.name = "Avatar";
                v.Anim = model.GetComponentInChildren<Animator>();
            }
            else v.Capsule();
            var plate = new GameObject("Name", typeof(TextMesh));
            plate.transform.SetParent(root.transform, false);
            plate.transform.localPosition = new Vector3(0, 2.15f, 0);
            v.Plate = plate.GetComponent<TextMesh>();
            v.Plate.anchor = TextAnchor.MiddleCenter;
            v.Plate.alignment = TextAlignment.Center;
            v.Plate.characterSize = 0.06f;
            v.Plate.fontSize = 48;
            v.Plate.color = Color.white;
            v.SetLook(name, color);
            if (local) plate.SetActive(false);
            var bubble = new GameObject("Bubble", typeof(TextMesh));
            bubble.transform.SetParent(root.transform, false);
            bubble.transform.localPosition = new Vector3(0, 2.55f, 0);
            v.Bubble = bubble.GetComponent<TextMesh>();
            v.Bubble.anchor = TextAnchor.MiddleCenter;
            v.Bubble.alignment = TextAlignment.Center;
            v.Bubble.characterSize = 0.07f;
            v.Bubble.fontSize = 48;
            v.Bubble.color = new Color(1f, 0.92f, 0.6f);
            bubble.SetActive(false);
            return v;
        }

        void Capsule()
        {
            var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Gone(cap.GetComponent<Collider>());
            cap.transform.SetParent(transform, false);
            cap.transform.localPosition = new Vector3(0, 0.9f, 0);
            cap.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            body = cap.GetComponent<Renderer>();
            if (baseMaterial == null) baseMaterial = Resources.Load<Material>(MaterialPath);
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Gone(nose.GetComponent<Collider>());
            nose.transform.SetParent(transform, false);
            nose.transform.localPosition = new Vector3(0, 1.5f, 0.35f);
            nose.transform.localScale = new Vector3(0.15f, 0.1f, 0.2f);
            if (baseMaterial != null)
            {
                body.sharedMaterial = baseMaterial;
                nose.GetComponent<Renderer>().sharedMaterial = baseMaterial;
            }
        }

        string holding = "";
        Transform prop, bobber, line;
        byte fishState;
        Vector3 bobberHome;

        /// <summary>What the player holds (KPlayer.holding): a small prop in the right hand.</summary>
        public void SetHolding(string item)
        {
            item ??= "";
            if (item == holding) return;
            holding = item;
            if (prop != null) Gone(prop.gameObject);
            prop = null;
            var spec = Props.PropOf(item);
            if (spec is not Props.Prop p) return;
            var hand = Anim != null && Anim.isHuman ? Anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            prop = Primitive(p.shape, p.size, p.color, "Prop_" + item).transform;
            if (hand != null)
            {
                // into the palm, not the wrist; keep metre sizes whatever the bone's scale
                float k = 1 / Mathf.Max(0.0001f, hand.lossyScale.x);
                prop.SetParent(hand, false);
                prop.localScale = p.size * k;
                prop.localPosition = (new Vector3(0, 0.08f, 0.03f) + p.offset) * k;
            }
            else
            {
                prop.SetParent(transform, false);
                prop.localPosition = new Vector3(0.35f, 1.0f, 0.3f) + p.offset;
            }
            if (item == "olta") prop.localRotation = Quaternion.Euler(60, 0, 0);
        }

        int accMask = 0;
        readonly System.Collections.Generic.List<GameObject> accParts = new System.Collections.Generic.List<GameObject>();

        /// <summary>The worn accessories (KPlayer.acc bitmask): primitives that follow the head, neck,
        /// chest or right hand. Placed in the body's upright frame, then parented to the bone.</summary>
        public void SetAccessories(int mask)
        {
            if (mask == accMask) return;
            accMask = mask;
            foreach (var g in accParts) if (g != null) Gone(g);
            accParts.Clear();
            var human = Anim != null && Anim.isHuman;
            foreach (var a in Accessories.All)
            {
                if (!Accessories.Has(mask, a.id)) continue;
                foreach (var part in Accessories.PartsOf(a.id))
                {
                    var bone = human ? Anim.GetBoneTransform(part.bone) : null;
                    var go = Primitive(part.shape, part.size, part.color, "Acc_" + a.id);
                    var anchor = bone != null ? bone.position : transform.TransformPoint(Accessories.CapsuleBone(part.bone));
                    go.transform.SetPositionAndRotation(anchor + transform.rotation * part.offset, transform.rotation * Quaternion.Euler(part.euler));
                    go.transform.SetParent(bone != null ? bone : transform, true);
                    accParts.Add(go);
                }
            }
        }

        /// <summary>KPlayer.fish: 1 a line in the water (bobber out ahead), 2 a bite (it dips), 0 none.</summary>
        public void SetFishing(byte fish)
        {
            if (fish == fishState) return;
            if (fishState == 0 && fish > 0)
            {
                bobberHome = Props.BobberAt(transform.position, transform.rotation);
                bobber = Primitive(PrimitiveType.Sphere, Vector3.one * 0.14f, new Color(0.95f, 0.25f, 0.15f), "Bobber").transform;
                line = Primitive(PrimitiveType.Cylinder, new Vector3(0.008f, 1, 0.008f), new Color(0.9f, 0.9f, 0.9f), "Line").transform;
            }
            else if (fish == 0)
            {
                if (bobber != null) Gone(bobber.gameObject);
                if (line != null) Gone(line.gameObject);
                bobber = line = null;
            }
            fishState = fish;
        }

        static GameObject Primitive(PrimitiveType t, Vector3 size, Color c, string name)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            Gone(go.GetComponent<Collider>());
            go.transform.localScale = size;
            if (baseMaterial == null) baseMaterial = Resources.Load<Material>(MaterialPath);
            var r = go.GetComponent<Renderer>();
            if (baseMaterial != null) r.sharedMaterial = baseMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", c);
            block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
            return go;
        }

        void OnDestroy()
        {
            if (bobber != null) Gone(bobber.gameObject);
            if (line != null) Gone(line.gameObject);
        }

        /// <summary>Places the bobber and the line (LateUpdate; screenshots call it in edit mode).</summary>
        public void DrawLine()
        {
            // the rod rises from the hand, up and out ahead, whatever the arm's pose
            if (prop != null && holding == "olta" && prop.parent != transform)
            {
                var dir = (transform.forward * 0.75f + Vector3.up * 0.65f).normalized;
                var len = Props.PropOf("olta").Value.size.y; // a cylinder is 2 units tall: half-length = size.y
                prop.position = prop.parent.position + dir * len;
                prop.rotation = Quaternion.FromToRotation(Vector3.up, dir);
            }
            if (bobber == null) return;
            float t = Time.time;
            // a gentle bob while waiting; a bite pulls it under in jerks
            float y = fishState == 2 ? -0.12f - Mathf.Abs(Mathf.Sin(t * 14)) * 0.12f : Mathf.Sin(t * 2.2f) * 0.04f;
            bobber.position = bobberHome + new Vector3(0, y, 0);
            var tip = prop != null && holding == "olta" ? prop.position + prop.up * prop.lossyScale.y : transform.position + new Vector3(0, 1.6f, 0);
            var d = bobber.position - tip;
            line.position = tip + d / 2;
            line.up = d.normalized;
            line.localScale = new Vector3(0.008f, d.magnitude / 2, 0.008f);
        }

        /// <summary>Play an emote (ChatUi.Emotes id) on the avatar.</summary>
        public void Emote(string e)
        {
            var i = Characters.EmoteIndex(e);
            if (Anim == null || i == 0) return;
            Anim.SetInteger(Characters.EmoteParam, i);
            Anim.SetTrigger(Characters.ActTrigger);
        }

        static void Gone(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        public void SetLook(string name, Color color)
        {
            Plate.text = name;
            if (body == null) return;
            // a property block, not a material copy (no leaked instances, works in edit mode)
            var block = new MaterialPropertyBlock();
            body.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            body.SetPropertyBlock(block);
        }

        /// <summary>Show a line over the head for a few seconds.</summary>
        public void Say(string text, float seconds = 4)
        {
            Bubble.text = text;
            Bubble.gameObject.SetActive(true);
            bubbleUntil = Time.time + seconds;
        }

        void LateUpdate()
        {
            if (Anim != null)
            {
                var pos = transform.position;
                speed = Characters.EaseSpeed(speed, Seated ? 0 : Characters.Pace(lastPos, pos, Time.deltaTime), Time.deltaTime);
                lastPos = pos;
                Anim.SetFloat(Characters.SpeedParam, speed);
                Anim.SetBool(Characters.SitParam, Seated);
            }
            DrawLine();
            // name plates face the camera
            var cam = Camera.main;
            if (cam != null && Plate.gameObject.activeSelf) Plate.transform.rotation = cam.transform.rotation;
            if (Bubble.gameObject.activeSelf)
            {
                if (Time.time > bubbleUntil) Bubble.gameObject.SetActive(false);
                else if (cam != null) Bubble.transform.rotation = cam.transform.rotation;
            }
        }
    }
}
