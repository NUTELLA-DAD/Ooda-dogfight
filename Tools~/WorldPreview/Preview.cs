// The island outside Unity: builds the same heights as OODA > Build Test World (with Unity's noise swapped for Perlin's, so
// the hills differ in detail), checks what the design promises, and draws it.
//   dotnet run -- <out folder>
// Writes map.ppm (from above, with the routes, the rail and the arenas) and a few views as view_*.ppm, and prints the checks.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace Ooda.EditorTools
{
    internal static partial class AlpineWorld
    {
        static string ArtRoot = "../../";

        /// <summary>The model's mesh from its committed OBJ (Unity's OBJ import mirrors x: so does this) and, for land, its height grid.</summary>
        static void Load(LandModel m, bool heights)
        {
            string path = Path.Combine(ArtRoot, m.NearObj);
            if (!File.Exists(path)) { Debug.LogWarning($"no {path}"); return; }
            var vs = new List<Vector3>(); var tris = new List<int>();
            foreach (var line in File.ReadLines(path))
            {
                if (line.StartsWith("v "))
                {
                    var p = line.Split(' ');
                    vs.Add(new Vector3(-float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture), float.Parse(p[3], CultureInfo.InvariantCulture)));
                }
                else if (line.StartsWith("f "))
                {
                    var p = line.Split(' ');
                    for (int k = 1; k <= 3; k++) tris.Add(int.Parse(p[k].Split('/')[0]) - 1);
                }
            }
            Vector3 lo = vs[0], hi = vs[0];
            foreach (var v in vs) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
            var mesh = new Mesh { vertices = vs.ToArray(), triangles = tris.ToArray(), bounds = new Bounds { min = lo, max = hi } };
            m.near = m.far = mesh;
            var b = mesh.bounds;
            m.fit = m.byHeight ? m.size / b.size.y : m.size / Mathf.Max(b.size.x, b.size.z);
            m.centre = new Vector3(b.center.x, b.min.y, b.center.z);
            if (!heights) return;
            m.hf = ModelHeights(m.near, m.fit, m.centre);
            m.top = 0;
            foreach (var y in m.hf) m.top = Mathf.Max(m.top, y);
        }

        static int fails;
        static void Check(bool ok, string what) { Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what); if (!ok) fails++; }

        public static int Preview(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var rail = RailPath();
            var h = Heights(rail);
            var original = (float[,])h.Clone();
            var states = Classify(rail, original);
            Flatten(h, rail, states);
            // the island's ground: the skyscraper city's roofs and streets where it stands, the east lands' ground and stone past
            // the Alps, else the Alps' (as the game asks for it)
            double GroundFt(double xFt, double yFt)
            {
                double c = City.Skyline.GroundFt(xFt, yFt);
                if (!double.IsNegativeInfinity(c)) return c;
                double e = Eastland.Land.GroundFt(xFt, yFt);
                return !double.IsNegativeInfinity(e) ? e : Math.Max(0, SampleArr(h, (float)(xFt * Atmosphere.MPerFt), (float)(yFt * Atmosphere.MPerFt))) * Atmosphere.FtPerM;
            }

            Console.WriteLine("\nThe east lands");
            {
                var east = Eastland.Land;
                float worstStep = 0, at = 0;
                for (float z = -8000; z <= 8000; z += 20)
                {
                    float alps = SampleArr(h, Eastland.X0, z), lands = (float)east.GroundM(Eastland.X0, z);
                    if (Math.Abs(alps - lands) > worstStep) { worstStep = Math.Abs(alps - lands); at = z; }
                }
                Check(worstStep < 2f, $"the Alps meet the east lands without a step (at most {worstStep:F1} m, at z {at:F0})");
                // and along their other three edges, where the sea, the coast's ends and an islet or two lie
                float worstEdge = 0; Vector2 edgeAt = default;
                for (float v = -9990; v <= 9990; v += 20)
                    foreach (var q in new[] { V(-Eastland.AlpsHalf, v), V(v, -Eastland.AlpsHalf), V(v, Eastland.AlpsHalf - 0.5f) })
                    {
                        float inside = Mathf.Max(SampleArr(h, q.x, q.y), Base + 20f), outside = (float)Eastland.Raw(q.x, q.y);
                        if (Math.Max(inside, outside) > -3 && Math.Abs(inside - outside) > worstEdge) { worstEdge = Math.Abs(inside - outside); edgeAt = q; }
                    }
                Check(worstEdge < 2f, $"and the lands to their west, south and north (at most {worstEdge:F1} m, at {edgeAt})");
                Check(east.GroundM(City.CentreX, City.CentreZ + City.HalfZ - 350) > -9 && east.GroundM(City.CentreX - 1500, City.CentreZ) < City.StreetM, "the ground under the city is under its streets");
                foreach (var p in Eastland.Pyramids)
                    Check(p.baseM > 20 && p.baseM < 90, $"{p.name} at ({p.x:F0}, {p.z:F0}) stands on its pad at {p.baseM:F0} m, {p.rise:F0} m tall");
                int wet = Eastland.Obelisks.Count(o => o.baseM < 1);
                Check(wet == 0, $"{Eastland.Obelisks.Length} obelisks, none in the water");
                double g = Eastland.Land.HeightM(Eastland.Pyramids[0].x, Eastland.Pyramids[0].z);
                Check(Math.Abs(g - Eastland.Pyramids[0].TopM) < 1, $"the Great Pyramid's top is ground: {g:F0} m");
            }

            Console.WriteLine("\nThe island");
            {
                var east = Eastland.Land;
                float G(double x, double z) => Eastland.InAlps(x, z) ? SampleArr(h, (float)x, (float)z) : (float)east.GroundM(x, z);
                // the coast: land at key capes/peninsulas, deep sea in the Grand Emerald Gulf & fjords
                foreach (var (name, x, z, land) in new[] { ("the west coast", -8000.0, 0.0, true), ("west of it", -10600.0, 0.0, false),
                                                          ("the north coast", 7200.0, 7800.0, true), ("north of it", 7200.0, 11800.0, false),
                                                          ("the south farmland", 3200.0, -7600.0, true), ("south of it", 3200.0, -11200.0, false),
                                                          ("the east peninsula", 24500.0, -1500.0, true), ("east of it", 27800.0, -1000.0, false),
                                                          ("the harbour fjord", -8950.0, -2600.0, false), ("the Grand Emerald Gulf", 10800.0, -6800.0, false),
                                                          ("the sheltered lagoon", 7600.0, -8300.0, false), ("the NW glacier fjord", -8400.0, 5450.0, false) })
                    Check(G(x, z) > 2 == land, $"{name} at ({x:F0}, {z:F0}) is {(land ? "land" : "sea")}: {G(x, z):F0} m");
                // natural asymmetric offshore archipelago (volcano arc, SW airfield atoll, Gulf cays, eastern barrier island, northern fjord skerries)
                var offSpots = new (string name, double x, double z)[]
                {
                    ("SW Airfield Island", -12200, -8300), ("Eastern Barrier Island", 29450, -2100),
                    ("Volcanic Skerry NW", -10850, 9350), ("Northern Fjord Skerry", -5400, 10600),
                    ("Gulf Outer Cay", 12200, -9650), ("SE Reef Cay", 26300, -8150),
                };
                int offOk = offSpots.Count(s => east.GroundM(s.x, s.z) > 2);
                Check(offOk == offSpots.Length, $"natural asymmetric offshore island arcs ({offOk} of {offSpots.Length} island clusters above sea)");
                double vt = east.GroundM(Island.VolcanoX + Island.CraterRadiusM * 1.05, Island.VolcanoZ), vl = east.GroundM(Island.VolcanoX, Island.VolcanoZ);
                Check(vt > Island.VolcanoTopM - 60 && vl < vt - 40 && vl > 300, $"Volcano Isle: its rim {vt:F0} m, the lava {vl:F0} m");
                foreach (var p in Island.Pads)
                {
                    float lo = float.MaxValue, hi = float.MinValue;
                    for (int k = 0; k <= 20; k++)
                        foreach (int sd in new[] { -1, 0, 1 })
                        {
                            double x = p.ax + (p.bx - p.ax) * k / 20, z = p.az + (p.bz - p.az) * k / 20;
                            double nx = -(p.bz - p.az), nz = p.bx - p.ax, nl = Math.Sqrt(nx * nx + nz * nz);
                            if (nl > 1) { x += nx / nl * sd * p.radiusM * 0.8; z += nz / nl * sd * p.radiusM * 0.8; } else x += sd * p.radiusM * 0.8;
                            float g = G(x, z); lo = Math.Min(lo, g); hi = Math.Max(hi, g);
                        }
                    Check(Math.Abs(lo - p.levelM) < 1.2 && Math.Abs(hi - p.levelM) < 1.2, $"{p.name}'s pad is flat at {p.levelM:F0} m ({lo:F1} to {hi:F1})");
                }
                foreach (var r in Island.Runways)
                    Check(Math.Abs(G(r.ax, r.az) - r.levelM) < 0.6 && Math.Abs(G(r.bx, r.bz) - r.levelM) < 0.6, $"{r.name}'s runway, {Math.Sqrt((r.bx - r.ax) * (r.bx - r.ax) + (r.bz - r.az) * (r.bz - r.az)):F0} m, lies level on its pad");
                foreach (var r in Island.Roads)
                {
                    float low = float.MaxValue, steep = 0, roadLen = 0; Vector2 lowAt = default, steepAt = default;
                    int ri = Array.IndexOf(Island.Roads, r);
                    float Deck(Vector2 q) { float g = G(q.x, q.y); return g > 2 ? g : Mathf.Max(g, (float)Island.RoadLevelM(ri, q.x, q.y)); }   // a river is bridged
                    double[] rl = Island.RoadLine(r, 400);
                    for (int k = 0; k + 2 < rl.Length; k += 2)
                    {
                        Vector2 a = V((float)rl[k], (float)rl[k + 1]), b = V((float)rl[k + 2], (float)rl[k + 3]);
                        int n = Mathf.CeilToInt(Vector2.Distance(a, b) / 25f); roadLen += Vector2.Distance(a, b);
                        for (int q = 0; q < n; q++)
                        {
                            Vector2 p0 = Vector2.Lerp(a, b, q / (float)n), p1 = Vector2.Lerp(a, b, (q + 1) / (float)n);
                            float g0 = Deck(p0), g1 = Deck(p1);
                            if (g0 < low) { low = g0; lowAt = p0; }
                            float gr = Math.Abs(g1 - g0) / Vector2.Distance(p0, p1); if (gr > steep) { steep = gr; steepAt = p0; }
                        }
                    }
                    Check(low > 1.2f && steep < 0.3f, $"the road {r.name}: {roadLen / 1000f:F1} km, never under {low:F1} m (at {lowAt}), steepest {steep * 100:F0} % (at {steepAt})");
                }
                // Red Canyon: a slot at least 120 m deep along its middle stretch, its floor near the sea's level
                float shallow = float.MaxValue, floorHi = 0;
                for (int k = 1; k + 2 < Eastland.CanyonX.Length; k++)
                    for (float u = 0; u <= 1; u += 0.05f)
                    {
                        double x = Eastland.CanyonX[k] + (Eastland.CanyonX[k + 1] - Eastland.CanyonX[k]) * u, z = Eastland.CanyonZ[k] + (Eastland.CanyonZ[k + 1] - Eastland.CanyonZ[k]) * u;
                        double dx = -(Eastland.CanyonZ[k + 1] - Eastland.CanyonZ[k]), dz = Eastland.CanyonX[k + 1] - Eastland.CanyonX[k], dl = Math.Sqrt(dx * dx + dz * dz);
                        float floor = G(x, z), rim = Math.Min(G(x + dx / dl * 420, z + dz / dl * 420), G(x - dx / dl * 420, z - dz / dl * 420));
                        shallow = Math.Min(shallow, rim - floor); floorHi = Math.Max(floorHi, floor);
                    }
                Check(shallow > 120 && floorHi < 30, $"Red Canyon is at least {shallow:F0} m deep, its floor at most {floorHi:F0} m up");
                // the reservoir: water behind the dam, the dam above it, the river below at the sea's level
                float bed = G(Eastland.ReservoirX, Eastland.ReservoirZ), below = G(Eastland.ReservoirX, Eastland.DamZ + 300);
                double crest = east.HeightM(Eastland.ReservoirX, Eastland.DamZ);
                float leastShore = float.MaxValue;
                for (int k = 0; k < 72; k++)
                {
                    double a = k * Math.PI / 36, x = Eastland.ReservoirX + Math.Cos(a) * Eastland.ReservoirRx * 1.3, z = Eastland.ReservoirZ + Math.Sin(a) * Eastland.ReservoirRz * 1.3;
                    if (z < Eastland.DamZ - 40) leastShore = Math.Min(leastShore, G(x, z));
                }
                Check(bed < Eastland.ReservoirLevelM - 10 && crest > Eastland.ReservoirLevelM + 5 && below < 0 && leastShore > Eastland.ReservoirLevelM + 1,
                      $"the reservoir: bed {bed:F0} m under water at {Eastland.ReservoirLevelM:F0} m, lowest shore {leastShore:F0} m, the dam's crest {crest:F0} m, the river below it at {below:F0} m");
                int wetRocks = Eastland.Rocks.Count(r => !r.lighthouse && r.baseM < 0), tall = Eastland.Rocks.Count(r => r.TopM > 40);
                Check(wetRocks >= 6 && tall >= 8, $"{Eastland.Rocks.Length - 1} sea stacks ({wetRocks} standing in the water) and the lighthouse, its lamp at {Eastland.Rocks[Eastland.Rocks.Length - 1].TopM:F0} m");
            }

            Console.WriteLine("\nThe sights");
            {
                var east = Eastland.Land;
                float G(double x, double z) => Eastland.InAlps(x, z) ? SampleArr(h, (float)x, (float)z) : (float)east.GroundM(x, z);
                // the Harbour Bridge: its ends on land, its span over water, its towers' feet in the shallows
                float endN = G(Sights.BridgeX, Sights.BridgeZ + Sights.BridgeHalfLengthM), endS = G(Sights.BridgeX, Sights.BridgeZ - Sights.BridgeHalfLengthM);
                Check(endN > 5 && endS > 5, $"the Harbour Bridge's ends stand on land ({endS:F0} m south, {endN:F0} m north)");
                float highest = float.MinValue; int wet = 0, all = 0;
                for (double d = -Sights.BridgeTowerAtM; d <= Sights.BridgeTowerAtM; d += 25) { float g = G(Sights.BridgeX, Sights.BridgeZ + d); highest = Math.Max(highest, g); all++; if (g < 0) wet++; }
                Check(highest < Sights.BridgeClearM - 45 && wet > all * 0.8, $"between its towers {100f * wet / all:F0} % is water, and the deck is at least {Sights.BridgeClearM - Math.Max(0, highest):F0} m over what lies under it");
                float under = float.MinValue;
                for (double d = -Sights.BridgeHalfLengthM + 40; d <= Sights.BridgeHalfLengthM - 40; d += 20) under = Math.Max(under, G(Sights.BridgeX, Sights.BridgeZ + d));
                Check(under < Sights.BridgeDeckM - 4, $"the ground never comes up through its deck (highest under it {under:F0} m, the deck at {Sights.BridgeDeckM:F0} m)");
                // the Rock Arch: in the sea, clear of the stacks
                float archGround = float.MinValue;
                for (double dx = -220; dx <= 220; dx += 40) for (double dz = -80; dz <= 80; dz += 40) archGround = Math.Max(archGround, G(Sights.ArchX + dx, Sights.ArchZ + dz));
                double nearRock = Eastland.Rocks.Min(r => Math.Sqrt((r.x - Sights.ArchX) * (r.x - Sights.ArchX) + (r.z - Sights.ArchZ) * (r.z - Sights.ArchZ)));
                Check(archGround < -10 && nearRock > 450, $"the Rock Arch stands in the sea ({archGround:F0} m), {nearRock:F0} m from the nearest stack; its opening {Sights.ArchOpenWidthM:F0} m wide, {Sights.ArchOpenHeightM:F0} m high");
                // the fleet: every ship afloat, in deep water from stem to stern, and apart from the others
                foreach (var s in Sights.Ships)
                {
                    float shoal = float.MinValue;
                    for (double dx = -300; dx <= 300; dx += 100) for (double dz = -300; dz <= 300; dz += 100) shoal = Math.Max(shoal, G(s.x + dx, s.z + dz));
                    double apart = Sights.Ships.Where(o => o.x != s.x || o.z != s.z).Min(o => Math.Sqrt((o.x - s.x) * (o.x - s.x) + (o.z - s.z) * (o.z - s.z)));
                    Check(shoal < -20 && apart > 300, $"{s.name} at ({s.x:F0}, {s.z:F0}), {s.lengthM:F0} m long, lies in deep water ({shoal:F0} m), {apart:F0} m from the next ship");
                }
                // the balloons: over land outside the city, clear of the river's corridor and the runways
                Check(Sights.Balloons.Length >= 9, $"{Sights.Balloons.Length} barrage balloons round the city");
                foreach (var b in Sights.Balloons)
                {
                    bool inCity = City.BoundaryM(b.x, b.z) < 150;
                    double river = Math.Abs(b.x - City.CentreX);
                    double runway = Island.Runways.Min(r => new Island.Pad { ax = r.ax, az = r.az, bx = r.bx, bz = r.bz }.Distance(b.x, b.z));
                    Check(!inCity && river > 1500 && runway > 900 && b.y - b.groundM > 350, $"a balloon at ({b.x:F0}, {b.z:F0}) {b.y - b.groundM:F0} m over its winch: outside the city, {river:F0} m from the river's line, {runway:F0} m from a runway");
                }
                Check(Sights.AiWires().Count() == 6 + 2 * Sights.Balloons.Length, $"{Sights.AiWires().Count()} shapes for the AI pilots to steer round; {Sights.Boxes.Length} boxes and {Sights.Wires.Count(w => w.solid)} cables are solid");
            }

            Console.WriteLine("\nThe railway");
            float len = rail.Count * RailStep, grade = 0;
            for (int k = 1; k < rail.Count; k++) grade = Math.Max(grade, Math.Abs(rail[k].y - rail[k - 1].y) / RailStep);
            Console.WriteLine($"  {len / 1000f:F1} km, rail {rail.Min(p => p.y):F0} to {rail.Max(p => p.y):F0} m, steepest {grade * 100:F1} %");
            var runs = new List<(State s, int a, int b)>();
            for (int k = 0; k < states.Length;) { int e = k; while (e + 1 < states.Length && states[e + 1] == states[k]) e++; runs.Add((states[k], k, e)); k = e + 1; }
            foreach (var r in runs.Where(r => r.s != State.Ground))
            {
                float depth = 0;
                for (int k = r.a; k <= r.b; k++) depth = Math.Max(depth, Math.Abs(rail[k].y - SampleArr(original, rail[k].x, rail[k].z)));
                var c = rail[(r.a + r.b) / 2];
                Console.WriteLine($"  {r.s} {(r.b - r.a) * RailStep:F0} m at ({c.x:F0}, {c.z:F0}), {(r.s == State.Bridge ? "deck" : "rail")} {c.y:F0} m, {(r.s == State.Bridge ? "up to " + depth.ToString("F0") + " m high" : depth.ToString("F0") + " m of rock over it")}, {100f * r.a / rail.Count:F0}-{100f * r.b / rail.Count:F0} % along");
            }
            int bridges = runs.Count(r => r.s == State.Bridge), tunnels = runs.Count(r => r.s == State.Tunnel);
            Check(bridges >= 3 && tunnels >= 2, $"{bridges} bridges and {tunnels} tunnels");
            Check(grade <= RailGrade + 0.001f, $"the grade stays within {RailGrade * 100:F0} %");
            var cross = runs.Where(r => r.s == State.Bridge).OrderBy(r => Enumerable.Range(r.a, r.b - r.a + 1).Min(k => MainDistance(rail[k].x, rail[k].z, out _))).First();
            var cc = rail[(cross.a + cross.b) / 2];
            RouteGap(cc, out float ry);
            Check(MainDistance(cc.x, cc.z, out _) < 400 && cc.y < ry - 120, $"the viaduct over the main valley at ({cc.x:F0}, {cc.z:F0}), deck {cc.y:F0} m, {ry - cc.y:F0} m under the bombers");

            Console.WriteLine("\nThe escort route");
            float least = float.MaxValue; Vector3 leastAt = default;
            for (int i = 0; i + 1 < EscortRoute.Length; i++)
            {
                Vector3 a = EscortRoute[i], b = EscortRoute[i + 1];
                int n = Mathf.CeilToInt(Vector3.Distance(a, b) / 25f);
                for (int k = 0; k <= n; k++)
                {
                    var p = Vector3.Lerp(a, b, k / (float)n);
                    var side = Vector3.Cross(Vector3.up, (b - a).normalized);
                    foreach (float o in new[] { -150f, -75f, 0f, 75f, 150f })
                    {
                        var q = p + side * o;
                        float c = p.y - SampleArr(h, q.x, q.z);
                        if (c < least) { least = c; leastAt = q; }
                    }
                }
            }
            Check(least > 200, $"the bombers' corridor is at least {least:F0} m over the ground (least at {leastAt.x:F0}, {leastAt.z:F0}); {EscortRoute.Length} points, Valley Run from {ValleyRunStartM:F0} m");

            Console.WriteLine("\nThe castle and the Squadron's run-in tracks");
            {
                float castleGround = SampleArr(h, (float)Castle.X, (float)Castle.Z);
                float rim = 0;
                for (int a = 0; a < 360; a += 15)
                    for (float r = 60; r <= 300; r += 60)
                        rim = Mathf.Max(rim, SampleArr(h, (float)Castle.X + r * Mathf.Cos(a * Mathf.Deg2Rad), (float)Castle.Z + r * Mathf.Sin(a * Mathf.Deg2Rad)));
                float higher = 0;
                for (int a = 0; a < 360; a += 10)
                    for (float r = 1000; r <= 4000; r += 250)
                        higher = Mathf.Max(higher, SampleArr(h, (float)Castle.X + r * Mathf.Cos(a * Mathf.Deg2Rad), (float)Castle.Z + r * Mathf.Sin(a * Mathf.Deg2Rad)));
                Check(castleGround >= rim - 1 && castleGround > 1500, $"the castle on its summit, {castleGround:F0} m, the highest ground within 300 m");
                Check(higher > castleGround + 300, $"tucked in: higher peaks round it within 4 km (up to {higher:F0} m)");
                double castleTopFt = (castleGround + Castle.TallM) * Atmosphere.FtPerM;
                foreach (var t in Castle.Tracks)
                {
                    var route = Castle.Route(t, GroundFt, castleTopFt);
                    float lowest = float.MaxValue; Vector3 at = default;
                    for (int i = 0; i + 2 < route.Length; i++)   // up to the castle
                    {
                        Vector3 a = new Vector3((float)(route[i].x * Atmosphere.MPerFt), (float)(route[i].z * Atmosphere.MPerFt), (float)(route[i].y * Atmosphere.MPerFt));
                        Vector3 b = new Vector3((float)(route[i + 1].x * Atmosphere.MPerFt), (float)(route[i + 1].z * Atmosphere.MPerFt), (float)(route[i + 1].y * Atmosphere.MPerFt));
                        int n = Mathf.CeilToInt(Vector3.Distance(a, b) / 25f);
                        var side = Vector3.Cross(Vector3.up, (b - a).normalized);
                        for (int k = 0; k <= n; k++)
                        {
                            var p = Vector3.Lerp(a, b, k / (float)n);
                            foreach (float o in new[] { -300f, -150f, 0f, 150f, 300f })
                            {
                                var q = p + side * o;
                                float c = p.y - SampleArr(h, q.x, q.z);
                                if (c < lowest) { lowest = c; at = q; }
                            }
                        }
                    }
                    int guns = Castle.GunsAlong(t, Castle.Guns, 2500) + Castle.GunsAlong(t, FlakSites.Select(f => ((double)f.x, (double)f.z)).ToArray(), 2500);
                    Check(lowest > 250, $"{t.name}: {Castle.LengthM(t) / 1000:F1} km at {route[0].z * Atmosphere.MPerFt:F0} m, at least {lowest:F0} m over the ground (least at {at.x:F0}, {at.z:F0}), {guns} guns within 2.5 km");
                }
            }

            Console.WriteLine("\nThe arenas: every start, range and height, 4 v 4");
            foreach (var a in Arenas.All)
            {
                double worst = 0; int lifted = 0, n = 0; string worstWhat = "";
                double minFloor = double.MaxValue, maxFloor = 0;
                foreach (Scenarios.Start st in Enum.GetValues(typeof(Scenarios.Start)))
                    foreach (DogfightSetup.Range rg in Enum.GetValues(typeof(DogfightSetup.Range)))
                        foreach (DogfightSetup.Height hg in Enum.GetValues(typeof(DogfightSetup.Height)))
                        {
                            var s = new DogfightSetup { ours = DogfightSetup.Resize(new[] { Craft.Mustang }, 4), theirs = DogfightSetup.Resize(new[] { Craft.Bf109 }, 4), randomStart = false, start = st, range = rg, height = hg, randomArena = false };
                            var b = Scenarios.Dogfight(s, a.CentreFt, a.altFt, 300, 3000, true, a.axisDeg);
                            for (int i = 0; i < b.Count; i++) { var p = b.planes[i].state.pos; double g = GroundFt(p.x, p.y); minFloor = Math.Min(minFloor, p.z - g); maxFloor = Math.Max(maxFloor, g); }
                            double lift = Scenarios.LiftClear(b, GroundFt);
                            n++;
                            if (lift > 0) lifted++;
                            if (lift > worst) { worst = lift; worstWhat = $"{st}/{rg}/{hg}"; }
                        }
                float cg = (float)(GroundFt(a.CentreFt.x, a.CentreFt.y) * Atmosphere.MPerFt);
                Console.WriteLine($"  {a.name}: ground at the middle {cg:F0} m, start {a.altFt * Atmosphere.MPerFt:F0} m; highest ground under anyone {maxFloor * Atmosphere.MPerFt:F0} m; lifted in {lifted} of {n}, at most {worst:F0} ft ({worstWhat})");
                // the city starts down among its towers, so a flight out over the roofs is lifted often there: Tools~/CityCheck checks its starts
                if (!Arenas.IsCity(Array.IndexOf(Arenas.All, a))) Check(lifted < n / 3, $"{a.name}: starts are clear (lifted in {lifted} of {n}, at most {worst:F0} ft)");
            }

            Console.WriteLine("\nThe dressing");
            var village = VillageSpots(h, rail); var farms = FarmSpots(h, rail); var trees = TreeSpots(h, rail); var footbridges = RiverBridges(h);
            Check(village.Count >= 20, $"{village.Count} chalets in the village");
            Check(farms.Count >= 40, $"{farms.Count} farmhouses");
            Check(ForestTrees >= 200000 && trees.Count - ForestTrees >= 8000, $"{trees.Count} trees, {ForestTrees} in the forest, {ForestKm2(h):F0} km² of forest ground off the models ({trees.Count(t => t.kind == 0)} round, {trees.Count(t => t.kind == 1)} tall, {trees.Count(t => t.kind == 2)} pines)");
            { var rv = River(); int wet = 0; for (int k = 0; k < rv.Count; k++) if (RiverWet(h, rv, k)) wet++;
              int dry = rv.Count(p => !InLakeWater(p.p.x, p.p.y) && p.surface >= 0.5f);
              for (int k = 0, s0 = -1; k <= rv.Count; k++)
              {
                  bool gap = k < rv.Count && !RiverWet(h, rv, k) && !InLakeWater(rv[k].p.x, rv[k].p.y) && rv[k].surface >= 0.5f;
                  if (gap && s0 < 0) s0 = k;
                  if (!gap && s0 >= 0) { if (k - s0 >= 3) Console.WriteLine($"  river dry {(k - s0) * 10} m from ({rv[s0].p.x:F0}, {rv[s0].p.y:F0}), surface {rv[s0].surface:F0}, ground {SampleArr(h, rv[s0].p.x, rv[s0].p.y):F0}"); s0 = -1; }
              }
              Check(wet > dry * 0.85, $"the river shows water along {wet * 100 / Math.Max(1, dry)} % of its course outside the lakes ({wet * 10 / 1000f:F1} km)"); }
            Check(footbridges.Count >= 3, $"{footbridges.Count} stone bridges over the river");
            Check(Peaks.Count(p => p.kind != "outcrop") >= 50, $"{Peaks.Count(p => p.kind != "outcrop")} mountains and cliffs and {Peaks.Count(p => p.kind == "outcrop")} outcrops: " + string.Join(", ", Peaks.GroupBy(p => p.kind).Select(g => $"{g.Count()} {g.Key}")));
            var cover = new double[CoverLayers]; var w = new float[CoverLayers];
            for (int j = 0; j < 256; j++) for (int i = 0; i < 256; i++) { GroundCover(h, -Size / 2 + (i + 0.5f) * Size / 256, -Size / 2 + (j + 0.5f) * Size / 256, w); for (int k = 0; k < CoverLayers; k++) cover[k] += w[k] / 65536.0; }
            Console.WriteLine($"  ground: meadow {cover[0]:P0}, forest {cover[1]:P0}, rock {cover[2]:P0}, snow {cover[3]:P0}, wheat {cover[4] + cover[6]:P0}, young grain {cover[7]:P0}, pasture {cover[5]:P0}");

            Draw(outDir, h, rail, states, village, farms, trees, footbridges);
            Console.WriteLine(fails == 0 ? "\nAll checks pass." : $"\n{fails} check(s) failed.");
            return fails;
        }

        // ---------- pictures ----------

        static readonly Vector3[] CoverColour =
        {
            new Vector3(0.40f, 0.62f, 0.24f), new Vector3(0.18f, 0.38f, 0.19f), new Vector3(0.50f, 0.48f, 0.52f),
            new Vector3(0.94f, 0.96f, 0.99f), new Vector3(0.84f, 0.72f, 0.34f), new Vector3(0.52f, 0.76f, 0.27f),
            new Vector3(0.84f, 0.72f, 0.34f), new Vector3(0.46f, 0.60f, 0.23f),
        };
        static readonly Vector3 Turquoise = new Vector3(0.22f, 0.72f, 0.80f), Sea = new Vector3(0.10f, 0.30f, 0.48f), Sky = new Vector3(0.62f, 0.78f, 0.95f);

        static Vector3 SunDir()
        {
            var f = Quaternion.Euler(42f, -35f, 0f) * Vector3.forward;   // where the light goes
            return -f;
        }

        /// <summary>The water at a point, if any: its level (the sea at 0, a lake's, the river's).</summary>
        static bool WaterAt(float[,] h, float x, float z, out float level)
        {
            float g = SampleArr(h, x, z);
            level = 0;
            if (g < 0) return true;
            foreach (var l in Lakes) { if (LakeR(l, x, z) < 1.05f && g < l.level) { level = l.level; return true; } }
            if (RiverNear(x, z))
            {
                // the nearest river point's surface
                var r = River(); float best = float.MaxValue; RiverPoint bp = default;
                for (int k = 0; k < r.Count; k += 3) { float d = Vector2.Distance(r[k].p, V(x, z)); if (d < best) { best = d; bp = r[k]; } }
                if (best < bp.half && g < bp.surface) { level = bp.surface; return true; }
            }
            return false;
        }

        /// <summary>The forest ground's area, km² (the ground's forest colour, outside the models).</summary>
        static float ForestKm2(float[,] h)
        {
            var w = new float[CoverLayers]; double a = 0; const float g = 50f;
            for (float z = -Size * 0.46f; z < Size * 0.46f; z += g)
                for (float x = -Size * 0.46f; x < Size * 0.46f; x += g)
                    if (!UnderMountain(x, z)) { GroundCover(h, x, z, w); a += w[1] * g * g; }
            return (float)(a / 1e6);
        }

        static Vector3 Shade(float[,] h, float x, float z, float[] w)
        {
            GroundCover(h, x, z, w);
            Vector3 c = Vector3.zero;
            for (int k = 0; k < CoverLayers; k++) c += CoverColour[k] * w[k];
            // under a mountain model its own look shows: rock, snow high up (a grass hill is green)
            if (UnderMountain(x, z))
            {
                float y = SampleArr(h, x, z);
                c = y > 2300 ? new Vector3(0.93f, 0.95f, 0.99f) : y > 1600 ? new Vector3(0.62f, 0.62f, 0.66f) : new Vector3(0.46f, 0.50f, 0.42f);
            }
            float d = Cell;
            var n = new Vector3(SampleArr(h, x - d, z) - SampleArr(h, x + d, z), 2 * d, SampleArr(h, x, z - d) - SampleArr(h, x, z + d)).normalized;
            float lit = 0.45f + 0.6f * Math.Max(0, Vector3.Dot(n, SunDir()));
            return c * lit;
        }

        /// <summary>The whole island from above, 20 m a pixel: the Alps' ground and the lands round them, the city's block, the
        /// pads and the runways, the arenas.</summary>
        static void DrawWorld(string dir, float[,] h)
        {
            const float M = 20f;
            int w = (int)((Eastland.X1 - Eastland.GridX0) / M), ht = (int)((Eastland.Z1 - Eastland.Z0) / M);
            var img = new Vector3[ht, w];
            var east = Eastland.Land;
            float G(float x, float z) => Eastland.InAlps(x, z) ? SampleArr(h, x, z) : (float)east.HeightM(x, z);
            for (int j = 0; j < ht; j++)
                for (int i = 0; i < w; i++)
                {
                    float x = Eastland.GridX0 + (i + 0.5f) * M, z = Eastland.Z1 - (j + 0.5f) * M;
                    float g = G(x, z);
                    Vector3 c;
                    if (g <= 0.3f) c = Vector3.Lerp(new Vector3(0.20f, 0.42f, 0.58f), new Vector3(0.55f, 0.80f, 0.82f), Mathf.Clamp01(1 + g / 45f));
                    else
                    {
                        bool alps = Eastland.InAlps(x, z);
                        float dw = (float)Eastland.DesertWeight(x, z), mesa = (float)Eastland.MesaWeight(x, z);
                        c = g < 2.5f ? new Vector3(0.90f, 0.84f, 0.62f) : g > 2100 ? new Vector3(0.95f, 0.96f, 0.98f) : g > 1500 ? new Vector3(0.60f, 0.60f, 0.62f) : g > 250 ? new Vector3(0.30f, 0.48f, 0.28f) : new Vector3(0.52f, 0.70f, 0.36f);
                        if (!alps || x > 8400)
                        {
                            if (g >= 2.5f) c = dw < 0.2f ? Vector3.Lerp(c, new Vector3(0.76f, 0.70f, 0.36f), dw / 0.2f) : Vector3.Lerp(new Vector3(0.76f, 0.70f, 0.36f), new Vector3(0.90f, 0.76f, 0.50f), (dw - 0.2f) / 0.6f);
                            if (g >= 2.5f) c = Vector3.Lerp(c, new Vector3(0.80f, 0.52f, 0.34f), (float)Eastland.RedSoilWeight(x, z) * dw * 0.72f);
                            if (g >= 1f && g < 18) c = Vector3.Lerp(c, new Vector3(0.45f, 0.68f, 0.32f), (float)Eastland.ValleyWeight(x, z));
                            if (mesa > 0) c = Vector3.Lerp(c, new Vector3(0.72f, 0.42f, 0.28f), mesa);
                            if (City.Skyline.Over(x, z)) c = new Vector3(0.62f, 0.60f, 0.66f);
                            if (!alps && east.MonumentM(x, z) > east.GroundM(x, z) + 0.5) c = new Vector3(0.25f, 0.2f, 0.2f);
                            if (Island.InCrater(x, z)) c = new Vector3(1f, 0.5f, 0.1f);
                        }
                        float gx = G(x + M, z) - G(x - M, z), gz = G(x, z + M) - G(x, z - M);
                        c = c * Mathf.Clamp(1f - (gx - gz) * 0.012f, 0.5f, 1.35f);
                    }
                    img[j, i] = c;
                }
            void Dot(float x, float z, Vector3 col, int r)
            {
                int ci = (int)((x - Eastland.GridX0) / M), cj = (int)((Eastland.Z1 - z) / M);
                for (int jj = cj - r; jj <= cj + r; jj++) for (int ii = ci - r; ii <= ci + r; ii++)
                    if (ii >= 0 && jj >= 0 && ii < w && jj < ht) img[jj, ii] = col;
            }
            void Line(Vector2 a, Vector2 b, Vector3 col, int r, float dash = 0)
            {
                float L = Vector2.Distance(a, b); int n = Math.Max(1, (int)(L / (M * 0.5f)));
                for (int k = 0; k <= n; k++) { if (dash > 0 && ((int)(k * L / n / dash)) % 2 == 1) continue; var p = Vector2.Lerp(a, b, k / (float)n); Dot(p.x, p.y, col, r); }
            }
            foreach (var r in Island.Runways) Line(V((float)r.ax, (float)r.az), V((float)r.bx, (float)r.bz), new Vector3(0.2f, 0.2f, 0.22f), 1);
            Line(RunwayStart, RunwayEnd, new Vector3(0.2f, 0.2f, 0.22f), 1);
            foreach (var p in Island.Pads) Dot((float)p.ax, (float)p.az, new Vector3(0.8f, 0.2f, 0.7f), 2);
            foreach (var a in Arenas.All)
            {
                Vector2 d = ArenaDir(a), across = V(d.y, -d.x), c = V((float)a.x, (float)a.z);
                float L = (float)a.halfLengthM, W = (float)a.halfWidthM;
                var col = new Vector3(0.9f, 0.1f, 0.1f);
                Line(c - d * L - across * W, c + d * L - across * W, col, 0, 200); Line(c - d * L + across * W, c + d * L + across * W, col, 0, 200);
                Line(c - d * L - across * W, c - d * L + across * W, col, 0, 200); Line(c + d * L - across * W, c + d * L + across * W, col, 0, 200);
            }
            for (float v = -Eastland.AlpsHalf; v <= Eastland.AlpsHalf; v += 400)
            {
                Dot(-Eastland.AlpsHalf, v, new Vector3(1, 1, 1), 0); Dot(Eastland.X0, v, new Vector3(1, 1, 1), 0);
                Dot(v, -Eastland.AlpsHalf, new Vector3(1, 1, 1), 0); Dot(v, Eastland.AlpsHalf, new Vector3(1, 1, 1), 0);
            }
            Save(Path.Combine(dir, "world.ppm"), img);
        }

        static void Draw(string dir, float[,] h, List<Vector3> rail, State[] states, List<HouseSpot> village, List<HouseSpot> farms, List<TreeSpot> trees, List<BridgeSpot> bridges)
        {
            const int N = 1400;
            var img = new Vector3[N, N];
            var w = new float[CoverLayers];
            float Px(float m) => (m + Size / 2) / Size * N;
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float x = -Size / 2 + (i + 0.5f) * Size / N, z = Size / 2 - (j + 0.5f) * Size / N;
                    img[j, i] = WaterAt(h, x, z, out float lv) ? (lv <= 0 ? Sea : Turquoise) : Shade(h, x, z, w);
                }
            void Dot(float x, float z, Vector3 col, int r)
            {
                int ci = (int)Px(x), cj = (int)(N - Px(z));
                for (int jj = cj - r; jj <= cj + r; jj++) for (int ii = ci - r; ii <= ci + r; ii++)
                    if (ii >= 0 && jj >= 0 && ii < N && jj < N && (ii - ci) * (ii - ci) + (jj - cj) * (jj - cj) <= r * r) img[jj, ii] = col;
            }
            void Line(Vector2 a, Vector2 b, Vector3 col, int r, float dash = 0)
            {
                float L = Vector2.Distance(a, b); int n = Math.Max(1, (int)(L / (Size / N * 0.5f)));
                for (int k = 0; k <= n; k++) { if (dash > 0 && ((int)(k * L / n / dash)) % 2 == 1) continue; var p = Vector2.Lerp(a, b, k / (float)n); Dot(p.x, p.y, col, r); }
            }
            foreach (var t in trees) Dot(t.x, t.z, t.kind == 2 ? new Vector3(0.08f, 0.25f, 0.12f) : new Vector3(0.12f, 0.33f, 0.10f), 0);
            for (int i = 0; i + 1 < EscortRoute.Length; i++) Line(V(EscortRoute[i].x, EscortRoute[i].z), V(EscortRoute[i + 1].x, EscortRoute[i + 1].z), new Vector3(1f, 0.9f, 0.1f), 1, 120);
            for (int k = 0; k + 1 < rail.Count; k++)
            {
                var col = states[k] == State.Bridge ? new Vector3(0.9f, 0.1f, 0.1f) : states[k] == State.Tunnel ? new Vector3(0.35f, 0.1f, 0.35f) : new Vector3(0.1f, 0.08f, 0.06f);
                if (states[k] == State.Tunnel && (k / 8) % 2 == 1) continue;
                Line(V(rail[k].x, rail[k].z), V(rail[k + 1].x, rail[k + 1].z), col, 1);
            }
            foreach (var a in Arenas.All)
            {
                Vector2 d = ArenaDir(a), across = V(d.y, -d.x), c = V((float)a.x, (float)a.z);
                float L = (float)a.halfLengthM, W = (float)a.halfWidthM;
                var col = new Vector3(1f, 0.35f, 0.9f);
                Line(c - d * L - across * W, c + d * L - across * W, col, 1, 200); Line(c - d * L + across * W, c + d * L + across * W, col, 1, 200);
                Line(c - d * L - across * W, c - d * L + across * W, col, 1, 200); Line(c + d * L - across * W, c + d * L + across * W, col, 1, 200);
                Line(c - d * L * 0.5f, c + d * L * 0.5f, col, 2);
            }
            foreach (var v in village) Dot(v.pos.x, v.pos.z, new Vector3(0.7f, 0.35f, 0.15f), 2);
            foreach (var f in farms) Dot(f.pos.x, f.pos.z, new Vector3(0.75f, 0.25f, 0.12f), 3);
            foreach (var b in bridges) Dot(b.at.x, b.at.z, new Vector3(0.95f, 0.95f, 0.85f), 4);
            Dot(TownCentre.x, TownCentre.y, new Vector3(0.3f, 0.3f, 0.3f), 9);
            Line(RunwayStart, RunwayEnd, new Vector3(0.85f, 0.85f, 0.85f), 2);
            foreach (var p in Peaks) Dot(p.pos.x, p.pos.z, new Vector3(0.2f, 0.2f, 0.25f), 1);
            Save(Path.Combine(dir, "map.ppm"), img);
            DrawWorld(dir, h);

            // views from the air
            View(dir, "view_lake", h, new Vector3(0, 650, -4400), new Vector3(0, 300, 0));
            View(dir, "view_village", h, new Vector3(-700, 420, -1300), new Vector3(150, 230, 300));
            View(dir, "view_pass", h, (Vector3)ArenaAt3(HighPass, -3400, 1500), (Vector3)ArenaAt3(HighPass, 1500, 1000));
            View(dir, "view_maze", h, (Vector3)ArenaAt3(PeakMaze, -3300, 1700), (Vector3)ArenaAt3(PeakMaze, 800, 1500));
            View(dir, "view_farmland", h, new Vector3(-3500, 900, -8200), new Vector3(3400, 100, -5000));
            View(dir, "view_north", h, new Vector3(0, 2600, -2000), new Vector3(0, 1200, 5600));
            View(dir, "view_canyon", h, new Vector3(MainLine[9].x - 300, MainFloorAt(MainLine[9].y) + 250, MainLine[9].y - 300), new Vector3(2650, 1150, 3400));
        }

        static Vector3 ArenaAt3(Arena a, float along, float y) { var p = ArenaAt(a, along); return new Vector3(p.x, y, p.y); }

        static void View(string dir, string name, float[,] h, Vector3 eye, Vector3 at)
        {
            const int W = 960, H = 540;
            var img = new Vector3[H, W];
            var f = (at - eye).normalized; var r = Vector3.Cross(Vector3.up, f).normalized; var u = Vector3.Cross(f, r);
            float tan = Mathf.Tan(30f * Mathf.Deg2Rad);
            var w = new float[CoverLayers];
            System.Threading.Tasks.Parallel.For(0, H, j =>
            {
                var ww = new float[CoverLayers];
                for (int i = 0; i < W; i++)
                {
                    float sx = (2 * (i + 0.5f) / W - 1) * tan * W / H, sy = (1 - 2 * (j + 0.5f) / H) * tan;
                    var d = (f + r * sx + u * sy).normalized;
                    float t = 1; Vector3 col = Sky * (0.85f + 0.15f * Math.Max(0, d.y * 4)); bool hit = false;
                    while (t < 30000)
                    {
                        var p = eye + d * t;
                        if (Math.Abs(p.x) > Size / 2 || Math.Abs(p.z) > Size / 2) { if (p.y < 0) { col = Sea; hit = true; } break; }
                        float g = SampleArr(h, p.x, p.z);
                        bool wet = WaterAt(h, p.x, p.z, out float lv);
                        float top = wet ? Math.Max(g, lv) : g;
                        if (p.y <= top) { col = wet && lv >= g ? (lv <= 0 ? Sea : Turquoise) : Shade(h, p.x, p.z, ww); hit = true; break; }
                        t += Math.Max(2f, (p.y - top) * 0.35f) * (1 + t / 6000f);
                    }
                    if (hit) { float fog = Mathf.InverseLerp(2000, 24000, t); col = col * (1 - fog) + new Vector3(0.68f, 0.78f, 0.90f) * fog; }
                    img[j, i] = col;
                }
            });
            Save(Path.Combine(dir, name + ".ppm"), img);
        }

        static void Save(string path, Vector3[,] img)
        {
            int H = img.GetLength(0), W = img.GetLength(1);
            using var fs = File.Create(path);
            var head = System.Text.Encoding.ASCII.GetBytes($"P6\n{W} {H}\n255\n");
            fs.Write(head);
            var row = new byte[W * 3];
            for (int j = 0; j < H; j++)
            {
                for (int i = 0; i < W; i++) { var c = img[j, i]; row[i * 3] = B(c.x); row[i * 3 + 1] = B(c.y); row[i * 3 + 2] = B(c.z); }
                fs.Write(row);
            }
        }
        static byte B(float v) => (byte)Math.Clamp((int)(v * 255), 0, 255);
    }

    static class Program
    {
        static int Main(string[] args) => args.Length > 0 && args[0] == "-horseshoe"
            ? HorseshoeMap.Draw(args.Length > 1 ? args[1] : "horseshoe.ppm")
            : AlpineWorld.Preview(args.Length > 0 ? args[0] : "out");
    }
}
