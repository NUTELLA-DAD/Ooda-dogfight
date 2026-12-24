using System.Collections.Generic;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Flight
{
    /// <summary>
    /// The player's own paint on their plane: the scheme and markings picked in the hangar (a PaintScheme), drawn by the
    /// toon shader's markings (ToonMarkings.hlsl) over the model's own paint. The plane's body paint is swapped for a copy
    /// of its own (so no other plane of the type changes), the scheme's picks go into that copy, and every frame it is told
    /// where the plane is, because the markings are laid out in the aircraft's frame (PaintLayout).
    /// </summary>
    public class PaintJob : MonoBehaviour
    {
        // the copies of the body paint this plane wears, and what they replaced (not serialized: a copy of the plane,
        // such as a planning ghost, starts with none and so never destroys this one's)
        readonly List<Material> made = new List<Material>();
        readonly Dictionary<Material, Material> copyOf = new Dictionary<Material, Material>();
        PaintLayout layout;
        PaintScheme scheme;

        static readonly int OnId = Shader.PropertyToID("_PaintOn"), FrameId = Shader.PropertyToID("_PaintFrame"),
            BodyId = Shader.PropertyToID("_PaintBody"), WingId = Shader.PropertyToID("_PaintWing"), CamoId = Shader.PropertyToID("_PaintCamo"),
            StyleId = Shader.PropertyToID("_PaintStyle"), Style2Id = Shader.PropertyToID("_PaintStyle2"),
            CamoAId = Shader.PropertyToID("_PaintCamoA"), CamoBId = Shader.PropertyToID("_PaintCamoB"), UnderId = Shader.PropertyToID("_PaintCamoUnder"),
            NoseId = Shader.PropertyToID("_PaintNoseCol"), StripeId = Shader.PropertyToID("_PaintStripeCol"), ArtId = Shader.PropertyToID("_PaintArtCol");

        /// <summary>The scheme this plane wears.</summary>
        public PaintScheme Scheme => scheme;

        /// <summary>
        /// Paint a plane with a scheme (killMarks: how many stars the Kill Marks nose art shows). Again on the same plane
        /// just changes the picks. The factory scheme switches the markings off and leaves the plane as it came.
        /// </summary>
        public static PaintJob Apply(GameObject plane, PaintScheme s, int killMarks)
        {
            if (plane == null) return null;
            var job = plane.GetComponent<PaintJob>();
            if (job == null) job = plane.AddComponent<PaintJob>();
            job.enabled = true;   // (the briefing's apron switches a parked plane's scripts off before this is added, not after)
            job.Set(s, killMarks);
            return job;
        }

        /// <summary>Take the paint off: the plane's own materials back, the copies gone.</summary>
        public static void Remove(GameObject plane)
        {
            var job = plane != null ? plane.GetComponent<PaintJob>() : null;
            if (job != null) { job.Restore(); Destroy(job); }
        }

        void Set(PaintScheme s, int killMarks)
        {
            scheme = s;
            if (made.Count == 0) CopyBody();
            if (layout == null) layout = PaintLayout.For(gameObject, made);   // (the renderers wear the copies now)
            var look = Hangar.Look(s.camo);
            foreach (var m in made)
            {
                m.SetFloat(OnId, s.IsFactory ? 0f : 1f);
                m.SetVector(BodyId, layout.Body);
                m.SetVector(WingId, layout.Wing);
                m.SetVector(CamoId, new Vector4((float)look.pattern, look.patchM, look.metal, look.gloss));
                m.SetVector(StyleId, new Vector4((float)s.nose, (float)s.stripes, (float)s.invasion, (float)s.insignia));
                m.SetVector(Style2Id, new Vector4((float)s.art, Mathf.Clamp(killMarks, 0, Hangar.MaxKillMarks), s.camo == Camo.Factory ? 0f : 1f, 0f));
                m.SetColor(CamoAId, Rgb(look.top1));
                m.SetColor(CamoBId, Rgb(look.top2));
                m.SetColor(UnderId, Rgb(look.under));
                m.SetColor(NoseId, Colour(s.noseColour));
                m.SetColor(StripeId, Colour(s.stripeColour));
                m.SetColor(ArtId, Colour(s.artColour));
            }
            LateUpdate();
        }

        static Color Rgb(float[] c) => new Color(c[0], c[1], c[2]);   // sRGB: SetColor takes it to linear in a linear project

        static Color Colour(int i)
        {
            var c = Hangar.Colours[Mathf.Clamp(i, 0, Hangar.Colours.Length - 1)];
            return new Color(c.r, c.g, c.b);
        }

        /// <summary>
        /// The body paint: the paint jobs PlaneLivery hands out if the type has them, else the toon material on the most
        /// renderers that isn't the cockpit, the canopy or a pilot's. Each becomes this plane's own copy.
        /// </summary>
        void CopyBody()
        {
            var body = new HashSet<Material>();
            var livery = GetComponent<PlaneLivery>();
            if (livery != null)
            {
                if (livery.standard != null) body.Add(livery.standard);
                if (livery.others != null) foreach (var o in livery.others) if (o != null) body.Add(o);
            }
            var rends = GetComponentsInChildren<Renderer>(true);
            if (body.Count == 0)
            {
                var count = new Dictionary<Material, int>();
                foreach (var r in rends)
                {
                    if (r is SkinnedMeshRenderer || r.name.StartsWith("Pit_") || r.name.Contains("Canopy") || r.name.Contains("Cockpit")) continue;
                    foreach (var m in r.sharedMaterials)
                        if (m != null && m.shader != null && m.shader.name == "Ooda/ToonLit") count[m] = count.TryGetValue(m, out int n) ? n + 1 : 1;
                }
                Material best = null;
                int most = 0;
                foreach (var kv in count) if (kv.Value > most) { most = kv.Value; best = kv.Key; }
                if (best != null) body.Add(best);
            }
            foreach (var r in rends)
            {
                var ms = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null || !body.Contains(ms[i])) continue;
                    if (!copyOf.TryGetValue(ms[i], out var copy))
                    {
                        copy = new Material(ms[i]) { name = ms[i].name + " (Paint)" };
                        copyOf[ms[i]] = copy;
                        made.Add(copy);
                    }
                    ms[i] = copy;
                    changed = true;
                }
                if (changed) r.sharedMaterials = ms;
            }
        }

        void Restore()
        {
            var back = new Dictionary<Material, Material>();
            foreach (var kv in copyOf) back[kv.Value] = kv.Key;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                    if (ms[i] != null && back.TryGetValue(ms[i], out var orig)) { ms[i] = orig; changed = true; }
                if (changed) r.sharedMaterials = ms;
            }
            foreach (var m in made) if (m != null) Destroy(m);
            made.Clear();
            copyOf.Clear();
        }

        // where the plane is, for the markings laid out in its own frame
        void LateUpdate()
        {
            var w2l = transform.worldToLocalMatrix;
            foreach (var m in made) if (m != null) m.SetMatrix(FrameId, w2l);
        }

        void OnDestroy()
        {
            foreach (var m in made) if (m != null) Destroy(m);
        }
    }
}
