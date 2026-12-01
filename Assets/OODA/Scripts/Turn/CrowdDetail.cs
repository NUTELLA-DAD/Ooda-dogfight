using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ooda.Turn
{
    /// <summary>
    /// Detail by distance for a big battle (All-Out War: about fifty aircraft, each a full model with its pilot): a plane
    /// far from the camera stops casting shadows (the sun's shadows reach 3 km, and every caster in them is drawn again for
    /// each cascade), its pilot (a skinned character) stops being drawn once it is too small to see in the canopy, and past
    /// hideM the whole plane is a speck under a pixel and isn't drawn at all. It uses Renderer.forceRenderingOff, so it never
    /// fights the stealth hiding (Renderer.enabled) or a part's own switches, and puts everything back when it comes near or
    /// when it is switched off. Each plane looks every few frames, staggered, so fifty of them cost next to nothing.
    /// TurnBattle adds it to every aircraft when the battle is crowded (TurnBattle.War).
    /// </summary>
    public class CrowdDetail : MonoBehaviour
    {
        [Tooltip("Past this from the camera (m) the plane casts no shadow.")]
        public float shadowsOffM = 700f;
        [Tooltip("Past this (m) its pilot isn't drawn.")]
        public float pilotOffM = 450f;
        [Tooltip("Past this (m) it isn't drawn at all: an 11 m wing is under a pixel.")]
        public float hideM = 9000f;
        [Tooltip("Look again every this many frames (each plane on its own frame of them).")]
        public int everyFrames = 4;

        struct Part { public Renderer r; public ShadowCastingMode shadow; public bool pilot; }
        readonly List<Part> parts = new List<Part>();
        readonly HashSet<Renderer> known = new HashSet<Renderer>();
        int offset, childCount = -1;
        float nextScan;
        int level = -1;   // what is off now: 1 its shadows, 2 its pilot, 4 all of it; -1 not applied yet

        static Camera cam;

        void OnEnable()
        {
            offset = (GetInstanceID() & 0x7fffffff) % Mathf.Max(1, everyFrames);
            level = -1;
        }

        void OnDisable() => Apply(0);

        void OnDestroy() => Apply(0);

        /// <summary>Find the plane's renderers (again when parts have been added under it), noting each one's own shadow mode.</summary>
        void Scan()
        {
            nextScan = Time.unscaledTime + 2f;
            int count = transform.childCount;
            if (count == childCount && parts.Count > 0) return;
            childCount = count;
            var pilots = new HashSet<Transform>();
            foreach (var a in GetComponentsInChildren<Animator>(true)) if (a.transform != transform) pilots.Add(a.transform);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || known.Contains(r)) continue;
                known.Add(r);
                bool pilot = false;
                for (var t = r.transform; t != null && t != transform; t = t.parent) if (pilots.Contains(t)) { pilot = true; break; }
                parts.Add(new Part { r = r, shadow = r.shadowCastingMode, pilot = pilot });
            }
            level = -1;   // apply afresh to the new parts
        }

        void LateUpdate()
        {
            if ((Time.frameCount + offset) % Mathf.Max(1, everyFrames) != 0) return;
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null) return;
            if (parts.Count == 0 || Time.unscaledTime >= nextScan) Scan();
            float d = Vector3.Distance(cam.transform.position, transform.position);
            // a little slack: a part that is off comes back only once the plane is 8% nearer than where it went, so a
            // plane right on an edge doesn't flicker
            int now = Mathf.Max(0, level);
            bool Off(int bit, float edge) => d > ((now & bit) != 0 ? edge * 0.92f : edge);
            int want = (Off(1, shadowsOffM) ? 1 : 0) | (Off(2, pilotOffM) ? 2 : 0) | (Off(4, hideM) ? 4 : 0);
            Apply(want);
        }

        void Apply(int want)
        {
            if (want == level) return;
            level = want;
            for (int k = 0; k < parts.Count; k++)
            {
                var p = parts[k];
                if (p.r == null) continue;
                p.r.forceRenderingOff = (want & 4) != 0 || (want & 2) != 0 && p.pilot;
                p.r.shadowCastingMode = (want & 1) != 0 ? ShadowCastingMode.Off : p.shadow;
            }
        }
    }
}
