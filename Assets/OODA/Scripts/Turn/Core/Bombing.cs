using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// How a bomb falls, in one place, so the bombsight and the bombs agree. A bomb leaves the bay with the aircraft's own
    /// velocity (its speed, heading and any dive or climb: a dive bomber's bomb goes where its nose points, a level
    /// bomber's is thrown far ahead), then gravity pulls it down and the air holds it back with a drag that grows with
    /// the square of its speed, thinner the higher it is. A 500 lb general purpose bomb falls at about 1,100 ft/s at the
    /// most at sea level (its terminal velocity), so from a B-17's run in it trails a little behind the point a bomb
    /// in a vacuum would hit. There is no wind.
    ///
    /// A stick: the intervalometer lets the bombs go StickGapSec apart. Each is held in the bay until its turn comes,
    /// carried along at the release velocity (the bomber holds its run level and straight for that second), so every
    /// bomb of a stick starts from a state known at the moment of release, and the whole stick can be predicted from it.
    ///
    /// The falling bombs (Strike.bombs) and the prediction (Fall) both step with Step at Battle.StepSec from the same
    /// starting state, so a bomb lands exactly where the bombsight says it will. Pure C#, feet, x east, y north, z up.
    /// </summary>
    public static class Bombing
    {
        /// <summary>The bomb's terminal velocity at sea level, ft/s (an AN-M64 500 lb GP bomb, about).</summary>
        public const double TerminalFps = 1100;
        /// <summary>How far under the aircraft's centre the bomb leaves the bay, ft.</summary>
        public const double BayDropFt = 6;
        /// <summary>The intervalometer: steps between the bombs of a stick (8 steps, 0.16 s: about 50 ft apart at 180 kt).</summary>
        public const int StickGapSteps = 8;
        public static double StickGapSec => StickGapSteps * Battle.StepSec;
        /// <summary>The longest fall followed (from 30,000 ft a bomb takes about 45 s).</summary>
        public const double MaxFallSec = 90;

        /// <summary>A bomb's state as it leaves the bay of an aircraft at pos, flying vel, its lift vector up.</summary>
        public static void Release(Vec3d pos, Vec3d vel, Vec3d up, out Vec3d bombPos, out Vec3d bombVel)
        {
            bombPos = pos - up * BayDropFt;
            bombVel = vel;
        }

        /// <summary>Bomb j of a stick (0 the first out) as it leaves the bay, from the stick's release state.</summary>
        public static Vec3d StickStart(Vec3d pos, Vec3d vel, int j) => pos + vel * (j * StickGapSec);

        /// <summary>The bomb's acceleration, ft/s²: gravity, and drag along its path, growing with the square of the speed.</summary>
        public static Vec3d Accel(Vec3d pos, Vec3d vel)
        {
            double vt2 = TerminalFps * TerminalFps / Math.Max(0.05, Atmosphere.DensityRatio(pos.z));   // thinner air, a faster fall
            double k = Atmosphere.GFtps2 * vel.Length / vt2;
            return new Vec3d(-vel.x * k, -vel.y * k, -Atmosphere.GFtps2 - vel.z * k);
        }

        /// <summary>One step of a falling bomb (Heun's method: the acceleration at both ends of the step, averaged).</summary>
        public static void Step(ref Vec3d pos, ref Vec3d vel, double dt)
        {
            Vec3d a0 = Accel(pos, vel);
            Vec3d p1 = pos + vel * dt, v1 = vel + a0 * dt;
            Vec3d a1 = Accel(p1, v1);
            Vec3d vn = vel + (a0 + a1) * (dt / 2);
            pos = pos + (vel + vn) * (dt / 2);
            vel = vn;
        }

        /// <summary>
        /// One step of a falling bomb over the ground: true when it hit the ground in this step, with where (the point on
        /// the step where it crossed the ground, found by the height over the ground at its two ends) and what share of
        /// the step it flew first (frac).
        /// </summary>
        public static bool Advance(ref Vec3d pos, ref Vec3d vel, Func<double, double, double> groundFt, double dt, out Vec3d impact, out double frac)
        {
            Vec3d p0 = pos;
            Step(ref pos, ref vel, dt);
            double g1 = groundFt(pos.x, pos.y);
            if (pos.z > g1) { impact = default; frac = 1; return false; }
            double h0 = p0.z - groundFt(p0.x, p0.y), h1 = pos.z - g1;
            frac = h0 <= 0 ? 0 : h0 / Math.Max(1e-9, h0 - h1);
            impact = p0 + (pos - p0) * frac;
            impact.z = groundFt(impact.x, impact.y);
            return true;
        }

        /// <summary>
        /// Where a bomb let go at pos with vel lands, and how long it falls (s): the same steps the falling bombs take.
        /// False if it is still falling after MaxFallSec (it never got there: a release far over the sea's edge of the world).
        /// dt: the step (Battle.StepSec, as the bombs fall; a coarser one only for a quick look, which lands a little off).
        /// </summary>
        public static bool Fall(Vec3d pos, Vec3d vel, Func<double, double, double> groundFt, out Vec3d impact, out double sec, double dt = Battle.StepSec)
        {
            int n = (int)(MaxFallSec / dt);
            if (pos.z <= groundFt(pos.x, pos.y)) { impact = pos; sec = 0; return true; }
            for (int s = 0; s < n; s++)
                if (Advance(ref pos, ref vel, groundFt, dt, out impact, out double frac)) { sec = (s + frac) * dt; return true; }
            impact = pos; sec = MaxFallSec;
            return false;
        }

        /// <summary>Where each bomb of a stick of n lands, from the stick's release state (see Release).</summary>
        public static Vec3d[] StickImpacts(Vec3d pos, Vec3d vel, int n, Func<double, double, double> groundFt)
        {
            var at = new Vec3d[Math.Max(0, n)];
            for (int j = 0; j < at.Length; j++) Fall(StickStart(pos, vel, j), vel, groundFt, out at[j], out _);
            return at;
        }

        /// <summary>Flat distance from a to b, ft.</summary>
        public static double Flat(Vec3d a, Vec3d b) { double dx = a.x - b.x, dy = a.y - b.y; return Math.Sqrt(dx * dx + dy * dy); }

        /// <summary>
        /// How a point lies against the target for a run flown along vel: along (ft) how far it falls short of the target
        /// (negative: past it, long), and across (ft) how far right of the line through the target it is (negative: left).
        /// </summary>
        public static void Miss(Vec3d point, Vec3d target, Vec3d vel, out double shortFt, out double rightFt)
        {
            Vec3d d = new Vec3d(vel.x, vel.y, 0);
            d = d.Length < 1e-6 ? new Vec3d(0, 1, 0) : d.Normalized;
            Vec3d r = new Vec3d(d.y, -d.x, 0);
            Vec3d off = new Vec3d(point.x - target.x, point.y - target.y, 0);
            shortFt = -Vec3d.Dot(off, d);
            rightFt = Vec3d.Dot(off, r);
        }
    }

    /// <summary>A bomb in the bay waiting for its moment (wait steps), or falling. owner: the aircraft that dropped it.</summary>
    public class FallingBomb
    {
        public int owner, side;
        public Vec3d pos, vel;
        /// <summary>Steps left in the bay before it falls (the stick's later bombs).</summary>
        public int wait;
        /// <summary>The stick it belongs to (Strike.drops counts them), and its place in it.</summary>
        public int stick, index;
        /// <summary>The trace this turn's playback is recording into, or null (made fresh each turn; never sent).</summary>
        [NonSerialized] public BombTrace trace;
        public FallingBomb Copy() { var c = (FallingBomb)MemberwiseClone(); c.trace = null; return c; }
    }

    /// <summary>One bomb's fall in one turn, for playback: its place at each frame from startFrame, and where it landed if it did.</summary>
    public class BombTrace
    {
        public int owner, startFrame;
        public System.Collections.Generic.List<Vec3d> points = new System.Collections.Generic.List<Vec3d>();
        public bool landed, onTarget;
        public int landFrame = -1;
        public Vec3d impact;
        /// <summary>Battle time it landed.</summary>
        public double landTime;

        /// <summary>Where it is at frame f, or null before it leaves the bay or after it has landed.</summary>
        public Vec3d? At(int f)
        {
            int k = f - startFrame;
            if (k < 0 || k >= points.Count || landed && f >= landFrame) return null;
            return points[k];
        }
    }
}
