using System.Collections;
using NUnit.Framework;
using Sokak.Net;
using Sokak.Net.State;
using Sokak.UI;
using Sokak.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace Sokak.Tests.Runtime
{
    /// <summary>Needs the local server (SokakOkey service) on 127.0.0.1:2567.</summary>
    public class ActivityTests
    {
        const string Local = "ws://127.0.0.1:2567";
        KahveSession session;
        GameObject ui;

        [TearDown]
        public void Cleanup()
        {
            if (ui != null) Object.Destroy(ui);
            if (session != null) Object.Destroy(session.gameObject);
            PlayerPrefs.DeleteKey(ServerConfig.Key);
        }

        static IEnumerator Wait(System.Func<bool> ok, float secs, string what)
        {
            float until = Time.realtimeSinceStartup + secs;
            yield return new WaitUntil(() => ok() || Time.realtimeSinceStartup > until);
            Assert.IsTrue(ok(), what);
        }

        KPlayer Me()
        {
            KPlayer me = null;
            session.Room?.State?.players?.TryGetValue(session.Room.SessionId, out me);
            return me;
        }

        [UnityTest]
        public IEnumerator TeaForMeQuickChatAndEmote()
        {
            PlayerPrefs.SetString(ServerConfig.Key, Local);
            var join = KahveConnection.JoinAsync("Çaysever");
            yield return new WaitUntil(() => join.IsCompleted);
            Assert.IsFalse(join.IsFaulted, join.Exception?.ToString());
            KahveSession.PendingRoom = join.Result;
            session = new GameObject("session").AddComponent<KahveSession>();
            ui = new GameObject("ui");
            var act = ui.AddComponent<ActivityUi>();
            act.Session = session;
            var chat = ui.AddComponent<ChatUi>();
            chat.Session = session;
            yield return Wait(() => session.Predictor != null && Me() != null, 5, "no snapshot");
            yield return new WaitForSecondsRealtime(0.3f);
            var before = Me().money;
            act.Order("cay", session.Room.SessionId);
            yield return Wait(() => Me().money == before - 5, 5, $"çay not paid ({Me().money} vs {before})");
            chat.Say(6);
            yield return Wait(() => chat.LastHeard == session.Room.SessionId + ": Eyvallah!", 5, "quick chat not heard: " + chat.LastHeard);
            yield return Wait(() => session.ViewOf(session.Room.SessionId) != null, 2, "no local view");
            Assert.IsTrue(session.ViewOf(session.Room.SessionId).Bubble.gameObject.activeSelf, "no bubble");
            yield return new WaitForSecondsRealtime(0.8f);
            chat.Emote("wave");
            yield return Wait(() => chat.LastHeard == session.Room.SessionId + ": *el sallıyor*", 5, "emote not heard: " + chat.LastHeard);
        }
    }
}
