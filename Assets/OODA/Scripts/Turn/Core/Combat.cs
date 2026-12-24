using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// An aircraft's guns and how tough it is (see Systems). Rounds fly as "packets", one every packetSec,
    /// each standing for the guns' combined fire in that slice of time. Estimates to tune by feel.
    /// </summary>
    [Serializable]
    public class CombatNumbers
    {
        public string guns = "Guns";
        public double muzzleFps = 2900;     // muzzle velocity, ft/s, added to the aircraft's own
        public double packetSec = 0.05;     // one packet every this many seconds of trigger
        public double spreadMil = 3;        // dispersion, milliradians (1 sigma)
        public double hitRadiusFt = 22;     // a packet passing this close to the target's centre hits (about the wingtips: a burst that looks on target lands)
        public double sizeFt = 0;           // as a target: added to the shooter's hit radius (a big aircraft is easier to hit)
        public double damage = 1;           // per packet that hits
        public double ammoSec = 18;         // seconds of trigger
        public double lifeSec = 2.5;        // packets are gone after this (spent, out of range)
        public double dragPerSec = 0.3;     // the round's speed falls by this share each second (exponential)
        /// <summary>How much the airframe takes: each system (Systems) is knocked out by Battle.SystemShare of it, the wings by WingsShare.</summary>
        public double toughness = 12;
        /// <summary>Bombs carried (see Bombing and Strike): sticks of them, and bombs in each stick. None on a fighter.</summary>
        public int bombSticks, bombsPerStick;
        /// <summary>Defensive turrets aimed manually by the pilot (Bomber Defense mode): fires only along TurnPlan.gunnerAim up to turretRangeFt (really short range).</summary>
        public bool manualTurret;
        /// <summary>Maximum effective slant range of manual bomber gunners, ft (really short: 1,100 ft / ~335 m so fighters must close in).</summary>
        public double turretRangeFt;
        public int missiles = 2;             // heat-seekers carried (a game liberty: no WW2 fighter had them)
        public int flares = 6;               // flares to decoy a heat-seeker with (the same liberty)
        /// <summary>
        /// The radar (see Radar): how far it sees, 0 for none (every warbird), the radar-guided missiles carried, and the
        /// chaff bundles to break one with. Jets only.
        /// </summary>
        public double radarRangeFt;
        public int radarMissiles, chaff;
        /// <summary>The arcade specials carried (see Specials): balloon mines, heat-blade charges and stealth charges. None unless Specials.Arm gives them (a dogfight with Arcade on).</summary>
        public int balloonMines, heatBlades, stealths, jammers;
        /// <summary>Gravity wells carried (see Specials): none unless the loadout (or Specials.Arm) gives them.</summary>
        public int wells;
        /// <summary>Time slow bombs carried (see Specials): none unless the loadout (or Specials.Arm) gives them.</summary>
        public int slowBombs;
        /// <summary>Blink charges carried (see Specials): none unless the loadout (or Specials.Arm) gives them.</summary>
        public int blinks;
        /// <summary>Ricochet shield charges carried (see Specials): none unless the loadout (or Specials.Arm) gives them.</summary>
        public int mirrors;
        /// <summary>Grapple hooks carried (see Specials): none unless the loadout (or Specials.Arm) gives them.</summary>
        public int grapples;
        /// <summary>Snow clouds carried (see Specials): none unless the loadout gives them.</summary>
        public int snowClouds;
        /// <summary>Jet stream lanes carried (see JetStream): none unless the loadout (or Specials.Arm) gives them.</summary>
        public int lanes;
        /// <summary>Gravity flips carried (see Specials): none unless the loadout (or Specials.Arm) gives them.</summary>
        public int flips;
        /// <summary>Portal pairs carried (see Specials): none unless the loadout (or Specials.Arm) gives them.</summary>
        public int portals;
        /// <summary>Ice (a loadout pick, see Loadout): the airframe is cased in ice, cold as the sky, so no heat-seeker can lock it and one that blunders into it shatters harmlessly. Radar missiles and guns still bite.</summary>
        public bool iced;
        /// <summary>Magnet rounds (a loadout pick, see Magnet): the rounds curve toward the nearest enemy they pass.</summary>
        public bool magnet;
        /// <summary>
        /// The predictor (a loadout pick in an arcade dogfight, a switch in a straight one): it reads the other side's likely
        /// moves, so its flight sees their projected paths, ghosts and tracers (Battle.Predicts). On unless a dogfight's setup
        /// leaves it off; one carried by any plane of a flight serves the whole flight. An enemy jammer blinds it.
        /// </summary>
        public bool predictor = true;
        /// <summary>
        /// The engines' heat as a seeker sees it from dead astern (see Heat): at idle, at full throttle, and the factor for
        /// WEP (a jet's afterburner). A piston fighter at full throttle is 1, the yardstick for the seeker's lock range.
        /// </summary>
        public double heatIdle = 0.5, heatFull = 1, heatWep = 1.2;

        public CombatNumbers Copy() => (CombatNumbers)MemberwiseClone();

        // Firepower: a packet's damage is the guns' weight of fire in that slice of time, scaled so a good burst decides it
        // (a fighter's tail, 0.6 of toughness 12, goes in about 5 P-51 hits, 3 from the P-38). Light machine guns hit softest,
        // mixed cannon and heavy guns harder, and guns grouped in the nose (the P-38, a hub cannon) hardest for their weight,
        // since every round goes to the same place. DogfightSim prints the table.

        /// <summary>
        /// Six .50 in Brownings, 1,880 rounds: about 18 s of fire, the longest of any, but the lightest punch. The player's
        /// side gets a forgiving hit radius and a tighter cone (a game liberty, so shots are easier to land); the enemy's guns
        /// keep the defaults.
        /// </summary>
        public static CombatNumbers P51D() => new CombatNumbers { guns = "6 x .50 cal", damage = 1.6, hitRadiusFt = 28, spreadMil = 2.5 };

        /// <summary>Two 20 mm Hispanos (120 rounds each) and two .50s: harder hitting, about 12 s of cannon.</summary>
        public static CombatNumbers SpitfireIX() => new CombatNumbers
        {
            guns = "2 x 20 mm + 2 x .50 cal", muzzleFps = 2850, damage = 2.1, ammoSec = 12, dragPerSec = 0.35,
        };

        /// <summary>One 20 mm MG 151 through the hub and two 13 mm MG 131s over the engine: about 15 s of fire.</summary>
        public static CombatNumbers Bf109G() => new CombatNumbers
        {
            guns = "20 mm + 2 x 13 mm", muzzleFps = 2650, damage = 1.9, ammoSec = 15, dragPerSec = 0.35,
        };

        /// <summary>
        /// One 20 mm Hispano and four .50s, all in the nose: no convergence, so every round goes to one place and the cone
        /// holds tight at any range (and a slightly wider hit radius: whatever is in the sight takes the whole weight). The
        /// hardest-hitting piston fighter: three hits take a fighter's tail off. About 15 s of fire. Two engines and a bigger
        /// airframe (52 ft span): a little tougher, and a bigger target.
        /// </summary>
        public static CombatNumbers P38L() => new CombatNumbers
        {
            guns = "20 mm + 4 x .50 cal", muzzleFps = 2850, damage = 2.6, ammoSec = 15, spreadMil = 2.0, hitRadiusFt = 26, dragPerSec = 0.32,
            toughness = 15, sizeFt = 3, heatIdle = 0.75, heatFull = 1.5,
        };

        /// <summary>
        /// Two 20 mm Type 99s in the wings (60 rounds each, slow and loopy) and two 7.7 mm Type 97s over the engine: hard
        /// hitting while the cannon last, a wider cone, about 12 s of fire. No armour and no self-sealing tanks: it goes
        /// down quickly.
        /// </summary>
        public static CombatNumbers A6M2() => new CombatNumbers
        {
            guns = "2 x 20 mm + 2 x 7.7 mm", muzzleFps = 2000, damage = 2.0, ammoSec = 12, spreadMil = 3.5, dragPerSec = 0.4,
            toughness = 9, heatIdle = 0.45, heatFull = 0.9,
        };

        /// <summary>
        /// The F-4E Phantom's M61 Vulcan, 20 mm, 640 rounds at 6,000 a minute: a fast, hard-hitting stream but only about
        /// 7 s of it, a little wider spread. Four heat-seekers (Sidewinders). A bigger, tougher airframe (63 ft long, 38 ft
        /// span) and so a bigger target. Estimates to tune by feel.
        /// </summary>
        public static CombatNumbers Phantom() => new CombatNumbers
        {
            guns = "M61 20 mm", muzzleFps = 3380, damage = 2.2, ammoSec = 7, spreadMil = 3.5, dragPerSec = 0.3,
            toughness = 16, sizeFt = 6, missiles = 4, flares = 8,
            heatIdle = 1.2, heatFull = 2.4, heatWep = 2.4,   // two J79s: hot, and blazing in afterburner
            radarRangeFt = 30000, radarMissiles = 2, chaff = 6,   // the APQ-120 and two Sparrows
        };

        /// <summary>
        /// The F-15C's M61A1, 20 mm, 940 rounds at 6,000 a minute: the F-4's stream with more of it, about 9 s. Four
        /// heat-seekers (Sidewinders) on the wing pylons. A big, tough airframe (64 ft long, 43 ft span), so a big target.
        /// Estimates to tune by feel.
        /// </summary>
        public static CombatNumbers F15C() => new CombatNumbers
        {
            guns = "M61A1 20 mm", muzzleFps = 3380, damage = 2.2, ammoSec = 9, spreadMil = 3.2, dragPerSec = 0.3,
            toughness = 17, sizeFt = 6, missiles = 4, flares = 8,
            heatIdle = 1.2, heatFull = 2.4, heatWep = 2.6,   // two F100s: hot, and blazing in afterburner
            radarRangeFt = 36000, radarMissiles = 2, chaff = 6,   // the APG-63 and two Sparrows
        };

        /// <summary>
        /// The Su-27's GSh-30-1, one 30 mm in the right wing root, 150 rounds at about 1,650 a minute: only about 5.5 s of
        /// fire, but each shell hits much harder than a 20 mm and the single barrel holds a tight cone. Six heat-seekers
        /// (R-73s) on the wing stations and two radar missiles (R-27s). A big, rugged airframe (72 ft long, 48 ft span),
        /// so a bigger target than the Eagle and a little tougher. Estimates to tune by feel.
        /// </summary>
        public static CombatNumbers Su27() => new CombatNumbers
        {
            guns = "GSh-30-1 30 mm", muzzleFps = 2820, damage = 3.2, ammoSec = 5.5, spreadMil = 2.6, dragPerSec = 0.32,
            toughness = 18, sizeFt = 7, missiles = 6, flares = 8,
            heatIdle = 1.2, heatFull = 2.4, heatWep = 2.7,   // two AL-31Fs: hot, and blazing in afterburner
            radarRangeFt = 33000, radarMissiles = 2, chaff = 6,   // the N001 and two R-27s
        };

        /// <summary>
        /// Two 13 mm MG 131s over the engine and four 20 mm MG 151s in the wings: the heaviest punch of the piston fighters,
        /// about 13 s of cannon. An armoured, rugged airframe; the BMW 801 runs hot.
        /// </summary>
        public static CombatNumbers Fw190A8() => new CombatNumbers
        {
            guns = "4 x 20 mm + 2 x 13 mm", muzzleFps = 2650, damage = 2.5, ammoSec = 13, dragPerSec = 0.35,
            toughness = 14, heatIdle = 0.55, heatFull = 1.1,
        };
        /// <summary>Four 20 mm Hispanos in the wings (91 rounds each): hard hitting, about 9 s of fire. A tough, simple airframe.</summary>
        public static CombatNumbers HurricaneIIc() => new CombatNumbers
        {
            guns = "4 x 20 mm", muzzleFps = 2850, damage = 2.4, ammoSec = 9, spreadMil = 3.2, dragPerSec = 0.35,
            toughness = 13,
        };
        /// <summary>Six .50s in the outer wings, 2,350 rounds: a long stream, about 20 s. Big and well armoured.</summary>
        public static CombatNumbers F4U1D() => new CombatNumbers
        {
            guns = "6 x .50 cal", damage = 1.6, ammoSec = 20, toughness = 14, sizeFt = 1, heatIdle = 0.55, heatFull = 1.1,
        };
        /// <summary>Eight .50s, 3,400 rounds: a wall of lead, about 22 s of it. The toughest single-engined fighter of the war, and big.</summary>
        public static CombatNumbers P47D() => new CombatNumbers
        {
            guns = "8 x .50 cal", damage = 2.0, ammoSec = 22, toughness = 17, sizeFt = 2, heatIdle = 0.6, heatFull = 1.2,
        };
        /// <summary>Six .50s, 2,400 rounds: about 20 s of fire. Rugged and armoured: it brought its pilots home.</summary>
        public static CombatNumbers F6F5() => new CombatNumbers
        {
            guns = "6 x .50 cal", damage = 1.6, ammoSec = 20, toughness = 16, sizeFt = 1.5, heatIdle = 0.55, heatFull = 1.1,
        };
        /// <summary>A 20 mm ShVAK through the hub and two 12.7 mm UBS over the engine: a tight cone, about 14 s of fire. A light airframe.</summary>
        public static CombatNumbers Yak3() => new CombatNumbers
        {
            guns = "20 mm + 2 x 12.7 mm", muzzleFps = 2700, damage = 1.9, ammoSec = 14, spreadMil = 2.6, dragPerSec = 0.35,
            toughness = 10,
        };
        /// <summary>
        /// Four 30 mm MK 108s in the nose: devastating and tightly grouped, but slow, loopy shells and only about 7 s of fire.
        /// Two jets: hot from behind, a heat-seeker's dream.
        /// </summary>
        public static CombatNumbers Me262() => new CombatNumbers
        {
            guns = "4 x 30 mm", muzzleFps = 1770, damage = 3.8, ammoSec = 7, spreadMil = 2.4, dragPerSec = 0.5, lifeSec = 2.2,
            toughness = 13, sizeFt = 2, heatIdle = 1.0, heatFull = 2.0, heatWep = 1.0,
        };
        /// <summary>
        /// The B-17G as a target: 104 ft span, so a much bigger hit sphere; four engines and a big airframe take
        /// about three times a fighter's damage. Its own gunners come later: no guns for now. Estimates to tune.
        /// </summary>
        public static CombatNumbers B17G() => new CombatNumbers
        {
            guns = "gunners (see FlakSite.B17Gunner)", ammoSec = 0, sizeFt = 22, toughness = 36, missiles = 0, flares = 0,
            heatIdle = 1.5, heatFull = 3,   // four radials
            bombSticks = 1, bombsPerStick = 12,   // twelve 500 lb bombs, let go as one stick
        };

        /// <summary>Maximum range (feet) of player-aimed defensive bomber turrets in Bomber Defense: really short (~335 m) so fighters must close in.</summary>
        public const double ShortGunnerRangeFt = 1100;

        /// <summary>
        /// Player-flown defensive bomber for Dogfight Bomber Defense: tough multi-engine airframe with really short-range
        /// (1,100 ft) manually aimed twin-gun turrets (no auto-aim; rounds spend out past 1,100 ft).
        /// </summary>
        public static CombatNumbers BomberDefense(BomberKind kind)
        {
            bool heavy = kind == BomberKind.B17 || kind == BomberKind.Lancaster;
            return new CombatNumbers
            {
                guns = kind == BomberKind.Lancaster ? "Manual .303 turrets (1,100 ft)"
                     : kind == BomberKind.He111 ? "Manual MG 131 turrets (1,100 ft)"
                     : "Manual .50 turrets (1,100 ft)",
                manualTurret = true,
                turretRangeFt = ShortGunnerRangeFt,
                muzzleFps = 2850,
                packetSec = 0.05,
                spreadMil = 5.0,
                hitRadiusFt = 18,
                sizeFt = heavy ? 22 : 16,
                damage = heavy ? 0.72 : 0.64,
                ammoSec = 45,
                lifeSec = ShortGunnerRangeFt / 2850.0,   // ~0.386 s -> rounds vanish past 1,100 ft relative range
                dragPerSec = 0.25,
                toughness = heavy ? 38 : 28,
                missiles = 0,
                flares = 0,
                heatIdle = heavy ? 1.5 : 1.0,
                heatFull = heavy ? 3.0 : 2.0,
            };
        }
    }

    /// <summary>A small deterministic random number generator that can be copied with its state.</summary>
    public struct Lcg
    {
        public uint s;
        public Lcg(uint seed) { s = seed == 0 ? 1u : seed; }
        public double Next() { s = s * 1664525u + 1013904223u; return (s >> 8) / 16777216.0; }
        /// <summary>Normal, mean 0 and sigma 1 (Box-Muller).</summary>
        public double Gauss()
        {
            double u = Math.Max(1e-9, Next()), v = Next();
            return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
        }
    }

    /// <summary>One packet of rounds in flight. It carries what it does when it hits, so ground guns can fire them too.</summary>
    public class Bullet
    {
        public int owner;          // the aircraft that fired it, or -1 - k for flak site k
        public int side;           // it hits aircraft on the other side
        public double damage, hitRadiusFt, dragPerSec, lifeSec;
        public Vec3d pos, vel;
        public double age;
        public double fireTime;   // battle time it left the guns
        public bool alive = true;
        public bool magnet;       // a magnet round (see Magnet): it curves toward the nearest enemy it passes
        /// <summary>The aircraft that blinked out of its way while it was in the air (see Specials): it can't hit that one. -1 none.</summary>
        public int missed = -1;
        public Bullet Copy() => (Bullet)MemberwiseClone();
    }

    /// <summary>
    /// A heat-seeking missile (a game liberty for a WW2 setting): a short motor burn, then it coasts and slows. It steers by
    /// proportional navigation at up to maxG, and loses its target for good if the target gets more than gimbalDeg off its nose
    /// (a hard break across it) or goes down; then it flies on unguided. It bursts within its hit radius (a proximity fuse).
    /// Numbers are estimates to tune by feel.
    /// </summary>
    public class Missile : Bullet
    {
        public int target = -1;
        /// <summary>The flare (its id) the seeker has been pulled onto instead of its target; -1 none.</summary>
        public int decoy = -1;
        /// <summary>How many flares its target has let go at it, and when the next may go (battle time): a pair at most.</summary>
        public int flaresDrawn;
        public double nextFlareAt;
        public double burnSec = 2.5, thrustFps2 = 700, maxG = 20, gimbalDeg = 40, nav = 4;
        /// <summary>
        /// A radar missile (see Radar) rather than a heat-seeker: it rides the shooter's radar, so it guides only while the
        /// shooter holds the target in its cone, and it is beaten by the notch and by chaff, never by flares.
        /// </summary>
        public bool radar;
        /// <summary>
        /// An anti-radiation missile (a HARM; flies as a radar missile): it homes on its target's radar emissions while that
        /// radar is on, so the notch and chaff mean nothing to it; switch the radar off for Radar.HarmMemorySec and it is lost.
        /// </summary>
        public bool arm;
        /// <summary>How long its target's radar has been off (a HARM).</summary>
        public double offSec;
        /// <summary>Who it was fired at (kept after it loses them, unlike target).</summary>
        public int aimedAt = -1;
        /// <summary>How long its target has held the notch (flown square across the missile's line of sight) without a break.</summary>
        public double notchSec;
        /// <summary>Chaff its target has let go at it, and when the next bundle may go (battle time).</summary>
        public int chaffDrawn;
        public double nextChaffAt;
        /// <summary>Why it lost its target, once it has (for the warnings and the replay).</summary>
        public MissileLoss lost;
        /// <summary>Still guided: on its target or on a flare.</summary>
        public bool Tracking => target >= 0 || decoy >= 0;

        /// <summary>Lose the target for good, saying why.</summary>
        public void Lose(MissileLoss why)
        {
            if (!Tracking) return;
            target = decoy = -1;
            lost = why;
        }

        /// <summary>Launch envelope: the target within this cone off the shooter's nose, between these ranges.</summary>
        public const double LockConeDeg = 30, MinRangeFt = 1200, MaxRangeFt = 9000;
        /// <summary>A heat-seeker needs the engine's heat: no lock from inside this cone off the target's nose (head-on).</summary>
        public const double NoLockNoseDeg = 80;

        public static Missile Make(int owner, int side, int target, Vec3d pos, Vec3d vel, double time) => new Missile
        {
            owner = owner, side = side, target = target, pos = pos, vel = vel, fireTime = time,
            damage = 8, hitRadiusFt = 30, dragPerSec = 0.05, lifeSec = 9,
        };

        /// <summary>
        /// A radar missile (a Sparrow): a longer burn, so a longer reach than the heat-seeker, a wider seeker and a bigger
        /// warhead. It needs the shooter's radar lock to launch and to guide (see Radar). Estimates to tune by feel.
        /// </summary>
        public static Missile MakeRadar(int owner, int side, int target, Vec3d pos, Vec3d vel, double time) => new Missile
        {
            owner = owner, side = side, target = target, aimedAt = target, pos = pos, vel = vel, fireTime = time, radar = true,
            damage = 9, hitRadiusFt = 35, dragPerSec = 0.04, lifeSec = 16, burnSec = 3.5, thrustFps2 = 650, maxG = 25, gimbalDeg = 60,
        };

        /// <summary>
        /// One step of flight: steer at what the seeker holds (the target, or the flare it was decoyed onto) if it still
        /// holds it, the motor while it burns, drag and gravity.
        /// </summary>
        public void Step(Vec3d targetPos, Vec3d targetVel, bool targetOk, double dt)
        {
            double speed = Math.Max(1, vel.Length);
            Vec3d dir = vel * (1 / speed);
            Vec3d acc = new Vec3d(0, 0, -Atmosphere.GFtps2);
            if (Tracking && targetOk)
            {
                Vec3d r = targetPos - pos;
                double range = Math.Max(1, r.Length);
                bool notched = false;
                if (radar && !arm && target >= 0)
                {
                    // the notch: the target flying square across the line of sight shows no closing speed; held long enough, it is gone
                    notchSec = Radar.Beaming(targetVel, r) ? notchSec + dt : 0;
                    notched = notchSec >= Radar.NotchHoldSec - 1e-9;
                }
                if (notched) Lose(MissileLoss.Notch);
                else if (Vec3d.Dot(r * (1 / range), dir) < Math.Cos(gimbalDeg * Math.PI / 180)) Lose(MissileLoss.Seeker);   // off the seeker: lost
                else
                {
                    Vec3d vr = targetVel - vel;
                    Vec3d omega = Vec3d.Cross(r, vr) * (1 / (range * range));   // the sight line's turn rate
                    Vec3d a = Vec3d.Cross(omega, vel) * nav;
                    a = a - dir * Vec3d.Dot(a, dir);                              // steering only, across the path
                    a = a + new Vec3d(0, 0, Atmosphere.GFtps2) - dir * (Atmosphere.GFtps2 * dir.z);   // and hold itself up against gravity
                    double max = maxG * Atmosphere.GFtps2, len = a.Length;
                    if (len > max) a = a * (max / len);
                    acc = acc + a;
                }
            }
            else if (Tracking) Lose(MissileLoss.Gone);
            if (age < burnSec) acc = acc + dir * thrustFps2;
            Vec3d v0 = vel;
            vel = (vel + acc * dt) * Math.Exp(-dragPerSec * dt);
            pos = pos + (v0 + vel) * (dt / 2);
            age += dt;
        }
    }

    /// <summary>Why a missile lost its target.</summary>
    public enum MissileLoss { None, Seeker, Gone, Flare, Notch, Radar, Chaff, Well, Blink, Cloud, Sun, Nothing }

    /// <summary>
    /// Radar and radar missiles, for jets only (a warbird has no radar: CombatNumbers.radarRangeFt 0), kept arcade simple.
    /// The radar sees every enemy inside its cone (ConeDeg off the nose, out to radarRangeFt) that isn't stealthy. It tracks
    /// one: the one asked for (TurnPlan.radarTarget) when it is in the cone, else the one it was tracking, else the one nearest
    /// the nose. Keep the same one in the cone for LockSec (one whole turn) and it is locked: a radar missile can go. The missile
    /// guides only while the shooter's radar still tracks that target in its cone (fire, and you must keep pointing at them),
    /// and the target beats it two ways. The notch: fly square across the missile's line of sight (within NotchBandDeg of 90
    /// degrees) for NotchHoldSec, and with no closing speed to see it loses you for good. Chaff: a pair of bundles goes at a
    /// radar missile closing inside ChaffWarnFt (unless held, with the flares), each with one chance to break it, a much
    /// better chance while you are in the notch.
    /// </summary>
    public static class Radar
    {
        public const double ConeDeg = 60, LockSec = 3;
        /// <summary>No radar missile inside this range (it needs room to arm and turn).</summary>
        public const double MinRangeFt = 1500;
        /// <summary>Once fired, the shooter's radar keeps the missile guided out to this times its range.</summary>
        public const double HoldRangeFactor = 1.25;
        public const double NotchBandDeg = 25, NotchHoldSec = 1.0;
        public const double ChaffWarnFt = 4000, ChaffGapSec = 0.35, ChaffBurnSec = 4;
        public const int ChaffPerMissile = 2;
        public const double ChaffChance = 0.2, ChaffChanceNotching = 0.7;

        /// <summary>How far the velocity is off square to the line of sight, degrees: 0 flying dead across it, 90 straight along it.</summary>
        public static double OffBeamDeg(Vec3d vel, Vec3d los)
        {
            double v = vel.Length, l = los.Length;
            if (v < 1 || l < 1) return 90;
            double c = Math.Abs(Vec3d.Dot(vel, los)) / (v * l);
            return Math.Asin(Math.Min(1, c)) * 180 / Math.PI;
        }

        /// <summary>In the notch: flying within NotchBandDeg of square across the line of sight (los from the missile to the target).</summary>
        public static bool Beaming(Vec3d vel, Vec3d los) => OffBeamDeg(vel, los) < NotchBandDeg;

        /// <summary>The chance one chaff bundle breaks a radar missile off a target that is (or isn't) in the notch.</summary>
        public static double ChaffBreak(bool notching) => notching ? ChaffChanceNotching : ChaffChance;

        // ---------- the Cloud Duel's radar (Battle.dopplerRadar) ----------

        /// <summary>
        /// The duel gives every plane a radar (DuelRangeFt, the F-4's APQ-120 figure) and radar missiles. Its radar is a
        /// Doppler radar: it sees a target by its speed toward or away from it, so a target flying square across its beam
        /// (within NotchBandDeg) fades into the clutter; held there for NotchHoldSec, the radar loses it and its missile with
        /// it. The track builds toward a lock only while the target sits within LockConeDeg of the nose (it searches the
        /// whole ConeDeg). A radar missile goes only inside ShotMaxFt: farther at a target coming at you than one running away.
        /// The duel's are long-range shots: the radar sees 60,000 ft (about 10 nautical miles), its missile burns as usual but
        /// flies DuelMissileLifeSec before it is spent (the jets' 16 s gave about 18,000 ft), so it reaches 36,000 ft at a
        /// target coming on and 20,000 ft at one running away.
        /// </summary>
        public const double DuelRangeFt = 60000, LockConeDeg = 20, DuelMissileLifeSec = 32;
        /// <summary>
        /// The duel's weapons lie in bands: guns close, the heat-seeker out to its 9,000 ft tail-on reach, and the radar
        /// missile only beyond that (no radar missile inside DuelMinShotFt), so each range has its weapon.
        /// </summary>
        public const double DuelMinShotFt = 9000;
        public const int DuelMissiles = 2, DuelChaff = 20, DuelHarms = 1;

        /// <summary>The farthest a radar missile is fired, ft: 36,000 at a target closing 500 ft/s or more, 20,000 at one running away as fast.</summary>
        public static double ShotMaxFt(double closingFps) => 28000 + 8000 * Math.Max(-1, Math.Min(1, closingFps / 500));

        /// <summary>
        /// What a Doppler radar at pos looking along fwd (unit) makes of a target at tPos flying tVel: inside its cone and
        /// reach and not beaming it. For the HUD's target boxes; the same rule Battle.TrackRadars picks a new target by.
        /// </summary>
        public static bool DopplerSees(Vec3d pos, Vec3d fwd, double reachFt, Vec3d tPos, Vec3d tVel)
        {
            Vec3d r = tPos - pos;
            double range = r.Length;
            if (range < 1 || range > reachFt) return false;
            if (Vec3d.Dot(r * (1 / range), fwd) < Math.Cos(ConeDeg * Math.PI / 180)) return false;
            return !Beaming(tVel, r);
        }

        /// <summary>
        /// The HARM (an anti-radiation missile; the Wild Weasel's weapon): it goes at an enemy radar that is switched on inside
        /// HarmConeDeg of the nose and HarmRangeFt (farther than a radar missile: it homes on the radar's own signal), and
        /// rides that signal in. The notch and chaff don't touch it. The radar's one answer is to switch off: HarmMemorySec
        /// dark and the HARM has nothing left to follow.
        /// </summary>
        public const double HarmConeDeg = 30, HarmRangeFt = 45000, HarmMemorySec = 1.0;

        /// <summary>A live chaff bundle's chance on a radar missile (Cloud Duel): far better in the notch, best in its last second (as a live flare's).</summary>
        public static double LiveChaffChance(bool notching, double rangeFt, double closingFps)
        {
            if (closingFps <= 1) return 0;
            double toGo = rangeFt / closingFps;
            double near = toGo <= Heat.LiveFlareFullSec ? 1 : toGo >= Heat.LiveFlareZeroSec ? 0 : (Heat.LiveFlareZeroSec - toGo) / (Heat.LiveFlareZeroSec - Heat.LiveFlareFullSec);
            return Heat.LiveFlareShare * near * ChaffBreak(notching);
        }
    }

    /// <summary>A bundle of chaff: a cloud of foil that blooms behind a jet, hangs and falls. It hits nothing; see Radar.</summary>
    public class Chaff : Bullet
    {
        public static Chaff Make(int owner, int side, Vec3d pos, Vec3d vel, double time) => new Chaff
        {
            owner = owner, side = side, pos = pos, vel = vel, fireTime = time,
            damage = 0, hitRadiusFt = 0, dragPerSec = 2.5, lifeSec = Radar.ChaffBurnSec,
        };
    }

    /// <summary>
    /// A flare: a magnesium candle let go behind an aircraft to decoy a heat-seeker. It burns far hotter than an engine for a
    /// few seconds while it slows and falls away; it hits nothing. Each one has one chance to pull a seeker off: see Heat.Lure.
    /// </summary>
    public class Flare : Bullet
    {
        public int id;
        public static Flare Make(int id, int owner, int side, Vec3d pos, Vec3d vel, double time) => new Flare
        {
            id = id, owner = owner, side = side, pos = pos, vel = vel, fireTime = time,
            damage = 0, hitRadiusFt = 0, dragPerSec = 1.2, lifeSec = Heat.FlareBurnSec,
        };
    }

    /// <summary>
    /// Heat as the missile's seeker sees it, in one unit: a piston fighter's engine at full throttle seen from dead astern is 1.
    /// The seeker's lock range grows with the square root of the heat it sees (an inverse-square sensor); a flare is hotter
    /// than an engine, so it can pull the seeker off, the more likely the cooler the aircraft looks. The IR view draws the same numbers.
    /// </summary>
    /// <summary>
    /// Guns that never run out but overheat (the Cloud Duel, Battle.gunHeatLimit). Each second on the trigger adds a second
    /// of heat; FullSec of it overheats them. Off the trigger they cool at CoolRate (a third: three seconds off for each one
    /// fired), so short bursts can go on all fight but holding the trigger through most of a 15 s stretch cooks them.
    /// Overheated, they are dead for LockSec (five turns) and come back cold.
    /// </summary>
    /// <summary>
    /// The Cloud Duel's weapon sets (Battle.weaponSets): only one is live at a time. Guns; the heat-seekers; the radar
    /// missiles; or the HARM. Changing set takes a whole turn, in which nothing fires.
    /// </summary>
    public enum WeaponSet { Guns, Heat, Radar, Harm }

    public static class WeaponSets
    {
        /// <summary>The set each plane starts the duel with.</summary>
        public const WeaponSet Start = WeaponSet.Guns;
        /// <summary>
        /// The enemy's choice by range to its target (ft), with gaps between the bands so it doesn't flip back and forth:
        /// guns inside GunsFt, the heat-seeker from HeatFromFt to HeatToFt, the radar set beyond RadarFromFt (Radar.DuelMinShotFt
        /// is where the radar missile's band starts). In a gap it keeps what it has. With no radar missiles left, it takes the
        /// HARM out there when the target's radar is on.
        /// </summary>
        public const double GunsFt = 2500, HeatFromFt = 3500, HeatToFt = 8500, RadarFromFt = 10000;

        public const int Count = 4;
        public static string Name(WeaponSet s) => s == WeaponSet.Guns ? "GUNS" : s == WeaponSet.Heat ? "IR" : s == WeaponSet.Radar ? "RADAR" : "HARM";
    }

    public static class GunHeat
    {
        public const double FullSec = 5, CoolRate = 1.0 / 3, LockSec = 15;
    }

    public static class Heat
    {
        public const double FlareHeat = 1.6, FlareBurnSec = 3.5;
        /// <summary>The motor while it burns, and the hot body after.</summary>
        public const double MissileBurnHeat = 3, MissileCoastHeat = 0.5;
        /// <summary>A seeker on someone within this range makes its target's flares go (unless they are held), two, this far apart.</summary>
        public const double FlareWarnFt = 3000, FlareGapSec = 0.35;
        public const int FlaresPerMissile = 2;
        /// <summary>The best chance a single flare has of pulling a seeker off (against a cold target).</summary>
        public const double LureMax = 0.9;

        /// <summary>How much of the engine heat shows from a direction: all of it from astern, a quarter from ahead.</summary>
        /// <param name="fwd">The aircraft's nose (unit).</param><param name="toEye">From the aircraft toward the seeker (unit).</param>
        public static double Aspect(Vec3d fwd, Vec3d toEye)
        {
            double behind = (1 - Vec3d.Dot(fwd, toEye)) / 2;   // 1 dead astern, 0 dead ahead
            return 0.25 + 0.75 * behind * behind;
        }

        /// <summary>The engines' heat from astern for a throttle, WEP (the afterburner) and the rocket.</summary>
        public static double Engine(CombatNumbers c, double throttle, bool wep, bool rocket)
        {
            double t = Math.Max(0, Math.Min(1, throttle));
            return (c.heatIdle + (c.heatFull - c.heatIdle) * t) * (wep ? c.heatWep : 1) + (rocket ? 2 : 0);
        }

        /// <summary>
        /// The Cloud Duel's heat by angle, sharper than Aspect: the whole rear cone, out to HotConeDeg off the tail (the 4:30
        /// to 7:30 positions behind), sees the full exhaust heat, so the rear quarters are as hot as dead astern; from there it
        /// falls away fast to ColdShare at ColdFromDeg off the tail (45° off the nose) and ahead. Abeam (3 or 9 o'clock) about
        /// half shows. So where you sit matters: from the rear quarters you can shoot a cool plane, and nose-on it barely shows.
        /// </summary>
        public const double HotConeDeg = 45, ColdFromDeg = 135, ColdShare = 0.15;

        /// <param name="fwd">The aircraft's nose (unit).</param><param name="toEye">From the aircraft toward the seeker (unit).</param>
        public static double DuelAspect(Vec3d fwd, Vec3d toEye)
        {
            double offTail = Math.Acos(Math.Max(-1, Math.Min(1, -Vec3d.Dot(fwd, toEye)))) * 180 / Math.PI;
            if (offTail <= HotConeDeg) return 1;
            if (offTail >= ColdFromDeg) return ColdShare;
            double c = Math.Cos((offTail - HotConeDeg) / (ColdFromDeg - HotConeDeg) * Math.PI / 2);
            return ColdShare + (1 - ColdShare) * c * c;
        }

        /// <summary>An aircraft's heat as seen from eye (by DuelAspect when duel is set, else Aspect).</summary>
        public static double Of(FlightModel m, CombatNumbers c, Vec3d eye, bool duel = false)
        {
            Vec3d r = eye - m.state.pos;
            double len = r.Length;
            double asp = len < 1 ? 1 : duel ? DuelAspect(m.Forward, r * (1 / len)) : Aspect(m.Forward, r * (1 / len));
            return Engine(c, m.throttle, m.wepOn, m.RocketBurning) * asp;
        }

        /// <summary>A flare's heat at an age: flaring up in a tenth of a second, then fading as it burns down.</summary>
        public static double Flare(double age) => age < 0 || age > FlareBurnSec ? 0
            : FlareHeat * Math.Min(1, age / 0.1) * (1 - 0.6 * age / FlareBurnSec);

        /// <summary>A missile's heat at an age.</summary>
        public static double Missile(double age, double burnSec) => age < burnSec ? MissileBurnHeat : MissileCoastHeat;

        /// <summary>The seeker's lock range on something this hot (Missile.MaxRangeFt for a heat of 1).</summary>
        public static double LockRangeFt(double heat) => Ooda.Turn.Core.Missile.MaxRangeFt * Math.Max(0.6, Math.Min(1.5, Math.Sqrt(Math.Max(0, heat))));

        /// <summary>
        /// Live flares (popped by hand during the playout, the Cloud Duel): one popped while the missile is this many seconds
        /// or less from arriving gets the full lure; popped earlier its chance falls away to nothing at LiveFlareZeroSec, as
        /// the seeker watches the flare fall behind. Each one gets LiveFlareShare of the usual lure, so mashing helps but
        /// drains the bucket, and a cool, turning target does far better than a hot one tail-on (ColourLure: a plane that
        /// glows redder than the flare holds the seeker hard).
        /// </summary>
        public const double LiveFlareFullSec = 1.0, LiveFlareZeroSec = 3.0, LiveFlareShare = 0.5;

        /// <summary>The chance one live flare pulls a seeker off a target that looks this hot to it, at this range and closing speed (ft/s).</summary>
        public static double LiveFlareChance(double targetHeat, double rangeFt, double closingFps)
        {
            if (closingFps <= 1) return 0;   // not closing: it isn't coming, and the flare means nothing to it
            double toGo = rangeFt / closingFps;
            double near = toGo <= LiveFlareFullSec ? 1 : toGo >= LiveFlareZeroSec ? 0 : (LiveFlareZeroSec - toGo) / (LiveFlareZeroSec - LiveFlareFullSec);
            return LiveFlareShare * near * ColourLure(targetHeat);
        }

        /// <summary>
        /// The Cloud Duel's colour heat scale. A flare reads as ColourFlareHeat (orange on the IR view). A plane that looks
        /// hotter than that to the seeker shows red, and blazing red past ColourBlazing times it; cooler, it fades through
        /// yellow and green to blue. A piston fighter tail-on at full throttle (heat 1, 1.2 with WEP) reads red, blazing red with WEP; throttled
        /// back (0.5) or seen from the side it reads green to blue. Fitted so a hot plane needs about twice the flares of a
        /// cool one (DuelCheck prints the odds).
        /// </summary>
        public const double ColourFlareHeat = 0.85, ColourBlazing = 1.4;

        /// <summary>
        /// The chance a flare pulls a seeker off a target that looks this hot, on the colour scale (Cloud Duel). Steeper than
        /// Lure: the flare competes with the plane on heat squared, so a plane glowing redder than the flare holds the seeker
        /// hard, and one cooler than the flare loses it easily. 0.38 at full throttle tail-on, 0.30 with WEP, 0.67 at idle (a P-51).
        /// </summary>
        public static double ColourLure(double targetHeat)
        {
            double f = ColourFlareHeat * ColourFlareHeat, h = Math.Max(0, targetHeat);
            return LureMax * f / (f + h * h);
        }

        /// <summary>A flare's heat at an age on the colour scale (orange when fresh, cooling as it burns down).</summary>
        public static double ColourFlare(double age) => Flare(age) * (ColourFlareHeat / FlareHeat);

        /// <summary>Words for where a heat sits on the colour scale: what the IR view shows it as.</summary>
        public static string ColourName(double heat)
        {
            double x = heat / ColourFlareHeat;
            return x >= ColourBlazing ? "BLAZING RED" : x >= 1.08 ? "RED" : x >= 0.92 ? "ORANGE" : x >= 0.72 ? "YELLOW" : x >= 0.45 ? "GREEN" : "BLUE";
        }

        /// <summary>The chance a fresh flare pulls a seeker off a target that looks this hot to it.</summary>
        public static double Lure(double targetHeat) => LureMax * FlareHeat / (FlareHeat + Math.Max(0, targetHeat));
    }

    /// <summary>
    /// A packet that struck: where it entered the target's hit sphere (its own frame: x right, y forward, z up, ft), the
    /// system it struck (a SystemId, or -1 for a blast that wears them all), how much it wore it (wear, a share of the
    /// system), and whether it brought the target down.
    /// </summary>
    public struct HitEvent
    {
        public double time;
        public int shooter, target;   // shooter: an aircraft, or -1 - k for flak site k
        public double damage;
        public int system;
        public double wear;
        public bool downed;
        public Vec3d pos, local;
        public double fireTime;
    }

    /// <summary>One moment of one aircraft, for playback.</summary>
    public struct AircraftFrame
    {
        public double time;
        public Vec3d pos, vel, up;
        public double alphaDeg, g, throttle;
        /// <summary>Independent engine throttles (0..1, left to right) for multi-engine propeller RPM playback.</summary>
        public double eng1, eng2, eng3, eng4;
        public bool firing, stalled, departed, down;
        public bool rocket, brake;   // the rocket burning, the speed brake out
        public bool wep;             // war emergency power in (a jet's afterburner lit)
        public bool ram, cloaked;
        /// <summary>The heat blade's build toward the sonic boom, 0 to 1 (white hot at 1), and whether it has broken the barrier.</summary>
        public double ramHeat;
        public bool sonic;
        /// <summary>The ricochet shield is up (see Specials): rounds bounce off it.</summary>
        public bool mirror;
        /// <summary>The pilot's G stress, 0 to 1 (1 blacked out: G-LOC); see FlightModel.GreyOut.</summary>
        public double greyOut;
        /// <summary>A grapple's line tugging on it, in G (felt by the pilot on top of the wing's G).</summary>
        public double tugG;
        /// <summary>The rime on the airframe, 0 to 1 (a snow cloud; see Systems.rime).</summary>
        public double rime;
        /// <summary>The pilot has bailed out: when (battle time; meaningless while bailed is false), from where and how fast.</summary>
        public bool bailed;
        public double bailAt;
        public Vec3d bailPos, bailVel;
        /// <summary>Where the nose points (it leaves the path in vertical flight: a tail slide, a hammerhead); zero in an old recording: along vel.</summary>
        public Vec3d nose;
        /// <summary>The aircraft blinked (see Specials) in the step that ends at this frame: it jumped here from the frame before.</summary>
        public bool blink;
        /// <summary>Came out of a portal in the step that ends here (the jump from the frame before is not flown).</summary>
        public bool warped;
        /// <summary>
        /// The heat-seeker's lock (Cloud Duel; see Seeker.Watch): what it sees in its cone (irStatus; None and the rest are
        /// meaningless), the enemy nearest the nose there (irSeen), the one it is locking or locked on (irLockTarget, -1
        /// none) and how long it has held it (irLockSec), the range to irSeen and how far away the seeker could take it
        /// (ft), and the lock light.
        /// </summary>
        /// <summary>
        /// The radar (Cloud Duel and jets): switched on, whom it tracks (-1 no one; meaningless with radarOn false), whether
        /// that is a lock, and how long the tracked one has beamed it (the Doppler notch, s).
        /// </summary>
        public bool radarOn, radarLocked;
        public int radarTrack;
        public double radarBeam;
        public Seeker.Status irStatus;
        public int irSeen, irLockTarget;
        public double irLockSec, irRangeFt, irReachFt;
        public Seeker.Light irLight;
        /// <summary>The nose along vel when it isn't recorded.</summary>
        public Vec3d Nose => nose.Length > 0.5 ? nose : vel.Normalized;    // the heat blade glowing; stealthy (unseen by the other side)
    }

    /// <summary>A sonic boom (see Specials): who broke the barrier, at which frame of the turn, where and flying which way.</summary>
    public class BoomEvent
    {
        public int owner, frame;
        public Vec3d pos, dir;
    }

    /// <summary>A plane the sonic boom shoved off course: by whose boom, at which frame, and the change in its velocity (ft/s).</summary>
    public class BoomShoveEvent
    {
        public int owner, target, frame;
        public Vec3d pos, dv;
    }

    /// <summary>One packet's path through a turn, for drawing tracers: a point for each frame from startFrame.</summary>
    public class Trace
    {
        public int owner, startFrame;
        public System.Collections.Generic.List<Vec3d> points = new System.Collections.Generic.List<Vec3d>();
        public bool hit;
        public bool missile;      // a missile's smoke trail rather than a tracer
        public bool radar;        // that missile is radar guided
        public bool arm;          // that missile is a HARM, homing on a radar (radar is set too)
        public bool chaff;        // a chaff cloud (kept in TurnResult.chaff)
        public bool mine;         // a balloon mine's drift (kept in TurnResult.mines); hit: it went off
        public bool well;         // a gravity well's drift (kept in TurnResult.wells)
        public bool magnet;       // a magnet round's path (see Magnet): drawn with a violet tint
        public bool shell;        // a heavy flak shell's flight (FlakShell): no tracer; burst: it went off at its last point
        public bool burst;
        public bool bubble;       // a time slow bomb's flight and bubble (kept in TurnResult.bubbles)
        public bool tether;       // a grapple's line (a TetherTrace, kept in TurnResult.tethers): points are the hooker's end
        public bool snow;         // a snow cloud's drift (kept in TurnResult.snow)
        public bool flip;         // a gravity flip's bubble (kept in TurnResult.flips)
        /// <summary>A portal pair (kept in TurnResult.portals): points are entry A each frame; its twin, and the faces, here.</summary>
        public bool portal;
        public Vec3d portalB, portalFaceA, portalFaceB;
        public double age0;       // how old the round (missile, flare) was at startFrame, s
        /// <summary>The round bounced off a ricochet shield (see Specials) at points[bounceAt], -1 never; from there it is the shield's (bouncer).</summary>
        public int bounceAt = -1, bouncer = -1;
        /// <summary>
        /// Recorded runs only: the closest the packet came to an opposing aircraft (ft), against the target it came
        /// nearest to hitting (closestTarget, -1 none), and that pass's hit distance (the round's hit radius plus the target's size).
        /// </summary>
        public double closestFt = double.PositiveInfinity, reachFt = 1;
        public int closestTarget = -1;
        /// <summary>A near miss: it did not hit, but passed within twice the hit distance.</summary>
        public bool Near => !hit && closestTarget >= 0 && closestFt <= 2 * reachFt;
        public Vec3d? At(int frame) => frame >= startFrame && frame - startFrame < points.Count ? points[frame - startFrame] : (Vec3d?)null;
    }

    /// <summary>
    /// A grapple's line through a turn (see Tether): owner hooked target; from startFrame to the last frame it held (points has
    /// one per frame, the owner's end; tensionG the pull along it each frame, in G on the lighter of the two). snapFrame is the
    /// frame it snapped in a violent yank (-1 it didn't), with each end's jolt, in ft/s of sudden change in speed.
    /// </summary>
    public class TetherTrace : Trace
    {
        public int target = -1;
        public System.Collections.Generic.List<float> tensionG = new System.Collections.Generic.List<float>();
        public int snapFrame = -1;
        public double jolt0, jolt1;
        /// <summary>Hooked in this turn (rather than out already when it began).</summary>
        public bool hookedNow;
        /// <summary>Cut by its owner (rather than snapping, running out or one end going down).</summary>
        public bool cut;
        public int EndFrame => startFrame + points.Count - 1;
        public float TensionAt(int frame) => frame >= startFrame && frame - startFrame < tensionG.Count ? tensionG[frame - startFrame] : 0f;
    }
}
