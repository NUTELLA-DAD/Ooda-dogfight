using System.Collections.Generic;
using Ooda.Fx;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ooda.Turn
{
    /// <summary>
    /// Procedural mid-air breakup for any downed aircraft: on a killing hit, rolls a deterministic, weapon-weighted
    /// chance to shear off a wing, the tail boom, or multiple airframe sections directly from the aircraft's live
    /// meshes (works on every WW2 fighter, bomber and jet without hand-authoring separate broken prefabs).
    /// Severed pieces inherit the aircraft's velocity, flutter and tumble away trailing brief smoke, and rest when
    /// they reach the ground or sea. Restoring (on restart or replay rewind) puts every original mesh back cleanly.
    /// </summary>
    public class AircraftBreakup : MonoBehaviour
    {
        public enum BreakKind { None, LeftWing, RightWing, TailShear, MultiBreak }

        struct SavedFilter
        {
            public MeshFilter filter;
            public MeshRenderer renderer;
            public Mesh original;
        }

        class DebrisPiece
        {
            public GameObject root;
            public Vector3 vel;
            public Vector3 spinDegPerSec;
            public float drag;
            public float age;
            public float smokeUntil;
            public float lastPuffT;
            public int seed;
            public int cluster;
            public bool landed;
        }

        readonly List<SavedFilter> saved = new List<SavedFilter>();
        readonly List<Mesh> ownedMeshes = new List<Mesh>();
        readonly List<DebrisPiece> debris = new List<DebrisPiece>();

        public BreakKind Kind { get; private set; } = BreakKind.None;
        public bool Broken => Kind != BreakKind.None;

        /// <summary>Extra asymmetric roll angle (deg) applied to the remaining fuselage after a single-wing snap.</summary>
        public float RollTwistDeg { get; private set; }
        float twistRateDegPerSec;

        /// <summary>
        /// Deterministically picks whether a killing hit breaks the aircraft apart, weighted by weapon punch:
        /// light machine guns (~40%), heavy cannon (~65%), missiles/flak/ram (~82%) — roughly 55% overall.
        /// Hit location biases left/right wing snaps and tail shears so breakups match where rounds landed.
        /// </summary>
        public static BreakKind PickKind(HitEvent h, int seed)
        {
            uint k = Hash((uint)(seed * 73856093 ^ (int)(h.time * 1000.0) * 19349663 ^ h.target * 83492791));
            float roll = (k & 0xffff) / 65536f;
            float variety = ((k >> 16) & 0xffff) / 65536f;

            // Weapon punch weighting: .30/.50 cal ~0.5..1.5, 20mm/30mm cannon ~1.8..3.5, missiles/flak >= 4.0
            float chance = h.damage >= 3.8 ? 0.82f
                         : h.damage >= 1.8 ? 0.65f
                         : h.damage >= 1.0 ? 0.50f
                         : 0.38f;
            if (roll > chance) return BreakKind.None;

            // Heavy explosive/cannon kills often tear off both a wing and the tail
            if (h.damage >= 3.0 && variety < 0.42f) return BreakKind.MultiBreak;
            if (h.damage >= 1.8 && variety < 0.18f) return BreakKind.MultiBreak;

            // Bias toward the struck side (local.x < 0 left wing, local.x > 0 right wing, aft local.z < -1 tail)
            bool hitTail = h.local.z < -1.2 || h.system == 3;
            if (hitTail && variety < 0.55f) return BreakKind.TailShear;
            if (variety > 0.76f) return BreakKind.TailShear;
            if (Mathf.Abs((float)h.local.x) > 0.35f)
                return h.local.x < 0 ? BreakKind.LeftWing : BreakKind.RightWing;
            return variety < 0.38f ? BreakKind.LeftWing : BreakKind.RightWing;
        }

        /// <summary>Triggers the breakup once on the killing hit, detaching real sliced airframe pieces.</summary>
        public void Trigger(HitEvent h, Vector3 worldVelMps, int seed)
        {
            if (Broken) return;
            var kind = PickKind(h, seed);
            if (kind == BreakKind.None) return;

            Kind = kind;
            RollTwistDeg = 0f;
            twistRateDegPerSec = kind == BreakKind.LeftWing ? -240f
                               : kind == BreakKind.RightWing ? 240f
                               : kind == BreakKind.MultiBreak ? ((seed & 1) == 0 ? -310f : 310f)
                               : 0f;

            // Gather airframe meshes (skip pilots, collars, parachutes, missile racks)
            var filters = CollectAirframeFilters();
            if (filters.Count == 0) return;

            // Compute aircraft-local bounding box so cut planes scale cleanly across fighters, bombers and jets
            Bounds localBounds = ComputeLocalBounds(filters);
            float halfSpan = Mathf.Max(2.5f, localBounds.extents.x);
            float halfLen = Mathf.Max(2.5f, localBounds.extents.z);

            // Define local-space cut planes: points on the positive side of (n, d) detach
            var cuts = new List<(Vector3 normal, float dist, Vector3 kickLocal, Vector3 spin)>();
            if (kind == BreakKind.LeftWing)
            {
                cuts.Add((Vector3.left, halfSpan * 0.22f, new Vector3(-16f, 9f, -4f), new Vector3(110f, 190f, 260f)));
            }
            else if (kind == BreakKind.RightWing)
            {
                cuts.Add((Vector3.right, halfSpan * 0.22f, new Vector3(16f, 9f, -4f), new Vector3(110f, -190f, -260f)));
            }
            else if (kind == BreakKind.TailShear)
            {
                cuts.Add((Vector3.back, halfLen * 0.18f, new Vector3(3f, 11f, -18f), new Vector3(240f, 130f, 95f)));
            }
            else if (kind == BreakKind.MultiBreak)
            {
                bool left = (seed & 1) == 0;
                cuts.Add((left ? Vector3.left : Vector3.right, halfSpan * 0.20f,
                          new Vector3(left ? -20f : 20f, 11f, -5f),
                          new Vector3(135f, left ? 220f : -220f, left ? 300f : -300f)));
                cuts.Add((Vector3.back, halfLen * 0.16f, new Vector3(left ? 7f : -7f, 12f, -20f), new Vector3(280f, 160f, 120f)));
            }

            // Snapshot original meshes before modifying
            saved.Clear();
            var currentMeshes = new Mesh[filters.Count];
            for (int i = 0; i < filters.Count; i++)
            {
                var mf = filters[i].filter;
                saved.Add(filters[i]);
                currentMeshes[i] = mf.sharedMesh;
            }

            int pieceIdx = 0;
            bool anySliced = false;
            foreach (var cut in cuts)
            {
                var pieceRoot = new GameObject($"{name}_Debris_{pieceIdx}");
                pieceRoot.transform.SetPositionAndRotation(transform.position, transform.rotation);
                pieceRoot.transform.localScale = transform.lossyScale;

                bool pieceHasGeom = false;
                for (int i = 0; i < filters.Count; i++)
                {
                    var mf = filters[i].filter;
                    var mr = filters[i].renderer;
                    Mesh src = currentMeshes[i];
                    if (src == null || !src.isReadable) continue;

                    // Express the aircraft-root cut plane in this child MeshFilter's local space
                    Matrix4x4 toRoot = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    Matrix4x4 fromRoot = mf.transform.worldToLocalMatrix * transform.localToWorldMatrix;

                    if (!SliceMesh(src, toRoot, cut.normal, cut.dist, out Mesh kept, out Mesh detached)) continue;

                    if (kept != null)
                    {
                        ownedMeshes.Add(kept);
                        currentMeshes[i] = kept;
                        mf.sharedMesh = kept;
                    }
                    else
                    {
                        currentMeshes[i] = null;
                        mr.enabled = false;
                    }

                    if (detached != null)
                    {
                        ownedMeshes.Add(detached);
                        var child = new GameObject(mf.name);
                        child.transform.SetParent(pieceRoot.transform, false);
                        // Preserve exact local transform relative to aircraft root
                        child.transform.localPosition = toRoot.MultiplyPoint3x4(Vector3.zero);
                        child.transform.localRotation = toRoot.rotation;
                        child.transform.localScale = mf.transform.lossyScale.x / Mathf.Max(1e-4f, transform.lossyScale.x) * Vector3.one;
                        child.AddComponent<MeshFilter>().sharedMesh = detached;
                        var dmr = child.AddComponent<MeshRenderer>();
                        dmr.sharedMaterials = mr.sharedMaterials;
                        dmr.shadowCastingMode = ShadowCastingMode.On;
                        pieceHasGeom = true;
                        anySliced = true;
                    }
                }

                if (pieceHasGeom)
                {
                    Vector3 worldKick = transform.TransformDirection(cut.kickLocal);
                    float speedScale = Mathf.Clamp(worldVelMps.magnitude * 0.08f, 0.7f, 1.8f);
                    debris.Add(new DebrisPiece
                    {
                        root = pieceRoot,
                        vel = worldVelMps * 0.88f + worldKick * speedScale,
                        spinDegPerSec = cut.spin * (0.85f + 0.3f * ((Hash((uint)(seed + pieceIdx * 37)) & 255) / 255f)),
                        drag = pieceIdx == 0 ? 0.32f : 0.24f,
                        age = 0f,
                        smokeUntil = 4.2f,
                        lastPuffT = ToonFx.Now - 1f,
                        seed = seed * 31 + pieceIdx * 101,
                        cluster = GetInstanceID() * 17 + pieceIdx + 900,
                    });
                    pieceIdx++;
                }
                else Destroy(pieceRoot);
            }

            // Extra metal chunks & bright shear burst at the breakup moment (uses ToonFx, no continuous fireball)
            var fx = ToonFx.Get();
            if (fx != null)
            {
                Color[] metal = { new Color(0.28f, 0.30f, 0.34f), new Color(0.55f, 0.56f, 0.58f), new Color(0.18f, 0.16f, 0.15f) };
                fx.Chunks(transform.position, anySliced ? 10 : 16, ToonFx.Now, metal, 26f, 1.35f);
            }
        }

        /// <summary>Restores the aircraft's original intact meshes and removes all detached debris pieces.</summary>
        public void Restore()
        {
            for (int i = 0; i < saved.Count; i++)
            {
                if (saved[i].filter != null) saved[i].filter.sharedMesh = saved[i].original;
                if (saved[i].renderer != null) saved[i].renderer.enabled = true;
            }
            saved.Clear();

            for (int i = 0; i < debris.Count; i++)
                if (debris[i].root != null) DestroySafe(debris[i].root);
            debris.Clear();

            for (int i = 0; i < ownedMeshes.Count; i++)
                if (ownedMeshes[i] != null) DestroySafe(ownedMeshes[i]);
            ownedMeshes.Clear();

            Kind = BreakKind.None;
            RollTwistDeg = 0f;
            twistRateDegPerSec = 0f;
        }

        static void DestroySafe(Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        void LateUpdate()
        {
            if (!Broken) return;
            float dt = Time.deltaTime;
            if (dt <= 0f || dt > 0.25f) return;

            var view = GetComponent<TurnAircraftView>();
            if (view != null && !view.Crashed && twistRateDegPerSec != 0f)
                RollTwistDeg = (RollTwistDeg + twistRateDegPerSec * dt) % 360f;

            var fx = ToonFx.Get();
            float now = ToonFx.Now;
            for (int i = 0; i < debris.Count; i++)
            {
                var d = debris[i];
                if (d.root == null || d.landed) continue;
                d.age += dt;

                // Aerodynamic drag + gravity + realistic flutter spin
                d.vel *= Mathf.Max(0f, 1f - d.drag * dt);
                d.vel += Vector3.down * (9.81f * dt);
                Vector3 pos = d.root.transform.position + d.vel * dt;

                // Ground / sea contact check
                float floorY = 0f;
                var terrain = Terrain.activeTerrain;
                if (terrain != null)
                    floorY = Mathf.Max(0f, terrain.SampleHeight(pos) + terrain.transform.position.y);
                if (pos.y <= floorY + 0.5f)
                {
                    pos.y = floorY + 0.5f;
                    d.landed = true;
                    d.vel = Vector3.zero;
                    if (fx != null) fx.Hit(pos, 1.4f);
                }

                d.root.transform.position = pos;
                if (!d.landed)
                    d.root.transform.Rotate(d.spinDegPerSec * dt, Space.Self);

                // Brief tumbling smoke trail while airborne (stops cleanly after smokeUntil or ground contact)
                if (!d.landed && d.age < d.smokeUntil && fx != null && now - d.lastPuffT > 0.09f)
                {
                    fx.TrailPuff(pos, new Vector3(0f, 1.1f, 0f), 1.6f, d.age < 1.2f, d.cluster, d.seed++);
                    d.lastPuffT = now;
                }
            }
        }

        void OnDestroy() => Restore();

        // ---------- airframe filtering & clean plane-slicing ----------

        List<SavedFilter> CollectAirframeFilters()
        {
            var list = new List<SavedFilter>();
            var pilot = GetComponentInChildren<Ooda.Pilot.PilotControls>(true);
            Transform pilotRoot = pilot != null ? pilot.transform : null;
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                if (pilotRoot != null && (mf.transform == pilotRoot || mf.transform.IsChildOf(pilotRoot))) continue;
                string n = mf.name;
                if (n.Contains("Pilot") || n.Contains("Fishbowl") || n.Contains("Rail") || n.Contains("Missile") || n.Contains("Plume") || n.Contains("Trail")) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                list.Add(new SavedFilter { filter = mf, renderer = mr, original = mf.sharedMesh });
            }
            return list;
        }

        Bounds ComputeLocalBounds(List<SavedFilter> filters)
        {
            bool has = false;
            var b = new Bounds();
            for (int i = 0; i < filters.Count; i++)
            {
                var mf = filters[i].filter;
                Matrix4x4 toRoot = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center, e = mb.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 pt = toRoot.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                            if (!has) { b = new Bounds(pt, Vector3.zero); has = true; }
                            else b.Encapsulate(pt);
                        }
            }
            return b;
        }

        /// <summary>
        /// Splits src along a plane in aircraft-root space (dot(rootPos, normal) > dist detaches).
        /// Preserves submeshes, normals, and UVs cleanly by clipping straddling triangles.
        /// </summary>
        static bool SliceMesh(Mesh src, Matrix4x4 toRoot, Vector3 normal, float dist, out Mesh kept, out Mesh detached)
        {
            kept = detached = null;
            var srcVerts = src.vertices;
            var srcNorms = src.normals;
            var srcUvs = src.uv;
            bool hasN = srcNorms != null && srcNorms.Length == srcVerts.Length;
            bool hasUv = srcUvs != null && srcUvs.Length == srcVerts.Length;

            var side = new float[srcVerts.Length];
            bool anyPos = false, anyNeg = false;
            for (int i = 0; i < srcVerts.Length; i++)
            {
                Vector3 rp = toRoot.MultiplyPoint3x4(srcVerts[i]);
                // Subtle jagged metal-shear wave (~0.16 m) so the break reads as torn aluminum instead of a laser cut
                float tear = 0.12f * Mathf.Sin(rp.z * 3.7f + rp.y * 5.3f + rp.x * 2.9f)
                           + 0.06f * Mathf.Cos(rp.y * 9.1f - rp.z * 6.4f);
                float d = Vector3.Dot(rp, normal) - (dist + tear);
                side[i] = d;
                if (d > 0f) anyPos = true; else anyNeg = true;
            }
            if (!anyPos) { kept = src; return false; }   // wholly on kept side: no copy needed

            int subCount = src.subMeshCount;
            var kBuilder = new MeshPartBuilder(subCount, hasN, hasUv);
            var dBuilder = new MeshPartBuilder(subCount, hasN, hasUv);

            for (int sm = 0; sm < subCount; sm++)
            {
                var tris = src.GetTriangles(sm);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    float d0 = side[i0], d1 = side[i1], d2 = side[i2];
                    bool p0 = d0 > 0f, p1 = d1 > 0f, p2 = d2 > 0f;

                    Vtx V(int idx) => new Vtx
                    {
                        p = srcVerts[idx],
                        n = hasN ? srcNorms[idx] : Vector3.up,
                        uv = hasUv ? srcUvs[idx] : Vector2.zero,
                    };

                    if (p0 && p1 && p2) { dBuilder.AddTri(sm, V(i0), V(i1), V(i2)); continue; }
                    if (!p0 && !p1 && !p2) { kBuilder.AddTri(sm, V(i0), V(i1), V(i2)); continue; }

                    // Triangle crosses the cut plane: rotate indices so index A is the lone vertex on its side
                    int a, b, c; float da, db, dc; bool lonePos;
                    if (p0 != p1 && p0 != p2) { a = i0; b = i1; c = i2; da = d0; db = d1; dc = d2; lonePos = p0; }
                    else if (p1 != p0 && p1 != p2) { a = i1; b = i2; c = i0; da = d1; db = d2; dc = d0; lonePos = p1; }
                    else { a = i2; b = i0; c = i1; da = d2; db = d0; dc = d1; lonePos = p2; }

                    Vtx va = V(a), vb = V(b), vc = V(c);
                    Vtx vab = LerpVtx(va, vb, da / (da - db));
                    Vtx vac = LerpVtx(va, vc, da / (da - dc));

                    var lone = lonePos ? dBuilder : kBuilder;
                    var pair = lonePos ? kBuilder : dBuilder;
                    lone.AddTri(sm, va, vab, vac);
                    pair.AddTri(sm, vab, vb, vc);
                    pair.AddTri(sm, vab, vc, vac);
                }
            }

            kept = kBuilder.Build(src.name + "_Kept");
            detached = dBuilder.Build(src.name + "_Detached");
            return true;
        }

        struct Vtx { public Vector3 p, n; public Vector2 uv; }

        static Vtx LerpVtx(Vtx a, Vtx b, float t) => new Vtx
        {
            p = Vector3.Lerp(a.p, b.p, t),
            n = Vector3.Lerp(a.n, b.n, t).normalized,
            uv = Vector2.Lerp(a.uv, b.uv, t),
        };

        class MeshPartBuilder
        {
            readonly List<Vector3> verts = new List<Vector3>(256);
            readonly List<Vector3> norms = new List<Vector3>(256);
            readonly List<Vector2> uvs = new List<Vector2>(256);
            readonly List<int>[] subs;
            readonly bool hasN, hasUv;

            public MeshPartBuilder(int subCount, bool hasN, bool hasUv)
            {
                this.hasN = hasN; this.hasUv = hasUv;
                subs = new List<int>[subCount];
                for (int i = 0; i < subCount; i++) subs[i] = new List<int>(256);
            }

            public void AddTri(int sm, Vtx a, Vtx b, Vtx c)
            {
                int idx = verts.Count;
                verts.Add(a.p); verts.Add(b.p); verts.Add(c.p);
                if (hasN) { norms.Add(a.n); norms.Add(b.n); norms.Add(c.n); }
                if (hasUv) { uvs.Add(a.uv); uvs.Add(b.uv); uvs.Add(c.uv); }
                subs[sm].Add(idx); subs[sm].Add(idx + 1); subs[sm].Add(idx + 2);
            }

            public Mesh Build(string meshName)
            {
                if (verts.Count == 0) return null;
                var m = new Mesh { name = meshName };
                if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(verts);
                if (hasN) m.SetNormals(norms);
                if (hasUv) m.SetUVs(0, uvs);
                m.subMeshCount = subs.Length;
                for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
                if (!hasN) m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        static uint Hash(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352dU;
            x ^= x >> 15; x *= 0x846ca68bU;
            x ^= x >> 16;
            return x;
        }
    }
}
