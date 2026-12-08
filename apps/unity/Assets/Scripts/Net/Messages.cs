using System;
using System.Collections;
using System.Collections.Generic;
using Sokak.World;

namespace Sokak.Net
{
    /// <summary>Message type names from packages/shared/src/protocol.ts (MSG).</summary>
    public static class Msg
    {
        public const string Input = "i";
        public const string Snapshot = "s";
        public const string Teleport = "tp";
    }

    /// <summary>One other player from a snapshot: [id, x, y, z, yaw, flags] in web coordinates.</summary>
    public struct RemoteSnap
    {
        public string id;
        public double x, y, z, yaw;
        public int flags;
        public bool Seated => (flags & 4) != 0;
        /// <summary>Riding the vapur: x, z, yaw are deck-local.</summary>
        public bool Aboard => (flags & 8) != 0;
    }

    public class Snapshot
    {
        public double t;
        public int ack;
        /// <summary>x, y, z, vy, onGround, stamina, tired, -1, [deckX, deckZ]; null if absent.</summary>
        public double[] me;
        public RemoteSnap[] players;
    }

    public static class SnapshotParser
    {
        static double D(object o) => Convert.ToDouble(o);

        public static Snapshot Parse(IDictionary<string, object> d)
        {
            var s = new Snapshot { t = D(d["t"]), ack = (int)D(d["a"]) };
            if (d.TryGetValue("me", out var me) && me is IList ml)
            {
                s.me = new double[ml.Count];
                for (int i = 0; i < ml.Count; i++) s.me[i] = D(ml[i]);
            }
            var list = d.TryGetValue("p", out var p) && p is IList pl ? pl : Array.Empty<object>();
            s.players = new RemoteSnap[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var a = (IList)list[i];
                s.players[i] = new RemoteSnap { id = (string)a[0], x = D(a[1]), y = D(a[2]), z = D(a[3]), yaw = D(a[4]), flags = (int)D(a[5]) };
            }
            return s;
        }
    }

    public static class InputMessage
    {
        /// <summary>InputMsg {s, mx, mz, j, c, y, r}: one per simulation step.</summary>
        public static Dictionary<string, object> ToDict(int seq, MoveInput i, double yaw) => new Dictionary<string, object>
        {
            ["s"] = seq,
            ["mx"] = i.mx,
            ["mz"] = i.mz,
            ["j"] = i.jump ? 1 : 0,
            ["c"] = i.crouch ? 1 : 0,
            ["y"] = yaw,
            ["r"] = i.sprint ? 1 : 0,
        };
    }
}
