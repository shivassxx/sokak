using System;
using System.Collections.Generic;
using Sokak.Net;

namespace Sokak.World
{
    /// <summary>Pose of another player at the render time (web coordinates).</summary>
    public struct RemotePose
    {
        public double x, y, z, yaw;
        public bool visible;
        /// <summary>riding the vapur: x, z, yaw are deck-local</summary>
        public bool aboard;
        public bool seated;
    }

    /// <summary>Snapshot buffer for other players, drawn DelayMs behind the server and
    /// interpolated between the two snapshots around that time (no extrapolation).</summary>
    public class RemotePlayers
    {
        public const double DelayMs = 100;
        const double KeepMs = 1000;
        const int MissesToLeave = 2;

        class Track
        {
            public readonly List<(double t, RemoteSnap s)> samples = new List<(double, RemoteSnap)>();
            public int misses;
        }

        readonly Dictionary<string, Track> tracks = new Dictionary<string, Track>();
        readonly Dictionary<string, RemotePose> result = new Dictionary<string, RemotePose>();
        readonly HashSet<string> seen = new HashSet<string>();
        readonly List<string> gone = new List<string>();

        public void Push(double serverT, IReadOnlyList<RemoteSnap> players)
        {
            seen.Clear();
            foreach (var p in players)
            {
                seen.Add(p.id);
                if (!tracks.TryGetValue(p.id, out var tr)) tracks[p.id] = tr = new Track();
                tr.misses = 0;
                tr.samples.Add((serverT, p));
                while (tr.samples.Count > 2 && tr.samples[0].t < serverT - KeepMs) tr.samples.RemoveAt(0);
            }
            gone.Clear();
            foreach (var kv in tracks)
                if (!seen.Contains(kv.Key) && ++kv.Value.misses >= MissesToLeave) gone.Add(kv.Key);
            foreach (var id in gone) tracks.Remove(id);
        }

        /// <summary>Poses at server time renderT. The returned dictionary is reused.</summary>
        public IReadOnlyDictionary<string, RemotePose> Sample(double renderT)
        {
            result.Clear();
            foreach (var kv in tracks)
            {
                var s = kv.Value.samples;
                if (s.Count == 0) continue;
                var a = s[0];
                var b = s[0];
                if (renderT >= s[s.Count - 1].t) a = b = s[s.Count - 1];
                else if (renderT > s[0].t)
                    for (int i = 1; i < s.Count; i++)
                        if (s[i].t >= renderT) { a = s[i - 1]; b = s[i]; break; }
                var k = b.t > a.t ? (renderT - a.t) / (b.t - a.t) : 0;
                // a jump between deck and world coordinates is not interpolated
                if (a.s.Aboard != b.s.Aboard) { a = b; k = 0; }
                result[kv.Key] = new RemotePose
                {
                    x = a.s.x + (b.s.x - a.s.x) * k,
                    y = a.s.y + (b.s.y - a.s.y) * k,
                    z = a.s.z + (b.s.z - a.s.z) * k,
                    yaw = a.s.yaw + Wrap(b.s.yaw - a.s.yaw) * k,
                    visible = true,
                    aboard = b.s.Aboard,
                    seated = b.s.Seated,
                };
            }
            return result;
        }

        static double Wrap(double d)
        {
            while (d > Math.PI) d -= 2 * Math.PI;
            while (d < -Math.PI) d += 2 * Math.PI;
            return d;
        }
    }

    /// <summary>Server time estimate from snapshot timestamps (smoothed offset).</summary>
    public class ServerClock
    {
        double offset;
        bool set;

        public void Observe(double serverT, double localMs)
        {
            var o = serverT - localMs;
            if (!set) { offset = o; set = true; }
            else offset += (o - offset) * 0.1;
        }

        public double RenderTime(double localMs) => localMs + offset - RemotePlayers.DelayMs;
        /// <summary>Server epoch ms now (the vapur timeline); null before the first snapshot.</summary>
        public double? Now(double localMs) => set ? localMs + offset : (double?)null;
    }
}
