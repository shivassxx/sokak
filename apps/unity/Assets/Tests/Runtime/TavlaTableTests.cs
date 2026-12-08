using System.Collections;
using System.Linq;
using NUnit.Framework;
using Sokak.Net;
using Sokak.UI;
using Sokak.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace Sokak.Tests.Runtime
{
    /// <summary>Needs the local server (SokakOkey service) on 127.0.0.1:2567.</summary>
    public class TavlaTableTests
    {
        const string Local = "ws://127.0.0.1:2567";
        KahveSession session;
        TavlaTableUi ui;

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
        public IEnumerator WalkSitRollAndMove()
        {
            PlayerPrefs.SetString(ServerConfig.Key, Local);
            var join = KahveConnection.JoinAsync("Tavlacı");
            yield return new WaitUntil(() => join.IsCompleted);
            Assert.IsFalse(join.IsFaulted, join.Exception?.ToString());
            KahveSession.PendingRoom = join.Result;
            session = new GameObject("session").AddComponent<KahveSession>();
            ui = new GameObject("tavla").AddComponent<TavlaTableUi>();
            ui.Session = session;
            yield return Wait(() => session.Predictor != null, 5, "no snapshot");
            // a tavla table stands 9.5 m east (web +x) of the spawn; step to z −4 first, a planter blocks z −2.6
            float t0 = Time.realtimeSinceStartup;
            session.InputOverride = () => Time.realtimeSinceStartup - t0 < 0.45f ? new MoveInput { mz = -1 } : new MoveInput { mx = 1 };
            yield return Wait(() => ui.NearTable() >= 0, 8, "never reached a tavla table");
            session.InputOverride = () => default;
            yield return new WaitForSecondsRealtime(0.4f);
            ui.Sit(ui.NearTable());
            yield return Wait(() => ui.Table != null, 5, "could not sit at the tavla table");
            ui.ChooseBet(0);
            ui.StartWithBot();
            yield return Wait(() => ui.Table.status == "playing" && ui.View != null, 5, "no game");
            yield return Wait(() => ui.MyTurn, 60, "my turn never came");
            if (ui.View.phase == "roll")
            {
                ui.Roll();
                yield return Wait(() => ui.View.phase == "move" && ui.View.dice.Length > 0, 5, "roll not applied");
            }
            var legal = ui.Legal;
            if (legal.Count > 0)
            {
                var before = string.Join(",", ui.View.pos.board) + ui.View.pos.bar[0] + ui.View.pos.bar[1];
                var m = legal[0];
                ui.Tap(m.from);
                Assert.AreEqual(m.from, ui.Selected);
                ui.Tap(m.to);
                yield return Wait(() => string.Join(",", ui.View.pos.board) + ui.View.pos.bar[0] + ui.View.pos.bar[1] != before, 5, "move not applied");
            }
            ui.Stand();
            yield return Wait(() => ui.TableIndex < 0, 5, "could not stand up");
        }
    }
}
