using System;
using System.Collections.Generic;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The skyscraper city: a dense maritime metropolis built across a curved harbour peninsula on the island's north-east
    /// bay (Eastland.cs), with a wide river strait running north down its heart to the sea (the start corridor), narrow
    /// street canyons, wide avenues and boulevards, a towering downtown waterfront and midtown clusters stepping naturally
    /// down to green coastal parks and curved seawalls instead of a rigid box. Every tower is a stack of boxes (its
    /// setbacks) standing on the ground, so the city is a height field: GroundFt is the roof under a point (or the street),
    /// and the turn engine, ghost preview, rounds, radar line of sight and AI pilots all treat a tower like rock.
    /// Pure C#, deterministic on every machine. Metres, x east, z north; GroundFt takes feet, x east, y north.
    /// </summary>
    public sealed class City
    {
        /// <summary>One box of a tower, standing on the ground: x0..x1 east, z0..z1 north, up to topM over the sea.
        /// baseM is where the box shows from (the tier under it ends there); for the collision every box starts at the ground.</summary>
        public struct Box
        {
            public float x0, z0, x1, z1, baseM, topM;
            /// <summary>The facade (0, 1 glass; 2 stone; 3 brick; 4 concrete), or -1 for a bridge or a pylon (concrete, no windows).</summary>
            public sbyte style;
            /// <summary>Which tower it belongs to (its tiers share it).</summary>
            public int tower;
            public bool Contains(double x, double z) => x >= x0 && x < x1 && z >= z0 && z < z1;
        }

        /// <summary>A flat patch of the ground: a block's pavement, a park, a plaza.</summary>
        public struct Pad { public float x0, z0, x1, z1; public byte kind; }   // kind 0 pavement, 1 park, 2 plaza

        /// <summary>The middle of the city (and of its arena), metres: on the plain between the Alps and the lagoon.</summary>
        public const float CentreX = (float)Horseshoe.CityX, CentreZ = (float)Horseshoe.CityZ;
        /// <summary>Bounding half-extents of the city peninsula east-west and north-south, metres.</summary>
        public const float HalfX = (float)Horseshoe.CityHalfX, HalfZ = (float)Horseshoe.CityHalfZ;
        /// <summary>The ground: the streets stand this high over the sea, metres.</summary>
        public const float StreetM = 4f;
        /// <summary>The river down the middle (north-south), its water this far either side of the centre line, and the
        /// riverside road out to RiverRoadM: no tower stands closer to the centre line than that.</summary>
        public const float RiverHalfM = 200f, RiverRoadM = 270f;

        /// <summary>
        /// Organic harbour-peninsula boundary of Skyline City: &lt; 0 inside the city's curved waterfront &amp; greenbelt,
        /// 0 on its edge, positive outside (metres). Keeps the central start corridor (river + downtown) wide and solid
        /// while sculpting curved harbour bays on the NW/NE and organic tapering neighbourhoods on the south &amp; flanks.
        /// </summary>
        public static double BoundaryM(double x, double z)
        {
            double mx = x - CentreX, mz = z - CentreZ;
            // Smooth asymmetric harbour-peninsula outline (zero square corners or protruding tabs!):
            // broader across downtown & south-east midtown, curving gracefully along the north bay and west harbour cove
            double rx = HalfX * (0.94 - 0.13 * Eastland.Smooth(1600, 4150, mz) - 0.08 * Eastland.Smooth(-1800, -4150, mz));
            double rz = HalfZ * (0.97 - 0.10 * Eastland.Smooth(1800, 3550, Math.Abs(mx)));
            double ang = Math.Atan2(mz / HalfZ, mx / HalfX);
            double wave = 1.0 + 0.055 * Math.Sin(2 * ang + 0.55) + 0.045 * Math.Sin(3 * ang - 1.15) + 0.028 * Math.Cos(5 * ang + 0.45);
            double u = mx / (rx * wave), v = mz / (rz * wave);
            double r = Math.Pow(Math.Pow(Math.Abs(u), 2.35) + Math.Pow(Math.Abs(v), 2.35), 1.0 / 2.35);
            double f = (r - 1.0) * Math.Sqrt(rx * rz);
            // Smooth blend with a rounded inner river-corridor pill so all 126 start positions sit solidly inside downtown
            double rxCore = 1950.0, rzCore = 3780.0;
            double rc = Math.Sqrt((mx / rxCore) * (mx / rxCore) + (mz / rzCore) * (mz / rzCore));
            double core = (rc - 1.0) * 2400.0;
            double k = 650.0, h = Math.Max(k - Math.Abs(f - core), 0.0) / k;
            return Math.Min(f, core) - h * h * k * 0.25;
        }

        /// <summary>Whether a point (metres) lies inside Skyline City's organic harbour-peninsula boundary.</summary>
        public static bool InPeninsula(double x, double z) =>
            x >= CentreX - HalfX && x < CentreX + HalfX && z >= CentreZ - HalfZ && z < CentreZ + HalfZ && BoundaryM(x, z) <= 0.0;

        public readonly Box[] boxes;
        public readonly Pad[] pads;
        public readonly int towers;
        public readonly float tallestM;

        // a hash of the boxes by square cells, for the height lookups
        const float CellM = 40f;
        readonly int cellsX, cellsZ;
        readonly int[] cellStart, cellBoxes;
        readonly float minX, minZ, maxX, maxZ;

        static City skyline;
        static readonly object gate = new object();

        /// <summary>The city, made once (the first call) and shared.</summary>
        public static City Skyline
        {
            get
            {
                if (skyline != null) return skyline;
                lock (gate) { if (skyline == null) skyline = Make(1937); }
                return skyline;
            }
        }

        City(List<Box> b, List<Pad> p, int towerCount)
        {
            boxes = b.ToArray(); pads = p.ToArray(); towers = towerCount;
            minX = CentreX - HalfX; maxX = CentreX + HalfX; minZ = CentreZ - HalfZ; maxZ = CentreZ + HalfZ;
            cellsX = (int)Math.Ceiling((maxX - minX) / CellM); cellsZ = (int)Math.Ceiling((maxZ - minZ) / CellM);
            var lists = new List<int>[cellsX * cellsZ];
            for (int k = 0; k < boxes.Length; k++)
            {
                var q = boxes[k];
                tallestM = Math.Max(tallestM, q.topM);
                int i0 = Clamp((int)((q.x0 - minX) / CellM), cellsX), i1 = Clamp((int)((q.x1 - minX) / CellM), cellsX);
                int j0 = Clamp((int)((q.z0 - minZ) / CellM), cellsZ), j1 = Clamp((int)((q.z1 - minZ) / CellM), cellsZ);
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                        (lists[j * cellsX + i] ??= new List<int>()).Add(k);
            }
            cellStart = new int[cellsX * cellsZ + 1];
            var flat = new List<int>();
            for (int c = 0; c < lists.Length; c++)
            {
                cellStart[c] = flat.Count;
                if (lists[c] != null) flat.AddRange(lists[c]);
            }
            cellStart[lists.Length] = flat.Count;
            cellBoxes = flat.ToArray();
        }

        static int Clamp(int i, int n) => i < 0 ? 0 : i >= n ? n - 1 : i;

        /// <summary>Whether a point (metres) is over the city's harbour peninsula at all.</summary>
        public bool Over(double x, double z) => InPeninsula(x, z);

        /// <summary>The top of whatever stands at a point (metres over the sea): a roof, the street, or the river's water
        /// (0). Off the city's peninsula, NegativeInfinity (the rest of the world decides).</summary>
        public double HeightM(double x, double z)
        {
            if (!InPeninsula(x, z)) return double.NegativeInfinity;
            double h = Math.Abs(x - CentreX) < RiverHalfM ? 0 : StreetM;
            int c = (int)((z - minZ) / CellM) * cellsX + (int)((x - minX) / CellM);
            for (int k = cellStart[c]; k < cellStart[c + 1]; k++)
            {
                ref readonly var q = ref boxes[cellBoxes[k]];
                if (q.topM > h && q.Contains(x, z)) h = q.topM;
            }
            return h;
        }

        /// <summary>The same in the flight core's frame: feet, x east, y north. Off the city, NegativeInfinity.</summary>
        public double GroundFt(double xFt, double yFt)
        {
            double h = HeightM(xFt * Atmosphere.MPerFt, yFt * Atmosphere.MPerFt);
            return double.IsNegativeInfinity(h) ? h : h * Atmosphere.FtPerM;
        }

        /// <summary>Whether a point (feet) is over a tower or a bridge rather than the street or the river: a crash there hit a building.</summary>
        public bool OverBuildingFt(double xFt, double yFt) => HeightM(xFt * Atmosphere.MPerFt, yFt * Atmosphere.MPerFt) > StreetM + 0.5;

        // ---------- the layout ----------

        /// <summary>
        /// Lay the city out from a seed inside the curved harbour-peninsula boundary: river and riverside promenades down
        /// the centre, dense Manhattan-style blocks stepped inward along the curved bayfront, waterfront green parks on
        /// the outer rim, and three wide bridge boulevards with suspension pylons crossing the river strait.
        /// </summary>
        public static City Make(uint seed)
        {
            var rng = new Lcg(seed);
            var boxes = new List<Box>();
            var pads = new List<Pad>();
            int tower = 0;

            double[] boulevards = { -1710, 1450, 3150 };
            var rows = Strips(-HalfZ + 70, HalfZ - 70, boulevards, 115, ref rng);
            foreach (int east in new[] { -1, 1 })
            {
                var cols = Strips(RiverRoadM, HalfX - 70, new double[0], 0, ref rng);
                foreach (var (c0, c1) in cols)
                    foreach (var (r0, r1) in rows)
                    {
                        float x0 = CentreX + (float)(east > 0 ? c0 : -c1), x1 = CentreX + (float)(east > 0 ? c1 : -c0);
                        float z0 = CentreZ + (float)r0, z1 = CentreZ + (float)r1;
                        double d00 = BoundaryM(x0, z0), d10 = BoundaryM(x1, z0), d01 = BoundaryM(x0, z1), d11 = BoundaryM(x1, z1);
                        double worst = Math.Max(Math.Max(d00, d10), Math.Max(d01, d11));
                        if (worst > -25.0) continue;

                        double mx = (x0 + x1) / 2 - CentreX, mz = (z0 + z1) / 2 - CentreZ;
                        double tall = Tallness(mx, mz);
                        bool rim = worst > -230.0;
                        bool central = Math.Abs(mx) < 880 && mz > 1950 && mz < 3020;
                        if (central || (rim && rng.Next() < 0.28) || rng.Next() < 0.045 + 0.07 * (1 - tall))
                        {
                            pads.Add(new Pad { x0 = x0, z0 = z0, x1 = x1, z1 = z1, kind = 1 });
                            continue;
                        }
                        pads.Add(new Pad { x0 = x0, z0 = z0, x1 = x1, z1 = z1, kind = 0 });
                        const float set = 5.5f;
                        float bx0 = x0 + set, bx1 = x1 - set, bz0 = z0 + set, bz1 = z1 - set;
                        bool alongX = bx1 - bx0 >= bz1 - bz0;
                        int n = tall > 0.62 ? 1 + (int)(rng.Next() * 2) : 2 + (int)(rng.Next() * 2);
                        int m = (alongX ? bz1 - bz0 : bx1 - bx0) > 125 && rng.Next() < 0.65 ? 2 : 1;
                        for (int a = 0; a < n; a++)
                            for (int b = 0; b < m; b++)
                            {
                                float u0 = a / (float)n, u1 = (a + 1) / (float)n, v0 = b / (float)m, v1 = (b + 1) / (float)m;
                                float lx0, lx1, lz0, lz1;
                                if (alongX) { lx0 = Lerp(bx0, bx1, u0); lx1 = Lerp(bx0, bx1, u1); lz0 = Lerp(bz0, bz1, v0); lz1 = Lerp(bz0, bz1, v1); }
                                else { lz0 = Lerp(bz0, bz1, u0); lz1 = Lerp(bz0, bz1, u1); lx0 = Lerp(bx0, bx1, v0); lx1 = Lerp(bx0, bx1, v1); }
                                const float gap = 4.5f;
                                if (a > 0) { if (alongX) lx0 += gap; else lz0 += gap; }
                                if (b > 0) { if (alongX) lz0 += gap; else lx0 += gap; }
                                if (n * m > 1 && rng.Next() < 0.06) continue;
                                Tower(boxes, ref rng, tower++, lx0, lz0, lx1, lz1, tall);
                            }
                    }
            }

            // the bridges over the river on the boulevards: a deck and two tall pylons each, the pylons beside the water
            foreach (double bz in boulevards)
            {
                float z = CentreZ + (float)bz;
                boxes.Add(new Box { x0 = CentreX - RiverRoadM, x1 = CentreX + RiverRoadM, z0 = z - 14, z1 = z + 14, baseM = 22, topM = 28, style = -1, tower = tower });
                foreach (int s in new[] { -1, 1 })
                {
                    float px = CentreX + s * (RiverHalfM - 25);
                    boxes.Add(new Box { x0 = px - 8, x1 = px + 8, z0 = z - 8, z1 = z + 8, baseM = 0, topM = 135, style = -1, tower = tower });
                }
                tower++;
            }
            // the river's embankments and riverside promenades (segmented inside the peninsula boundary)
            foreach (int s in new[] { -1, 1 })
            {
                float a = CentreX + s * RiverHalfM, b = CentreX + s * RiverRoadM;
                float x0 = Math.Min(a, b), x1 = Math.Max(a, b);
                for (float z = CentreZ - HalfZ; z < CentreZ + HalfZ - 1; z += 200f)
                {
                    float z1 = Math.Min(CentreZ + HalfZ, z + 200f);
                    if (InPeninsula(x0, z) && InPeninsula(x1, z) && InPeninsula(x0, z1) && InPeninsula(x1, z1))
                        pads.Add(new Pad { x0 = x0, x1 = x1, z0 = z, z1 = z1, kind = 2 });
                }
            }
            return new City(boxes, pads, tower);
        }

        /// <summary>
        /// How tall this part of the city is, 0 (the waterfront parks &amp; low edges) to 1 (the downtown peak):
        /// grand downtown skyline crowning the central river banks, a midtown cluster south-east, a harbour-view
        /// west-side skyline, tapering organically down to the curved waterfront.
        /// </summary>
        public static double Tallness(double mx, double mz)
        {
            double Peak(double cx, double cz, double r) { double dx = (mx - cx) / r, dz = (mz - cz) / r; return Math.Exp(-(dx * dx + dz * dz)); }
            double t = Math.Max(Peak(160, 120, 2050), 0.88 * Peak(-480, 1650, 1450));
            t = Math.Max(t, 0.86 * Peak(680, -1650, 1500));
            t = Math.Max(t, 0.72 * Peak(-1650, -1100, 1250));
            double bnd = BoundaryM(CentreX + mx, CentreZ + mz);
            double taper = Eastland.Smooth(-100, -900, bnd);
            return Math.Max(0, Math.Min(1, t * (0.45 + 0.55 * taper)));
        }

        /// <summary>Strips from a to b (metres along an axis): blocks 125 to 180 m wide, a 45 m street after each and an 88 m
        /// avenue after every third; at each of the fixed places a wide street (wideM) is cut instead.</summary>
        static List<(double, double)> Strips(double a, double b, double[] wide, double wideM, ref Lcg rng)
        {
            var list = new List<(double, double)>();
            double at = a;
            int k = 0;
            while (at < b - 95)
            {
                double w = 125 + 56 * rng.Next();
                double end = Math.Min(b, at + w);
                double cut = double.NaN;
                foreach (double c in wide) if (c + wideM / 2 > at && c - wideM / 2 < end + 50) { cut = c; break; }
                if (!double.IsNaN(cut))
                {
                    if (cut - wideM / 2 - at > 60) list.Add((at, cut - wideM / 2));
                    at = Math.Max(at, cut + wideM / 2);
                    k = 0;
                    continue;
                }
                list.Add((at, end));
                k++;
                at = end + (k % 3 == 0 ? 88 : 45);
            }
            return list;
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>One tower on its lot: its height from how tall this part of the city is (and a little luck), its facade,
        /// and setbacks as it rises if it is tall, with now and then a spire on the tallest.</summary>
        static void Tower(List<Box> boxes, ref Lcg rng, int id, float x0, float z0, float x1, float z1, double tall)
        {
            if (x1 - x0 < 18 || z1 - z0 < 18) return;
            double luck = rng.Next();
            double h = 22 + tall * 380 * (0.45 + 0.75 * luck);
            if (tall > 0.7 && rng.Next() < 0.12) h *= 1.3;
            h = Math.Min(h, 560);
            float top = (float)(StreetM + h);
            sbyte style = (sbyte)(h > 170 ? (rng.Next() < 0.5 ? 0 : 1) : h > 80 ? (sbyte)(rng.Next() < 0.35 ? 1 : rng.Next() < 0.5 ? 2 : 4) : (sbyte)(rng.Next() < 0.5 ? 3 : rng.Next() < 0.6 ? 2 : 4));
            float inset = (float)(rng.Next() * (h > 150 ? 10 : 4));
            x0 += inset; z0 += inset; x1 -= inset; z1 -= inset;
            if (h > 130 && rng.Next() < 0.75)
            {
                float t1 = (float)(StreetM + h * R01(ref rng, 0.45, 0.6)), t2 = (float)(StreetM + h * R01(ref rng, 0.78, 0.88));
                float w = Math.Min(x1 - x0, z1 - z0);
                float s1 = w * 0.12f, s2 = w * 0.26f;
                boxes.Add(new Box { x0 = x0, z0 = z0, x1 = x1, z1 = z1, baseM = StreetM, topM = t1, style = style, tower = id });
                boxes.Add(new Box { x0 = x0 + s1, z0 = z0 + s1, x1 = x1 - s1, z1 = z1 - s1, baseM = t1, topM = t2, style = style, tower = id });
                boxes.Add(new Box { x0 = x0 + s2, z0 = z0 + s2, x1 = x1 - s2, z1 = z1 - s2, baseM = t2, topM = top, style = style, tower = id });
                if (h > 300 && rng.Next() < 0.6)
                {
                    float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
                    boxes.Add(new Box { x0 = cx - 2.5f, z0 = cz - 2.5f, x1 = cx + 2.5f, z1 = cz + 2.5f, baseM = top, topM = top + (float)(25 + 35 * rng.Next()), style = -1, tower = id });
                }
            }
            else
            {
                boxes.Add(new Box { x0 = x0, z0 = z0, x1 = x1, z1 = z1, baseM = StreetM, topM = top, style = style, tower = id });
                if (h > 40 && rng.Next() < 0.5)
                {
                    float w = Math.Min(x1 - x0, z1 - z0) * 0.3f, cx = (x0 + x1) / 2 + (float)(rng.Next() - 0.5) * w, cz = (z0 + z1) / 2;
                    boxes.Add(new Box { x0 = cx - w / 2, z0 = cz - w / 2, x1 = cx + w / 2, z1 = cz + w / 2, baseM = top, topM = top + 6, style = 4, tower = id });
                }
            }
        }

        static double R01(ref Lcg rng, double a, double b) => a + (b - a) * rng.Next();
    }
}
