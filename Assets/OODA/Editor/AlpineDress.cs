using System.Collections.Generic;
using System.Linq;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.EditorTools
{
    /// <summary>
    /// What the ground is dressed in, decided from its shape alone (no Unity objects, so Tools~/WorldPreview draws the same
    /// thing): the six ground colours, where the trees stand, where the farmhouses and the village's chalets go, and the
    /// little stone bridges over the river. AlpineWorld lays them out in the scene.
    /// </summary>
    internal static partial class AlpineWorld
    {
        // ---------- the ground colours ----------
        // 0 meadow, 1 forest, 2 rock, 3 snow, 4 ripe wheat (rows along the field), 5 fresh pasture, 6 the volcano's ash and basalt,
        // 7 young green grain. Toon: narrow steps between flat colours. 8 layers draw in the same two terrain passes as 5 to 8.

        public const int CoverLayers = 8;

        /// <summary>How much of each ground colour a point has (they add up to 1).</summary>
        static void GroundCover(float[,] h, float x, float z, float[] w)
        {
            float y = SampleArr(h, x, z);
            float slope = Slope(h, x, z);
            float s = SouthOf(x, z), n = NorthOf(x, z);
            float jitter = 185f * (Mathf.PerlinNoise(x * 0.0021f + 1, z * 0.0021f + 4) - 0.5f);
            float snowLine = Mathf.Lerp(1750f, 1500f, n) + jitter;
            float snowW = Step(snowLine - 150, snowLine + 90, y) * (1 - Step(55, 68, slope));
            float rockW = Mathf.Max(Step(RockSlope - 3, RockSlope + 8, slope), Step(snowLine - 320, snowLine - 60, y)) * (1 - snowW);
            float forestW = ForestShare(x, z, y, slope, s, jitter) * (1 - rockW) * (1 - snowW);
            // the farmland's patchwork eases gently up low-elevation valleys and fades softly into alpine meadow
            float farmW = Step(0.22f, 0.72f, s) * (1 - Step(7, 13, slope)) * (1 - Step(320, 480, y)) * (1 - forestW) * (1 - rockW) * (1 - snowW);
            if (RiverNear(x, z)) farmW = 0;
            farmW *= Step(0f, 150f, (float)City.BoundaryM(x, z));
            float inland = (float)Horseshoe.InlandM(x, z);
            farmW *= Step(60f, 160f, inland);
            // the patchwork gives way to plain meadow before the terrain's edge (the land past it has none), along a wandering line
            farmW *= Step(250f, 900f, 10000f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) + 900f * (Mathf.PerlinNoise(x * 0.0011f + 7, z * 0.0011f + 3) - 0.5f));
            int patch = FieldPatch(x, z, out _);
            float meadowW = Mathf.Max(0, 1 - snowW - rockW - forestW - farmW);
            float ashW = (float)Horseshoe.AshAt(x, z);
            snowW *= 1 - ashW; rockW *= 1 - ashW; forestW *= 1 - ashW; farmW *= 1 - ashW; meadowW *= 1 - ashW;
            for (int k = 0; k < CoverLayers; k++) w[k] = 0;
            w[0] = meadowW + (patch == 0 ? farmW : 0);
            w[1] = forestW; w[2] = rockW; w[3] = snowW;
            w[4] = patch == 1 || patch == 3 ? farmW : 0;
            w[5] = patch == 2 ? farmW : 0;
            w[6] = ashW;
            w[7] = patch == 4 ? farmW : 0;
            // low ground back from the beach is pasture, which the shader keeps green: the city and the lagoon's shore stand
            // on land only a few metres up, and it would all be sand
            float low = (1 - Step(14f, 24f, y)) * Step(90f, 200f, inland) * w[0];
            w[0] -= low; w[5] += low;
        }

        /// <summary>The slope where bare rock starts (it is all rock 7 degrees steeper); lets pine blankets hug valley shoulders while sheer cliffs stay bare rock.</summary>
        const float RockSlope = 40f;

        /// <summary>
        /// How much of a point is pine forest, before rock and snow take their share: contour-hugging forest belts
        /// climbing up valley shoulders to the alpine tree line (~1150 to 1350 m), with open meadow clearings.
        /// </summary>
        static float ForestShare(float x, float z, float y, float slope, float s, float jitter, bool hill = false)
        {
            float clumpLo = Mathf.Lerp(0.23f, 0.56f, s);
            float forestLo = hill ? 45f : Mathf.Lerp(24f, 40f, s);
            return Step(forestLo, forestLo + 75, y) * (1 - Step(1150 + jitter, 1350 + jitter, y)) * (1 - Step(RockSlope - 3, RockSlope + 3, slope))
                   * Step(150f, 800f, 10000f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) + 900f * (Mathf.PerlinNoise(x * 0.0011f + 7, z * 0.0011f + 3) - 0.5f))   // thins out before the terrain's edge: the land past it has no trees
                   * Step(clumpLo, clumpLo + 0.10f, Mathf.PerlinNoise(x * 0.0010f + 7, z * 0.0010f + 3));
        }

        /// <summary>Which field a point of the farmland is in: 0 meadow, 1 ripe wheat, 2 pasture, 3 ripe wheat with its rows
        /// across, 4 young green grain; edge is how far it is from the field's nearest side, m. The fields follow gently
        /// curving contour bands rather than a rigid checkerboard.</summary>
        static int FieldPatch(float x, float z, out float edge)
        {
            const float A = 17f * Mathf.Deg2Rad, W = 380f, D = 250f;
            float u = x * Mathf.Cos(A) - z * Mathf.Sin(A), v = x * Mathf.Sin(A) + z * Mathf.Cos(A);
            // Smooth multi-scale organic warp so field hedgerows curve naturally along coastal hills & river bends
            float wu = u + 190f * (Mathf.PerlinNoise(x * 0.00048f + 3.1f, z * 0.00048f + 8.7f) - 0.5f);
            float wv = v + 180f * (Mathf.PerlinNoise(x * 0.00052f + 14.3f, z * 0.00052f + 2.4f) - 0.5f) + 65f * Mathf.Sin(u / 1050f);
            int cu = Mathf.FloorToInt(wu / W), cv = Mathf.FloorToInt(wv / D);
            float fu = wu - cu * W, fv = wv - cv * D;
            edge = Mathf.Min(Mathf.Min(fu, W - fu), Mathf.Min(fv, D - fv));
            uint k = (uint)(cu * 73856093) ^ (uint)(cv * 19349663);
            k ^= k >> 13; k *= 0x5bd1e995; k ^= k >> 15;
            float r = (k % 1000) / 1000f;
            // More lush green meadow & young clover mixed with warm golden wheat patches (natural pastoral balance)
            return r < 0.30f ? 0 : r < 0.48f ? 1 : r < 0.60f ? 3 : r < 0.80f ? 4 : 2;
        }

        /// <summary>Whether the river's water shows at point k: not inside a lake (its water is there already), not at the sea, and
        /// only where both banks stand over it, so it never floats over the ground.</summary>
        static bool RiverWet(float[,] h, List<RiverPoint> r, int k)
        {
            var rp = r[k];
            if (InLakeWater(rp.p.x, rp.p.y) || rp.surface < 0.5f) return false;
            if (InLake(rp.p.x, rp.p.y)) return true;   // by a lake's shore the banks fall away into it: the water runs on to meet the lake's
            Vector2 dir = (r[Mathf.Min(k + 1, r.Count - 1)].p - r[Mathf.Max(k - 1, 0)].p).normalized, across = V(dir.y, -dir.x);
            float off = rp.half + 14f;
            return SampleArr(h, rp.p.x + across.x * off, rp.p.y + across.y * off) > rp.surface + 0.3f
                && SampleArr(h, rp.p.x - across.x * off, rp.p.y - across.y * off) > rp.surface + 0.3f;
        }

        /// <summary>Under a lake's own water (its mesh reaches 1.12 of its shore): the river's ribbon stops here, overlapping it a little.</summary>
        static bool InLakeWater(float x, float z) => Lakes.Any(l => LakeR(l, x, z) < 1.1f);

        static bool[,] riverNear;
        static bool RiverNear(float x, float z) => riverNear != null && riverNear[Idx(z), Idx(x)];

        // ---------- trees ----------

        struct TreeSpot { public float x, y, z, scale, tall, yaw; public int kind; }   // kind 0 round, 1 tall, 2 pine; y its foot

        /// <summary>The forest's trees stand on a jittered grid this far apart (m): with the pines 1.3 to 2.1 times the model
        /// (21 to 34 m tall, 8 to 13 m across, like real spruce and fir), their crowns nearly touch.</summary>
        public const float ForestGap = 15f;

        /// <summary>
        /// The trees. The forest is dense: a tree on every cell of a jittered grid ForestGap apart wherever there is forest,
        /// thinning out at its edges. On open ground the forest is the ground's forest colour (GroundCover). On the models,
        /// the grass hills and the mountains, the trees stand on the model's own surface, up its lower slopes to the tree line
        /// wherever it is no steeper than the forest climbs. In the mountains it is all pines; the woods of the farmland in the
        /// south are leafy. Then the scattered trees: in the meadows, up past the forest, and on the farmland hedgerows along the
        /// fields' sides.
        /// </summary>
        static List<TreeSpot> TreeSpots(float[,] h, List<Vector3> rail)
        {
            var rnd = new System.Random(23);
            var trees = new List<TreeSpot>();
            var w = new float[CoverLayers];
            // what shows: the ground, or a model's surface over it
            var top = (float[,])h.Clone();
            if (modelTop != null)
                for (int j = 0; j < Res; j++) for (int i = 0; i < Res; i++) top[j, i] = Mathf.Max(h[j, i], modelTop[j, i]);
            float half = Size * 0.46f;
            int cells = Mathf.FloorToInt(2 * half / ForestGap);
            for (int cj = 0; cj < cells; cj++)
                for (int ci = 0; ci < cells; ci++)
                {
                    float x = -half + (ci + 0.1f + 0.8f * (float)rnd.NextDouble()) * ForestGap;
                    float z = -half + (cj + 0.1f + 0.8f * (float)rnd.NextDouble()) * ForestGap;
                    double keep = rnd.NextDouble(), pick = rnd.NextDouble(), size = rnd.NextDouble(), yaw = rnd.NextDouble();
                    float ground = SampleArr(h, x, z), y = SampleArr(top, x, z);
                    if (y < 12 || y > 1500 || Horseshoe.AshAt(x, z) > 0.5) continue;
                    float s = SouthOf(x, z), n = NorthOf(x, z);
                    float share;
                    bool onModel = y > ground + 2f;
                    if (onModel)
                    {
                        // on a model: its own slope and height decide; the snow and bare rock on it are its own texture
                        float jitter = 120f * (Mathf.PerlinNoise(x * 0.003f + 1, z * 0.003f + 4) - 0.5f);
                        // not on a mountain's upper part (its snow and bare rock), and less steep than on open ground: the
                        // model has cliffs finer than the 20 m it is sampled at
                        float up = modelUp[Idx(z), Idx(x)];
                        share = ForestShare(x, z, y, Slope(top, x, z) + 6f, s, jitter, true) * (1 - Step(0.25f, 0.35f, up));
                        y -= 1.5f;   // sunk a little: the surface between the samples may dip
                    }
                    else { GroundCover(h, x, z, w); share = w[1]; }
                    // the edges thin out, and a fine noise opens small gaps inside, so it isn't a carpet
                    float dense = share * Mathf.Lerp(0.7f, 1.15f, Mathf.PerlinNoise(x * 0.011f + 2, z * 0.011f + 9));
                    if (keep >= dense) continue;
                    if (InTown(x, z) || InLake(x, z) || RiverNear(x, z) || InVillage(x, z) || NearRail(rail, x, z, 25f)) continue;
                    float broad = Step(0.35f, 0.7f, s) * 0.7f;   // leafy woods only on the farmland
                    int kind = pick >= broad ? 2 : pick < broad * 0.75f ? 0 : 1;
                    float sc = kind == 2 ? 1.3f + (float)size * 0.8f : 0.9f + (float)size * 0.6f;
                    trees.Add(new TreeSpot { x = x, y = y, z = z, scale = sc * Rand(rnd, 0.95f, 1.15f), tall = sc, yaw = (float)yaw * Mathf.PI * 2, kind = kind });
                }
            int forest = trees.Count;

            for (int tries = 0, more = 0; tries < 360000 && more < 15000; tries++)
            {
                float x = ((float)rnd.NextDouble() - 0.5f) * Size * 0.92f, z = ((float)rnd.NextDouble() - 0.5f) * Size * 0.92f;
                float y = SampleArr(h, x, z);
                float s = SouthOf(x, z), n = NorthOf(x, z);
                if (y < 14 || y > Mathf.Lerp(1500f, 1400f, n) || Slope(h, x, z) > RockSlope) continue;
                float clump = Mathf.PerlinNoise(x * 0.0014f + 7, z * 0.0014f + 3);
                // keep the towns' and airfields' level ground clear, and frame the lake with groves
                if (Island.Pads.Any(p => p.Distance(x, z) < p.radiusM + 60) || City.BoundaryM(x, z) < 60 || Horseshoe.AshAt(x, z) > 0.4) continue;
                bool lakeGrove = LakeR(Lakes[0], x, z) < 2.4f && y < 150f && clump > 0.48f;
                bool farm = s > 0.6f && y < 450f;
                if (lakeGrove)
                {
                    if (rnd.NextDouble() < 0.35) continue;
                }
                else if (farm)
                {
                    FieldPatch(x, z, out float edge);
                    bool hedge = edge < 9f && rnd.NextDouble() < 0.55;
                    bool wood = clump > 0.64f;
                    if (!hedge && !wood) continue;
                }
                else
                {
                    if (y < 24f) continue;
                    GroundCover(h, x, z, w);
                    if (w[1] > 0.3f) continue;   // the forest has its own
                    if (w[0] < 0.5f && y < 1550f) continue;   // the meadows and clearings, and the high ground past the tree line
                    if (rnd.NextDouble() < 0.45) continue;
                }
                if (NearRail(rail, x, z, 25f) || InTown(x, z) || UnderMountain(x, z) || InLake(x, z) || RiverNear(x, z) || InVillage(x, z)) continue;
                float sc = 0.78f + (float)rnd.NextDouble() * 0.72f;
                // lake groves mix lush leafy trees with tall cypress/pines; mountains keep alpine pines
                int kind = farm ? (rnd.NextDouble() < 0.72 ? 0 : 1)
                         : lakeGrove ? (rnd.NextDouble() < 0.45 ? 0 : 2)
                         : rnd.NextDouble() < 0.3f * (1 - Mathf.InverseLerp(300f, 600f, y)) ? 0 : 2;
                if (kind == 2) sc *= 1.3f;
                trees.Add(new TreeSpot { x = x, y = y, z = z, scale = sc, tall = sc * (0.9f + (float)rnd.NextDouble() * 0.3f), yaw = (float)rnd.NextDouble() * Mathf.PI * 2, kind = kind });
                more++;
            }
            ForestTrees = forest;
            return trees;
        }

        /// <summary>How many of the last TreeSpots stand in the forest (the rest are scattered).</summary>
        static int ForestTrees;

        // ---------- the village, the farmhouses ----------

        struct HouseSpot { public Vector3 pos; public float yaw, size; }

        /// <summary>The village: on the flat at the north end of the chalet lake, between its shore and the railway's viaduct, either side of the river.</summary>
        static readonly Vector2 VillageCentre = V(-1700, 5480);
        static readonly Vector2 VillageRadii = V(330, 300);
        static bool InVillage(float x, float z) { float ex = (x - VillageCentre.x) / VillageRadii.x, ez = (z - VillageCentre.y) / VillageRadii.y; return ex * ex + ez * ez < 1.2f; }
        /// <summary>The church: on the village's east side, its tower to the north.</summary>
        static readonly Vector2 ChurchAt = V(-1550, 5530);

        /// <summary>The square, with its fountain: on the west bank, clear of the river.</summary>
        static readonly Vector2 SquareAt = V(-1800, 5490);

        /// <summary>The village's chalets: 26 copies close together, most round the square on the west bank and the rest round the
        /// church on the east, each facing its square or church, turned to the street a little differently.</summary>
        static List<HouseSpot> VillageSpots(float[,] h, List<Vector3> rail)
        {
            var rnd = new System.Random(5);
            var placed = new List<HouseSpot>();
            for (int tries = 0; tries < 6000 && placed.Count < 26; tries++)
            {
                bool bySquare = placed.Count % 3 != 2;   // two in three round the square
                Vector2 c = bySquare ? SquareAt : ChurchAt;
                float a = Rand(rnd, 0, Mathf.PI * 2), r = Mathf.Lerp(0.3f, 1f, (float)rnd.NextDouble());
                var p = c + V(Mathf.Cos(a), Mathf.Sin(a)) * (bySquare ? 190f : 150f) * r;
                if (Vector2.Distance(p, SquareAt) < 52f || Vector2.Distance(p, ChurchAt) < 42f) continue;
                if (placed.Any(q => Vector2.Distance(p, V(q.pos.x, q.pos.z)) < 24f)) continue;
                if (RiverNear(p.x, p.y) || InLake(p.x, p.y) || NearRail(rail, p.x, p.y, 40f) || Slope(h, p.x, p.y) > 10) continue;
                float yaw = Mathf.Atan2(c.x - p.x, c.y - p.y) * Mathf.Rad2Deg + Rand(rnd, -20f, 20f);
                placed.Add(new HouseSpot { pos = new Vector3(p.x, SampleArr(h, p.x, p.y), p.y), yaw = yaw, size = Rand(rnd, 0.85f, 1.15f) });
            }
            return placed;
        }

        /// <summary>Farmhouses: single chalets dotted over the green slopes of the middle and the farmland, each with room round it.</summary>
        static List<HouseSpot> FarmSpots(float[,] h, List<Vector3> rail)
        {
            var rnd = new System.Random(77);
            var placed = new List<HouseSpot>();
            for (int tries = 0; tries < 40000 && placed.Count < 70; tries++)
            {
                float x = Rand(rnd, -8000f, 4500f), z = Rand(rnd, -10400f, 6500f);
                float y = SampleArr(h, x, z);
                if (y < 10f || y > 900f || Slope(h, x, z) > 12f) continue;
                if (City.BoundaryM(x, z) < 200 || Island.Pads.Any(p => p.Distance(x, z) < p.radiusM + p.easeM + 50)) continue;
                if (InTown(x, z) || InVillage(x, z) || InLake(x, z) || RiverNear(x, z) || UnderMountain(x, z) || NearRail(rail, x, z, 60f)) continue;
                if (MainDistance(x, z, out _) < 200f) continue;        // off the bombers' pass
                if (placed.Any(q => Vector2.Distance(V(x, z), V(q.pos.x, q.pos.z)) < 420f)) continue;
                placed.Add(new HouseSpot { pos = new Vector3(x, y, z), yaw = Rand(rnd, 0f, 360f), size = Rand(rnd, 0.9f, 1.2f) });
            }
            return placed;
        }

        // ---------- the river's stone bridges ----------

        struct BridgeSpot { public Vector3 at; public float yaw, span; }

        /// <summary>Little stone arch bridges over the river: in the village, over the rapids under the lake, and on the farmland (where the river is clear of the lake and the sea).</summary>
        static List<BridgeSpot> RiverBridges(float[,] h)
        {
            var r = River();
            var spots = new List<BridgeSpot>();
            foreach (float wantZ in new[] { 5480f, 3150f, -6050f })
            {
                int best = -1;
                for (int k = 2; k + 2 < r.Count; k++)
                    if (best < 0 || Mathf.Abs(r[k].p.y - wantZ) < Mathf.Abs(r[best].p.y - wantZ)) best = k;
                var rp = r[best];
                Vector2 dir = (r[best + 2].p - r[best - 2].p).normalized;
                if (InLake(rp.p.x, rp.p.y)) continue;
                // the deck runs across the river: forward (Unity's +z, turned by yaw) is (dir.y, -dir.x)
                float yaw = Mathf.Atan2(dir.y, -dir.x) * Mathf.Rad2Deg;
                spots.Add(new BridgeSpot { at = new Vector3(rp.p.x, rp.surface, rp.p.y), yaw = yaw, span = 2 * rp.half + 18f });
            }
            return spots;
        }
    }
}
