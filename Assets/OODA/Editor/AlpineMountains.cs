using System.Collections.Generic;
using System.Linq;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.EditorTools
{
    /// <summary>
    /// Where the models the island is dressed with go (AlpineModels makes them). The snowy mountain is the big peaks: copies at
    /// several sizes, each turned, stretched and sometimes mirrored, crowding the north, standing in a ring round the Peak Maze,
    /// lining the main pass and rising out of the wooded middle, overlapping into massifs. The grass hills are the foothills
    /// round their feet and the green swells of the farmland. The three trees (round, tall and pine) replace
    /// the old cone pines. The ground under each mountain and hill is raised to just under its surface, so the battle's ground
    /// check, the AI, the clouds and the trees all see them. Nothing of a copy may stand above the ground near a valley (see
    /// Valley.guard), on the railway or round the basin where the dogfight starts: a copy that would has to sink until it
    /// is under the ground there, and one that would have to sink too far is not placed.
    /// </summary>
    internal static partial class AlpineWorld
    {
        const float ValleyGuard = 150f, RailGuard = 170f;
        const int Hf = 512;                        // a model's own height grid

        /// <summary>A model from Hi3D, made light enough to use many times: a near and a far mesh made from the FBX with
        /// Unity's mesh LOD generator and kept as OBJ (the FBX itself, 50 to 100 MB, is not committed).</summary>
        class LandModel
        {
            public string name, dir; public int nearTris, farTris;
            public bool byHeight; public float size;  // its frame: size metres across its longer side, or tall
            public Mesh near, far; public float fit; public Vector3 centre; public float[,] hf; public float top; public Material mat;
            public string matName;                    // the material it shares, when several models wear one (null: its own)
            public string Fbx => $"{dir}/{name}.fbx";
            public string NearObj => $"{dir}/{name}_Near.obj";
            public string FarObj => $"{dir}/{name}_Far.obj";
            public string Tex => $"{dir}/{name}_BaseColor.jpg";
        }

        static readonly LandModel MountainModel = new LandModel { name = "Mountain", dir = "Assets/OODA/Art/Mountain", nearTris = 60000, farTris = 8000, size = 1000 };
        static readonly LandModel FoothillModel = new LandModel { name = "Foothill", dir = "Assets/OODA/Art/Foothill", nearTris = 30000, farTris = 5000, size = 1000 };
        // the chiselled mountains, made by Tools~/ArtPipeline/alps_models.py: horns, ranges of peaks, cliff walls with grassy
        // tops, and stepped crags; two of each, all in one material
        static LandModel Rock(string name) => new LandModel { name = name, dir = "Assets/OODA/Art/Alps", size = 1000, matName = "AlpsRock" };
        static readonly LandModel HornA = Rock("HornA"), HornB = Rock("HornB"), RangeA = Rock("RangeA"), RangeB = Rock("RangeB"),
                                  WallA = Rock("WallA"), WallB = Rock("WallB"), CragA = Rock("CragA"), CragB = Rock("CragB");
        static readonly LandModel[] RockModels = { HornA, HornB, RangeA, RangeB, WallA, WallB, CragA, CragB };
        static readonly LandModel RoundTree = new LandModel { name = "RoundTree", dir = "Assets/OODA/Art/Tree", nearTris = 2000, farTris = 250, byHeight = true, size = 12 };
        static readonly LandModel TallTree = new LandModel { name = "TallTree", dir = "Assets/OODA/Art/Tree", nearTris = 2000, farTris = 250, byHeight = true, size = 15 };
        static readonly LandModel PineTree = new LandModel { name = "PineTree", dir = "Assets/OODA/Art/Tree", nearTris = 2000, farTris = 250, byHeight = true, size = 16 };
        // the Hi3D alpine chalet: its OBJs are made in Blender (Tools~/ArtPipeline/chalet.py), so it has no FBX to fall back on
        static readonly LandModel ChaletModel = new LandModel { name = "Chalet", dir = "Assets/OODA/Art/Chalet", nearTris = 12000, farTris = 1500, size = 14 };

        struct Peak { public LandModel model; public string kind; public Vector3 pos; public float yaw, width; public Vector3 scale; }
        static readonly List<Peak> Peaks = new List<Peak>();
        static bool[,] underModel;
        /// <summary>The highest model surface over each ground cell (float.MinValue where there is none): the trees stand on it.</summary>
        static float[,] modelTop;
        /// <summary>How far up its mountain the top model surface is there (0 at its foot, 1 at its summit; 0 on a grass hill):
        /// the mountain model's own snow and bare rock are on its upper part.</summary>
        static float[,] modelUp;

        static bool UnderMountain(float x, float z) => underModel != null && underModel[Idx(z), Idx(x)];

        /// <summary>The model's top surface on a grid over its frame (x and z from -size/2 to size/2), -1 where it isn't.</summary>
        static float[,] ModelHeights(Mesh mesh, float fit, Vector3 centre)
        {
            var hf = new float[Hf, Hf];
            for (int j = 0; j < Hf; j++) for (int i = 0; i < Hf; i++) hf[j, i] = -1;
            var v = mesh.vertices.Select(p => (p - centre) * fit).ToArray();
            var t = mesh.triangles;
            const float W = 1000f, g = W / Hf;
            float G(float x) => (x + W / 2) / g - 0.5f;
            for (int k = 0; k < t.Length; k += 3)
            {
                Vector3 a = v[t[k]], b = v[t[k + 1]], c = v[t[k + 2]];
                float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(det) < 1e-6f) continue;
                int i0 = Mathf.Max(0, Mathf.CeilToInt(G(Mathf.Min(a.x, b.x, c.x)))), i1 = Mathf.Min(Hf - 1, Mathf.FloorToInt(G(Mathf.Max(a.x, b.x, c.x))));
                int j0 = Mathf.Max(0, Mathf.CeilToInt(G(Mathf.Min(a.z, b.z, c.z)))), j1 = Mathf.Min(Hf - 1, Mathf.FloorToInt(G(Mathf.Max(a.z, b.z, c.z))));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float x = -W / 2 + (i + 0.5f) * g, z = -W / 2 + (j + 0.5f) * g;
                        float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / det;
                        float l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / det;
                        float l3 = 1 - l1 - l2;
                        if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                        hf[j, i] = Mathf.Max(hf[j, i], l1 * a.y + l2 * b.y + l3 * c.y);
                    }
            }
            return hf;
        }

        static float ModelAt(float[,] hf, float x, float z)
        {
            int i = Mathf.FloorToInt((x + 500f) / 1000f * Hf), j = Mathf.FloorToInt((z + 500f) / 1000f * Hf);
            return i < 0 || j < 0 || i >= Hf || j >= Hf ? -1 : hf[j, i];
        }

        // ---------- where they go ----------

        struct Kind
        {
            public LandModel[] models; public string name; public int want, tries; public float lo, hi;
            public float squat, tall;                  // the height stretch's range
            public float rise, summit, maxGround, minGround, apart;      // at least rise over the ground there; summit and the ground at its middle at most this
            public bool besidePass;                    // put beside the main pass, so the bombers weave between them
            public bool ring;                          // in a ring round the Peak Maze's bowl
            public float zMin, zMax;                   // only this far north and south (0 and 0: anywhere)
        }

        /// <summary>The rocks the views are composed round: model, where (m), how wide (m), how tall for its width (1: as made), its turn.</summary>
        static readonly (LandModel model, float x, float z, float width, float tall, float yaw)[] Staged =
        {
            // the horn over the main valley, seen from the lake and the farmland
            (HornA, -1800, 3450, 3000, 1.00f, 20),
            // the walls either side of the lake
            (CragA, -1950, -1500, 1500, 0.95f, 200), (WallA, -1650, -2900, 1500, 0.75f, 80), (CragB, 1900, -1250, 1400, 0.95f, 30), (WallB, 1650, -2700, 1350, 0.70f, 100),
            // the Gate: the shoulders the viaduct's tunnels come out of
            (CragB, -560, 900, 1000, 0.60f, 110), (CragA, 1650, 950, 1000, 0.60f, 250),
            // the snowy range across the head of the valley and behind the High Pass
            (RangeA, -900, 7750, 2600, 1.10f, 5), (HornB, 2500, 6900, 2800, 0.95f, 60), (RangeB, -6400, 7000, 2600, 0.95f, 40),
        };

        static void PlaceMountains(float[,] h, bool[,] guard, List<Vector3> rail)
        {
            Peaks.Clear();
            underModel = new bool[Res, Res];
            modelTop = new float[Res, Res];
            modelUp = new float[Res, Res];
            for (int j = 0; j < Res; j++) for (int i = 0; i < Res; i++) modelTop[j, i] = float.MinValue;
            foreach (var m in RockModels) Load(m, true);
            if (RockModels.Any(m => m.near == null)) { Debug.LogWarning("OODA: no mountain mesh: the land is noise only."); return; }

            // more places they must not show: the railway, and near the sea
            int rr = Mathf.CeilToInt(RailGuard / Cell) + 1;
            for (int k = 0; k < rail.Count; k += 4)
            {
                if (InRailTunnel(rail[k])) continue;             // the rock stands right over a tunnel
                int ci = Idx(rail[k].x), cj = Idx(rail[k].z);
                for (int j = Mathf.Max(0, cj - rr); j <= Mathf.Min(Res - 1, cj + rr); j++)
                    for (int i = Mathf.Max(0, ci - rr); i <= Mathf.Min(Res - 1, ci + rr); i++)
                        if (Vector2.Distance(V(X(i), X(j)), V(rail[k].x, rail[k].z)) < RailGuard) guard[j, i] = true;
            }
            for (int j = 0; j < Res; j++)
                for (int i = 0; i < Res; i++)
                    if (Mathf.Max(Mathf.Abs(X(i)), Mathf.Abs(X(j))) > 8000f || Island.MainCoastM(X(i), X(j)) > -900) guard[j, i] = true;

            // and none over a town's or an airfield's pad or the slope down to it: the ground there is levelled now, as it
            // will be, so a big model whose middle is further off but whose flank reaches in is sunk under it (or left out)
            // instead of standing as a cliff over the pad
            foreach (var pad in Island.Pads)
            {
                float reach = (float)(pad.radiusM + pad.easeM) + 500f;
                for (int j = 0; j < Res; j++)
                    for (int i = 0; i < Res; i++)
                        if (pad.Distance(X(i), X(j)) < reach)
                        {
                            guard[j, i] = true;
                            h[j, i] = (float)Island.WithPads(X(i), X(j), h[j, i]);
                        }
            }

            // keep Adlerhorst Castle's eagle's-nest crag (1836, 5312) clear of mountain model skirts so the castle
            // stays proudly on the highest ground within 300 m
            {
                const float cx = 1836f, cz = 5312f, cr = 550f;
                int ci = Idx(cx), cj = Idx(cz), rc = Mathf.CeilToInt(cr / Cell) + 1;
                for (int j = Mathf.Max(0, cj - rc); j <= Mathf.Min(Res - 1, cj + rc); j++)
                    for (int i = Mathf.Max(0, ci - rc); i <= Mathf.Min(Res - 1, ci + rc); i++)
                        if ((X(i) - cx) * (X(i) - cx) + (X(j) - cz) * (X(j) - cz) < cr * cr) guard[j, i] = true;
            }

            // First the ones the views are staged round, where the design wants them (a copy still sinks to stay out of the
            // valleys); then the rest by kind, wherever there is room.
            var rnd = new System.Random(2026);
            foreach (var (model, x, z, width, tall, yaw) in Staged)
            {
                var k = new Kind { name = "staged", rise = 30, summit = 5500 };
                whyNot.Clear();
                if (!FindStage(h, guard, k, model, V(x, z), width, tall, yaw, out var p)) { Debug.LogWarning($"OODA: the staged {model.name} at ({x:F0}, {z:F0}) found no room: {string.Join(", ", whyNot.Keys)}."); continue; }
                Stamp(h, guard, p);
                Peaks.Add(p);
            }
            LandModel[] horns = { HornA, HornB, RangeA, RangeB }, ranges = { RangeA, RangeB, RangeB, WallA }, cliffs = { WallA, WallB, CragA, CragB }, crags = { CragA, CragB };
            var kinds = new[]
            {
                new Kind { models = horns,  name = "great",   want = 11, tries =  9000, lo = 2300, hi = 3700, squat = 0.70f, tall = 1.05f, rise = 200, summit = 4600, maxGround = 9999, minGround = 480, apart = 0.52f, zMin = 1500 },
                new Kind { models = horns,  name = "maze",    want =  9, tries =  9000, lo = 1500, hi = 2600, squat = 0.70f, tall = 1.10f, rise = 160, summit = 4200, maxGround = 9999, minGround = 480, apart = 0.45f, ring = true },
                new Kind { models = ranges, name = "pass",    want =  9, tries =  9000, lo = 1200, hi = 2100, squat = 0.65f, tall = 1.00f, rise = 130, summit = 3400, maxGround = 9999, minGround = 380, apart = 0.55f, besidePass = true },
                new Kind { models = cliffs, name = "cliff",   want = 30, tries = 16000, lo =  800, hi = 1700, squat = 0.55f, tall = 0.95f, rise =  90, summit = 2600, maxGround = 2100, minGround = 230, apart = 0.60f, zMin = -4600, zMax = 7800 },
                new Kind { models = crags,  name = "outcrop", want = 70, tries = 24000, lo =  170, hi =  520, squat = 0.35f, tall = 0.75f, rise =  25, summit = 1900, maxGround = 1500, minGround =  60, apart = 0.85f, zMin = -7600, zMax = 7000 },
            };
            float start = MainLength(NarrowFrom), total = MainLength();
            var maze = PeakMaze;
            foreach (var k in kinds)
            {
                int made = 0;
                whyNot.Clear();
                for (int t = 0; t < k.tries && made < k.want; t++)
                {
                    float w = Rand(rnd, k.lo, k.hi);
                    var pos = V(Rand(rnd, -7600f, 7600f), Rand(rnd, -7600f, 7600f));
                    if (k.besidePass)
                    {
                        Vector2 c = AlongMain(Rand(rnd, start, total - 300f), out Vector2 dir);
                        pos = c + V(dir.y, -dir.x) * (rnd.Next(2) == 0 ? -1 : 1) * (Rand(rnd, 0.35f, 0.55f) * w + 550f);
                    }
                    else if (k.ring)
                    {
                        float along = Rand(rnd, -(float)maze.halfLengthM * 1.05f, (float)maze.halfLengthM * 1.05f);
                        Vector2 d = ArenaDir(maze), across = V(d.y, -d.x);
                        pos = ArenaAt(maze, along) + across * (rnd.Next(2) == 0 ? -1 : 1) * Rand(rnd, 1500f, 2650f);
                    }
                    else if ((k.zMin != 0 && pos.y < k.zMin) || (k.zMax != 0 && pos.y > k.zMax)) continue;
                    // Keep big Mountain spires back from the eastern foothill taper so peaks descend naturally into Eastland
                    if (k.name != "outcrop" && pos.x > 6500f + 0.22f * (pos.y - 2500f)) continue;
                    var model = k.models[rnd.Next(k.models.Length)];
                    float s = w / model.size;
                    var p = new Peak
                    {
                        model = model, kind = k.name, width = w, yaw = Rand(rnd, 0f, 360f), pos = new Vector3(pos.x, 0, pos.y),
                        scale = new Vector3(s * Rand(rnd, 0.88f, 1.15f) * (rnd.Next(2) == 0 ? -1 : 1), s * Rand(rnd, k.squat, k.tall), s * Rand(rnd, 0.88f, 1.15f)),
                    };
                    if (Mathf.Abs(p.pos.x) > 7800f || Mathf.Abs(p.pos.z) > 7800f) continue;
                    if (guard[Idx(p.pos.z), Idx(p.pos.x)]) { Why("its middle in a valley"); continue; }
                    float minG = k.minGround;
                    if (h[Idx(p.pos.z), Idx(p.pos.x)] < minG) { Why("ground too low"); continue; }
                    if (h[Idx(p.pos.z), Idx(p.pos.x)] > k.maxGround) { Why("ground too high"); continue; }
                    if (Peaks.Any(q => Vector2.Distance(V(q.pos.x, q.pos.z), V(p.pos.x, p.pos.z)) < k.apart * (q.width + w) / 2)) { Why("on another"); continue; }
                    if (!FitPeak(h, guard, k, ref p, 3) || !FitPeak(h, guard, k, ref p, 1)) continue;
                    Stamp(h, guard, p);
                    Peaks.Add(p);
                    made++;
                }
                Debug.Log($"OODA: {made} of {k.want} {k.name} rocks found room" + (made < k.want ? " (the others: " + string.Join(", ", whyNot.Select(w => $"{w.Key} {w.Value}")) + ")." : "."));
            }
            Debug.Log($"OODA: {Peaks.Count} placed alpine peaks & foothills: " + string.Join(", ", Peaks.Take(16).Select(q => $"{q.kind} ({q.pos.x:F0}, {q.pos.z:F0}) {q.width:F0} m")) + ".");
        }

        /// <summary>The nearest place to a staged rock's spot that it fits: its own first, then rings round it out to 900 m, and
        /// if none will do, the same again a little smaller.</summary>
        static bool FindStage(float[,] h, bool[,] guard, Kind k, LandModel model, Vector2 at, float width, float tall, float yaw, out Peak p)
        {
            p = default;
            foreach (float size in new[] { 1f, 0.85f, 0.7f })
                for (float ring = 0; ring <= 900f; ring += 150f)
                    for (int a = 0; a < (ring > 0 ? 8 : 1); a++)
                    {
                        float s = width * size / model.size, t = a * Mathf.PI / 4;
                        var c = at + V(Mathf.Cos(t), Mathf.Sin(t)) * ring;
                        p = new Peak { model = model, kind = "staged", width = width * size, yaw = yaw, pos = new Vector3(c.x, 0, c.y), scale = new Vector3(s, s * tall, s) };
                        if (guard[Idx(c.y), Idx(c.x)]) { Why("its middle in a valley"); continue; }
                        if (FitPeak(h, guard, k, ref p, 3) && FitPeak(h, guard, k, ref p, 1)) return true;
                    }
            return false;
        }

        /// <summary>Visits the ground cells under a copy (every stride-th), with the model's height over its base there.</summary>
        static IEnumerable<(int i, int j, float rel)> Footprint(Peak p, int stride)
        {
            var inv = Quaternion.Euler(0, -p.yaw, 0);
            float rad = 0.72f * p.model.size * Mathf.Max(Mathf.Abs(p.scale.x), Mathf.Abs(p.scale.z));
            float unit = 1000f / p.model.size;
            int ci = Idx(p.pos.x), cj = Idx(p.pos.z), rc = Mathf.CeilToInt(rad / Cell) + 1;
            for (int j = Mathf.Max(0, cj - rc); j <= Mathf.Min(Res - 1, cj + rc); j += stride)
                for (int i = Mathf.Max(0, ci - rc); i <= Mathf.Min(Res - 1, ci + rc); i += stride)
                {
                    var d = inv * new Vector3(X(i) - p.pos.x, 0, X(j) - p.pos.z);
                    float m = ModelAt(p.model.hf, d.x / p.scale.x * unit, d.z / p.scale.z * unit);
                    if (m > 0.5f) yield return (i, j, m * p.scale.y);
                }
        }

        /// <summary>Sets the copy's base: on the lower ground round it, then down as far as it must go to stay under the ground
        /// in the guarded cells. False if that sinks it more than 40 %, takes it over the kind's summit, or leaves it hardly
        /// higher than the ground already there.</summary>
        static bool FitPeak(float[,] h, bool[,] guard, Kind k, ref Peak p, int stride)
        {
            var ground = new List<float>();
            float limit = float.MaxValue, peak = 0, underPeak = 0;
            foreach (var (i, j, rel) in Footprint(p, stride))
            {
                ground.Add(h[j, i]);
                if (guard[j, i]) limit = Mathf.Min(limit, h[j, i] - 15f - rel);
                if (rel > peak) { peak = rel; underPeak = h[j, i]; }
            }
            if (ground.Count < 20) return Why("off the land");
            ground.Sort();
            float natural = ground[ground.Count / 10] - 20f;
            float b = Mathf.Min(natural, limit);
            if (natural - b > peak * 0.4f) return Why("would sink too far");
            if (b + peak > k.summit) return Why("too tall");
            if (b + peak - underPeak < k.rise) return Why("too low");
            p.pos.y = b;
            return true;
        }

        static readonly Dictionary<string, int> whyNot = new Dictionary<string, int>();
        static bool Why(string reason) { whyNot[reason] = whyNot.TryGetValue(reason, out int n) ? n + 1 : 1; return false; }

        static void Stamp(float[,] h, bool[,] guard, Peak p)
        {
            var over = new Dictionary<(int i, int j), float>();
            foreach (var (i, j, rel) in Footprint(p, 1))
            {
                float surf = p.pos.y + rel;
                if (surf > h[j, i] + 3f) underModel[j, i] = true;
                if (surf > modelTop[j, i])
                {
                    modelTop[j, i] = surf;
                    modelUp[j, i] = rel / Mathf.Max(1f, p.model.top * p.scale.y);
                }
                over[(i, j)] = surf;
            }
            // The ground is raised to just under the model, so the battle's ground check and the AI see it: under the lowest of
            // the model round each cell, because a cliff is far steeper than the 20 m ground mesh, whose slope would stand out
            // through the rock's foot.
            foreach (var c in over)
            {
                var (i, j) = c.Key;
                if (guard[j, i]) continue;
                float low = c.Value;
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                        low = Mathf.Min(low, over.TryGetValue((i + di, j + dj), out float s) ? s : float.MinValue);
                if (low > float.MinValue) h[j, i] = Mathf.Max(h[j, i], low - 6f);
            }
        }

    }
}
