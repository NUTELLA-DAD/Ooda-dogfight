using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// A light anti-aircraft gun on the ground (a quad 20 mm), a heavy flak gun (heavy: see HeavyFlak), or a bomber's
    /// gunner (see B17Gunner): it fires bursts at the nearest aircraft of the other side it can see within range, leading
    /// it the way a gunner would, with an aiming error that stays the same through a burst (so a steady target gets
    /// walked, a jinking one gets missed). A light gun's rounds are ordinary packets of tracer that fall and slow; a heavy
    /// gun's are shells (FlakShell) that burst on a time fuse. Feet, x east, y north, z up. Numbers are estimates to tune by feel.
    /// </summary>
    public class FlakSite
    {
        public Vec3d pos;
        public int side = 1;
        /// <summary>The aircraft carrying this gun (a bomber's turret), or -1 for a gun on the ground. A carried gun moves with it.</summary>
        public int carrier = -1;
        public Vec3d vel;                  // the carrier's velocity (zero on the ground): the rounds start with it
        public double rangeFt = 6500;      // slant range it opens fire at
        public double muzzleFps = 2900;
        public double packetSec = 0.05;
        public double burstSec = 1.5, pauseSec = 1.5;
        public double damage = 0.3;        // a 20 mm packet: less than a fighter's whole battery
        public double hitRadiusFt = 12;
        public double spreadMil = 5;       // shot to shot (with dispersion on)
        public double aimErrorMil = 18;    // the gunner's error, held through a burst (1 sigma per axis)
        public double dragPerSec = 0.35, lifeSec = 3.5;
        /// <summary>How much less the gunners want a bomber than a fighter (a bomber counts as this many ranges further away).</summary>
        public double bomberReluctance = 1;
        /// <summary>
        /// The aiming error by range: inside closeFt the gunner's error is closeErrorMil, growing in a straight line to
        /// aimErrorMil at wildFt and past it. closeErrorMil 0: aimErrorMil at any range. (A bomber's gunners: only a
        /// fighter right on top of them gets hit for sure.)
        /// </summary>
        public double closeFt, closeErrorMil, wildFt;
        /// <summary>
        /// A heavy gun (an 88): one shell a cycle, on a time fuse set for where the target will be, wrong by fuzeError (a
        /// share of the time of flight, 1 sigma) on top of the aiming error. It bursts into a cloud of splinters: full harm
        /// within burstInnerFt of an aircraft's skin, fading to none at burstOuterFt. No tracer.
        /// </summary>
        public bool heavy;
        public double fuzeError = 0.08, burstInnerFt = 25, burstOuterFt = 110;

        // state
        public double phase;               // seconds into the burst-and-pause cycle
        public int target = -1;
        public double errA, errB;          // this burst's aiming error, radians
        public double errFuze;             // this burst's fuse error, a share of the time of flight (heavy)
        public double fireClock;

        public FlakSite Copy() => (FlakSite)MemberwiseClone();

        /// <summary>
        /// One of a B-17's gun positions (top turret, ball turret, tail, waist): twin .50s firing bursts at fighters closing in.
        /// They shoot from a moving, bumping bomber, so they are less steady than the flak. Numbers are estimates to tune by feel.
        /// </summary>
        /// <summary>
        /// The gunners are poor shots past a few hundred feet, from a bumping bomber at a fighter flashing past: 5 mil of
        /// error inside 400 ft, 32 at 700 ft, 50 (a wingspan off at 750 ft, two at 1,500) from 900 ft out, so they only
        /// hit hard when a fighter gets right on top of them.
        /// </summary>
        public static FlakSite B17Gunner(int carrier, int side) => new FlakSite
        {
            carrier = carrier, side = side, rangeFt = 3000, muzzleFps = 2900, packetSec = 0.05, burstSec = 1.2, pauseSec = 1.3,
            damage = 0.35, hitRadiusFt = 10, spreadMil = 5, aimErrorMil = 50, closeFt = 400, closeErrorMil = 5, wildFt = 900, dragPerSec = 0.3, lifeSec = 2.0, bomberReluctance = 100,
        };

        /// <summary>
        /// A ground gun in the Squadron (and the Town Strike, built on it): heavy flak, an 88 on a time fuse (HeavyFlak).
        /// </summary>
        public static FlakSite SquadronGun(Vec3d pos) => HeavyFlak(pos);

        /// <summary>
        /// Heavy flak: an 88 mm firing one shell every 3.5 s out to about 13,000 ft (4 km), the fuse set for where the
        /// target is going. The crew's aim is loose (35 mil, 1 sigma: about 200 ft off at 6,000 ft) and the fuse wanders
        /// by 12% of the time of flight (further still along the line), so nearly every shell bursts well clear: black
        /// puffs round the formation, the odd one close enough to hurt. A burst at a fighter's skin takes about a third of
        /// it; at 60 ft, a sixth as much; past 110 ft, nothing. It goes for the fighters first, like the light guns did.
        /// </summary>
        public static FlakSite HeavyFlak(Vec3d pos) => new FlakSite
        {
            pos = pos, heavy = true, rangeFt = 13000, muzzleFps = 2700, packetSec = 1, burstSec = 0.05, pauseSec = 3.45,
            damage = 4, spreadMil = 4, aimErrorMil = 35, fuzeError = 0.12, burstInnerFt = 25, burstOuterFt = 110,
            dragPerSec = 0.12, lifeSec = 9,
        };

        /// <summary>This burst's aiming error, 1 sigma, mil, at range rangeToFt.</summary>
        public double AimErrorMil(double rangeToFt)
        {
            double wild = wildFt > closeFt ? wildFt : rangeFt;
            if (closeErrorMil <= 0 || wild <= closeFt) return aimErrorMil;
            double u = Math.Max(0, Math.Min(1, (rangeToFt - closeFt) / (wild - closeFt)));
            return closeErrorMil + (aimErrorMil - closeErrorMil) * u;
        }

        /// <summary>The direction to fire now to meet the target's straight-line path (lead and drop), with this burst's error.</summary>
        public Vec3d Aim(FlightModel m) => Aim(m, out _);

        /// <summary>Aim, and the time of flight to the meeting point, s.</summary>
        public Vec3d Aim(FlightModel m, out double flightSec)
        {
            Vec3d rel = m.state.pos - pos, v = m.state.vel - vel;
            double t = rel.Length / muzzleFps;
            for (int k = 0; k < 4; k++)
            {
                double meanSpeed = muzzleFps * (1 - Math.Exp(-dragPerSec * t)) / Math.Max(1e-6, dragPerSec * t);
                t = (rel + v * t).Length / meanSpeed;
            }
            Vec3d aim = rel + v * t + new Vec3d(0, 0, 0.5 * Atmosphere.GFtps2 * t * t);
            Vec3d d = aim.Normalized;
            Vec3d side_ = Vec3d.Cross(d, new Vec3d(0, 0, 1));
            side_ = side_.Length < 1e-6 ? new Vec3d(1, 0, 0) : side_.Normalized;
            Vec3d up = Vec3d.Cross(side_, d);
            flightSec = t;
            return (d + side_ * errA + up * errB).Normalized;
        }
    }

    /// <summary>A heavy flak shell (FlakSite.heavy): it flies like a round and bursts when its fuse runs out (fuseSec of age).</summary>
    public class FlakShell : Bullet
    {
        public double fuseSec, burstInnerFt, burstOuterFt;
    }
}
