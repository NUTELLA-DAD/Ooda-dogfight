using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The Squadron's target: the Adlerhorst, the enemy's black keep flying red flags on a crag on the volcano's
    /// shoulder, its windows glowing like the lava, at the head of Red Canyon with the smoking cone towering behind it.
    /// The bombers must drop on it (see Bombing); the player picks the run-in track they fly to it (RunIn), and heavy flak
    /// rings it. Pure C#, no Unity: the places are metres on the map (x east, z north) like Arena's, and the routes come
    /// out in the flight core's feet, their heights worked out from the ground they cross.
    /// </summary>
    public static class Castle
    {
        /// <summary>The castle's crag on the map, metres (x east, z north): Horseshoe raises it.</summary>
        public const double X = Horseshoe.CastleX, Z = Horseshoe.CastleZ;
        /// <summary>How tall the castle stands over the rock it is built on (its keep's roof), m.</summary>
        public const double TallM = 42 * Scale;
        /// <summary>How many times the size of its drawing (Fx/CastleShape) the castle stands, so that it can be seen from the lagoon.</summary>
        public const double Scale = 1.8;
        /// <summary>How high over the castle's roof the bombers cross it, m.</summary>
        public const double CrossM = 380;
        /// <summary>
        /// How near the castle's middle a bomb must land to hit it, ft: its curtain wall stands about 83 m out, and a
        /// 500 lb bomb's blast reaches some 15 to 30 m past where it lands (the vic's wing bombers fly 220 ft out to each side).
        /// </summary>
        public const double BombHitFt = 330;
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
        /// The three run-in tracks. Up the northern half of Red Canyon (the longest, over the canyon's guns), straight in
        /// over the lagoon with the lava on the left (the shortest), and in off the north sea over the range behind the castle.
        /// </summary>
        public static readonly RunIn[] Tracks =
        {
            new RunIn { name = "The Canyon Run", blurb = "Into Red Canyon where it bends north, and up it to the castle at its head. The longest way in, with guns along the rims.",
                        points = new[] { (20100.0, -500.0), (18900.0, 2500.0), (15500.0, 5000.0), (X, Z) } },
            new RunIn { name = "Over the Lagoon", blurb = "Straight up the lagoon past the lava's mouth and climb onto the castle. The shortest way in, with no flak until the castle's own.",
                        points = new[] { (9300.0, -3000.0), (10450.0, 1800.0), (X, Z) } },
            new RunIn { name = "The North Sea Gap", blurb = "In off the sea from the north-east, over the snowy range and down onto the castle from behind. A few guns guard the crest.",
                        points = new[] { (18500.0, 13200.0), (15800.0, 10800.0), (13600.0, 8700.0), (X, Z) } },
        };

        /// <summary>
        /// The heavy flak guns' places on the map (m): six round the castle on the slopes below it, two on the northern crest,
        /// one on the canyon's rim. The farmland and the valley have their own guns (the world's flak sites).
        /// </summary>
        public static readonly (double x, double z)[] Guns =
        {
            (X + 1300, Z + 300), (X - 900, Z + 1000), (X - 1200, Z - 700), (X + 400, Z - 1400), (X + 1000, Z + 1300), (X - 200, Z + 1600),
            (14900, 9500), (13400, 9900),
            (17300, 5400),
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
