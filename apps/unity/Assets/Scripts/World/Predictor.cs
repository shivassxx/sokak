using System;
using System.Collections.Generic;

namespace Sokak.World
{
    /// <summary>
    /// Client-side prediction for the local player, as the web's Game.simStep / reconcile:
    /// one fixed KPhysics step per SimDt, each step's input sent with a sequence number, and
    /// the server's body after the acked input replayed with the still-pending inputs.
    /// </summary>
    public class Predictor
    {
        public const int MaxStepsPerFrame = 10;
        const int MaxPending = 120;

        readonly CollisionWorld world;
        readonly List<(int seq, MoveInput input)> pending = new List<(int, MoveInput)>();
        double acc;
        int seq;

        public Body Body { get; private set; }
        /// <summary>Body before the last step (for render interpolation).</summary>
        public Body Previous { get; private set; }
        /// <summary>Time into the current step, 0..1 (for render interpolation).</summary>
        public double Alpha => acc / KPhysics.SimDt;
        public int Pending => pending.Count;
        public int Corrections { get; private set; }
        /// <summary>Seated: the server holds the body still, so must we (no steps, no inputs).</summary>
        public bool Frozen { get; set; }

        public Predictor(CollisionWorld world, Body start)
        {
            this.world = world;
            Body = start;
            Previous = start.Clone();
        }

        /// <summary>Advances by real time dt; returns the steps to send (at most MaxStepsPerFrame;
        /// after a long hitch the rest of the time is dropped and the server's body wins).</summary>
        public IReadOnlyList<(int seq, MoveInput input)> Advance(double dt, MoveInput input)
        {
            var sent = new List<(int, MoveInput)>();
            if (Frozen) { acc = 0; return sent; }
            acc += dt;
            var steps = (int)Math.Floor(acc / KPhysics.SimDt + 1e-9);
            if (steps > MaxStepsPerFrame) { steps = MaxStepsPerFrame; acc = 0; }
            else acc = Math.Max(0, acc - steps * KPhysics.SimDt);
            for (int i = 0; i < steps; i++)
            {
                Previous = Body.Clone();
                KPhysics.StepBody(Body, input, KPhysics.SimDt, world);
                seq++;
                pending.Add((seq, input));
                if (pending.Count > MaxPending) pending.RemoveAt(0);
                sent.Add((seq, input));
            }
            return sent;
        }

        /// <summary>Server state after input ack: me = [x, y, z, vy, onGround, stamina, tired, ...].</summary>
        public void Reconcile(int ack, double[] me)
        {
            var b = new Body { x = me[0], y = me[1], z = me[2], vy = me[3], onGround = me[4] == 1, stamina = me[5], tired = me[6] == 1 };
            pending.RemoveAll(p => p.seq <= ack);
            foreach (var p in pending) KPhysics.StepBody(b, p.input, KPhysics.SimDt, world);
            var dx = b.x - Body.x; var dy = b.y - Body.y; var dz = b.z - Body.z;
            var err = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            Body.stamina = b.stamina;
            Body.tired = b.tired;
            if (err > 0.001)
            {
                Corrections++;
                // small corrections shift the render-from body too, so the view does not jump
                if (err < 1.5) { Previous.x += dx; Previous.y += dy; Previous.z += dz; }
                else Previous = b.Clone();
                Body = b;
            }
        }

        /// <summary>The server moved us ('tp': sat down, stood up): start over from there.</summary>
        public void Teleport(double x, double y, double z)
        {
            pending.Clear();
            acc = 0;
            Body = Body.Create(x, z, y);
            Previous = Body.Clone();
        }
    }
}
