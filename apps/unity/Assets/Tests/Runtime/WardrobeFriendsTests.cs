using System.Collections;
using System.Linq;
using Colyseus;
using GameDevWare.Serialization;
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
    public class WardrobeFriendsTests
    {
        const string Local = "ws://127.0.0.1:2567";
        KahveSession session;
        GameObject ui;
        ColyseusRoom<KahveState> other;

        [TearDown]
        public void Cleanup()
        {
            if (ui != null) Object.Destroy(ui);
            if (session != null) Object.Destroy(session.gameObject);
            if (other != null) _ = other.Leave();
            PlayerPrefs.DeleteKey(ServerConfig.Key);
        }

        static IEnumerator Wait(System.Func<bool> ok, float secs, string what)
        {
            float until = Time.realtimeSinceStartup + secs;
            yield return new WaitUntil(() => ok() || Time.realtimeSinceStartup > until);
            Assert.IsTrue(ok(), what);
        }

        static string FreshDevice() => System.Guid.NewGuid().ToString("N");

        IEnumerator Enter(System.Threading.Tasks.Task<ColyseusRoom<KahveState>> join)
        {
            yield return new WaitUntil(() => join.IsCompleted);
            Assert.IsFalse(join.IsFaulted, join.Exception?.ToString());
            KahveSession.PendingRoom = join.Result;
            session = new GameObject("session").AddComponent<KahveSession>();
            yield return Wait(() => session.Predictor != null, 5, "no snapshot");
        }

        KPlayer Me()
        {
            session.Room.State.players.TryGetValue(session.Room.SessionId, out var me);
            return me;
        }

        [UnityTest]
        public IEnumerator BuyWearAndTakeOffAMoustache()
        {
            PlayerPrefs.SetString(ServerConfig.Key, Local);
            // a fresh wallet: START_MONEY, nothing owned
            yield return Enter(KahveConnection.CreateClient(Local).JoinOrCreate<KahveState>(KahveConnection.RoomName, JoinOptionsBuilder.Build("Bıyıklı", FreshDevice(), 0)));
            var w = (ui = new GameObject("wardrobe")).AddComponent<WardrobeUi>();
            w.Session = session;
            var bit = 1 << Accessories.Index("biyik");
            yield return Wait(() => Me() != null, 5, "no state");
            var money = Me().money;
            w.Buy("biyik");
            yield return Wait(() => (Me().accOwned & bit) != 0, 5, "the moustache was not bought");
            Assert.AreEqual(money - 200, Me().money, "paid in play money");
            yield return Wait(() => (Me().acc & bit) != 0, 5, "a bought item goes on");
            yield return Wait(() => session.ViewOf(session.Room.SessionId)?.GetComponentsInChildren<Transform>().Any(t => t.name == "Acc_biyik") == true, 5, "drawn on the player");
            yield return new WaitForSecondsRealtime(0.3f); // the server drops taps closer than 150 ms
            w.Wear("biyik", false);
            yield return Wait(() => (Me().acc & bit) == 0, 5, "taken off");
            Assert.AreNotEqual(0, Me().accOwned & bit, "still owned");
        }

        [UnityTest]
        public IEnumerator AskBeFriendsThenEndIt()
        {
            PlayerPrefs.SetString(ServerConfig.Key, Local);
            yield return Enter(KahveConnection.JoinAsync("Ahbap A"));
            var f = (ui = new GameObject("friends")).AddComponent<FriendsUi>();
            f.Session = session;
            // B joins the same salon by id, from another device
            var bName = "Ahbap" + Random.Range(1000, 10000);
            var joinB = KahveConnection.JoinByIdAsync(session.Room.RoomId, bName, 0, FreshDevice());
            yield return new WaitUntil(() => joinB.IsCompleted);
            Assert.IsFalse(joinB.IsFaulted, joinB.Exception?.ToString());
            other = joinB.Result;
            Assert.AreEqual(session.Room.RoomId, other.RoomId);
            string askedBy = null;
            other.OnMessage<IndexedDictionary<string, object>>("friendReq", m => askedBy = m["from"] as string);
            other.OnMessage<string>("notice", _ => { });
            other.OnMessage<IndexedDictionary<string, object>>("friendUpdate", _ => { });
            yield return Wait(() => session.Room.State.players.TryGetValue(other.SessionId, out var _), 5, "B not in the state");

            f.Ask(other.SessionId);
            yield return Wait(() => askedBy == session.Room.SessionId, 5, "B was not asked");
            _ = other.Send("friendAdd", new System.Collections.Generic.Dictionary<string, object> { ["id"] = session.Room.SessionId });
            yield return Wait(() => f.Current?.friends.Any(x => x.name == bName) == true, 8, "A's list does not show B");
            var b = f.Current.friends.First(x => x.name == bName);
            Assert.AreEqual(session.Room.RoomId, b.roomId, "a friend sees where the other is");
            var row = FriendsUi.Rows(f.Current, new[] { (other.SessionId, bName) }, session.Room.RoomId).First(r => r.kind == FriendsUi.Kind.Friend && r.name == bName);
            Assert.AreEqual("Burada", row.status);

            f.Remove(b.code);
            yield return Wait(() => f.Current != null && f.Current.friends.All(x => x.name != bName), 8, "the friendship did not end");
        }
    }
}
