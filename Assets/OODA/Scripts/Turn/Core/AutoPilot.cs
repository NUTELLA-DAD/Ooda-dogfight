using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// One aircraft's orders for one movement turn: where the nose should point when the turn ends,
    /// the throttle, and when the guns fire (seconds into the turn; no burst when end is not after start).
    /// </summary>
    public struct TurnPlan
    {
        public Vec3d aim;          // unit, world frame: the flight path wanted at the end of the turn
        public double throttle;    // 0..1
        public bool wep;           // war emergency power (with the throttle full)
        /// <summary>Light the rocket at the start of the turn (if it is ready): a few seconds of hard shove, then a long cool-down.</summary>
        public bool rocket;
        /// <summary>The speed brake out all turn.</summary>
        public bool brake;
        public double burstStart, burstEnd;
        /// <summary>Fire one missile this turn, the first moment a target is inside the lock cone and range (missileTarget, or the nearest).</summary>
        public bool missile;
        public int missileTarget;  // aircraft index; -1 any (the one nearest the nose)
        /// <summary>
        /// Fire the missile by hand (the Cloud Duel; see Seeker): with missile set, it leaves at missileAt seconds into the
        /// turn whatever is ahead, and its seeker takes the hottest thing in its cone then. Off, it launches by itself the
        /// first moment a target is in the lock cone, as above (the AI pilots fly that way).
        /// </summary>
        public bool missileManual;
        /// <summary>When a missile fired by hand leaves, seconds into the turn (past the turn's end, at its last moment).</summary>
        public double missileAt;
        /// <summary>
        /// Fire one radar missile this turn, the first moment the radar is locked (Radar: the same target held in the cone for
        /// a whole turn). It then guides only while the radar keeps that target in its cone.
        /// </summary>
        public bool radarMissile;
        /// <summary>Who the radar should track (aircraft index) when they are in its cone; anyone else it keeps or picks itself.</summary>
        public int radarTarget;
        /// <summary>Radar switched off this turn (Battle.radarOn): it sees nothing and locks nothing, but a HARM can't home on it.</summary>
        public bool radarOff;
        /// <summary>
        /// Fire an anti-radiation missile (a HARM, see Radar.Harm*) this turn, the first moment an enemy radar that is
        /// switched on is inside its cone and range. It homes on that radar while it stays on.
        /// </summary>
        public bool harm;
        /// <summary>
        /// With Battle.weaponSets (the Cloud Duel): change to this weapon set this turn, 1 + (int)WeaponSet (1 to 4); 0 keeps the
        /// set. A change takes the whole turn, and nothing fires in it.
        /// </summary>
        public int switchTo;
        /// <summary>Hold the flares (and the chaff) this turn. By default they go by themselves, a pair at each missile that closes in.</summary>
        public bool holdFlares;
        /// <summary>
        /// Live flares (the Cloud Duel): this plane's flares never go by themselves; they go only at flareTimes, the moments
        /// (seconds into the turn) its pilot pressed for them while the turn played (see Heat.LiveFlareChance).
        /// </summary>
        public bool liveFlares;
        /// <summary>When live flares go, seconds into the turn, earliest first; null for none.</summary>
        public double[] flareTimes;
        /// <summary>Let a balloon mine go behind you this turn, mineAt seconds into it (see Specials).</summary>
        public bool mine;
        /// <summary>When in the turn the mine goes, in seconds from its start (0, the start, by default; past the turn's end, at its last moment).</summary>
        public double mineAt;
        /// <summary>Throw a gravity well ahead and into your turn this turn, wellAt seconds into it (see Specials).</summary>
        public bool well;
        /// <summary>When in the turn the well is thrown, in seconds from its start.</summary>
        public double wellAt;
        /// <summary>Throw a time slow bomb at the nearest threat this turn, slowAt seconds into it (see Specials).</summary>
        public bool slow;
        /// <summary>When in the turn the slow bomb is thrown, in seconds from its start.</summary>
        public double slowAt;
        /// <summary>Blink this turn: jump a short hop ahead along the planned path, blinkAt seconds into it (see Specials).</summary>
        public bool blink;
        /// <summary>When in the turn the blink goes, in seconds from its start.</summary>
        public double blinkAt;
        /// <summary>
        /// The grapple (see Specials): from grappleAt seconds into the turn, hook the first enemy in reach ahead (missileTarget
        /// first) on a line. With a line of yours already out, it cuts that line at grappleAt instead (let go at the end of a swing).
        /// </summary>
        public bool grapple;
        public double grappleAt;
        /// <summary>Let go a snow cloud round you this turn, snowAt seconds into it (see Specials).</summary>
        public bool snow;
        /// <summary>When in the turn the snow cloud goes, in seconds from its start.</summary>
        public double snowAt;
        /// <summary>Lay a jet stream this turn, laneAt seconds into it: a wind lane along your arrow, or with laneBack back down your path at a tailer (see JetStream).</summary>
        public bool lane, laneBack;
        /// <summary>When in the turn the jet stream is laid, in seconds from its start.</summary>
        public double laneAt;
        /// <summary>Set off a gravity flip at the start of the turn: everyone near you but you falls up for two turns (see Specials).</summary>
        public bool flip;
        /// <summary>Open a portal pair this turn, portalAt seconds into it (see Specials and Portal).</summary>
        public bool portal;
        public double portalAt;
        /// <summary>Where the entry opens and the way it faces (world); a zero face: on your path, just ahead, facing along it.</summary>
        public Vec3d portalEntry, portalEntryFace;
        /// <summary>Where the exit opens and the way it faces (world; zero: your way).</summary>
        public Vec3d portalExit, portalExitFace;
        /// <summary>
        /// Bombs (see Bombing and Strike): with bombHand, this plane's bombardier is the player's: its bombs go only when
        /// the plan says, a stick at bombAt seconds into the turn if bomb is set (past the turn's end, at its last moment).
        /// Without bombHand the plane's own bombardier drops by its bombsight. A route or formation flies the plane all the
        /// same: these three are taken from the plan given for it even then.
        /// </summary>
        public bool bomb, bombHand;
        public double bombAt;
        /// <summary>The heat blade: red hot all turn, guns cold; any enemy you fly through is cut in half (see Specials).</summary>
        public bool ram;
        /// <summary>Go stealthy at the start of the turn: unseen for two turns, until you fire (see Specials).</summary>
        public bool cloak;
        /// <summary>Set off the jammer at the start of the turn: the enemies near you see scrambled ghosts for two turns (see Specials).</summary>
        public bool jam;
        /// <summary>Raise the ricochet shield at the start of the turn: rounds bounce off you all turn (see Specials).</summary>
        public bool mirror;
        /// <summary>The rudder pedals held all turn (-1 full left to 1 full right), with the arrow; the timeline sets its own.</summary>
        public double rudder;
        public bool hold;          // fly on with the stick where it is instead (the "keeps doing what it's doing" projection)
        public double overpull;    // 0..1: the arrow past the ring; the stick goes that far beyond the stall line toward full aft
        /// <summary>The turn's timeline instead of the arrow: points that each change some settings from their time on (see Mark, StateAt).</summary>
        public Mark[] marks;
        /// <summary>Manual bomber defensive gunners (Bomber Defense mode): fire along gunnerAim (unit world direction) between gunnerStart and gunnerEnd seconds into the turn.</summary>
        public bool gunnerFire;
        public Vec3d gunnerAim;
        public double gunnerStart, gunnerEnd;
        /// <summary>Independent 4-engine bomber throttles (0..1, outer-left to outer-right). When hasEngines is true, their average drives thrust and their imbalance yaws the bomber.</summary>
        public bool hasEngines;
        public double eng1, eng2, eng3, eng4;

        public bool HasMarks => marks != null && marks.Length > 0;

        public bool Fires(double t) => burstEnd > burstStart && t >= burstStart && t < burstEnd;
        public bool FiresGunner(double t) => gunnerFire && gunnerEnd > gunnerStart && t >= gunnerStart && t < gunnerEnd && gunnerAim.Length > 0.1;

        public static TurnPlan Straight(FlightModel m) => new TurnPlan { aim = m.Forward, throttle = 1 };
        public static TurnPlan Holding() => new TurnPlan { hold = true };

        public FlightControls ControlsFor(FlightModel m) => ControlsFor(m, 0);

        /// <summary>The stick at t seconds into the turn.</summary>
        public FlightControls ControlsFor(FlightModel m, double t)
        {
            if (hold) return AutoPilot.Hold(m);
            double effThrottle = hasEngines ? 0.25 * (eng1 + eng2 + eng3 + eng4) : throttle;
            Vec3d effAim = aim;
            if (hasEngines && !HasMarks && !m.Departed)
            {
                double asymCmd = (eng1 * 1.0 + eng2 * 0.55) - (eng3 * 0.55 + eng4 * 1.0);
                if (Math.Abs(asymCmd) > 0.02)
                {
                    // Differential engine power pulls the path toward the slower wing (cutting right engines swings right)
                    double yawRad = asymCmd * 10.0 * Math.PI / 180.0;
                    Vec3d r = Vec3d.Cross(aim, m.Up);
                    if (r.Length > 1e-6) effAim = (aim * Math.Cos(yawRad) + r.Normalized * Math.Sin(yawRad)).Normalized;
                }
            }
            FlightControls c;
            if (!HasMarks) c = AutoPilot.Controls(m, effAim, effThrottle, wep, overpull);
            else
            {
                var s = StateAt(t);
                c = s.bankDeg == null ? AutoPilot.HoldBankAndPull(m, s.g, hasEngines ? effThrottle : s.throttle, s.wep)
                                      : AutoPilot.BankAndPull(m, s.bankDeg.Value, s.g, hasEngines ? effThrottle : s.throttle, s.wep);
                if (!m.Departed) c.yaw = s.rudder;
            }
            if (!HasMarks && rudder != 0 && !m.Departed) c.yaw = Math.Max(-1, Math.Min(1, rudder));   // the pedals, with the arrow
            if (hasEngines)
            {
                c.hasEngines = true;
                c.eng1 = eng1; c.eng2 = eng2; c.eng3 = eng3; c.eng4 = eng4;
                c.throttle = effThrottle;
            }
            c.rocket = rocket && t < 0.1;   // lit at the start of the turn, or not this turn
            c.brake = brake;
            return c;
        }

        /// <summary>
        /// Everything in force at t: each point sets only what it names, the rest carries on from the point before.
        /// Before any point names them: wings held where they are, 1 G, the plan's throttle and WEP, no rudder.
        /// </summary>
        public MarkState StateAt(double t)
        {
            var s = new MarkState { g = 1, throttle = throttle, wep = wep };
            if (marks == null) return s;
            foreach (var k in Sorted())
            {
                if (k.time > t + 1e-9) break;
                s.Apply(k);
            }
            return s;
        }

        /// <summary>The marks by time.</summary>
        public Mark[] Sorted()
        {
            var a = (Mark[])marks.Clone();
            Array.Sort(a, (x, y) => x.time.CompareTo(y.time));
            return a;
        }
    }

    /// <summary>
    /// One point on the turn's timeline: from time (s into the turn) on, whatever it names. A null field leaves
    /// that setting as it was. Bank is right positive from wings level; rudder -1..1 (+ right pedal).
    /// </summary>
    public struct Mark
    {
        public double time;
        public double? bankDeg, g, throttle, rudder;
        public bool? wep;
        public Mark(double time, double bankDeg, double g) : this() { this.time = time; this.bankDeg = bankDeg; this.g = g; }
        public Mark(double time) : this() { this.time = time; }
        public bool Empty => bankDeg == null && g == null && throttle == null && rudder == null && wep == null;
    }

    /// <summary>The settings in force at one moment of a timeline.</summary>
    public struct MarkState
    {
        public double? bankDeg;   // null: wings held where they are
        public double g, throttle, rudder;
        public bool wep;

        public void Apply(Mark k)
        {
            if (k.bankDeg != null) bankDeg = k.bankDeg;
            if (k.g != null) g = k.g.Value;
            if (k.throttle != null) throttle = k.throttle.Value;
            if (k.rudder != null) rudder = k.rudder.Value;
            if (k.wep != null) wep = k.wep.Value;
        }
    }

    /// <summary>
    /// Flies a FlightModel toward a wanted flight path the way a good pilot would: roll the lift onto the
    /// turn, pull to the stall line, and ease off as the nose arrives. Asked to overpull (the arrow past
    /// the ring), it hauls the stick beyond the stall line: the wing stalls, the turn mushes and, held long
    /// enough, it departs into a spin. Departed without an overpull order, it flies the spin recovery. It works the real stick, so everything the free-flight model does (G onset, roll
    /// acceleration, energy bleed in the turn) shows in the result.
    /// </summary>
    public static class AutoPilot
    {
        /// <summary>How quickly the nose is brought onto the aim in its last few degrees (s): bigger is gentler.</summary>
        public const double SettleSec = 0.2;
        /// <summary>The share of the stall line the autopilot will use: the last bit is buffet, not turn.</summary>
        public const double StallMargin = 0.97;
        /// <summary>How far ahead (s), on top of the time the G onset takes to build, the nose's swing is judged when easing off onto the aim.</summary>
        public const double LeadSec = 0.05;
        /// <summary>
        /// The share of the G onset rate counted on when easing off onto the aim (the rest is margin). Fitted with the lead
        /// against arrows all round the ring for five types at 150 to 450 KIAS: 0.7 lands the nose within a degree on average
        /// and 5 degrees at worst, with about a third of a degree of overshoot.
        /// </summary>
        public const double BrakeShare = 0.7;
        /// <summary>A push (negative G) is used for lift wanted below the wings when it needs no more than this share of the negative G the wing gives.</summary>
        public const double PushShare = 0.8;
        /// <summary>With the stick last asking under this G the aircraft counts as already pushing, so it keeps pushing rather than rolling over halfway.
        /// (Rolling to pull never asks under 0.2 G, so this tells the two apart.)</summary>
        public const double PushHoldG = 0.15;
        /// <summary>Within this many degrees of the aim the roll eases off following the correction, so the wings settle instead of rocking.</summary>
        public const double RollFadeDeg = 4;

        public static FlightControls Controls(FlightModel m, Vec3d aim, double throttle, bool wep, double overpull = 0)
        {
            var n = m.numbers;
            if (m.Departed && overpull < 0.5) return Recovery(m);
            // Vertical flight (out of speed nose high): the stick is left alone, the slide or the rudder does the rest;
            // an arrow pulled into the overpull band holds it back, so it falls over onto its back
            if (m.vertical) return new FlightControls { pitch = overpull > 0 ? Math.Min(1, overpull) : 0, throttle = throttle, wep = wep };
            Vec3d fwd = m.Forward, up = m.Up, right = m.Right;
            double v = m.state.vel.Length;

            // The turn wanted: the angle still to go, closed at a rate that settles without overshoot
            double cosA = Math.Max(-1, Math.Min(1, Vec3d.Dot(fwd, aim)));
            double angle = Math.Acos(cosA);
            Vec3d w = aim - fwd * cosA;
            double wl = w.Length;
            Vec3d wHat = wl > 1e-9 ? w / wl : up;
            // The G takes time to come off (the onset rate), so the turn is closed at the rate that can still be
            // stopped on the aim: like braking to a line. Near the end, a plain proportional close.
            double brake = BrakeShare * n.gOnsetGps * Atmosphere.GFtps2 / Math.Max(v, 1);   // rad/s^2 of turn the unload takes off
            Vec3d gravPerp = Vec3d.Up - fwd * fwd.z;               // what the wing must carry to fly straight (G, square to the path)
            // The nose is already swinging toward the aim, and the G cannot start coming off at once (the onset rate has to
            // build first), so judge the stop from where the nose will be a moment from now: without this it overshot,
            // then rolled over to pull back the other way, and the wings rocked at the end of every turn.
            double closing = (m.g * Vec3d.Dot(up, wHat) - Vec3d.Dot(gravPerp, wHat)) * Atmosphere.GFtps2 / Math.Max(v, 1);  // rad/s
            double lead = LeadSec + n.gOnsetGps / Math.Max(1, n.gOnsetAccelGps2);
            double ahead = Math.Max(0, angle - Math.Max(0, closing) * lead);
            double rate = Math.Min(Math.Sqrt(2 * brake * ahead), ahead / SettleSec);  // rad/s

            // The lift that gives that turn and holds the path against gravity (in G, square to the path)
            Vec3d lift = gravPerp + wHat * (rate * v / Atmosphere.GFtps2);

            // Roll the lift vector over to it; pull what lies along the wings' up now (unloads while rolling). In the last
            // few degrees the roll follows less and less of the correction (the wings settle level for the path instead):
            // rolling is slow, and chasing a fraction of a degree sideways with it swung the wings back and forth.
            Vec3d liftRoll = gravPerp + wHat * (rate * v / Atmosphere.GFtps2 * Math.Min(1, angle / (RollFadeDeg * Math.PI / 180)));
            double rollErr = Math.Atan2(Vec3d.Dot(liftRoll, right), Vec3d.Dot(liftRoll, up));
            double liftMag = lift.Length;
            double gWant = Vec3d.Dot(lift, up);
            if (liftMag < 0.3) rollErr = 0;                        // nothing much asked: leave the wings alone

            double kias = m.Kias;
            double hi = m.AvailableG * StallMargin;   // the plane's own: rime on the wing brings it in
            double lo = m.AvailableNegG * StallMargin;
            // Lift wanted below the wings: push instead of rolling over, as a pilot does to put the nose down a little or
            // to bunt, when the wing can give that much negative G (already pushing, keep pushing). Otherwise roll the
            // lift over and pull, and pulling through a big roll error is wasted.
            if (Math.Abs(rollErr) > Math.PI / 2)
            {
                bool pushing = m.gAsked < PushHoldG;   // the stick it was given last step: already pushing
                if (liftMag <= -lo * PushShare || pushing) rollErr -= Math.PI * Math.Sign(rollErr);
                else gWant = Math.Max(gWant, 0.2);   // rolling over to pull: unloaded, not pushing, on the way round
            }
            gWant = Math.Max(lo, Math.Min(hi, gWant));

            double pitch = gWant >= 1 ? (gWant - 1) / (n.maxG - 1) : -(1 - gWant) / (1 - n.minG);
            // Overpull: only when pulling (the lift roughly where it is wanted), the stick goes on past the stall line
            if (overpull > 0 && Math.Abs(rollErr) < Math.PI / 4 && pitch > 0)
                pitch += (1 - pitch) * Math.Max(0, Math.Min(1, overpull));

            // Roll rate wanted: stop on the error with the roll acceleration available
            double maxRate = Math.Max(1, n.MaxRollRateDps(m.Ktas));
            double accel = n.maxRollRateDps / n.rollFullRateSec;
            double errDeg = rollErr * 180 / Math.PI;
            double wantRate = Math.Sign(errDeg) * Math.Min(maxRate, Math.Sqrt(2 * accel * 0.5 * Math.Abs(errDeg)));
            wantRate = Math.Max(-maxRate, Math.Min(maxRate, wantRate + errDeg * 2)); // a little proportional on the last degrees

            return new FlightControls
            {
                pitch = pitch,
                roll = Math.Max(-1, Math.Min(1, wantRate / maxRate)),
                yaw = 0,
                throttle = throttle,
                wep = wep,
            };
        }

        /// <summary>The aircraft's bank: the wings' tilt from level around the flight path, degrees, right wing down positive.</summary>
        public static double BankDeg(FlightModel m) => BankDeg(m.Forward, m.Up);

        /// <summary>The bank of wings whose flight path is f and lift line is up: right positive, from wings level.</summary>
        public static double BankDeg(Vec3d f, Vec3d up)
        {
            Vec3d rl = Vec3d.Cross(f, Vec3d.Up);
            if (rl.Length < 1e-6) return 0;                       // straight up or down: no bank to speak of
            rl = rl.Normalized;
            Vec3d ul = Vec3d.Cross(rl, f);
            return Math.Atan2(Vec3d.Dot(up, rl), Vec3d.Dot(up, ul)) * 180 / Math.PI;
        }

        /// <summary>
        /// The pilot's own hands: roll to a bank angle and hold it, and pull a G. Asked for more G than the wing has
        /// at this speed, the stick goes past the stall line, the same as an overpull. Departed, it flies the
        /// recovery unless the G asked is past the stall line (holding it in).
        /// </summary>
        public static FlightControls BankAndPull(FlightModel m, double bankDeg, double g, double throttle, bool wep)
        {
            var n = m.numbers;
            double avail = m.AvailableG;
            if (m.Departed && g <= avail) return Recovery(m);
            double pitch = g >= 1 ? (g - 1) / (n.maxG - 1) : -(1 - g) / (1 - n.minG);
            if (g > avail && avail > 0)
            {
                // past the stall line: how far toward full aft, by how far past it is asked (2 G past is full aft)
                double stallPitch = (avail - 1) / (n.maxG - 1);
                pitch = Math.Max(pitch, stallPitch + (1 - stallPitch) * Math.Min(1, (g - avail) / 2));
            }
            double errDeg = bankDeg - BankDeg(m);
            while (errDeg > 180) errDeg -= 360;
            while (errDeg < -180) errDeg += 360;
            double maxRate = Math.Max(1, n.MaxRollRateDps(m.Ktas));
            double accel = n.maxRollRateDps / n.rollFullRateSec;
            double wantRate = Math.Sign(errDeg) * Math.Min(maxRate, Math.Sqrt(2 * accel * 0.5 * Math.Abs(errDeg)));
            wantRate = Math.Max(-maxRate, Math.Min(maxRate, wantRate + errDeg * 2));
            return new FlightControls
            {
                pitch = Math.Max(-1, Math.Min(1, pitch)),
                roll = Math.Max(-1, Math.Min(1, wantRate / maxRate)),
                throttle = throttle, wep = wep,
            };
        }

        /// <summary>Pull a G with the wings held where they are (no roll asked).</summary>
        public static FlightControls HoldBankAndPull(FlightModel m, double g, double throttle, bool wep)
        {
            var c = BankAndPull(m, BankDeg(m), g, throttle, wep);
            c.roll = Math.Max(-1, Math.Min(1, -m.rollRateDps / Math.Max(1, m.numbers.MaxRollRateDps(m.Ktas))));
            return c;
        }

        /// <summary>Spin recovery: throttle idle, rudder against the spin, stick forward of neutral, ailerons neutral.</summary>
        public static FlightControls Recovery(FlightModel m) => new FlightControls
        {
            pitch = -0.3, roll = 0, yaw = -m.spinDir, throttle = 0,
        };

        /// <summary>
        /// "If it keeps doing what it's doing": the stick held where it is (the same G, no roll), the throttle where it is.
        /// </summary>
        public static FlightControls Hold(FlightModel m)
        {
            var n = m.numbers;
            double g = m.g;
            double pitch = g >= 1 ? (g - 1) / (n.maxG - 1) : -(1 - g) / (1 - n.minG);
            return new FlightControls { pitch = pitch, roll = 0, throttle = m.throttle };
        }
    }
}
