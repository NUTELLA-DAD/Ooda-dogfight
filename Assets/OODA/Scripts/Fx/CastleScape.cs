using System.Collections.Generic;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ooda.Fx
{
    /// <summary>
    /// The Adlerhorst in the scene (Turn/Core/Castle.cs places it; Fx/CastleShape.cs is its shape): built at run time on
    /// its summit, drawn in the toon land's material painted per vertex, solid on the Obstacles layer (fly into it and
    /// you crash; rounds stop on it), with its red flags flying from the keep and the towers, rebuilt each frame as they
    /// stream and ripple in the wind. Also the heavy flak's guns, an 88 in a sandbag ring at each gun's place.
    /// Nothing here is part of the battle's ground: the bombers cross it hundreds of metres up.
    /// </summary>
    public class CastleScape : MonoBehaviour
    {
        static CastleScape made;

        /// <summary>The courtyard's floor in the world (m): where the castle stands.</summary>
        public Vector3 Floor { get; private set; }
        /// <summary>The keep's roof tip, m over the sea.</summary>
        public float TopM => Floor.y + (float)Castle.TallM;

        Material mat;
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<(Vector3 top, float size)> poles = new List<(Vector3, float)>();
        Mesh flagMesh;
        GameObject guns;
        readonly List<Vector3> fv = new List<Vector3>(), fn = new List<Vector3>();
        readonly List<Color32> fc = new List<Color32>();
        readonly List<int> ft = new List<int>();

        /// <summary>The castle in this scene, built on its summit the first time it is asked for.</summary>
        public static CastleScape Ensure()
        {
            if (made != null) return made;
            var go = new GameObject("Adlerhorst (castle)");
            made = go.AddComponent<CastleScape>();
            made.Build();
            return made;
        }

        void OnDestroy()
        {
            if (made == this) made = null;
            if (mat != null) Destroy(mat);
            foreach (var m in meshes) if (m != null) Destroy(m);
        }

        /// <summary>The ground at a point (m): the Alps' terrain (just under the mountain models' faces there).</summary>
        static float GroundY(float x, float z)
        {
            var t = Terrain.activeTerrain;
            return t != null ? t.SampleHeight(new Vector3(x, 0, z)) + t.transform.position.y : 0f;
        }

        static Material MakeMaterial()
        {
            var shader = Shader.Find("Ooda/ToonLandModel") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(shader) { name = "Castle" };
            m.SetFloat("_VertexColour", 1f);
            m.SetFloat("_Course", 4f);
            m.SetFloat("_PatchFrom", 1e6f);   // no ground patches on stone
            m.SetColor("_LitTint", new Color(1f, 0.97f, 0.93f));
            m.SetColor("_ShadeColor", new Color(0.62f, 0.64f, 0.78f));   // the Alps' cool shade
            return m;
        }

        void Build()
        {
            mat = MakeMaterial();
            float x = (float)Castle.X, z = (float)Castle.Z;
            // the floor: over the highest ground under the courtyard, so no rock pokes through it (the mountain model's face
            // is about 6 m over the terrain there); the crag reaches down past the lowest ground round it
            float hi = float.MinValue, lo = float.MaxValue;
            for (int a = 0; a < 360; a += 20)
                for (float r = 0; r <= 60f; r += 15f)
                {
                    float g = GroundY(x + r * Mathf.Cos(a * Mathf.Deg2Rad), z + r * Mathf.Sin(a * Mathf.Deg2Rad));
                    if (r <= 46f) hi = Mathf.Max(hi, g);
                    lo = Mathf.Min(lo, g);
                }
            Floor = new Vector3(x, hi + 7f, z);
            transform.position = Floor;
            // the hall and the gate look east-south-east, down onto the main valley
            transform.rotation = Quaternion.Euler(0, 110f, 0);

            var part = new EastlandScape.Part();
            CastleShape.Build(part, Floor.y - lo + 25f, poles);
            Add("Castle", part, true);

            int layer = LayerMask.NameToLayer("Obstacles");
            void Solid(Vector3 centre, Vector3 size)
            {
                var go = new GameObject("Castle solid");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = centre;
                go.AddComponent<BoxCollider>().size = size;
                if (layer >= 0) go.layer = layer;
            }
            Solid(new Vector3(0, CastleShape.WallHigh / 2 - 10f, 0), new Vector3(88f, CastleShape.WallHigh + 20f, 88f));
            Solid(new Vector3(CastleShape.KeepAt.x, (CastleShape.KeepHigh + CastleShape.KeepCap) / 2, CastleShape.KeepAt.z), new Vector3(CastleShape.KeepHalf * 2, CastleShape.KeepHigh + CastleShape.KeepCap, CastleShape.KeepHalf * 2));
            Solid(new Vector3(CastleShape.HallAt.x, (CastleShape.HallHigh + CastleShape.HallRidge) / 2, CastleShape.HallAt.z), new Vector3(CastleShape.HallHalfLen * 2, CastleShape.HallHigh + CastleShape.HallRidge, CastleShape.HallHalfDepth * 2));
            foreach (int k in CastleShape.TowerAt)
            {
                var c = CastleShape.Ring[k];
                Solid(new Vector3(c.x, (CastleShape.TowerHigh + CastleShape.TowerCap) / 2, c.y), new Vector3(CastleShape.TowerR * 2, CastleShape.TowerHigh + CastleShape.TowerCap, CastleShape.TowerR * 2));
            }

            flagMesh = new Mesh { name = "Castle flags" };
            flagMesh.MarkDynamic();
            meshes.Add(flagMesh);
            var fgo = new GameObject("Castle flags");
            fgo.transform.SetParent(transform, false);
            fgo.AddComponent<MeshFilter>().sharedMesh = flagMesh;
            var fr = fgo.AddComponent<MeshRenderer>();
            fr.sharedMaterial = mat;
            fr.shadowCastingMode = ShadowCastingMode.On;
            Wave(0f);
            Debug.Log($"OODA: the castle on its summit at ({x:F0}, {Floor.y:F0}, {z:F0}), keep to {TopM:F0} m, the crag down to {lo - 25f:F0} m, {poles.Count} flags.");
        }

        GameObject Add(string name, EastlandScape.Part part, bool shadows, Transform parent = null)
        {
            var mesh = part.ToMesh(name, readable: false);
            meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent ?? transform, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        /// <summary>
        /// An 88 at each heavy gun's place (m, world: on the ground there), its barrel cocked up and turned away from the
        /// castle; the old guns' models in the scene hidden (hide). Again replaces the last set.
        /// </summary>
        public void PlaceGuns(IList<Vector3> at, IList<Transform> hide)
        {
            if (guns != null) Destroy(guns);
            guns = new GameObject("Heavy flak");   // its mesh is in world metres
            var part = new EastlandScape.Part();
            for (int k = 0; k < at.Count; k++)
            {
                Vector3 p = at[k];
                Vector3 away = p - Floor; away.y = 0;
                float yaw = away.sqrMagnitude > 1 ? Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg : 37f * k;
                CastleShape.Gun(part, new Vector3(p.x, GroundY(p.x, p.z) + 0.05f, p.z), yaw + 25f * Mathf.Sin(k * 2.3f), 52f + 8f * Mathf.Sin(k * 1.7f));
            }
            Add("Heavy flak guns", part, true, guns.transform);
            if (hide != null)
                foreach (var t in hide)
                    if (t != null) foreach (var r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        /// <summary>Show the scene's own guns again and take the 88s away (a mission without the heavy flak).</summary>
        public void ClearGuns(IList<Transform> show)
        {
            if (guns != null) Destroy(guns);
            guns = null;
            if (show != null)
                foreach (var t in show)
                    if (t != null) foreach (var r in t.GetComponentsInChildren<Renderer>()) r.enabled = true;
        }

        void Update() => Wave(Time.time);

        /// <summary>
        /// The flags at time t: each a cloth streaming from its pole with the wind (from the south-west, blowing up the
        /// valley), a travelling ripple down it that grows toward the free end, sagging a little at its tail, drawn
        /// on both sides. The keep's is the big one.
        /// </summary>
        void Wave(float t)
        {
            if (flagMesh == null) return;
            fv.Clear(); fn.Clear(); fc.Clear(); ft.Clear();
            Vector3 wind = transform.InverseTransformDirection(new Vector3(0.55f, 0, 0.83f)).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, wind).normalized;
            const int nu = 9, nv = 3;
            for (int f = 0; f < poles.Count; f++)
            {
                var (top, size) = poles[f];
                float len = size * 1.6f, h = size;
                float phase = f * 1.37f;
                int start = fv.Count;
                for (int i = 0; i < nu; i++)
                {
                    float u = i / (float)(nu - 1);
                    float ripple = Mathf.Sin(t * 5.2f + phase - u * 7.5f) * 0.16f * len * u * u + Mathf.Sin(t * 8.9f + phase * 2f - u * 13f) * 0.04f * len * u;
                    float sag = 0.12f * h * u * u;
                    float lift = Mathf.Sin(t * 3.1f + phase - u * 4f) * 0.05f * h * u;
                    for (int j = 0; j < nv; j++)
                    {
                        float v = j / (float)(nv - 1);
                        Vector3 p = top + wind * (u * len * (1f - 0.05f * Mathf.Abs(Mathf.Sin(t * 2f + phase)))) + side * ripple + Vector3.down * (v * h + sag - lift);
                        fv.Add(p);
                        float slope = Mathf.Cos(t * 5.2f + phase - u * 7.5f) * 0.16f * len * u * u * 7.5f / len;
                        fn.Add((side - wind * slope).normalized);
                        fc.Add((i + j) % 2 == 0 ? CastleShape.Red : (i % 3 == 2 ? CastleShape.RedDark : CastleShape.Red));
                    }
                }
                // both faces: the front as built, the back the same points with the normals turned round
                int count = fv.Count - start;
                for (int k = 0; k < count; k++) { fv.Add(fv[start + k]); fn.Add(-fn[start + k]); fc.Add(fc[start + k]); }
                for (int i = 0; i + 1 < nu; i++)
                    for (int j = 0; j + 1 < nv; j++)
                    {
                        int a = start + i * nv + j, b = a + nv, c = b + 1, d = a + 1;
                        ft.Add(a); ft.Add(b); ft.Add(c); ft.Add(a); ft.Add(c); ft.Add(d);
                        ft.Add(a + count); ft.Add(c + count); ft.Add(b + count); ft.Add(a + count); ft.Add(d + count); ft.Add(c + count);
                    }
            }
            flagMesh.Clear();
            flagMesh.SetVertices(fv);
            flagMesh.SetNormals(fn);
            flagMesh.SetColors(fc);
            flagMesh.SetTriangles(ft, 0);
            flagMesh.RecalculateBounds();
        }
    }
}
