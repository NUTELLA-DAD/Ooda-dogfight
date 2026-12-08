using System;
using System.Collections.Generic;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The town strike: the bombers fly a path the player planned from the coast to a factory in the town. The enemy
    /// doesn't know they are coming until they are seen: by a radar site with a clear line to them over the ground, by
    /// the patrol (Bf 109s flying a loop round the town) if they come within sight, or by the town itself once they are
    /// within townAlertFt of the factory. Then the patrol breaks off its loop to attack, and the fighters waiting on the
    /// runway take off a pair at a time, launchGapSec apart, low and slow off the end of it. Feet, x east, y north, z up.
    ///
    /// The bombs (see Bombing for how they fall): each aircraft that carries them (CombatNumbers.bombSticks) lets a stick
    /// go when its bombardier says. The player's own bombardier (a plan with bombHand) lets go only at the moment planned
    /// (TurnPlan.bomb, bombAt). Any other: a bomber holding its spot in a formation drops when its leader does (the
    /// toggliers of a bomber box), and the rest aim for themselves with the same bombsight the player has: they let go
    /// the moment the stick's middle bomb would land on the target, give or take their bombardier's error (aimErrFt).
    /// A stick hits when one of its bombs lands within bombHitFt of the target; the bomber that dropped it counts as struck.
    /// </summary>
    public class Strike
    {
        public Vec3d target;                      // the factory, on the ground
        public double bombHitFt = 300;            // a bomb landing this near the factory, flat, hits it
        /// <summary>The AI bombardiers' error along the run (1 sigma, ft): each one's own, drawn once (aimErrFt).</summary>
        public double aimSigmaFt = 250;
        public Vec3d[] radars = new Vec3d[0];     // the antennas
        public double radarRangeFt = 49000;       // about 15 km
        public double patrolSightFt = 13000;      // about 4 km
        public double townAlertFt = 13000;        // about 4 km from the factory: the town sees you whatever you do
        public Vec3d runwayStart, runwayDir;      // the take-off end, and along the runway (flat, unit)
        public double runwayFt = 3900;
        public double launchGapSec = 6;           // between pairs: two turns
        public double launchKias = 170;
        /// <summary>By aircraft: the loop it patrols until the alert, or null.</summary>
        public Route[] patrols = new Route[0];
        /// <summary>The aircraft waiting on the runway, in the order they take off.</summary>
        public int[] scramble = new int[0];

        // state
        public bool alerted;
        public double alertTime;
        public string alertBy;                    // "radar", "patrol" or "town"
        public int launched;
        public bool[] held = new bool[0];         // by aircraft: still on the runway
        public bool[] struck = new bool[0];       // by aircraft: a bomber that has dropped on the factory
        public double[] struckAt = new double[0]; // and when (battle time)
        public double alertDistFt;                // how far the nearest of ours was from the factory when the alert came
        public int[] sticksDropped = new int[0];  // by aircraft: sticks of bombs it has let go
        public bool[] dropped = new bool[0];      // by aircraft: it has let its bombs go (it is through)
        public double[] droppedAt = new double[0];
        public double[] aimErrFt = new double[0]; // by aircraft: where its bombardier lets go, ft past the right moment (negative: early)
        /// <summary>Every bomb dropped and not yet landed (the later ones of a stick still in the bay).</summary>
        public List<FallingBomb> bombs = new List<FallingBomb>();
        public int bombsLanded, bombsOnTarget;
        double nextCheck;

        public Strike Copy()
        {
            var c = (Strike)MemberwiseClone();
            c.patrols = new Route[patrols.Length];
            for (int i = 0; i < patrols.Length; i++) c.patrols[i] = patrols[i]?.Copy();
            c.held = (bool[])held.Clone();
            c.struck = (bool[])struck.Clone();
            c.struckAt = (double[])struckAt.Clone();
            c.sticksDropped = (int[])sticksDropped.Clone();
            c.dropped = (bool[])dropped.Clone();
            c.droppedAt = (double[])droppedAt.Clone();
            c.aimErrFt = (double[])aimErrFt.Clone();
            c.bombs = bombs.ConvertAll(bm => bm.Copy());
            return c;
        }

        /// <summary>Make room for n aircraft.</summary>
        public void Size(int n)
        {
            Array.Resize(ref patrols, n);
            Array.Resize(ref held, n);
            Array.Resize(ref struck, n);
            Array.Resize(ref struckAt, n);
            Array.Resize(ref sticksDropped, n);
            Array.Resize(ref dropped, n);
            Array.Resize(ref droppedAt, n);
            int had = aimErrFt.Length;
            Array.Resize(ref aimErrFt, n);
            for (int i = had; i < n; i++) { var r = new Lcg((uint)(1943 + 7919 * i)); r.Next(); aimErrFt[i] = aimSigmaFt * r.Gauss(); }
        }

        public bool Held(int i) => i < held.Length && held[i];
        /// <summary>Aircraft i is flying its patrol loop (the alert hasn't come yet).</summary>
        public bool OnPatrol(int i) => !alerted && i < patrols.Length && patrols[i] != null;
        public int Struck { get { int k = 0; foreach (bool s in struck) if (s) k++; return k; } }
        /// <summary>Aircraft that have let their bombs go.</summary>
        public int Dropped { get { int k = 0; foreach (bool s in dropped) if (s) k++; return k; } }
        /// <summary>Sticks of bombs aircraft i still carries.</summary>
        public int SticksLeft(Battle b, int i) => i < 0 || i >= b.Count || i >= sticksDropped.Length ? 0 : Math.Max(0, b.combat[i].bombSticks - sticksDropped[i]);
        /// <summary>Bombs of aircraft i's still falling (or in its bay, waiting their turn in the stick).</summary>
        public bool Falling(int i) { foreach (var bm in bombs) if (bm.owner == i) return true; return false; }

        /// <summary>Park aircraft i on the runway, slot k of the scramble (pairs side by side, further back for each pair).</summary>
        public void Park(FlightModel m, int k)
        {
            Vec3d right = new Vec3d(runwayDir.y, -runwayDir.x, 0);
            Vec3d at = runwayStart + runwayDir * (60 + 160 * (k / 2)) + right * (k % 2 == 0 ? -45 : 45);
            m.state = PointMass.Make(at + new Vec3d(0, 0, 6), 1, Math.Atan2(runwayDir.y, runwayDir.x));
            m.throttle = 0;
        }

        /// <summary>After each step: the look-out (twice a second), the take-offs, and the bombs.</summary>
        public void Step(Battle b)
        {
            if (!alerted && b.time >= nextCheck)
            {
                nextCheck = b.time + 0.5;
                string by = Spotted(b);
                if (by != null)
                {
                    alerted = true; alertTime = b.time; alertBy = by;
                    alertDistFt = double.PositiveInfinity;
                    for (int i = 0; i < b.Count; i++)
                        if (b.side[i] == 0 && !b.Out(i))
                        {
                            Vec3d d = b.planes[i].state.pos - target;
                            alertDistFt = Math.Min(alertDistFt, Math.Sqrt(d.x * d.x + d.y * d.y));
                        }
                }
            }
            while (alerted && launched < scramble.Length && b.time >= alertTime + launchGapSec * (launched / 2)) Launch(b, scramble[launched++]);
        }

        /// <summary>Who sees the player's side now, or null.</summary>
        string Spotted(Battle b)
        {
            for (int i = 0; i < b.Count; i++)
            {
                if (b.side[i] != 0 || b.Out(i)) continue;
                Vec3d p = b.planes[i].state.pos;
                Vec3d f = p - target;
                if (f.x * f.x + f.y * f.y < townAlertFt * townAlertFt) return "town";
                foreach (var r in radars)
                    if ((p - r).Length < radarRangeFt && Clear(b, r, p)) return "radar";
                for (int j = 0; j < b.Count; j++)
                    if (OnPatrol(j) && !b.Out(j) && (p - b.planes[j].state.pos).Length < patrolSightFt && Clear(b, b.planes[j].state.pos, p)) return "patrol";
            }
            return null;
        }

        /// <summary>A clear line over the ground (only the ground: this runs where the obstacles can't be asked about).</summary>
        public static bool Clear(Battle b, Vec3d a, Vec3d c) => Clear(b.groundFt, a, c);

        public static bool Clear(Func<double, double, double> groundFt, Vec3d a, Vec3d c)
        {
            int n = Math.Max(4, (int)((c - a).Length / 400));
            for (int s = 1; s < n; s++)
            {
                Vec3d p = a + (c - a) * ((double)s / n);
                if (p.z < groundFt(p.x, p.y)) return false;
            }
            return true;
        }

        /// <summary>Off the end of the runway, climbing away: low, slow and full throttle.</summary>
        void Launch(Battle b, int i)
        {
            if (i < 0 || i >= b.Count || !held[i]) return;
            held[i] = false;
            int k = Array.IndexOf(scramble, i);
            Vec3d right = new Vec3d(runwayDir.y, -runwayDir.x, 0);
            Vec3d at = runwayStart + runwayDir * (runwayFt + 300) + right * (k % 2 == 0 ? -80 : 80) - runwayDir * (k % 2 == 0 ? 0 : 150);
            at.z = Math.Max(at.z, b.groundFt(at.x, at.y)) + 220;
            var m = b.planes[i];
            m.state = PointMass.Make(at, Atmosphere.IasToTasKt(launchKias, at.z), Math.Atan2(runwayDir.y, runwayDir.x), 6 * Math.PI / 180);
            m.throttle = 1;
        }

        // ---------- the bombs (Bombing says how they fall) ----------

        /// <summary>How near the target a bomber holding its formation spot must be to drop on its leader's signal, ft.</summary>
        public const double ToggleRangeFt = 12000;
        /// <summary>How far off the line through the target an AI bombardier will still let go, ft (farther: it holds them).</summary>
        public const double AimCrossFt = 1500;

        /// <summary>At the start of a turn: the bombs' playback traces start over (a recorded turn makes its own).</summary>
        public void TurnStarts() { foreach (var bm in bombs) bm.trace = null; }

        /// <summary>
        /// Aircraft i lets its next stick go now, from where it is at the end of this step (battle time at): every bomb
        /// starts from that one state (Bombing.StickStart), the later ones waiting their turn in the bay.
        /// </summary>
        public void Drop(Battle b, int i, double at)
        {
            if (SticksLeft(b, i) <= 0) return;
            var m = b.planes[i];
            Bombing.Release(m.state.pos, m.state.vel, m.Up, out var p, out var v);
            int n = Math.Max(1, b.combat[i].bombsPerStick), stick = sticksDropped[i]++;
            for (int j = 0; j < n; j++)
                bombs.Add(new FallingBomb { owner = i, side = b.side[i], pos = Bombing.StickStart(p, v, j), vel = v, wait = j * Bombing.StickGapSteps, stick = stick, index = j });
            if (!dropped[i]) { dropped[i] = true; droppedAt[i] = at; }
        }

        /// <summary>
        /// The AI bombardiers, each step: a bomber holding its spot in a formation whose leader carries bombs drops when
        /// that leader has (the leads are seen to first, so a box lets go together); any other carrying bombs, not under the
        /// player's own bombardier (bombHand), lets go as its bombsight comes on (OnTheMark).
        /// </summary>
        public void Bombardiers(Battle b, TurnPlan[] plans, double at)
        {
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < b.Count; i++)
                {
                    if (b.Out(i) || plans[i].bombHand || SticksLeft(b, i) <= 0) continue;
                    var slot = b.InFormation(i) ? b.FormationSlot(i) : null;
                    int lead = slot != null ? slot.leader : -1;
                    bool follows = lead >= 0 && lead < b.Count && b.combat[lead].bombSticks > 0;
                    if (pass == 0 && !follows && OnTheMark(b, i)) Drop(b, i, at);
                    else if (pass == 1 && follows && dropped[lead] && Bombing.Flat(b.planes[i].state.pos, target) < ToggleRangeFt) Drop(b, i, at);
                }
        }

        /// <summary>
        /// Aircraft i's bombsight is on: let go now and the middle bomb of its stick lands no farther short of the target
        /// than its bombardier's error (aimErrFt), within AimCrossFt of the line, and not already long past it.
        /// </summary>
        public bool OnTheMark(Battle b, int i)
        {
            var m = b.planes[i];
            Vec3d v = m.state.vel;
            double vh = Math.Sqrt(v.x * v.x + v.y * v.y), d = Bombing.Flat(m.state.pos, target);
            // out of reach: further than even a bomb in a vacuum could be thrown from here (a quick test before the real one)
            double h = Math.Max(0, m.state.pos.z - target.z), g = Atmosphere.GFtps2;
            double vacuum = (v.z + Math.Sqrt(v.z * v.z + 2 * g * h)) / g;
            if (d > vh * vacuum + 2000 + Math.Abs(aimErrFt[i])) return false;
            Bombing.Release(m.state.pos, m.state.vel, m.Up, out var p, out var rv);
            int mid = (Math.Max(1, b.combat[i].bombsPerStick) - 1) / 2;
            Vec3d from = Bombing.StickStart(p, rv, mid);
            // a quick look in coarse steps first (within a few feet): the full fall only when it's close
            if (!Bombing.Fall(from, rv, b.groundFt, out var near, out _, 0.25)) return false;
            Bombing.Miss(near, target, rv, out double roughShort, out _);
            if (roughShort > aimErrFt[i] + 300) return false;
            if (!Bombing.Fall(from, rv, b.groundFt, out var at, out _)) return false;
            Bombing.Miss(at, target, rv, out double shortFt, out double rightFt);
            return shortFt <= aimErrFt[i] && shortFt > -4000 && Math.Abs(rightFt) < AimCrossFt;
        }

        /// <summary>
        /// One step for the bombs: those in the bay count down, the rest fall; one that lands is gone, and if it lands
        /// within bombHitFt of the target its bomber has struck. res: the turn being recorded, or null.
        /// Called before battle time moves on past the step (b.time is its start).
        /// </summary>
        public void StepBombs(Battle b, int k, TurnResult res)
        {
            for (int q = 0; q < bombs.Count; q++)
            {
                var bm = bombs[q];
                if (bm.wait > 0) { bm.wait--; continue; }
                if (res != null && bm.trace == null)
                {
                    bm.trace = new BombTrace { owner = bm.owner, startFrame = k - 1 };
                    bm.trace.points.Add(bm.pos);
                    res.bombs.Add(bm.trace);
                }
                if (Bombing.Advance(ref bm.pos, ref bm.vel, b.groundFt, Battle.StepSec, out var hit, out double frac))
                {
                    double when = b.time + frac * Battle.StepSec;
                    bool on = Bombing.Flat(hit, target) <= bombHitFt;
                    bombsLanded++;
                    if (on)
                    {
                        bombsOnTarget++;
                        if (bm.owner >= 0 && bm.owner < struck.Length && !struck[bm.owner]) { struck[bm.owner] = true; struckAt[bm.owner] = when; }
                    }
                    if (bm.trace != null)
                    {
                        bm.trace.points.Add(hit);
                        bm.trace.landed = true; bm.trace.landFrame = k; bm.trace.impact = hit; bm.trace.onTarget = on; bm.trace.landTime = when;
                    }
                    bombs.RemoveAt(q--);
                    continue;
                }
                bm.trace?.points.Add(bm.pos);
            }
        }

        /// <summary>
        /// Aircraft i is through with the target: it carried bombs and has let them all go, and they have all landed. One
        /// that carries none (or none any more, but still has some falling) is not.
        /// </summary>
        public bool Through(Battle b, int i) => b.combat[i].bombSticks > 0 && SticksLeft(b, i) == 0 && !Falling(i);
    }
}
