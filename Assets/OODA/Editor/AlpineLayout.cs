using System.Collections.Generic;
using System.Linq;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.EditorTools
{
    /// <summary>
    /// The island's design: where everything goes and the shape of the ground, with no Unity objects in it (only its
    /// maths), so Tools~/WorldPreview can build the same heights outside Unity and check them.
    ///
    /// Three zones from south to north. The south is farmland: low rolling fields and pasture down to the coast, the
    /// river winding across it to the sea, farmhouses dotted about, and the factory town with its runway. The middle is
    /// pine valleys: the chalet lake with its village and church at the north end, the main valley weaving north from it
    /// between mountains, and the railway crossing it on a stone viaduct. The north is the snowy peaks: tall rock and snow,
    /// the bowl of the Peak Maze with canyons leading out of it, and the high pass the railway climbs to, through tunnels
    /// and over viaducts. The dogfight's arenas on the island (Ooda.Turn.Core.Arenas) are carved and kept clear here. The
    /// coast is the island's (Ooda.Turn.Core.Island: its outline and bays); the east edge has none: the land runs on into the
    /// east lands (Ooda.Turn.Core.Eastland), where the city and the desert are.
    /// Units are metres, Unity x east and z north; heights are above the sea.
    /// </summary>
    internal static partial class AlpineWorld
    {
        public const float Size = 20000f, Base = -80f, Height = 7000f;   // room for the mountain models over the noise peaks
        /// <summary>Where the Alps start easing into the ground outside them, and where they are wholly it (m from the middle, on every side).</summary>
        const float EastFrom = 8400f, EastTo = 9800f;
        const int Res = 1025;                      // heightmap: about 20 m a sample
        const int SplatRes = 1024;
        const float Cell = Size / (Res - 1);

        static Vector2 V(float x, float y) => new Vector2(x, y);

        // ---------- the zones ----------

        /// <summary>How much of the north (the snowy peaks) a point is in, 0 to 1: broad organic transition across the mid-north ridges.</summary>
        static float NorthOf(float x, float z) => Step(1400f, 5200f, z + Wander(x, z));
        /// <summary>How much of the south (the farmland) a point is in, 0 to 1: broad organic transition from coastal headlands into alpine foothills.</summary>
        static float SouthOf(float x, float z) => 1 - Step(-5500f, -1900f, z + Wander(x, z));
        static float Wander(float x, float z) => 2400f * (Mathf.PerlinNoise(x / 5400f + 31.7f, z / 5400f + 8.3f) - 0.5f)
            + 750f * (Mathf.PerlinNoise(x / 2100f + 12.4f, z / 2100f + 19.8f) - 0.5f);

        // ---------- the main valley and the river ----------
        // From the sea at the south coast north across the farmland (the river's plain), up a short climb to the chalet
        // lake, past the village at its north end, then a pass that turns 15 to 25 degrees every 1.5 km, weaving between
        // the mountain models into the snowy north. The escort route flies its centreline; the river runs down it.

        const float MainLeg = 1500f;
        static readonly float[] MainTurns = { 20, -20, 0, 25, -15 };   // headings, degrees east of north
        /// <summary>The main line's points from the sea (0) north; from NarrowFrom on it is the narrow pass.</summary>
        static readonly Vector2[] MainLine = MakeMainLine();
        const int NarrowFrom = 6;

        static Vector2[] MakeMainLine()
        {
            var pts = new List<Vector2> { V(0, -9300), V(0, -8300), V(-500, -6800), V(300, -5200), V(0, -3700), V(0, -2800), V(0, -600) };
            Vector2 p = pts[pts.Count - 1];
            foreach (float hdg in MainTurns)
            {
                p += MainLeg * V(Mathf.Sin(hdg * Mathf.Deg2Rad), Mathf.Cos(hdg * Mathf.Deg2Rad));
                pts.Add(p);
            }
            return pts.ToArray();
        }

        static readonly float[] FloorZ = { -9300, -8300, -3700, -2800, -600, 6700 };
        static readonly float[] FloorY = { 12, 20, 110, 172, 180, 770 };

        /// <summary>The main valley's floor at a point on its line: 20 m at the coast, 110 m at the head of the farmland, the lake at
        /// about 175 m, then rising up the pass to about 770 m at its north end.</summary>
        static float MainFloorAt(float z)
        {
            if (z <= FloorZ[0]) return FloorY[0];
            for (int k = 0; k + 1 < FloorZ.Length; k++)
                if (z <= FloorZ[k + 1]) return Mathf.Lerp(FloorY[k], FloorY[k + 1], Mathf.InverseLerp(FloorZ[k], FloorZ[k + 1], z));
            return FloorY[FloorY.Length - 1];
        }

        /// <summary>How far a point is from the narrow part of the main valley's line, and the floor height there.</summary>
        static float MainDistance(float x, float z, out float floor)
        {
            float best = float.MaxValue; floor = 0;
            var q = V(x, z);
            for (int s = NarrowFrom; s + 1 < MainLine.Length; s++)
            {
                Vector2 a = MainLine[s], b = MainLine[s + 1];
                float u = Mathf.Clamp01(Vector2.Dot(q - a, b - a) / (b - a).sqrMagnitude);
                var c = Vector2.Lerp(a, b, u);
                float d = Vector2.Distance(q, c);
                if (d < best) { best = d; floor = MainFloorAt(c.y); }
            }
            return best;
        }

        // The old single fight spot: now the Chalet Lake arena (the dogfight picks from all four, Arenas.All).
        public static readonly Vector3 FightCentre = new Vector3((float)Arenas.All[2].x, 0, (float)Arenas.All[2].z);
        public static readonly float FightAltFt = (float)Arenas.All[2].altFt;
        /// <summary>Free flight starts low over the south end of the lake, heading north up it toward the village.</summary>
        public static readonly Vector3 FreeFlightSpawn = new Vector3(0, 520f, -3300f);

        /// <summary>The bombers' way up the main valley (x east, height, z north; the first point is the start): from the coast
        /// its centreline at 300 m over the floor, over the lake and the village and up the pass, turning 25 degrees at most.</summary>
        public static readonly Vector3[] EscortRoute = MainLine.Skip(1).Select(p => new Vector3(p.x, MainFloorAt(p.y) + 300f, p.y)).ToArray();

        /// <summary>How far along the escort route (from its start at the coast) the narrow pass begins, m: where the Valley Run starts.</summary>
        public static readonly float ValleyRunStartM = Enumerable.Range(1, NarrowFrom - 1).Sum(i => Vector2.Distance(MainLine[i], MainLine[i + 1])) + 300f;

        /// <summary>Flak along the route: on the valley floor beside the line, alternating sides, over the farmland and up the pass (none over the lake or the village).</summary>
        public static readonly Vector3[] FlakSites = Enumerable.Range(0, 8).Select(i =>
        {
            int s = new[] { 1, 2, 3, 4, 7, 8, 9, 10 }[i];
            Vector2 a = MainLine[s], b = MainLine[s + 1], mid = Vector2.Lerp(a, b, 0.55f);
            Vector2 side = V(b.y - a.y, a.x - b.x).normalized * (i % 2 == 0 ? 60f : -60f);
            Vector2 p = mid + side;
            return new Vector3(p.x, MainFloorAt(p.y), p.y);
        }).ToArray();

        // ---------- valleys, lakes ----------

        class Valley
        {
            public string name;
            public Vector2[] pts;
            public float[] floor;
            public float halfFloor, wall;
            public float[] halfFloors;   // optional per-control-point half-floor width (lets valleys pinch into canyons & open into amphitheatres)
            public float[] walls;        // optional per-control-point wall width
            public bool gorge;
            public bool tiered;          // sculpts a dramatic mid-altitude cliff terrace shelf along tall valley walls
            public bool smoothSpline = true;   // Catmull-Rom smooth centerline so no corridor ever looks ruler-straight
            public float blendK = 95f;   // polynomial SmoothMin blend radius (m) at rims & valley junctions
            public float minWall;        // raise the land beside the valley to at least this over its floor first, so its walls are tall
            public float guard;          // how far from its line the mountain models must stay under the ground; 0: ValleyGuard past its walls
            public float bumps = 14f;    // how far its floor rises and falls, m, either way
        }

        static Vector2 ArenaDir(Arena a) => V(Mathf.Sin((float)a.axisDeg * Mathf.Deg2Rad), Mathf.Cos((float)a.axisDeg * Mathf.Deg2Rad));
        static Vector2 ArenaAt(Arena a, float along) => V((float)a.x, (float)a.z) + ArenaDir(a) * along;
        static Arena PeakMaze => Arenas.All[0];
        static Arena HighPass => Arenas.All[1];

        /// <summary>
        /// Organic dendritic Alpine valley &amp; glacial fjord network: eliminates orthogonal waffle-grid cross-cuts so the
        /// high peaks unite into dramatic sweeping SW-to-NE mountain cordilleras, while every arena, fjord, escort pass,
        /// and railway climb still connects naturally through sinuous U-shaped valleys and gorges.
        /// </summary>
        static Valley[] MakeValleys()
        {
            var list = new List<Valley>();

            var maze = PeakMaze;
            float ml = (float)maze.halfLengthM * 0.90f;
            Vector2 mazeDir = ArenaDir(maze), mazeRight = V(mazeDir.y, -mazeDir.x);
            Vector2 sw = ArenaAt(maze, -ml), mazeMid = ArenaAt(maze, 0), mazeNE = ArenaAt(maze, ml);
            Vector2 mazeEast = mazeMid + mazeRight * 1200f;
            Vector2 mouth = MainLine[9] + V(650, 80);

            // 1. Peak Maze Glacial Cirque & connecting gorges:
            // (a) Adler Gorge (West S-Canyon): dramatic slot gorge from Main Pass into Peak Maze south of Adlerhorst Castle
            list.Add(new Valley
            {
                name = "west S-canyon",
                pts = new[] { mouth, V(1350, 3550), V(2150, 3850), sw },
                floor = new[] { MainFloorAt(MainLine[9].y) + 55f, 800f, 940f, 1080f },
                halfFloor = 115f, halfFloors = new[] { 150f, 105f, 115f, 180f },
                wall = 340f, gorge = true, minWall = 560f, blendK = 36f, bumps = 8f,
            });
            // (b) East Foothill Glen: sweeps gracefully SE out of Peak Maze into the rolling Eastlands foothills & Highland Reservoir
            list.Add(new Valley
            {
                name = "east foothill glen",
                pts = new[] { mazeEast, V(6500, 4550), V(7900, 3200), V(9450, 2100) },
                floor = new[] { 1090f, 760f, 380f, 75f },
                halfFloor = 190f, halfFloors = new[] { 200f, 165f, 230f, 440f },
                wall = 680f, tiered = true, guard = 380f, blendK = 120f, bumps = 18f,
            });
            // (c) Sunlit Eastern Valley: organic curving valley draining SE from Peak Maze's flank down into the pastoral farmland
            list.Add(new Valley
            {
                name = "eastern terraced basin",
                pts = new[] { ArenaAt(maze, -ml * 0.50f) + mazeRight * 520f, V(4850, 2400), V(5600, 650), V(5200, -1400), V(4050, -3450) },
                floor = new[] { 1060f, 780f, 480f, 240f, 110f },
                halfFloor = 330f, halfFloors = new[] { 220f, 300f, 420f, 480f, 460f },
                wall = 960f, walls = new[] { 680f, 860f, 1020f, 1020f, 950f },
                tiered = true, guard = 480f, blendK = 135f, bumps = 26f,
            });

            // 2. Peak Maze Glacial Amphitheatre: scalloped high-alpine cirque crowned by snowy spires
            list.Add(new Valley
            {
                name = "Peak Maze amphitheatre",
                pts = new[]
                {
                    ArenaAt(maze, -ml) - mazeRight * 120f,
                    ArenaAt(maze, -ml * 0.45f) + mazeRight * 110f,
                    mazeMid,
                    ArenaAt(maze, ml * 0.48f) - mazeRight * 110f,
                    mazeNE + mazeRight * 140f,
                },
                floor = new[] { 1075f, 1095f, 1100f, 1085f, 1055f },
                halfFloor = 740f, halfFloors = new[] { 540f, 780f, 860f, 780f, 540f },
                wall = 1220f, tiered = true, guard = 940f, blendK = 135f, bumps = 50f,
            });

            // 3. High Pass Glacial Valley + NW Glacier Fjord + Western Harbour Fjord Approach:
            var pass = HighPass;
            float pl = (float)pass.halfLengthM * 0.94f;
            Vector2 pDir = ArenaDir(pass), pRight = V(pDir.y, -pDir.x);
            list.Add(new Valley
            {
                name = "High Pass two-tier valley",
                pts = new[]
                {
                    ArenaAt(pass, -pl) - pRight * 90f,
                    ArenaAt(pass, -pl * 0.45f) + pRight * 80f,
                    ArenaAt(pass, 0),
                    ArenaAt(pass, pl * 0.48f) - pRight * 70f,
                    ArenaAt(pass, pl) - pRight * 140f,
                },
                floor = new[] { 690f, 790f, 865f, 835f, 795f },
                halfFloor = 460f, halfFloors = new[] { 390f, 500f, 520f, 490f, 390f },
                wall = 1180f, tiered = true, guard = 760f, blendK = 130f, bumps = 40f,
            });

            // (a) North-West Glacier Fjord: sweeps in a graceful S-bend from High Pass out to the NW mountain bay facing Volcano Isle
            list.Add(new Valley
            {
                name = "NW glacier fjord",
                pts = new[] { ArenaAt(pass, pl * 0.62f), V(-5750, 5820), V(-7250, 5320), V(-8950, 5420) },
                floor = new[] { 820f, 540f, 220f, 15f },
                halfFloor = 260f, halfFloors = new[] { 300f, 200f, 250f, 420f },
                wall = 780f, tiered = true, guard = 360f, blendK = 110f, bumps = 18f,
            });

            // (b) Crown Divide High Saddle: sinuous alpine pass curving south of the rail tunnel to link High Pass & Main Pass
            list.Add(new Valley
            {
                name = "Crown Divide saddle",
                pts = new[] { ArenaAt(pass, pl * 0.58f), V(-2480, 5780), V(-1120, 5120), V(280, 5020) },
                floor = new[] { 845f, 1185f, 1080f, 720f },
                halfFloor = 210f, halfFloors = new[] { 270f, 175f, 190f, 270f },
                wall = 860f, tiered = true, guard = 380f, blendK = 120f, bumps = 26f,
            });

            // (c) Western Cascade Valley: winds organically from Harbour Bay up past the Emerald Steppe into High Pass
            list.Add(new Valley
            {
                name = "western cascade gorge",
                pts = new[] { V(-8250, -2500), V(-6750, -1850), V(-5800, -500), V(-5550, 750), ArenaAt(pass, -pl * 0.85f) },
                floor = new[] { 30f, 165f, 340f, 540f, 710f },
                halfFloor = 360f, halfFloors = new[] { 440f, 520f, 560f, 340f, 380f },
                wall = 920f, walls = new[] { 720f, 960f, 1020f, 820f, 860f },
                tiered = true, guard = 440f, blendK = 130f, bumps = 24f,
            });

            // (d) Harbour-to-Farmland Coastal Glen: curving SW foothill valley linking Harbour Bay around to the southern plain
            // (replaces the old straight E-W horizontal waffle cuts so the central Alps form a grand continuous mountain spine!)
            list.Add(new Valley
            {
                name = "harbour coastal glen",
                pts = new[] { V(-6850, -2550), V(-5450, -3450), V(-3400, -4050), V(-1200, -3650), V(-200, -2850) },
                floor = new[] { 45f, 145f, 210f, 185f, 170f },
                halfFloor = 310f, halfFloors = new[] { 380f, 320f, 360f, 340f, 360f },
                wall = 880f, tiered = true, guard = 400f, blendK = 135f, bumps = 22f,
            });

            // 5. Railway valleys: tight scenic ledges so the railway hugs cliffs & tunnels rather than slicing wide trenches
            Valley RailValley(string name, int from, int to, Vector2? start = null, Vector2? end = null)
            {
                var pts = Rail.Skip(from).Take(to - from + 1).Select(p => V(p.x, p.z)).ToList();
                var fl = Rail.Skip(from).Take(to - from + 1).Select(p => p.y - BedDepth - 1f).ToList();
                if (start != null) { pts[0] = start.Value; }
                if (end != null) { pts[pts.Count - 1] = end.Value; }
                return new Valley { name = name, pts = pts.ToArray(), floor = fl.ToArray(), halfFloor = 65, wall = 340, guard = 240, blendK = 65f, bumps = 3 };
            }
            list.Add(RailValley("east rail valley", 0, 2, start: V(SidingJoin.x, SidingJoin.z), end: V(5300, -1850)));
            list.Add(RailValley("east rail valley north", 3, 5, start: V(4650, -450)));
            list.Add(RailValley("west rail valley", 7, 9));

            // 6. Core River Plain, Chalet Lake Basin, and Twisting Main Pass (Escort Route corridor — preserved with richer organic flow)
            list.Add(new Valley
            {
                name = "river plain",
                pts = MainLine.Skip(1).Take(5).ToArray(),
                floor = MainLine.Skip(1).Take(5).Select(p => MainFloorAt(p.y)).ToArray(),
                halfFloor = 520, wall = 1650, guard = 620, blendK = 140f, bumps = 20,
            });
            list.Add(new Valley
            {
                name = "lake basin",
                pts = new[] { V(0, -3100), V(0, -1750), V(0, -250) },
                floor = new[] { 172f, 175f, 186f },
                halfFloor = 420, halfFloors = new[] { 380f, 470f, 410f },
                wall = 1120, tiered = true, guard = 700, blendK = 120f,
            });
            list.Add(new Valley
            {
                name = "main pass",
                pts = MainLine.Skip(NarrowFrom).ToArray(),
                floor = MainLine.Skip(NarrowFrom).Select(p => MainFloorAt(p.y)).ToArray(),
                halfFloor = 290, wall = 980, tiered = true, guard = 450, blendK = 105f,
            });
            return list.ToArray();
        }

        /// <summary>
        /// Cut the railway into the ground, after the models are in: where the rock over the rail bed is less than CutDepth, down
        /// to the bed 30 m wide with walls easing back as far as they need (40 to 200 m); deeper than that, and in the tunnels set
        /// by RailTunnels, the rock is left alone and Classify makes it a tunnel. Where the ground is lower than the rail it isn't
        /// touched: that is a bridge.
        /// </summary>
        static void CarveRail(float[,] h, List<Vector3> rail)
        {
            const float CutDepth = 140f;
            var cut = new bool[rail.Count];
            for (int k = 0; k < rail.Count; k++)
                cut[k] = !InRailTunnel(rail[k]) && SampleArr(h, rail[k].x, rail[k].z) - (rail[k].y - BedDepth) < CutDepth;
            // no runs under 300 m either way: they take their neighbours' state
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < cut.Length;)
                {
                    int e = k;
                    while (e + 1 < cut.Length && cut[e + 1] == cut[k]) e++;
                    if (e - k + 1 < 30 && k > 0 && !InRailTunnel(rail[k])) for (int q = k; q <= e; q++) cut[q] = cut[k - 1];
                    k = e + 1;
                }
            var target = new float[Res, Res];
            var has = new bool[Res, Res];
            for (int k = 0; k < rail.Count; k += 2)
            {
                if (!cut[k]) continue;
                float bed = rail[k].y - BedDepth - 0.4f;
                float over = SampleArr(h, rail[k].x, rail[k].z) - bed;
                if (over <= 0) continue;
                float wall = Mathf.Clamp(over * 1.85f, 55f, 240f), reach = 18f + wall;
                int ci = Idx(rail[k].x), cj = Idx(rail[k].z), rc = Mathf.CeilToInt(reach / Cell) + 1;
                for (int j = Mathf.Max(0, cj - rc); j <= Mathf.Min(Res - 1, cj + rc); j++)
                    for (int i = Mathf.Max(0, ci - rc); i <= Mathf.Min(Res - 1, ci + rc); i++)
                    {
                        float d = Vector2.Distance(V(X(i), X(j)), V(rail[k].x, rail[k].z));
                        if (d >= reach) continue;
                        float wob = 14f * (Mathf.PerlinNoise(X(i) * 0.008f + 4.1f, X(j) * 0.008f + 9.7f) - 0.5f);
                        float t = Mathf.Clamp01((d + wob - 18f) / wall);
                        float y = bed + over * 1.25f * t * t * (3 - 2 * t);
                        if (!has[j, i] || y < target[j, i]) { target[j, i] = y; has[j, i] = true; }
                    }
            }
            for (int j = 0; j < Res; j++)
                for (int i = 0; i < Res; i++)
                    if (has[j, i]) h[j, i] = Mathf.Min(h[j, i], target[j, i]);
        }

        struct Lake { public string name; public Vector2 c, r; public float level; }
        static readonly Lake[] Lakes =
        {
            new Lake { name = "Chalet lake", c = V(0, -1750), r = V(340, 880), level = 175 },     // long and thin up the basin, the village at its north end
            new Lake { name = "Maze tarn", c = V(4350, 5820), r = V(240, 150), level = 1098 },    // a small tarn on the bowl's floor
        };

        static bool InLake(float x, float z) => Lakes.Any(l => LakeR(l, x, z) < 1.14f);

        /// <summary>A lake's shore line as a share of its radii, by the angle round it: not an ellipse but bays and points
        /// (three big lobes, five smaller, nine little ones), each lake its own.</summary>
        static float LakeShape(Lake l, float a)
        {
            float s = l.name.Length * 1.7f + l.c.x * 0.001f;
            return 1f + 0.10f * Mathf.Sin(3 * a + s) + 0.06f * Mathf.Sin(5 * a + 2.1f * s) + 0.035f * Mathf.Sin(9 * a + 0.7f * s);
        }

        /// <summary>How far a point is from a lake's middle: 1 on its shore, under 1 in the water.</summary>
        static float LakeR(Lake l, float x, float z)
        {
            float ex = (x - l.c.x) / l.r.x, ez = (z - l.c.y) / l.r.y;
            return Mathf.Sqrt(ex * ex + ez * ez) / LakeShape(l, Mathf.Atan2(ez, ex));
        }

        /// <summary>The point at lake-distance r (1 = the shore) at angle a round the lake.</summary>
        static Vector2 LakePoint(Lake l, float a, float r)
        {
            float k = r * LakeShape(l, a);
            return V(l.c.x + Mathf.Cos(a) * l.r.x * k, l.c.y + Mathf.Sin(a) * l.r.y * k);
        }

        // ---------- the railway: its line and its rail height (x, rail top, z) ----------
        // From the factory's siding in the town (Siding, below), out of town to the east and up the east side of the island,
        // across the main valley on a stone viaduct just north of the village (low enough to pass under the bombers), then west and north up to the High Pass and over it to a
        // station at the head of the main valley through the ridge beside it. Its heights are set here and kept to a 6 % grade at most (a rack railway); the
        // ground decides where it needs a bridge (more than 10 m of air under it) or a tunnel (more than 30 m of rock over it).
        // It is cut into the ground (CarveRail) where the rock over it is shallow.

        static readonly Vector3[] Rail =
        {
            new Vector3(4600, 92, -5400), new Vector3(5350, 155, -4300), new Vector3(5300, 265, -2600), new Vector3(4850, 375, -950),
            new Vector3(3800, 425, 300), new Vector3(2000, 380, 500), new Vector3(0, 340, 300), new Vector3(-2000, 400, 500),
            new Vector3(-3800, 470, 600), new Vector3(-5000, 560, 1100),
            new Vector3(-5458, 700, 1568), new Vector3(-4500, 870, 4200), new Vector3(-3542, 830, 6831), new Vector3(-2400, 840, 7300),
            new Vector3(-900, 820, 7150), new Vector3(250, 790, 6600),
        };
        const float RailGrade = 0.06f;

        /// <summary>The factory siding, where the line now begins: buffers beside the factory's halls, a straight 130 m south
        /// along their east side past the loading platform (AlpineTown), then a sweep east across the town's south street
        /// and round to the north-east, joining the line out of town SidingJoinsAt along its first leg on its own heading,
        /// so the line beyond is just as it was. On the town's floor all the way.</summary>
        static readonly Vector3[] Siding =
        {
            new Vector3(3925, 91, -4850), new Vector3(3925, 91, -4980), new Vector3(4040, 91, -5280), new Vector3(4400, 91, -5410),
        };
        const float SidingJoinsAt = 0.25f;

        /// <summary>The main line's Catmull-Rom curve on leg s (Rail[s] to Rail[s + 1]) at t, or its slope there.</summary>
        static Vector3 RailCurve(int s, float t, bool slope = false)
        {
            Vector3 p0 = Rail[Mathf.Max(0, s - 1)], p1 = Rail[s], p2 = Rail[s + 1], p3 = Rail[Mathf.Min(Rail.Length - 1, s + 2)];
            if (slope) return 0.5f * ((-p0 + p2) + 2 * (2 * p0 - 5 * p1 + 4 * p2 - p3) * t + 3 * (-p0 + 3 * p1 - 3 * p2 + p3) * t * t);
            return 0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t);
        }

        /// <summary>Where the siding meets the main line.</summary>
        static Vector3 SidingJoin => RailCurve(0, SidingJoinsAt);

        /// <summary>Where the railway always goes through the rock in a tunnel (a circle round each, m): a spur on the east climb,
        /// and the ridge between the High Pass and the head of the main valley. Elsewhere deep rock makes a tunnel too.</summary>
        static readonly (Vector2 c, float r)[] RailTunnels = { (V(5050, -1100), 600f), (V(-1750, 7250), 650f) };

        static bool InRailTunnel(Vector3 p) => RailTunnels.Any(t => Vector2.Distance(V(p.x, p.z), t.c) < t.r);

        enum State { Ground, Bridge, Tunnel }
        const float RailStep = 10f;
        const float BedDepth = 0.93f;              // from the rail top down to the ground or deck under the ballast

        /// <summary>The line every RailStep metres with its rail height: the designed heights along a smooth curve, kept to the grade,
        /// and across the main valley no more than 110 m over the floor, so its viaduct passes under the bombers.</summary>
        static List<Vector3> RailPath()
        {
            var path = RailLine();
            var y = path.Select(p => p.y).ToArray();
            float rise = RailGrade * RailStep;
            for (int k = 0; k < y.Length; k++)
                if (MainDistance(path[k].x, path[k].z, out float mainFloor) < 900f) y[k] = Mathf.Min(y[k], mainFloor + 110f);
            for (int pass = 0; pass < 3; pass++)
            {
                for (int k = 1; k < y.Length; k++) y[k] = Mathf.Clamp(y[k], y[k - 1] - rise, y[k - 1] + rise);
                for (int k = y.Length - 2; k >= 0; k--) y[k] = Mathf.Clamp(y[k], y[k + 1] - rise, y[k + 1] + rise);
            }
            // the cap again, then only ever lowering either side to meet it at the grade
            for (int k = 0; k < y.Length; k++)
                if (MainDistance(path[k].x, path[k].z, out float mainFloor) < 900f) y[k] = Mathf.Min(y[k], mainFloor + 110f);
            for (int k = 1; k < y.Length; k++) y[k] = Mathf.Min(y[k], y[k - 1] + rise);
            for (int k = y.Length - 2; k >= 0; k--) y[k] = Mathf.Min(y[k], y[k + 1] + rise);
            for (int k = 0; k < path.Count; k++) path[k] = new Vector3(path[k].x, y[k], path[k].z);
            return path;
        }

        /// <summary>The railway's control points as a smooth curve, evenly every RailStep metres along the ground: the factory
        /// siding first, then the main line from where the siding joins it.</summary>
        static List<Vector3> RailLine()
        {
            var dense = new List<Vector3>();
            // the siding: a Hermite curve through its points, dead straight along the platform (its first leg), Catmull-Rom
            // after, and arriving on the main line's heading where it joins (each end's slope scaled to its leg, so no overshoot)
            var sp = Siding.Append(SidingJoin).ToArray();
            int n = sp.Length;
            float Leg(int i) => V(sp[i + 1].x - sp[i].x, sp[i + 1].z - sp[i].z).magnitude;
            var m = new Vector3[n];
            m[0] = sp[1] - sp[0];
            m[1] = m[0] * (Leg(1) / Leg(0));
            for (int i = 2; i + 1 < n; i++) m[i] = (sp[i + 1] - sp[i - 1]) / 2;
            Vector3 joinSlope = RailCurve(0, SidingJoinsAt, true);
            m[n - 1] = joinSlope * (Leg(n - 2) / V(joinSlope.x, joinSlope.z).magnitude);
            for (int i = 0; i + 1 < n; i++)
            {
                Vector3 m0 = i == 0 ? m[0] : m[i], m1 = i == 0 ? m[0] : m[i + 1];   // the first leg: both ends on its own line
                for (int k = 0; k < 200; k++)
                {
                    float t = k / 200f, t2 = t * t, t3 = t2 * t;
                    dense.Add((2 * t3 - 3 * t2 + 1) * sp[i] + (t3 - 2 * t2 + t) * m0 + (-2 * t3 + 3 * t2) * sp[i + 1] + (t3 - t2) * m1);
                }
            }
            for (int s = 0; s + 1 < Rail.Length; s++)
                for (int k = s == 0 ? Mathf.RoundToInt(SidingJoinsAt * 200) : 0; k < 200; k++) dense.Add(RailCurve(s, k / 200f));
            dense.Add(Rail[Rail.Length - 1]);
            var path = new List<Vector3> { dense[0] };
            float carry = 0;
            for (int k = 1; k < dense.Count; k++)
            {
                Vector3 a = dense[k - 1], b = dense[k];
                float seg = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                while (carry + seg >= RailStep)
                {
                    float u = (RailStep - carry) / seg;
                    a = Vector3.Lerp(a, b, u);
                    seg = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                    path.Add(a);
                    carry = 0;
                }
                carry += seg;
            }
            return path;
        }

        static State[] Classify(List<Vector3> rail, float[,] h)
        {
            var s = new State[rail.Count];
            for (int k = 0; k < rail.Count; k++)
            {
                float g = SampleArr(h, rail[k].x, rail[k].z);
                s[k] = g < rail[k].y - 10 ? State.Bridge : g > rail[k].y + 30 ? State.Tunnel : State.Ground;
            }
            // no runs shorter than 4 steps: they take their neighbours' state
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < s.Length;)
                {
                    int e = k;
                    while (e + 1 < s.Length && s[e + 1] == s[k]) e++;
                    if (e - k + 1 < 4 && k > 0) for (int q = k; q <= e; q++) s[q] = s[k - 1];
                    k = e + 1;
                }
            // bridges land on solid ground: two more steps at each end
            var b = (State[])s.Clone();
            for (int k = 0; k < s.Length; k++)
                if (s[k] == State.Bridge)
                    for (int q = Mathf.Max(0, k - 2); q <= Mathf.Min(s.Length - 1, k + 2); q++)
                        if (b[q] == State.Ground) b[q] = State.Bridge;
            return b;
        }

        static void Flatten(float[,] h, List<Vector3> rail, State[] states)
        {
            var weight = new float[Res, Res];
            var target = new float[Res, Res];
            int rc = Mathf.CeilToInt(60f / Cell) + 1;
            for (int k = 0; k < rail.Count; k++)
            {
                bool nearEnd = states[k] != State.Ground && ((k > 0 && states[k - 1] == State.Ground) || (k + 1 < states.Length && states[k + 1] == State.Ground));
                if (states[k] != State.Ground && !nearEnd) continue;
                Vector3 p = rail[k];
                int ci = Idx(p.x), cj = Idx(p.z);
                for (int j = Mathf.Max(0, cj - rc); j <= Mathf.Min(Res - 1, cj + rc); j++)
                    for (int i = Mathf.Max(0, ci - rc); i <= Mathf.Min(Res - 1, ci + rc); i++)
                    {
                        float dx = X(i) - p.x, dz = X(j) - p.z;
                        float w = 1 - Step(14f, 60f, Mathf.Sqrt(dx * dx + dz * dz));
                        if (w > weight[j, i]) { weight[j, i] = w; target[j, i] = p.y - BedDepth; }
                    }
            }
            for (int j = 0; j < Res; j++)
                for (int i = 0; i < Res; i++)
                    if (weight[j, i] > 0) h[j, i] = Mathf.Lerp(h[j, i], target[j, i], weight[j, i]);
        }

        static bool NearRail(List<Vector3> rail, float x, float z, float r)
        {
            for (int k = 0; k < rail.Count; k += 2)
            {
                float dx = rail[k].x - x, dz = rail[k].z - z;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        // ---------- the river ----------
        // Down the main valley from the north end of the pass into the lake by the village, out of its south end, and across
        // the farmland to the sea, meandering either side of the valley's line. Its surface is 7 m under the valley floor (under
        // the floor's little bumps), in a channel that widens from 28 m up the pass to 80 m at the coast.

        struct RiverPoint { public Vector2 p; public float surface, half; }

        static List<RiverPoint> river;

        static List<RiverPoint> River()
        {
            if (river != null) return river;
            river = new List<RiverPoint>();
            // the line from north to south: the main line's points in reverse, a smooth curve, every 10 m
            var ctrl = MainLine.Reverse().Take(MainLine.Length - 1).ToList();   // to the coast point; the sea does the rest
            ctrl.Add(V(0, -9000));
            var dense = new List<Vector2>();
            for (int s = 0; s + 1 < ctrl.Count; s++)
            {
                Vector2 p0 = ctrl[Mathf.Max(0, s - 1)], p1 = ctrl[s], p2 = ctrl[s + 1], p3 = ctrl[Mathf.Min(ctrl.Count - 1, s + 2)];
                int n = Mathf.CeilToInt(Vector2.Distance(p1, p2) / 10f);
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n;
                    dense.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t));
                }
            }
            dense.Add(ctrl[ctrl.Count - 1]);
            float along = 0;
            for (int k = 0; k < dense.Count; k++)
            {
                if (k > 0) along += Vector2.Distance(dense[k - 1], dense[k]);
                Vector2 dir = (dense[Mathf.Min(k + 1, dense.Count - 1)] - dense[Mathf.Max(k - 1, 0)]).normalized;
                Vector2 across = V(dir.y, -dir.x);
                float z = dense[k].y;
                float farm = Step(-2600f, -4200f, z);   // 1 on the farmland
                float meander = Mathf.Lerp(45f, 150f, farm) * Mathf.Sin(along / Mathf.Lerp(380f, 700f, farm));
                // straight into and out of the lake, easing in over 100 m (a sudden change jogged the line sideways by 36 m)
                float straight = Mathf.Max(Step(-3200f, -3100f, z) * Step(-2600f, -2700f, z), Step(-1000f, -900f, z) * Step(-400f, -500f, z));
                meander *= 1f - 0.8f * straight;
                river.Add(new RiverPoint
                {
                    p = dense[k] + across * meander,
                    surface = MainFloorAt(z) - 7f,
                    half = Mathf.Lerp(14f, Mathf.Lerp(26f, 40f, Mathf.InverseLerp(-3700f, -9000f, z)), farm),
                });
            }
            Debug.Log($"OODA: the river is {along / 1000f:F1} km from the north end of the pass to the sea.");
            return river;
        }

        /// <summary>Cut the river's channel (twice: once before the models go in, and again at the end): its bed 3 m under the surface, the banks rising 0.6 m a metre out to the ground beside it.</summary>
        static int LakeAt(float x, float z)
        {
            for (int l = 0; l < Lakes.Length; l++) if (LakeR(Lakes[l], x, z) < 1f) return l;
            return -1;
        }

        static void CarveRiver(float[,] h, bool[,] guard)
        {
            var dist = new float[Res, Res];
            var surf = new float[Res, Res];
            var half = new float[Res, Res];
            for (int j = 0; j < Res; j++) for (int i = 0; i < Res; i++) dist[j, i] = float.MaxValue;
            riverNear = new bool[Res, Res];
            var r = River();
            // the water sits under the ground actually there (the valley floors rise and fall a few tens of metres), 4 m under the
            // lowest of it across the channel, and never runs uphill on its way to the sea
            // and never under the lake it runs into next (a dip upstream mustn't drag it down below the lake's water)
            var floorAhead = new float[r.Count];
            float ahead = 0.3f;
            for (int k = r.Count - 1; k >= 0; k--) { int l = LakeAt(r[k].p.x, r[k].p.y); if (l >= 0) ahead = Lakes[l].level; floorAhead[k] = ahead; }
            float prev = float.MaxValue;
            for (int k = 0; k < r.Count; k++)
            {
                var rp = r[k];
                Vector2 dir = (r[Mathf.Min(k + 1, r.Count - 1)].p - r[Mathf.Max(k - 1, 0)].p).normalized, across = V(dir.y, -dir.x);
                float low = float.MaxValue;
                for (int a = -3; a <= 3; a++)
                {
                    Vector2 q = rp.p + across * (a / 3f) * (rp.half + 30f);
                    low = Mathf.Min(low, SampleArr(h, q.x, q.y));
                }
                int lake = LakeAt(rp.p.x, rp.p.y);
                if (lake >= 0) rp.surface = Lakes[lake].level;   // through a lake at its level, and on from there
                else rp.surface = Mathf.Max(floorAhead[k], Mathf.Min(rp.surface, low - 4f, prev));
                prev = rp.surface;
                r[k] = rp;
            }
            for (int k = 0; k < r.Count; k += 2)
            {
                var rp = r[k];
                float reach = rp.half + 80f;
                int ci = Idx(rp.p.x), cj = Idx(rp.p.y), rc = Mathf.CeilToInt(reach / Cell) + 1;
                for (int j = Mathf.Max(0, cj - rc); j <= Mathf.Min(Res - 1, cj + rc); j++)
                    for (int i = Mathf.Max(0, ci - rc); i <= Mathf.Min(Res - 1, ci + rc); i++)
                    {
                        float d = Vector2.Distance(V(X(i), X(j)), rp.p);
                        if (d < dist[j, i]) { dist[j, i] = d; surf[j, i] = rp.surface; half[j, i] = rp.half; }
                    }
            }
            for (int j = 0; j < Res; j++)
                for (int i = 0; i < Res; i++)
                {
                    float d = dist[j, i];
                    if (d == float.MaxValue) continue;
                    if (d < half[j, i] + 80f) guard[j, i] = true;
                    if (d < half[j, i] + 25f) riverNear[j, i] = true;
                    float target = d < half[j, i] ? surf[j, i] - 3f : surf[j, i] - 3f + (d - half[j, i]) * 0.6f;   // banks 3 m up to the water in 5 m, then on up
                    h[j, i] = Mathf.Min(h[j, i], target);
                }
        }

        // ---------- the town: the Town Strike's target, on the farmland ----------
        // A flat basin opened out of the fields east of the river, with the factory, streets of houses round it, and a runway
        // strip on its west side, its take-off end to the south so the fighters climb out north. The railway starts at the
        // factory's siding, beside its halls. Three radar sites stand on high ground round the island.

        public static readonly Vector2 TownCentre = V(3400, -5000);
        static readonly Vector2 TownRadii = V(1150, 1450);           // the flat basin, an ellipse
        public static readonly Vector2 FactoryAt = V(3800, -4950);
        public static readonly Vector2 RunwayStart = V(2600, -5700), RunwayEnd = V(2600, -4500);   // 1.2 km, take-off to the north
        const float TownFloor = 90f;
        /// <summary>Where to look for each radar site: the highest ground within RadarSearch of each that is no higher than RadarMaxY.</summary>
        static readonly Vector2[] RadarNear = { V(-5600, -3600), V(5200, 1200), V(-1700, 2700) };
        const float RadarSearch = 1800f, RadarMaxY = 2600f, RadarMinY = 300f;

        static float TownR(float x, float z)
        {
            float ex = (x - TownCentre.x) / TownRadii.x, ez = (z - TownCentre.y) / TownRadii.y;
            return Mathf.Sqrt(ex * ex + ez * ez);
        }

        /// <summary>In the town's basin or just round it: keep the balloons, the cable cars, the masts and the farmhouses out.</summary>
        static bool InTown(float x, float z) => TownR(x, z) < 1.25f;

        /// <summary>Open the basin: flat floor inside the ellipse, easing to the ground round it; and keep the mountain models out.</summary>
        static void CarveTown(float[,] h, bool[,] guard)
        {
            for (int j = 0; j < Res; j++)
                for (int i = 0; i < Res; i++)
                {
                    float r = TownR(X(i), X(j));
                    if (r < 1.6f) guard[j, i] = true;
                    if (r >= 1.5f) continue;
                    float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1f, 1.5f, r));
                    h[j, i] = Mathf.Lerp(TownFloor, h[j, i], t);   // level both ways: low ground round it is raised to the floor too
                }
        }

        // ---------- the land's shape ----------

        static float Ridged(float x, float z)
        {
            // warp the domain so the ridges wander, then a ridged multifractal: sharp crests, weighted by the octave below
            float wx = x + 1100f * (Mathf.PerlinNoise(x * 0.00011f + 3.1f, z * 0.00011f + 7.3f) - 0.5f) * 2f;
            float wz = z + 1100f * (Mathf.PerlinNoise(x * 0.00011f + 11.7f, z * 0.00011f + 1.9f) - 0.5f) * 2f;
            float sum = 0, amp = 1, freq = 1f / 4200f, norm = 0, weight = 1;
            for (int o = 0; o < 6; o++)
            {
                float n = 1 - Mathf.Abs(2 * Mathf.PerlinNoise(wx * freq + 17.3f * o + 5.2f, wz * freq + 9.1f * o + 3.4f) - 1);
                n *= n;
                sum += n * amp * weight;
                norm += amp;
                weight = Mathf.Clamp01(n * 1.8f);
                amp *= 0.5f;
                freq *= 2.03f;
            }
            return sum / norm;
        }

        /// <summary>Smooth geological terracing: turns smooth slopes into crisp Ghibli limestone/granite rock benches
        /// spaced every stepM metres (flatness 0 = smooth, 1 = full stair-step) while keeping crests sharp.</summary>
        static float Terrace(float h, float stepM, float flatness)
        {
            float q = h / stepM;
            float f = q - Mathf.Floor(q);
            // smooth shelf in the middle of each stratum, steeper cliff riser between shelves
            float shelf = f + (Mathf.Sin(f * Mathf.PI * 2f) / (Mathf.PI * 2f)) * flatness;
            return (Mathf.Floor(q) + shelf) * stepM;
        }

        /// <summary>Polynomial smooth minimum: blends valley rims and canyon junctions organically with radius k (m).</summary>
        static float SmoothMin(float a, float b, float k)
        {
            if (k <= 1e-3f) return Mathf.Min(a, b);
            float t = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, t) - k * t * (1f - t);
        }

        /// <summary>Polynomial smooth maximum: raises landmarks and ridges with natural flared talus aprons.</summary>
        static float SmoothMax(float a, float b, float k) => -SmoothMin(-a, -b, k);

        /// <summary>The ground before the valleys and curated skyline spires: rolling coastal headlands and pastoral
        /// plains in the south, soaring terraced alpine massifs in the middle (up to ~2.9 km), and dramatic glaciated
        /// skyline ridges in the north (up to ~3.75 km) with erosion spurs and crisp multi-tier cliff benches.</summary>
        static float Mountains(float x, float z)
        {
            float massif = Mathf.Lerp(0.78f, 1.24f, Mathf.PerlinNoise(x / 7800f + 41.1f, z / 7800f + 13.7f));
            float r = Mathf.InverseLerp(0.11f, 0.93f, Ridged(x, z));
            // secondary erosion spurs / gullies carved along the flanks so cliffs catch sculpted light and shadow
            float spurs = Mathf.InverseLerp(0.16f, 0.91f, Ridged(x * 2.15f + 1350f, z * 2.15f - 920f));
            float flank = 4f * r * (1f - r);

            // middle zone: soaring multi-tier alpine ridges with dramatic mid-altitude cliff benches
            float midRaw = 260f + 2550f * massif * Mathf.Pow(r, 1.42f) + 250f * massif * flank * spurs;
            float midBench = Terrace(midRaw, 260f, 0.62f);
            float mid = Mathf.Lerp(midRaw, midBench, Step(500f, 1100f, midRaw) * (1f - Step(1950f, 2550f, midRaw)) * 0.58f);
            mid = Mathf.Min(2900f, mid);

            // north zone: towering glaciated massifs & high canyon rims (curated spires crown the tallest crests)
            float northRaw = 400f + 3150f * massif * Mathf.Pow(r, 1.24f) + 330f * massif * flank * spurs;
            float northBench = Terrace(northRaw, 300f, 0.56f);
            float north = Mathf.Lerp(northRaw, northBench, Step(650f, 1350f, northRaw) * (1f - Step(2500f, 3250f, northRaw)) * 0.50f);
            north = Mathf.Min(3750f, north);

            // south farmland & coastal headlands: painterly pastoral swells rising to scenic coastal bluffs on flanks
            float swell = Mathf.PerlinNoise(x / 3200f + 71.3f, z / 3200f + 2.9f);
            float farm = 28f + 195f * swell * swell + 55f * Mathf.PerlinNoise(x / 920f + 5.5f, z / 920f + 61.2f) + 320f * Mathf.Pow(r, 2.5f);
            float s = SouthOf(x, z), n = NorthOf(x, z);
            float raw = Mathf.Lerp(Mathf.Lerp(mid, farm, s), north, n);

            // Organic eastern mountain-to-foothill descent: curves diagonally so eastern peaks step down naturally
            // into rolling conifer foothills well before the Eastland blend band (eliminates the old straight vertical wall at x = 10 km!)
            float eastLine = x + 1650f * (Mathf.PerlinNoise(x / 4200f + 7.2f, z / 4200f + 19.4f) - 0.5f)
                               + 650f * (Mathf.PerlinNoise(x / 1800f + 23.1f, z / 1800f + 5.8f) - 0.5f)
                               - 0.22f * (z - 2500f);   // mountain range reaches further east in the snowy NE, recedes sooner in the SE
            // (north of the farmland the range runs on east instead, into the Front Range behind the city: Eastland.FrontRangeWeight)
            float eastFoothill = Step(4900f, 8750f, eastLine) * (1f - Step(300f, 2200f, z));
            if (eastFoothill > 0f)
            {
                float foothillTarget = 88f + 245f * Mathf.Pow(r, 1.35f) + 75f * swell;
                raw = Mathf.Lerp(raw, Mathf.Min(raw, foothillTarget), eastFoothill);
            }
            return raw;
        }

        static Vector2 Catmull2(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        /// <summary>
        /// Sculpts jagged multi-arête alpine massifs, ridge fins, twin buttresses, canyon spurs, and coastal headlands
        /// directly into the base heightfield BEFORE valley carving so every corridor, terrace, and forest slope
        /// wraps around them with 100% continuous natural geology (zero vertical guard-slices or smooth cones).
        /// </summary>
        static void SculptMassifs(float[,] h)
        {
            void RaiseCrag(float cx, float cz, float rx, float rz, float yawDeg, float peakH, float flatTop, float blendK)
            {
                float rad = Mathf.Max(rx, rz) * 1.55f;
                int ci = Idx(cx), cj = Idx(cz), rc = Mathf.CeilToInt(rad / Cell) + 1;
                float ang = yawDeg * Mathf.Deg2Rad, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                for (int j = Mathf.Max(0, cj - rc); j <= Mathf.Min(Res - 1, cj + rc); j++)
                    for (int i = Mathf.Max(0, ci - rc); i <= Mathf.Min(Res - 1, ci + rc); i++)
                    {
                        float dx = X(i) - cx, dz = X(j) - cz;
                        float u = (dx * cs + dz * sn) / rx, v = (-dx * sn + dz * cs) / rz;
                        float a = Mathf.Atan2(v, u);
                        // Multi-arête alpine silhouette: asymmetrical rocky ridges radiating from the crest
                        float arete = 1f
                            + 0.22f * Mathf.Sin(3f * a + yawDeg * 0.13f)
                            + 0.13f * Mathf.Cos(5f * a - yawDeg * 0.09f)
                            + 0.07f * Mathf.Sin(7f * a + 1.4f);
                        float wob = 0.16f * (Mathf.PerlinNoise(X(i) * 0.0016f + cx * 0.001f, X(j) * 0.0016f + cz * 0.001f) - 0.5f);
                        float r = Mathf.Sqrt(u * u + v * v) / arete + wob;
                        if (r >= 1.28f) continue;
                        // Concave talus skirt fading smoothly into valley foothills while keeping a dramatic rocky peak
                        float prof = flatTop > 0f
                            ? Mathf.Pow(Mathf.Clamp01(1f - Step(flatTop, 1.24f, r)), 1.35f)
                            : Mathf.Pow(Mathf.Clamp01(1f - r / 1.26f), 1.85f);
                        float rLo = Ridged(X(i) * 1.25f + cx * 0.17f, X(j) * 1.25f - cz * 0.13f);
                        float rHi = Ridged(X(i) * 3.1f - 410f, X(j) * 3.1f + 290f);
                        float crag = 0.66f + 0.36f * rLo + 0.18f * rHi;
                        float target = peakH * prof * (flatTop > 0f ? Mathf.Lerp(0.92f + 0.08f * rHi, crag, Step(flatTop, 0.95f, r)) : crag);
                        target = Mathf.Lerp(target, Terrace(target, 165f, 0.58f), 0.42f);
                        h[j, i] = SmoothMax(h[j, i], target, blendK);
                    }
            }

            // 1. The volcano (Island.VolcanoM): the Alps' highest peak, a 4,600 m stratovolcano between High Pass & Main Pass,
            // its crater smoking and its lava running down the south-south-east face (Fx/IslandDress.Coast)
            {
                float vr = (float)Island.VolcanoRadiusM * 1.25f;
                int ci = Idx((float)Island.VolcanoX), cj = Idx((float)Island.VolcanoZ), rc = Mathf.CeilToInt(vr / Cell) + 1;
                for (int j = Mathf.Max(0, cj - rc); j <= Mathf.Min(Res - 1, cj + rc); j++)
                    for (int i = Mathf.Max(0, ci - rc); i <= Mathf.Min(Res - 1, ci + rc); i++)
                    {
                        float cone = (float)Island.VolcanoM(X(i), X(j));
                        if (cone > 0f) h[j, i] = SmoothMax(h[j, i], cone, 120f);
                    }
            }

            // 2. Sunlit Ridge Fin: sculpted craggy limestone ridge splitting the eastern basin into twin channels
            RaiseCrag(3150f, 1350f, 1700f, 1100f, 58f, 1560f, 0f, 135f);

            // 3. Chalet Twin Buttresses: craggy stepped shoulders framing the north jaws of Chalet Lake & railway viaduct
            RaiseCrag(-1850f, -850f, 1450f, 1150f, -24f, 1480f, 0f, 140f);
            RaiseCrag(1900f, -700f, 1450f, 1150f, 28f, 1480f, 0f, 140f);

            // 4. Sculpted Alpine Spurs: craggy faceted shoulders framing Peak Maze & High Pass (natural slopes, no smooth cones)
            RaiseCrag(5750f, 6550f, 1650f, 1200f, -35f, 2750f, 0f, 145f);   // Peak Maze NE massif shoulder
            RaiseCrag(2450f, 6450f, 1600f, 1200f, 30f, 2850f, 0f, 145f);    // Peak Maze NW ridge
            RaiseCrag(-6350f, 3850f, 1650f, 1250f, 25f, 2550f, 0f, 145f);   // High Pass W bastion

            // 5. Southern Headland Bluffs: rolling coastal promontories framing the pastoral south & bay mouths
            RaiseCrag(-5450f, -6350f, 1750f, 1150f, -15f, 460f, 0.16f, 95f);
            RaiseCrag(6950f, -6550f, 1700f, 1100f, 18f, 430f, 0.15f, 95f);
        }

        /// <summary>
        /// Sculpts the two local precision landmarks that sit inside or right beside carved corridors after MakeValleys:
        /// Adlerhorst Castle's eagle's-nest crag (strictly highest within 300 m) and the Emerald Steppe Rocky Tor
        /// (a craggy terraced limestone outcrop in the wide western meadow to whip around in 3D dogfights).
        /// </summary>
        static void SculptLocalLandmarks(float[,] h)
        {
            // 1. Adlerhorst Eagle's-Nest Crag: jagged 3-arête pinnacle at Castle.X/Z (strictly highest within 300 m)
            {
                float cx = (float)Castle.X, cz = (float)Castle.Z;
                float peak = 1860f;
                int ci = Idx(cx), cj = Idx(cz), rc = Mathf.CeilToInt(780f / Cell) + 1;
                for (int j = Mathf.Max(0, cj - rc); j <= Mathf.Min(Res - 1, cj + rc); j++)
                    for (int i = Mathf.Max(0, ci - rc); i <= Mathf.Min(Res - 1, ci + rc); i++)
                    {
                        float dx = X(i) - cx, dz = X(j) - cz;
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d > 780f) continue;
                        float a = Mathf.Atan2(dz, dx);
                        float arete = 1f + 0.16f * Mathf.Sin(3f * a + 0.7f) + 0.09f * Mathf.Sin(5f * a - 1.1f);
                        float effD = d / arete;
                        float cone = peak - effD * 0.56f;
                        if (d < 340f) h[j, i] = Mathf.Min(h[j, i], peak - d * 0.52f);
                        h[j, i] = SmoothMax(h[j, i], peak - effD * 0.92f, 35f);
                        if (d < 320f) h[j, i] = Mathf.Min(h[j, i], cone);
                    }
            }

            // 2. Emerald Steppe Rocky Tor: organic terraced rocky outcrop rising out of the western meadow with concave forested skirts
            {
                const float cx = -6650f, cz = -580f, rx = 860f, rz = 700f, peakH = 660f, yawDeg = -22f;
                float rad = rx * 1.45f;
                int ci = Idx(cx), cj = Idx(cz), rc = Mathf.CeilToInt(rad / Cell) + 1;
                float ang = yawDeg * Mathf.Deg2Rad, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                for (int j = Mathf.Max(0, cj - rc); j <= Mathf.Min(Res - 1, cj + rc); j++)
                    for (int i = Mathf.Max(0, ci - rc); i <= Mathf.Min(Res - 1, ci + rc); i++)
                    {
                        float dx = X(i) - cx, dz = X(j) - cz;
                        float u = (dx * cs + dz * sn) / rx, v = (-dx * sn + dz * cs) / rz;
                        float a = Mathf.Atan2(v, u);
                        float arete = 1f + 0.24f * Mathf.Sin(3f * a + 0.9f) + 0.14f * Mathf.Cos(5f * a - 0.6f);
                        float wob = 0.14f * (Mathf.PerlinNoise(X(i) * 0.0022f + 17f, X(j) * 0.0022f + 31f) - 0.5f);
                        float r = Mathf.Sqrt(u * u + v * v) / arete + wob;
                        if (r >= 1.20f) continue;
                        float prof = Mathf.Pow(Mathf.Clamp01(1f - r / 1.18f), 1.65f);
                        float crag = 0.72f + 0.34f * Ridged(X(i) * 1.8f + 120f, X(j) * 1.8f - 80f) + 0.14f * Ridged(X(i) * 4.0f, X(j) * 4.0f);
                        float target = peakH * prof * crag;
                        target = Mathf.Lerp(target, Terrace(target, 115f, 0.55f), 0.45f);
                        h[j, i] = SmoothMax(h[j, i], target, 75f);
                    }
            }
        }

        static float[,] Heights(List<Vector3> rail)
        {
            var h = new float[Res, Res];
            for (int j = 0; j < Res; j++)
                for (int i = 0; i < Res; i++)
                    h[j, i] = Mountains(X(i), X(j));

            // Sculpt major craggy massifs BEFORE valley carving so every valley blends seamlessly around them!
            SculptMassifs(h);

            var dist = new float[Res, Res];
            var floor = new float[Res, Res];
            var vHalf = new float[Res, Res];
            var vWall = new float[Res, Res];
            var guard = new bool[Res, Res];         // in or beside a valley: curated spires must stay clear here
            foreach (var v in MakeValleys())
            {
                for (int j = 0; j < Res; j++) for (int i = 0; i < Res; i++) dist[j, i] = float.MaxValue;
                float maxHalf = v.halfFloors != null ? v.halfFloors.Max() : v.halfFloor;
                float maxWall = v.walls != null ? v.walls.Max() : v.wall;
                float maxReach = maxHalf + maxWall;
                float shoulder = v.minWall > 0 ? 800f : 0f;    // how far past the wall the raised land eases back down
                int rc = Mathf.CeilToInt((maxReach + shoulder) / Cell) + 1;
                float step = v.gorge ? 15f : 35f;
                int np = v.pts.Length;
                for (int s = 0; s + 1 < np; s++)
                {
                    Vector2 p0 = v.pts[Mathf.Max(0, s - 1)], p1 = v.pts[s], p2 = v.pts[s + 1], p3 = v.pts[Mathf.Min(np - 1, s + 2)];
                    float hf1 = v.halfFloors != null ? v.halfFloors[s] : v.halfFloor;
                    float hf2 = v.halfFloors != null ? v.halfFloors[s + 1] : v.halfFloor;
                    float wl1 = v.walls != null ? v.walls[s] : v.wall;
                    float wl2 = v.walls != null ? v.walls[s + 1] : v.wall;
                    int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(p1, p2) / step));
                    for (int k = 0; k <= n; k++)
                    {
                        float u = k / (float)n;
                        Vector2 p = v.smoothSpline && np >= 3 ? Catmull2(p0, p1, p2, p3, u) : Vector2.Lerp(p1, p2, u);
                        float f = Mathf.Lerp(v.floor[s], v.floor[s + 1], u);
                        float hf = Mathf.Lerp(hf1, hf2, u);
                        float wl = Mathf.Lerp(wl1, wl2, u);
                        int ci = Idx(p.x), cj = Idx(p.y);
                        for (int jj = Mathf.Max(0, cj - rc); jj <= Mathf.Min(Res - 1, cj + rc); jj++)
                            for (int ii = Mathf.Max(0, ci - rc); ii <= Mathf.Min(Res - 1, ci + rc); ii++)
                            {
                                float dx = X(ii) - p.x, dz = X(jj) - p.y;
                                float d = dx * dx + dz * dz;
                                if (d < dist[jj, ii]) { dist[jj, ii] = d; floor[jj, ii] = f; vHalf[jj, ii] = hf; vWall[jj, ii] = wl; }
                            }
                    }
                }
                for (int j = 0; j < Res; j++)
                    for (int i = 0; i < Res; i++)
                    {
                        if (dist[j, i] == float.MaxValue) continue;
                        float d = Mathf.Sqrt(dist[j, i]);
                        float hf = vHalf[j, i], wl = vWall[j, i], reach = hf + wl;
                        if (d < (v.guard > 0 ? v.guard : reach + ValleyGuard)) guard[j, i] = true;
                        if (d >= reach + shoulder) continue;
                        if (v.minWall > 0)
                            h[j, i] = SmoothMax(h[j, i], floor[j, i] + v.minWall * (0.85f + 0.72f * Ridged(X(i) * 1.6f + 900, X(j) * 1.6f)) * (1 - Step(reach, reach + shoulder, d)), 45f);
                        if (d >= reach) continue;
                        // Two-octave organic glacial edge warp (wide flowing spurs & embayments — zero ruler-straight edges!)
                        float wobLo = Mathf.PerlinNoise(X(i) * 0.00065f + 13.7f, X(j) * 0.00065f + 29.1f) - 0.5f;
                        float wobHi = Mathf.PerlinNoise(X(i) * 0.0018f + 21.3f, X(j) * 0.0018f + 7.9f) - 0.5f;
                        float wobAmp = v.gorge ? 65f : Mathf.Min(260f, wl * 0.25f);
                        float wallWobble = wobAmp * (1.35f * wobLo + 0.65f * wobHi);
                        float t = Mathf.Clamp01((d + wallWobble - hf) / Mathf.Max(20f, wl));
                        float shape = v.gorge ? Mathf.Pow(t, 0.58f) : t * t * (3 - 2 * t);
                        if (!v.gorge && t > 0.08f && t < 0.92f)
                        {
                            // dramatic two-tier cliff bench shelf on terraced canyon/amphitheatre walls (gives unmistakable 3D verticality!)
                            float benchAmp = v.tiered ? 0.62f : 0.28f;
                            float bench = Mathf.Sin(t * Mathf.PI * 4f) / (Mathf.PI * 8.2f);
                            shape = Mathf.Clamp01(shape + bench * benchAmp);
                        }
                        float bump = v.bumps * 2f * (Mathf.PerlinNoise(X(i) * 0.002f + 5, X(j) * 0.002f + 9) - 0.5f);
                        if (v.bumps > 20f) bump += v.bumps * (Mathf.PerlinNoise(X(i) * 0.0007f + 15, X(j) * 0.0007f + 3) - 0.5f);
                        float f = floor[j, i] + bump;
                        float carved = f + (h[j, i] - f) * shape;
                        // SmoothMin blends valley walls & junctions seamlessly while clamping floor dip so lakes/rivers keep exact height!
                        float blended = SmoothMin(h[j, i], carved, v.blendK);
                        float floorCap = Mathf.Min(h[j, i], f) - 4f;
                        h[j, i] = Mathf.Max(floorCap, blended);
                    }
            }

            CarveTown(h, guard);
            CarveRiver(h, guard);
            GuardArenas(guard);
            SculptLocalLandmarks(h);
            PlaceMountains(h, guard, rail);
            CarveRail(h, rail);

            // a lake sits a little under its lowest shore, so the water never stands above the ground round it
            for (int k = 0; k < Lakes.Length; k++)
            {
                float shore = float.MaxValue;
                for (int a = 0; a < 64; a++)
                {
                    float t = a * Mathf.PI / 32;
                    var q = LakePoint(Lakes[k], t, 1.15f);
                    shore = Mathf.Min(shore, SampleArr(h, q.x, q.y));
                }
                Lakes[k].level = Mathf.Min(Lakes[k].level, shore - 3f);
            }

            foreach (var l in Lakes)
                for (int j = 0; j < Res; j++)
                    for (int i = 0; i < Res; i++)
                    {
                        if (Mathf.Abs(X(i) - l.c.x) > l.r.x * 2.8f || Mathf.Abs(X(j) - l.c.y) > l.r.y * 2.8f) continue;
                        float r = LakeR(l, X(i), X(j));
                        if (r > 2.3f) continue;
                        // shelving lake bed inside r < 1, and a broad natural glacial shore easing gently out to r = 2.3 (prevents vertical sinkhole cliffs around alpine tarns)
                        if (r < 1f)
                            h[j, i] = Mathf.Min(h[j, i], l.level - 22f * (1f - r * r));
                        else
                        {
                            float u = Mathf.InverseLerp(1f, 2.3f, r);
                            float gentleShore = l.level + (r - 1f) * 48f;
                            float blend = u * u * (3f - 2f * u);
                            float eased = Mathf.Lerp(gentleShore, h[j, i], blend);
                            h[j, i] = Mathf.Min(h[j, i], eased);
                        }
                    }

            // the island: down to the sea floor past its coast (Ooda.Turn.Core.Island: the outline, its bays). Round the edges
            // the ground eases into the lands outside (Ooda.Turn.Core.Eastland: the east lands' plain, city and desert, and to
            // the north, south and west the sea and its islets) over the last 1.6 km, so the two meet at every edge without
            // a step; and the pads (the towns, the airfields) are levelled last, as they are out there
            for (int j = 0; j < Res; j++)
                for (int i = 0; i < Res; i++)
                {
                    float x = X(i), z = X(j);
                    float e = (float)Island.MainSea(Island.MainCoastM(x, z));
                    h[j, i] = Mathf.Lerp(h[j, i], Base + 20f, e);
                    float off = (float)Island.OffshoreM(x, z);
                    if (off > h[j, i]) h[j, i] = off;
                    float edge = Step(EastFrom, EastTo, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)));
                    if (edge > 0) h[j, i] = Mathf.Lerp(h[j, i], (float)Eastland.Raw(x, z), edge);
                    h[j, i] = (float)Island.WithPads(x, z, h[j, i]);
                }
            // and the river again, now the lakes, the railway's cuttings and the coast are in: its water settles under the ground
            // as it is now, so it shows all the way down
            CarveRiver(h, guard);
            return h;
        }

        /// <summary>Keep the mountain models down along each arena's start line, out to its half width either side.</summary>
        static void GuardArenas(bool[,] guard)
        {
            foreach (var a in Arenas.All)
            {
                Vector2 p0 = ArenaAt(a, -(float)a.halfLengthM), p1 = ArenaAt(a, (float)a.halfLengthM);
                float w = (float)a.halfWidthM;
                for (int j = 0; j < Res; j++)
                    for (int i = 0; i < Res; i++)
                        if (SegDist2(V(X(i), X(j)), p0, p1) < w) guard[j, i] = true;
            }
        }

        static float SegDist2(Vector2 q, Vector2 a, Vector2 b)
        {
            float u = Mathf.Clamp01(Vector2.Dot(q - a, b - a) / (b - a).sqrMagnitude);
            return Vector2.Distance(q, Vector2.Lerp(a, b, u));
        }

        static float X(int i) => -Size / 2 + i * Cell;
        static int Idx(float x) => Mathf.Clamp(Mathf.RoundToInt((x + Size / 2) / Cell), 0, Res - 1);

        static float SampleArr(float[,] h, float x, float z)
        {
            float fx = Mathf.Clamp((x + Size / 2) / Cell, 0, Res - 1.001f), fz = Mathf.Clamp((z + Size / 2) / Cell, 0, Res - 1.001f);
            int i = (int)fx, j = (int)fz;
            float u = fx - i, w = fz - j;
            return Mathf.Lerp(Mathf.Lerp(h[j, i], h[j, i + 1], u), Mathf.Lerp(h[j + 1, i], h[j + 1, i + 1], u), w);
        }

        static float Step(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        static float Slope(float[,] h, float x, float z)
        {
            float d = Cell;
            float gx = (SampleArr(h, x + d, z) - SampleArr(h, x - d, z)) / (2 * d);
            float gz = (SampleArr(h, x, z + d) - SampleArr(h, x, z - d)) / (2 * d);
            return Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
        }

        static float Rand(System.Random rnd, float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        // ---------- along the main valley ----------

        /// <summary>How far it is along the main valley's line from its south end to its point upTo (to its north end by default), metres on the map.</summary>
        static float MainLength(int upTo = -1)
        {
            int last = upTo < 0 ? MainLine.Length - 1 : Mathf.Min(upTo, MainLine.Length - 1);
            float total = 0;
            for (int s = 0; s < last; s++) total += Vector2.Distance(MainLine[s], MainLine[s + 1]);
            return total;
        }

        /// <summary>The point dist metres along the main valley's line from its south end, and the line's direction there.</summary>
        static Vector2 AlongMain(float dist, out Vector2 dir)
        {
            for (int s = 0; s + 1 < MainLine.Length; s++)
            {
                float len = Vector2.Distance(MainLine[s], MainLine[s + 1]);
                dir = (MainLine[s + 1] - MainLine[s]).normalized;
                if (dist <= len || s + 2 == MainLine.Length) return Vector2.Lerp(MainLine[s], MainLine[s + 1], Mathf.Clamp01(dist / len));
                dist -= len;
            }
            dir = V(0, 1);
            return MainLine[0];
        }

        /// <summary>How far a point is from the escort route on the map, and the route's height at the nearest point.</summary>
        static float RouteGap(Vector3 p, out float routeY)
        {
            float best = float.MaxValue;
            routeY = 0;
            var q = V(p.x, p.z);
            for (int i = 0; i + 1 < EscortRoute.Length; i++)
            {
                Vector3 a = EscortRoute[i], b = EscortRoute[i + 1];
                Vector2 a2 = V(a.x, a.z), b2 = V(b.x, b.z);
                float u = Mathf.Clamp01(Vector2.Dot(q - a2, b2 - a2) / (b2 - a2).sqrMagnitude);
                float d = Vector2.Distance(q, Vector2.Lerp(a2, b2, u));
                if (d < best) { best = d; routeY = Mathf.Lerp(a.y, b.y, u); }
            }
            return best;
        }
    }
}
