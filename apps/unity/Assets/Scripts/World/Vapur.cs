using System;
using System.Collections.Generic;

namespace Sokak.World
{
    public struct VapurState
    {
        /// <summary>docked | leaving | cruise | arriving</summary>
        public string phase;
        public double x, y, z, yaw;
        public bool boardable;
        /// <summary>seconds into the cycle (0 = just docked)</summary>
        public double t;
        /// <summary>docked: seconds until it leaves; at sea: seconds until it docks again</summary>
        public double eta;
    }

    public struct DeckPos
    {
        public double x, z;
        public DeckPos(double x, double z) { this.x = x; this.z = z; }
    }

    /// <summary>
    /// C# copy of packages/shared/src/vapur.ts: the vapur's shared timeline (from server epoch ms),
    /// the deck frame (bow +x, starboard +z, web coordinates) and walking on the open upper deck.
    /// </summary>
    public static class Vapur
    {
        public const double DockedS = 30, SailS = 95;
        public const double CycleMs = (DockedS + SailS) * 1000;
        public const double Y = -1.1, DeckY = 4.82, Length = 36, Beam = 8;
        public const double DeckSpeed = 2.6;
        public const double BoardReach = 3.2;
        // PIER in packages/shared/src/kahve.ts: x 32..48, z 22..38
        const double PierX0 = 32, PierX1 = 48, PierZ1 = 38;
        public static readonly DeckPos Dock = new DeckPos((PierX0 + PierX1) / 2, PierZ1 + 5);
        public static readonly DeckPos BoardSpot = new DeckPos(PierX0 - 0.9, 32.6);
        public const double BoardYaw = Math.PI / 2;
        public static readonly DeckPos KizKulesi = new DeckPos(-30, 128);

        static readonly DeckPos[] Route =
        {
            Dock, new DeckPos(80, 43.6), new DeckPos(110, 57), new DeckPos(124, 86), new DeckPos(128, 128),
            new DeckPos(92, 178), new DeckPos(25, 196), new DeckPos(-30, 178), new DeckPos(-76, 158),
            new DeckPos(-84, 112), new DeckPos(-62, 80), new DeckPos(-28, 60), new DeckPos(0, 43.6),
        };
        const int SamplesPerSeg = 48;
        const double Ramp = 0.16;
        static readonly List<(double x, double z, double s)> pts = new List<(double, double, double)>();
        public static readonly double RouteLength;

        static Vapur()
        {
            int n = Route.Length;
            double s = 0;
            for (int i = 0; i < n; i++)
            {
                var p0 = Route[(i - 1 + n) % n]; var p1 = Route[i]; var p2 = Route[(i + 1) % n]; var p3 = Route[(i + 2) % n];
                for (int k = 0; k < SamplesPerSeg; k++)
                {
                    double u = (double)k / SamplesPerSeg, u2 = u * u, u3 = u2 * u;
                    double Cr(double a, double b, double c, double d) => 0.5 * (2 * b + (-a + c) * u + (2 * a - 5 * b + 4 * c - d) * u2 + (-a + 3 * b - 3 * c + d) * u3);
                    double x = Cr(p0.x, p1.x, p2.x, p3.x), z = Cr(p0.z, p1.z, p2.z, p3.z);
                    if (pts.Count > 0) { var pr = pts[pts.Count - 1]; s += Hypot(x - pr.x, z - pr.z); }
                    pts.Add((x, z, s));
                }
            }
            var last = pts[pts.Count - 1];
            pts.Add((Dock.x, Dock.z, s + Hypot(Dock.x - last.x, Dock.z - last.z)));
            RouteLength = pts[pts.Count - 1].s;
        }

        static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);

        static DeckPos PointAt(double s)
        {
            s = Math.Max(0, Math.Min(RouteLength, s));
            int lo = 0, hi = pts.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (pts[mid].s <= s) lo = mid; else hi = mid;
            }
            var a = pts[lo]; var b = pts[hi];
            var k = b.s > a.s ? (s - a.s) / (b.s - a.s) : 0;
            return new DeckPos(a.x + (b.x - a.x) * k, a.z + (b.z - a.z) * k);
        }

        static double Progress(double u)
        {
            double v = 1 / (1 - Ramp);
            if (u <= 0) return 0;
            if (u >= 1) return 1;
            if (u < Ramp) return v * u * u / (2 * Ramp);
            if (u > 1 - Ramp) return 1 - v * (1 - u) * (1 - u) / (2 * Ramp);
            return v * (Ramp / 2 + u - Ramp);
        }

        /// <summary>Where the vapur is at server epoch ms.</summary>
        public static VapurState State(double timeMs)
        {
            var cyc = ((timeMs % CycleMs) + CycleMs) % CycleMs;
            var t = cyc / 1000;
            var y = Y + Math.Sin(timeMs / 1000 * 0.9) * 0.06;
            if (t < DockedS) return new VapurState { phase = "docked", x = Dock.x, y = y, z = Dock.z, yaw = 0, boardable = true, t = t, eta = DockedS - t };
            var u = (t - DockedS) / SailS;
            var s = Progress(u) * RouteLength;
            var a = PointAt(s);
            var f = PointAt(s + 1.5);
            var b = PointAt(s - 1.5);
            double dx = f.x - b.x, dz = f.z - b.z;
            if (Hypot(dx, dz) < 1e-6) { dx = 1; dz = 0; }
            var phase = u < Ramp ? "leaving" : u > 1 - Ramp ? "arriving" : "cruise";
            return new VapurState { phase = phase, x = a.x, y = y, z = a.z, yaw = Math.Atan2(-dz, dx), boardable = false, t = t, eta = DockedS + SailS - t };
        }

        /// <summary>Deck-local point → web world (x, y, z) on the vapur pose v.</summary>
        public static (double x, double y, double z) DeckToWorld(VapurState v, double lx, double lz)
        {
            double c = Math.Cos(v.yaw), s = Math.Sin(v.yaw);
            return (v.x + lx * c + lz * s, v.y + DeckY, v.z - lx * s + lz * c);
        }

        /// <summary>A web world direction into the deck frame of a boat with heading yaw.</summary>
        public static DeckPos WorldDirToDeck(double yaw, double wx, double wz)
        {
            double c = Math.Cos(yaw), s = Math.Sin(yaw);
            return new DeckPos(wx * c - wz * s, wx * s + wz * c);
        }

        static readonly (double x0, double x1, double z0, double z1)[] DeckAreas =
        {
            (-14.3, -10.9, -3.45, 3.45),
            (-11.2, 9.4, 3.15, 3.45),
            (-11.2, 9.4, -3.45, -3.15),
        };

        public static bool OnDeck(double x, double z)
        {
            foreach (var r in DeckAreas)
                if (x >= r.x0 - 1e-6 && x <= r.x1 + 1e-6 && z >= r.z0 - 1e-6 && z <= r.z1 + 1e-6) return true;
            return false;
        }

        public static DeckPos ClampToDeck(double x, double z)
        {
            var best = new DeckPos(x, z);
            double bd = double.PositiveInfinity;
            foreach (var r in DeckAreas)
            {
                double cx = Math.Max(r.x0, Math.Min(r.x1, x)), cz = Math.Max(r.z0, Math.Min(r.z1, z));
                double d = (cx - x) * (cx - x) + (cz - z) * (cz - z);
                if (d < bd) { bd = d; best = new DeckPos(cx, cz); }
            }
            return best;
        }

        /// <summary>One fixed step of walking on the deck; mx, mz already in the deck frame.</summary>
        public static DeckPos StepDeck(DeckPos p, double mx, double mz, double dt)
        {
            var len = Hypot(mx, mz);
            if (len < 0.05) return p;
            var k = DeckSpeed * Math.Min(1, len) / len;
            double nx = p.x + mx * k * dt, nz = p.z + mz * k * dt;
            if (OnDeck(nx, nz)) return new DeckPos(nx, nz);
            var c = ClampToDeck(nx, nz);
            if (Hypot(c.x - p.x, c.z - p.z) <= DeckSpeed * dt + 1e-6) return c;
            return p;
        }
    }
}
