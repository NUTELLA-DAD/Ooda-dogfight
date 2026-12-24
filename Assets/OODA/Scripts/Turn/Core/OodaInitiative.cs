using System;
using System.Collections.Generic;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// One aircraft's pure-situation OODA Initiative score for the current turn, recalculated fresh from tactical
    /// geometry, energy/altitude state, pilot G-strain, airframe health, and sensors. Quantized in steps of 5 (5..100)
    /// so equal or near-equal situations tie cleanly into simultaneous waves, while a real tactical edge lets the
    /// higher-OODA pilot get inside the opponent's OODA loop and plan after seeing their locked-in maneuver.
    /// Pure C# — no Unity types, deterministic across Host and Client.
    /// </summary>
    public struct OodaScore
    {
        public int score;
        public int angles;    // -20..+20: offensive geometry (on enemy's six vs enemy on yours)
        public int energy;    // -15..+15: specific energy (altitude + speed) relative to enemy average
        public int gStrain;   // -15..0:   pilot clarity loss from greyout / blackout / departure
        public int health;    // -15..0:   systems & airframe damage penalty
        public int sensor;    //  -5..+5:  radar lock edge or jammer disruption

        /// <summary>
        /// The five things the score is made of, always all five in the same order (Angles, Energy, G-Strain, Damage,
        /// Sensor), each with its value now and the most it can help or hurt: for the board to show what helps and what hurts.
        /// </summary>
        public OodaFactor[] Factors() => new[]
        {
            new OodaFactor { name = "Angles", value = angles, min = -20, max = 20 },
            new OodaFactor { name = "Energy", value = energy, min = -15, max = 15 },
            new OodaFactor { name = "G-Strain", value = gStrain, min = -15, max = 0 },
            new OodaFactor { name = "Damage", value = health, min = -15, max = 0 },
            new OodaFactor { name = "Sensor", value = sensor, min = -5, max = 5 },
        };

        /// <summary>Short plain-English summary of why this aircraft has its current OODA score.</summary>
        public string Breakdown()
        {
            var parts = new List<string>(5);
            if (angles != 0) parts.Add($"{(angles > 0 ? "+" : "")}{angles} Angles");
            if (energy != 0) parts.Add($"{(energy > 0 ? "+" : "")}{energy} Energy");
            if (gStrain != 0) parts.Add($"{gStrain} G-Strain");
            if (health != 0) parts.Add($"{health} Damage");
            if (sensor != 0) parts.Add($"{(sensor > 0 ? "+" : "")}{sensor} Sensor");
            return parts.Count == 0 ? "Even" : string.Join("  ", parts);
        }
    }

    /// <summary>One part of an OODA score: its name, its value now (added to the base of 50) and the range it can take.</summary>
    public struct OodaFactor
    {
        public string name;
        public int value, min, max;
        public bool Helps => value > 0;
        public bool Hurts => value < 0;
    }

    /// <summary>One planning wave: aircraft planning together (same OODA score, or consecutive same-side scores with no enemy in between).</summary>
    public class OodaWave
    {
        public int score;
        public int maxScore;
        /// <summary>Wire indices of all aircraft planning in this wave (sorted ascending).</summary>
        public int[] planes;

        public string ScoreLabel => maxScore > score ? $"{score}-{maxScore}" : $"{score}";
    }

    /// <summary>
    /// Turn-order schedule for a turn: all active aircraft grouped into ascending OODA waves (lowest score plans
    /// first, tied scores plan simultaneously, highest score plans last seeing earlier locked-in maneuvers).
    /// Always built in wire order so Host and Client agree to the bit regardless of local Tab swaps.
    /// </summary>
    public class OodaSchedule
    {
        /// <summary>OODA score per aircraft, indexed by wire id.</summary>
        public OodaScore[] scores;
        /// <summary>Planning waves ordered from lowest OODA score to highest.</summary>
        public OodaWave[] waves;

        /// <summary>Which wave wire index w belongs to, or -1 if it does not plan manually (down, in formation, or bomber route).</summary>
        public int WaveOfWire(int wireIdx)
        {
            if (waves == null) return -1;
            for (int w = 0; w < waves.Length; w++)
                for (int k = 0; k < waves[w].planes.Length; k++)
                    if (waves[w].planes[k] == wireIdx) return w;
            return -1;
        }
    }

    /// <summary>Computes pure-situation OODA Initiative scores, ascending planning waves, and maneuver-only reveals.</summary>
    public static class OodaInitiative
    {
        public const int BaseScore = 50;
        public const int Step = 5;
        public const double EnergyStepFt = 1200.0;   // +5 OODA per 1,200 ft of specific energy height advantage
        public const double FullAngleRangeFt = 12000.0;

        static int Quantize(double raw, int min, int max)
        {
            int q = (int)Math.Round(raw / Step) * Step;
            return Math.Max(min, Math.Min(max, q));
        }

        /// <summary>Specific energy height (ft): altitude plus kinetic energy height v^2 / (2g).</summary>
        public static double SpecificEnergyFt(FlightModel m)
        {
            double v = m.state.vel.Length;
            return m.AltFt + (v * v) / (2.0 * Atmosphere.GFtps2);
        }

        /// <summary>Computes one aircraft's pure-situation OODA score in battle b (local index i).</summary>
        public static OodaScore ScoreOf(Battle b, int i)
        {
            if (b == null || i < 0 || i >= b.Count || b.Out(i)) return new OodaScore { score = BaseScore };

            var m = b.planes[i];
            int mySide = b.side[i];

            // 1. Angles & Energy relative to living enemies
            int nearestEnemy = -1;
            double nearestDist = double.PositiveInfinity;
            double enemyEnergySum = 0;
            int enemyCount = 0;
            for (int j = 0; j < b.Count; j++)
            {
                if (b.side[j] == mySide || b.Out(j)) continue;
                double d = (b.planes[j].state.pos - m.state.pos).Length;
                if (d < nearestDist) { nearestDist = d; nearestEnemy = j; }
                enemyEnergySum += SpecificEnergyFt(b.planes[j]);
                enemyCount++;
            }

            int angles = 0;
            int energy = 0;
            if (nearestEnemy >= 0 && enemyCount > 0)
            {
                var foe = b.planes[nearestEnemy];
                Vec3d los = foe.state.pos - m.state.pos;
                double dist = los.Length;
                if (dist > 1.0)
                {
                    double myAta = Envelope.Angle(m.Forward, los);         // 0 when pointing straight at foe
                    double theirAta = Envelope.Angle(foe.Forward, -los);   // 0 when foe points straight at me
                    // Positive when my nose is more on them than theirs is on me; symmetric Head-On = 0.0 exactly
                    double rawEdge = (theirAta - myAta) / Math.PI;         // -1..+1
                    double rangeWeight = dist <= FullAngleRangeFt ? 1.0 : Math.Max(0.25, FullAngleRangeFt / dist);
                    angles = Quantize(rawEdge * rangeWeight * 22.0, -20, 20);
                }

                double myEs = SpecificEnergyFt(m);
                double avgFoeEs = enemyEnergySum / enemyCount;
                energy = Quantize(((myEs - avgFoeEs) / EnergyStepFt) * Step, -15, 15);
            }

            // 2. Pilot clarity / G-strain penalty
            int gStrain = 0;
            if (m.BlackedOut || m.Departed) gStrain = -15;
            else if (m.GreyOut >= 0.55) gStrain = -10;
            else if (m.GreyOut >= 0.20) gStrain = -5;

            // 3. Airframe & systems damage penalty
            double dmg = b.SystemsOf(i).Total;
            int health = dmg >= 2.0 ? -15 : dmg >= 1.0 ? -10 : dmg >= 0.35 ? -5 : 0;

            // 4. Sensor edge (radar lock vs jammed)
            int sensor = 0;
            if (b.Jammed(i)) sensor -= 5;
            else if (b.Locked(i)) sensor += 5;

            int total = Math.Max(Step, Math.Min(100, BaseScore + angles + energy + gStrain + health + sensor));
            return new OodaScore { score = total, angles = angles, energy = energy, gStrain = gStrain, health = health, sensor = sensor };
        }

        /// <summary>Returns the single side (0 or 1) shared by all planes in the list, or -1 if mixed.</summary>
        static int SingleSide(Battle b, Seating seating, List<int> wires)
        {
            int s = -1;
            foreach (int w in wires)
            {
                int l = seating != null ? seating.LocalOf(w) : w;
                int side = b.side[l];
                if (s < 0) s = side;
                else if (s != side) return -1;
            }
            return s;
        }

        /// <summary>
        /// Builds the deterministic turn-order schedule in wire order. Adjacent buckets belonging exclusively to
        /// the same side (with no enemy moving between them) merge into one clean wave so multi-plane flights
        /// don't require pointless extra lock-ins when no opponent acts in between.
        /// </summary>
        public static OodaSchedule Build(Battle b, Seating seating = null)
        {
            int n = b.Count;
            var scores = new OodaScore[n];
            var byScore = new SortedDictionary<int, List<int>>();

            for (int w = 0; w < n; w++)
            {
                int l = seating != null ? seating.LocalOf(w) : w;
                scores[w] = ScoreOf(b, l);
            }

            // Wingmen flying tight formation share their leader's OODA bracket until broken out (You Control),
            // so you can click or Tab to any wingman in your flight right from Turn 1!
            for (int w = 0; w < n; w++)
            {
                int l = seating != null ? seating.LocalOf(w) : w;
                if (b.Out(l) || b.routes[l] != null) continue;
                int s = scores[w].score;
                if (b.InFormation(l))
                {
                    int f = b.flightOf[l];
                    int lead = f >= 0 && f < b.flights.Count ? b.Leader(f) : -1;
                    if (lead >= 0 && !b.Out(lead))
                    {
                        int leadWire = seating != null ? seating.wireOf[lead] : lead;
                        s = scores[leadWire].score;
                        scores[w].score = s;
                    }
                }
                if (!byScore.TryGetValue(s, out var list)) byScore[s] = list = new List<int>();
                list.Add(w);
            }

            var merged = new List<(int minS, int maxS, int side, List<int> wires)>();
            foreach (var kv in byScore)
            {
                int side = SingleSide(b, seating, kv.Value);
                if (merged.Count > 0 && side >= 0 && merged[merged.Count - 1].side == side)
                {
                    var prev = merged[merged.Count - 1];
                    prev.wires.AddRange(kv.Value);
                    prev.wires.Sort();
                    merged[merged.Count - 1] = (prev.minS, kv.Key, side, prev.wires);
                }
                else
                {
                    merged.Add((kv.Key, kv.Key, side, new List<int>(kv.Value)));
                }
            }

            var waves = new List<OodaWave>(merged.Count);
            foreach (var m in merged)
                waves.Add(new OodaWave { score = m.minS, maxScore = m.maxS, planes = m.wires.ToArray() });

            return new OodaSchedule { scores = scores, waves = waves.ToArray() };
        }

        /// <summary>
        /// Strips offensive weapon triggers (guns, missiles, bombs, specials) while keeping the exact locked-in
        /// flight maneuver so a higher-OODA pilot sees where the opponent will fly without spoiling trigger timing.
        /// </summary>
        public static TurnPlan ManeuverOnly(TurnPlan p)
        {
            return new TurnPlan
            {
                aim = p.aim,
                throttle = p.throttle,
                wep = p.wep,
                brake = p.brake,
                rocket = p.rocket,
                rudder = p.rudder,
                hold = p.hold,
                overpull = p.overpull,
                marks = p.marks,
                blink = p.blink,
                blinkAt = p.blinkAt,
                portal = p.portal,
                portalAt = p.portalAt,
                portalEntry = p.portalEntry,
                portalEntryFace = p.portalEntryFace,
                portalExit = p.portalExit,
                portalExitFace = p.portalExitFace,
            };
        }
    }
}
