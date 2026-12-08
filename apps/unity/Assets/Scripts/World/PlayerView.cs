using UnityEngine;

namespace Sokak.World
{
    /// <summary>M2 placeholder character: a 1.8 m capsule with a nose (facing) and a name plate.
    /// The realistic avatars replace it in M6.</summary>
    public class PlayerView : MonoBehaviour
    {
        public TextMesh Plate { get; private set; }
        Renderer body;

        public static PlayerView Create(string name, Color color, bool local = false)
        {
            var root = new GameObject(local ? "LocalPlayer" : "Player " + name);
            var v = root.AddComponent<PlayerView>();
            var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(0, 0.9f, 0);
            cap.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            v.body = cap.GetComponent<Renderer>();
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(nose.GetComponent<Collider>());
            nose.transform.SetParent(root.transform, false);
            nose.transform.localPosition = new Vector3(0, 1.5f, 0.35f);
            nose.transform.localScale = new Vector3(0.15f, 0.1f, 0.2f);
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
            return v;
        }

        public void SetLook(string name, Color color)
        {
            Plate.text = name;
            if (body != null) body.material.color = color;
        }

        void LateUpdate()
        {
            // name plates face the camera
            var cam = Camera.main;
            if (cam != null && Plate.gameObject.activeSelf) Plate.transform.rotation = cam.transform.rotation;
        }
    }
}
