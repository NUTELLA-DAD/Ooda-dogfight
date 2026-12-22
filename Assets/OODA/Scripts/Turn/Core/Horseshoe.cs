using System;
using System.Collections.Generic;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The shape of the whole island: a horseshoe round a lagoon that opens to the south. At its top stands the volcano, the
    /// highest ground there is, its lava running down into the lagoon and the villain's castle on a crag on its shoulder. The
    /// west arm is the green one: the Alps, a mountain lake, the city with the peaks rising straight behind it, and farmland
    /// at the tip. The east arm is the dry one: scrub, then red mesas cut by one long canyon that leads from the sea at the
    /// arm's tip up to the castle, and desert with the pyramids.
    ///
    /// Everything is one function of the map, LandM, so no two parts of the world can meet at a step, and one set of biome
    /// weights, BiomesAt, that always add up to 1, so every kind of country fades into the next.
    ///
    /// Pure C#, deterministic on every machine. Metres, x east, z north; heights over sea level.
    /// </summary>
    public static class Horseshoe
    {
        // ---------- the numbers ----------

        public const double SeaFloorM = -60;

        /// <summary>The volcano: its middle, how far out its foot is, its rim's height, and its crater.</summary>
        public const double VolcanoX = 8000, VolcanoZ = 8000, VolcanoRadiusM = 4800, VolcanoTopM = 3400, CraterRadiusM = 380, LavaLakeM = 3200;
        /// <summary>The castle's crag: where it is, how high its top is and how far out its foot.</summary>
        public const double CastleX = 11600, CastleZ = 6600, CastleTopM = 1750, CastleCragM = 1000, CastleFlatM = 125;
        /// <summary>The city's middle, how far it reaches east and north of it, and the height of its streets.</summary>
        public const double CityX = -1700, CityZ = -1600, CityHalfX = 3050, CityHalfZ = 4200, CityStreetM = 4;
        /// <summary>Half the canyon's floor, how far its walls take to rise, and how high its rims stand over the floor.</summary>
        public const double CanyonHalfFloorM = 95, CanyonWallM = 130, CanyonDeepM = 430;
        /// <summary>Half the width of a river, and of the lava's glowing stream.</summary>
        public const double RiverHalfM = 45, LavaHalfM = 80;

        // ---------- the kinds of country ----------

        public const int Pine = 0, Meadow = 1, Farm = 2, Alpine = 3, Ash = 4, Mesa = 5, Desert = 6, Scrub = 7, Kinds = 8;

        /// <summary>A patch of one kind of country: its middle and how far it reaches.</summary>
        static readonly (int kind, double x, double z, double reach)[] Patches =
        {
            (Alpine, 1500, 7500, 3300), (Pine, -3000, 4500, 3600), (Meadow, -1500, 0, 3300), (Farm, -2700, -8000, 3700), (Meadow, 500, -9500, 2000),
            (Ash, 9700, 5700, 2800), (Scrub, 16500, 6600, 2600), (Mesa, 19500, 900, 3100), (Desert, 21300, -6300, 4500), (Desert, 17500, -9500, 2700),
            (Pine, 8000, -3500, 1500),
        };

        // ---------- the lines everything hangs on ----------

        /// <summary>A smooth line through a few corners, with a value that changes along it (a height, usually).</summary>
        sealed class Line
        {
            public readonly double[] x, z, v;
            readonly double minX, maxX, minZ, maxZ;

            public Line(double[] corners, double[] values, bool closed = false)
            {
                int n = corners.Length / 2, legs = closed ? n : n - 1;
                const int Steps = 12;
                int At(int k) => closed ? (k % n + n) % n : Math.Max(0, Math.Min(n - 1, k));
                double Curve(int off, int s, double t)
                {
                    double a = corners[At(s - 1) * 2 + off], b = corners[At(s) * 2 + off], c = corners[At(s + 1) * 2 + off], d = corners[At(s + 2) * 2 + off];
                    return 0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
                }
                x = new double[legs * Steps + 1]; z = new double[x.Length]; v = new double[x.Length];
                minX = minZ = double.MaxValue; maxX = maxZ = double.MinValue;
                for (int k = 0; k < x.Length; k++)
                {
                    int s = Math.Min(k / Steps, legs - 1);
                    double t = (k - s * Steps) / (double)Steps;
                    x[k] = Curve(0, s, t); z[k] = Curve(1, s, t);
                    if (values != null)
                    {
                        double at = k / (double)(x.Length - 1) * (values.Length - 1);
                        int i = Math.Min((int)at, values.Length - 2);
                        v[k] = values[i] + (values[i + 1] - values[i]) * (at - i);
                    }
                    minX = Math.Min(minX, x[k]); maxX = Math.Max(maxX, x[k]); minZ = Math.Min(minZ, z[k]); maxZ = Math.Max(maxZ, z[k]);
                }
            }

            /// <summary>How far a point is from the line and the line's value there; reach if it is further off than that.</summary>
            public double Distance(double px, double pz, double reach, out double value)
            {
                value = v[0];
                if (px < minX - reach || px > maxX + reach || pz < minZ - reach || pz > maxZ + reach) return reach;
                double best = reach * reach;
                for (int k = 0; k + 1 < x.Length; k++)
                {
                    double vx = x[k + 1] - x[k], vz = z[k + 1] - z[k], qx = px - x[k], qz = pz - z[k];
                    double t = (qx * vx + qz * vz) / Math.Max(1e-9, vx * vx + vz * vz);
                    t = t < 0 ? 0 : t > 1 ? 1 : t;
                    double dx = qx - vx * t, dz = qz - vz * t, d2 = dx * dx + dz * dz;
                    if (d2 < best) { best = d2; value = v[k] + (v[k + 1] - v[k]) * t; }
                }
                return Math.Sqrt(best);
            }

            /// <summary>The line's value near a point, blended from all of the line by nearness, so that it changes smoothly
            /// even where two bends of the line are equally near.</summary>
            public double SoftValue(double px, double pz)
            {
                double sum = 0, all = 0;
                for (int k = 0; k < x.Length; k += 2)
                {
                    double dx = px - x[k], dz = pz - z[k], w = 1 / (dx * dx + dz * dz + 160000);
                    w *= w * w;
                    sum += w * v[k]; all += w;
                }
                return sum / all;
            }

            /// <summary>Whether a point is inside the line, when it closes on itself.</summary>
            public bool Inside(double px, double pz)
            {
                bool inside = false;
                for (int k = 0; k + 1 < x.Length; k++)
                    if (z[k] > pz != z[k + 1] > pz && px < (x[k + 1] - x[k]) * (pz - z[k]) / (z[k + 1] - z[k]) + x[k]) inside = !inside;
                return inside;
            }
        }

        static readonly Line Shore = new Line(new double[]
        {
            -8500, -1500,  -8200, 4500,  -4600, 8800,  1000, 11500,  7500, 12500,  14500, 11800,  20300, 9000,  24300, 4600,  25200, -1500,
            23800, -7000,  20000, -10900,  16300, -10700,  14500, -7600,  15700, -3700,  15300, 200,  12300, 3000,  8400, 3700,  4300, 2900,
            1500, 300,  1500, -3700,  2600, -7300,  1200, -10900,  -2700, -11200,  -6600, -7300,
        }, null, closed: true);

        /// <summary>A mountain range: its crest, the crest's height along it, and how far its flanks reach.</summary>
        static readonly (Line crest, double flankM)[] Ranges =
        {
            // the Alps: off the volcano's west shoulder and down behind the city
            (new Line(new double[] { 5500, 8200, 2200, 8700, -1200, 6900, -3900, 4000, -5100, 500, -5300, -3700 }, new double[] { 1500, 1700, 1650, 1600, 1600, 1100 }), 1500),
            // the spur that closes the lake's valley on the east
            (new Line(new double[] { 2600, 7600, 1700, 5200, 900, 3500 }, new double[] { 1300, 950, 350 }), 1100),
            // the range over the castle, running down into the scrub
            (new Line(new double[] { 10600, 9000, 14000, 9700, 17300, 8700, 20500, 6500 }, new double[] { 1600, 1400, 1000, 300 }), 1300),
        };

        /// <summary>The river, with the water's height along it: down the headwall of the high valley, past the village into the
        /// lake, down a kilometre of rapids into the city, and out to the lagoon.</summary>
        static readonly Line River = new Line(new double[] { -300, 7900, -1050, 6950, -1750, 5950, -1650, 5150, -1600, 4300, -1650, 3500, -1700, 2650, -1700, 500, -1700, -1600, -1700, -4600, -300, -6700, 2300, -7700 },
                                              new double[] { 780, 500, 62, 47, 45, 44, 3, 0, 0, 0, 0, 0 });
        public const double LakeX = -1600, LakeZ = 4300, LakeRx = 480, LakeRz = 680, LakeM = 45;

        /// <summary>The river's line from its spring to the lagoon: x, z and the water's height there, a point every few hundred metres.</summary>
        public static (double x, double z, double waterM)[] RiverLine
        {
            get
            {
                var line = new (double, double, double)[River.x.Length];
                for (int k = 0; k < line.Length; k++) line[k] = (River.x[k], River.z[k], River.v[k]);
                return line;
            }
        }

        /// <summary>The lava's line from the crater's lip to the lagoon: x, z and the height of its bed, a point every hundred metres or so.</summary>
        public static (double x, double z, double bedM)[] LavaLine
        {
            get
            {
                var line = new (double, double, double)[Lava.x.Length];
                for (int k = 0; k < line.Length; k++) line[k] = (Lava.x[k], Lava.z[k], Lava.v[k]);
                return line;
            }
        }

        /// <summary>Half the river's width where its water is at a height: a mountain stream up in the valley, a broad river in the city.</summary>
        public static double RiverHalf(double waterM) => RiverHalfM - 25 * Smooth(15, 60, waterM);

        /// <summary>The canyon run, with its floor's height: from the sea at the east arm's tip up to the castle's foot.</summary>
        static readonly Line Canyon = new Line(new double[]
        {
            15000, -6900,  18000, -6700,  18700, -4500,  20700, -3300,  19900, -900,  21000, 1100,  18800, 2400,  18300, 4500,  15700, 4900,  14600, 6100,  12900, 6300,
        }, new double[] { -6, 4, 10, 20, 35, 60, 100, 180, 320, 520, 800 });

        /// <summary>The lava, from the crater's south lip to the lagoon.</summary>
        static readonly Line Lava = new Line(new double[] { 8000, 7850, 8120, 7100, 8450, 6300, 8420, 5500, 8250, 4700, 8380, 3800, 8750, 2800 }, new double[] { 0, 0 });

        /// <summary>The islets: middle, half axes, and how high they stand.</summary>
        static readonly (double x, double z, double rx, double rz, double topM)[] Islets =
        {
            (8000, -3500, 1300, 900, 120), (6100, -6800, 700, 450, 40), (10600, -7600, 800, 500, 50), (8300, -11500, 1500, 600, 16),
            (-12000, 6500, 900, 1300, 140), (-11800, -6500, 800, 1000, 60), (28500, 5500, 800, 1200, 60), (28800, -5000, 700, 1000, 40),
            (-6300, 12300, 900, 450, 110), (22500, 12600, 1000, 480, 70),
        };

        // ---------- the coast ----------

        // The distance to the shore is the same few hundred sums everywhere, so it is worked out once on a coarse grid.
        const double CoarseM = 100, CoarseX0 = -17000, CoarseZ0 = -15000;
        const int CoarseNx = 501, CoarseNz = 301;
        static readonly float[] coarse = MakeCoarse();

        static float[] MakeCoarse()
        {
            var g = new float[CoarseNx * CoarseNz];
            // (on one thread: this runs while the class is still being set up, when another thread would wait for it for ever)
            for (int j = 0; j < CoarseNz; j++)
            {
                double z = CoarseZ0 + j * CoarseM;
                for (int i = 0; i < CoarseNx; i++)
                {
                    double x = CoarseX0 + i * CoarseM, d = Shore.Distance(x, z, 40000, out _);
                    g[j * CoarseNx + i] = (float)(Shore.Inside(x, z) ? d : -d);
                }
            }
            return g;
        }

        /// <summary>How far inland a point is, m: 0 on the waterline, less than 0 out at sea. The islets are not in it.</summary>
        public static double InlandM(double x, double z)
        {
            double fx = Math.Max(0, Math.Min(CoarseNx - 1.001, (x - CoarseX0) / CoarseM)), fz = Math.Max(0, Math.Min(CoarseNz - 1.001, (z - CoarseZ0) / CoarseM));
            int i = (int)fx, j = (int)fz, k = j * CoarseNx + i;
            double u = fx - i, w = fz - j;
            double a = coarse[k] + (coarse[k + 1] - coarse[k]) * u, b = coarse[k + CoarseNx] + (coarse[k + CoarseNx + 1] - coarse[k + CoarseNx]) * u;
            double d = a + (b - a) * w;
            // headlands and coves
            return d + 1100 * (N(x, z, 2300, 1) - 0.5) + 420 * (N(x, z, 820, 2) - 0.5) + 130 * (N(x, z, 300, 3) - 0.5);
        }

        // ---------- the country ----------

        /// <summary>How much of each kind of country a point is in (indexed by Pine to Scrub); they add up to 1.</summary>
        public static void BiomesAt(double x, double z, double[] w)
        {
            // the patches' edges wander by up to 1.8 km, so nothing meets along a line
            double wx = x + 3600 * (N(x, z, 2600, 4) - 0.5) + 700 * (N(x, z, 700, 5) - 0.5), wz = z + 3600 * (N(x, z, 2600, 6) - 0.5) + 700 * (N(x, z, 700, 7) - 0.5);
            for (int k = 0; k < Kinds; k++) w[k] = 1e-6;
            w[Meadow] = 2e-3;
            foreach (var p in Patches)
            {
                double dx = wx - p.x, dz = wz - p.z;
                w[p.kind] += Math.Exp(-1.6 * (dx * dx + dz * dz) / (p.reach * p.reach));
            }
            double sum = 0;
            for (int k = 0; k < Kinds; k++) { w[k] = Math.Pow(w[k], 1.5); sum += w[k]; }
            // the canyon is red rock all the way, and the land round the lava is ash
            double red = CanyonCountry(x, z), ash = (1 - red) * Smooth(1100, 450, LavaDistanceM(x, z) + 500 * (N(x, z, 600, 8) - 0.5));
            for (int k = 0; k < Kinds; k++) w[k] *= (1 - red - ash) / sum;
            w[Mesa] += red; w[Ash] += ash;
        }

        static double CanyonCountry(double x, double z)
        {
            double d = Canyon.Distance(x, z, 2600, out _);
            return d >= 2600 ? 0 : Smooth(1500, 800, d + 700 * (N(x, z, 700, 9) - 0.5));
        }

        /// <summary>How far a point is from the middle of the lava's stream, m (at most 2,500), the crater included.</summary>
        public static double LavaDistanceM(double x, double z) => Lava.Distance(x, z, 2500, out _);

        /// <summary>How far a point is from the middle of the canyon, m (at most 3,000), and the height of the canyon's floor there.</summary>
        public static double CanyonDistanceM(double x, double z, out double floorM) => Canyon.Distance(x, z, 3000, out floorM);

        /// <summary>How far a point is from the middle of the river, m (at most 2,000), and the water's height there.</summary>
        public static double RiverDistanceM(double x, double z, out double waterM) => River.Distance(x, z, 2000, out waterM);

        /// <summary>The lake's shore: 1 on it, less in the water.</summary>
        public static double LakeR(double x, double z)
        {
            double ex = (x - LakeX) / LakeRx, ez = (z - LakeZ) / LakeRz;
            return Math.Sqrt(ex * ex + ez * ez) + 0.35 * (N(x, z, 520, 10) - 0.5);
        }

        /// <summary>How much of the ground is the volcano's own black rock and ash, 0 to 1: its cone, the castle's crag, and the land round the lava.
        /// Both terrains (the Alps' and Eastland's) colour the volcano by this, so it is one mountain across their seam.</summary>
        public static double AshAt(double x, double z)
        {
            double dx = x - VolcanoX, dz = z - VolcanoZ, r = Math.Sqrt(dx * dx + dz * dz);
            if (r > VolcanoRadiusM + 1500) return 0;
            double wander = 1200 * (N(x, z, 620, 22) - 0.5), cx = x - CastleX, cz = z - CastleZ;
            double cone = Math.Max(Smooth(4300, 3000, r + wander), Smooth(1150, 700, Math.Sqrt(cx * cx + cz * cz) + 0.5 * wander));
            return Math.Max(cone, Smooth(1100, 450, LavaDistanceM(x, z) + 500 * (N(x, z, 600, 8) - 0.5)));
        }

        /// <summary>The city's edge: 1 on it, less inside, 2 some 2.4 km out.</summary>
        public static double CityR(double x, double z) => 1 + City.BoundaryM(x, z) / 2400;

        // ---------- the ground ----------

        [ThreadStatic] static double[] mix;

        /// <summary>The ground at a point, m over the sea (under 0: the bed of the sea or of a river).</summary>
        public static double LandM(double x, double z)
        {
            double inland = InlandM(x, z), h = SeaFloorM;
            if (inland > -900)
            {
                h = Country(x, z);
                // the land comes down over its last 700 m to a beach, and shelves away under the water
                // (quickly at first: a wide shallow would be all white surf)
                h = inland > 0 ? 2.5 + (h - 2.5) * Smooth(0, 700, inland) : 2.5 + (SeaFloorM + 4 - 2.5) * Smooth(0, -800, inland) - 4 * Smooth(0, -70, inland);
                if (inland > -500) h = Cut(x, z, h);
            }
            foreach (var s in Islets)
            {
                double ex = (x - s.x) / s.rx, ez = (z - s.z) / s.rz, r2 = ex * ex + ez * ez;
                if (r2 > 9) continue;
                double past = (Math.Sqrt(r2) - 1) * Math.Min(s.rx, s.rz) + 380 * (N(x, z, 560, 12) - 0.5);
                double top = 2.5 + s.topM * Smooth(0, -380, past) * (0.5 + 0.8 * N(x, z, 330, 13));
                h = Math.Max(h, past < 0 ? top : 2.5 + (SeaFloorM - 2.5) * Smooth(0, 520, past));
            }
            return h;
        }

        /// <summary>The ground before the coast, the rivers and the canyon are cut into it.</summary>
        static double Country(double x, double z)
        {
            var w = mix ??= new double[Kinds];
            BiomesAt(x, z, w);
            double fold = Crests(x, z, 2100, 14), fine = Crests(x, z, 760, 15), knoll = N(x, z, 620, 16);

            // each kind of country's own ground: farmland nearly flat, pine country in ridges, dunes in the desert
            double h = 14 + 95 * knoll * knoll * (1 - 0.75 * w[Farm] - 0.6 * w[Desert]) + w[Pine] * 190 * fold + w[Alpine] * 260 * fold + w[Scrub] * 130 * fold;
            double u = (x * 0.8 + z * 0.6) / 430 + 1.6 * N(x, z, 1800, 17), s = u - Math.Floor(u);
            h += 34 * w[Desert] * w[Desert] * (s < 0.75 ? s / 0.75 : (1 - s) / 0.25);

            // the ranges
            foreach (var (crest, flank) in Ranges)
            {
                double d = crest.Distance(x, z, flank * 2.6, out double top);
                if (d >= flank * 2.6) continue;
                double up = Math.Exp(-Math.Pow(d / flank, 1.6)) * Smooth(flank * 2.6, flank * 1.6, d);
                h = Math.Max(h, h * 0.4 + top * up * (0.50 + 0.52 * fold * (0.65 + 0.5 * fine) + 0.16 * fine));
            }

            // the red mesas: flat tops in steps, highest over the canyon
            if (w[Mesa] > 0.25)
            {
                double floor = Canyon.SoftValue(x, z);
                double lift = Smooth(0.32, 0.58, w[Mesa] + 0.22 * (fine - 0.5));
                double top = floor + CanyonDeepM * (0.72 + 0.5 * N(x, z, 1100, 18));
                double step = top / 85, f = step - Math.Floor(step);
                top = 85 * (Math.Floor(step) + Smooth(0.35, 0.75, f));
                h += (Math.Max(top, h) - h) * lift;
            }

            // the volcano: ribs down its sides, a crater with a lake of lava
            double vx = x - VolcanoX, vz = z - VolcanoZ, r = Math.Sqrt(vx * vx + vz * vz);
            if (r < VolcanoRadiusM)
            {
                double a = Math.Atan2(vz, vx), v = 1 - r / VolcanoRadiusM;
                double rib = 0.5 + 0.5 * Math.Sin(15 * a + 6 * N(x, z, 700, 19));
                double cone = (VolcanoTopM + 90 * Math.Sin(5 * a + 1)) * Math.Pow(Math.Min(1, v / (1 - CraterRadiusM / VolcanoRadiusM)), 1.6) * (1 - 0.30 * rib * 4 * v * (1 - v) * Smooth(0.9, 0.7, v));
                if (r < CraterRadiusM) cone = LavaLakeM + (VolcanoTopM - LavaLakeM) * Smooth(CraterRadiusM * 0.7, CraterRadiusM, r);
                h = Math.Max(cone, h) + 0.35 * Math.Min(cone, h) * Smooth(0.45, 0.05, v);
            }

            // the castle's crag
            double cx = x - CastleX, cz = z - CastleZ, c = Math.Sqrt(cx * cx + cz * cz);
            if (c < CastleCragM)
            {
                double crag = CastleTopM * (c < CastleFlatM ? 1 : 1 - 0.72 * Math.Pow((c - CastleFlatM) / (CastleCragM - CastleFlatM), 0.8) * (0.85 + 0.3 * fine));
                double hold = Smooth(CastleCragM, CastleCragM * 0.6, c);
                h = Math.Max(h * (1 - hold) + Math.Min(h, crag) * hold, crag * Smooth(CastleCragM, CastleCragM * 0.75, c));
            }

            // the city lies level, and its edge climbs with the ground
            double cr = CityR(x, z);
            if (cr < 1.45)
            {
                double level = Smooth(1.45, 1.02, cr + 0.16 * (N(x, z, 700, 11) - 0.5) * Smooth(1, 1.1, cr));
                h += (CityStreetM - 1.6 + 1.2 * Smooth(1.0, 1.03, cr) + 0.08 * Math.Max(0, h - CityStreetM) * Smooth(0.98, 1.1, cr) - h) * level;
            }
            return h;
        }

        /// <summary>The ground with the canyon, the river and the lake cut into it, and the lava's bed.</summary>
        static double Cut(double x, double z, double h)
        {
            double d = Canyon.Distance(x, z, 420, out double floor);
            if (d < 420)
            {
                double edge = d + 45 * (N(x, z, 240, 20) - 0.5);
                h = Math.Min(h, floor + (Math.Max(h, floor) - floor) * Smooth(CanyonHalfFloorM, CanyonHalfFloorM + CanyonWallM, edge));
            }

            d = River.Distance(x, z, 1500, out double water);
            if (d < 1500) d = Math.Max(Math.Min(d, RiverHalfM), d + Smooth(150, 700, d) * 520 * (N(x, z, 900, 21) - 0.5));
            // the city keeps the river between its walls
            double half = RiverHalf(water) + (City.RiverHalfM - RiverHalfM) * Smooth(1.12, 1.0, CityR(x, z));
            // and it opens into an estuary at its mouth, under the Harbour Bridge
            if (z < -6000) half += 340 * Smooth(-300, 1000, x);
            if (d < 1500) h = Math.Min(h, d < half ? water - 7 : water - 1.5 + (d - half) * 0.10 + Math.Pow(Math.Max(0, d - half - 250) / 420, 2) * 60);

            double lake = LakeR(x, z);
            if (lake < 1.8) h = Math.Min(h, lake < 1 ? LakeM - 26 * (1 - lake * lake) - 1 : LakeM + 70 * (lake - 1) + 700 * Math.Pow(lake - 1, 2.5));

            // the lava has worn its own bed, which never climbs (lavaBed), with a bank of crust either side
            d = Lava.Distance(x, z, 700, out double bed);
            double vx = x - VolcanoX, vz = z - VolcanoZ;
            if (d < 700 && vx * vx + vz * vz > CraterRadiusM * CraterRadiusM)
                h = Math.Min(h, bed + 14 * Smooth(LavaHalfM, LavaHalfM * 1.8, d) + 0.55 * Math.Max(0, d - LavaHalfM * 1.8));
            return h;
        }

        // The lava's bed along its line: the ground there, made never to climb on the way down. Worked out once, last of all,
        // because it asks for the ground itself.
        static readonly bool lavaBed = MakeLavaBed();
        static bool MakeLavaBed()
        {
            double low = VolcanoTopM;
            for (int k = 0; k < Lava.x.Length; k++)
            {
                double inland = InlandM(Lava.x[k], Lava.z[k]);
                double g = Country(Lava.x[k], Lava.z[k]) * Smooth(0, 700, inland) - 8;
                Lava.v[k] = low = Math.Min(low, Math.Max(-20, g));
            }
            return true;
        }

        /// <summary>Mountain crests from 0 (the valleys between) to 1: three sizes of ridge on a bent map, each octave turned,
        /// so they branch like real ridges instead of following the noise's own grid.</summary>
        static double Crests(double x, double z, double sizeM, int salt)
        {
            double bx = x + 0.55 * sizeM * (N(x, z, sizeM * 0.9, salt + 40) - 0.5), bz = z + 0.55 * sizeM * (N(x, z, sizeM * 0.9, salt + 60) - 0.5);
            double sum = 0, amp = 0.55, size = sizeM, last = 1;
            for (int k = 0; k < 3; k++)
            {
                double r = 1 - Math.Abs(2 * N(bx, bz, size, salt + 80 + k) - 1);
                r = r * r * (3 - 2 * r);
                sum += amp * r * (0.35 + 0.65 * last); last = r;
                (bx, bz) = (0.80 * bx - 0.60 * bz, 0.60 * bx + 0.80 * bz);
                amp *= 0.5; size *= 0.47;
            }
            return Math.Min(1, sum / 0.86);
        }

        static double Smooth(double a, double b, double x) => Eastland.Smooth(a, b, x);

        /// <summary>Smooth noise from 0 to 1, its bumps sizeM across; each salt is a different pattern.</summary>
        static double N(double x, double z, double sizeM, int salt) => Eastland.Noise(x / sizeM + salt * 17.31, z / sizeM + salt * 9.73);
    }
}
