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
    /// The land itself is the horseshoe's (Ooda.Turn.Core.Horseshoe: one function for the whole island), and this terrain is
    /// its green west arm and most of the volcano. From south to north: farmland with the factory town and its runway; the
    /// skyscraper city under the peaks, the lagoon on its other side; then the high valley, with the lake, the village and
    /// its church, the river coming down the headwall, and the snowy range round it. On top of that land this file puts what
    /// people have made: the town's level ground, the railway (up the city's waterfront on a long viaduct, over the high
    /// valley on another, and through the mountains), the rock models, and the bombers' route (up the lagoon past the city
    /// and over the lake). Past x 10 km the east lands (Ooda.Turn.Core.Eastland) carry the same land on.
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

        /// <summary>How much of the north (the high valley and its snowy peaks) a point is in, 0 to 1.</summary>
        static float NorthOf(float x, float z) => Step(2200f, 5600f, z + Wander(x, z));
        /// <summary>How much of the south (the farmland) a point is in, 0 to 1.</summary>
        static float SouthOf(float x, float z) => 1 - Step(-7000f, -5400f, z + 0.5f * Wander(x, z));
        static float Wander(float x, float z) => 2400f * (Mathf.PerlinNoise(x / 5400f + 31.7f, z / 5400f + 8.3f) - 0.5f)
            + 750f * (Mathf.PerlinNoise(x / 2100f + 12.4f, z / 2100f + 19.8f) - 0.5f);

        // ---------- the bombers' way ----------
        // In from the sea and up the lagoon, the city's towers along the left wing, round behind the city over the river's
        // rapids, then up the narrow valley: over the lake and the village and up the headwall into the snow. It turns 25
        // degrees at most at each point.

        /// <summary>The route's points from the sea (0) north; from NarrowFrom on it is the narrow valley.</summary>
        static readonly Vector2[] MainLine =
        {
            V(5600, -12000), V(5300, -10300), V(4800, -8500), V(4100, -6600), V(3400, -4700), V(2700, -2700), V(1900, -800), V(500, 1100),
            V(-900, 2700), V(-1600, 4200), V(-1800, 5700), V(-1650, 6600), V(-1150, 7500),
        };
        /// <summary>How high the bombers fly at each point (m over the sea): over the towers' tops behind the city, then climbing with the valley.</summary>
        static readonly float[] MainFlyAt = { 340, 340, 340, 340, 360, 420, 520, 640, 700, 720, 800, 950, 1120 };
        const int NarrowFrom = 8;

        static readonly float[] FloorZ = { -9300, 2600, 3600, 5900, 6900, 7900 };
        static readonly float[] FloorY = { 0, 3, 45, 62, 480, 780 };

        /// <summary>The floor under the route at a point on its line: the lagoon, the lake at 45 m, the village's meadow, then up the headwall.</summary>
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

        // The old single fight spot: now the Chalet Lake arena (the dogfight picks from all of them, Arenas.All).
        public static readonly Vector3 FightCentre = new Vector3((float)Arenas.All[2].x, 0, (float)Arenas.All[2].z);
        public static readonly float FightAltFt = (float)Arenas.All[2].altFt;
        /// <summary>Free flight starts over the lagoon, heading north with the city on the left and the volcano ahead.</summary>
        public static readonly Vector3 FreeFlightSpawn = new Vector3(3600, 620f, -5200f);

        /// <summary>The bombers' way (x east, height, z north; the first point is the start).</summary>
        public static readonly Vector3[] EscortRoute = Enumerable.Range(1, MainLine.Length - 1).Select(k => new Vector3(MainLine[k].x, MainFlyAt[k], MainLine[k].y)).ToArray();

        /// <summary>How far along the escort route (from its start at the coast) the narrow valley begins, m: where the Valley Run starts.</summary>
        public static readonly float ValleyRunStartM = Enumerable.Range(1, NarrowFrom - 1).Sum(i => Vector2.Distance(MainLine[i], MainLine[i + 1])) + 300f;

        /// <summary>Flak along the route: on the lagoon's islet and shores, behind the city, and up the valley (none by the village).</summary>
        public static readonly Vector3[] FlakSites = new[]
        {
            V(6000, -6800), V(1750, -5750), V(1350, 1750), V(700, 2300), V(-350, 2900), V(-800, 3500), V(-2350, 6250), V(-1350, 7150),
        }.Select(p => new Vector3(p.x, MainFloorAt(p.y), p.y)).ToArray();

        // ---------- the arenas ----------

        static Vector2 ArenaDir(Arena a) => V(Mathf.Sin((float)a.axisDeg * Mathf.Deg2Rad), Mathf.Cos((float)a.axisDeg * Mathf.Deg2Rad));
        static Vector2 ArenaAt(Arena a, float along) => V((float)a.x, (float)a.z) + ArenaDir(a) * along;
        static Arena PeakMaze => Arenas.All[0];
        static Arena HighPass => Arenas.All[1];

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
            // long and thin up the valley, the village at its north end
            new Lake { name = "Chalet lake", c = V((float)Horseshoe.LakeX, (float)Horseshoe.LakeZ), r = V((float)Horseshoe.LakeRx, (float)Horseshoe.LakeRz), level = (float)Horseshoe.LakeM },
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
        // From the factory's siding in the town (Siding, below) east to the lagoon and up the city's whole waterfront on a stone
        // viaduct standing in the shallows, in behind the city, up the valley's east side, across it on the high viaduct just
        // north of the village (low enough to pass under the bombers), and back south along the west side to
        // a halt high over the lake. Its heights are set here and kept to a 6 % grade at most (a rack railway); the ground
        // decides where it needs a bridge (more than 10 m of air under it) or a tunnel (more than 30 m of rock over it).
        // It is cut into the ground (CarveRail) where the rock over it is shallow.

        static readonly Vector3[] Rail =
        {
            new Vector3(FactoryAt.x + 800, 23, FactoryAt.y - 450), new Vector3(FactoryAt.x + 1200, 24, FactoryAt.y + 550), new Vector3(300, 30, -8250),
            new Vector3(1700, 36, -8450), new Vector3(2800, 38, -7600), new Vector3(2950, 38, -6300), new Vector3(2500, 36, -4900), new Vector3(2250, 34, -3400),
            new Vector3(2150, 34, -1600), new Vector3(2050, 40, 200), new Vector3(1500, 80, 1700), new Vector3(700, 135, 2900), new Vector3(-100, 180, 4000),
            new Vector3(-550, 205, 5000), new Vector3(-1000, 215, 5850), new Vector3(-1750, 222, 6100), new Vector3(-2400, 232, 5800), new Vector3(-2620, 258, 5000),
            new Vector3(-2640, 285, 4200), new Vector3(-2560, 292, 3350),
        };
        const float RailGrade = 0.06f;

        /// <summary>The factory siding, where the line now begins: buffers beside the factory's halls, a straight 130 m south
        /// along their east side past the loading platform (AlpineTown), then a sweep east across the town's south street
        /// and round to the north-east, joining the line out of town SidingJoinsAt along its first leg on its own heading.
        /// On the town's floor all the way.</summary>
        static readonly Vector3[] Siding =
        {
            new Vector3(FactoryAt.x + 125, TownFloor + 1, FactoryAt.y + 100), new Vector3(FactoryAt.x + 125, TownFloor + 1, FactoryAt.y - 30),
            new Vector3(FactoryAt.x + 240, TownFloor + 1, FactoryAt.y - 330), new Vector3(FactoryAt.x + 600, TownFloor + 1, FactoryAt.y - 460),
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

        /// <summary>Where the railway always goes through the rock in a tunnel (a circle round each, m); deep rock makes one
        /// anywhere else.</summary>
        static readonly (Vector2 c, float r)[] RailTunnels = { };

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
        // The horseshoe's own river (Horseshoe.RiverLine): down the headwall, past the village into the lake, down the rapids
        // into the city, whose own quays and water take over, and out to the lagoon.

        struct RiverPoint { public Vector2 p; public float surface, half; }

        static List<RiverPoint> river;

        static List<RiverPoint> River()
        {
            if (river != null) return river;
            river = new List<RiverPoint>();
            var line = Horseshoe.RiverLine;
            float along = 0;
            for (int k = 0; k + 1 < line.Length; k++)
            {
                Vector2 a = V((float)line[k].x, (float)line[k].z), b = V((float)line[k + 1].x, (float)line[k + 1].z);
                float len = Vector2.Distance(a, b);
                int n = Mathf.Max(1, Mathf.RoundToInt(len / 10f));
                for (int q = 0; q < n; q++)
                {
                    float t = q / (float)n, water = Mathf.Lerp((float)line[k].waterM, (float)line[k + 1].waterM, t);
                    river.Add(new RiverPoint { p = Vector2.Lerp(a, b, t), surface = water, half = (float)Horseshoe.RiverHalf(water) });
                }
                along += len;
            }
            Debug.Log($"OODA: the river is {along / 1000f:F1} km from the headwall to the lagoon.");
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
        // Level ground among the fields at the green arm's tip, with the factory, streets of houses round it, and a runway strip
        // on its west side, its take-off end to the south so the fighters climb out north. The railway starts at the factory's
        // siding, beside its halls. Three radar sites stand on high ground round the city.

        public static Vector2 TownCentre => V(-2300, -9000);
        static readonly Vector2 TownRadii = V(1150, 1300);           // the level ground, an ellipse
        public static Vector2 FactoryAt => TownCentre + V(400, 50);
        public static Vector2 RunwayStart => TownCentre + V(-800, -700);
        public static Vector2 RunwayEnd => TownCentre + V(-800, 500);   // 1.2 km, take-off to the north
        const float TownFloor = 22f;
        /// <summary>Where to look for each radar site: the highest ground within RadarSearch of each that is no higher than RadarMaxY.</summary>
        static readonly Vector2[] RadarNear = { V(-5200, -3200), V(900, 4200), V(-4600, 2600) };
        const float RadarSearch = 1800f, RadarMaxY = 2600f, RadarMinY = 250f;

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
                    if (r >= 1.3f) continue;
                    float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1f, 1.3f, r));
                    h[j, i] = Mathf.Lerp(TownFloor, h[j, i], t);   // level both ways: low ground round it is raised to the floor too
                }
        }

        // ---------- the land's shape ----------

        /// <summary>The ground: the horseshoe's land, then what is made on it: the town's level ground, the river's banks, the rock
        /// models (and the ground under them), the railway's cuttings, the lake's shore and the pads.</summary>
        static float[,] Heights(List<Vector3> rail)
        {
            var h = new float[Res, Res];
            Horseshoe.LandM(0, 0);                  // (sets the land up on this thread before the others ask for it)
            System.Threading.Tasks.Parallel.For(0, Res, j =>
            {
                for (int i = 0; i < Res; i++) h[j, i] = (float)Horseshoe.LandM(X(i), X(j));
            });

            var guard = new bool[Res, Res];         // where the rock models must stay under the ground
            CarveTown(h, guard);
            CarveRiver(h, guard);
            GuardArenas(guard);
            System.Threading.Tasks.Parallel.For(0, Res, j =>
            {
                for (int i = 0; i < Res; i++)
                {
                    float x = X(i), z = X(j);
                    float vx = x - (float)Horseshoe.VolcanoX, vz = z - (float)Horseshoe.VolcanoZ;
                    if (vx * vx + vz * vz < 4300f * 4300f                                      // the volcano is its own mountain
                        || Horseshoe.LavaDistanceM(x, z) < 900 || City.BoundaryM(x, z) < 150   // the city keeps its edge
                        || LakeR(Lakes[0], x, z) < 1.5f || InVillage(x, z)
                        || MainDistance(x, z, out _) < 420f) guard[j, i] = true;               // and the bombers their valley
                }
            });
            PlaceMountains(h, guard, rail);
            CarveRail(h, rail);

            // the lake: a shelving bed, and a rim that holds its water all round but where the river comes in and goes out
            foreach (var l in Lakes)
                for (int j = 0; j < Res; j++)
                    for (int i = 0; i < Res; i++)
                    {
                        if (Mathf.Abs(X(i) - l.c.x) > l.r.x * 2.8f || Mathf.Abs(X(j) - l.c.y) > l.r.y * 2.8f) continue;
                        float r = LakeR(l, X(i), X(j));
                        if (r > 2.3f) continue;
                        if (r < 1f) { h[j, i] = l.level - 22f * (1f - r * r); continue; }
                        float shore = l.level + (r - 1f) * 48f;
                        h[j, i] = Mathf.Min(h[j, i], Mathf.Lerp(shore, h[j, i], Step(1f, 2.3f, r)));
                        if (r < 1.35f) h[j, i] = Mathf.Max(h[j, i], shore);
                    }

            // Round the edges the ground eases into the lands outside (Ooda.Turn.Core.Eastland, the same land with nothing
            // built on it) over the last 1.4 km, so the two meet at every edge without a step; and the pads (the towns, the
            // airfields) are levelled last, as they are out there
            System.Threading.Tasks.Parallel.For(0, Res, j =>
            {
                for (int i = 0; i < Res; i++)
                {
                    float x = X(i), z = X(j);
                    float edge = Step(EastFrom, EastTo, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)));
                    if (edge > 0) h[j, i] = Mathf.Lerp(h[j, i], (float)Eastland.Raw(x, z), edge);
                    h[j, i] = (float)Island.WithPads(x, z, h[j, i]);
                }
            });
            // and the river again, now the lake and the railway's cuttings are in: its water settles under the ground as it is
            // now, so it shows all the way down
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
