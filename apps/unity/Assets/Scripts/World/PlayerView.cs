using UnityEngine;

namespace Sokak.World
{
    /// <summary>M2 placeholder character: a 1.8 m capsule with a nose (facing) and a name plate.
    /// The realistic avatars replace it in M6.</summary>
    public class PlayerView : MonoBehaviour
    {
        /// <summary>URP material in Resources (created by ProjectSetup), so it ships in the player build.</summary>
        public const string MaterialPath = "Materials/Character";
        static Material baseMaterial;

        public TextMesh Plate { get; private set; }
        /// <summary>Speech bubble (quick chat, emotes) above the name plate.</summary>
        public TextMesh Bubble { get; private set; }
        Renderer body;
        float bubbleUntil;

        public static PlayerView Create(string name, Color color, bool local = false)
        {
            var root = new GameObject(local ? "LocalPlayer" : "Player " + name);
            var v = root.AddComponent<PlayerView>();
            var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Gone(cap.GetComponent<Collider>());
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(0, 0.9f, 0);
            cap.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            v.body = cap.GetComponent<Renderer>();
            if (baseMaterial == null) baseMaterial = Resources.Load<Material>(MaterialPath);
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Gone(nose.GetComponent<Collider>());
            nose.transform.SetParent(root.transform, false);
            nose.transform.localPosition = new Vector3(0, 1.5f, 0.35f);
            nose.transform.localScale = new Vector3(0.15f, 0.1f, 0.2f);
            if (baseMaterial != null)
            {
                v.body.sharedMaterial = baseMaterial;
                nose.GetComponent<Renderer>().sharedMaterial = baseMaterial;
            }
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
