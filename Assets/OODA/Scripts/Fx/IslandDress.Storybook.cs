using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Fx
{
    /// <summary>
    /// Storybook world landmarks inspired by illustrated Alpine &amp; desert landscapes, built cleanly at run time
    /// inside IslandDress (zero scene merge conflicts, lightweight static vertex-coloured meshes):
    /// - Chalet Lake's pine-crowned emerald islet, lakeside docks, boathouses, and storybook sailboats.
    /// - Towering Alpine waterfalls with turquoise-white cascade sheets and foaming plunge pools (two
    ///   over the lake, one off the headwall, one down the rock wall behind the city).
    /// - Vermilion arched river bridge flanked by crimson autumn-blossom maple groves near Chalet Village.
    /// - Monument Valley flat-topped sandstone buttes, a ruined desert fortress, saguaro cacti,
    ///   and curved desert date palms across the golden desert &amp; Red Canyon approaches.
    /// - Storybook red-roofed airfield control towers and red-and-white striped windsocks.
    /// </summary>
    public partial class IslandDress
    {
        static readonly Color32 VermilionBridge = C(0xc93524);
        static readonly Color32 VermilionDark = C(0x8f2218);
        static readonly Color32 BlossomA = C(0xb8492c);
        static readonly Color32 BlossomB = C(0xd08a3c);
        static readonly Color32 PineStoryA = C(0x1f6e36);
        static readonly Color32 PineStoryB = C(0x2f873e);
        static readonly Color32 PineStoryC = C(0x4ba33c);
        static readonly Color32 MeadowStory = C(0x72bd34);
        static readonly Color32 CliffWarm = EastlandScape.Stone(EastlandScape.Hex(0xc49c78));
        static readonly Color32 MesaRed = EastlandScape.Stone(EastlandScape.Hex(0xd65b2b));
        static readonly Color32 MesaBand = EastlandScape.Stone(EastlandScape.Hex(0xeb8d44));
        static readonly Color32 MesaBase = EastlandScape.Stone(EastlandScape.Hex(0x9e3b24));
        static readonly Color32 CitadelSand = EastlandScape.Stone(EastlandScape.Hex(0xd9b27c));
        static readonly Color32 CitadelShade = EastlandScape.Stone(EastlandScape.Hex(0xb88b5a));
        static readonly Color32 CactusGreen = C(0x3a8542);
        static readonly Color32 CactusDark = C(0x276130);
        static readonly Color32 PalmFrond = C(0x43963c);
        static readonly Color32 FallsWater = C(0xa9d3e0);
        static readonly Color32 FallsFoam = C(0xf4fbff);
        static readonly Color32 FallsMist = C(0xe2f6ff);
        static readonly Color32 SockRed = C(0xd93224);
        static readonly Color32 SockWhite = C(0xfaf8f2);

        /// <summary>Builds all storybook Alpine, waterfall, blossom-bridge, and Monument Valley desert landmarks.</summary>
        void StorybookLandmarks(Material land)
        {
            var p = new EastlandScape.Part();
            ChaletLakeStorybook(p);
            AlpineWaterfalls(p);
            VermilionBridgeAndBlossoms(p);
            MonumentDesertAndOasis(p);
            StorybookWindsocks(p);
            Add("Storybook Landmarks", p, land, true);
        }

        /// <summary>Chalet Lake's pine-crowned emerald islet, lakeside wooden jetties, red-roofed boathouses, and sailboats.</summary>
        void ChaletLakeStorybook(EastlandScape.Part p)
        {
            // the lake's middle, and its water's height
            const float LX = (float)Horseshoe.LakeX, LZ = (float)Horseshoe.LakeZ;
            float lakeY = (float)Horseshoe.LakeM;
            var lakesObj = GameObject.Find("Lakes");
            if (lakesObj != null)
            {
                var mf = lakesObj.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    float bestD = float.MaxValue;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        float d = (v.x - LX) * (v.x - LX) + (v.z - LZ) * (v.z - LZ);
                        if (d < bestD) { bestD = d; lakeY = v.y; }
                    }
                }
            }

            // 1. Charming pine-crowned turquoise-lake islet, west of the lake's middle
            Vector3 isle = new Vector3(LX - 120f, lakeY, LZ + 10f);
            EastlandScape.Tower(p, isle, 72f, 56f, -18f, 4.5f, 9, CliffWarm);
            EastlandScape.Tower(p, isle, 58f, 38f, 3.5f, 11.5f, 9, MeadowStory);
            EastlandScape.Tower(p, isle + new Vector3(14f, 0f, -8f), 32f, 14f, 9f, 18.5f, 7, MeadowStory);
            // Tiny red-roofed shrine/boathouse on the islet crown + cluster of storybook pine trees
            Shed(p, isle + new Vector3(8f, 16.5f, -5f), 25f, 8.5f, 6f, 4.5f, 3.6f, PlasterWall, TerraRoof);
            for (int k = 0; k < 11; k++)
            {
                float a = k * Mathf.PI * 2f / 11f + 0.3f;
                float r = 16f + (k % 3) * 11f;
                float py = lakeY + (r < 24f ? 13f : 7.5f);
                AddStoryPine(p, new Vector3(isle.x + Mathf.Cos(a) * r, py, isle.z + Mathf.Sin(a) * r), 1.05f + (k % 3) * 0.25f, k);
            }

            // 2. Lakeside wooden piers & sailboats along Chalet Lake's eastern & northern shore near Chalet Village
            float[] dockZs = { LZ + 380f, LZ + 160f, LZ - 90f };
            for (int k = 0; k < dockZs.Length; k++)
            {
                float dz = dockZs[k];
                // Scan east from lake centre to find the shoreline where ground rises above lakeY
                float sx = LX + 320f;
                bool found = false;
                for (float x = LX + 60f; x <= LX + 760f; x += 10f)
                {
                    if (GroundY(x, dz) >= lakeY + 0.6f) { sx = x; found = true; break; }
                }
                if (!found) continue;
                float x0 = sx + 10f, x1 = sx - 58f, py = lakeY + 1.6f, hw = 4.2f;
                p.Quad(new Vector3(x0, py, dz - hw), new Vector3(x0, py, dz + hw), new Vector3(x1, py, dz + hw), new Vector3(x1, py, dz - hw), Vector3.up, PierWood);
                for (float px = x0 - 10f; px >= x1 + 4f; px -= 16f)
                {
                    EastlandScape.Box(p, px, dz - hw + 0.6f, 0.5f, 0.5f, lakeY - 5f, py + 0.5f, PierPost, true);
                    EastlandScape.Box(p, px, dz + hw - 0.6f, 0.5f, 0.5f, lakeY - 5f, py + 0.5f, PierPost, true);
                }
                Shed(p, new Vector3(sx + 16f, GroundY(sx + 16f, dz + 11f), dz + 11f), -90f, 10f, 7f, 4.8f, 3.4f, PlasterWall, TerraRoof);
                AddBoat(p, new Vector3(x1 - 24f, lakeY + 0.2f, dz + (k % 2 == 0 ? 18f : -18f)), 110f + k * 42f, 0.92f, k % 2 == 0 ? BoatHullB : BoatHullA, true);
            }
            // Extra sailboats gliding across turquoise Chalet Lake
            AddBoat(p, new Vector3(LX - 190f, lakeY + 0.2f, LZ + 230f), 35f, 0.95f, BoatHullA, true);
            AddBoat(p, new Vector3(LX + 90f, lakeY + 0.2f, LZ - 300f), 195f, 0.90f, BoatHullC, true);
            AddBoat(p, new Vector3(LX - 40f, lakeY + 0.2f, LZ + 380f), 275f, 0.88f, BoatHullB, true);
        }

        /// <summary>Four dramatic Alpine waterfalls tumbling down mountain cliffs into foaming plunge pools.</summary>
        void AlpineWaterfalls(EastlandScape.Part p)
        {
            // down the steep west wall over the lake
            AddCliffWaterfall(p, new Vector2(-3150f, 4700f), new Vector2(-2760f, 4660f), 36f, 340f);
            AddCliffWaterfall(p, new Vector2(-3120f, 3700f), new Vector2(-2780f, 3760f), 30f, 320f);
            // off the headwall's east side into the high valley
            AddCliffWaterfall(p, new Vector2(60f, 6350f), new Vector2(-420f, 6400f), 34f, 330f);
            // and down the rock wall straight behind the city
            AddCliffWaterfall(p, new Vector2(-5120f, 650f), new Vector2(-4830f, 640f), 40f, 420f);
        }

        /// <summary>Traces a waterfall down actual terrain from highPt toward poolPt so it hugs the cliff cleanly.</summary>
        static void AddCliffWaterfall(EastlandScape.Part p, Vector2 highPt, Vector2 poolPt, float widthM, float maxDropM)
        {
            float yTop = GroundY(highPt.x, highPt.y);
            float yBot = GroundY(poolPt.x, poolPt.y);
            if (yTop - yBot < 45f) return;
            yTop = Mathf.Min(yTop, yBot + maxDropM);

            const int Segs = 10;
            Vector2 dir = (poolPt - highPt).normalized;
            Vector2 side = new Vector2(-dir.y, dir.x);
            Vector3 prevL = Vector3.zero, prevR = Vector3.zero;
            for (int k = 0; k <= Segs; k++)
            {
                float u = k / (float)Segs;
                Vector2 q = Vector2.Lerp(highPt, poolPt, u);
                float hw = widthM * 0.5f * Mathf.Lerp(0.68f, 1.25f, u);
                float gy = Mathf.Max(GroundY(q.x, q.y), Mathf.Max(GroundY(q.x - side.x * hw, q.y - side.y * hw), GroundY(q.x + side.x * hw, q.y + side.y * hw)));
                float y = Mathf.Max(gy + 6.5f, Mathf.Lerp(yTop, yBot + 2f, Mathf.Pow(u, 0.92f)));
                Vector3 c = new Vector3(q.x, y, q.y);
                Vector3 s3 = new Vector3(side.x, 0f, side.y);
                Vector3 L = c - s3 * hw, R = c + s3 * hw;
                if (k > 0)
                {
                    Vector3 n = Vector3.Cross(R - L, L - prevL).normalized;
                    if (n.y < 0) n = -n;
                    p.Quad(prevL, prevR, R, L, n, FallsWater);
                    // white strands down the sheet, no two as wide or as bright, each breaking off and starting again
                    // (a cyan ribbon with one white stripe read as paint, not water)
                    const int Strands = 7;
                    for (int m = 0; m < Strands; m++)
                    {
                        if (Eastland.Hash(m * 31 + k * 7, 53) < 0.22) continue;
                        float at0 = (m + 0.15f + 0.3f * (float)Eastland.Hash(m * 13, k + 3)) / Strands, at1 = at0 + (0.35f + 0.5f * (float)Eastland.Hash(m * 17, k + 9)) / Strands;
                        float bt0 = (m + 0.15f + 0.3f * (float)Eastland.Hash(m * 13, k + 2)) / Strands, bt1 = bt0 + (0.35f + 0.5f * (float)Eastland.Hash(m * 17, k + 8)) / Strands;
                        Vector3 lift = n * (0.8f + 0.5f * (m % 3));
                        p.Quad(Vector3.Lerp(prevL, prevR, bt0) + lift, Vector3.Lerp(prevL, prevR, bt1) + lift, Vector3.Lerp(L, R, at1) + lift, Vector3.Lerp(L, R, at0) + lift, n, m % 2 == 0 ? FallsFoam : FallsMist);
                    }
                }
                prevL = L; prevR = R;
            }
            // Billowing mist & foam puffs at the plunge pool
            Vector3 foot = new Vector3(poolPt.x, yBot + 4f, poolPt.y);
            for (int m = -2; m <= 2; m++)
            {
                Vector3 s3 = new Vector3(side.x, 0f, side.y);
                AddPuffBall(p, foot + s3 * (m * widthM * 0.24f) + Vector3.up * (m % 2 == 0 ? 7f : 4f), widthM * 0.36f, widthM * 0.24f, m == 0 ? FallsFoam : FallsMist);
            }
        }

        /// <summary>Vermilion arched bridge over the turquoise Alpine river near Chalet Village, framed by crimson blossom maples (Image 1).</summary>
        void VermilionBridgeAndBlossoms(EastlandScape.Part p)
        {
            float bx = -1652f, bz = 5110f;
            float gy = GroundY(bx, bz);
            float bankY = Mathf.Max(GroundY(bx - 42f, bz), GroundY(bx + 42f, bz));
            float deckBase = Mathf.Max(gy + 6f, bankY + 1.5f);
            const float HalfSpan = 36f, Width = 8.5f, ArchRise = 7.5f;
            const int Segs = 10;

            Vector3 prevA = Vector3.zero, prevB = Vector3.zero;
            for (int k = 0; k <= Segs; k++)
            {
                float u = k / (float)Segs;
                float x = bx + Mathf.Lerp(-HalfSpan, HalfSpan, u);
                float arch = Mathf.Sin(u * Mathf.PI) * ArchRise;
                float y = deckBase + arch;
                Vector3 a = new Vector3(x, y, bz - Width * 0.5f);
                Vector3 b = new Vector3(x, y, bz + Width * 0.5f);
                if (k > 0)
                {
                    p.Quad(prevA, prevB, b, a, Vector3.up, PierWood);
                    // Vermilion arched side beams and crimson railings
                    p.Quad(prevA + Vector3.down * 2.2f, prevA + Vector3.up * 2.4f, a + Vector3.up * 2.4f, a + Vector3.down * 2.2f, Vector3.back, VermilionBridge);
                    p.Quad(prevB + Vector3.down * 2.2f, prevB + Vector3.up * 2.4f, b + Vector3.up * 2.4f, b + Vector3.down * 2.2f, Vector3.forward, VermilionBridge);
                }
                if (k == 2 || k == 8)
                {
                    EastlandScape.Box(p, x, bz - Width * 0.45f, 1.4f, 1.4f, gy - 8f, y, VermilionDark, true);
                    EastlandScape.Box(p, x, bz + Width * 0.45f, 1.4f, 1.4f, gy - 8f, y, VermilionDark, true);
                }
                prevA = a; prevB = b;
            }
            // Crimson autumn-blossom maple groves flanking both ends of the bridge and Chalet Village
            for (int t = 0; t < 38; t++)
            {
                float sideSign = t % 2 == 0 ? -1f : 1f;
                float tx = bx + sideSign * (46f + (float)Eastland.Hash(t * 17, 31) * 185f);
                float tz = bz + ((float)Eastland.Hash(t * 23, 73) - 0.5f) * 320f;
                float ty = GroundY(tx, tz);
                if (ty < gy + 1.5f) continue;
                float sc = Mathf.Lerp(0.85f, 1.45f, (float)Eastland.Hash(t * 11, 59));
                AddBlossomTree(p, new Vector3(tx, ty, tz), sc, t);
            }
        }

        /// <summary>Monument Valley flat-topped sandstone buttes, fly-through desert arch, ruined oasis citadel, saguaro cacti, and oasis palms (Images 4 &amp; 5).</summary>
        void MonumentDesertAndOasis(EastlandScape.Part p)
        {
            // 1. Monument Valley flat-topped sandstone buttes (well clear of runways, roads, pyramids, and arena starts)
            (float x, float z, float r, float h)[] buttes =
            {
                (22750f, -3250f, 185f, 225f),   // west of the desert's north end, under the mesas
                (23050f, -3480f,  70f, 190f),   // the thumb beside it
                (24350f, -3500f, 150f, 175f),   // by the east coast
                (18750f, -7950f, 130f, 168f),   // the red rock tower at the canyon's gateway
                (16150f, -9550f, 120f, 150f),   // the arm's tip
            };
            for (int k = 0; k < buttes.Length; k++)
            {
                var bt = buttes[k];
                float gy = GroundY(bt.x, bt.z);
                if (gy < 4f) continue;
                Vector3 c = new Vector3(bt.x, gy, bt.z);
                // Stepped talus apron + stratified vertical sandstone cliff + flat cap mesa
                EastlandScape.Tower(p, c, bt.r * 1.45f, bt.r * 0.92f, -12f, bt.h * 0.34f, 7, MesaBase);
                EastlandScape.Tower(p, c, bt.r * 0.94f, bt.r * 0.80f, bt.h * 0.32f, bt.h * 0.62f, 7, MesaRed);
                EastlandScape.Tower(p, c, bt.r * 0.82f, bt.r * 0.74f, bt.h * 0.60f, bt.h * 0.80f, 7, MesaBand);
                EastlandScape.Tower(p, c, bt.r * 0.75f, bt.r * 0.68f, bt.h * 0.78f, bt.h, 7, MesaRed);
            }

            // 2. Ruined mud-brick desert citadel on the dunes behind Oasis Town (Image 4 background!)
            {
                float cx = 20450f, cz = -9850f;
                float cy = GroundY(cx, cz);
                if (cy > 5f)
                {
                    // Stepped sandstone bastion walls & broken battlements
                    EastlandScape.Box(p, cx, cz - 75f, 105f, 12f, cy - 6f, cy + 28f, CitadelSand, true);
                    EastlandScape.Box(p, cx, cz + 75f, 95f, 12f, cy - 6f, cy + 24f, CitadelSand, true);
                    EastlandScape.Box(p, cx - 95f, cz, 12f, 75f, cy - 6f, cy + 26f, CitadelShade, true);
                    EastlandScape.Box(p, cx + 95f, cz, 12f, 65f, cy - 6f, cy + 22f, CitadelShade, true);
                    // Corner mud-brick fortress towers
                    EastlandScape.Box(p, cx - 96f, cz - 75f, 20f, 20f, cy - 6f, cy + 44f, CitadelSand, true);
                    EastlandScape.Box(p, cx + 96f, cz - 75f, 20f, 20f, cy - 6f, cy + 38f, CitadelSand, true);
                    EastlandScape.Box(p, cx - 96f, cz + 75f, 18f, 18f, cy - 6f, cy + 34f, CitadelShade, true);
                    EastlandScape.Box(p, cx + 18f, cz - 10f, 24f, 24f, cy - 6f, cy + 54f, CitadelSand, true);   // central citadel keep
                    EastlandScape.Box(p, cx - 32f, cz + 14f, 16f, 16f, cy - 6f, cy + 36f, CitadelShade, true);
                }
            }

            // 3. Curved desert date palms round Oasis Town and along its shore
            var oasis = Island.Pads[Island.OasisTown];
            for (int k = 0; k < 120; k++)
            {
                float a = (float)Eastland.Hash(k * 19 + 5, 193) * Mathf.PI * 2f, r = (float)oasis.radiusM + Mathf.Lerp(20f, 620f, (float)Eastland.Hash(k * 29 + 7, 89));
                float tx = (float)oasis.ax + Mathf.Cos(a) * r, tz = (float)oasis.az + Mathf.Sin(a) * r;
                float gy = GroundY(tx, tz);
                if (gy < 3f || gy > 46f) continue;
                AddDatePalm(p, new Vector3(tx, gy, tz), Mathf.Lerp(0.95f, 1.55f, (float)Eastland.Hash(k * 7, 43)), k);
            }

            // 4. Stylized Saguaro Cacti scattered across the flat western Red Canyon & desert floor (Image 5!)
            for (int k = 0; k < 140; k++)
            {
                float tx = Mathf.Lerp(15600f, 24600f, (float)Eastland.Hash(k * 31 + 3, 227));
                float tz = Mathf.Lerp(-10000f, -2600f, (float)Eastland.Hash(k * 13 + 11, 311));
                float gy = GroundY(tx, tz);
                if (gy < 10f || gy > 135f) continue;
                // Only place cacti on level desert floor or canyon bottom — never jutting out of a steep cliff wall
                if (Mathf.Abs(GroundY(tx + 12f, tz) - gy) > 4f || Mathf.Abs(GroundY(tx, tz + 12f) - gy) > 4f) continue;
                // Keep clear of pads & roads
                bool nearPad = false;
                foreach (var pad in Island.Pads) if (pad.Distance(tx, tz) < pad.radiusM + 80) { nearPad = true; break; }
                if (nearPad) continue;
                AddSaguaro(p, new Vector3(tx, gy, tz), Mathf.Lerp(0.9f, 1.6f, (float)Eastland.Hash(k * 17, 67)), k);
            }
        }

        /// <summary>Red-and-white striped windsocks beside our Alpine and Island airfields (Image 8).</summary>
        void StorybookWindsocks(EastlandScape.Part p)
        {
            (float x, float z)[] poles =
            {
                (-3010f, -9100f),  // Alpine Town Airfield
                (-4230f, -6490f),   // City Airport
                (18985f, -9120f),  // Desert Strip
                (-11690f, -6530f), // SW Island Strip
            };
            foreach (var (x, z) in poles)
            {
                float y = GroundY(x, z);
                if (y < 2f) continue;
                Vector3 foot = new Vector3(x, y, z);
                EastlandScape.Tower(p, foot, 0.55f, 0.35f, -1f, 16f, 5, PierPost);
                // Striped horizontal windsock streaming in the breeze
                for (int s = 0; s < 5; s++)
                {
                    Color32 col = s % 2 == 0 ? SockRed : SockWhite;
                    float sx = x + 1.2f + s * 2.1f;
                    float r = Mathf.Lerp(1.6f, 0.75f, s / 4f);
                    EastlandScape.Box(p, sx, z, 1.05f, r, y + 14.8f - r * 0.4f, y + 14.8f + r * 0.6f, col, true);
                }
            }
        }

        static void AddStoryPine(EastlandScape.Part p, Vector3 foot, float scale, int seed)
        {
            Color32 c1 = seed % 3 == 0 ? PineStoryA : seed % 3 == 1 ? PineStoryB : PineStoryC;
            Color32 c2 = seed % 2 == 0 ? PineStoryB : PineStoryC;
            EastlandScape.Tower(p, foot, 1.1f * scale, 0.8f * scale, -1f, 5f * scale, 5, TrunkWood);
            EastlandScape.Tower(p, foot, 5.8f * scale, 1.2f * scale, 4f * scale, 14f * scale, 6, c1);
            EastlandScape.Tower(p, foot, 4.4f * scale, 0.4f * scale, 10.5f * scale, 21f * scale, 6, c2);
        }

        static void AddBlossomTree(EastlandScape.Part p, Vector3 foot, float scale, int seed)
        {
            Color32 leaf = seed % 3 == 0 ? BlossomB : BlossomA;
            Color32 low = Color32.Lerp(leaf, C(0x5a2c2c), 0.35f), high = Color32.Lerp(leaf, C(0xf0b45a), 0.35f);
            EastlandScape.Tower(p, foot, 1.3f * scale, 0.9f * scale, -1f, 5.5f * scale, 5, TrunkWood);
            // a broad crown of several heads round a darker heart, the sunny ones on top (two balls looked like pumpkins)
            AddPuffBall(p, foot + Vector3.up * (8.0f * scale), 4.6f * scale, 3.4f * scale, low);
            for (int k = 0; k < 6; k++)
            {
                float a = k * 1.047f + seed * 0.7f, r = Mathf.Lerp(2.6f, 4.0f, (float)Eastland.Hash(seed * 7 + k, 21));
                float up = Mathf.Lerp(7.2f, 9.6f, (float)Eastland.Hash(seed * 5 + k, 83)), fat = Mathf.Lerp(2.1f, 3.1f, (float)Eastland.Hash(seed * 3 + k, 47));
                AddPuffBall(p, foot + new Vector3(Mathf.Cos(a) * r, up, Mathf.Sin(a) * r) * scale, fat * scale, fat * 0.74f * scale, k % 2 == 0 ? leaf : low);
            }
            AddPuffBall(p, foot + Vector3.up * (11.0f * scale), 3.3f * scale, 2.5f * scale, high);
        }

        static void AddDatePalm(EastlandScape.Part p, Vector3 foot, float scale, int seed)
        {
            float ang = (float)Eastland.Hash(seed * 13, 57) * Mathf.PI * 2f;
            Vector3 lean = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (3.2f * scale);
            Vector3 mid = foot + Vector3.up * (8.5f * scale) + lean * 0.45f;
            Vector3 crown = foot + Vector3.up * (16.5f * scale) + lean;
            EastlandScape.Tower(p, foot, 1.15f * scale, 0.75f * scale, -1f, 9f * scale, 5, TrunkWood);
            EastlandScape.Tower(p, mid, 0.75f * scale, 0.55f * scale, -0.5f, 8.5f * scale, 5, TrunkWood);
            for (int f = 0; f < 6; f++)
            {
                float a = f * Mathf.PI / 3f + ang;
                Vector3 dir = new Vector3(Mathf.Cos(a), -0.18f, Mathf.Sin(a));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                Vector3 tip = crown + dir * (6.8f * scale);
                p.Tri(crown - side * (1.2f * scale), crown + side * (1.2f * scale), tip, Vector3.up, PalmFrond);
            }
        }

        static void AddSaguaro(EastlandScape.Part p, Vector3 foot, float scale, int seed)
        {
            float yaw = (float)Eastland.Hash(seed * 19, 101) * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Color32 col = seed % 2 == 0 ? CactusGreen : CactusDark;
            EastlandScape.Tower(p, foot, 1.25f * scale, 1.05f * scale, -1f, 11.5f * scale, 6, col);
            // Twin iconic saguaro arms
            Vector3 arm1 = foot + dir * (2.6f * scale) + Vector3.up * (4.5f * scale);
            EastlandScape.Tower(p, arm1, 0.85f * scale, 0.75f * scale, 0f, 5.2f * scale, 5, col);
            Vector3 arm2 = foot - dir * (2.5f * scale) + Vector3.up * (5.6f * scale);
            EastlandScape.Tower(p, arm2, 0.80f * scale, 0.70f * scale, 0f, 4.4f * scale, 5, col);
        }
    }
}
