using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The lands round the Alps. The island's outline is Island's (a crescent peninsula archipelago with deep fjords,
    /// the Grand Emerald Gulf, Volcano Isle and asymmetric offshore island arcs); the Alps' terrain is the middle of
    /// its west half, and this is all the ground outside that square: the strips of coast and offshore islands to its
    /// north, south and west, and the rain-shadow east lands.
    ///
    /// The east lands flow organically from the Alps: rolling conifer foothills step down into a highland emerald
    /// reservoir behind a concrete dam whose river winds north to a rocky cove; south of the foothills the coastal ridge
    /// of Crossroads overlooks the turquoise Grand Emerald Gulf; further east Skyline City rises across a curved maritime
    /// harbour peninsula with its river running north to the sea. South of the city the river winds up an emerald irrigated
    /// valley of palm groves and fields to an oasis lake framed by desert plateaus: on the west sandstone bluff overlooking
    /// both the valley and the Grand Emerald Gulf stand the Great Pyramids and their Queens, on the east bank a step
    /// pyramid at the head of an obelisk avenue and two further pyramids, and out in the sweeping golden dune sea a lone
    /// pair of pyramids, an obelisk ring, and the deep 450 m crimson Navajo mesas of Red Canyon slicing out to the east coast.
    ///
    /// Pure C#, deterministic on every machine. Metres, x east, z north; GroundFt takes feet, x east, y north.
    /// </summary>
    public sealed class Eastland
    {
        public const float X0 = 10000f, X1 = 32000f, Z0 = -14000f, Z1 = 14000f;
        public const float GridX0 = -16000f, AlpsHalf = 10000f;
        public const float CellM = 25f;
        public const int NX = (int)((X1 - GridX0) / CellM) + 1, NZ = (int)((Z1 - Z0) / CellM) + 1;
        public const float SeaFloorM = (float)Island.SeaFloorM;
        public const float RiverBedM = -8f;

        /// <summary>A pyramid, square to the compass: its middle, its half side and its top (m), and the ground it stands on.
        /// A step pyramid (steps > 0) rises in that many tiers.</summary>
        public struct Pyramid
        {
            public string name;
            public float x, z, half, rise, baseM;
            public int steps;
            public float TopM => baseM + rise;
            public double At(double px, double pz)
            {
                double d = Math.Max(Math.Abs(px - x), Math.Abs(pz - z));
                if (d >= half) return double.NegativeInfinity;
                double up = 1 - d / half;
                if (steps <= 0) return baseM + rise * up;
                return baseM + rise / steps * Math.Min(steps, Math.Floor(up * steps) + 1);
            }
        }

        /// <summary>An obelisk: a square needle on the ground, its half width at the foot, its height (m); granite or limestone.</summary>
        public struct Obelisk
        {
            public float x, z, half, rise, baseM;
            public bool granite;
            public float TopM => baseM + rise;
            public double At(double px, double pz) => Math.Abs(px - x) < half && Math.Abs(pz - z) < half ? TopM : double.NegativeInfinity;
        }

        /// <summary>A rock standing out of the sea (a sea stack), or the lighthouse: round, flat-topped, the ground under it
        /// wherever that is (the sea's bed, mostly).</summary>
        public struct Rock
        {
            public float x, z, half, rise, baseM;
            public bool lighthouse;
            public float TopM => baseM + rise;
            public double At(double px, double pz)
            {
                double dx = px - x, dz = pz - z;
                return dx * dx + dz * dz < half * half ? TopM : double.NegativeInfinity;
            }
        }

        /// <summary>A block of masonry square to the compass (the dam): its middle, its half sides and its top.</summary>
        public struct Block
        {
            public string name;
            public float x, z, hx, hz, topM;
            public double At(double px, double pz) => Math.Abs(px - x) < hx && Math.Abs(pz - z) < hz ? topM : double.NegativeInfinity;
        }

        // ---------- the river & desert biomes ----------

        /// <summary>The river's line: straight north through Skyline City's start corridor, then meandering gracefully south
        /// through the emerald palm valley to the Oasis Lake.</summary>
        public static double RiverX(double z)
        {
            double south = City.CentreZ - City.HalfZ;
            if (z >= south) return City.CentreX;
            double s = south - z;
            double meander = 320 * Math.Sin(s / 1080) + 115 * Math.Sin(s / 520 + 0.6);
            return City.CentreX + meander * Smooth(south, south - 1150, z);
        }

        /// <summary>The river's half width: the city's 200 m, narrowing to 110 m up the oasis valley.</summary>
        public static double RiverHalf(double z)
        {
            double south = City.CentreZ - City.HalfZ;
            return 110 + 90 * Smooth(south - 1000, south, z);
        }

        /// <summary>The oasis lake the river rises in, near the south peninsula coast: its middle and half axes.</summary>
        public const float LakeZ = -6750f, LakeRx = 680f, LakeRz = 440f;
        public static double LakeX => RiverX(LakeZ);

        /// <summary>How much of the desert a point is in, 0 (lush Alpine foothills &amp; coastal meadow) to 1 (sun-baked golden
        /// Sahara desert &amp; red-rock peninsula): sweeping organically south &amp; east in the rain shadow of the Alps.</summary>
        public static double DesertWeight(double x, double z)
        {
            double south = Smooth(City.CentreZ - City.HalfZ + 500, City.CentreZ - City.HalfZ - 1100, z);
            // East of Skyline City too, while the NE headland around City Airport stays lush coastal meadow
            double east = Smooth(City.CentreX + City.HalfX + 550, City.CentreX + City.HalfX + 1850, x)
                        * Smooth(4100, 1700, z + 950 * (Noise(x / 1900 + 6.6, z / 1900 + 1.4) - 0.5));
            // Organic rain-shadow front curving SE past Crossroads and across the Grand Emerald Gulf
            double front = Smooth(12400, 15200, x + 1250 * (Noise(x / 2300 + 3.7, z / 2300 + 8.2) - 0.5));
            return Math.Max(south, east) * front;
        }

        /// <summary>How much of the oasis river's lush green valley a point is in, 0 to 1 (its fields, palms &amp; flat floor).</summary>
        public static double ValleyWeight(double x, double z)
        {
            return (1 - Smooth(900, 1180, Math.Abs(x - RiverX(z)))) * Smooth(LakeZ - LakeRz - 680, LakeZ - LakeRz, z);
        }

        public static readonly Pyramid[] Pyramids = MakePyramids();
        public static readonly Obelisk[] Obelisks = MakeObelisks();
        public static readonly Rock[] Rocks = MakeRocks();
        public static readonly Block[] Blocks =
        {
            new Block { name = "Dam", x = ReservoirX, z = DamZ, hx = DamHalfLengthM, hz = DamHalfThickM, topM = DamTopM },
        };

        /// <summary>Dramatic Porco Rosso sea stacks off the west coast &amp; Red Canyon mouth, plus the lighthouse at the
        /// eastern tip of the lagoon sand spit guarding the entrance to the Grand Emerald Gulf.</summary>
        static Rock[] MakeRocks()
        {
            var plan = new (double x, double z, double half, double top)[]
            {
                (-12300,   900, 62, 165), (-12850,   250, 46, 122), (-11900,  -250, 68, 195), (-12550,  -900, 44, 108),
                (-13150,  1500, 36,  86), (-11650,  1600, 48, 140), (-12200,  2300, 58, 178), (-13400,  -300, 32,  74),
                (-11300,   600, 40, 118),
                ( 27850, -5650, 52, 145), ( 28150, -5150, 38,  98),
            };
            var list = new List<Rock>();
            foreach (var r in plan)
            {
                float g = (float)Raw0(r.x, r.z);
                list.Add(new Rock { x = (float)r.x, z = (float)r.z, half = (float)r.half, baseM = g, rise = (float)(Math.Max(0, g) + r.top) - g });
            }
            var spit = Island.Pads[Island.Spit];
            list.Add(new Rock { x = (float)spit.bx - 40, z = (float)spit.bz, half = 7, baseM = (float)spit.levelM, rise = 46, lighthouse = true });
            return list.ToArray();
        }

        static Pyramid[] MakePyramids()
        {
            var list = new List<Pyramid>
            {
                // West bank sandstone plateau overlooking BOTH the Oasis Valley and the Grand Emerald Gulf
                new Pyramid { name = "Great Pyramid",        x = 15250, z = -3250, half = 160, rise = 192 },
                new Pyramid { name = "Second Pyramid",       x = 14920, z = -3900, half = 148, rise = 178 },
                new Pyramid { name = "Third Pyramid",        x = 14650, z = -4480, half =  86, rise =  98 },
                new Pyramid { name = "Queen's Pyramid",      x = 14820, z = -4780, half =  30, rise =  34 },
                new Pyramid { name = "Queen's Pyramid",      x = 14910, z = -4780, half =  30, rise =  34 },
                new Pyramid { name = "Queen's Pyramid",      x = 15000, z = -4780, half =  30, rise =  34 },
                // East bank: Step Pyramid at the head of the obelisk avenue, and two grand desert pyramids further south
                new Pyramid { name = "Step Pyramid",         x = 18550, z = -2750, half = 105, rise =  86, steps = 6 },
                new Pyramid { name = "Red Pyramid",          x = 19150, z = -5850, half = 140, rise = 152 },
                new Pyramid { name = "Bent Pyramid",         x = 19450, z = -4980, half = 110, rise = 120 },
                // Out in the golden Sahara dune sea east of the city
                new Pyramid { name = "Lone Pyramid",         x = 23950, z = -1100, half = 180, rise = 212 },
                new Pyramid { name = "Lone Pyramid's Queen", x = 24700, z = -2000, half =  90, rise = 104 },
            };
            for (int k = 0; k < list.Count; k++) { var p = list[k]; p.baseM = (float)Raw0(p.x, p.z); list[k] = p; }
            return list.ToArray();
        }

        static Obelisk[] MakeObelisks()
        {
            var list = new List<Obelisk>();
            var rng = new Lcg(1922);
            void Add(double x, double z, double rise, bool granite) => list.Add(new Obelisk { x = (float)x, z = (float)z, half = 6f, rise = (float)rise, granite = granite });
            // Pairs of granite obelisks lining the palm-fringed Oasis River south of Skyline City
            for (double z = -1650; z >= -5750; z -= 680)
            {
                double off = RiverHalf(z) + 75;
                double rise = 52 + 12 * rng.Next();
                Add(RiverX(z) - off, z, rise, true);
                Add(RiverX(z) + off, z, rise, true);
            }
            // Ceremonial avenue from the river's east bank up to the Step Pyramid
            foreach (double x in new[] { 17450.0, 17800.0, 18150.0 })
            {
                Add(x, -2750 - 70, 46, false);
                Add(x, -2750 + 70, 46, false);
            }
            // Great Pyramid valley temple pair
            Add(15820, -3150, 58, true);
            Add(15820, -3350, 58, true);
            // Ancient obelisk stone ring in the golden dune sea east of Skyline City
            const double rx = 22850, rz = 2150, r = 640;
            for (int k = 0; k < 8; k++)
            {
                double a = k * Math.PI / 4 + 0.2;
                Add(rx + r * Math.Cos(a), rz + r * Math.Sin(a), 70 + 26 * rng.Next(), k % 2 == 0);
            }
            Add(rx, rz, 128, true);
            // Twin guardians before the Lone Pyramid
            Add(23950 - 60, -1100 + 420, 64, false);
            Add(23950 + 60, -1100 + 420, 64, false);
            for (int k = 0; k < list.Count; k++) { var o = list[k]; o.baseM = (float)Raw0(o.x, o.z); list[k] = o; }
            return list.ToArray();
        }

        // ---------- the foothills, the highland reservoir and its winding gorge river ----------

        public const float ReservoirX = 11250f, ReservoirZ = 4250f, ReservoirRx = 400f, ReservoirRz = 860f, ReservoirLevelM = 58f;
        public const float DamZ = 5150f, DamHalfLengthM = 340f, DamHalfThickM = 30f, DamTopM = 70f;

        /// <summary>Wooded Alpine foothills sweeping organically east from the NE Alps across the highland reservoir
        /// before sloping smoothly down toward Crossroads and Skyline West Harbour.</summary>
        public static double FoothillWeight(double x, double z)
        {
            double wx = x + 900 * (Noise(x / 2100 + 4.2, z / 2100 + 8.7) - 0.5);
            double wz = z + 800 * (Noise(x / 1800 + 9.1, z / 1800 + 2.3) - 0.5);
            return Smooth(13400, 9600, wx) * Smooth(-1900, 1200, wz);
        }

        /// <summary>How much of the Front Range a point is in, 0 to 1: from the Alps' east edge to the mountain front behind
        /// Skyline City, from north of the Crossroads road to the north coast; it opens round the reservoir's basin.</summary>
        public static double FrontRangeWeight(double x, double z)
        {
            if (x < 8000 || x > 13300 || z < 300) return 0;
            double wx = x + 380 * (Noise(x / 2300 + 2.2, z / 2300 + 6.1) - 0.5);
            double wz = z + 500 * (Noise(x / 2000 + 5.5, z / 2000 + 1.4) - 0.5);
            double w = Smooth(12950, 12350, wx) * Smooth(800, 2600, wz);
            if (w <= 0) return 0;
            return w * Smooth(1.5, 4.6, ReservoirR(x, z));
        }

        static double Frac(double v) => v - Math.Floor(v);

        /// <summary>max(0, t) with its corner rounded over k either side, so a slope bending there has no crease.</summary>
        static double SoftPos(double t, double k) => t >= k ? t : t <= -k ? 0 : (t + k) * (t + k) / (4 * k);

        /// <summary>The reservoir's shore: 1 on it, less in the water.</summary>
        public static double ReservoirR(double x, double z)
        {
            double ex = (x - ReservoirX) / ReservoirRx, ez = (z - ReservoirZ) / ReservoirRz;
            return Math.Sqrt(ex * ex + ez * ez) * (1 + 0.08 * Math.Sin(3 * Math.Atan2(ez, ex) + 0.4));
        }

        /// <summary>The dam's gorge river: winds organically N-NW from the dam's foot to the northern coastal fjord.</summary>
        public static double DamRiverX(double z)
        {
            double s = Math.Max(0, z - DamZ);
            return ReservoirX + 210 * Math.Sin(s / 680) - 240 * Smooth(DamZ + 200, DamZ + 2800, z);
        }
        public const float DamRiverFromZ = DamZ - 12f, DamRiverHalfM = 55f;

        // ---------- Red Canyon ----------

        /// <summary>Red Canyon's sweeping 7 km winding slot gorge through towering crimson Navajo mesas from the desert
        /// heartland out to the eastern sea-mouth cove.</summary>
        public static double[] CanyonX => canyonX ??= new double[] { 20500, 21400, 22450, 23450, 24750, 26750 };
        public static double[] CanyonZ => canyonZ ??= new double[] { -1750, -2850, -3150, -4200, -4850, -5250 };
        static double[] canyonX, canyonZ;
        public const float CanyonFloorM = 7f, CanyonHalfFloorM = 74f, CanyonWallM = 138f;

        static double CanyonDistance(double x, double z)
        {
            double best = double.MaxValue;
            for (int k = 0; k + 1 < CanyonX.Length; k++)
            {
                double ax = CanyonX[k], az = CanyonZ[k], vx = CanyonX[k + 1] - ax, vz = CanyonZ[k + 1] - az;
                double t = ((x - ax) * vx + (z - az) * vz) / (vx * vx + vz * vz);
                t = t < 0 ? 0 : t > 1 ? 1 : t;
                double dx = x - (ax + vx * t), dz = z - (az + vz * t);
                best = Math.Min(best, dx * dx + dz * dz);
            }
            return Math.Sqrt(best);
        }

        /// <summary>How much of the Navajo mesas a point is on, 0 to 1 (a sharp cliff rim).</summary>
        public static double MesaWeight(double x, double z)
        {
            if (x < CanyonX[0] - 2200 || x > 27200 || z > CanyonZ[0] + 2200 || z < CanyonZ[CanyonZ.Length - 1] - 2200) return 0;
            double d = CanyonDistance(x, z) + 440 * (Noise(x / 520 + 1.3, z / 520 + 7.7) - 0.5);
            return Smooth(0.3, 0.7, 1 - Smooth(980, 1540, d)) * Calm(x, z);
        }

        // ---------- the ground ----------

        static double Raw0(double x, double z)
        {
            double coast = Island.MainCoastM(x, z);
            double h = SeaFloorM;
            if (coast < 900)
            {
                h = Mainland(x, z);
                h += (SeaFloorM - h) * Island.MainSea(coast);
            }
            double off = Island.OffshoreM(x, z);
            return off > h ? off : h;
        }

        /// <summary>The main island's ground outside the Alps, before its coast.</summary>
        static double Mainland(double x, double z)
        {
            double n1 = Noise(x / 2600 + 13.1, z / 2600 + 7.7), n2 = Noise(x / 700 + 3.3, z / 700 + 91.2);
            double dw = DesertWeight(x, z);
            double green = 12 + 34 * n1 * n1 + 9 * n2;

            // Rolling conifer Alpine foothills continuing organically east of the Alps (no flat seam at x = 10,000!)
            double fw = FoothillWeight(x, z);
            if (fw > 0)
            {
                double r = 1 - Math.Abs(2 * Noise(x / 1550 + 21.7, z / 1550 + 5.9) - 1);
                double r2 = 1 - Math.Abs(2 * Noise(x / 760 + 4.3, z / 760 + 17.8) - 1);
                double crestBoost = Smooth(10800, 12000, x) * Smooth(13200, 11800, x);
                green += fw * (36 + 245 * Math.Pow(r, 1.35) + 34 * n2 + crestBoost * (150 * Math.Pow(r, 1.2) + 55 * Math.Pow(r2, 1.45)));
            }

            // The Front Range: the Alps run on east right up behind Skyline City, the way the Rockies rise straight off the
            // plain behind Denver; high snowy ridges at the Alps' edge stepping down through rocky foothills and tilted
            // sandstone hogbacks to an abrupt mountain front a few hundred metres short of the city's west edge.
            double front = FrontRangeWeight(x, z);
            if (front > 0)
            {
                // ridges with rounded crests (no sharp crease), so the Alps' terrain and these lands sample them alike
                double q1 = 2 * Noise(x / 1700 + 31.7, z / 1700 + 12.9) - 1, q2 = 2 * Noise(x / 620 + 7.3, z / 620 + 40.1) - 1;
                double r = 1 - q1 * q1, r2 = 1 - q2 * q2;
                double rise = Smooth(12900, 10500, x);                     // 0 at the mountain front, 1 at the Alps' edge
                double ridge = 340 + 2000 * Math.Pow(rise, 1.15) * (0.45 + 0.75 * Math.Pow(r, 1.3)) + 180 * Math.Pow(r2, 1.6) * (0.3 + rise) * Smooth(10200, 11000, x);   // (calmer at the Alps' edge, where the two grids meet)
                // the hogbacks: steep-faced ridges tilted up against the front, like the Flatirons over Boulder
                double hog = Smooth(12950, 12500, x) * Smooth(11500, 12100, x) * Smooth(0.55, 0.85, 1 - Math.Abs(2 * Frac((x + 160 * Noise(z / 900, 3.3)) / 230) - 1));
                ridge += 210 * hog;
                double k = 120, hm = Math.Max(k - Math.Abs(green - ridge), 0) / k;   // a smooth maximum: no crease where they cross
                green += (Math.Max(green, ridge) + hm * hm * k * 0.25 - green) * front;
            }

            double plateau = 36 + 32 * n1 + 7 * n2;
            double h = green + (plateau - green) * dw;

            double mesa = MesaWeight(x, z);
            double calm = Calm(x, z);
            // Sweeping golden transverse mega-dunes across the rain-shadow desert peninsula
            h += 58 * Dunes(x, z) * dw * (0.55 + 0.6 * n1) * calm * (1 - mesa);

            // Dramatic wind-carved sandstone desert escarpments & buttes framing the desert away from monuments, roads & city
            double eastEscarp = Smooth(13500, 15000, x) * Smooth(25400, 24000, x) * Smooth(0.45, 0.80, dw) * calm * (1 - mesa);
            if (eastEscarp > 0.01)
            {
                double ridge = 1 - Math.Abs(2 * Noise(x / 1850 + 5.4, z / 1850 + 14.2) - 1);
                double butte = Smooth(0.62, 0.88, ridge) * (0.65 + 0.35 * n2);
                double roadClear = Smooth(1200, -500, z) * Smooth(-6400, -5500, z);
                h += 175 * butte * eastEscarp * roadClear;
            }

            // Red Canyon: towering 350-485 m multi-tiered Navajo sandstone mesas sliced by a deep winding slot canyon
            if (mesa > 0)
            {
                double causewayClear = 1 - Smooth(25400, 26500, x) * Smooth(-3200, -1900, z);
                double spire = 1 - Math.Abs(2 * Noise(x / 520 + 8.1, z / 520 + 3.4) - 1);
                double rawTop = (345 + 135 * Noise(x / 850 + 4.4, z / 850 + 2.2) + 48 * Math.Pow(spire, 1.6)) * (0.35 + 0.65 * causewayClear);
                double stepT = (rawTop % 55.0) / 55.0;
                double top = 55.0 * Math.Floor(rawTop / 55.0) + 16.0 * Smooth(0.28, 0.74, stepT) + 8.0 * n2;
                h += (top - h) * mesa;
                double d = CanyonDistance(x, z) + 30 * (Noise(x / 140 + 6.1, z / 140 + 3.9) - 0.5);
                if (d < CanyonHalfFloorM + CanyonWallM) h = Math.Min(h, CanyonFloorM + (h - CanyonFloorM) * Smooth(CanyonHalfFloorM, CanyonHalfFloorM + CanyonWallM, d));
            }
            else if (x > CanyonX[CanyonX.Length - 2])
            {
                double d = CanyonDistance(x, z);
                if (d < 420) h = Math.Min(h, CanyonFloorM + (h - CanyonFloorM) * Smooth(CanyonHalfFloorM, 420, d));
            }

            // Oasis River emerald valley floor
            double v = ValleyWeight(x, z);
            h += (7 + 2 * n2 - h) * v;

            // Skyline City: curved organic harbour-peninsula levelling (eases softly over 650 m into green park hills & bays!)
            double cb = City.BoundaryM(x, z);
            if (cb < 650.0)
            {
                double cw = 1.0 - Smooth(0.0, 650.0, cb);
                h += (City.StreetM - 0.4 - h) * cw;
            }

            // Highland Reservoir & concrete dam
            if (Math.Abs(x - ReservoirX) < 2300 && Math.Abs(z - ReservoirZ) < 3300)
            {
                double rr = ReservoirR(x, z);
                h = Math.Max(h, (ReservoirLevelM + 38 + 24 * n2) * (1 - Smooth(1.5, 2.6, rr)));
                if (rr < 1.7 && z < DamZ + 20) h = Math.Min(h, rr < 1 ? ReservoirLevelM - 24 * (1 - rr * rr) : ReservoirLevelM + (rr - 1) * 155);
            }
            if (z > DamRiverFromZ - 2600 && Math.Abs(x - ReservoirX) < 2800)
            {
                double d = Math.Abs(x - DamRiverX(z));
                double slope = 0.30 + (0.12 - 0.30) * Smooth(DamRiverFromZ, DamRiverFromZ + 2000, z);
                // past its banks the gorge's walls steepen into cliffs, so they meet the Front Range's slopes well inside this
                // strip; and it ends at the dam in a cliff (it rises 4 m a metre south of the dam's foot), not a step
                double cut = (d < DamRiverHalfM ? RiverBedM : -1.5 + (d - DamRiverHalfM) * slope + 1.2 * SoftPos(d - 450, 150)) + (4 - 2.8 * Smooth(300, 700, d)) * SoftPos(DamRiverFromZ - z, 150);
                double k = d < DamRiverHalfM + 60 ? 1e-3 : 90, hm = Math.Max(k - Math.Abs(h - cut), 0) / k;   // a smooth minimum: no crease
                h = Math.Min(h, cut) - hm * hm * k * 0.25;
            }

            // Oasis River channel & Oasis Lake
            if (z > LakeZ)
            {
                double d = Math.Abs(x - RiverX(z)), half = RiverHalf(z);
                h = Math.Min(h, d < half ? RiverBedM : -1.5 + (d - half) * 0.12 + 1.2 * Math.Max(0, d - half - 1500));   // (its banks, not the mountains kilometres off)
            }
            {
                double ex = (x - LakeX) / LakeRx, ez = (z - LakeZ) / LakeRz;
                double r = Math.Sqrt(ex * ex + ez * ez) * (1 + 0.08 * Math.Sin(3 * Math.Atan2(ez, ex) + 1.3));
                if (r < 1.8) h = Math.Min(h, r < 1 ? RiverBedM : -1.5 + (r - 1) * 60);
            }
            return h;
        }

        public static double Raw(double x, double z) => Island.WithPads(x, z, Island.WithRoads(x, z, Bare(x, z), BareGround));

        static readonly Func<double, double, double> BareGround = Bare;

        static double Bare(double x, double z)
        {
            double h = Raw0(x, z);
            foreach (var p in Pyramids)
            {
                double inner = p.half * 1.12;
                double d = inner + Rounded(x - p.x, z - p.z, inner);
                if (d > inner + 260) continue;
                double w = 1 - Smooth(inner, inner + 260, d);
                h += (p.baseM - h) * w;
            }
            return h;
        }

        static double Calm(double x, double z)
        {
            double k = 1;
            foreach (var p in PyramidSpots)
            {
                double d = Rounded(x - p.x, z - p.z, p.half * 1.1);
                if (d < 700) k = Math.Min(k, Smooth(100, 700, d));
            }
            foreach (var o in ObeliskSpots)
            {
                double dx = x - o.x, dz = z - o.z;
                if (dx * dx + dz * dz < 240 * 240) k = Math.Min(k, Smooth(40, 240, Math.Sqrt(dx * dx + dz * dz)));
            }
            return k;
        }

        struct Spot { public double x, z, half; }
        static Spot[] pyramidSpots, obeliskSpots;
        static Spot[] PyramidSpots => pyramidSpots ??= new[]
        {
            S(15250, -3250, 160), S(14920, -3900, 148), S(14650, -4480,  86), S(14910, -4780, 120),
            S(18550, -2750, 105), S(19150, -5850, 140), S(19450, -4980, 110), S(23950, -1100, 180), S(24700, -2000, 90),
        };
        static Spot[] ObeliskSpots => obeliskSpots ??= MakeObeliskSpots();
        static Spot S(double x, double z, double half) => new Spot { x = x, z = z, half = half };
        static Spot[] MakeObeliskSpots()
        {
            var l = new List<Spot>();
            for (double z = -1650; z >= -5750; z -= 680) { double off = RiverHalf(z) + 75; l.Add(S(RiverX(z) - off, z, 6)); l.Add(S(RiverX(z) + off, z, 6)); }
            foreach (double x in new[] { 17450.0, 17800.0, 18150.0 }) l.Add(S(x, -2750, 6));
            l.Add(S(15820, -3250, 6));
            l.Add(S(22850, 2150, 6));
            for (int k = 0; k < 8; k++) { double a = k * Math.PI / 4 + 0.2; l.Add(S(22850 + 640 * Math.Cos(a), 2150 + 640 * Math.Sin(a), 6)); }
            l.Add(S(23950, -680, 6));
            return l.ToArray();
        }

        static double Rounded(double dx, double dz, double half)
        {
            double ox = Math.Max(0, Math.Abs(dx) - half), oz = Math.Max(0, Math.Abs(dz) - half);
            return Math.Sqrt(ox * ox + oz * oz);
        }

        static double Dunes(double x, double z)
        {
            double u = (x * 0.8 + z * 0.6) / 330 + 1.2 * Noise(x / 1800 + 4.4, z / 1800 + 0.7) + 0.4 * Noise(x / 600 + 5.1, z / 600 + 1.3);
            double s = u - Math.Floor(u);
            double p = s < 0.75 ? s / 0.75 : (1 - s) / 0.25;
            p = p * p * (3 - 2 * p);
            return p * (0.55 + 0.45 * Noise(x / 900 + 9.2, z / 900 + 4.6));
        }

        // ---------- the grid and the lookups ----------

        static Eastland land;
        static readonly object gate = new object();

        public static Eastland Land
        {
            get
            {
                if (land != null) return land;
                lock (gate) { if (land == null) land = new Eastland(); }
                return land;
            }
        }

        public readonly float[] grid;
        public readonly float lowestM, highestM;

        const float MonCellM = 250f;
        const int MonCellsX = (int)((X1 - GridX0) / MonCellM), MonCellsZ = (int)((Z1 - Z0) / MonCellM);
        readonly int[] monStart, monList;

        Eastland()
        {
            var g = new float[NX * NZ];
            Parallel.For(0, NZ, j =>
            {
                double z = Z0 + j * CellM;
                bool alpsRow = z > -AlpsHalf + 2 * CellM && z < AlpsHalf - 2 * CellM;
                for (int i = 0; i < NX; i++)
                {
                    double x = GridX0 + i * CellM;
                    g[j * NX + i] = alpsRow && x > -AlpsHalf + 2 * CellM && x < X0 - 2 * CellM ? 0f : (float)Raw(x, z);
                }
            });
            grid = g;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var h in g) { lo = Math.Min(lo, h); hi = Math.Max(hi, h); }
            lowestM = lo; highestM = hi;

            var lists = new List<int>[MonCellsX * MonCellsZ];
            void Put(int id, double x, double z, double halfX, double halfZ)
            {
                int i0 = ClX((int)((x - halfX - GridX0) / MonCellM)), i1 = ClX((int)((x + halfX - GridX0) / MonCellM));
                int j0 = ClZ((int)((z - halfZ - Z0) / MonCellM)), j1 = ClZ((int)((z + halfZ - Z0) / MonCellM));
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) (lists[j * MonCellsX + i] ??= new List<int>()).Add(id);
            }
            int id0 = 0;
            for (int k = 0; k < Pyramids.Length; k++) Put(id0 + k, Pyramids[k].x, Pyramids[k].z, Pyramids[k].half, Pyramids[k].half);
            id0 += Pyramids.Length;
            for (int k = 0; k < Obelisks.Length; k++) Put(id0 + k, Obelisks[k].x, Obelisks[k].z, Obelisks[k].half, Obelisks[k].half);
            id0 += Obelisks.Length;
            for (int k = 0; k < Rocks.Length; k++) Put(id0 + k, Rocks[k].x, Rocks[k].z, Rocks[k].half, Rocks[k].half);
            id0 += Rocks.Length;
            for (int k = 0; k < Blocks.Length; k++) Put(id0 + k, Blocks[k].x, Blocks[k].z, Blocks[k].hx, Blocks[k].hz);
            monStart = new int[lists.Length + 1];
            var flat = new List<int>();
            for (int c = 0; c < lists.Length; c++) { monStart[c] = flat.Count; if (lists[c] != null) flat.AddRange(lists[c]); }
            monStart[lists.Length] = flat.Count;
            monList = flat.ToArray();
        }

        static int ClX(int i) => i < 0 ? 0 : i >= MonCellsX ? MonCellsX - 1 : i;
        static int ClZ(int j) => j < 0 ? 0 : j >= MonCellsZ ? MonCellsZ - 1 : j;

        public static bool Over(double x, double z) => x >= GridX0 && x < X1 && z >= Z0 && z < Z1 && !InAlps(x, z);
        public static bool InAlps(double x, double z) => x < X0 && x >= -AlpsHalf && z >= -AlpsHalf && z < AlpsHalf;

        public double GroundM(double x, double z)
        {
            double fx = (x - GridX0) / CellM, fz = (z - Z0) / CellM;
            if (fx < 0) fx = 0; else if (fx > NX - 1.001) fx = NX - 1.001;
            if (fz < 0) fz = 0; else if (fz > NZ - 1.001) fz = NZ - 1.001;
            int i = (int)fx, j = (int)fz;
            double u = fx - i, w = fz - j;
            int k = j * NX + i;
            double a = grid[k] + (grid[k + 1] - grid[k]) * u, b = grid[k + NX] + (grid[k + NX + 1] - grid[k + NX]) * u;
            return a + (b - a) * w;
        }

        public float Sample(int i, int j) => grid[(j < 0 ? 0 : j >= NZ ? NZ - 1 : j) * NX + (i < 0 ? 0 : i >= NX ? NX - 1 : i)];

        public double MonumentM(double x, double z)
        {
            if (!Over(x, z)) return double.NegativeInfinity;
            int c = ClZ((int)((z - Z0) / MonCellM)) * MonCellsX + ClX((int)((x - GridX0) / MonCellM));
            double h = double.NegativeInfinity;
            for (int k = monStart[c]; k < monStart[c + 1]; k++)
            {
                int id = monList[k];
                double t;
                if (id < Pyramids.Length) t = Pyramids[id].At(x, z);
                else if ((id -= Pyramids.Length) < Obelisks.Length) t = Obelisks[id].At(x, z);
                else if ((id -= Obelisks.Length) < Rocks.Length) t = Rocks[id].At(x, z);
                else t = Blocks[id - Rocks.Length].At(x, z);
                if (t > h) h = t;
            }
            return h;
        }

        public double HeightM(double x, double z)
        {
            if (!Over(x, z)) return double.NegativeInfinity;
            return Math.Max(GroundM(x, z), MonumentM(x, z));
        }

        public double GroundFt(double xFt, double yFt)
        {
            double h = HeightM(xFt * Atmosphere.MPerFt, yFt * Atmosphere.MPerFt);
            return double.IsNegativeInfinity(h) ? h : Math.Max(0, h) * Atmosphere.FtPerM;
        }

        public bool OverMonumentFt(double xFt, double yFt)
        {
            double x = xFt * Atmosphere.MPerFt, z = yFt * Atmosphere.MPerFt;
            return MonumentM(x, z) > GroundM(x, z) + 0.5;
        }

        public static double Smooth(double a, double b, double x)
        {
            double t = (x - a) / (b - a);
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            return t * t * (3 - 2 * t);
        }

        public static double Noise(double x, double y)
        {
            double fx = Math.Floor(x), fy = Math.Floor(y);
            int ix = (int)fx, iy = (int)fy;
            double u = x - fx, v = y - fy;
            u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            double a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }

        public static double Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777216.0;
            }
        }
    }
}
