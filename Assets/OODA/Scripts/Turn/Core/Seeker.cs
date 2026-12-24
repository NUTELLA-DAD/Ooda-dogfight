using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The heat-seeker's eye when the pilot fires it by hand (the Cloud Duel; Battle.manualSeekers). There is no auto
    /// launch: the missile leaves at the moment the plan says (TurnPlan.missileAt). Before that the seeker locks (Watch,
    /// Battle.TrackIrLocks): an enemy held in its cone for LockSec with a strong enough signal, and a missile fired locked
    /// goes for it. Fired without a lock, it takes whatever looks hottest inside the cone at that moment (Acquire), and
    /// with nothing hot enough there it flies on dumb. The HUD shows the lock (Turn/TurnBattle.IrLock.cs).
    ///
    /// What the seeker sees: every other aircraft's engine heat (Heat.Of, so mostly from astern), and every burning flare.
    /// A cloud between the seeker and a heat source hides it (Battle.CloudBetween). Point it near the sun and the sun
    /// swamps everything: the missile chases the sun and is wasted. How strong a source looks is its signal: its heat over
    /// the square of its range in units of Missile.MaxRangeFt (an inverse-square sensor), so a piston engine at full
    /// throttle from dead astern shows 1 at 9,000 ft and 4 at 4,500 ft. Unlike the auto launch there is no rule against a
    /// head-on shot: from ahead an engine shows only a quarter of its heat, so the seeker has to be inside about 4,500 ft
    /// to take it, and the IR view shows it dim. A signal under MinSignal is too faint to take.
    ///
    /// Once on its way, a missile fired by hand keeps its target only while it can see it: a cloud between it and the
    /// target breaks it for good (MissileLoss.Cloud). Flares and the seeker's gimbal work as for any heat-seeker.
    /// The numbers are estimates to tune by feel.
    /// </summary>
    public static class Seeker
    {
        /// <summary>
        /// The seeker's cone, degrees either side of the nose at launch. Much tighter than the auto launch's 30 degree
        /// cone (Missile.LockConeDeg): the shot is the pilot's to line up. (The AIM-9B's seeker saw about 4 degrees across;
        /// this is wider so a 3 second turn's arrow can put it there.)
        /// </summary>
        public const double ConeDeg = 10;
        /// <summary>The weakest signal the seeker takes (1: a full-throttle piston engine from dead astern at 9,000 ft).</summary>
        public const double MinSignal = 1;
        /// <summary>Pointing within this many degrees of the sun, the seeker takes the sun.</summary>
        public const double SunConeDeg = 12;
        /// <summary>The sun must be at least this many degrees above the horizon to blind the seeker.</summary>
        public const double SunMinElevDeg = 0;

        /// <summary>
        /// The lock (Battle.irLockSec): a target held in the cone with a strong enough signal for LockSec locks it; out of the
        /// cone or too faint the lock drains LockDrain times as fast. A lock lost and won back within ShakySec counts as
        /// shaky: the HUD's lock light flashes instead of burning steady.
        /// </summary>
        public const double LockSec = 1.0, LockDrain = 2.0, ShakySec = 1.0;

        /// <summary>What the seeker sees in its cone now, for the HUD: tracking toward a lock, locked, or why it can't.</summary>
        public enum Status : byte { None, Tracking, Locked, TooFar, TooClose, TooCold, Cloud, Sun }

        /// <summary>The lock light: off, flashing (tracking, or a shaky lock), steady (a solid lock).</summary>
        public enum Light : byte { Off, Flash, Steady }

        /// <summary>
        /// One look for the lock: the enemy nearest the nose inside the cone (-1 none), and what the seeker makes of it, with
        /// its range and how far away the seeker could take it as it looks now (both ft).
        /// </summary>
        public static Status Watch(Battle b, int shooter, out int seen, out double rangeFt, out double reachFt)
        {
            seen = -1; rangeFt = reachFt = 0;
            var m = b.planes[shooter];
            Vec3d eye = m.state.pos, fwd = m.Forward;
            if (SunInCone(b.sunDir, fwd)) return Status.Sun;
            double cos = Math.Cos(ConeDeg * Math.PI / 180), best = -2;
            for (int j = 0; j < b.Count; j++)
            {
                if (j == shooter || b.Out(j) || b.side[j] == b.side[shooter]) continue;
                Vec3d r = b.planes[j].state.pos - eye;
                double range = r.Length;
                if (range < 1) continue;
                double d = Vec3d.Dot(r * (1 / range), fwd);
                if (d >= cos && d > best) { best = d; seen = j; rangeFt = range; }
            }
            if (seen < 0) return Status.None;
            double heat = b.HeatOf(seen, eye);
            reachFt = ReachFt(heat);
            if (rangeFt < Missile.MinRangeFt) return Status.TooClose;
            if (Battle.CloudBetween(eye, b.planes[seen].state.pos)) return Status.Cloud;
            if (rangeFt > reachFt)
            {
                // would it take this one hot and tail-on? then it's too cold as it looks now; if not, simply too far
                double hottest = Heat.Engine(b.combat[seen], 1, true, false);
                return rangeFt <= ReachFt(hottest) ? Status.TooCold : Status.TooFar;
            }
            return Status.Tracking;
        }

        /// <summary>What a seeker took at launch.</summary>
        public enum Took { Nothing, Aircraft, Flare, Sun }

        /// <summary>The result of one look: what it took, which one (aircraft index or flare id; -1 for nothing or the sun) and its signal.</summary>
        public struct Look
        {
            public Took took;
            public int index;
            public double signal;
            public override string ToString() => took == Took.Nothing ? "nothing" : took == Took.Sun ? "the sun" : $"{took} {index} ({signal:F2})";
        }

        /// <summary>How strong a heat source this hot looks at this range: heat over (range / Missile.MaxRangeFt) squared.</summary>
        public static double Signal(double heat, double rangeFt)
        {
            if (heat <= 0) return 0;
            double r = Math.Max(1, rangeFt) / Missile.MaxRangeFt;
            return heat / (r * r);
        }

        /// <summary>How far away something this hot can be and still be taken (signal MinSignal), ft.</summary>
        public static double ReachFt(double heat) => heat <= 0 ? 0 : Missile.MaxRangeFt * Math.Sqrt(heat / MinSignal);

        /// <summary>
        /// What a seeker at eye looking along fwd (unit) would take now, for a missile fired by aircraft shooter: the strongest
        /// signal inside the cone, aircraft (any but the shooter, inside Missile.MinRangeFt is too close to arm) or flare, or
        /// the sun if it is in the cone.
        /// </summary>
        public static Look Acquire(Battle b, int shooter, Vec3d eye, Vec3d fwd)
        {
            double cos = Math.Cos(ConeDeg * Math.PI / 180);
            if (SunInCone(b.sunDir, fwd)) return new Look { took = Took.Sun, index = -1, signal = double.PositiveInfinity };
            var best = new Look { took = Took.Nothing, index = -1, signal = 0 };
            for (int j = 0; j < b.Count; j++)
            {
                if (j == shooter || b.Out(j)) continue;
                if (b.side[j] == b.side[shooter]) continue;   // (a friend in the cone is ignored for now: see the README's Cloud Duel notes)
                Vec3d r = b.planes[j].state.pos - eye;
                double range = r.Length;
                if (range < Missile.MinRangeFt) continue;
                if (Vec3d.Dot(r * (1 / range), fwd) < cos) continue;
                if (Battle.CloudBetween(eye, b.planes[j].state.pos)) continue;
                double s = Signal(b.HeatOf(j, eye), range);
                if (s >= MinSignal && s > best.signal) best = new Look { took = Took.Aircraft, index = j, signal = s };
            }
            foreach (var bl in b.bullets)
            {
                if (!(bl is Flare f) || !f.alive) continue;
                Vec3d r = f.pos - eye;
                double range = r.Length;
                if (range < 1 || Vec3d.Dot(r * (1 / range), fwd) < cos) continue;
                if (Battle.CloudBetween(eye, f.pos)) continue;
                double s = Signal(Heat.Flare(f.age), range);
                if (s >= MinSignal && s > best.signal) best = new Look { took = Took.Flare, index = f.id, signal = s };
            }
            return best;
        }

        /// <summary>The sun (unit vector toward it, zero when there is none) inside the seeker's sun cone, and up in the sky.</summary>
        public static bool SunInCone(Vec3d sunDir, Vec3d fwd)
        {
            double len = sunDir.Length;
            if (len < 1e-6) return false;
            Vec3d s = sunDir * (1 / len);
            if (s.z < Math.Sin(SunMinElevDeg * Math.PI / 180)) return false;
            return Vec3d.Dot(s, fwd) >= Math.Cos(SunConeDeg * Math.PI / 180);
        }

        /// <summary>
        /// The signal aircraft j shows a seeker at eye looking along fwd, or 0 when it is outside the cone, too close, or
        /// behind cloud. For the IR view and the checks; the same rule Acquire uses.
        /// </summary>
        public static double SignalOf(Battle b, int j, Vec3d eye, Vec3d fwd)
        {
            if (j < 0 || j >= b.Count || b.Out(j)) return 0;
            Vec3d r = b.planes[j].state.pos - eye;
            double range = r.Length;
            if (range < Missile.MinRangeFt) return 0;
            if (Vec3d.Dot(r * (1 / range), fwd) < Math.Cos(ConeDeg * Math.PI / 180)) return 0;
            if (Battle.CloudBetween(eye, b.planes[j].state.pos)) return 0;
            return Signal(b.HeatOf(j, eye), range);
        }
    }
}
