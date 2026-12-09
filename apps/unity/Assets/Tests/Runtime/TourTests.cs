using System.Collections;
using NUnit.Framework;
using Sokak.Net;
using Sokak.UI;
using Sokak.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace Sokak.Tests.Runtime
{
    /// <summary>Needs the local server (SokakOkey service) on 127.0.0.1:2567.</summary>
    public class TourTests
    {
        const string Local = "ws://127.0.0.1:2567";
        KahveSession session;
        TourUi ui;

        [TearDown]
        public void Cleanup()
        {
            if (ui != null) Object.Destroy(ui.gameObject);
            if (session != null) Object.Destroy(session.gameObject);
            PlayerPrefs.DeleteKey(ServerConfig.Key);
        }

        static IEnumerator Wait(System.Func<bool> ok, float secs, string what)
        {
            float until = Time.realtimeSinceStartup + secs;
            yield return new WaitUntil(() => ok() || Time.realtimeSinceStartup > until);
            Assert.IsTrue(ok(), what);
        }

        [UnityTest]
        public IEnumerator OpenAFreeTourThenLeaveIt()
        {
            PlayerPrefs.SetString(ServerConfig.Key, Local);
            var join = KahveConnection.JoinAsync("Turnuvacı");
            yield return new WaitUntil(() => join.IsCompleted);
            Assert.IsFalse(join.IsFaulted, join.Exception?.ToString());
            KahveSession.PendingRoom = join.Result;
            session = new GameObject("session").AddComponent<KahveSession>();
            ui = new GameObject("tour").AddComponent<TourUi>();
            ui.Session = session;
            yield return Wait(() => session.Predictor != null, 5, "no snapshot");
            var me = session.Room.SessionId;
            ui.OpenTour(0);
            yield return Wait(() => ui.Current.phase == "open", 5, "the turnuva did not open");
            Assert.AreEqual(TourUi.Act.Leave | TourUi.Act.Start, TourUi.Actions(ui.Current, me), "the opener hosts it");
            ui.Leave();
            yield return Wait(() => ui.Current.phase == "idle", 5, "leaving alone closes it");
        }
    }
}
