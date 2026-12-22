using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Fx
{
    /// <summary>
    /// Coastal and volcano biome dressing built at run time with IslandDress:
    /// - Harbour Town's stone waterfront quay on the lagoon, timber piers, red-roofed boathouses, striped lighthouse,
    ///   moored sailboats/launches, and garden groves encircling Harbour Town (Porco Rosso Adriatic vibe).
    /// - The volcano's lava lake, the lava stream down to the lagoon, its smoke plume, and the sea stacks round the island.
    /// Everything is lightweight static vertex-coloured geometry in the land material (no scene merge conflicts).
    /// </summary>
    public partial class IslandDress
    {
        static readonly Color32 QuayStone = EastlandScape.Stone(EastlandScape.Hex(0xc8bfa8));
        static readonly Color32 PierWood = C(0x8f7454);
        static readonly Color32 PierPost = C(0x52402e);
        static readonly Color32 BoatHullA = C(0xf2efe6);
        static readonly Color32 BoatHullB = C(0xc94230);
        static readonly Color32 BoatHullC = C(0x3a6a8c);
        static readonly Color32 SailCream = C(0xf7f2e4);
        static readonly Color32 TerraRoof = C(0xb85239);
        static readonly Color32 PlasterWall = C(0xf0eadc);
        static readonly Color32 LightRed = C(0xc93b2b);
        static readonly Color32 TrunkWood = C(0x5a412c);
        static readonly Color32 CanopyA = C(0x2a663b);
        static readonly Color32 CanopyB = C(0x3b7c44);
        static readonly Color32 CanopyC = C(0x4b8e49);
        static readonly Color32 StackRock = EastlandScape.Stone(EastlandScape.Hex(0x7a7878));
        static readonly Color32 StackMoss = C(0x477d42);
        static readonly Color32 PlumeGlow = C(0xe6b58f);
        static readonly Color32 PlumeMid = C(0xd7d3cc);
        static readonly Color32 PlumeTop = C(0xeaeae6);

        /// <summary>Finds the x coordinate where Harbour Town's shore, on its east, meets sea level at a given z.</summary>
        static bool FindHarbourShoreX(float z, out float shoreX)
        {
            for (float x = 1350f; x <= 3400f; x += 12f)
            {
                if (GroundY(x, z) <= 1.2f) { shoreX = x; return true; }
            }
            shoreX = 2300f;
            return false;
        }

        /// <summary>Porco Rosso waterfront on the lagoon: stone quay, 3 piers with boathouses, moored sailboats,
        /// headland lighthouse, and lush coastal orchard/cypress groves framing Harbour Town.</summary>
        void HarbourWaterfront(Material land)
        {
            var p = new EastlandScape.Part();

            // 1. Curved stone waterfront quay along the beach
            const float QuayY = 2.6f;
            Vector3 prevA = Vector3.zero, prevB = Vector3.zero;
            bool hasPrev = false;
            for (float z = -6720f; z <= -6020f; z += 42f)
            {
                if (!FindHarbourShoreX(z, out float sx)) { hasPrev = false; continue; }
                Vector3 inner = new Vector3(sx - 26f, QuayY, z);
                Vector3 outer = new Vector3(sx + 10f, QuayY, z);
                if (hasPrev)
                {
                    p.Quad(prevA, prevB, outer, inner, Vector3.up, QuayStone);
                    p.Quad(prevB + Vector3.down * 4f, prevB, outer, outer + Vector3.down * 4f, Vector3.right, QuayStone);
                }
                prevA = inner; prevB = outer; hasPrev = true;
            }

            // 2. Three timber piers reaching into the turquoise bay, with pilings and terracotta boathouses
            float[] pierZs = { -6580f, -6360f, -6140f };
            float[] pierLens = { 130f, 165f, 125f };
            for (int k = 0; k < pierZs.Length; k++)
            {
                float pz = pierZs[k], len = pierLens[k];
                if (!FindHarbourShoreX(pz, out float sx)) continue;
                float x0 = sx - 12f, x1 = sx + len;
                const float py = 2.4f, hw = 6.5f;
                p.Quad(new Vector3(x0, py, pz - hw), new Vector3(x0, py, pz + hw), new Vector3(x1, py, pz + hw), new Vector3(x1, py, pz - hw), Vector3.up, PierWood);
                // side skirt and pilings
                p.Quad(new Vector3(x0, py - 1.1f, pz - hw), new Vector3(x0, py, pz - hw), new Vector3(x1, py, pz - hw), new Vector3(x1, py - 1.1f, pz - hw), Vector3.back, PierPost);
                p.Quad(new Vector3(x0, py - 1.1f, pz + hw), new Vector3(x0, py, pz + hw), new Vector3(x1, py, pz + hw), new Vector3(x1, py - 1.1f, pz + hw), Vector3.forward, PierPost);
                for (float px = x0 + 18f; px <= x1 - 4f; px += 24f)
                {
                    EastlandScape.Box(p, px, pz - hw + 0.8f, 0.7f, 0.7f, -4f, py + 0.8f, PierPost, true);
                    EastlandScape.Box(p, px, pz + hw - 0.8f, 0.7f, 0.7f, -4f, py + 0.8f, PierPost, true);
                }
                // terracotta-roofed waterfront boathouse at the foot of each pier
                Shed(p, new Vector3(x0 - 18f, GroundY(x0 - 18f, pz + 16f), pz + 16f), 90f, 12f, 8f, 5.5f, 3.8f, PlasterWall, TerraRoof);
            }

            // 3. Striped lighthouse on the point at the river's mouth, looking over the bridge
            float lz = -6790f;
            FindHarbourShoreX(lz, out float lx);
            lx -= 90f;
            float ly = GroundY(lx, lz);
            if (ly > 2f && ly < 160f)
            {
                Vector3 lc = new Vector3(lx, ly, lz);
                EastlandScape.Tower(p, lc, 11f, 9f, -4f, 6f, 10, QuayStone);
                EastlandScape.Tower(p, lc, 5.2f, 4.4f, 6f, 15f, 10, PlasterWall);
                EastlandScape.Tower(p, lc, 4.4f, 3.8f, 15f, 23f, 10, LightRed);
                EastlandScape.Tower(p, lc, 3.8f, 3.2f, 23f, 31f, 10, PlasterWall);
                EastlandScape.Tower(p, lc, 3.6f, 3.6f, 31f, 36f, 10, C(0xffe9a6));   // warm lantern room
                EastlandScape.Tower(p, lc, 4.0f, 0.3f, 36f, 42f, 10, LightRed);
                Shed(p, lc + new Vector3(14f, 0f, 4f), 15f, 8f, 5.5f, 4.5f, 3.0f, PlasterWall, TerraRoof);
            }

            // 4. Moored sailboats & red-hulled Porco Rosso launches across the sheltered cove
            for (int b = 0; b < 16; b++)
            {
                float bz = Mathf.Lerp(-6760f, -5920f, (float)Eastland.Hash(b * 13 + 7, 41));
                if (!FindHarbourShoreX(bz, out float sx)) continue;
                float bx = sx + Mathf.Lerp(55f, 390f, (float)Eastland.Hash(b * 29 + 3, 17));
                if (GroundY(bx, bz) > -1.0f) continue;   // keep boats strictly in water
                float yaw = (float)Eastland.Hash(b * 11, 91) * 360f;
                bool sailboat = b % 3 != 0;
                Color32 hull = b % 3 == 0 ? BoatHullB : b % 3 == 1 ? BoatHullA : BoatHullC;
                AddBoat(p, new Vector3(bx, 0.3f, bz), yaw, sailboat ? 1.15f : 0.95f, hull, sailboat);
            }

            // 5. Lush coastal garden & cypress groves encircling Harbour Town (breaks up the flat green bowl)
            var pad = Island.Pads[Island.HarbourTown];
            for (int t = 0; t < 165; t++)
            {
                float ang = (float)Eastland.Hash(t * 17 + 5, 103) * Mathf.PI * 2f;
                float rr = Mathf.Lerp((float)pad.radiusM + 15f, (float)pad.radiusM + 480f, (float)Eastland.Hash(t * 23 + 11, 211));
                // cluster organically in garden pockets rather than uniform dots
                float tx = (float)pad.ax + Mathf.Cos(ang) * rr;
                float tz = (float)pad.az + Mathf.Sin(ang) * rr;
                float gy = GroundY(tx, tz);
                if (gy < 3.5f || gy > 110f) continue;
                if (Eastland.Noise(tx / 180.0 + 3.1, tz / 180.0 + 7.4) < 0.38) continue;
                float sc = Mathf.Lerp(0.85f, 1.65f, (float)Eastland.Hash(t * 7, 53));
                AddStylizedTree(p, new Vector3(tx, gy, tz), sc, t % 3 == 0, t);
            }

            Add("Harbour Waterfront", p, land, true);
        }

        Material plumeMat;

        /// <summary>The volcano's lava lake, the stream down to the lagoon and its smoke plume; and the sea stacks off the coasts.</summary>
        void VolcanoAndStacks(Material land)
        {
            var p = new EastlandScape.Part();
            LavaLake(p);
            LavaStream(p);

            // sea stacks off the headlands, well outside the arenas (one that would stand on land is left out)
            (float x, float z, float r, float h)[] stacks =
            {
                (-9450f, -3300f, 64f, 148f), (-9250f, -3480f, 38f, 92f), (-9700f, 1500f, 58f, 132f), (-9000f, 6300f, 52f, 118f),
                (3400f, -10700f, 48f, 112f), (3560f, -10880f, 30f, 74f), (13200f, -8300f, 58f, 128f), (26100f, -5200f, 70f, 155f), (12300f, 13400f, 50f, 120f),
            };
            for (int s = 0; s < stacks.Length; s++)
            {
                var st = stacks[s];
                if (GroundY(st.x, st.z) > -2f) continue;
                AddSeaStack(p, new Vector3(st.x, 0f, st.z), st.r, st.h, s);
            }

            Add("Volcano Lava & Sea Stacks", p, land, true);
            BuildVolcanoPlume();
        }

        // the lava's colours: glowing (ToonLandModel lights orange vertex colours as molten rock, even in shade) and the
        // cooled black crust of its banks
        static Color32 Ground(int rgb) { var k = (Color32)EastlandScape.Hex(rgb); k.a = 100; return k; }   // alpha 100: lit as ground
        static readonly Color32 LavaHot = Ground(0xffb22e), LavaRed = Ground(0xff841c), LavaCrust = Ground(0x2e2a33), LavaAsh = Ground(0x4a4148);

        /// <summary>The lava lake in the crater: a glowing disc on the crater floor, hottest in the middle, a crust round its edge.</summary>
        static void LavaLake(EastlandScape.Part p)
        {
            var c = new Vector2((float)Island.VolcanoX, (float)Island.VolcanoZ);
            float rIn = (float)Island.CraterRadiusM * 0.5f, rOut = (float)Island.CraterRadiusM * 0.72f;
            float y0 = GroundY(c.x, c.y);
            const int N = 40;
            for (int k = 0; k < N; k++)
            {
                float a0 = k * Mathf.PI * 2f / N, a1 = (k + 1) * Mathf.PI * 2f / N;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Vector3 P(Vector2 q) => new Vector3(q.x, Mathf.Max(y0, GroundY(q.x, q.y)) + 3f, q.y);
                Vector3 m = new Vector3(c.x, y0 + 3f, c.y);
                p.Tri(m, P(c + d1 * rIn), P(c + d0 * rIn), Vector3.up, LavaHot);
                p.Quad(P(c + d0 * rIn), P(c + d1 * rIn), P(c + d1 * rOut), P(c + d0 * rOut), Vector3.up, LavaRed);
            }
        }

        /// <summary>The lava's stream from the crater's lip down to the lagoon, along the bed the land has for it
        /// (Horseshoe.LavaLine): a glowing channel that widens on its way and spreads where it meets the water, between black banks.
        /// The crust that floats on it is the shader's (ToonLandModel paints it on lava-coloured ground).
        /// It lies on the ground as it is, both terrains', so it follows every step of the slope.</summary>
        static void LavaStream(EastlandScape.Part p)
        {
            var line = Horseshoe.LavaLine;
            Vector3 On(Vector2 q, float lift) => new Vector3(q.x, Mathf.Max(GroundY(q.x, q.y), -1f) + lift, q.y);
            Vector2 pL = default, pR = default, pCL = default, pCR = default, last = default;
            bool any = false;
            int step = 0;
            for (int k = 0; k + 1 < line.Length; k++)
            {
                Vector2 a = new Vector2((float)line[k].x, (float)line[k].z), b = new Vector2((float)line[k + 1].x, (float)line[k + 1].z);
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 14f));
                for (int s = 0; s < n; s++, step++)
                {
                    Vector2 q = Vector2.Lerp(a, b, s / (float)n), dir = (b - a).normalized, side = new Vector2(dir.y, -dir.x);
                    if (GroundY(q.x, q.y) < -8f) return;          // it has met the lagoon
                    float down = step / 400f, core = (float)Horseshoe.LavaHalfM * Mathf.Lerp(0.55f, 1.05f, down) * (1f + 1.1f * Mathf.InverseLerp(0.86f, 1.05f, down)) * (0.85f + 0.3f * (float)Eastland.Noise(step * 0.09, 4.2)), half = core * 1.5f;
                    Vector2 L = q - side * half, R = q + side * half, CL = q - side * core, CR = q + side * core;
                    if (any)
                    {
                        float steep = Mathf.Abs(GroundY(q.x, q.y) - GroundY(last.x, last.y));
                        float lift = 3f + Mathf.Min(9f, steep * 0.3f);
                        p.Quad(On(pL, 0.8f), On(pCL, lift), On(CL, lift), On(L, 0.8f), Vector3.up, step % 7 == 0 ? LavaAsh : LavaCrust);
                        p.Quad(On(pCR, lift), On(pR, 0.8f), On(R, 0.8f), On(CR, lift), Vector3.up, step % 7 == 3 ? LavaAsh : LavaCrust);
                        // across the channel in four, so it follows the bed instead of bridging it; hottest down the middle
                        for (int c = 0; c < 4; c++)
                        {
                            float u0 = c / 4f, u1 = (c + 1) / 4f;
                            p.Quad(On(Vector2.Lerp(pCL, pCR, u0), lift + 0.4f), On(Vector2.Lerp(pCL, pCR, u1), lift + 0.4f),
                                   On(Vector2.Lerp(CL, CR, u1), lift + 0.4f), On(Vector2.Lerp(CL, CR, u0), lift + 0.4f), Vector3.up,
                                   c == 1 || c == 2 ? LavaHot : LavaRed);
                        }
                    }
                    pL = L; pR = R; pCL = CL; pCR = CR; last = q; any = true;
                }
            }
        }

        /// <summary>The smoke rising from the volcano's crater on Ooda/ToonCloud.</summary>
        void BuildVolcanoPlume()
        {
            var sh = Shader.Find("Ooda/ToonCloud");
            if (sh == null) return;
            plumeMat = new Material(sh) { name = "Volcano Plume" };
            plumeMat.SetFloat("_Still", 1f);
            plumeMat.SetFloat("_NearFill", 1.1f);
            const float S = 2.4f;   // the plume's size to the volcano's
            Vector3 crater = new Vector3((float)Island.VolcanoX, (float)Island.VolcanoTopM - 120f, (float)Island.VolcanoZ);
            float baseY = crater.y - 35f * S, topY = crater.y + 620f * S;
            Vector3 heart = crater + new Vector3(240f, 260f, 110f) * S;

            var verts = new System.Collections.Generic.List<Vector3>(256);
            var uv0 = new System.Collections.Generic.List<Vector4>(256);
            var uv1 = new System.Collections.Generic.List<Vector4>(256);
            var uv2 = new System.Collections.Generic.List<Vector4>(256);
            var uv3 = new System.Collections.Generic.List<Vector4>(256);
            var tris = new System.Collections.Generic.List<int>(384);
            var box = new Bounds(heart, Vector3.one * 1200f * S);

            void Puff(Vector3 c, float r, float kind, float shape, float lobes, float order, float billow = 0f)
            {
                int m = verts.Count;
                for (int i = 0; i < 4; i++)
                {
                    verts.Add(c);
                    uv0.Add(new Vector4(i == 0 || i == 3 ? -1 : 1, i < 2 ? -1 : 1, r, shape));
                    uv1.Add(new Vector4(baseY, topY, lobes, kind));
                    uv2.Add(new Vector4(1f, 0.37f, order, billow));
                    uv3.Add(heart);
                }
                tris.Add(m); tris.Add(m + 2); tris.Add(m + 1);
                tris.Add(m); tris.Add(m + 3); tris.Add(m + 2);
                box.Encapsulate(new Bounds(c, Vector3.one * (r * 2.6f)));
            }

            // Rising trade-wind column: tighter darker ash puffs near the vent opening into grand billowy cumulus aloft
            const int Steps = 11;
            for (int k = 0; k < Steps; k++)
            {
                float u = k / (float)(Steps - 1);
                float driftX = (Mathf.Pow(u, 1.55f) * 560f + Mathf.Sin(u * 5.2f) * 34f) * S;
                float driftZ = (Mathf.Pow(u, 1.55f) * 230f + Mathf.Cos(u * 4.4f) * 26f) * S;
                float py = Mathf.Pow(u, 0.88f) * 520f * S;
                float r = Mathf.Lerp(82f, 185f, Mathf.Pow(u, 0.72f)) * S;
                Vector3 c = crater + new Vector3(driftX, py, driftZ);
                float kind = u < 0.45f ? 1f : 0f;   // smoky storm-ash lower down, sunlit steam cumulus higher up
                float sh0 = (float)Eastland.Hash(k * 13 + 5, 61);
                Puff(c, r, kind, sh0, 4f + (k % 2), u);

                // Cauliflower side billows so it reads as one organic Ghibli cloud plume
                for (int j = 0; j < 2; j++)
                {
                    float a = (float)Eastland.Hash(k * 29 + j * 7, 97) * Mathf.PI * 2f;
                    Vector3 off = new Vector3(Mathf.Cos(a) * r * 0.58f, r * (0.28f + 0.3f * j), Mathf.Sin(a) * r * 0.58f);
                    Puff(c + off, r * (0.48f + 0.14f * j), kind, (float)Eastland.Hash(k * 17 + j, 131), 4f, u, 1f);
                }
            }

            var mesh = new Mesh { name = "Volcano Plume" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetUVs(2, uv2);
            mesh.SetUVs(3, uv3);
            mesh.SetTriangles(tris, 0, false);
            mesh.bounds = box;
            meshes.Add(mesh);

            var go = new GameObject("Volcano Plume");
            go.transform.SetParent(transform, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = plumeMat;
            // dark ash smoke, not cloud: warm grey where the sun is on it, slate below. The cloud shader takes its colours from
            // the sky's own set (ToonSky), so the plume carries a set of its own (every kind of puff the same).
            bool lin = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Vector4[] Four(int rgb) { var c = EastlandScape.Hex(rgb); Vector4 v = lin ? c.linear : c; return new[] { v, v, v, v }; }
            var smoke = new MaterialPropertyBlock();
            smoke.SetVectorArray("_KindLit", Four(0x9c8f8e));
            smoke.SetVectorArray("_KindShade", Four(0x655d69));
            smoke.SetVectorArray("_KindBelly", Four(0x413a48));
            mr.SetPropertyBlock(smoke);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        /// <summary>A small harbour boat or sailboat sitting on the water.</summary>
        static void AddBoat(EastlandScape.Part p, Vector3 c, float yawDeg, float scale, Color32 hull, bool sail)
        {
            var q = Quaternion.Euler(0, yawDeg, 0);
            Vector3 f = q * Vector3.forward * (8.5f * scale);
            Vector3 s = q * Vector3.right * (2.6f * scale);
            Vector3 y0 = Vector3.up * -0.8f, y1 = Vector3.up * (1.8f * scale);
            Vector3 bow = c + f * 1.35f, sternL = c - f - s, sternR = c - f + s, midL = c + f * 0.3f - s, midR = c + f * 0.3f + s;
            // deck & hull sides
            p.Quad(sternL + y1, sternR + y1, midR + y1, midL + y1, Vector3.up, PierWood);
            p.Tri(midL + y1, midR + y1, bow + y1, Vector3.up, PierWood);
            p.Quad(sternL + y0, midL + y0, midL + y1, sternL + y1, -s.normalized, hull);
            p.Quad(sternR + y0, midR + y0, midR + y1, sternR + y1, s.normalized, hull);
            p.Quad(midL + y0, bow + y0, bow + y1, midL + y1, (-s + f).normalized, hull);
            p.Quad(midR + y0, bow + y0, bow + y1, midR + y1, (s + f).normalized, hull);
            p.Quad(sternL + y0, sternR + y0, sternR + y1, sternL + y1, -f.normalized, hull);
            if (sail)
            {
                Vector3 mastTop = c + Vector3.up * (14.5f * scale);
                Vector3 sailFoot = c - f * 0.75f + Vector3.up * (3.2f * scale);
                Vector3 sailFront = c + f * 0.45f + Vector3.up * (3.2f * scale);
                p.Tri(sailFront, sailFoot, mastTop, s.normalized, SailCream);
                p.Tri(sailFoot, sailFront, mastTop, -s.normalized, SailCream);
            }
            else
            {
                Shed(p, c - f * 0.1f + y1, yawDeg, 2.8f * scale, 1.7f * scale, 1.6f * scale, 0.4f * scale, PlasterWall, hull);
            }
        }

        /// <summary>A lightweight stylized toon tree (broad garden/island canopy or tall cypress) baked into the static mesh.</summary>
        static void AddStylizedTree(EastlandScape.Part p, Vector3 foot, float scale, bool tall, int seed)
        {
            Color32 leaf = seed % 3 == 0 ? CanopyA : seed % 3 == 1 ? CanopyB : CanopyC;
            if (tall)
            {
                EastlandScape.Tower(p, foot, 1.3f * scale, 0.9f * scale, -1f, 6f * scale, 5, TrunkWood);
                EastlandScape.Tower(p, foot, 4.8f * scale, 0.5f * scale, 5f * scale, 22f * scale, 6, leaf);
            }
            else
            {
                EastlandScape.Tower(p, foot, 1.5f * scale, 1.1f * scale, -1f, 6f * scale, 5, TrunkWood);
                AddPuffBall(p, foot + Vector3.up * (10.5f * scale), 7.4f * scale, 5.8f * scale, leaf);
                AddPuffBall(p, foot + new Vector3(3.2f * scale, 9.2f * scale, 2.4f * scale), 5.0f * scale, 4.0f * scale, CanopyC);
            }
        }

        /// <summary>An asymmetric craggy Porco Rosso sea stack cluster (main spire, shoulder buttress, and mossy cap).</summary>
        static void AddSeaStack(EastlandScape.Part p, Vector3 baseSea, float radius, float height, int seed)
        {
            float ang = (float)Eastland.Hash(seed * 23 + 7, 151) * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            // main tall rugged rock spire (5-sided angular crag)
            EastlandScape.Tower(p, baseSea, radius * 1.15f, radius * 0.55f, -26f, height * 0.72f, 5, StackRock);
            EastlandScape.Tower(p, baseSea + dir * (radius * 0.14f), radius * 0.58f, radius * 0.24f, height * 0.66f, height, 5, StackRock);
            // secondary shoulder buttress and low offshore crag
            EastlandScape.Tower(p, baseSea - dir * (radius * 0.65f) + side * (radius * 0.22f), radius * 0.72f, radius * 0.28f, -24f, height * 0.56f, 5, StackRock);
            EastlandScape.Tower(p, baseSea + side * (radius * 0.85f), radius * 0.42f, radius * 0.14f, -18f, height * 0.30f, 5, StackRock);
            // mossy green cap tucked on the main shoulder + wind-swept trees
            AddPuffBall(p, baseSea - dir * (radius * 0.58f) + side * (radius * 0.20f) + Vector3.up * (height * 0.57f), radius * 0.34f, height * 0.09f, StackMoss);
            AddStylizedTree(p, baseSea - dir * (radius * 0.52f) + Vector3.up * (height * 0.56f), 0.85f, true, seed);
        }

        /// <summary>A clean low-poly faceted dome/puff (octahedral-ring ellipsoid) for toon tree crowns.</summary>
        static void AddPuffBall(EastlandScape.Part p, Vector3 c, float rx, float ry, Color32 col)
        {
            const int Rings = 4, Sides = 7;
            Vector3 Pt(int r, int s)
            {
                float phi = Mathf.PI * (r / (float)Rings - 0.5f);
                float th = s * Mathf.PI * 2f / Sides;
                return c + new Vector3(Mathf.Cos(phi) * Mathf.Cos(th) * rx, Mathf.Sin(phi) * ry, Mathf.Cos(phi) * Mathf.Sin(th) * rx);
            }
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Sides; s++)
                {
                    Vector3 a = Pt(r, s), b = Pt(r, s + 1), d = Pt(r + 1, s + 1), e = Pt(r + 1, s);
                    Vector3 mid = (a + b + d + e) * 0.25f;
                    Vector3 n = (mid - c).normalized;
                    if (r == 0) p.Tri(a, d, e, n, col);
                    else if (r == Rings - 1) p.Tri(a, b, e, n, col);
                    else p.Quad(a, b, d, e, n, col);
                }
        }
    }
}
