using System.Collections.Generic;
using UnityEngine;

namespace Ooda.Fx
{
    /// <summary>
    /// The shapes of the Adlerhorst (Turn/Core/Castle.cs), the enemy castle on its summit in the snowy north, as flat-shaded
    /// faces painted per vertex for the toon land's material: a crag of rock under it down to the mountain, a curtain wall
    /// with battlements round the summit, round towers with pointed roofs at its corners, a tall square keep hung with red
    /// banners, and a long stone hall with a steep roof looking down the valley (the Eagle's Nest's lodge). The flags on
    /// the poles are CastleScape's: they move. Also the heavy flak's guns (an 88 on its cross base in a ring of sandbags).
    /// Metres, in the castle's own frame: y up, the courtyard's floor at 0, +z toward the main valley. Plain maths only.
    /// </summary>
    internal static class CastleShape
    {
        static Color32 C(int rgb) => EastlandScape.Plain(EastlandScape.Hex(rgb));
        /// <summary>Dressed stone: the toon land's material cuts it in courses (its alpha 1).</summary>
        static Color32 D(int rgb) { var k = C(rgb); k.a = 255; return k; }

        // Storybook fairytale Alpine castle palette (Image 8): sunlit warm limestone masonry & vivid crimson turret roofs
        static Color32 G(int rgb) { var k = C(rgb); k.a = 100; return k; }   // lit as ground: an orange one glows like the lava
        // the villain's keep: black basalt walls, near-black slate roofs, windows glowing with the volcano's fire
        internal static readonly Color32 Stone = D(0x4a4550), StoneDark = D(0x34303a), StoneLight = D(0x625c66), Paving = C(0x3e3a40);
        internal static readonly Color32 Rock = C(0x887462), RockDark = C(0x695a52), Snow = C(0xf0f4f8);
        internal static readonly Color32 Roof = C(0x2b2630), RoofDark = C(0x1d1a22), Slate = C(0x2a2a36), Window = G(0xff841c), Wood = C(0x4a3226);
        internal static readonly Color32 Red = C(0xd9251e), RedDark = C(0x9e1812), Gold = C(0xe5b23a);
        internal static readonly Color32 FieldGrey = C(0x5e6357), GunDark = C(0x3e413a), Sandbag = C(0xb29e74), SandbagDark = C(0x917f59);

        /// <summary>The curtain wall's corners (x, z), round the summit: an uneven nine-sided ring about 46 m out.</summary>
        internal static readonly Vector2[] Ring = MakeRing(9, 46f, 7f, 11);

        /// <summary>Which of the ring's corners carry a round tower.</summary>
        internal static readonly int[] TowerAt = { 0, 2, 4, 6, 7 };

        internal const float WallHigh = 11f, WallThick = 2.6f, TowerR = 5.6f, TowerHigh = 20f, TowerCap = 9f;
        internal static readonly Vector3 KeepAt = new Vector3(-9f, 0, -8f);
        internal const float KeepHalf = 9f, KeepHigh = 33f, KeepCap = 9f;   // its roof's tip: 42 m (Castle.TallM)
        internal static readonly Vector3 HallAt = new Vector3(12f, 0, 16f);
        internal const float HallHalfLen = 15f, HallHalfDepth = 7f, HallHigh = 9f, HallRidge = 6f;

        static Vector2[] MakeRing(int n, float r, float wobble, int seed)
        {
            var pts = new Vector2[n];
            for (int k = 0; k < n; k++)
            {
                float a = (k + 0.15f * Hash(seed, k)) * Mathf.PI * 2f / n;
                float rr = r + wobble * (Hash(seed + 1, k) - 0.5f) * 2f;
                pts[k] = new Vector2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr);
            }
            return pts;
        }

        static float Hash(int a, int b)
        {
            uint x = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ 0x9e3779b9u;
            x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16;
            return (x & 0xffffff) / 16777216f;
        }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        /// <summary>
        /// The whole castle. depthM: how far under the courtyard the crag reaches (to below the lowest ground round it).
        /// poles: where each flag flies from (the tip of its pole) and how big it is, for CastleScape to wave.
        /// </summary>
        internal static void Build(EastlandScape.Part p, float depthM, List<(Vector3 top, float size)> poles)
        {
            Crag(p, depthM);
            Courtyard(p);
            Walls(p);
            foreach (int k in TowerAt) Tower(p, Ring[k], poles);
            Keep(p, poles);
            Hall(p);
        }

        // ---------- the rock and the courtyard ----------

        static void Crag(EastlandScape.Part p, float depth)
        {
            // the summit's rock: the ring pushed out a little at the top, flaring wider in three bands down to depth
            int n = 18;
            var top = new Vector3[n];
            float[] levels = { 0f, -0.25f, -0.6f, -1f };
            float[] spread = { 1.1f, 1.22f, 1.45f, 1.8f };
            var rings = new Vector3[levels.Length][];
            for (int l = 0; l < levels.Length; l++)
            {
                rings[l] = new Vector3[n];
                for (int k = 0; k < n; k++)
                {
                    float a = k * Mathf.PI * 2f / n;
                    float r = 46f * spread[l] * (0.9f + 0.22f * Hash(30 + l, k));
                    rings[l][k] = new Vector3(Mathf.Cos(a) * r, levels[l] * depth + (l == 0 ? -0.5f : 4f * (Hash(50 + l, k) - 0.5f)), Mathf.Sin(a) * r);
                }
            }
            for (int l = 0; l + 1 < levels.Length; l++)
                for (int k = 0; k < n; k++)
                {
                    Vector3 a = rings[l][k], b = rings[l][(k + 1) % n], c = rings[l + 1][(k + 1) % n], d = rings[l + 1][k];
                    Vector3 nrm = Vector3.Cross(b - a, d - a).normalized;
                    if (Vector3.Dot(nrm, (a + c) * 0.5f - new Vector3(0, (a.y + c.y) * 0.5f, 0)) < 0) nrm = -nrm;
                    var col = l == 0 ? Rock : (k + l) % 3 == 0 ? RockDark : Rock;
                    p.Tri(a, b, c, nrm, col);
                    p.Tri(a, c, d, nrm, (k + l) % 4 == 1 ? RockDark : col);
                }
            // a lip of snow on the crag's shoulders
            for (int k = 0; k < n; k += 2)
            {
                Vector3 a = rings[0][k], b = rings[0][(k + 1) % n];
                Vector3 o = new Vector3(a.x + b.x, 0, a.z + b.z).normalized * 3.5f;
                p.Quad(a + Vector3.up * 0.2f, b + Vector3.up * 0.2f, b + o + Vector3.down * 2.5f, a + o + Vector3.down * 2.5f, (Vector3.up + o.normalized).normalized, Snow);
            }
            // the top of the rock round the walls
            for (int k = 0; k < n; k++)
                p.Tri(Vector3.up * -0.4f, rings[0][k], rings[0][(k + 1) % n], Vector3.up, RockDark);
        }

        static void Courtyard(EastlandScape.Part p)
        {
            int n = Ring.Length;
            for (int k = 0; k < n; k++) p.Tri(new Vector3(0, 0.15f, 0), V(Ring[k], 0.15f), V(Ring[(k + 1) % n], 0.15f), Vector3.up, Paving);
        }

        // ---------- the curtain wall ----------

        static void Walls(EastlandScape.Part p)
        {
            int n = Ring.Length;
            for (int k = 0; k < n; k++)
            {
                Vector2 a = Ring[k], b = Ring[(k + 1) % n];
                Vector2 along = (b - a).normalized, outN = new Vector2(along.y, -along.x);
                if (Vector2.Dot(outN, (a + b) * 0.5f) < 0) outN = -outN;
                Vector2 ao = a + outN * (WallThick / 2), bo = b + outN * (WallThick / 2), ai = a - outN * (WallThick / 2), bi = b - outN * (WallThick / 2);
                Vector3 no = V(outN, 0), ni = -no;
                p.Quad(V(ao, -6f), V(bo, -6f), V(bo, WallHigh), V(ao, WallHigh), no, Stone);
                p.Quad(V(ai, 0f), V(bi, 0f), V(bi, WallHigh - 1.2f), V(ai, WallHigh - 1.2f), ni, StoneDark);
                p.Quad(V(ai, WallHigh - 1.2f), V(bi, WallHigh - 1.2f), V(bo, WallHigh - 1.2f), V(ao, WallHigh - 1.2f), Vector3.up, Paving);   // the wall walk
                p.Quad(V(ai, WallHigh - 1.2f), V(bi, WallHigh - 1.2f), V(bi, WallHigh), V(ai, WallHigh), ni, Stone);                     // its parapet's back, low
                // a string course of darker stone a little under the top
                p.Quad(V(ao + outN * 0.25f, WallHigh - 2.2f), V(bo + outN * 0.25f, WallHigh - 2.2f), V(bo + outN * 0.25f, WallHigh - 1.6f), V(ao + outN * 0.25f, WallHigh - 1.6f), no, StoneDark);
                // the merlons along the outer edge
                float len = Vector2.Distance(a, b);
                int m = Mathf.Max(2, Mathf.FloorToInt(len / 3.6f));
                for (int j = 0; j < m; j++)
                {
                    if (j % 2 == 1) continue;
                    float u0 = (j + 0.2f) / m, u1 = (j + 1f) / m;
                    Vector2 p0 = Vector2.Lerp(ao, bo, u0), p1 = Vector2.Lerp(ao, bo, u1);
                    Box(p, (p0 + p1) * 0.5f - outN * 0.5f, WallHigh, WallHigh + 1.9f, along, Vector2.Distance(p0, p1) * 0.5f, 0.55f, Stone, StoneLight);
                }
                // two dark arrow slits on each long stretch
                if (len > 20f)
                    foreach (float u in new[] { 0.33f, 0.66f })
                    {
                        Vector2 c = Vector2.Lerp(ao, bo, u) + outN * 0.05f;
                        p.Quad(V(c - along * 0.35f, 4.5f), V(c + along * 0.35f, 4.5f), V(c + along * 0.35f, 7f), V(c - along * 0.35f, 7f), no, Window);
                    }
            }
            // the gate: a dark arch in the wall that faces the valley (+z), with a red banner over it
            int g = 0; float best = float.MinValue;
            for (int k = 0; k < n; k++) { float z = (Ring[k].y + Ring[(k + 1) % n].y) * 0.5f; if (z > best) { best = z; g = k; } }
            Vector2 ga = Ring[g], gb = Ring[(g + 1) % n], gm = (ga + gb) * 0.5f, gal = (gb - ga).normalized, gout = new Vector2(gal.y, -gal.x);
            if (Vector2.Dot(gout, gm) < 0) gout = -gout;
            Vector2 gc = gm + gout * (WallThick / 2 + 0.06f);
            Vector3 gn = V(gout, 0);
            p.Quad(V(gc - gal * 2.6f, 0f), V(gc + gal * 2.6f, 0f), V(gc + gal * 2.6f, 5.5f), V(gc - gal * 2.6f, 5.5f), gn, Window);
            p.Tri(V(gc - gal * 2.6f, 5.5f), V(gc + gal * 2.6f, 5.5f), V(gc, 7.2f), gn, Window);
            Banner(p, gc + gout * 0.05f, gal, gn, 8.6f, 9.6f, 2.2f);
        }

        // ---------- the towers ----------

        static void Tower(EastlandScape.Part p, Vector2 at, List<(Vector3, float)> poles)
        {
            const int n = 10;
            Prism(p, at, TowerR, n, -6f, TowerHigh, Stone, StoneDark);
            // a corbelled ring of battlements a little wider than the shaft, then the pointed roof
            Prism(p, at, TowerR + 0.7f, n, TowerHigh - 2.2f, TowerHigh, StoneLight, Stone);
            Cone(p, at, TowerR + 1.1f, n, TowerHigh, TowerCap, Roof, RoofDark);
            // slit windows round it
            for (int k = 0; k < n; k += 3)
            {
                float a0 = (k + 0.35f) * Mathf.PI * 2f / n, a1 = (k + 0.65f) * Mathf.PI * 2f / n;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Vector2 q0 = at + d0 * (TowerR + 0.05f), q1 = at + d1 * (TowerR + 0.05f);
                Vector3 nn = V((d0 + d1).normalized, 0);
                p.Quad(V(q0, 12f), V(q1, 12f), V(q1, 14.5f), V(q0, 14.5f), nn, Window);
            }
            float tip = TowerHigh + TowerCap;
            Pole(p, V(at, tip - 0.5f), 5.5f);
            poles.Add((V(at, tip + 5f), 4.2f));
        }

        // ---------- the keep ----------

        static void Keep(EastlandScape.Part p, List<(Vector3, float)> poles)
        {
            Vector2 c = new Vector2(KeepAt.x, KeepAt.z);
            Vector2 ex = new Vector2(1, 0), ez = new Vector2(0, 1);
            Box(p, c, -4f, KeepHigh, ex, KeepHalf, KeepHalf, Stone, StoneLight);
            // the battlemented top, a little proud of the walls, and a squat hipped roof inside it
            Box(p, c, KeepHigh - 2.4f, KeepHigh, ex, KeepHalf + 0.6f, KeepHalf + 0.6f, StoneLight, StoneLight);
            for (int s = 0; s < 4; s++)
            {
                Vector2 f = s == 0 ? ez : s == 1 ? -ez : s == 2 ? ex : -ex, side = new Vector2(f.y, -f.x);
                for (int j = -3; j <= 3; j += 2)
                    Box(p, c + f * (KeepHalf + 0.1f) + side * (j * KeepHalf / 3.6f), KeepHigh, KeepHigh + 1.8f, side, 1.0f, 0.5f, Stone, StoneLight);
                // windows: two rows of dark arches
                foreach (float y in new[] { 14f, 22f })
                    for (int j = -1; j <= 1; j += 2)
                    {
                        Vector2 w = c + f * (KeepHalf + 0.05f) + side * (j * 3.6f);
                        Vector3 nn = V(f, 0);
                        p.Quad(V(w - side * 0.8f, y), V(w + side * 0.8f, y), V(w + side * 0.8f, y + 3f), V(w - side * 0.8f, y + 3f), nn, Window);
                        p.Tri(V(w - side * 0.8f, y + 3f), V(w + side * 0.8f, y + 3f), V(w, y + 3.8f), nn, Window);
                    }
                // a long red banner down the middle of each face
                Banner(p, c + f * (KeepHalf + 0.08f), side, V(f, 0), KeepHigh - 4f, 15f, 2.3f);
            }
            Hip(p, c, KeepHalf - 0.6f, KeepHalf - 0.6f, KeepHigh - 0.5f, KeepCap, Slate, Slate);
            float tip = KeepHigh - 0.5f + KeepCap;
            Pole(p, new Vector3(c.x, tip - 0.5f, c.y), 9f);
            poles.Add((new Vector3(c.x, tip + 8.5f, c.y), 7.5f));
        }

        // ---------- the hall ----------

        static void Hall(EastlandScape.Part p)
        {
            Vector2 c = new Vector2(HallAt.x, HallAt.z), ex = new Vector2(1, 0), ez = new Vector2(0, 1);
            Box(p, c, -3f, HallHigh, ex, HallHalfLen, HallHalfDepth, StoneLight, StoneLight);
            // the steep roof, its ridge along the hall, eaves a little out over the walls
            Vector3 a0 = new Vector3(c.x - HallHalfLen - 0.8f, HallHigh, c.y - HallHalfDepth - 1.2f), a1 = new Vector3(c.x + HallHalfLen + 0.8f, HallHigh, c.y - HallHalfDepth - 1.2f);
            Vector3 b0 = new Vector3(c.x - HallHalfLen - 0.8f, HallHigh, c.y + HallHalfDepth + 1.2f), b1 = new Vector3(c.x + HallHalfLen + 0.8f, HallHigh, c.y + HallHalfDepth + 1.2f);
            Vector3 r0 = new Vector3(c.x - HallHalfLen - 0.8f, HallHigh + HallRidge, c.y), r1 = new Vector3(c.x + HallHalfLen + 0.8f, HallHigh + HallRidge, c.y);
            p.Quad(a0, a1, r1, r0, new Vector3(0, HallHalfDepth, -HallRidge).normalized, Roof);
            p.Quad(b0, b1, r1, r0, new Vector3(0, HallHalfDepth, HallRidge).normalized, RoofDark);
            p.Tri(new Vector3(c.x - HallHalfLen, HallHigh, c.y - HallHalfDepth), new Vector3(c.x - HallHalfLen, HallHigh, c.y + HallHalfDepth), new Vector3(c.x - HallHalfLen, HallHigh + HallRidge - 0.6f, c.y), Vector3.left, StoneLight);
            p.Tri(new Vector3(c.x + HallHalfLen, HallHigh, c.y - HallHalfDepth), new Vector3(c.x + HallHalfLen, HallHigh, c.y + HallHalfDepth), new Vector3(c.x + HallHalfLen, HallHigh + HallRidge - 0.6f, c.y), Vector3.right, StoneLight);
            // a row of tall windows down each long side, with dark wooden shutters
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 f = ez * s;
                for (int j = -3; j <= 3; j++)
                {
                    Vector2 w = c + f * (HallHalfDepth + 0.05f) + ex * (j * 4f);
                    Vector3 nn = V(f, 0);
                    p.Quad(V(w - ex * 0.9f, 3f), V(w + ex * 0.9f, 3f), V(w + ex * 0.9f, 6.5f), V(w - ex * 0.9f, 6.5f), nn, Window);
                    p.Quad(V(w - ex * 1.6f, 3f), V(w - ex * 0.95f, 3f), V(w - ex * 0.95f, 6.5f), V(w - ex * 1.6f, 6.5f), nn, Wood);
                    p.Quad(V(w + ex * 0.95f, 3f), V(w + ex * 1.6f, 3f), V(w + ex * 1.6f, 6.5f), V(w + ex * 0.95f, 6.5f), nn, Wood);
                }
            }
            // a chimney at each end of the ridge
            foreach (float x in new[] { -HallHalfLen + 3f, HallHalfLen - 3f })
                Box(p, c + ex * x, HallHigh + 2f, HallHigh + HallRidge + 2.2f, ex, 0.9f, 0.9f, StoneDark, StoneDark);
        }

        // ---------- the guns ----------

        /// <summary>
        /// An 88 in its pit, at the ground (its own frame: y up, the barrel along +z, cocked up elevationDeg): a ring of
        /// sandbags, the cross-shaped base on its four outriggers, the pedestal and cradle, the shield and the long barrel.
        /// </summary>
        internal static void Gun(EastlandScape.Part p, Vector3 at, float yawDeg, float elevationDeg)
        {
            var q = Quaternion.Euler(0, yawDeg, 0);
            Vector3 X(Vector3 v) => at + q * v;
            Vector2 F(Vector2 v) { var r = q * new Vector3(v.x, 0, v.y); return new Vector2(r.x, r.z); }
            Vector2 c = new Vector2(at.x, at.z);
            // the sandbag ring: a low wall of eight blocks
            const int n = 10;
            for (int k = 0; k < n; k++)
            {
                if (k == 7) continue;   // the way in
                float a0 = k * Mathf.PI * 2f / n, a1 = (k + 1) * Mathf.PI * 2f / n;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Vector2 mid = c + (d0 + d1).normalized * 5.4f;
                Box(p, mid, at.y - 0.6f, at.y + 1.2f, (d1 - d0).normalized, 1.75f, 0.7f, k % 2 == 0 ? Sandbag : SandbagDark, Sandbag);
            }
            // the cross base
            Box(p, c, at.y, at.y + 0.45f, F(new Vector2(1, 0)), 3.4f, 0.35f, GunDark, FieldGrey);
            Box(p, c, at.y, at.y + 0.45f, F(new Vector2(0, 1)), 3.4f, 0.35f, GunDark, FieldGrey);
            // the pedestal and the cradle
            Box(p, c, at.y + 0.45f, at.y + 1.6f, F(new Vector2(1, 0)), 0.55f, 0.55f, FieldGrey, FieldGrey);
            Box(p, c, at.y + 1.6f, at.y + 2.3f, F(new Vector2(1, 0)), 1.0f, 1.2f, FieldGrey, FieldGrey);
            // the shield, a little ahead of the pivot
            Vector3 pivot = X(new Vector3(0, 2.2f, 0));
            Vector3 fwd = q * (Quaternion.Euler(-elevationDeg, 0, 0) * Vector3.forward), right = q * Vector3.right, up = Vector3.Cross(fwd, right);
            Vector3 sh = X(new Vector3(0, 2.0f, 0.9f));
            p.Quad(sh - right * 1.3f, sh + right * 1.3f, sh + right * 1.3f + Vector3.up * 1.6f, sh - right * 1.3f + Vector3.up * 1.6f, q * Vector3.forward, FieldGrey);
            p.Quad(sh - right * 1.3f, sh + right * 1.3f, sh + right * 1.3f + Vector3.up * 1.6f, sh - right * 1.3f + Vector3.up * 1.6f, q * Vector3.back, GunDark);
            // the barrel: a long thin square tube from just behind the pivot, a thicker breech and recoil housing over it
            Tube(p, pivot - fwd * 1.2f, pivot + fwd * 6.2f, right, up, 0.16f, GunDark);
            Tube(p, pivot - fwd * 1.4f, pivot + fwd * 1.8f, right, up, 0.34f, FieldGrey);
        }

        // ---------- helpers ----------

        /// <summary>A flagpole from foot up height m, a thin dark post with a gilt knob.</summary>
        static void Pole(EastlandScape.Part p, Vector3 foot, float height)
        {
            Tube(p, foot, foot + Vector3.up * height, Vector3.right, Vector3.forward, 0.14f, Wood);
            Tube(p, foot + Vector3.up * height, foot + Vector3.up * (height + 0.4f), Vector3.right, Vector3.forward, 0.25f, Gold);
        }

        /// <summary>A red banner hanging on a wall: its top middle at at (x, z) and topY, along side, facing n; length long and half width half, pointed at its foot, a gold band near the top.</summary>
        static void Banner(EastlandScape.Part p, Vector2 at, Vector2 side, Vector3 n, float topY, float length, float half)
        {
            Vector3 o = n * 0.08f;
            Vector3 tl = V(at - side * half, topY) + o, tr = V(at + side * half, topY) + o;
            Vector3 bl = tl + Vector3.down * length, br = tr + Vector3.down * length, tip = V(at, topY - length - half * 1.2f) + o;
            p.Quad(tl, tr, br, bl, n, Red);
            p.Tri(bl, br, tip, n, RedDark);
            Vector3 g0 = tl + Vector3.down * 1.0f + o * 0.5f, g1 = tr + Vector3.down * 1.0f + o * 0.5f;
            p.Quad(g0, g1, g1 + Vector3.down * 0.5f, g0 + Vector3.down * 0.5f, n, Gold);
            p.Quad(tl + o * 0.5f, tr + o * 0.5f, tr + Vector3.down * 0.3f + o * 0.5f, tl + Vector3.down * 0.3f + o * 0.5f, n, RedDark);
        }

        /// <summary>A box on the ground plan: centre c (x, z), from y0 to y1, its length along `along` (half hl) and its depth across it (half hd).</summary>
        static void Box(EastlandScape.Part p, Vector2 c, float y0, float y1, Vector2 along, float hl, float hd, Color32 walls, Color32 top)
        {
            Vector2 a = along.normalized * hl, s = new Vector2(along.y, -along.x).normalized * hd;
            Vector2 p00 = c - a - s, p10 = c + a - s, p11 = c + a + s, p01 = c - a + s;
            Vector3 na = V(along.normalized, 0), ns = V(new Vector2(along.y, -along.x).normalized, 0);
            p.Quad(V(p00, y0), V(p10, y0), V(p10, y1), V(p00, y1), -ns, walls);
            p.Quad(V(p01, y0), V(p11, y0), V(p11, y1), V(p01, y1), ns, walls);
            p.Quad(V(p00, y0), V(p01, y0), V(p01, y1), V(p00, y1), -na, walls);
            p.Quad(V(p10, y0), V(p11, y0), V(p11, y1), V(p10, y1), na, walls);
            p.Quad(V(p00, y1), V(p10, y1), V(p11, y1), V(p01, y1), Vector3.up, top);
        }

        /// <summary>An n-sided prism round c (x, z), radius r, from y0 to y1, its faces alternating two colours, capped.</summary>
        static void Prism(EastlandScape.Part p, Vector2 c, float r, int n, float y0, float y1, Color32 a, Color32 b)
        {
            for (int k = 0; k < n; k++)
            {
                float t0 = k * Mathf.PI * 2f / n, t1 = (k + 1) * Mathf.PI * 2f / n;
                Vector2 d0 = new Vector2(Mathf.Cos(t0), Mathf.Sin(t0)), d1 = new Vector2(Mathf.Cos(t1), Mathf.Sin(t1));
                Vector3 nn = V((d0 + d1).normalized, 0);
                p.Quad(V(c + d0 * r, y0), V(c + d1 * r, y0), V(c + d1 * r, y1), V(c + d0 * r, y1), nn, k % 2 == 0 ? a : b);
                p.Tri(V(c, y1), V(c + d0 * r, y1), V(c + d1 * r, y1), Vector3.up, a);
            }
        }

        /// <summary>A pointed roof: an n-sided cone round c (x, z), radius r at y0, its tip h over it.</summary>
        static void Cone(EastlandScape.Part p, Vector2 c, float r, int n, float y0, float h, Color32 a, Color32 b)
        {
            Vector3 tip = V(c, y0 + h);
            for (int k = 0; k < n; k++)
            {
                float t0 = k * Mathf.PI * 2f / n, t1 = (k + 1) * Mathf.PI * 2f / n;
                Vector2 d0 = new Vector2(Mathf.Cos(t0), Mathf.Sin(t0)), d1 = new Vector2(Mathf.Cos(t1), Mathf.Sin(t1));
                Vector2 dm = (d0 + d1).normalized;
                Vector3 nn = (V(dm, 0) * h + Vector3.up * r).normalized;
                p.Tri(V(c + d0 * r, y0), V(c + d1 * r, y0), tip, nn, k % 2 == 0 ? a : b);
                p.Tri(V(c, y0), V(c + d1 * r, y0), V(c + d0 * r, y0), Vector3.down, b);
            }
        }

        /// <summary>A hipped roof: a square base (half hx by hz) at y0 rising to a point h over its middle.</summary>
        static void Hip(EastlandScape.Part p, Vector2 c, float hx, float hz, float y0, float h, Color32 a, Color32 b)
        {
            Vector3 tip = V(c, y0 + h);
            Vector3 p00 = V(c + new Vector2(-hx, -hz), y0), p10 = V(c + new Vector2(hx, -hz), y0), p11 = V(c + new Vector2(hx, hz), y0), p01 = V(c + new Vector2(-hx, hz), y0);
            p.Tri(p00, p10, tip, new Vector3(0, hz, -h).normalized, a);
            p.Tri(p10, p11, tip, new Vector3(h, hx, 0).normalized, b);
            p.Tri(p11, p01, tip, new Vector3(0, hz, h).normalized, a);
            p.Tri(p01, p00, tip, new Vector3(-h, hx, 0).normalized, b);
        }

        /// <summary>A thin square tube from a to b, half width w, its sides along right and up.</summary>
        static void Tube(EastlandScape.Part p, Vector3 a, Vector3 b, Vector3 right, Vector3 up, float w, Color32 col)
        {
            Vector3 d = (b - a).normalized;
            Vector3 r = Vector3.Cross(up, d).normalized, u = Vector3.Cross(d, r).normalized;
            if (r.sqrMagnitude < 1e-6f) { r = right; u = Vector3.Cross(d, r).normalized; }
            Vector3[] o = { (r + u) * w, (u - r) * w, (-r - u) * w, (r - u) * w };
            for (int k = 0; k < 4; k++)
            {
                Vector3 o0 = o[k], o1 = o[(k + 1) % 4];
                p.Quad(a + o0, b + o0, b + o1, a + o1, (o0 + o1).normalized, col);
            }
            p.Quad(b + o[0], b + o[1], b + o[2], b + o[3], d, col);
        }
    }
}
