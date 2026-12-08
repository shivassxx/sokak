using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Sokak.Editor
{
    /// <summary>Batchmode screenshots for checking scenes without a display.
    /// Unity -batchmode -quit -executeMethod Sokak.Editor.Shots.Capture (no -nographics).</summary>
    public static class Shots
    {
        public static void Capture()
        {
            EditorSceneManager.OpenScene(ProjectSetup.KahveScene);
            Directory.CreateDirectory("Logs/shots");
            Shot("overview", new Vector3(-10, 55, -30), new Vector3(55, 20, 0));
            Shot("spawn", new Vector3(-3, 2.2f, -7), new Vector3(8, 0, 0));
            Shot("sahil", new Vector3(-3, 3, 14), new Vector3(10, 0, 0));
            Shot("hall", new Vector3(10, 3, -3), new Vector3(15, 225, 0));
        }

        static void Shot(string name, Vector3 pos, Vector3 euler)
        {
            var go = new GameObject("shotcam", typeof(Camera));
            var cam = go.GetComponent<Camera>();
            cam.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
            cam.fieldOfView = 60;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.98f, 0.7f, 0.5f);
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes($"Logs/shots/{name}.png", tex.EncodeToPNG());
            RenderTexture.active = null;
            Object.DestroyImmediate(go);
        }
    }
}
