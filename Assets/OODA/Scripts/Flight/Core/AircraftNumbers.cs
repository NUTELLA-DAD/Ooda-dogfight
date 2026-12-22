using System;

namespace Ooda.Flight.Core
{
    /// <summary>
    /// One aircraft's performance set, in the same shape as the OODA tool's makePerformance
    /// (core/aircraft-performance.js): a stall line, G limits, roll limits, G onset, and
    /// thrust and drag per weight fitted as
    ///   thrust/W = thrustK * min(sigma, flatSigma)^exp / (KTAS + V0)
    ///   drag/W   = dragA * KIAS^2 + dragB * G^2 / KIAS^2
    /// Speeds in knots, heights in feet, G as load factor.
    /// </summary>
    [Serializable]
    public class AircraftNumbers
    {
        public string name = "Aircraft";
        /// <summary>Combat weight, lb: only for how two planes tied together share a pull (the grapple, see Turn's Specials).</summary>
        public double weightLb = 9000;

        // Limits
        public double maxG = 8;
        public double minG = -4;
        public double stallKias = 90;          // 1 G stall, clean
        public double negStallKias = 115;      // 1 G stall, inverted (the wing is less efficient upside down)
        public double vneKias = 440;

        // Roll: full stick rate grows with true airspeed up to a cap; full rate reached in fullRateSec
        public double rollPerKtasDps = 0.45;
        public double maxRollRateDps = 100;
        public double rollFullRateSec = 0.3;
        public double stalledRollFactor = 0.3;

        // G onset: G per second, and how fast that rate itself builds (G/s^2)
        public double gOnsetGps = 6;
        public double gOnsetAccelGps2 = 24;

        // Rudder: side force at full pedal (G), reached from rudderFullKias up
        public double rudderSideG = 0.35;
        public double rudderFullKias = 180;
        public double sideslipDragPerG = 0.05;

        // Thrust and drag fit
        public double thrustK = 76.4;
        public double thrustV0Kt = 40;
        public double thrustDensityExp = 0.9;
        public double thrustFlatSigma = 0.553;
        public double maxStaticThrustPerWeight = 0.45;
        public double wepFactor = 1.15;
        public double dragA = 1.399e-6;
        public double dragB = 843.6;

        // Jets only (zero for the propeller aircraft, which leaves them exactly as they were): the ram rise in thrust
        // with Mach, thrust *= 1 + ramPerMach2 * M^2, and the transonic drag rise, the zero-lift drag multiplied by
        // 1 + wave(M): nothing below waveMcrit, climbing smoothly to waveRise at waveMpeak, then easing off by
        // waveFallPerMach of it per Mach above, never under waveFloor of it.
        public double ramPerMach2 = 0;
        public double waveRise = 0;
        public double waveMcrit = 0.85;
        public double waveMpeak = 1.08;
        public double waveFallPerMach = 0.55;
        public double waveFloor = 0.4;

        // The game's extras (no WW2 fighter had either): a rocket that kicks for a few seconds, then has to wait,
        // and a speed brake. Estimates to tune by feel.
        public double rocketG = 1.3;              // the rocket's thrust / weight while it burns
        public double rocketSec = 2.5;            // how long it burns
        public double rocketCooldownSec = 30;     // from lighting it until it can be lit again (10 normal turns)
        public double brakeG = 1.0;               // the speed brake's drag / weight at 300 KIAS (with the square of the speed)

        // Attitude for the picture only: angle of attack at zero lift and at the stall line
        public double alphaZeroLiftDeg = -1;
        public double alphaStallDeg = 16;

        // Departure and spin (estimates to tune by feel; the point mass has no rotation of its own, so these drive it)
        public double departureStallMarginG = 0.75; // G asked beyond the stall line before a departure starts building
        public double departureSec = 0.8;           // seconds of that (less with rudder or aileron) before a wing drops
        public double incipientSec = 2.5;           // the incipient phase; held pro-spin past it, the spin develops
        public double spinRateDps = 150;            // developed autorotation, about 2.4 s a turn
        public double spinAlphaDeg = 40;            // the nose sits this far above the falling path
        public double spinLiftFraction = 0.3;       // the stalled wing's lift against the stall line
        public double spinDragPerWeight = 0.9;      // extra drag at 120 KIAS, so the spin settles near that speed
        public double incipientRecoverySec = 0.8;   // stick forward held this long gets out of an incipient spin
        public double spinRecoverySec = 2.5;        // opposite rudder and stick forward held this long stops a developed one

        // Low and slow, nose high: the tail slide and the hammerhead (see FlightModel's vertical flight). Estimates to tune by feel.
        public double verticalEntryFtps = 120;      // nose more than 50 degrees up and slower than this: the wing no longer flies the path
        public double verticalExitFtps = 150;       // moving along the nose again this fast: flying normally again
        public double propWash = 1;                 // how much the propeller's blast over the tail still steers at no airspeed (a jet: little)
        public double lowSpeedYawDps = 75;          // full rudder, full power, no airspeed: how fast the nose swings (the hammerhead)
        public double lowSpeedPitchDps = 45;        // the same for the elevator
        public double lowSpeedRollDps = 60;         // and the ailerons (with the torque)
        public double weathervaneDps = 140;         // how fast the relative wind swings the nose toward the way it moves, at 100 ft/s or more (less with the square of the speed below it)

        /// <summary>The most G the wing gives at this speed before it stalls: (KIAS / stall speed)^2.</summary>
        public double StallLimitG(double kias) => (kias / stallKias) * (kias / stallKias);

        /// <summary>The most negative G the wing gives at this speed.</summary>
        public double NegStallLimitG(double kias) => -(kias / negStallKias) * (kias / negStallKias);

        public double AvailableG(double kias) => Math.Min(StallLimitG(kias), maxG);
        public double AvailableNegG(double kias) => Math.Max(NegStallLimitG(kias), minG);

        /// <summary>Full-stick roll rate (deg/s) at a true airspeed.</summary>
        public double MaxRollRateDps(double ktas) => Math.Min(maxRollRateDps, rollPerKtasDps * Math.Max(0, ktas));

        /// <summary>Maximum-power thrust / weight: falls with true airspeed, holds to the flat-rating height, then falls with density.</summary>
        public double ThrustPerWeight(double ktas, double altFt)
        {
            double sigma = Math.Min(Atmosphere.DensityRatio(altFt), thrustFlatSigma);
            double t = thrustK * Math.Pow(sigma, thrustDensityExp) / (ktas + thrustV0Kt);
            t = Math.Min(t, maxStaticThrustPerWeight);
            if (ramPerMach2 > 0) { double m = Atmosphere.Mach(ktas, altFt); t *= 1 + ramPerMach2 * m * m; }
            return t;
        }

        /// <summary>The transonic and supersonic drag rise / weight (zero unless waveRise is set): extra zero-lift drag with Mach.</summary>
        public double WaveDragPerWeight(double ktas, double altFt, double kias)
        {
            if (waveRise <= 0) return 0;
            double m = Atmosphere.Mach(ktas, altFt), f;
            if (m <= waveMcrit) return 0;
            if (m < waveMpeak) { double u = (m - waveMcrit) / (waveMpeak - waveMcrit); f = waveRise * u * u * (3 - 2 * u); }
            else f = waveRise * Math.Max(waveFloor, 1 - waveFallPerMach * (m - waveMpeak));
            double k = Math.Max(kias, 20);
            return dragA * k * k * f;
        }

        /// <summary>Drag / weight, clean: zero-lift part with KIAS^2, induced part with G^2 / KIAS^2.</summary>
        public double DragPerWeight(double kias, double g)
        {
            double k = Math.Max(kias, 20);
            return dragA * k * k + dragB * g * g / (k * k);
        }

        /// <summary>The corner speed: the slowest speed that reaches the G limit, so the tightest and quickest turn (KIAS).</summary>
        public double CornerKias => stallKias * Math.Sqrt(Math.Max(1, maxG));

        /// <summary>Excess power / weight at full throttle (WEP if asked): thrust less drag, at a true airspeed, height and G.</summary>
        public double ExcessPerWeight(double ktas, double altFt, double g, bool wep)
        {
            double kias = Atmosphere.TasToIasKt(ktas, altFt);
            return (wep ? wepFactor : 1) * ThrustPerWeight(ktas, altFt) - DragPerWeight(kias, g) - WaveDragPerWeight(ktas, altFt, kias);
        }

        /// <summary>
        /// The best turn it can hold without losing speed or height at full power (deg/s), over every speed: at each, the G
        /// where thrust just meets drag, held under the stall line and the G limit. Usually found a little above the stall.
        /// </summary>
        public double SustainedTurnDps(double altFt, bool wep, out double atKias)
        {
            double best = 0; atKias = stallKias;
            for (double kias = stallKias + 1; kias < vneKias; kias += 2)
            {
                double ktas = Atmosphere.IasToTasKt(kias, altFt);
                double spare = ExcessPerWeight(ktas, altFt, 0, wep);    // thrust less the zero-lift drag
                if (spare <= 0) continue;
                double k = Math.Max(kias, 20), g = Math.Min(Math.Sqrt(spare * k * k / dragB), AvailableG(kias));
                if (g <= 1) continue;
                double rate = Math.Sqrt(g * g - 1) * Atmosphere.GFtps2 / (ktas * Atmosphere.KtToFtps) * 180 / Math.PI;
                if (rate > best) { best = rate; atKias = kias; }
            }
            return best;
        }

        public double SustainedTurnDps(double altFt, bool wep) => SustainedTurnDps(altFt, wep, out _);

        /// <summary>The quickest turn at all (deg/s): the G limit at corner speed, bleeding speed as it goes.</summary>
        public double MaxTurnDps(double altFt)
        {
            double g = Math.Max(1, maxG), v = Atmosphere.IasToTasKt(CornerKias, altFt) * Atmosphere.KtToFtps;
            return Math.Sqrt(g * g - 1) * Atmosphere.GFtps2 / v * 180 / Math.PI;
        }

        /// <summary>The tightest turn (ft): the G limit at corner speed.</summary>
        public double MinTurnRadiusFt(double altFt)
        {
            double g = Math.Max(1, maxG), v = Atmosphere.IasToTasKt(CornerKias, altFt) * Atmosphere.KtToFtps;
            return v * v / (Atmosphere.GFtps2 * Math.Sqrt(g * g - 1));
        }

        /// <summary>The best climb at full power (ft/min), over every speed.</summary>
        public double ClimbFpm(double altFt, bool wep)
        {
            double best = 0;
            for (double kias = stallKias + 5; kias < vneKias; kias += 2)
            {
                double ktas = Atmosphere.IasToTasKt(kias, altFt);
                best = Math.Max(best, ExcessPerWeight(ktas, altFt, 1, wep) * ktas * Atmosphere.KtToFtps * 60);
            }
            return best;
        }

        /// <summary>
        /// The P-51D Mustang, clean, about 9,200 lb. Seeded from public figures (233 sq ft wing, aspect ratio 5.86,
        /// Cd0 about 0.0163, Oswald e about 0.75, Merlin V-1650-7 1,490 hp military and about 1,720 hp WEP, prop
        /// efficiency about 0.85, +8/-4 G, stall about 100 mph, peak roll about 100 deg/s).
        /// Turning, top speed and climb are then fitted to the wartime figures (with WEP, at sea level): a 360 in about
        /// 22 s, 375 mph low down and 437 mph at 25,000 ft, about 3,900 ft/min. The induced drag is an effective one,
        /// Oswald e near 0.5: the drag polar climbs past the parabola close to the stall, where a sustained turn sits.
        /// </summary>
        public static AircraftNumbers P51D() => new AircraftNumbers
        {
            weightLb = 9200,
            name = "P-51D Mustang",
            stallKias = 88,
            thrustK = 86.14, thrustV0Kt = 17.9, dragA = 1.51e-6, dragB = 1287,
        };

        /// <summary>
        /// The Spitfire LF IX, clean, about 7,400 lb. Seeded from public figures (242 sq ft wing, aspect ratio 5.6,
        /// Cd0 about 0.021, Oswald e about 0.8, Merlin 66 about 1,580 hp, about 404 mph at 21,000 ft, stall about
        /// 90 mph, 450 mph IAS dive limit, ailerons heavy at speed so a lower roll cap). Estimates to tune.
        /// It turns tighter and climbs better than the Mustang and is a little slower; the Mustang rolls and dives better.
        /// Fitted (WEP, sea level) to a 360 in about 18.5 s, 336 mph low down and 404 mph at 21,000 ft, about 4,700 ft/min.
        /// </summary>
        public static AircraftNumbers SpitfireIX() => new AircraftNumbers
        {
            weightLb = 7400,
            name = "Spitfire IX",
            maxG = 8, minG = -4, stallKias = 76, negStallKias = 99, vneKias = 390,
            rollPerKtasDps = 0.4, maxRollRateDps = 80,
            thrustK = 103.85, thrustV0Kt = 13, thrustDensityExp = 0.9, thrustFlatSigma = 0.53,
            maxStaticThrustPerWeight = 0.45, dragA = 2.47e-6, dragB = 1239,
            alphaStallDeg = 15,
        };

        /// <summary>
        /// The Bf 109 G-6, clean, about 6,940 lb. Seeded from public figures (173 sq ft wing, aspect ratio 6.1,
        /// Cd0 about 0.024, Oswald e about 0.75, DB 605A about 1,455 hp held to about 18,700 ft, prop efficiency about
        /// 0.8, about 386 mph at 22,600 ft, slats so a clean stall near 105 mph, 750 km/h IAS dive limit, light
        /// ailerons slow but heavy at high speed). Fitted (WEP, sea level) to a 360 in about 20.5 s, 330 mph low down
        /// and 386 mph at 22,600 ft, about 3,800 ft/min. It climbs well and holds a turn a little better than the
        /// Mustang; the Mustang is faster, above all high up, and rolls better at speed.
        /// </summary>
        public static AircraftNumbers Bf109G() => new AircraftNumbers
        {
            weightLb = 6900,
            name = "Bf 109 G-6",
            maxG = 7.5, minG = -3.5, stallKias = 88, negStallKias = 110, vneKias = 405,
            rollPerKtasDps = 0.42, maxRollRateDps = 90,
            thrustK = 92.2, thrustV0Kt = 31.5, thrustDensityExp = 0.9, thrustFlatSigma = 0.56,
            maxStaticThrustPerWeight = 0.45, dragA = 2.33e-6, dragB = 1058,
            alphaStallDeg = 17,
        };

        /// <summary>
        /// The P-38L Lightning, clean, about 17,500 lb. Seeded from public figures (327.5 sq ft wing, aspect ratio 8.26,
        /// Cd0 about 0.025, Oswald e about 0.8, two Allison V-1710s at 1,425 hp military and about 1,600 hp WEP each,
        /// turbo-supercharged so the power holds to about 25,000 ft, prop efficiency about 0.85, about 414 mph at
        /// 25,000 ft, stall about 105 mph, a low dive limit from compressibility, boosted ailerons but a big heavy
        /// airframe so a slower roll and G onset). Fitted (WEP, sea level) to a 360 in about 22 s, 350 mph low down and
        /// 414 mph at 25,000 ft, about 4,750 ft/min. It climbs best of the four, holds a turn about as well as the
        /// Mustang but corners wider and rolls slowly; the counter-rotating propellers make it docile in a stall.
        /// </summary>
        public static AircraftNumbers P38L() => new AircraftNumbers
        {
            weightLb = 17500,
            name = "P-38L Lightning",
            maxG = 7, minG = -3.5, stallKias = 91, negStallKias = 115, vneKias = 375,
            rollPerKtasDps = 0.36, maxRollRateDps = 75, rollFullRateSec = 0.4,
            gOnsetGps = 5, gOnsetAccelGps2 = 20,
            rudderSideG = 0.3,
            thrustK = 147.15, thrustV0Kt = 33.4, thrustDensityExp = 0.9, thrustFlatSigma = 0.4536,
            maxStaticThrustPerWeight = 0.4, wepFactor = 1.12, dragA = 2.77e-6, dragB = 1436,
            alphaStallDeg = 16,
            departureSec = 1.0, spinRateDps = 120,
        };

        /// <summary>
        /// The A6M2 Zero (Model 21), clean, about 5,300 lb. Seeded from public figures (241.5 sq ft wing, aspect ratio 6.4,
        /// Cd0 about 0.024, Oswald e about 0.8, one Sakae 12 at 940 hp held to about 14,000 ft, no boost to speak of so
        /// no WEP, prop efficiency about 0.8, stall about 73 mph, a 340 KIAS dive limit, light ailerons that stiffen
        /// fast so a low roll cap, and a light airframe without armour). Fitted (sea level) to a 360 in about 16 s,
        /// 290 mph low down and 331 mph at 15,000 ft, about 3,100 ft/min. It out-turns everything and corners slowest
        /// and tightest; everything else out-runs, out-dives and out-rolls it at speed, and it can't take hits.
        /// </summary>
        public static AircraftNumbers A6M2() => new AircraftNumbers
        {
            weightLb = 5300,
            name = "A6M2 Zero",
            maxG = 7, minG = -3.5, stallKias = 64, negStallKias = 85, vneKias = 340,
            rollPerKtasDps = 0.45, maxRollRateDps = 70,
            gOnsetGps = 6.5, gOnsetAccelGps2 = 26,
            thrustK = 72.0, thrustV0Kt = 22.7, thrustDensityExp = 0.9, thrustFlatSigma = 0.656,
            maxStaticThrustPerWeight = 0.45, wepFactor = 1.0, dragA = 2.641e-6, dragB = 738,
            alphaStallDeg = 16,
        };

        /// <summary>
        /// The B-17G Flying Fortress at a combat weight of about 55,000 lb. Seeded from public figures (1,420 sq ft
        /// wing, aspect ratio 7.6, Cd0 about 0.026 with the turrets, Oswald e about 0.75, four Wright R-1820s at
        /// 1,200 hp each, turbo-supercharged so the power holds to about 25,000 ft, prop efficiency about 0.8, stall
        /// about 100 mph, a 3 G limit and a heavy, slow roll). Estimates to tune: it cruises near 170 KIAS low down
        /// and tops out a little under 200 KIAS at the valley heights.
        /// </summary>
        public static AircraftNumbers B17G() => new AircraftNumbers
        {
            weightLb = 55000,
            rocketG = 0, brakeG = 0,
            name = "B-17G Flying Fortress",
            maxG = 3, minG = -1, stallKias = 87, negStallKias = 120, vneKias = 235,
            rollPerKtasDps = 0.15, maxRollRateDps = 30, rollFullRateSec = 0.8,
            gOnsetGps = 1.5, gOnsetAccelGps2 = 4,
            rudderSideG = 0.1,
            thrustK = 46.9, thrustV0Kt = 40, thrustDensityExp = 0.9, thrustFlatSigma = 0.448,
            maxStaticThrustPerWeight = 0.25, wepFactor = 1.0, dragA = 2.273e-6, dragB = 640.5,
            alphaStallDeg = 16,
        };

        /// <summary>
        /// The B-25J Mitchell twin-engine medium bomber (~33,500 lb combat weight, 610 sq ft wing, two Wright R-2600s
        /// at 1,700 hp each, ~235 kt top low-down, nimbler roll and turn than the B-17). Estimates fitted from public figures.
        /// </summary>
        public static AircraftNumbers B25J() => new AircraftNumbers
        {
            weightLb = 33500,
            rocketG = 0, brakeG = 0,
            name = "B-25J Mitchell",
            maxG = 3.8, minG = -1.2, stallKias = 86, negStallKias = 118, vneKias = 275,
            rollPerKtasDps = 0.24, maxRollRateDps = 48, rollFullRateSec = 0.65,
            gOnsetGps = 2.2, gOnsetAccelGps2 = 6,
            rudderSideG = 0.14,
            thrustK = 54.0, thrustV0Kt = 42, thrustDensityExp = 0.9, thrustFlatSigma = 0.56,
            maxStaticThrustPerWeight = 0.30, wepFactor = 1.04, dragA = 1.98e-6, dragB = 620.0,
            alphaStallDeg = 16,
        };

        /// <summary>
        /// The Avro Lancaster Mk I heavy bomber (~60,000 lb combat weight, 1,297 sq ft wing, four Merlin XXs at 1,280 hp
        /// each, slightly higher cruise and gentle heavy-bomber handling). Estimates fitted from public figures.
        /// </summary>
        public static AircraftNumbers Lancaster() => new AircraftNumbers
        {
            weightLb = 60000,
            rocketG = 0, brakeG = 0,
            name = "Avro Lancaster",
            maxG = 2.8, minG = -1, stallKias = 85, negStallKias = 118, vneKias = 240,
            rollPerKtasDps = 0.14, maxRollRateDps = 28, rollFullRateSec = 0.85,
            gOnsetGps = 1.4, gOnsetAccelGps2 = 3.8,
            rudderSideG = 0.1,
            thrustK = 48.2, thrustV0Kt = 40, thrustDensityExp = 0.9, thrustFlatSigma = 0.48,
            maxStaticThrustPerWeight = 0.25, wepFactor = 1.0, dragA = 2.18e-6, dragB = 640.0,
            alphaStallDeg = 16,
        };

        /// <summary>
        /// The Heinkel He 111 H-16 twin-engine medium bomber (~26,500 lb combat weight, 943 sq ft wing, two Jumo 211Fs
        /// at 1,340 hp each, ~215 kt top speed, wide gentle wing). Estimates fitted from public figures.
        /// </summary>
        public static AircraftNumbers He111() => new AircraftNumbers
        {
            weightLb = 26500,
            rocketG = 0, brakeG = 0,
            name = "Heinkel He 111",
            maxG = 3.4, minG = -1, stallKias = 78, negStallKias = 110, vneKias = 250,
            rollPerKtasDps = 0.20, maxRollRateDps = 40, rollFullRateSec = 0.72,
            gOnsetGps = 1.9, gOnsetAccelGps2 = 5.2,
            rudderSideG = 0.12,
            thrustK = 46.5, thrustV0Kt = 38, thrustDensityExp = 0.9, thrustFlatSigma = 0.56,
            maxStaticThrustPerWeight = 0.26, wepFactor = 1.02, dragA = 2.08e-6, dragB = 560.0,
            alphaStallDeg = 16,
        };

        /// <summary>
        /// The F-4E Phantom II for the jet test (not in the WW2 missions), clean, light, about 41,000 lb. Seeded from public
        /// figures (530 sq ft wing, aspect ratio 2.8, Cd0 about 0.021, two J79s at about 11,900 lbf dry and 17,800 lbf in
        /// afterburner, +7.3 G, clean stall about 150 kt, about Mach 1.1 at sea level and Mach 2.2 high up), then made a
        /// little livelier to fly. Jet thrust hardly falls with speed (the big thrustV0Kt), rises with ram and thins with
        /// height; WEP is the afterburner (wepFactor). Estimates to tune by feel: it tops out near 630 kt dry and 705 kt
        /// in afterburner at sea level, and reaches Mach 2 in about seven minutes of afterburner at 36,000 ft. Turning is
        /// fitted to the usual F-4E figures: +7.33 G, a clean stall near 150 KIAS so a corner near 405 KIAS and about
        /// 19.5 deg/s there at sea level, and about 14 deg/s sustained in afterburner low down (effective Oswald e near 0.5).
        /// </summary>
        public static AircraftNumbers Phantom() => new AircraftNumbers
        {
            weightLb = 46000,
            name = "F-4 Phantom II",
            propWash = 0.3, maxG = 7.33, minG = -3, stallKias = 150, negStallKias = 188, vneKias = 750,
            rollPerKtasDps = 0.55, maxRollRateDps = 200, rollFullRateSec = 0.35,
            gOnsetGps = 8, gOnsetAccelGps2 = 32,
            rudderSideG = 0.3, rudderFullKias = 250,
            thrustK = 2200, thrustV0Kt = 4000, thrustDensityExp = 0.8, thrustFlatSigma = 1.0,
            maxStaticThrustPerWeight = 99, wepFactor = 1.75, dragA = 9.2e-7, dragB = 5000,
            ramPerMach2 = 0.35, waveRise = 1.5,
            rocketG = 0, brakeG = 1.4,
            alphaZeroLiftDeg = -1, alphaStallDeg = 20,
            spinRateDps = 120, spinDragPerWeight = 0.6,
        };

        /// <summary>
        /// The F-15C Eagle, clean, at a combat weight of about 44,500 lb. Seeded from public figures (608 sq ft wing, aspect
        /// ratio 3.0, two F100-PW-220s at about 14,600 lbf dry and 23,800 lbf in afterburner so a little over 1:1 lit, +9 G,
        /// a clean stall near 118 KIAS, a roll near 250 deg/s, about Mach 1.2 at sea level and Mach 2.5 high up), on the
        /// F-4's jet thrust and transonic drag. Fitted (afterburner, sea level) to about 19 deg/s sustained (a 19 s circle,
        /// far past the F-4's 14) and about 27 deg/s at a 354 KIAS corner; near 650 kt dry and 760 kt (Mach 1.15) in
        /// afterburner low down, about Mach 2.35 at 36,000 ft, and a climb over 50,000 ft/min. Estimates to tune by feel.
        /// </summary>
        public static AircraftNumbers F15C() => new AircraftNumbers
        {
            weightLb = 44500,
            name = "F-15C Eagle",
            propWash = 0.3, maxG = 9, minG = -3, stallKias = 118, negStallKias = 150, vneKias = 800,
            rollPerKtasDps = 0.6, maxRollRateDps = 250, rollFullRateSec = 0.3,
            gOnsetGps = 10, gOnsetAccelGps2 = 40,
            rudderSideG = 0.3, rudderFullKias = 250,
            thrustK = 2700, thrustV0Kt = 4000, thrustDensityExp = 0.8, thrustFlatSigma = 1.0,
            maxStaticThrustPerWeight = 99, wepFactor = 1.63, dragA = 8.0e-7, dragB = 3300,
            ramPerMach2 = 0.35, waveRise = 2.0, waveFallPerMach = 0.4, waveFloor = 0.55,
            rocketG = 0, brakeG = 1.4,
            alphaZeroLiftDeg = -1, alphaStallDeg = 24,
            spinRateDps = 110, spinDragPerWeight = 0.6,
        };

        /// <summary>
        /// The Su-27S Flanker, clean, at a combat weight of about 48,500 lb. Seeded from public figures (667 sq ft wing, aspect
        /// ratio 3.5, two AL-31Fs at about 16,750 lbf dry and 27,560 lbf in afterburner so about 1.14:1 lit, +9 G, a clean
        /// stall near 110 KIAS thanks to the lifting body and the root extensions, happy past 25 degrees of alpha, a roll near
        /// 270 deg/s, 1,400 km/h (756 kt, Mach 1.14) at sea level and Mach 2.35 high up, a 300 m/s (59,000 ft/min) climb), on
        /// the F-15's jet model. Fitted (afterburner, sea level) to about 21 deg/s sustained (a 17 s circle: it out-rates the
        /// Eagle) and about 29.5 deg/s at a 330 KIAS corner; near 650 kt dry and 753 kt lit low down, Mach 2.35 at 36,000 ft,
        /// and about 58,000 ft/min. Estimates to tune by feel.
        /// </summary>
        public static AircraftNumbers Su27() => new AircraftNumbers
        {
            weightLb = 48500,
            name = "Su-27 Flanker",
            propWash = 0.3, maxG = 9, minG = -3, stallKias = 110, negStallKias = 145, vneKias = 760,
            rollPerKtasDps = 0.65, maxRollRateDps = 270, rollFullRateSec = 0.3,
            gOnsetGps = 10, gOnsetAccelGps2 = 40,
            rudderSideG = 0.3, rudderFullKias = 250,
            thrustK = 2875, thrustV0Kt = 4000, thrustDensityExp = 0.8, thrustFlatSigma = 1.0,
            maxStaticThrustPerWeight = 99, wepFactor = 1.645, dragA = 8.6e-7, dragB = 2900,
            ramPerMach2 = 0.35, waveRise = 2.0, waveFallPerMach = 0.4, waveFloor = 0.55,
            rocketG = 0, brakeG = 1.4,   // the big spine-mounted airbrake
            alphaZeroLiftDeg = -1, alphaStallDeg = 28,
            spinRateDps = 110, spinDragPerWeight = 0.6,
        };

        /// <summary>
        /// The Fw 190 A-8, clean, about 9,700 lb. Seeded from public figures (197 sq ft wing, aspect ratio 6.0, a BMW 801 D-2
        /// at about 1,700 hp and 2,000 hp with MW 50 boost low down, held to about 20,000 ft, a high wing loading so a stall
        /// near 110 mph, a 750 km/h IAS dive limit, and the war's best ailerons: light and quick at any speed). Fitted (boost,
        /// sea level) to a 360 in about 23 s, 355 mph low down and 408 mph at 20,600 ft, about 3,450 ft/min. It rolls faster
        /// than anything, dives and zooms well and hits hard, but bleeds speed in a turn: boom and zoom, don't turn with it.
        /// </summary>
        public static AircraftNumbers Fw190A8() => new AircraftNumbers
        {
            weightLb = 9700,
            name = "Fw 190 A-8",
            maxG = 8, minG = -4, stallKias = 95, negStallKias = 118, vneKias = 420,
            rollPerKtasDps = 0.62, maxRollRateDps = 160, rollFullRateSec = 0.25,
            gOnsetGps = 6.5, gOnsetAccelGps2 = 26,
            thrustK = 70.21, thrustV0Kt = 20, thrustDensityExp = 0.9, thrustFlatSigma = 0.6259,
            maxStaticThrustPerWeight = 0.45, dragA = 1.571e-6, dragB = 1116,
            alphaStallDeg = 15,
            departureSec = 0.6,   // it snaps out of a hard stall with little warning
        };

        /// <summary>
        /// The Hurricane Mk IIc, clean, about 7,800 lb. Seeded from public figures (258 sq ft wing, aspect ratio 6.2, a thick
        /// wing, a Merlin XX at about 1,260 hp and 1,460 hp with boost held to about 18,000 ft, stall about 90 mph, a low
        /// dive limit and heavy fabric-covered ailerons). Fitted (boost, sea level) to a 360 in about 19 s, 282 mph low down
        /// and 337 mph at 18,000 ft, about 2,800 ft/min. Slow and steady: it turns nearly with the Spitfire and takes a lot
        /// of punishment, but everything else out-runs and out-climbs it.
        /// </summary>
        public static AircraftNumbers HurricaneIIc() => new AircraftNumbers
        {
            weightLb = 7800,
            name = "Hurricane IIc",
            maxG = 8, minG = -4, stallKias = 78, negStallKias = 100, vneKias = 340,
            rollPerKtasDps = 0.36, maxRollRateDps = 70, rollFullRateSec = 0.35,
            thrustK = 71.27, thrustV0Kt = 15, thrustDensityExp = 0.9, thrustFlatSigma = 0.4953,
            maxStaticThrustPerWeight = 0.45, dragA = 2.566e-6, dragB = 802,
            alphaStallDeg = 16,
        };

        /// <summary>
        /// The F4U-1D Corsair, clean, about 12,000 lb. Seeded from public figures (314 sq ft wing, aspect ratio 5.35, an
        /// R-2800-8W at about 2,000 hp and 2,250 hp with water injection, two-stage supercharged to about 20,000 ft, stall
        /// about 105 mph, a high dive limit and good ailerons). Fitted (WEP, sea level) to a 360 in about 21 s, 365 mph low
        /// down and 425 mph at 20,000 ft, about 3,800 ft/min. Fast, a strong climber and diver that still turns a little
        /// better than the Mustang; its long nose and torque make the stall sharp.
        /// </summary>
        public static AircraftNumbers F4U1D() => new AircraftNumbers
        {
            weightLb = 12000,
            name = "F4U-1D Corsair",
            maxG = 8, minG = -4, stallKias = 91, negStallKias = 115, vneKias = 450,
            rollPerKtasDps = 0.48, maxRollRateDps = 110, rollFullRateSec = 0.3,
            thrustK = 75.64, thrustV0Kt = 18, thrustDensityExp = 0.9, thrustFlatSigma = 0.6111,
            maxStaticThrustPerWeight = 0.45, dragA = 1.549e-6, dragB = 1078,
            alphaStallDeg = 16,
            departureSec = 0.7,
        };

        /// <summary>
        /// The P-47D-25 Thunderbolt (the bubbletop), clean, about 14,500 lb. Seeded from public figures (300 sq ft wing,
        /// aspect ratio 5.6, an R-2800-59 at about 2,000 hp and 2,300 hp with water injection, turbo-supercharged so the power
        /// holds to about 27,000 ft, stall about 115 mph, the war's best dive and a strong roll at speed, the paddle-blade
        /// propeller for the climb). Fitted (WEP, sea level) to a 360 in about 23.5 s, 350 mph low down and 433 mph at
        /// 30,000 ft, about 3,000 ft/min. Heavy and slow to turn low down; high up it is fast, and nothing out-dives it.
        /// </summary>
        public static AircraftNumbers P47D() => new AircraftNumbers
        {
            weightLb = 14500,
            name = "P-47D Thunderbolt",
            maxG = 8, minG = -4, stallKias = 99, negStallKias = 122, vneKias = 440,
            rollPerKtasDps = 0.42, maxRollRateDps = 105, rollFullRateSec = 0.35,
            gOnsetGps = 5.5, gOnsetAccelGps2 = 22,
            thrustK = 77.56, thrustV0Kt = 18, thrustDensityExp = 0.9, thrustFlatSigma = 0.4748,
            maxStaticThrustPerWeight = 0.42, dragA = 1.418e-6, dragB = 968,
            alphaStallDeg = 16,
        };

        /// <summary>
        /// The F6F-5 Hellcat, clean, about 12,600 lb. Seeded from public figures (334 sq ft wing, aspect ratio 5.5, an
        /// R-2800-10W at about 2,000 hp and 2,200 hp with water injection held to about 23,000 ft, stall about 97 mph, a
        /// docile carrier wing and heavy ailerons). Fitted (WEP, sea level) to a 360 in about 20 s, 330 mph low down and
        /// 380 mph at 23,000 ft, about 3,200 ft/min. Rugged and forgiving: it out-turns the Corsair and the Mustang but is
        /// slower than both, and it takes a beating.
        /// </summary>
        public static AircraftNumbers F6F5() => new AircraftNumbers
        {
            weightLb = 12600,
            name = "F6F-5 Hellcat",
            maxG = 8, minG = -4, stallKias = 84, negStallKias = 106, vneKias = 415,
            rollPerKtasDps = 0.38, maxRollRateDps = 85, rollFullRateSec = 0.35,
            thrustK = 65.2, thrustV0Kt = 18, thrustDensityExp = 0.9, thrustFlatSigma = 0.6144,
            maxStaticThrustPerWeight = 0.45, dragA = 1.796e-6, dragB = 902,
            alphaStallDeg = 17,
            departureSec = 1.0, spinRateDps = 130,
        };

        /// <summary>
        /// The Yak-3, clean, about 5,850 lb. Seeded from public figures (159 sq ft wing, aspect ratio 5.3, a VK-105PF2 at
        /// about 1,290 hp held only to about 10,000 ft, light and clean, stall about 90 mph, a 650 km/h IAS dive limit, light
        /// ailerons). Fitted (sea level) to a 360 in about 18 s, 360 mph low down and 397 mph at 10,000 ft, about 4,300
        /// ft/min. A low-level knife fighter: it out-climbs and out-turns most of them down low, but high up it runs out of
        /// breath, and its light airframe doesn't take many hits.
        /// </summary>
        public static AircraftNumbers Yak3() => new AircraftNumbers
        {
            weightLb = 5850,
            name = "Yak-3",
            maxG = 8, minG = -4, stallKias = 77, negStallKias = 98, vneKias = 380,
            rollPerKtasDps = 0.5, maxRollRateDps = 110, rollFullRateSec = 0.28,
            gOnsetGps = 7, gOnsetAccelGps2 = 28,
            thrustK = 69.09, thrustV0Kt = 15, thrustDensityExp = 0.9, thrustFlatSigma = 0.738,
            maxStaticThrustPerWeight = 0.45, dragA = 1.78e-6, dragB = 1018,
            alphaStallDeg = 16,
        };

        /// <summary>
        /// The Me 262 A-1a, the first jet fighter, at a combat weight of about 14,100 lb. Seeded from public figures (234 sq ft
        /// wing, aspect ratio 7.2, two Jumo 004Bs at about 1,980 lbf each so 0.28:1, no afterburner, slats so a stall near
        /// 120 mph, compressibility past Mach 0.8, a slow, delicate engine to spool). On the F-4's jet model with no burner
        /// (wepFactor 1): fitted (sea level) to about 516 mph low down and 535 mph at 20,000 ft, a 27 s circle and about
        /// 3,900 ft/min. Faster than anything with a propeller by 100 mph, but it turns like a bomber: slash through and
        /// climb away.
        /// </summary>
        public static AircraftNumbers Me262() => new AircraftNumbers
        {
            weightLb = 14100,
            name = "Me 262 A-1a",
            propWash = 0.3, maxG = 7, minG = -3, stallKias = 104, negStallKias = 130, vneKias = 520,
            rollPerKtasDps = 0.25, maxRollRateDps = 75, rollFullRateSec = 0.45,
            gOnsetGps = 5, gOnsetAccelGps2 = 20,
            rudderSideG = 0.25, rudderFullKias = 220,
            thrustK = 1025.2, thrustV0Kt = 4000, thrustDensityExp = 0.8, thrustFlatSigma = 1.0,
            maxStaticThrustPerWeight = 99, wepFactor = 1.0, dragA = 1.119e-6, dragB = 1161,
            ramPerMach2 = 0.2, waveRise = 1.5, waveMcrit = 0.80, waveMpeak = 1.0,
            alphaZeroLiftDeg = -1, alphaStallDeg = 18,
            spinRateDps = 120, spinDragPerWeight = 0.6,
        };

        /// <summary>The OODA tool's T-6A set (core/t6a-turn-data.js T6A_FIT and T6A_LIMITS), kept to check the port.</summary>
        public static AircraftNumbers T6A() => new AircraftNumbers
        {
            weightLb = 6500,
            name = "T-6A Texan II",
            maxG = 7, minG = -3.5, stallKias = 86, negStallKias = 110, vneKias = 316,
            rollPerKtasDps = 0.58, maxRollRateDps = 200, rollFullRateSec = 0.3,
            gOnsetGps = 4, gOnsetAccelGps2 = 16,
            thrustK = 96.9613, thrustV0Kt = 74.793, thrustDensityExp = 0.884479, thrustFlatSigma = 0.642634,
            maxStaticThrustPerWeight = 99, dragA = 2.63326e-6, dragB = 642.886,
        };
    }
}
