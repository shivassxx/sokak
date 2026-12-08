using System.Collections;
using System.Linq;
using NUnit.Framework;
using Sokak.Net;
using Sokak.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace Sokak.Tests.Runtime
{
    /// <summary>Needs the local server (SokakOkey service) on 127.0.0.1:2567.</summary>
    public class ServerTests
    {
        [TearDown]
        public void Reset() => PlayerPrefs.DeleteKey(ServerConfig.Key);

        [UnityTest]
        public IEnumerator JoinsLocalSalon()
        {
            PlayerPrefs.SetString(ServerConfig.Key, "ws://127.0.0.1:2567");
            var task = KahveConnection.JoinAsync("Test");
            yield return new WaitUntil(() => task.IsCompleted);
            Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
            var room = task.Result;
            float until = Time.realtimeSinceStartup + 10f;
            yield return new WaitUntil(() =>
                Time.realtimeSinceStartup > until || (room.State.players != null && room.State.players.ContainsKey(room.SessionId)));
            Assert.AreEqual("Test", room.State.players[room.SessionId].name);
            var leave = room.Leave();
            yield return new WaitUntil(() => leave.IsCompleted);
        }

        [UnityTest]
        public IEnumerator BootShowsSalonWhenJoined()
        {
            PlayerPrefs.SetString(ServerConfig.Key, "ws://127.0.0.1:2567");
            var boot = new GameObject("boot").AddComponent<BootScreen>();
            boot.EnterWorld = false;
            float until = Time.realtimeSinceStartup + 10f;
            yield return new WaitUntil(() => Time.realtimeSinceStartup > until || boot.State != BootState.Connecting);
            Assert.AreEqual(BootState.Joined, boot.State, boot.StatusText);
            StringAssert.Contains("kişi kahvede", boot.StatusText);
            Object.Destroy(boot.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BootShowsRetryWhenServerDown()
        {
            PlayerPrefs.SetString(ServerConfig.Key, "ws://127.0.0.1:1");
            var boot = new GameObject("boot").AddComponent<BootScreen>();
            boot.EnterWorld = false;
            float until = Time.realtimeSinceStartup + 10f;
            yield return new WaitUntil(() => Time.realtimeSinceStartup > until || boot.State != BootState.Connecting);
            Assert.AreEqual(BootState.Failed, boot.State);
            Assert.AreEqual("Sunucuya bağlanılamadı", boot.StatusText);
            Assert.IsTrue(boot.RetryVisible);
            Object.Destroy(boot.gameObject);
            yield return null;
        }
    }
}
