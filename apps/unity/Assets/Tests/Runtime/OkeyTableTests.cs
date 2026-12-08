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
    /// <summary>Needs the local server (SokakOkey service) on 127.0.0.1:2567 with the table variant.</summary>
    public class OkeyTableTests
    {
        const string Local = "ws://127.0.0.1:2567";
        KahveSession session;
        OkeyTableUi ui;

        [TearDown]
        public void Cleanup()
        {
            if (ui != null) Object.Destroy(ui.gameObject);
            if (session != null) Object.Destroy(session.gameObject);
            PlayerPrefs.DeleteKey(ServerConfig.Key);
        }

        IEnumerator Seated(string name)
        {
            PlayerPrefs.SetString(ServerConfig.Key, Local);
            var join = KahveConnection.JoinAsync(name);
            yield return new WaitUntil(() => join.IsCompleted);
            Assert.IsFalse(join.IsFaulted, join.Exception?.ToString());
            KahveSession.PendingRoom = join.Result;
            session = new GameObject("session").AddComponent<KahveSession>();
            ui = new GameObject("okey").AddComponent<OkeyTableUi>();
            ui.Session = session;
            yield return Wait(() => session.Predictor != null, 5, "no snapshot");
            ui.QuickSeat();
            yield return Wait(() => ui.TableIndex >= 0 && ui.Table != null, 5, "quick seat did not seat me");
            Assert.AreEqual("open", ui.Table.status);
            Assert.AreEqual(session.Room.SessionId, ui.Table.hostId, "the first person at a table is its host");
        }

        static IEnumerator Wait(System.Func<bool> ok, float secs, string what)
        {
            float until = Time.realtimeSinceStartup + secs;
            yield return new WaitUntil(() => ok() || Time.realtimeSinceStartup > until);
            Assert.IsTrue(ok(), what);
        }

        [UnityTest]
        public IEnumerator NormalOkeyIsChosenDealtAndPlayed()
        {
            yield return Seated("Okeyci");
            ui.ChooseBet(0);
            ui.ChooseVariant("okey");
            yield return Wait(() => ui.Table.variant == "okey", 3, "variant not set");
            ui.StartWithBots();
            yield return Wait(() => ui.Table.status == "playing" && ui.View != null && ui.Hand.Count >= 14, 5, "no deal");
            Assert.IsTrue(ui.View.Normal);
            Assert.That(ui.View.handCounts.Sum(), Is.InRange(56, 57));
            CollectionAssert.AreEquivalent(ui.Hand, ui.Rack.Tiles.ToList(), "the rack shows exactly my hand");
            // play one turn through the UI: draw (unless dealer), pick a tile, discard it
            yield return Wait(() => ui.MyTurn, 60, "my turn never came");
            if (ui.DrawPhase)
            {
                ui.TapDeck();
                yield return Wait(() => ui.PlayPhase && ui.Hand.Count == 15, 5, "draw did not arrive");
            }
            var tile = ui.Hand.First(t => !Sokak.Okey.OkeyRules.IsJoker(t, ui.View.okey));
            ui.TapSlot(ui.Rack.IndexOf(tile));
            Assert.AreEqual(ui.Rack.IndexOf(tile), ui.Selected);
            ui.Discard();
            yield return Wait(() => ui.Hand.Count == 14 && !ui.Hand.Contains(tile), 5, "discard was not applied");
            yield return Wait(() => ui.View.TopDiscard(ui.Seat) == tile || ui.View.turnsDone[ui.Seat] > 1, 5, "the table view does not show my discard");
            ui.Stand();
            yield return Wait(() => ui.TableIndex < 0, 5, "could not stand up");
        }

        [UnityTest]
        public IEnumerator A101TableDeals21And22()
        {
            yield return Seated("Yüzbirci");
            ui.ChooseBet(0);
            ui.ChooseVariant("101");
            yield return Wait(() => ui.Table.variant == "101", 3, "variant not set");
            ui.StartWithBots();
            yield return Wait(() => ui.Table.status == "playing" && ui.View != null && ui.Hand.Count >= 21, 5, "no deal");
            Assert.IsFalse(ui.View.Normal);
            Assert.That(ui.View.handCounts.Sum(), Is.InRange(84, 85));
            ui.Stand();
            yield return Wait(() => ui.TableIndex < 0, 5, "could not stand up");
        }
    }
}
