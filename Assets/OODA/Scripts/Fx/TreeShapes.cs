using System.Collections.Generic;
using UnityEngine;

namespace Ooda.Fx
{
    /// <summary>
    /// The storybook trees' meshes, made in code as Forest starts (nothing to import, no scene change): pines in drooping
    /// tiers with a ragged hem, round leafy trees of a few lobes, and tall poplars. Each comes in three weights: Near (within
    /// about 180 m), Far (to 1.2 km) and Low (past that, tens of thousands at once, so a dozen triangles or so). The three
    /// share an outline and their colours, so a tree does not change as you fly up to it.
    /// Sizes are metres for a tree of scale 1 with its foot at the origin. The vertex colours are the painting
    /// Resources/ToonTree.shader reads: r how far up the tree, g how open to the sky, b 1 on the trunk.
    /// </summary>
    static class TreeShapes
    {
        public enum Weight { Near, Far, Low }

        // ---- the pine's tiers, bottom to top: hem height, point height, hem radius (m); the tree is 16 m tall
        static readonly Vector3[] PineNear = { new Vector3(1.9f, 8.0f, 3.7f), new Vector3(5.0f, 11.0f, 3.0f), new Vector3(8.1f, 13.8f, 2.25f), new Vector3(11.0f, 16f, 1.45f) };
        static readonly Vector3[] PineFar = { new Vector3(1.9f, 9.0f, 3.6f), new Vector3(6.0f, 13.0f, 2.7f), new Vector3(10.4f, 16f, 1.65f) };
        static readonly Vector3[] PineLow = { new Vector3(1.6f, 11.0f, 3.5f), new Vector3(8.0f, 16f, 2.2f) };
        /// <summary>The ragged hem: every other point drawn in to this share of the radius, and lifted this far (m).</summary>
        const float HemIn = 0.72f, HemLift = 0.75f;

        // ---- the leafy trees' lobes: centre, then half width and half height (m)
        struct Lobe { public Vector3 at; public float wide, tall; public Lobe(float x, float y, float z, float w, float t) { at = new Vector3(x, y, z); wide = w; tall = t; } }
        static readonly Lobe[] RoundLobes = { new Lobe(0f, 7.6f, 0f, 4.4f, 4.0f), new Lobe(2.9f, 5.8f, 1.2f, 3.0f, 2.6f), new Lobe(-2.7f, 6.1f, -1.3f, 3.1f, 2.7f),
                                               new Lobe(0.6f, 5.6f, -3.2f, 2.6f, 2.1f), new Lobe(-1.0f, 9.7f, 1.6f, 2.7f, 2.3f), new Lobe(-0.8f, 5.4f, 3.0f, 2.5f, 2.0f) };
        static readonly Lobe[] TallLobes = { new Lobe(0f, 8.6f, 0f, 2.7f, 6.2f), new Lobe(0.7f, 5.2f, 0.5f, 2.5f, 3.4f) };

        sealed class Part
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Color> c = new List<Color>();
            public readonly List<int> t = new List<int>();

            /// <summary>A triangle facing the way "outward" points, whichever way round its corners come.</summary>
            public void Tri(Vector3 a, Vector3 b, Vector3 d, Vector3 na, Vector3 nb, Vector3 nd, Color ca, Color cb, Color cd, Vector3 outward)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, d - a), outward) < 0f) { (b, d) = (d, b); (nb, nd) = (nd, nb); (cb, cd) = (cd, cb); }
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(d); n.Add(na); n.Add(nb); n.Add(nd); c.Add(ca); c.Add(cb); c.Add(cd);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }
        }

        /// <summary>The mesh for a kind of tree (Forest's numbers: 0 round, 1 tall, 2 pine). intoModel takes metres to the frame
        /// Forest's matrices expect (the old models' own).</summary>
        public static Mesh Make(int kind, Weight weight, Matrix4x4 intoModel)
        {
            var p = new Part();
            if (kind == 2) Pine(p, weight);
            else Leafy(p, kind == 1 ? TallLobes : RoundLobes, weight, kind == 1 ? 15f : 12f);
            for (int k = 0; k < p.v.Count; k++) p.v[k] = intoModel.MultiplyPoint3x4(p.v[k]);
            var m = new Mesh { name = $"Storybook tree {kind} {weight}", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(p.v); m.SetNormals(p.n); m.SetColors(p.c); m.SetTriangles(p.t, 0);
            m.RecalculateBounds();
            return m;
        }

        static void Pine(Part p, Weight weight)
        {
            bool near = weight == Weight.Near;
            var tiers = near ? PineNear : weight == Weight.Far ? PineFar : PineLow;
            int points = near ? 14 : weight == Weight.Far ? 6 : 5;
            const float Tall = 16f;
            for (int k = 0; k < tiers.Length; k++)
            {
                float hem = tiers[k].x, tip = tiers[k].y, rad = tiers[k].z, turn = k * 0.9f;
                var apex = new Vector3(0, tip, 0);
                bool top = k == tiers.Length - 1;
                // (the point of every tier but the last is hidden inside the one above, so it is painted dark)
                var apexCol = new Color(tip / Tall, top ? 1f : 0.10f, 0);
                Vector3 Hem(int i)
                {
                    float a = turn + i * Mathf.PI * 2 / points;
                    bool inner = near && (i & 1) == 1;
                    float r = rad * (inner ? HemIn : 1f);
                    return new Vector3(Mathf.Sin(a) * r, hem + (inner ? HemLift : 0f), Mathf.Cos(a) * r);
                }
                float rise = rad / (tip - hem);    // the side's normal tips up by the tier's slope
                for (int i = 0; i < points; i++)
                {
                    Vector3 a = Hem(i), b = Hem((i + 1) % points), mid = (a + b) * 0.5f;
                    Vector3 flat = new Vector3(mid.x, 0, mid.z).normalized; flat = new Vector3(flat.x, rise, flat.z).normalized;
                    // half way between a smooth cone and a cut facet: chunky, but still one light side and one dark
                    Vector3 N(Vector3 at) { var r = new Vector3(at.x, 0, at.z).normalized; return (new Vector3(r.x, rise, r.z).normalized + flat).normalized; }
                    Color C(int at) => new Color(hem / Tall + 0.06f, near && (at & 1) == 1 ? 0.62f : 0.95f, 0);
                    p.Tri(apex, a, b, flat, N(a), N(b), apexCol, C(i), C((i + 1) % points), flat);
                    if (!near) continue;
                    // the underside, seen from below: dark, going up to the trunk
                    var under = new Vector3(0, hem + 1.6f, 0);
                    var dark = new Color(hem / Tall * 0.4f, 0.05f, 0);
                    Vector3 down = (Vector3.down + flat * 0.3f).normalized;
                    p.Tri(under, a, b, down, down, down, dark, dark, dark, Vector3.down);
                }
            }
            if (weight != Weight.Low) Trunk(p, near ? 5 : 3, 0.42f, 3.4f);
        }

        static void Trunk(Part p, int sides, float rad, float tall)
        {
            var c = new Color(0, 0.55f, 1);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 r0 = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)), r1 = new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1));
                Vector3 f0 = r0 * rad * 1.3f + Vector3.down * 1.5f, f1 = r1 * rad * 1.3f + Vector3.down * 1.5f;   // (into the ground, for a slope)
                Vector3 h0 = r0 * rad + Vector3.up * tall, h1 = r1 * rad + Vector3.up * tall;
                p.Tri(f0, f1, h1, r0, r1, r1, c, c, c, r0 + r1);
                p.Tri(f0, h1, h0, r0, r1, r0, c, c, c, r0 + r1);
            }
        }

        static void Leafy(Part p, Lobe[] lobes, Weight weight, float tall)
        {
            int count = weight == Weight.Near ? lobes.Length : weight == Weight.Far ? Mathf.Min(3, lobes.Length) : 1;
            // a crown's lights and darks go by the whole tree, not by each lobe: the normals lean toward the crown's own
            Vector3 heart = lobes[0].at;
            for (int k = 0; k < count; k++)
            {
                var l = lobes[k];
                Ball(weight == Weight.Near ? 1 : 0, (a, b, d) =>
                {
                    Vector3 At(Vector3 u)
                    {
                        // a lumpy ball, the same lumps every time; flattened below
                        float lump = 1f + 0.10f * Mathf.Sin(u.x * 5.1f + k * 2f) * Mathf.Cos(u.z * 4.3f - k);
                        return l.at + new Vector3(u.x * l.wide, (u.y < 0 ? u.y * 0.72f : u.y) * l.tall, u.z * l.wide) * lump;
                    }
                    Vector3 N(Vector3 u, Vector3 at) => (new Vector3(u.x / l.wide, u.y / l.tall, u.z / l.wide).normalized + (at - heart).normalized * 0.6f).normalized;
                    Color C(Vector3 u, Vector3 at) => new Color(Mathf.Clamp01(at.y / tall), Mathf.Clamp01(0.58f + 0.45f * u.y), 0);
                    Vector3 pa = At(a), pb = At(b), pd = At(d);
                    p.Tri(pa, pb, pd, N(a, pa), N(b, pb), N(d, pd), C(a, pa), C(b, pb), C(d, pd), a + b + d);
                });
            }
            if (weight != Weight.Low) Trunk(p, weight == Weight.Near ? 5 : 3, 0.45f, lobes[0].at.y * 0.6f);
        }

        /// <summary>The faces of a ball of 20 triangles, each cut in four "cuts" times.</summary>
        static void Ball(int cuts, System.Action<Vector3, Vector3, Vector3> face)
        {
            const float G = 1.618034f;
            Vector3[] v =
            {
                new Vector3(-1, G, 0), new Vector3(1, G, 0), new Vector3(-1, -G, 0), new Vector3(1, -G, 0),
                new Vector3(0, -1, G), new Vector3(0, 1, G), new Vector3(0, -1, -G), new Vector3(0, 1, -G),
                new Vector3(G, 0, -1), new Vector3(G, 0, 1), new Vector3(-G, 0, -1), new Vector3(-G, 0, 1),
            };
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                        3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            void Cut(Vector3 a, Vector3 b, Vector3 c, int left)
            {
                if (left == 0) { face(a, b, c); return; }
                Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                Cut(a, ab, ca, left - 1); Cut(ab, b, bc, left - 1); Cut(ca, bc, c, left - 1); Cut(ab, bc, ca, left - 1);
            }
            for (int k = 0; k < f.Length; k += 3) Cut(v[f[k]].normalized, v[f[k + 1]].normalized, v[f[k + 2]].normalized, cuts);
        }
    }
}
