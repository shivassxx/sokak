using System.Collections;
using System.IO;
using Colyseus;
using NUnit.Framework;
using Sokak.Net;
using Sokak.Net.State;
using Sokak.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Sokak.Tests.Runtime
{
    /// <summary>Renders the real Kahve scene with a second player nearby to Logs/shots.
    /// Needs the local server and a run WITHOUT -nographics: -testFilter Sokak.Tests.Runtime.ShotTests</summary>
    [Category("Shots")]
    public class ShotTests
    {
        [UnityTest]
        public IEnumerator KahveWithAnotherPlayer()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics device");
            PlayerPrefs.SetString(ServerConfig.Key, "ws://127.0.0.1:2567");
            var join = KahveConnection.JoinAsync("Çağrı");
            yield return new WaitUntil(() => join.IsCompleted);
            Assert.IsFalse(join.IsFaulted, join.Exception?.ToString());
            KahveSession.PendingRoom = join.Result;
            var other = KahveConnection.CreateClient("ws://127.0.0.1:2567")
                .JoinById<KahveState>(join.Result.RoomId, JoinOptionsBuilder.Build("Şükrü", "abcdefabcdefabcdefabcdefabcdef12", 2));
            yield return new WaitUntil(() => other.IsCompleted);
            yield return SceneManager.LoadSceneAsync("Kahve");
            var session = Object.FindFirstObjectByType<KahveSession>();
            yield return new WaitUntil(() => session.Predictor != null);
            // walk out onto the terrace for a second, then stop
            session.InputOverride = () => new MoveInput { mz = 1 };
            yield return new WaitForSecondsRealtime(1.0f);
            session.InputOverride = () => default;
            yield return new WaitForSecondsRealtime(0.6f);
            Directory.CreateDirectory("Logs/shots");
            yield return null;
            Capture("Logs/shots/play-terrace.png");
            var cam = Object.FindFirstObjectByType<FollowCamera>();
            cam.Orbit(180, 0);
            yield return null;
            yield return null;
            Capture("Logs/shots/play-sea.png");
            cam.Orbit(180, 0);
            // dolap: Şükrü buys a kasket and sunglasses (each goes on), I a moustache
            foreach (var id in new[] { "kasket", "gunes" })
            {
                _ = other.Result.Send("accBuy", new System.Collections.Generic.Dictionary<string, object> { ["id"] = id });
                yield return new WaitForSecondsRealtime(0.5f);
                _ = other.Result.Send("accWear", new System.Collections.Generic.Dictionary<string, object> { ["id"] = id, ["on"] = true });
                yield return new WaitForSecondsRealtime(0.5f);
            }
            _ = session.Room.Send("accBuy", new System.Collections.Generic.Dictionary<string, object> { ["id"] = "biyik" });
            yield return new WaitForSecondsRealtime(0.5f);
            _ = session.Room.Send("accWear", new System.Collections.Generic.Dictionary<string, object> { ["id"] = "biyik", ["on"] = true });
            yield return new WaitForSecondsRealtime(1.0f);
            foreach (var (who, file) in new[] { (other.Result.SessionId, "acc-remote"), (session.Room.SessionId, "acc-local") })
            {
                var v = session.ViewOf(who);
                if (v == null) continue;
                cam.transform.position = v.transform.position + v.transform.forward * 1.3f + Vector3.up * 1.75f;
                cam.transform.LookAt(v.transform.position + Vector3.up * 1.55f);
                Capture($"Logs/shots/{file}.png");
            }
            // mid-walk, then sitting at an okey table
            float t0 = Time.realtimeSinceStartup;
            session.InputOverride = () => Time.realtimeSinceStartup - t0 < 0.45f ? new MoveInput { mz = -1 } : new MoveInput { mx = 1 };
            yield return new WaitForSecondsRealtime(0.9f);
            Capture("Logs/shots/play-walk.png");
            // into the hall until an okey table is in reach, then sit
            var okey = Object.FindFirstObjectByType<Sokak.UI.OkeyTableUi>();
            session.InputOverride = () => new MoveInput { mz = -1 };
            float until = Time.realtimeSinceStartup + 8;
            yield return new WaitUntil(() => okey.NearTable() >= 0 || Time.realtimeSinceStartup > until);
            session.InputOverride = () => default;
            Assert.GreaterOrEqual(okey.NearTable(), 0, "never reached an okey table");
            {
                okey.Sit(okey.NearTable());
                yield return new WaitForSecondsRealtime(2.5f);
                Capture("Logs/shots/play-sit.png");
                cam.Orbit(90, 0);
                yield return null;
                yield return null;
                Capture("Logs/shots/play-sit-side.png");
            }
            var leave = other.Result.Leave();
            yield return new WaitUntil(() => leave.IsCompleted);
            PlayerPrefs.DeleteKey(ServerConfig.Key);
        }

        static void Capture(string path)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
        }
    }
}
