using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// All the ground outside the Alps' terrain square, on a grid of its own: the island's dry east arm with its canyon,
    /// mesas and dunes, the strips of coast round the square's other sides, and the islets. The shape of the land is
    /// Horseshoe's; this adds what stands on it out there (the pyramids and obelisks in the desert, the sea stacks and the
    /// lighthouse), levels the ground for the pads and roads (Island), and answers what the height is at a point.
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

        public static readonly Pyramid[] Pyramids = MakePyramids();
        public static readonly Obelisk[] Obelisks = MakeObelisks();
        public static readonly Rock[] Rocks = MakeRocks();

        /// <summary>Sea stacks off the west coast and either side of the canyon's mouth, and the lighthouse at the mouth of
        /// the lagoon.</summary>
        static Rock[] MakeRocks()
        {
            var plan = new (double x, double z, double half, double top)[]
            {
                (-12300,   900, 62, 165), (-12850,   250, 46, 122), (-11900,  -250, 68, 195), (-12550,  -900, 44, 108),
                (-13150,  1500, 36,  86), (-11650,  1600, 48, 140), (-12200,  2300, 58, 178), (-13400,  -300, 32,  74),
                (-11300,   600, 40, 118),
                ( 13350, -6150, 52, 145), ( 13050, -7550, 38,  98),
            };
            var list = new List<Rock>();
            foreach (var r in plan)
            {
                float g = (float)Horseshoe.LandM(r.x, r.z);
                list.Add(new Rock { x = (float)r.x, z = (float)r.z, half = (float)r.half, baseM = g, rise = (float)(Math.Max(0, g) + r.top) - g });
            }
            var light = Island.Pads[Island.Lighthouse];
            list.Add(new Rock { x = (float)light.ax, z = (float)light.az, half = 7, baseM = (float)light.levelM, rise = 46, lighthouse = true });
            return list.ToArray();
        }

        static Pyramid[] MakePyramids()
        {
            var list = new List<Pyramid>
            {
                // the great group, in a line down the middle of the dunes
                new Pyramid { name = "Great Pyramid",        x = 21300, z = -6300, half = 160, rise = 192 },
                new Pyramid { name = "Second Pyramid",       x = 20650, z = -6900, half = 148, rise = 178 },
                new Pyramid { name = "Third Pyramid",        x = 20150, z = -7450, half =  86, rise =  98 },
                new Pyramid { name = "Queen's Pyramid",      x = 20360, z = -7750, half =  30, rise =  34 },
                new Pyramid { name = "Queen's Pyramid",      x = 20450, z = -7750, half =  30, rise =  34 },
                new Pyramid { name = "Queen's Pyramid",      x = 20540, z = -7750, half =  30, rise =  34 },
                // the step pyramid at the head of its avenue, and two more toward the east coast
                new Pyramid { name = "Step Pyramid",         x = 22700, z = -7300, half = 105, rise =  86, steps = 6 },
                new Pyramid { name = "Red Pyramid",          x = 22600, z = -4900, half = 140, rise = 152 },
                new Pyramid { name = "Bent Pyramid",         x = 23200, z = -5700, half = 110, rise = 120 },
                // alone at the arm's tip, by the lagoon's mouth
                new Pyramid { name = "Lone Pyramid",         x = 17100, z = -9000, half = 140, rise = 165 },
            };
            for (int k = 0; k < list.Count; k++) { var p = list[k]; p.baseM = (float)Horseshoe.LandM(p.x, p.z); list[k] = p; }
            return list.ToArray();
        }

        static Obelisk[] MakeObelisks()
        {
            var list = new List<Obelisk>();
            var rng = new Lcg(1922);
            void Add(double x, double z, double rise, bool granite) => list.Add(new Obelisk { x = (float)x, z = (float)z, half = 6f, rise = (float)rise, granite = granite });
            // an avenue of pairs from the great group east to the step pyramid
            for (int k = 0; k < 5; k++)
            {
                double x = 21500 + 220 * k, rise = 52 + 12 * rng.Next();
                Add(x, -7300 - 70, rise, true);
                Add(x, -7300 + 70, rise, true);
            }
            // twin guardians before the Lone Pyramid
            Add(17100 - 60, -9000 + 330, 64, false);
            Add(17100 + 60, -9000 + 330, 64, false);
            for (int k = 0; k < list.Count; k++) { var o = list[k]; o.baseM = (float)Horseshoe.LandM(o.x, o.z); list[k] = o; }
            return list.ToArray();
        }

        // ---------- the ground ----------

        public static double Raw(double x, double z) => Island.WithPads(x, z, Island.WithRoads(x, z, Bare(x, z), BareGround));

        static readonly Func<double, double, double> BareGround = Bare;

        static double Bare(double x, double z)
        {
            double h = Horseshoe.LandM(x, z);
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

        static double Rounded(double dx, double dz, double half)
        {
            double ox = Math.Max(0, Math.Abs(dx) - half), oz = Math.Max(0, Math.Abs(dz) - half);
            return Math.Sqrt(ox * ox + oz * oz);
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
                else t = Rocks[id - Obelisks.Length].At(x, z);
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
