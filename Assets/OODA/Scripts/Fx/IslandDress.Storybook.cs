using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Fx
{
    /// <summary>
    /// Storybook world landmarks inspired by illustrated Alpine &amp; desert landscapes, built cleanly at run time
    /// inside IslandDress (zero scene merge conflicts, lightweight static vertex-coloured meshes):
    /// - Chalet Lake's pine-crowned emerald islet, lakeside docks, boathouses, and storybook sailboats.
    /// - Towering Alpine waterfalls with turquoise-white cascade sheets and foaming plunge pools (Glacier Falls,
    ///   Viaduct Gorge Falls, High Pass Cascade, and Highland Dam Spillway).
    /// - Vermilion arched river bridge flanked by crimson autumn-blossom maple groves near Chalet Village.
    /// - Monument Valley flat-topped sandstone buttes, natural desert arch, ruined oasis fortress, saguaro cacti,
    ///   and curved desert date palms across the golden desert &amp; Red Canyon approaches.
    /// - Storybook red-roofed airfield control towers and red-and-white striped windsocks.
    /// </summary>
    public partial class IslandDress
    {
        static readonly Color32 VermilionBridge = C(0xc93524);
        static readonly Color32 VermilionDark = C(0x8f2218);
        static readonly Color32 BlossomA = C(0xe84a2a);
        static readonly Color32 BlossomB = C(0xf57433);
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
        static readonly Color32 FallsTurquoise = C(0x52e0dc);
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
            // Find the actual Chalet Lake water height right near its centre (0, -1750)
            float lakeY = 122f;
            var lakesObj = GameObject.Find("Lakes");
            if (lakesObj != null)
            {
                var mf = lakesObj.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    float bestD = float.MaxValue;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        float d = (v.x - 0f) * (v.x - 0f) + (v.z - (-1750f)) * (v.z - (-1750f));
                        if (d < bestD) { bestD = d; lakeY = v.y; }
                    }
                }
            }
            else
            {
                lakeY = Mathf.Max(110f, GroundY(0f, -1750f) + 14f);
            }

            // 1. Charming pine-crowned turquoise-lake islet at (-120, -1740)
            Vector3 isle = new Vector3(-120f, lakeY, -1740f);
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
            float[] dockZs = { -1180f, -1420f, -1680f };
            for (int k = 0; k < dockZs.Length; k++)
            {
                float dz = dockZs[k];
                // Scan east from lake centre to find the shoreline where ground rises above lakeY
                float sx = 320f;
                bool found = false;
                for (float x = 80f; x <= 680f; x += 10f)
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
            AddBoat(p, new Vector3(-250f, lakeY + 0.2f, -1550f), 35f, 0.95f, BoatHullA, true);
            AddBoat(p, new Vector3(110f, lakeY + 0.2f, -2050f), 195f, 0.90f, BoatHullC, true);
            AddBoat(p, new Vector3(-40f, lakeY + 0.2f, -1350f), 275f, 0.88f, BoatHullB, true);
        }

        /// <summary>Four dramatic Alpine waterfalls tumbling down mountain cliffs and the Highland Dam into foaming plunge pools.</summary>
        void AlpineWaterfalls(EastlandScape.Part p)
        {
            // 1. Glacier Falls pouring down the steep western valley wall overlooking Chalet Lake
            AddCliffWaterfall(p, new Vector2(-1180f, -1380f), new Vector2(-780f, -1480f), 38f, 320f);
            // 2. Viaduct Gorge Falls cascading down the rocky cliff beside the main railway stone viaduct
            AddCliffWaterfall(p, new Vector2(1040f, 420f), new Vector2(680f, 350f), 34f, 290f);
            // 3. High Pass Snowmelt Cascade pouring down the eastern cirque wall into the upper valley
            AddCliffWaterfall(p, new Vector2(1180f, 2550f), new Vector2(740f, 2520f), 30f, 340f);
            // 4. Highland Dam Spillway Cascade foaming white water down the northern dam face
            Vector3 damTop = new Vector3(Eastland.ReservoirX, Eastland.DamTopM - 3f, Eastland.DamZ + Eastland.DamHalfThickM + 2f);
            Vector3 damFoot = new Vector3(Eastland.ReservoirX, 4f, Eastland.DamZ + Eastland.DamHalfThickM + 48f);
            AddWaterfallRibbon(p, damTop, damFoot, 54f);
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
            Vector3 prevL = Vector3.zero, prevR = Vector3.zero, prevCL = Vector3.zero, prevCR = Vector3.zero;
            for (int k = 0; k <= Segs; k++)
            {
                float u = k / (float)Segs;
                Vector2 q = Vector2.Lerp(highPt, poolPt, u);
                float hw = widthM * 0.5f * Mathf.Lerp(0.68f, 1.25f, u);
                float cw = hw * 0.45f;
                float gy = Mathf.Max(GroundY(q.x, q.y), Mathf.Max(GroundY(q.x - side.x * hw, q.y - side.y * hw), GroundY(q.x + side.x * hw, q.y + side.y * hw)));
                float y = Mathf.Max(gy + 6.5f, Mathf.Lerp(yTop, yBot + 2f, Mathf.Pow(u, 0.92f)));
                Vector3 c = new Vector3(q.x, y, q.y);
                Vector3 s3 = new Vector3(side.x, 0f, side.y);
                Vector3 L = c - s3 * hw, R = c + s3 * hw, CL = c - s3 * cw, CR = c + s3 * cw;
                if (k > 0)
                {
                    Vector3 n = Vector3.Cross(R - L, L - prevL).normalized;
                    if (n.y < 0) n = -n;
                    p.Quad(prevL, prevR, R, L, n, FallsTurquoise);
                    // Bright foaming white core sheet slightly proud of the turquoise cascade
                    Vector3 lift = n * 0.9f;
                    p.Quad(prevCL + lift, prevCR + lift, CR + lift, CL + lift, n, FallsFoam);
                }
                prevL = L; prevR = R; prevCL = CL; prevCR = CR;
            }
            // Billowing mist & foam puffs at the plunge pool
            Vector3 foot = new Vector3(poolPt.x, yBot + 4f, poolPt.y);
            for (int m = -2; m <= 2; m++)
            {
                Vector3 s3 = new Vector3(side.x, 0f, side.y);
                AddPuffBall(p, foot + s3 * (m * widthM * 0.24f) + Vector3.up * (m % 2 == 0 ? 7f : 4f), widthM * 0.36f, widthM * 0.24f, m == 0 ? FallsFoam : FallsMist);
            }
        }

        static void AddWaterfallRibbon(EastlandScape.Part p, Vector3 top, Vector3 bot, float widthM)
        {
            Vector3 fwd = new Vector3(bot.x - top.x, 0f, bot.z - top.z).normalized;
            Vector3 side = new Vector3(-fwd.z, 0f, fwd.x);
            const int Segs = 8;
            Vector3 prevL = Vector3.zero, prevR = Vector3.zero, prevCL = Vector3.zero, prevCR = Vector3.zero;
            for (int k = 0; k <= Segs; k++)
            {
                float u = k / (float)Segs;
                float y = Mathf.Lerp(top.y, bot.y, u * u * 0.65f + u * 0.35f);
                Vector3 c = new Vector3(Mathf.Lerp(top.x, bot.x, u), y, Mathf.Lerp(top.z, bot.z, u));
                float hw = widthM * 0.5f * Mathf.Lerp(0.85f, 1.25f, u);
                Vector3 L = c - side * hw, R = c + side * hw, CL = c - side * (hw * 0.52f), CR = c + side * (hw * 0.52f);
                if (k > 0)
                {
                    Vector3 n = (fwd + Vector3.up * 0.5f).normalized;
                    p.Quad(prevL, prevR, R, L, n, FallsTurquoise);
                    Vector3 lift = n * 0.8f;
                    p.Quad(prevCL + lift, prevCR + lift, CR + lift, CL + lift, n, FallsFoam);
                }
                prevL = L; prevR = R; prevCL = CL; prevCR = CR;
            }
            for (int m = -2; m <= 2; m++)
                AddPuffBall(p, bot + side * (m * widthM * 0.22f) + Vector3.up * 6f, widthM * 0.32f, widthM * 0.22f, FallsFoam);
        }

        /// <summary>Vermilion arched bridge over the turquoise Alpine river near Chalet Village, framed by crimson blossom maples (Image 1).</summary>
        void VermilionBridgeAndBlossoms(EastlandScape.Part p)
        {
            float bx = 18f, bz = -790f;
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
                (21250f, -1050f, 210f, 255f),   // West Mitten Butte overlooking northern Red Canyon approach
                (21540f, -1210f,  72f, 215f),   // Thumb spire beside West Mitten
                (22550f, -6050f, 185f, 225f),   // South Mesa Sentinel overlooking Desert Strip & Sahara
                (23850f,  1050f, 165f, 195f),   // North Dune Monolith east of Skyline City
                (19850f, -3550f, 130f, 168f),   // Red Rock Tower guarding the canyon gateway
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

            // 2. Ruined mud-brick desert citadel overlooking the Nile Oasis (Image 4 background!)
            {
                float cx = 18550f, cz = -4100f;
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

            // 3. Curved desert date palms framing the Oasis Lake & Oasis River (Image 4!)
            for (int k = 0; k < 120; k++)
            {
                float u = (float)Eastland.Hash(k * 19 + 5, 193);
                float tz = Mathf.Lerp(-7150f, -1850f, u);
                float riverX = (float)Eastland.RiverX(tz);
                float side = (k % 2 == 0 ? 1f : -1f) * Mathf.Lerp(155f, 440f, (float)Eastland.Hash(k * 29 + 7, 89));
                float tx = riverX + side;
                float gy = GroundY(tx, tz);
                if (gy < 3f || gy > 46f) continue;
                AddDatePalm(p, new Vector3(tx, gy, tz), Mathf.Lerp(0.95f, 1.55f, (float)Eastland.Hash(k * 7, 43)), k);
            }

            // 4. Stylized Saguaro Cacti scattered across the flat western Red Canyon & desert floor (Image 5!)
            for (int k = 0; k < 140; k++)
            {
                float tx = Mathf.Lerp(18600f, 25600f, (float)Eastland.Hash(k * 31 + 3, 227));
                float tz = Mathf.Lerp(-7600f, -200f, (float)Eastland.Hash(k * 13 + 11, 311));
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
                (2690f, -5100f),   // Alpine Town Airfield
                (22100f, 4780f),   // City Airport
                (20520f, -6380f),  // Desert Strip
                (-12150f, -8120f), // SW Island Strip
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
            Color32 leaf = seed % 2 == 0 ? BlossomA : BlossomB;
            EastlandScape.Tower(p, foot, 1.3f * scale, 0.9f * scale, -1f, 5.5f * scale, 5, TrunkWood);
            AddPuffBall(p, foot + Vector3.up * (9.5f * scale), 6.8f * scale, 5.0f * scale, leaf);
            AddPuffBall(p, foot + new Vector3(3.0f * scale, 8.2f * scale, -2.0f * scale), 4.8f * scale, 3.8f * scale, BlossomB);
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
