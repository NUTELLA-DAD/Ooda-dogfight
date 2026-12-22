using System;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The island's outline: a cohesive tectonic crescent archipelago sculpted from sweeping alpine cordilleras, deep
    /// fjords, the Grand Emerald Gulf, the Skyline Harbour peninsula, the sun-baked eastern desert &amp; Red Canyon cape,
    /// and asymmetric offshore island arcs (Volcano Isle's volcanic chain, western sea stacks, SW airfield atoll,
    /// southern sand spit, and the sweeping eastern barrier island). Both the Alps' terrain (Editor/AlpineLayout) and
    /// the procedural eastlands &amp; islands (Eastland) query MainCoastM and OffshoreM so every coast meets seamlessly.
    ///
    /// Pads are flat terraced platforms for towns, airfields, the causeway and the lagoon sand spit; both terrains level
    /// to them last of all so every structure sits cleanly on its ground. Pure C#, deterministic on every machine.
    /// Metres, x east, z north; heights over sea level.
    /// </summary>
    public static class Island
    {
        // ---------- the main island ----------

        public const double CentreX = 8000, CentreZ = 0, RadiusX = 17600, RadiusZ = 9500;
        /// <summary>The sea floor off the coast (matches AlpineWorld.Base + 20).</summary>
        public const double SeaFloorM = -60;

        struct Oval
        {
            public double x, z, rx, rz, cos, sin;
            public Oval(double x, double z, double rx, double rz, double rotDeg)
            {
                this.x = x; this.z = z; this.rx = rx; this.rz = rz;
                cos = Math.Cos(rotDeg * Math.PI / 180); sin = Math.Sin(rotDeg * Math.PI / 180);
            }
            /// <summary>1 on the oval's edge, less inside.</summary>
            public double R(double px, double pz)
            {
                double dx = px - x, dz = pz - z;
                double u = (dx * cos + dz * sin) / rx, v = (-dx * sin + dz * cos) / rz;
                return Math.Sqrt(u * u + v * v);
            }
            /// <summary>Approximate signed distance in metres (negative inside, 0 on edge, positive outside).</summary>
            public double SignedM(double px, double pz)
            {
                double dx = px - x, dz = pz - z;
                double u = (dx * cos + dz * sin) / rx, v = (-dx * sin + dz * cos) / rz;
                double r = Math.Sqrt(u * u + v * v);
                if (r < 1e-6) return -Math.Min(rx, rz);
                double len = Math.Sqrt(dx * dx + dz * dz);
                return (r - 1.0) * (len / r);
            }
            public double Reach => Math.Max(rx, rz);
        }

        static double SMin(double a, double b, double k)
        {
            double h = Math.Max(k - Math.Abs(a - b), 0.0) / k;
            return Math.Min(a, b) - h * h * k * 0.25;
        }

        static double SMax(double a, double b, double k) => -SMin(-a, -b, k);

        // The nine overlapping geological provinces that form the island's dramatic curved silhouette:
        // alpine backbone curving SW->NE, southern pastoral headland, central foothill isthmus, Skyline harbour peninsula,
        // and the rain-shadow desert/oasis/Red Canyon peninsula curving SE across the Grand Emerald Gulf.
        static readonly Oval[] Provinces =
        {
            new Oval(-3200,  1400, 6200, 7600, -14),   // 0. Western Alpine Cordillera (High Pass, Chalet Lake, Harbour headlands)
            new Oval( 4600,  4600, 7400, 4700,  10),   // 1. North-East Alpine Massif & wooded foothills (Peak Maze, Castle, Reservoir)
            new Oval(  600, -5600, 7300, 3300,   4),   // 2. Southern Pastoral Peninsula (Farmland, Factory Town, river plain)
            new Oval(11800,  2300, 5200, 6400,   0),   // 3. Central Foothills (a broad shoulder of land from the Alps to the city, north of the Grand Emerald Gulf)
            new Oval(17300,  3300, 6750, 5150, -10),   // 4. Skyline Harbour & NE Headland (Skyline City peninsula & City Airport)
            new Oval(21200, -3500, 6200, 4900, -20),   // 5. Eastern Desert & Red Canyon Peninsula (dunes, Red Canyon, Causeway cape)
            new Oval(16500, -4500, 3200, 4100,   8),   // 6. Pyramid & Oasis Bluff (framing the east shore of the Grand Emerald Gulf)
            new Oval( 7400, -1500, 4700, 3300,   0),   // 7. Crossroads Plain (joins the farmland to the foothills, where a pinched bay used to part them)
            new Oval(14300,  6500, 4200, 2700,   0),   // 8. North Shore (the lowland the dam's river crosses on its way round the city)
        };

        // Deep bays, fjords and coves carved into the mainland silhouette (rotDeg anticlockwise from east)
        static readonly Oval[] Bays =
        {
            new Oval(-9250, -2600, 1450,  940,  -2),   // Harbour Fjord, west (spanned by the crimson Harbour Bridge)
            new Oval(    0, -9200,  560, 1080,   4),   // Main Alpine River Estuary, south
            new Oval( 7450, -8250, 2100,  940,   8),   // Sheltered Emerald Lagoon, behind the curved sand spit & lighthouse
            new Oval(-8250,  5450, 1800,  340, -12),   // NW Glacier Fjord, slicing beneath High Pass toward Volcano Isle
            new Oval(11450, -7350, 3150, 4000,  12),   // Grand Emerald Gulf: sweeping turquoise bay dividing Alps & Pyramid Peninsula
            new Oval(20500,  9700, 1900, 1150,  12),   // Skyline East Bay (between the city headland and City Airport)
            new Oval(27200, -5350, 1250,  520, -22),   // Red Canyon Sea-Mouth Cove, east coast
        };

        /// <summary>Normalized distance-from-center proxy kept for legacy diagnostics; 1 roughly follows the outer archipelago envelope.</summary>
        public static double Rho(double x, double z)
        {
            double dx = (x - CentreX) / RadiusX, dz = (z - CentreZ) / RadiusZ;
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Signed distance in metres past the main island's waterline (negative inland, 0 on shore, positive at sea):
        /// smooth union of the island's geological provinces, sculpted by multi-octave coastline noise and incised by
        /// fjords, coves and the Grand Emerald Gulf. Low ground meets the sea near 0; mountain flanks a little past it.
        /// </summary>
        public static double MainCoastM(double x, double z)
        {
            double f = Provinces[0].SignedM(x, z);
            for (int k = 1; k < Provinces.Length; k++)
                f = SMin(f, Provinces[k].SignedM(x, z), 1900.0);

            if (f > 4600) return f;

            if (f > -4600)
            {
                // Keep the Harbour Bridge's rocky headland abutments (-8950, -2600 +- 510) crisp & predictable
                double bdx = x - (-8950.0), bdz = z - (-2600.0);
                double bridgeCalm = Eastland.Smooth(450.0, 1300.0, Math.Sqrt(bdx * bdx + bdz * bdz));
                // Keep Skyline City's waterfront bay curves clean where seawalls meet the sea
                double cdx = x - City.CentreX, cdz = z - City.CentreZ;
                double cityCalm = Eastland.Smooth(3200.0, 4800.0, Math.Sqrt(cdx * cdx + cdz * cdz));
                double wanderScale = bridgeCalm * (0.45 + 0.55 * cityCalm);

                // Three-octave natural rocky coastline fractalization (broad headlands + coves + jagged crags)
                double wx = x + 650.0 * (Eastland.Noise(x / 3600.0 + 4.1, z / 3600.0 + 9.2) - 0.5);
                double wz = z + 650.0 * (Eastland.Noise(x / 3600.0 + 13.7, z / 3600.0 + 2.8) - 0.5);
                double coastWarp = 620.0 * (Eastland.Noise(wx / 2500.0 + 2.2, wz / 2500.0 + 6.1) - 0.5)
                                 + 250.0 * (Eastland.Noise(wx /  920.0 + 7.9, wz /  920.0 + 3.3) - 0.5)
                                 +  85.0 * (Eastland.Noise( x /  340.0 + 1.4,  z /  340.0 + 8.6) - 0.5);
                f -= coastWarp * wanderScale;

                for (int k = 0; k < Bays.Length; k++)
                {
                    var b = Bays[k];
                    if (Math.Abs(x - b.x) > b.Reach * 2.1 || Math.Abs(z - b.z) > b.Reach * 2.1) continue;
                    // Smooth bay bite: positive inside the bay, blending cleanly into flanking headlands
                    double bite = -b.SignedM(x, z);
                    // Add gentle cove irregularity along big bays (Gulf, Skyline bays) while keeping Harbour Bridge tight
                    if (k >= 4) bite += 260.0 * (Eastland.Noise(x / 1200.0 + k * 3.7, z / 1200.0 + k * 1.9) - 0.5);
                    double blend = k == 0 || k == 3 ? 280.0 : 750.0;
                    f = SMax(f, bite, blend);
                }
            }
            return f;
        }

        /// <summary>How much of the way down to the sea floor the main island's ground is at a point, 0 inland to 1 out at sea:
        /// the land eases down over the last 550 m and shelves into the turquoise shallows &amp; deep sea over the next 750 m.</summary>
        public static double MainSea(double coastM) => Eastland.Smooth(-550, 750, coastM);

        // ---------- the named offshore islands & natural archipelago arcs ----------

        public const double VolcanoX = -12600, VolcanoZ = 7500, VolcanoRadiusM = 2000, VolcanoTopM = 840, CraterRadiusM = 230;

        /// <summary>Volcano Isle: a towering 840 m stratovolcano cone with deeply eroded radial basalt ribs and a jagged smoking caldera, the lava 95 m down inside the rim.</summary>
        public static double VolcanoM(double x, double z)
        {
            double dx = x - VolcanoX, dz = z - VolcanoZ, r = Math.Sqrt(dx * dx + dz * dz);
            if (r > VolcanoRadiusM + 750) return SeaFloorM;
            double a = Math.Atan2(dz, dx);
            double edge = VolcanoRadiusM * (1 + 0.11 * Math.Sin(3 * a + 0.6) + 0.07 * Math.Sin(5 * a - 0.9) + 0.05 * Math.Sin(7 * a + 2.0));
            double u = Math.Max(0, 1 - r / edge);
            double gully = 0.5 + 0.5 * Math.Sin(13 * a + 5.5 * Eastland.Noise(x / 520 + 1.1, z / 520 + 9.9));
            double rib = Math.Pow(gully, 1.35);
            double h = 4 + VolcanoTopM * 1.34 * Math.Pow(u, 1.42) * (1 - 0.21 * rib * (1 - u) * 4 * u);
            if (r < CraterRadiusM * 1.6)
            {
                double rimJag = 24 * Math.Sin(5 * a + 1.1) + 14 * Math.Cos(9 * a - 0.4);
                double rim = VolcanoTopM + rimJag, lava = VolcanoTopM - 95;
                double c = Eastland.Smooth(CraterRadiusM * 0.55, CraterRadiusM, r);
                h = Math.Min(h, r < CraterRadiusM ? lava + (rim - lava) * c : rim + (h - rim) * Eastland.Smooth(CraterRadiusM, CraterRadiusM * 1.6, r));
            }
            double past = r - edge;
            return h + (SeaFloorM - h) * Eastland.Smooth(-160, 380, past);
        }

        /// <summary>Whether a point is on the lava in the crater.</summary>
        public static bool InCrater(double x, double z)
        {
            double dx = x - VolcanoX, dz = z - VolcanoZ;
            return dx * dx + dz * dz < CraterRadiusM * 0.8 * CraterRadiusM * 0.8;
        }

        struct Isle
        {
            public Oval o;
            public double topM;
            public double crag;   // 0 = low coral cay / airstrip, 1 = rugged rocky fjord skerry
        }

        /// <summary>
        /// Natural asymmetric island arcs &amp; barrier islands replacing the old uniform dotted ring:
        /// - SW Airfield Atoll &amp; flanking coral cays
        /// - Eastern Sweeping Crescent Barrier Island (at the end of the Causeway) &amp; sandstone reef headlands
        /// - Volcanic satellite skerries trailing off Volcano Isle
        /// - Rocky Alpine fjord islets off the NW/North cliffs
        /// - Turquoise-ringed tropical cays guarding the mouth of the Grand Emerald Gulf &amp; SE dunes
        /// </summary>
        static readonly Isle[] Isles =
        {
            // Named hero islands (airfield island SW & long barrier island East)
            new Isle { o = new Oval(-12200, -8300, 1680,  560,  20), topM = 14,  crag = 0.15 }, // SW Airfield Island
            new Isle { o = new Oval( 29450, -2100,  580, 2350,  -8), topM = 28,  crag = 0.40 }, // Eastern Barrier Island (main ridge)
            new Isle { o = new Oval( 29050, -4550,  480,  860,  24), topM = 34,  crag = 0.55 }, // Eastern Barrier Island (south sandstone spur)

            // Volcanic satellite islets trailing off Volcano Isle (NW tectonic arc)
            new Isle { o = new Oval(-10850,  9350,  520,  310, -28), topM = 68,  crag = 0.85 },
            new Isle { o = new Oval(-14400,  5150,  460,  290,  35), topM = 54,  crag = 0.75 },
            new Isle { o = new Oval(-13850,  9650,  340,  220, -15), topM = 42,  crag = 0.70 },

            // SW coral cays flanking the Airfield Island & West Cape
            new Isle { o = new Oval(-10350, -9650,  490,  240,  16), topM = 12,  crag = 0.20 },
            new Isle { o = new Oval(-12600, -5750,  380,  620, -10), topM = 38,  crag = 0.55 },

            // Grand Emerald Gulf outer reef cays (well north of the Southern Fleet at z = -12600)
            new Isle { o = new Oval( 12200, -9650,  680,  260,   8), topM = 16,  crag = 0.25 },
            new Isle { o = new Oval( 13850, -9950,  420,  230, -14), topM = 14,  crag = 0.20 },
            new Isle { o = new Oval(  1900, -10450, 520,  240,  -6), topM = 18,  crag = 0.30 },

            // Northern Alpine fjord skerries & Skyline outer harbour breakwater islets
            new Isle { o = new Oval( -5400,  10600, 740,  340,  14), topM = 64,  crag = 0.85 },
            new Isle { o = new Oval( -3200,  10950, 480,  250,  -8), topM = 46,  crag = 0.70 },
            new Isle { o = new Oval(  6800,  10800, 820,  330, -10), topM = 56,  crag = 0.75 },
            new Isle { o = new Oval( 15200,   9850, 620,  260,  12), topM = 22,  crag = 0.35 },
            new Isle { o = new Oval( 22800,   8450, 560,  310, -24), topM = 26,  crag = 0.40 },

            // SE desert sandbar cays & coastal sandstone reef
            new Isle { o = new Oval( 26300,  -8150, 620,  310,  32), topM = 22,  crag = 0.35 },
            new Isle { o = new Oval( 27600,   2800, 540,  320, -34), topM = 24,  crag = 0.40 },
        };

        static double IslesM(double x, double z)
        {
            double best = SeaFloorM;
            for (int k = 0; k < Isles.Length; k++)
            {
                var s = Isles[k];
                if (Math.Abs(x - s.o.x) > s.o.Reach + 950 || Math.Abs(z - s.o.z) > s.o.Reach + 950) continue;
                double d = s.o.SignedM(x, z);
                // Organic jagged shoreline warp unique to each island (keep SW airfield flat enough for the strip)
                double warpAmp = k == 0 ? 95.0 : 185.0;
                double warp = warpAmp * (Eastland.Noise(x / 520.0 + k * 4.7, z / 520.0 + k * 2.3) - 0.5)
                            + 55.0 * (Eastland.Noise(x / 190.0 + k * 9.1, z / 190.0 + 3.4) - 0.5);
                double past = d + warp;
                if (past > 420) continue;
                double inland = Eastland.Smooth(0, 320, -past);
                double ridge = 1.0 - Math.Abs(2.0 * Eastland.Noise(x / 360.0 + k * 2.1, z / 360.0 + 7.4) - 1.0);
                double top = s.topM * (0.72 + 0.52 * s.crag * ridge + 0.25 * (Eastland.Noise(x / 240.0 + 4.2, z / 240.0 + 6.6) - 0.5));
                double h = 2.6 + (top - 2.6) * Math.Pow(inland, 1.0 + 0.45 * s.crag);
                best = Math.Max(best, h + (SeaFloorM - h) * Eastland.Smooth(-95, 390, past));
            }
            return best;
        }

        /// <summary>Gracefully curved golden barrier sand spit sheltering the southern Emerald Lagoon and holding the
        /// Gulf entrance lighthouse at its eastern point.</summary>
        static double CurvedSpitM(double x, double z)
        {
            if (x < 5100 || x > 10350 || z < -9900 || z > -8100) return SeaFloorM;
            double u = (x - 5600.0) / 4350.0;
            if (u < -0.15 || u > 1.15) return SeaFloorM;
            double uc = Math.Max(0.0, Math.Min(1.0, u));
            // Graceful seaward crescent bow + gentle coastal hook toward the lagoon mouth
            double cz = -9180.0 + 420.0 * uc - 260.0 * Math.Sin(uc * Math.PI);
            double dx = (u < 0 ? 5600.0 - x : u > 1 ? x - 9950.0 : 0.0);
            double dz = z - cz;
            double d = Math.Sqrt(dx * dx + dz * dz);
            double halfW = 92.0 + 55.0 * Math.Sin(uc * Math.PI) + 25.0 * (Eastland.Noise(x / 320.0 + 2.1, z / 320.0 + 7.4) - 0.5);
            double past = d - halfW;
            if (past > 340) return SeaFloorM;
            double h = 3.2 + 3.8 * Eastland.Smooth(0, 75, -past) * (0.50 + 0.50 * Eastland.Noise(x / 220.0 + 5.3, z / 220.0 + 1.8));
            return h + (SeaFloorM - h) * Eastland.Smooth(-35, 310, past);
        }

        /// <summary>The ground of everything off the main island at a point (Volcano Isle, curved barrier spit, and the
        /// natural offshore island arcs), metres over the sea; the sea floor where there is none.</summary>
        public static double OffshoreM(double x, double z)
        {
            double h = Math.Max(IslesM(x, z), CurvedSpitM(x, z));
            if (x < VolcanoX + VolcanoRadiusM + 850 && z > VolcanoZ - VolcanoRadiusM - 850) h = Math.Max(h, VolcanoM(x, z));
            return h;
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

        public const int HarbourTown = 0, Crossroads = 1, OasisTown = 2, CityAirport = 3, DesertStrip = 4, IslandStrip = 5, Causeway = 6, Spit = 7, BridgeSouth = 8;

        public static readonly Pad[] Pads =
        {
            Round("Harbour Town", -7600, -2550, 470, 1100, 9),
            Round("Crossroads",   11300, -1450, 520,  850, 40),
            Round("Oasis Town",   18250, -6950, 380,  300, 28),
            Along("City Airport", 21200,  4500, 23200,  5400, 300, 380, 14),
            Along("Desert Strip", 20050, -6850, 21250, -5650, 220, 320, 42),
            Along("Island Strip", -12850, -8537, -11550, -8063, 200, 160, 12),
            Along("Causeway",     25050, -1680, 29150, -2000,  54, 340, 6),
            Round("Sand spit",     9910, -8760,   65,  140, 2.8),   // lighthouse promontory at the east tip of the curved sand spit
            Round("Harbour Bridge south", -8950, -3180,  110,  260, 12),   // the headland the Harbour Bridge comes down on
        };

        public static readonly Runway[] Runways =
        {
            new Runway { name = "City Airport", ax = 21350, az =  4568, bx = 23050, bz =  5332, widthM = 70, levelM = 14 },
            new Runway { name = "Desert Strip", ax = 20150, az = -6750, bx = 21150, bz = -5750, widthM = 50, levelM = 42 },
            new Runway { name = "Island Strip", ax = -12750, az = -8500, bx = -11650, bz = -8100, widthM = 46, levelM = 12 },
        };

        /// <summary>A road outside the Alps (theirs are AlpineRoads'): its line's corners (x, z pairs), its width, and whether
        /// it is a main road (the loop that ties the towns together) or a lane.</summary>
        public struct Road { public string name; public double[] xz; public double widthM; public bool main; }

        public static readonly Road[] Roads =
        {
            new Road { name = "Farmland to Crossroads", main = true, widthM = 9, xz = new double[] { 9800, -1750, 10250, -1680, 10750, -1580, 11300, -1450 } },
            new Road { name = "Crossroads to Oasis Town", main = true, widthM = 9, xz = new double[] { 11300, -1450, 12450, -1650, 13600, -2150, 14100, -3400, 14150, -5150, 15050, -6650, 16450, -7600, 17450, -7450, 18250, -6950 } },
            new Road { name = "Oasis Town to the Desert Strip", main = true, widthM = 9, xz = new double[] { 18250, -6950, 19150, -6920, 20050, -6850 } },
            new Road { name = "Crossroads to the city", main = true, widthM = 9, xz = new double[] { 11300, -1450, 11900, -600, 12650, 450, 13350, 1350 } },
            new Road { name = "River road", widthM = 6, xz = new double[] { 17200, -750, 17350, -2100, 17250, -3450, 17350, -4750, 17300, -5850, 17550, -6650, 18250, -6950 } },
            new Road { name = "City to the airport", main = true, widthM = 9, xz = new double[] { 19750, 3850, 20500, 4150, 21200, 4500 } },
            new Road { name = "Causeway", widthM = 7, xz = new double[] { 24450, -1600, 25050, -1670, 25650, -1730, 29150, -2000, 29450, -2500 } },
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
