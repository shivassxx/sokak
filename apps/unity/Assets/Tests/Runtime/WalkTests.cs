using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Colyseus;
using GameDevWare.Serialization;
using NUnit.Framework;
using Sokak.Net;
using Sokak.Net.State;
using Sokak.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace Sokak.Tests.Runtime
{
    /// <summary>Needs the local server (SokakOkey service) on 127.0.0.1:2567.</summary>
    public class WalkTests
    {
        const string Local = "ws://127.0.0.1:2567";
        KahveSession session;
        readonly List<ColyseusRoom<KahveState>> rooms = new List<ColyseusRoom<KahveState>>();

        [TearDown]
        public void Cleanup()
        {
            if (session != null) Object.Destroy(session.gameObject);
            foreach (var r in rooms) _ = r.Leave();
            rooms.Clear();
            PlayerPrefs.DeleteKey(ServerConfig.Key);
        }

        IEnumerator StartWalking(MoveInput input)
        {
            PlayerPrefs.SetString(ServerConfig.Key, Local);
            var join = KahveConnection.JoinAsync("Yürüyen");
            yield return new WaitUntil(() => join.IsCompleted);
            Assert.IsFalse(join.IsFaulted, join.Exception?.ToString());
            KahveSession.PendingRoom = join.Result;
            session = new GameObject("session").AddComponent<KahveSession>();
            session.InputOverride = () => input;
            float until = Time.realtimeSinceStartup + 5;
            yield return new WaitUntil(() => session.Predictor != null || Time.realtimeSinceStartup > until);
            Assert.IsNotNull(session.Predictor, "no snapshot with my body arrived");
        }

        [UnityTest]
        public IEnumerator ServerMovesMeThroughTheDoor()
        {
            // from the spawn just inside the glass front, walk out (web +z) onto the terrace
            yield return StartWalking(new MoveInput { mz = 1 });
            var z0 = session.LastServerMe[2];
            yield return new WaitForSecondsRealtime(1.2f);
            session.InputOverride = () => default;
            yield return new WaitForSecondsRealtime(0.5f);
            var moved = session.LastServerMe[2] - z0;
            Assert.That(moved, Is.InRange(2.5, 4.5), $"server z moved {moved}");
            Assert.Less(session.Predictor.Corrections, 5, "prediction keeps disagreeing with the server");
        }

        [UnityTest]
        public IEnumerator OtherClientSeesMe()
        {
            yield return StartWalking(new MoveInput { mz = 1 });
            var watcher = KahveConnection.CreateClient(Local)
                .JoinById<KahveState>(session.Room.RoomId, JoinOptionsBuilder.Build("Seyirci", "fedcba9876543210fedcba9876543210", 0));
            yield return new WaitUntil(() => watcher.IsCompleted);
            Assert.IsFalse(watcher.IsFaulted, watcher.Exception?.ToString());
            rooms.Add(watcher.Result);
            RemoteSnap? seen = null;
            watcher.Result.OnMessage<IndexedDictionary<string, object>>(Msg.Snapshot, d =>
            {
                foreach (var p in SnapshotParser.Parse(d).players) if (p.id == session.Room.SessionId) seen = p;
            });
            float until = Time.realtimeSinceStartup + 3;
            yield return new WaitUntil(() => (seen.HasValue && seen.Value.z > 0) || Time.realtimeSinceStartup > until);
            Assert.IsTrue(seen.HasValue, "watcher never saw me");
            Assert.Greater(seen.Value.z, 0, "watcher saw me but not moving out of the hall");
        }
    
        [UnityTest]
        public IEnumerator OtherPlayerIsDrawnWithName()
        {
            yield return StartWalking(default);
            var watcher = KahveConnection.CreateClient(Local)
                .JoinById<KahveState>(session.Room.RoomId, JoinOptionsBuilder.Build("Görünen", "0011223344556677889900aabbccddee", 0));
            yield return new WaitUntil(() => watcher.IsCompleted);
            Assert.IsFalse(watcher.IsFaulted, watcher.Exception?.ToString());
            rooms.Add(watcher.Result);
            PlayerView found = null;
            float until = Time.realtimeSinceStartup + 4;
            yield return new WaitUntil(() =>
            {
                found = Object.FindObjectsByType<PlayerView>(FindObjectsSortMode.None).FirstOrDefault(v => v.Plate.text.StartsWith("Görünen"));
                return found != null || Time.realtimeSinceStartup > until;
            });
            Assert.IsNotNull(found, "no view for the other player");
            Assert.IsTrue(found.gameObject.activeSelf);
            // leaving removes the view
            var leave = watcher.Result.Leave();
            rooms.Clear();
            yield return new WaitUntil(() => leave.IsCompleted);
            until = Time.realtimeSinceStartup + 3;
            yield return new WaitUntil(() => found == null || Time.realtimeSinceStartup > until);
            Assert.IsTrue(found == null, "view not removed after leave");
        }
    }
}
