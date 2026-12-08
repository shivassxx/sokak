using System;
using System.Collections.Generic;

namespace Sokak.World
{
    /// <summary>Line-by-line port of packages/shared/src/physics.ts. Must match it exactly:
    /// the server runs the TS version and the client predicts with this one. Golden traces in
    /// Assets/Tests/Editor/Fixtures (pnpm gen:unity-world) pin the behaviour.</summary>
    public class Body
    {
        public double x, y, z, vy;
        public bool onGround = true;
        public double stamina = 1;
        public bool tired;

        public static Body Create(double x, double z, double y = 0) => new Body { x = x, y = y, z = z };
        public Body Clone() => (Body)MemberwiseClone();
    }

    public struct MoveInput
    {
        /// <summary>world-space desired direction, length ≤ 1</summary>
        public double mx, mz;
        public bool jump, crouch, sprint;
    }

    public struct Aabb
    {
        public double minX, maxX, minY, maxY, minZ, maxZ;
        public bool solid, opaque;
    }

    /// <summary>Solid colliders in a uniform 8 m grid, level spans [-half, half].</summary>
    public class CollisionWorld
    {
        const double Cell = 8;
        readonly int n;
        readonly List<int>[] grid;
        readonly List<int> scratch = new List<int>();
        readonly HashSet<int> seen = new HashSet<int>();
        public readonly Aabb[] Colliders;
        public readonly double Half;

        public CollisionWorld(IReadOnlyList<Aabb> colliders, double half)
        {
            Colliders = new Aabb[colliders.Count];
            for (int i = 0; i < colliders.Count; i++) Colliders[i] = colliders[i];
            Half = half;
            n = (int)Math.Ceiling((half * 2 + 4) / Cell);
            grid = new List<int>[n * n];
            for (int i = 0; i < grid.Length; i++) grid[i] = new List<int>();
            for (int i = 0; i < Colliders.Length; i++)
            {
                var c = Colliders[i];
                if (!c.solid) continue;
                for (int gx = CellOf(c.minX); gx <= CellOf(c.maxX); gx++)
                    for (int gz = CellOf(c.minZ); gz <= CellOf(c.maxZ); gz++) grid[gz * n + gx].Add(i);
            }
        }

        int CellOf(double v) => Math.Min(n - 1, Math.Max(0, (int)Math.Floor((v + Half + 2) / Cell)));

        /// <summary>Indices of solid colliders near the rect, in the same order as the TS Set.
        /// The returned list is reused by the next call.</summary>
        public List<int> SolidsNear(double minX, double maxX, double minZ, double maxZ)
        {
            scratch.Clear();
            seen.Clear();
            for (int gx = CellOf(minX); gx <= CellOf(maxX); gx++)
                for (int gz = CellOf(minZ); gz <= CellOf(maxZ); gz++)
                    foreach (var i in grid[gz * n + gx])
                        if (seen.Add(i)) scratch.Add(i);
            return scratch;
        }
    }

    public static class KPhysics
    {
        public const double PlayerRadius = 0.35;
        public const double PlayerHeight = 1.8;
        public const double StepHeight = 0.5;
        public const double WalkSpeed = 3.4;
        public const double SprintSpeed = 5.6;
        public const double CrouchSpeed = 2.4;
        public const double StaminaDrain = 0.28;
        public const double StaminaRegen = 0.2;
        public const double StaminaRecover = 0.35;
        public const double Gravity = 22;
        public const double JumpSpeed = 7;
        public const double SimDt = 0.05;
        const double Eps = 1e-4;

        static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);

        public static bool IsSprinting(Body body, MoveInput input) =>
            input.sprint && !input.crouch && !body.tired && body.stamina > 0 && Hypot(input.mx, input.mz) > 0.3;

        static bool OverlapsXZ(in Aabb c, double x, double z, double r) =>
            x + r > c.minX && x - r < c.maxX && z + r > c.minZ && z - r < c.maxZ;

        static bool BlocksAt(in Aabb c, double y, double stepAllowance) =>
            c.minY < y + PlayerHeight && c.maxY > y + stepAllowance;

        /// <summary>Highest walkable surface under the footprint that is at most maxTop.</summary>
        public static double GroundHeight(double x, double z, double maxTop, CollisionWorld world)
        {
            double g = 0;
            const double r = PlayerRadius;
            foreach (var i in world.SolidsNear(x - r, x + r, z - r, z + r))
            {
                var c = world.Colliders[i];
                if (c.maxY <= maxTop + 1e-6 && c.maxY > g && OverlapsXZ(c, x, z, r)) g = c.maxY;
            }
            return g;
        }

        /// <summary>Advance a body by one fixed step. Mutates body.</summary>
        public static void StepBody(Body body, MoveInput input, double dt, CollisionWorld world)
        {
            double mx = input.mx, mz = input.mz;
            var len = Hypot(mx, mz);
            if (len > 1) { mx /= len; mz /= len; }
            var sprinting = IsSprinting(body, input);
            if (sprinting)
            {
                body.stamina = Math.Max(0, body.stamina - StaminaDrain * dt);
                if (body.stamina == 0) body.tired = true;
            }
            else
            {
                body.stamina = Math.Min(1, body.stamina + StaminaRegen * dt);
                if (body.tired && body.stamina >= StaminaRecover) body.tired = false;
            }
            var speed = input.crouch ? CrouchSpeed : sprinting ? SprintSpeed : WalkSpeed;
            const double r = PlayerRadius;
            var allowance = body.onGround ? StepHeight : 0.05;

            var dx = mx * speed * dt;
            var dz = mz * speed * dt;
            var near = world.SolidsNear(body.x - r - 1, body.x + r + 1, body.z - r - 1, body.z + r + 1).ToArray();
            var cs = world.Colliders;

            foreach (var i in near)
            {
                var c = cs[i];
                if (!BlocksAt(c, body.y, allowance) || !OverlapsXZ(c, body.x, body.z, r)) continue;
                var toMaxX = c.maxX + r - body.x;
                var toMinX = body.x - (c.minX - r);
                var toMaxZ = c.maxZ + r - body.z;
                var toMinZ = body.z - (c.minZ - r);
                var m = Math.Min(Math.Min(toMaxX, toMinX), Math.Min(toMaxZ, toMinZ));
                if (m == toMaxX) body.x = c.maxX + r + Eps;
                else if (m == toMinX) body.x = c.minX - r - Eps;
                else if (m == toMaxZ) body.z = c.maxZ + r + Eps;
                else body.z = c.minZ - r - Eps;
            }

            if (dx != 0)
            {
                body.x += dx;
                foreach (var i in near)
                {
                    var c = cs[i];
                    if (!BlocksAt(c, body.y, allowance) || !OverlapsXZ(c, body.x, body.z, r)) continue;
                    body.x = dx > 0 ? c.minX - r - Eps : c.maxX + r + Eps;
                }
            }
            if (dz != 0)
            {
                body.z += dz;
                foreach (var i in near)
                {
                    var c = cs[i];
                    if (!BlocksAt(c, body.y, allowance) || !OverlapsXZ(c, body.x, body.z, r)) continue;
                    body.z = dz > 0 ? c.minZ - r - Eps : c.maxZ + r + Eps;
                }
            }
            var lim = world.Half - r;
            body.x = Math.Max(-lim, Math.Min(lim, body.x));
            body.z = Math.Max(-lim, Math.Min(lim, body.z));

            if (input.jump && body.onGround && !input.crouch)
            {
                body.vy = JumpSpeed;
                body.onGround = false;
            }
            body.vy -= Gravity * dt;
            var ny = body.y + body.vy * dt;

            if (body.vy > 0)
            {
                foreach (var i in near)
                {
                    var c = cs[i];
                    if (c.minY >= body.y + PlayerHeight - Eps && ny + PlayerHeight > c.minY && OverlapsXZ(c, body.x, body.z, r))
                    {
                        ny = c.minY - PlayerHeight;
                        body.vy = 0;
                    }
                }
            }

            var ground = GroundHeight(body.x, body.z, body.y + allowance, world);
            if (ny <= ground)
            {
                ny = ground;
                body.vy = 0;
                body.onGround = true;
            }
            else if (body.onGround && body.vy <= 0 && ground >= body.y - StepHeight)
            {
                ny = ground;
                body.vy = 0;
            }
            else body.onGround = false;
            body.y = ny;
        }
    }
}
