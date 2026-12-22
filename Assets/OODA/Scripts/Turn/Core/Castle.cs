using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The Squadron's target: the Adlerhorst, the enemy's black keep flying red flags on a crag on the volcano's
    /// north-east shoulder, its windows glowing like the lava, perched over the head of the main valley with the
    /// smoking cone towering behind it.
    /// The bombers must drop on it (see Bombing); the player picks the run-in track they fly to it (RunIn), and heavy flak
    /// rings it. Pure C#, no Unity: the places are metres on the map (x east, z north) like Arena's, and the routes come
    /// out in the flight core's feet, their heights worked out from the ground they cross.
    /// </summary>
    public static class Castle
    {
        /// <summary>The castle's crag on the map, metres (x east, z north): on the volcano's north-east shoulder, 2.1 km from
        /// its crater and 1.4 km west of the main valley's upper pass.</summary>
        public const double X = -800, Z = 5300;
        /// <summary>How tall the castle stands over the rock it is built on (its keep's roof), m.</summary>
        public const double TallM = 42;
        /// <summary>How high over the castle's roof the bombers cross it, m.</summary>
        public const double CrossM = 380;
        /// <summary>
        /// How near the castle's middle a bomb must land to hit it, ft: its curtain wall stands about 46 m out, and a
        /// 500 lb bomb's blast reaches some 30 m past where it lands (the vic's wing bombers fly 220 ft out to each side).
        /// </summary>
        public const double BombHitFt = 260;
        /// <summary>How far past the castle each track runs on after the drop, m.</summary>
        public const double PastM = 3000;
        /// <summary>The bombers' clearance over the ground anywhere within CorridorM of a track, m.</summary>
        public const double ClearM = 320, CorridorM = 500;

        public static Vec3d CentreFt => new Vec3d(X * Atmosphere.FtPerM, Z * Atmosphere.FtPerM, 0);

        /// <summary>A way in to the castle: its name, a line for the picker, and its turn points on the map (m), the castle last.</summary>
        public struct RunIn
        {
            public string name, blurb;
            public (double x, double z)[] points;
        }

        /// <summary>
        /// The three run-in tracks, each about 7 to 9 km from where the bombers join it. Up the main valley from the
        /// chalet lake (the longest, past the valley's flak), over the glacier from the north-east (the shortest and
        /// highest, round the back of the big massif) and in from the north-west sea across the high pass country.
        /// </summary>
        public static readonly RunIn[] Tracks =
        {
            new RunIn { name = "Up the Valley", blurb = "From the chalet lake straight up the main valley, then a hard turn west onto the castle under the volcano. The longest way in, over the valley's flak the whole way.",
                        points = new[] { (0.0, -2800.0), (0.0, -600.0), (513.0, 810.0), (0.0, 2219.0), (0.0, 3719.0), (X, Z) } },
            new RunIn { name = "Over the Glacier", blurb = "In from the north-east over the snowfields behind the great massif. The shortest run and the highest, with no flak until the castle's own.",
                        points = new[] { (8800.0, 7600.0), (5600.0, 6700.0), (3600.0, 6200.0), (X, Z) } },
            new RunIn { name = "The North Sea Gap", blurb = "In off the sea from the north-west, through the gap past the High Pass and across the head of the valley. A few guns guard the gap.",
                        points = new[] { (-6500.0, 9000.0), (-3000.0, 7900.0), (-300.0, 6700.0), (X, Z) } },
        };

        /// <summary>
        /// The heavy flak guns' places on the map (m): six round the castle on the slopes below it, two in the north-west
        /// gap, one on the glacier's edge. The valley's own guns (the world's flak sites) stand along the main valley.
        /// </summary>
        public static readonly (double x, double z)[] Guns =
        {
            (X + 1300, Z + 300), (X - 900, Z + 1000), (X - 1200, Z - 700), (X + 400, Z - 1400), (X + 1000, Z + 1300), (X - 200, Z + 1600),
            (-3400, 7500), (-1100, 7100),
            (5200, 6300),
        };

        /// <summary>
        /// A track as the bombers fly it, in feet (x east, y north, z up): its turn points, the castle, and PastM on the
        /// way it came in. The run in is flown level, as a bomber stream holds its bombing height, at ClearM over the
        /// highest ground within CorridorM of any leg up to the castle, and at least CrossM over the castle's roof
        /// (castleTopFt); past the castle it climbs over whatever is there.
        /// </summary>
        public static Vec3d[] Route(RunIn t, Func<double, double, double> groundFt, double castleTopFt)
        {
            int n = t.points.Length;
            var p = new (double x, double z)[n + 1];
            for (int k = 0; k < n; k++) p[k] = t.points[k];
            var (ax, az) = t.points[n - 2];
            double dx = X - ax, dz = Z - az, len = Math.Max(1, Math.Sqrt(dx * dx + dz * dz));
            p[n] = (X + dx / len * PastM, Z + dz / len * PastM);

            double m = Atmosphere.MPerFt;
            double G(double x, double z) => Math.Max(0, groundFt(x * Atmosphere.FtPerM, z * Atmosphere.FtPerM) * m);
            double Leg(int a, int b)
            {
                double top = 0;
                var (x0, z0) = p[a]; var (x1, z1) = p[b];
                double d = Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
                double ux = (x1 - x0) / Math.Max(1, d), uz = (z1 - z0) / Math.Max(1, d);
                int steps = Math.Max(1, (int)(d / 50));
                for (int s = 0; s <= steps; s++)
                {
                    double cx = x0 + (x1 - x0) * s / steps, cz = z0 + (z1 - z0) * s / steps;
                    for (double o = -CorridorM; o <= CorridorM; o += 100)
                        for (double f = -CorridorM; f <= CorridorM; f += 250)
                            top = Math.Max(top, G(cx - uz * o + ux * f, cz + ux * o + uz * f));
                }
                return top;
            }
            var legTop = new double[n];
            for (int k = 0; k < n; k++) legTop[k] = Leg(k, k + 1);
            // level all the way in at the height the highest stretch needs (a formation in close order climbing hard
            // bunches up), over the castle at least CrossM over its roof; on past it, up over whatever is there
            double level = castleTopFt * m + CrossM;
            for (int k = 0; k + 1 < n; k++) level = Math.Max(level, legTop[k] + ClearM);
            var h = new double[n + 1];
            for (int k = 0; k < n; k++) h[k] = level;
            h[n] = Math.Max(level, legTop[n - 1] + ClearM);
            var r = new Vec3d[n + 1];
            for (int k = 0; k <= n; k++) r[k] = new Vec3d(p[k].x * Atmosphere.FtPerM, p[k].z * Atmosphere.FtPerM, h[k] * Atmosphere.FtPerM);
            return r;
        }

        /// <summary>How far a track runs from its first point to the castle, m.</summary>
        public static double LengthM(RunIn t)
        {
            double d = 0;
            for (int k = 0; k + 1 < t.points.Length; k++)
            {
                var (x0, z0) = t.points[k]; var (x1, z1) = t.points[k + 1];
                d += Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
            }
            return d;
        }

        /// <summary>The guns within reachM of a track (its legs up to the castle), of the places given in metres (x, z).</summary>
        public static int GunsAlong(RunIn t, (double x, double z)[] guns, double reachM)
        {
            int count = 0;
            foreach (var (gx, gz) in guns)
            {
                for (int k = 0; k + 1 < t.points.Length; k++)
                {
                    var (x0, z0) = t.points[k]; var (x1, z1) = t.points[k + 1];
                    double vx = x1 - x0, vz = z1 - z0, vv = vx * vx + vz * vz;
                    double u = vv > 0 ? Math.Max(0, Math.Min(1, ((gx - x0) * vx + (gz - z0) * vz) / vv)) : 0;
                    double cx = x0 + vx * u - gx, cz = z0 + vz * u - gz;
                    if (cx * cx + cz * cz < reachM * reachM) { count++; break; }
                }
            }
            return count;
        }
    }
}
