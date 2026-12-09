using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using Sokak.World;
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
            Characters();
        }

        /// <summary>Four avatars in front of the terrace, each posed by a different animator state.</summary>
        static void Characters()
        {
            if (!CharacterAssets.Present) return;
            var poses = new[] { ("m05", "Move", 0f), ("f01", "Move", 3.4f), ("m14", "Sit", 0f), ("f04", "Wave", 0f) };
            var made = new System.Collections.Generic.List<GameObject>();
            for (int i = 0; i < poses.Length; i++)
            {
                var (id, state, speed) = poses[i];
                var go = Object.Instantiate(Resources.Load<GameObject>($"Characters/{id}"));
                go.transform.SetPositionAndRotation(new Vector3(-6 + i * 1.6f, 0, -6), Quaternion.Euler(0, 180 + (i - 1.5f) * 12, 0));
                var anim = go.GetComponent<Animator>();
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.Rebind();
                anim.SetFloat(Sokak.World.Characters.SpeedParam, speed);
                anim.Play(state, 0, 0.35f);
                anim.Update(0f);
                anim.Update(0.4f);
                made.Add(go);
            }
            Shot("characters", new Vector3(-3.6f, 1.5f, -9.6f), new Vector3(8, 0, 0));
            foreach (var go in made) Object.DestroyImmediate(go);
            // the sahil: an angler with a line out, a friend with a tea
            var angler = PlayerView.Create("Balıkçı", Color.white, false, 3);
            angler.transform.SetPositionAndRotation(WebSpace.ToUnity(2, 0, 32.5), Quaternion.LookRotation(Vector3.back));
            var friend = PlayerView.Create("Çaycı", Color.white, false, 2);
            friend.transform.SetPositionAndRotation(WebSpace.ToUnity(0.6, 0, 31.6), Quaternion.Euler(0, -15, 0));
            foreach (var v in new[] { angler, friend })
            {
                v.Anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                v.Anim.Rebind();
                v.Anim.Update(0.5f);
            }
            angler.SetHolding("olta");
            angler.SetFishing(1);
            angler.DrawLine();
            friend.SetHolding("cay");
            Shot("fishing", WebSpace.ToUnity(-1.5, 2.2, 28), new Vector3(20, 142, 0));
            Shot("tea", WebSpace.ToUnity(0.2, 1.5, 30.3), new Vector3(10, 163, 0));
            Object.DestroyImmediate(angler.gameObject);
            Object.DestroyImmediate(friend.gameObject);
        }

        static void Shot(string name, Vector3 pos, Vector3 euler)
        {
            var go = new GameObject("shotcam", typeof(Camera));
            var cam = go.GetComponent<Camera>();
            cam.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
            cam.fieldOfView = 60;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 600;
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
