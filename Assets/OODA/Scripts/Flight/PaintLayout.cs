using System.Collections.Generic;
using UnityEngine;

namespace Ooda.Flight
{
    /// <summary>
    /// Where the parts of an aircraft are, for the player's paint (ToonMarkings.hlsl lays out every marking from these):
    /// how far back the tail and how far forward the nose, the half span, how wide the fuselage is and where its middle
    /// sits, and the wing's chord where the insignia go. All in the aircraft's own frame (its root's local space: metres,
    /// x to the right wing, y up, z to the nose).
    ///
    /// The builders measure each fighter from its meshes' vertices and keep the numbers on the prefab (Bake), because a
    /// built game can't read a mesh's vertices unless it was imported readable. A plane without baked numbers is measured
    /// when it is first painted: from its vertices in the editor, else roughly from its meshes' bounds.
    /// </summary>
    public class PaintLayout : MonoBehaviour
    {
        [Tooltip("True once the numbers below are measured from the vertices (by the builder, or in the editor).")]
        public bool measured;
        public float tailZ, noseZ, halfSpan, fuselageHalfWidth, wingZ, wingChord, wingY, fuselageY;

        // The slices measured, as fractions of the length from the tail and of the half span (see Measure).
        const float BodySliceFrom = 0.25f, BodySliceTo = 0.35f;    // the fuselage's height: behind the wing, ahead of the tail
        const float SideSliceFrom = 0.40f, SideSliceTo = 0.70f;    // its width: from the wing's trailing edge to the cockpit
        const float CentreLine = 0.04f;                            // "on the centre line": within 4% of the half span
        const float RoundelFrom = 0.62f, RoundelTo = 0.78f;        // the wing's chord: where the insignia go (70% out)

        /// <summary>The numbers for the paint shader: (tail z, nose z, half span, fuselage half width) and
        /// (wing chord centre z, chord, wing height, fuselage centre height).</summary>
        public Vector4 Body => new Vector4(tailZ, noseZ, halfSpan, fuselageHalfWidth);
        public Vector4 Wing => new Vector4(wingZ, wingChord, wingY, fuselageY);

        /// <summary>The plane's layout: its baked one, or measured now (and kept on it).</summary>
        public static PaintLayout For(GameObject root, ICollection<Material> body)
        {
            var l = root.GetComponent<PaintLayout>();
            if (l != null && (l.measured || l.noseZ > l.tailZ)) return l;
            if (l == null) l = root.AddComponent<PaintLayout>();
            l.Measure(body, Application.isEditor);
            return l;
        }

        /// <summary>The builder's step: measure from the vertices of the renderers that carry the body paint, and keep it.</summary>
        public static void Bake(GameObject root, Material body)
        {
            var l = root.GetComponent<PaintLayout>();
            if (l == null) l = root.AddComponent<PaintLayout>();
            l.Measure(new[] { body }, true);
        }

        /// <summary>Measure the airframe: from the vertices if allowed and readable, else from the meshes' bounds.</summary>
        public void Measure(ICollection<Material> body, bool vertices)
        {
            var pts = new List<Vector3>();
            var corners = new List<Vector3>();
            var toRoot = transform.worldToLocalMatrix;
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<Renderer>();
                if (r == null || mf.sharedMesh == null || !Carries(r, body)) continue;
                var m = toRoot * mf.transform.localToWorldMatrix;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                    corners.Add(m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                if (!vertices) continue;
                try
                {
                    foreach (var v in mf.sharedMesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
                }
                catch (System.Exception) { }   // not readable in a built game: the bounds will do
            }
            if (corners.Count == 0) return;
            if (pts.Count > 100) FromVertices(pts);
            else FromBounds(corners);
            measured = pts.Count > 100;
        }

        static bool Carries(Renderer r, ICollection<Material> body)
        {
            if (body == null || body.Count == 0) return true;
            foreach (var m in r.sharedMaterials) if (m != null && body.Contains(m)) return true;
            return false;
        }

        void FromVertices(List<Vector3> pts)
        {
            float x1 = 0, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var p in pts) { x1 = Mathf.Max(x1, Mathf.Abs(p.x)); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); }
            tailZ = z0; noseZ = z1; halfSpan = Mathf.Max(x1, 0.5f);
            float len = Mathf.Max(noseZ - tailZ, 0.5f);
            float U(Vector3 p) => (p.z - tailZ) / len;

            // the fuselage's height, and its middle, on the centre line behind the wing
            float y0 = float.MaxValue, y1 = float.MinValue;
            foreach (var p in pts)
            {
                float u = U(p);
                if (u < BodySliceFrom || u > BodySliceTo || Mathf.Abs(p.x) > CentreLine * halfSpan) continue;
                y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
            }
            if (y0 > y1) { y0 = -0.06f * len; y1 = 0.06f * len; }
            fuselageY = (y0 + y1) * 0.5f;
            float halfHeight = Mathf.Max((y1 - y0) * 0.5f, 0.05f);

            // its width: how far out the sides go just above the middle (clear of a low wing), but no more than its height
            // allows when a shoulder wing gets in the way
            var xs = new List<float>();
            foreach (var p in pts)
            {
                float u = U(p);
                if (u < SideSliceFrom || u > SideSliceTo || p.y < fuselageY || p.y > fuselageY + 0.35f * halfHeight) continue;
                xs.Add(Mathf.Abs(p.x));
            }
            xs.Sort();
            float side = xs.Count > 10 ? xs[(int)(xs.Count * 0.9f)] : halfHeight;
            fuselageHalfWidth = side > 1.5f * halfHeight ? halfHeight : Mathf.Max(side, 0.4f * halfHeight);

            // the wing where the insignia go: its height, and the leading and trailing edges there
            float wz0 = float.MaxValue, wz1 = float.MinValue, wy = 0;
            int wn = 0;
            foreach (var p in pts)
            {
                float s = Mathf.Abs(p.x) / halfSpan;
                if (s < RoundelFrom || s > RoundelTo || U(p) < 0.3f) continue;
                wz0 = Mathf.Min(wz0, p.z); wz1 = Mathf.Max(wz1, p.z); wy += p.y; wn++;
            }
            if (wn == 0) { wz0 = tailZ + 0.55f * len; wz1 = tailZ + 0.72f * len; wy = fuselageY - halfHeight * 0.5f; wn = 1; }
            wingZ = (wz0 + wz1) * 0.5f;
            wingChord = Mathf.Max(wz1 - wz0, 0.1f * len);
            wingY = wy / wn;
        }

        // Without the vertices: the outline from the bounds, the rest from a typical single-engined fighter's proportions.
        void FromBounds(List<Vector3> corners)
        {
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            foreach (var c in corners) { lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c); }
            tailZ = lo.z; noseZ = hi.z;
            halfSpan = Mathf.Max(Mathf.Max(-lo.x, hi.x), 0.5f);
            float len = Mathf.Max(noseZ - tailZ, 0.5f);
            fuselageHalfWidth = 0.063f * len;
            fuselageY = lo.y + (hi.y - lo.y) * 0.38f;   // the fin makes the box taller above the fuselage than below
            wingZ = tailZ + 0.6f * len;
            wingChord = 0.18f * len;
            wingY = fuselageY - fuselageHalfWidth * 0.5f;
        }
    }
}
