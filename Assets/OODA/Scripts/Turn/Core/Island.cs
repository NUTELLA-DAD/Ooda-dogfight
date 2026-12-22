using System;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// What people have built on the island: the flat pads its towns and airfields stand on, its runways, and the roads
    /// outside the Alps' terrain. The land itself is Horseshoe's; both terrains (the Alps', Editor/AlpineLayout, and
    /// everything round it, Eastland) level to these pads last of all, so every building sits cleanly on its ground.
    /// Pure C#, deterministic on every machine. Metres, x east, z north; heights over sea level.
    /// </summary>
    public static class Island
    {
        /// <summary>The sea floor off the coast (matches AlpineWorld.Base + 20).</summary>
        public const double SeaFloorM = Horseshoe.SeaFloorM;

        /// <summary>How far past the island's waterline a point is, m: negative inland, 0 on the shore, positive at sea.</summary>
        public static double MainCoastM(double x, double z) => -Horseshoe.InlandM(x, z);

        /// <summary>The volcano's middle, its foot's radius, its rim's height and its crater's radius.</summary>
        public const double VolcanoX = Horseshoe.VolcanoX, VolcanoZ = Horseshoe.VolcanoZ, VolcanoRadiusM = Horseshoe.VolcanoRadiusM,
                            VolcanoTopM = Horseshoe.VolcanoTopM, CraterRadiusM = Horseshoe.CraterRadiusM;

        /// <summary>Whether a point is on the lava in the crater.</summary>
        public static bool InCrater(double x, double z)
        {
            double dx = x - VolcanoX, dz = z - VolcanoZ;
            return dx * dx + dz * dz < CraterRadiusM * 0.8 * CraterRadiusM * 0.8;
        }

        // ---------- the pads ----------

        /// <summary>A flat place to build on: round a point or along a line, its ground at one height out to radiusM and
        /// easing back to the ground round it over easeM more.</summary>
        public struct Pad
        {
            public string name;
            public double ax, az, bx, bz, radiusM, easeM, levelM;
            public double Distance(double x, double z)
            {
                double vx = bx - ax, vz = bz - az, len2 = vx * vx + vz * vz;
                double t = len2 < 1e-9 ? 0 : ((x - ax) * vx + (z - az) * vz) / len2;
                t = t < 0 ? 0 : t > 1 ? 1 : t;
                double dx = x - (ax + vx * t), dz = z - (az + vz * t);
                return Math.Sqrt(dx * dx + dz * dz);
            }
        }

        static Pad Round(string name, double x, double z, double r, double ease, double level) =>
            new Pad { name = name, ax = x, az = z, bx = x, bz = z, radiusM = r, easeM = ease, levelM = level };
        static Pad Along(string name, double ax, double az, double bx, double bz, double r, double ease, double level) =>
            new Pad { name = name, ax = ax, az = az, bx = bx, bz = bz, radiusM = r, easeM = ease, levelM = level };

        /// <summary>A runway: its two ends, its width, and which pad it lies on.</summary>
        public struct Runway { public string name; public double ax, az, bx, bz, widthM, levelM; }

        public const int HarbourTown = 0, Crossroads = 1, OasisTown = 2, CityAirport = 3, DesertStrip = 4, IslandStrip = 5, Lighthouse = 6;

        public static readonly Pad[] Pads =
        {
            Round("Harbour Town",  1150, -6350, 400,  420, 8),              // on the lagoon, north of the river's mouth
            Round("Crossroads",   13700,  3650, 380,  620, 40),             // on the lagoon's north-east shore, under the scrub hills
            Round("Oasis Town",   21900, -8600, 340,  420, 30),
            Along("City Airport", -5250, -6900, -3150, -6300, 260, 420, 22), // south of the city, at the end of the Alps
            Along("Desert Strip", 18300, -9500, 19750, -8950, 210, 360, 34),
            Along("Island Strip", -11950, -7080, -11650, -5920, 170, 170, 12),
            Round("Lighthouse",     900, -10350, 60, 160, 5),               // the green arm's tip, at the mouth of the lagoon
        };

        public static readonly Runway[] Runways =
        {
            new Runway { name = "City Airport", ax = -5050, az = -6843, bx = -3350, bz = -6357, widthM = 70, levelM = 22 },
            new Runway { name = "Desert Strip", ax = 18400, az = -9462, bx = 19650, bz = -8988, widthM = 50, levelM = 34 },
            new Runway { name = "Island Strip", ax = -11930, az = -7000, bx = -11670, bz = -6000, widthM = 46, levelM = 12 },
        };

        /// <summary>A road outside the Alps (theirs are AlpineRoads'): its line's corners (x, z pairs), its width, and whether
        /// it is a main road (the loop that ties the towns together) or a lane.</summary>
        public struct Road { public string name; public double[] xz; public double widthM; public bool main; }

        public static readonly Road[] Roads =
        {
            new Road { name = "Crossroads to Oasis Town", main = true, widthM = 9, xz = new double[] { 13700, 3650, 14700, 2700, 16100, 1500, 16500, -500, 16700, -2600, 16300, -4700 } },
            new Road { name = "Oasis Town to the Desert Strip", main = true, widthM = 9, xz = new double[] { 21900, -8600, 20900, -8750, 19750, -8950 } },
        };

        /// <summary>A road's line: a smooth curve through its corners, a point every stepM or so (x, z pairs).</summary>
        public static double[] RoadLine(Road road, double stepM)
        {
            var line = new System.Collections.Generic.List<double>();
            int n = road.xz.Length / 2;
            double X(int k) => road.xz[Math.Min(Math.Max(k, 0), n - 1) * 2];
            double Z(int k) => road.xz[Math.Min(Math.Max(k, 0), n - 1) * 2 + 1];
            double Curve(double p0, double p1, double p2, double p3, double t) =>
                0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t);
            for (int s = 0; s + 1 < n; s++)
            {
                double dx = X(s + 1) - X(s), dz = Z(s + 1) - Z(s);
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(dx * dx + dz * dz) / stepM));
                for (int k = 0; k < steps; k++)
                {
                    double t = k / (double)steps;
                    line.Add(Curve(X(s - 1), X(s), X(s + 1), X(s + 2), t));
                    line.Add(Curve(Z(s - 1), Z(s), Z(s + 1), Z(s + 2), t));
                }
            }
            line.Add(X(n - 1)); line.Add(Z(n - 1));
            return line.ToArray();
        }

        // A road's bed: the ground under it cut and filled to an even grade (the ground along its line, smoothed over
        // some 300 m either way and kept above the water), so a road over the dunes is a road and not a staircase.
        sealed class Grade { public double[] xz, y; public double minX, maxX, minZ, maxZ, halfM; }
        const double GradeStepM = 20, GradeEaseM = 46;
        static Grade[] grades;

        static Grade[] MakeGrades(Func<double, double, double> bare)
        {
            var made = new Grade[Roads.Length];
            for (int r = 0; r < Roads.Length; r++)
            {
                var g = new Grade { xz = RoadLine(Roads[r], GradeStepM), halfM = Roads[r].widthM / 2 + 4 };
                int n = g.xz.Length / 2;
                var y = new double[n];
                g.minX = g.minZ = double.MaxValue; g.maxX = g.maxZ = double.MinValue;
                for (int k = 0; k < n; k++)
                {
                    y[k] = Math.Max(2.6, bare(g.xz[k * 2], g.xz[k * 2 + 1]));
                    g.minX = Math.Min(g.minX, g.xz[k * 2]); g.maxX = Math.Max(g.maxX, g.xz[k * 2]);
                    g.minZ = Math.Min(g.minZ, g.xz[k * 2 + 1]); g.maxZ = Math.Max(g.maxZ, g.xz[k * 2 + 1]);
                }
                for (int pass = 0; pass < 2; pass++)
                {
                    var s = new double[n];
                    for (int k = 0; k < n; k++)
                    {
                        int w = Math.Min(15, Math.Min(k, n - 1 - k));
                        double sum = 0;
                        for (int q = k - w; q <= k + w; q++) sum += y[q];
                        s[k] = sum / (2 * w + 1);
                    }
                    y = s;
                }
                g.y = y;
                made[r] = g;
            }
            return made;
        }

        /// <summary>The height of a road's surface at its point nearest (x, z): its graded bed. Over a river the bed is not
        /// filled in, so this is where the bridge's deck runs.</summary>
        public static double RoadLevelM(int road, double x, double z)
        {
            var all = grades;
            if (all == null) { Eastland.Raw(Roads[road].xz[0], Roads[road].xz[1]); all = grades; }
            var g = all[road];
            double best = double.MaxValue, at = 0;
            for (int k = 0; k + 1 < g.y.Length; k++)
            {
                double ax = g.xz[k * 2], az = g.xz[k * 2 + 1], vx = g.xz[k * 2 + 2] - ax, vz = g.xz[k * 2 + 3] - az;
                double len2 = vx * vx + vz * vz, t = len2 < 1e-9 ? 0 : ((x - ax) * vx + (z - az) * vz) / len2;
                t = t < 0 ? 0 : t > 1 ? 1 : t;
                double dx = x - (ax + vx * t), dz = z - (az + vz * t), d2 = dx * dx + dz * dz;
                if (d2 < best) { best = d2; at = g.y[k] + (g.y[k + 1] - g.y[k]) * t; }
            }
            return at;
        }

        /// <summary>The ground with the roads' beds cut into it. bare is the ground without them (what the beds are
        /// graded from).</summary>
        public static double WithRoads(double x, double z, double h, Func<double, double, double> bare)
        {
            var all = grades;
            if (all == null) { all = MakeGrades(bare); grades = all; }
            double dry = Eastland.Smooth(-4, -1, h);      // a river's bed is left alone: the road bridges it
            if (dry <= 0) return h;
            foreach (var g in all)
            {
                double reach = g.halfM + GradeEaseM;
                if (x < g.minX - reach || x > g.maxX + reach || z < g.minZ - reach || z > g.maxZ + reach) continue;
                double best = reach * reach, at = 0;
                int n = g.y.Length;
                for (int k = 0; k + 1 < n; k++)
                {
                    double ax = g.xz[k * 2], az = g.xz[k * 2 + 1], vx = g.xz[k * 2 + 2] - ax, vz = g.xz[k * 2 + 3] - az;
                    double qx = x - ax, qz = z - az;
                    if (Math.Abs(qx) > reach + 30 || Math.Abs(qz) > reach + 30) continue;
                    double len2 = vx * vx + vz * vz, t = len2 < 1e-9 ? 0 : (qx * vx + qz * vz) / len2;
                    t = t < 0 ? 0 : t > 1 ? 1 : t;
                    double dx = qx - vx * t, dz = qz - vz * t, d2 = dx * dx + dz * dz;
                    if (d2 < best) { best = d2; at = g.y[k] + (g.y[k + 1] - g.y[k]) * t; }
                }
                if (best >= reach * reach) continue;
                h += (at - h) * dry * (1 - Eastland.Smooth(g.halfM, reach, Math.Sqrt(best)));
            }
            return h;
        }

        /// <summary>The ground with the pads laid on it.</summary>
        public static double WithPads(double x, double z, double h)
        {
            foreach (var p in Pads)
            {
                double reach = p.radiusM + p.easeM;
                if (x < Math.Min(p.ax, p.bx) - reach || x > Math.Max(p.ax, p.bx) + reach || z < Math.Min(p.az, p.bz) - reach || z > Math.Max(p.az, p.bz) + reach) continue;
                double d = p.Distance(x, z);
                if (d >= reach) continue;
                h += (p.levelM - h) * (1 - Eastland.Smooth(p.radiusM, reach, d));
            }
            return h;
        }
    }
}
