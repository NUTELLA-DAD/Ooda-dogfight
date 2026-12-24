using System;
using System.Collections.Generic;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The cloud sea: a vast skyscape of toon cloud out over the open sea, south-east of the island, for the Cloud Sea arena.
    /// A rolling deck of cloud lies under the fight with holes down to the sea; towering cumulus stand up out of it on every
    /// side, a few of them grown into thunderheads with anvils and rain; loose heaps of fair-weather cumulus drift at the
    /// heights the fight is flown at; and streaks of cirrus run high above. The start line is kept clear (a corridor along the
    /// arena's axis), so every start begins in open air with towers either side.
    ///
    /// Each cloud is a bank of puffs, the same round, inked puffs as the island's toon clouds (Fx/ToonSky, ToonCloud.shader):
    /// Fx/CloudScape draws them, and Density tells how deep in cloud a point is (the screen whites out as you fly in). The
    /// clouds stand still (they billow, they do not drift), so a cloud you saw is still there when you get to it. The layout
    /// comes from a fixed seed, the same on every machine. Pure C#, immutable once made, safe to read from any thread. Metres,
    /// x east, y up, z north (Unity's frame).
    /// </summary>
    public sealed class Skyscape
    {
        /// <summary>The kinds of cloud, as ToonSky.Kind and ToonCloud.shader number them.</summary>
        public const byte Cumulus = 0, Storm = 1, Cirrus = 2, Low = 3, Rain = 4;

        /// <summary>One puff: its middle, its radius (the stretch widens it across), the height it is cut flat at, its bank.</summary>
        public struct Puff
        {
            public float x, y, z, r, stretch, cutY;
            public byte kind;
            public int bank;
        }

        /// <summary>One cloud: its heart (the middle the puffs are laid round), its base and top, its kind, and its puffs
        /// (puffs[first] to puffs[first + count - 1]).</summary>
        public struct Bank
        {
            public float x, y, z, baseY, topY;
            public byte kind;
            public int first, count;
        }

        /// <summary>The middle of the cloud sea (and of its arena), metres.</summary>
        public const float CentreX = 20000f, CentreZ = -20000f;
        /// <summary>How far out from the middle the clouds reach, metres (a disc).</summary>
        public const float RadiusM = 12000f;
        /// <summary>The cloud deck: its flat base, and about where its puffs' tops roll (the highest reach a little over), metres over the sea.</summary>
        public const float DeckBaseM = 420f, DeckTopM = 1150f;
        /// <summary>The start line's direction, degrees clockwise from north, and the corridor along it kept clear of cloud.</summary>
        public const double AxisDeg = 60;
        public const float CorridorHalfLengthM = 3900f, CorridorHalfWidthM = 1300f;
        /// <summary>The usual (Medium) start height, ft: Low (-1100) and a low perch start over the deck, High (+4400) up among the tower tops.</summary>
        public const double StartAltFt = 7500;

        public readonly Puff[] puffs;
        public readonly Bank[] banks;
        public readonly int towers, storms, heaps;

        // a hash of the puffs by square cells over the sea, for Density
        const float CellM = 400f;
        readonly int cells;
        readonly float minX, minZ;
        readonly int[] cellStart, cellPuffs;

        static Skyscape sky;
        static readonly object gate = new object();

        /// <summary>The cloud sea, made once (the first call) and shared.</summary>
        public static Skyscape Sky
        {
            get
            {
                if (sky != null) return sky;
                lock (gate) { if (sky == null) sky = Make(1944); }
                return sky;
            }
        }

        /// <summary>Whether a point (metres, x east, z north) is out over the cloud sea.</summary>
        public static bool Over(double xM, double zM)
        {
            double dx = xM - CentreX, dz = zM - CentreZ;
            return dx * dx + dz * dz < (RadiusM + 1500.0) * (RadiusM + 1500.0);
        }

        /// <summary>How far along the start line and across it a point is from the middle, metres.</summary>
        public static void ToAxis(double xM, double zM, out double along, out double across)
        {
            double a = AxisDeg * Math.PI / 180, dx = xM - CentreX, dz = zM - CentreZ;
            along = dx * Math.Sin(a) + dz * Math.Cos(a);
            across = dx * Math.Cos(a) - dz * Math.Sin(a);
        }

        /// <summary>Where Density's cloud begins, in a puff's radii.</summary>
        public const float EdgeR = 1.1f;

        /// <summary>How deep in cloud the point is: 0 in clear air, 1 well inside a puff (it rises over the outer part of each).</summary>
        public float Density(float x, float y, float z)
        {
            int i = (int)Math.Floor((x - minX) / CellM), j = (int)Math.Floor((z - minZ) / CellM);
            if (i < 0 || j < 0 || i >= cells || j >= cells) return 0f;
            int c = j * cells + i;
            float best = 0f;
            for (int k = cellStart[c]; k < cellStart[c + 1]; k++)
            {
                var p = puffs[cellPuffs[k]];
                if (p.kind == Rain) continue;
                // (drawn, a puff's edge wanders between 0.84 and 1 of its radius, and it thins away as you come within 1.5
                // radii of its middle: count the cloud from a little outside it, so the white comes up as the puff goes)
                float rh = p.r * p.stretch * EdgeR, rv = p.r * EdgeR;
                float dx = (x - p.x) / rh, dy = (y - p.y) / rv, dz = (z - p.z) / rh;
                float q2 = dx * dx + dy * dy + dz * dz;
                if (q2 >= 1f) continue;
                float d = 1f - Smooth(0.45f, 1f, (float)Math.Sqrt(q2));
                // (cut flat underneath: under the base there is no cloud)
                d *= Smooth(p.cutY - 15f, p.cutY + 40f, y);
                if (d > best) best = d;
            }
            return best;
        }

        /// <summary>How deep in cloud counts as hidden: a plane that far in, or a line of sight that passes that deep, is out of sight.</summary>
        public const float HideDensity = 0.5f;
        /// <summary>The step along a line of sight, metres (smaller than the smallest puff's thick middle).</summary>
        const float SightStepM = 60f;
        /// <summary>
        /// How much thick cloud a line of sight must pass through, metres in all, before it hides what is at the other
        /// end. One thick sample used to be enough, so a line that clipped the edge of a puff, or a plane just brushing
        /// one, was hidden though it looked to be in the open.
        /// </summary>
        public const float HideDepthM = 150f;

        /// <summary>Cloud between two points (metres, Unity's frame), thick enough to hide one from the other (HideDepthM of
        /// it along the line, either end included): an eye can't see through it (a radar can).</summary>
        public bool Hides(float ax, float ay, float az, float bx, float by, float bz)
        {
            float dx = bx - ax, dy = by - ay, dz = bz - az;
            float len = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1f) return Density(ax, ay, az) > HideDensity;
            int n = Math.Max(1, (int)Math.Ceiling(len / SightStepM));
            // the thick cloud along the line adds up, a step for each thick sample; a line shorter than the depth asked
            // for (two planes close together in the same cloud) is hidden when it is thick all the way
            float step = len / n, thick = 0f, need = Math.Min(HideDepthM, len);
            for (int k = 0; k <= n; k++)
            {
                float t = (float)k / n, y = ay + dy * t;
                if (y > 8000f || y < DeckBaseM - 100f) continue;   // (over the cirrus and under the deck: no cloud)
                if (Density(ax + dx * t, y, az + dz * t) <= HideDensity) continue;
                thick += step;
                if (thick >= need) return true;
            }
            return false;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Math.Max(0f, Math.Min(1f, (x - a) / (b - a)));
            return t * t * (3f - 2f * t);
        }

        Skyscape(List<Puff> p, List<Bank> b, int towerCount, int stormCount, int heapCount)
        {
            puffs = p.ToArray(); banks = b.ToArray(); towers = towerCount; storms = stormCount; heaps = heapCount;
            float reach = RadiusM + 4000f;
            minX = CentreX - reach; minZ = CentreZ - reach;
            cells = (int)Math.Ceiling(2 * reach / CellM);
            var lists = new List<int>[cells * cells];
            for (int k = 0; k < puffs.Length; k++)
            {
                var q = puffs[k];
                if (q.kind == Rain) continue;
                float rh = q.r * q.stretch * EdgeR;
                int i0 = Clamp((int)Math.Floor((q.x - rh - minX) / CellM)), i1 = Clamp((int)Math.Floor((q.x + rh - minX) / CellM));
                int j0 = Clamp((int)Math.Floor((q.z - rh - minZ) / CellM)), j1 = Clamp((int)Math.Floor((q.z + rh - minZ) / CellM));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                        (lists[j * cells + i] ?? (lists[j * cells + i] = new List<int>())).Add(k);
            }
            cellStart = new int[cells * cells + 1];
            var all = new List<int>();
            for (int c = 0; c < lists.Length; c++)
            {
                cellStart[c] = all.Count;
                if (lists[c] != null) all.AddRange(lists[c]);
            }
            cellStart[lists.Length] = all.Count;
            cellPuffs = all.ToArray();
        }

        int Clamp(int i) => i < 0 ? 0 : i >= cells ? cells - 1 : i;

        // ---------- the layout ----------

        // stable hashes, so the clouds are the same every run and on every machine
        static uint H(uint x) { x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16; return x; }
        static float R01(int a, int b) => (H((uint)a * 73856093U ^ H((uint)b * 19349663U + 0x9e3779b9U)) & 0xffffff) / 16777216f;
        static float Rng(int a, int b, float lo, float hi) => lo + (hi - lo) * R01(a, b);

        /// <summary>Smooth value noise, 0 to 1, over cells of size m.</summary>
        static float Noise(int seed, float x, float z, float m)
        {
            float fx = x / m, fz = z / m;
            int i = (int)Math.Floor(fx), j = (int)Math.Floor(fz);
            float u = fx - i, v = fz - j;
            u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            float N(int a, int b) => R01(seed + a * 7919, b * 104729 + 31);
            float n0 = N(i, j) + (N(i + 1, j) - N(i, j)) * u, n1 = N(i, j + 1) + (N(i + 1, j + 1) - N(i, j + 1)) * u;
            return n0 + (n1 - n0) * v;
        }

        /// <summary>How far a point (metres) lies outside the start corridor: negative inside it.</summary>
        public static float OutsideCorridor(float x, float z)
        {
            ToAxis(x, z, out double along, out double across);
            double a = Math.Abs(along) - CorridorHalfLengthM, c = Math.Abs(across) - CorridorHalfWidthM;
            if (a <= 0 && c <= 0) return (float)Math.Max(a, c);
            return (float)Math.Sqrt(Math.Max(a, 0) * Math.Max(a, 0) + Math.Max(c, 0) * Math.Max(c, 0));
        }

        static Skyscape Make(int seed)
        {
            var puffs = new List<Puff>(9000);
            var banks = new List<Bank>(512);
            // the wind the island's clouds ride (ToonSky.Wind): the towers lean with it and the cirrus streaks along it
            float wx = 0.8f, wz = 0.6f;

            int bankNo = 0;
            float hx = 0, hy = 0, hz = 0, bBase = 0, bTop = 0; byte bKind = 0; int bFirst = 0;
            void Begin(float x, float y, float z, float baseY, float topY, byte kind)
            {
                hx = x; hy = y; hz = z; bBase = baseY; bTop = topY; bKind = kind; bFirst = puffs.Count;
            }
            void End()
            {
                if (puffs.Count == bFirst) return;
                banks.Add(new Bank { x = hx, y = hy, z = hz, baseY = bBase, topY = bTop, kind = bKind, first = bFirst, count = puffs.Count - bFirst });
                bankNo++;
            }
            void Add(float x, float y, float z, float r, byte kind, float stretch, float cutY) =>
                puffs.Add(new Puff { x = x, y = y, z = z, r = r, kind = kind, stretch = stretch, cutY = cutY, bank = bankNo });

            // ---- the deck: a rolling floor of cloud, in tiles (each a bank), with holes down to the sea
            const float Tile = 3000f, Spacing = 430f;
            int tiles = (int)Math.Ceiling(RadiusM / Tile);
            for (int tj = -tiles; tj < tiles; tj++)
                for (int ti = -tiles; ti < tiles; ti++)
                {
                    float x0 = CentreX + ti * Tile, z0 = CentreZ + tj * Tile;
                    Begin(x0 + Tile / 2, DeckBaseM + 250f, z0 + Tile / 2, DeckBaseM, DeckTopM, Cumulus);
                    int n = (int)(Tile / Spacing);
                    for (int b = 0; b < n; b++)
                        for (int a = 0; a < n; a++)
                        {
                            int s = seed * 17 + (ti + 64) * 9973 + (tj + 64) * 5279 + b * 211 + a * 13;
                            float x = x0 + (a + 0.5f) * Spacing + Rng(s, 1, -0.38f, 0.38f) * Spacing;
                            float z = z0 + (b + 0.5f) * Spacing + Rng(s, 2, -0.38f, 0.38f) * Spacing;
                            float dx = x - CentreX, dz = z - CentreZ, d = (float)Math.Sqrt(dx * dx + dz * dz);
                            if (d > RadiusM) continue;
                            // holes: where the noise is low, and more of them toward the edge, so the deck frays out
                            float hole = Noise(seed + 5, x, z, 2600f) * 0.75f + Noise(seed + 6, x, z, 900f) * 0.25f;
                            if (hole < 0.34f + 0.2f * Smooth(RadiusM * 0.75f, RadiusM, d)) continue;
                            float swell = Noise(seed + 7, x, z, 1800f);   // the deck rolls: higher puffs where it swells
                            float r = Rng(s, 3, 270f, 385f) * (0.82f + 0.35f * swell);
                            float y = DeckBaseM + r * 0.44f + swell * 155f + Rng(s, 4, 0f, 55f);
                            Add(x, y, z, r, Cumulus, Rng(s, 5, 1.24f, 1.62f), DeckBaseM);
                        }
                    End();
                }

            // ---- the towers: varied cumulus cathedrals, spires, mesas, and true anvil thunderheads clear of the start corridor
            var tw = new List<(float x, float z, float w, float top, bool storm, int style)>();
            for (int tries = 0; tries < 2500 && tw.Count < 58; tries++)
            {
                int s = seed * 29 + tries * 7;
                float a = Rng(s, 1, 0f, (float)(2 * Math.PI)), d = RadiusM * 0.92f * (float)Math.Sqrt(R01(s, 2));
                float x = CentreX + (float)Math.Cos(a) * d, z = CentreZ + (float)Math.Sin(a) * d;
                int style = tw.Count % 3;   // 0: broad cathedral, 1: tall congestus spire, 2: wide stepped mesa
                float w = style == 2 ? Rng(s, 3, 620f, 1080f) : style == 0 ? Rng(s, 3, 560f, 980f) : Rng(s, 3, 440f, 780f);
                bool storm = tw.Count % 12 == 5 && d > 4500f;   // iconic cumulonimbus anvil thunderheads out around the arena
                if (storm) w = Rng(s, 3, 760f, 1040f);
                float reachCorridor = storm ? w * 4.3f + 350f : style == 2 ? w * 2.2f + 300f : w * 1.85f + 280f;
                if (OutsideCorridor(x, z) < reachCorridor) continue;
                bool crowded = false;
                foreach (var t in tw)
                {
                    float ex = t.x - x, ez = t.z - z;
                    if (ex * ex + ez * ez < (t.w + w + 450f) * (t.w + w + 450f)) { crowded = true; break; }
                }
                if (crowded) continue;
                float top = storm ? Rng(s, 4, 6100f, 6900f)
                          : style == 2 ? Rng(s, 4, 2100f, 3000f)
                          : style == 0 ? Rng(s, 4, 3400f, 5200f)
                          : Rng(s, 4, 2900f, 4700f);
                tw.Add((x, z, w, top, storm, style));
            }
            int towerCount = 0, stormCount = 0;
            foreach (var t in tw)
            {
                int s = seed * 41 + towerCount * 997;
                byte kind = t.storm ? Storm : Cumulus;
                float baseY = DeckTopM - 220f, H = t.top - baseY;
                Begin(t.x, baseY + H * 0.42f, t.z, baseY, t.top, kind);
                float px = -wz, pz = wx;   // crosswind horizontal unit vector

                if (t.storm)
                {
                    // True cumulonimbus incus (anvil thunderhead): broad dark rain-shelf base, massive boiling updraft trunk
                    // flaring like a chalice into a thick unified flat-topped sunlit anvil canopy + subtle overshooting dome.
                    float T = t.w;
                    float anvilFloor = t.top - T * 1.15f;
                    int levels = Math.Max(6, (int)Math.Ceiling((anvilFloor - baseY + T * 0.6f) / (T * 0.65f)));
                    for (int j = 0; j < levels; j++)
                    {
                        float f = j / (levels - 1f);
                        // Broad wall-cloud base (1.40T), sculpted waist (0.88T), broad flaring throat into anvil (1.78T).
                        float flare = Smooth(0.52f, 1.0f, f) * 0.90f;
                        float baseSkirt = (1f - Smooth(0f, 0.28f, f)) * 0.52f;
                        float ring = T * (0.88f + baseSkirt + flare);
                        int per = (j == 0 || j >= levels - 2) ? 9 : 7;
                        float lean = f * f * T * 0.72f;
                        float y = baseY + T * 0.35f + f * (anvilFloor - baseY + T * 0.42f);
                        for (int k = 0; k < per; k++)
                        {
                            int q = s + j * 97 + k * 13;
                            float a = (k + Rng(q, 3, -0.25f, 0.25f)) / per * (float)(2 * Math.PI);
                            float rr = ring * Rng(q, 4, 0.22f, 0.84f);
                            float r = T * Rng(q, 5, 0.58f, 0.80f) * (j == 0 ? 1.06f : 1f);
                            Add(t.x + (float)Math.Cos(a) * rr + wx * lean, y, t.z + (float)Math.Sin(a) * rr + wz * lean, r, Storm, j == 0 ? 1.25f : 1.08f, baseY);
                        }
                    }
                    // Solid core spine filling the center of the updraft column so there are zero see-through gaps.
                    for (int j = 0; j < 5; j++)
                    {
                        float f = (j + 0.5f) / 5f;
                        float lean = f * f * T * 0.72f;
                        Add(t.x + wx * lean, baseY + T * 0.5f + f * (anvilFloor - baseY), t.z + wz * lean, T * 0.82f, Storm, 1.12f, baseY);
                    }
                    // Thick unified flat-topped wind-sheared anvil canopy (incus): overlaps solidly into one continuous snow-white
                    // tropopause ceiling sweeping from -1.25T upwind to +3.90T downwind, tapering cleanly at its outer tip.
                    float cx = t.x + wx * T * 0.72f, cz = t.z + wz * T * 0.72f;
                    const int AnvilRings = 44;
                    for (int k = 0; k < AnvilRings; k++)
                    {
                        int q = s + 9000 + k * 19;
                        float frac = (k + 0.5f) / AnvilRings;
                        float u = -1.25f + 5.15f * (float)Math.Pow(frac, 0.85) + Rng(q, 1, -0.15f, 0.15f);
                        float widthT = u < 0.35f ? 0.68f + 0.32f * Smooth(-1.25f, 0.35f, u)
                                                 : 1.0f - 0.58f * Smooth(0.35f, 3.90f, u);
                        float v = Rng(q, 2, -1f, 1f) * widthT * T * 2.08f;
                        float thin = Smooth(0.65f, 3.70f, u);
                        float r = T * Rng(q, 5, 0.56f, 0.74f) * (1f - 0.52f * thin);
                        // Tightly aligned flat tropopause ceiling right at t.top so the top reads as a clean anvil roof.
                        float y = t.top - r * Rng(q, 6, 0.56f, 0.72f) - (1f - thin) * T * 0.08f;
                        float cutY = t.top - T * (1.08f - 0.74f * thin);
                        float stretch = Rng(q, 7, 1.55f, 2.20f) * (1f + 0.18f * thin);
                        Add(cx + wx * (u * T) + px * v, y, cz + wz * (u * T) + pz * v, r, Storm, stretch, cutY);
                    }
                    // Subtle compact overshooting dome bulging gently over the updraft center (never a separate tall blob on top).
                    for (int k = 0; k < 3; k++)
                    {
                        int q = s + 5000 + k * 17;
                        float a = Rng(q, 3, 0f, (float)(2 * Math.PI)), rr = T * 0.36f * (float)Math.Sqrt(R01(q, 4));
                        float r = T * Rng(q, 5, 0.34f, 0.44f);
                        Add(cx + (float)Math.Cos(a) * rr, t.top - r * Rng(q, 6, 0.48f, 0.65f), cz + (float)Math.Sin(a) * rr, r, Storm, 1.18f, anvilFloor);
                    }
                    // Rain curtains falling out of the broad dark storm base to the sea.
                    for (int k = 0; k < 3; k++)
                    {
                        int q = s + 11000 + k * 23;
                        float a = (k + Rng(q, 3, -0.3f, 0.3f)) / 3f * (float)(2 * Math.PI), rr = Rng(q, 4, 0.2f, 0.6f) * T;
                        float h = DeckBaseM + 20f, w = T * Rng(q, 5, 0.55f, 0.85f);
                        Add(t.x + (float)Math.Cos(a) * rr, h * 0.5f, t.z + (float)Math.Sin(a) * rr, h * 0.5f, Rain, w / (h * 0.5f), float.MinValue);
                    }
                    stormCount++;
                }
                else
                {
                    // Varied cumulus silhouettes: broad cathedrals (0), towering spires (1), or wide stepped mesa banks (2).
                    int levels = Math.Max(3, (int)Math.Ceiling(H / (t.w * (t.style == 2 ? 0.62f : 0.72f))));
                    for (int j = 0; j < levels; j++)
                    {
                        float f = j / (levels - 1f);
                        float ring = t.style == 2 ? t.w * (1.25f - 0.18f * f)
                                   : t.style == 0 ? t.w * (1.22f - 0.44f * f)
                                   : t.w * (0.98f - 0.32f * f);
                        int per = j == 0 ? 9 : (t.style == 2 ? 8 : 7);
                        for (int k = 0; k < per; k++)
                        {
                            int q = s + j * 97 + k * 13;
                            float a = (k + Rng(q, 3, -0.32f, 0.32f)) / per * (float)(2 * Math.PI), rr = ring * Rng(q, 4, 0.20f, 0.78f);
                            float r = t.w * Rng(q, 5, 0.54f, 0.78f) * (j == 0 ? 0.95f : 1f);
                            float stretch = t.style == 2 ? Rng(q, 7, 1.18f, 1.48f) : (j == 0 ? 1.18f : 1.04f);
                            float lean = f * f * t.w * (t.style == 1 ? 0.65f : 0.35f);
                            Add(t.x + (float)Math.Cos(a) * rr + wx * lean, baseY + r * 0.45f + f * (H - r * 1.05f), t.z + (float)Math.Sin(a) * rr + wz * lean, r, kind, stretch, baseY);
                        }
                    }
                    // Crown turrets heaped tightly on top (broad arched top for mesas, towering heads for cathedrals).
                    int crownCount = t.style == 0 ? 8 : 6;
                    for (int k = 0; k < crownCount; k++)
                    {
                        int q = s + 5000 + k * 17;
                        float a = Rng(q, 3, 0f, (float)(2 * Math.PI)), rr = t.w * (t.style == 2 ? 0.65f : 0.42f) * (float)Math.Sqrt(R01(q, 4));
                        float r = t.w * Rng(q, 5, 0.45f, 0.66f);
                        float lean = t.w * (t.style == 1 ? 0.65f : 0.35f);
                        Add(t.x + (float)Math.Cos(a) * rr + wx * lean, t.top - r * Rng(q, 6, 0.48f, 0.95f), t.z + (float)Math.Sin(a) * rr + wz * lean, r, kind, t.style == 2 ? 1.28f : 1.04f, baseY);
                    }
                    // Wisps inside: small puffs through the body, so flying through one has cloud streaming past in the white.
                    for (int k = 0; k < 12; k++)
                    {
                        int q = s + 7000 + k * 19;
                        float a = Rng(q, 3, 0f, (float)(2 * Math.PI)), rr = t.w * 0.38f * (float)Math.Sqrt(R01(q, 4));
                        Add(t.x + (float)Math.Cos(a) * rr, baseY + Rng(q, 6, 0.15f, 0.8f) * H, t.z + (float)Math.Sin(a) * rr, t.w * Rng(q, 5, 0.16f, 0.26f), kind, 1f, baseY);
                    }
                }
                End();
                towerCount++;
            }

            // ---- stratified fair-weather cumulus humilis (lower flat condensation level) & higher altocumulus banks
            int heapCount = 0;
            for (int tries = 0; tries < 5000 && heapCount < 240; tries++)
            {
                int s = seed * 53 + tries * 11;
                float a = Rng(s, 1, 0f, (float)(2 * Math.PI)), d = (RadiusM - 400f) * (float)Math.Sqrt(R01(s, 2));
                float x = CentreX + (float)Math.Cos(a) * d, z = CentreZ + (float)Math.Sin(a) * d;
                // Two natural atmospheric cloud layers instead of uniform vertical scatter:
                // 65% fair-weather cumulus humilis sitting near a calm condensation shelf (~1550-2100m),
                // 35% higher puffy altocumulus / cumulus mediocris drifting at ~2850-3800m.
                bool highLayer = R01(s, 9) > 0.65f;
                float S = highLayer ? Rng(s, 3, 220f, 480f) : Rng(s, 3, 280f, 640f);
                float baseY = highLayer ? Rng(s, 4, 2850f, 3850f) : Rng(s, 4, 1520f, 2080f);
                float heapReach = S * (highLayer ? 2.4f : 2.0f) + 250f;
                if (OutsideCorridor(x, z) < heapReach) continue;
                bool inTower = false;
                foreach (var t in tw)
                {
                    float ex = t.x - x, ez = t.z - z;
                    if (baseY < t.top && ex * ex + ez * ez < (t.w * 1.25f + S * 1.4f) * (t.w * 1.25f + S * 1.4f)) { inTower = true; break; }
                }
                if (inTower) continue;
                float topH = highLayer ? S * 0.95f : S * 1.35f;
                float puffStretch = highLayer ? Rng(s, 10, 1.35f, 1.75f) : Rng(s, 10, 1.15f, 1.45f);
                Begin(x, baseY + topH * 0.45f, z, baseY, baseY + topH, Cumulus);
                int rim = 4 + (int)(R01(s, 5) * 2.99f);
                for (int k = 0; k < rim; k++)
                {
                    int q = s + k * 13;
                    float aa = (k + Rng(q, 3, -0.25f, 0.25f)) / rim * (float)(2 * Math.PI), rr = S * Rng(q, 4, 0.48f, 0.74f);
                    float r = S * Rng(q, 5, 0.50f, 0.70f);
                    Add(x + (float)Math.Cos(aa) * rr, baseY + r * 0.38f, z + (float)Math.Sin(aa) * rr, r, Cumulus, puffStretch, baseY);
                }
                int heap = 4 + (int)(R01(s, 6) * 4.99f);
                for (int k = 0; k < heap; k++)
                {
                    int q = s + 5000 + k * 17;
                    float aa = Rng(q, 3, 0f, (float)(2 * Math.PI)), rr = (float)Math.Sqrt(R01(q, 4)) * 0.52f, mid = 1f - rr * rr / 0.27f * 0.7f;
                    float r = S * (0.55f + 0.48f * mid) * Rng(q, 5, 0.85f, 1.12f);
                    Add(x + (float)Math.Cos(aa) * rr * S, baseY + r * 0.34f + mid * topH * Rng(q, 6, 0.20f, 0.65f), z + (float)Math.Sin(aa) * rr * S, r, Cumulus, puffStretch * 0.92f, baseY);
                }
                End();
                heapCount++;
            }

            // ---- cirrus: sweeping long high-altitude ice-crystal wind streaks (6900-7900m)
            for (int st = 0; st < 26; st++)
            {
                int s = seed * 67 + st * 101;
                float a = Rng(s, 1, 0f, (float)(2 * Math.PI)), d = RadiusM * (float)Math.Sqrt(R01(s, 2));
                float x = CentreX + (float)Math.Cos(a) * d, z = CentreZ + (float)Math.Sin(a) * d, y = Rng(s, 3, 6900f, 7850f);
                float len = Rng(s, 4, 3400f, 6200f);
                int m = 7 + (int)(R01(s, 5) * 3.99f);
                Begin(x, y, z, y - 400f, y + 200f, Cirrus);
                for (int k = 0; k < m; k++)
                {
                    int q = s + k * 7;
                    float u = k / (m - 1f) * 2f - 1f;
                    float r = Rng(q, 5, 190f, 320f) * (1.15f - 0.55f * Math.Abs(u));
                    Add(x + wx * u * len * 0.5f, y + Rng(q, 6, -35f, 35f), z + wz * u * len * 0.5f, r, Cirrus, Rng(q, 7, 3.4f, 4.8f), y - r * 10f);
                }
                End();
            }

            return new Skyscape(puffs, banks, towerCount, stormCount, heapCount);
        }
    }
}
