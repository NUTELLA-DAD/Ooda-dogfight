using System;
using System.Collections.Generic;
using Ooda.Flight;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Ooda.Turn
{
    /// <summary>
    /// The IR view and the flares.
    ///
    /// I (any time, or the IR button) turns the screen into a heat-seeker's thermal picture: the world a dim grey, the sky
    /// cold and dark (Fx/IrView.shader over the camera's opaque texture), and every heat source a white-hot glow, as bright
    /// as the missile's seeker sees it from where the camera is (Turn/Core Heat, the same numbers it locks with): each
    /// engine by its throttle, WEP and the rocket, much brighter from astern than from ahead; a jet's afterburner blazing
    /// with a plume; a missile's motor; and the flares, the hottest things in the sky. Cool down (throttle back, out of the
    /// burner) and you fade, and the seeker has to come closer to lock.
    ///
    /// The flares go by themselves: a pair at each heat-seeker that closes inside 3,000 ft. 3 (or the Flares button) holds
    /// them for the turn. A red warning says when a missile is tracking you. In playback they are bright sparks falling
    /// away behind the plane with a short smoke tail.
    ///
    /// The Cloud Duel shows heat in colour instead (Heat.ColourName, Heat.ColourLure): the cold world dark blue, and each
    /// glow coloured by how hot it looks against a flare. A fresh flare is orange; a plane hotter than that is red, and
    /// blazing red at full throttle with WEP, tail-on; cooler it fades to yellow, green and blue. The redder you glow to
    /// the missile behind you, the harder your flares find it to pull the seeker off, so a strip under the IR mark shows
    /// where you sit on the scale from behind.
    /// </summary>
    public partial class TurnBattle
    {
        [Header("IR view")]
        [Tooltip("The thermal view is on (I).")]
        public bool irView;
        [Tooltip("How big a heat glow of heat 1 is, m, close up; it grows with the distance so a far one still shows.")]
        public float irGlowSize = 2.2f;
        public Color flareColor = new Color(1f, 0.93f, 0.75f, 1f);
        public Color missileWarnColor = new Color(1f, 0.25f, 0.2f, 1f);
        [Tooltip("The Cloud Duel's IR view: the tint of the cold world under the coloured glows (the IR shader's grey times this).")]
        public Color irColourWorldTint = new Color(0.32f, 0.45f, 1f, 1f);

        /// <summary>
        /// The colour heat scale (Cloud Duel), as stops of heat over Heat.ColourFlareHeat: blue when cold, through teal,
        /// green and yellow to orange at a flare's heat, red above it, and pure blazing red at Heat.ColourBlazing and over.
        /// </summary>
        static readonly float[] ColourStops = { 0f, 0.25f, 0.5f, 0.8f, 1f, 1.2f, (float)Heat.ColourBlazing };
        static readonly Color[] ColourHues =
        {
            new Color(0.2f, 0.3f, 1f), new Color(0.1f, 0.8f, 0.95f), new Color(0.3f, 1f, 0.3f), new Color(1f, 0.95f, 0.2f),
            new Color(1f, 0.55f, 0.08f), new Color(1f, 0.14f, 0.05f), new Color(1f, 0f, 0f),
        };

        /// <summary>Whether the IR view shows heat in colour (the Cloud Duel) rather than white-hot.</summary>
        bool IrInColour => cloudDuel;

        GameObject irScreen, irGlowObj;
        Mesh irGlowMesh;
        Material irGlowMat;
        Camera irCam;
        bool irCamAskedColor;
        Texture2D irDot;
        readonly List<Vector3> irVerts = new List<Vector3>(1024);
        readonly List<Color> irCols = new List<Color>(1024);
        readonly List<Vector2> irUvs = new List<Vector2>(1024);
        readonly List<int> irTris = new List<int>(1536);
        readonly List<Vector3> flareTail = new List<Vector3>(16);

        void ToggleIr()
        {
            if (!irView && battle != null && battle.combat[0].missiles <= 0 && battle.combat[0].radarMissiles <= 0) return;
            irView = !irView;
            Notice(irView ? "IR view: the heat the seeker sees. Throttle back to fade. I to leave." : "IR view off.");
        }

        void ToggleFlares()
        {
            if (battle != null && battle.combat[0].flares <= 0 && battle.combat[0].chaff <= 0) return;
            plan.holdFlares = !plan.holdFlares;
            if (battle.flares[0] <= 0) Notice("No flares left.");
            else Notice(plan.holdFlares ? "Flares held this turn: none go, even with a missile on you." : "Flares on auto: a pair goes at each missile that closes in.");
            dirty = true;
        }

        // ---------- every frame, after the cameras have moved ----------

        void LateUpdate()
        {
            HideSpareMines();
            var kb = Keyboard.current;
            if (kb != null && kb.iKey.wasPressedThisFrame && !menuOpen && !briefing) ToggleIr();
            Camera cam = view != null ? view.Cam : Camera.main;
            bool on = irView && cam != null && battle != null && !briefing;
            IrCamera(on ? cam : null);
            if (irScreen != null) irScreen.SetActive(on);
            if (irGlowObj != null) irGlowObj.SetActive(on);
            if (!on) return;
            MakeIr(cam);
            BuildGlows(cam);
        }

        /// <summary>The camera keeps the opaque texture (the IR shader reads it) only while the view is on.</summary>
        void IrCamera(Camera cam)
        {
            if (irCam == cam) return;
            if (irCam != null && irCamAskedColor)
            {
                var old = irCam.GetComponent<UniversalAdditionalCameraData>();
                if (old != null) old.requiresColorTexture = false;
            }
            irCam = cam; irCamAskedColor = false;
            if (cam == null) return;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null && !data.requiresColorTexture) { data.requiresColorTexture = true; irCamAskedColor = true; }
        }

        void MakeIr(Camera cam)
        {
            if (irScreen == null)
            {
                irScreen = new GameObject("IrScreen");
                var mf = irScreen.AddComponent<MeshFilter>();
                var mesh = new Mesh { name = "IrScreen" };
                mesh.SetVertices(new List<Vector3> { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0) });
                mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);   // the shader puts it over the whole screen: never culled
                mf.sharedMesh = mesh;
                var r = irScreen.AddComponent<MeshRenderer>();
                var mat = Resources.Load<Material>("IrView");
                if (mat == null)
                {
                    // without the IR shader: a dark see-through veil, so the glows still stand out
                    mat = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.02f, 0.05f, 0.03f, 0.7f), renderQueue = 2990 };
                }
                if (IrInColour && mat.HasProperty("_Tint"))
                {
                    mat = new Material(mat);   // a copy, so the shared IR look of the other modes is untouched
                    mat.SetColor("_Tint", irColourWorldTint);
                }
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            // in front of the camera (the IR shader ignores where it is; the fallback veil needs to be there)
            if (irScreen.transform.parent != cam.transform)
            {
                irScreen.transform.SetParent(cam.transform, false);
                irScreen.transform.localRotation = Quaternion.identity;
            }
            float d = cam.nearClipPlane + 0.05f, h = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * d * 1.2f;
            irScreen.transform.localPosition = new Vector3(0, 0, d);
            irScreen.transform.localScale = new Vector3(h * cam.aspect, h, 1);

            if (irGlowObj == null)
            {
                irGlowObj = new GameObject("IrGlow");
                irGlowObj.transform.SetParent(transform, false);
                irGlowMesh = new Mesh { name = "IrGlow" };
                irGlowMesh.MarkDynamic();
                irGlowObj.AddComponent<MeshFilter>().sharedMesh = irGlowMesh;
                var r = irGlowObj.AddComponent<MeshRenderer>();
                irDot = SoftDot(64);
                irGlowMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = irDot, renderQueue = 3100 };
                r.sharedMaterial = irGlowMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            irGlowObj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            irGlowObj.transform.localScale = Vector3.one;
        }

        /// <summary>A white dot, solid in the middle and soft to nothing at the edge.</summary>
        static Texture2D SoftDot(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "IrDot" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1, r2 = dx * dx + dy * dy;
                    float a = r2 >= 1 ? 0 : Mathf.Exp(-r2 * 3.2f) * (1 - r2);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255));
                }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        // ---------- the glows ----------

        Vector3 irCamPos, irRight, irUp;

        /// <summary>One glow: a dot facing the camera, pulled a little toward it so the aircraft's own skin doesn't hide it.</summary>
        void Glow(Vector3 p, float r, float a) => Glow(p, r, a, new Color(1f, 1f, 0.97f));

        void Glow(Vector3 p, float r, float a, Color tint)
        {
            if (r <= 0 || a <= 0.01f) return;
            Vector3 toCam = irCamPos - p;
            float dist = toCam.magnitude;
            if (dist < 0.5f) return;
            p += toCam * (Mathf.Min(r * 1.2f, dist * 0.5f) / dist);
            int b = irVerts.Count;
            Vector3 x = irRight * r, y = irUp * r;
            irVerts.Add(p - x - y); irVerts.Add(p + x - y); irVerts.Add(p + x + y); irVerts.Add(p - x + y);
            var c = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(a));
            for (int k = 0; k < 4; k++) irCols.Add(c);
            irUvs.Add(new Vector2(0, 0)); irUvs.Add(new Vector2(1, 0)); irUvs.Add(new Vector2(1, 1)); irUvs.Add(new Vector2(0, 1));
            irTris.Add(b); irTris.Add(b + 1); irTris.Add(b + 2); irTris.Add(b); irTris.Add(b + 2); irTris.Add(b + 3);
        }

        /// <summary>A heat source of this heat (seeker units) at p: a soft halo and a hot core, both growing with the heat and the range.</summary>
        /// <param name="colourHeat">In the colour view, the heat that picks the colour (the whole source's, when the glow is
        /// one of several spots or a piece of plume); below zero, heat itself.</param>
        void HeatGlow(Vector3 p, double heat, double colourHeat = -1)
        {
            if (heat <= 0.01) return;
            float s = Mathf.Sqrt((float)heat);
            float dist = Vector3.Distance(irCamPos, p);
            float r = irGlowSize * s + dist * 0.004f * s;
            if (!IrInColour)
            {
                Glow(p, r * 2.2f, 0.25f + 0.2f * Mathf.Min(1.5f, s));   // the halo
                Glow(p, r * 0.7f, 0.65f + 0.35f * Mathf.Min(1f, s));     // the core
                return;
            }
            double ch = colourHeat >= 0 ? colourHeat : heat;
            Color hue = HeatColour(ch);
            Glow(p, r * 2.2f, 0.3f + 0.2f * Mathf.Min(1.5f, s), hue * 0.8f);   // the halo, the same colour, dimmer
            Glow(p, r * 0.7f, 0.8f + 0.2f * Mathf.Min(1f, s), hue);           // the core
            if (ch >= Heat.ColourFlareHeat * Heat.ColourBlazing)               // blazing: a flickering white-hot heart
            {
                float flick = 0.75f + 0.25f * Mathf.Sin(Time.time * 41f + p.x * 0.7f);
                Glow(p, r * 0.3f * flick, 0.9f, new Color(1f, 0.8f, 0.65f));
            }
        }

        /// <summary>The colour of a heat on the colour scale (Cloud Duel).</summary>
        static Color HeatColour(double heat)
        {
            float x = (float)(heat / Heat.ColourFlareHeat);
            if (x <= ColourStops[0]) return ColourHues[0];
            for (int k = 1; k < ColourStops.Length; k++)
                if (x < ColourStops[k]) return Color.Lerp(ColourHues[k - 1], ColourHues[k], (x - ColourStops[k - 1]) / (ColourStops[k] - ColourStops[k - 1]));
            return ColourHues[ColourHues.Length - 1];
        }

        void BuildGlows(Camera cam)
        {
            irVerts.Clear(); irCols.Clear(); irUvs.Clear(); irTris.Clear();
            irCamPos = cam.transform.position; irRight = cam.transform.right; irUp = cam.transform.up;

            // the moment on screen: a frame of the replay, of the turn playing back, or the live battle
            TurnResult r = null; int now = 0;
            if (replaying && rTurn >= 0 && rTurn < tape.Count) { r = tape[rTurn].result; now = Mathf.Clamp(Mathf.RoundToInt(rT / (float)r.dt), 0, r.FrameCount - 1); }
            else if (phase == Phase.Playing && last != null) { r = last; now = Mathf.Clamp(Mathf.RoundToInt(playT / (float)last.dt), 0, last.FrameCount - 1); }
            else if (phase == Phase.Over && last != null) { r = last; now = last.FrameCount - 1; }

            // Aircraft
            if (replaying)
                for (int s = 0; s < tapeViews.Count; s++)
                {
                    int bi = Array.IndexOf(battle.planes, tapePlanes[s]);
                    bool down = r != null && s < r.frames.Length && r.frames[s] != null && r.frames[s][Mathf.Min(now, r.frames[s].Length - 1)].down;
                    bool rocket = r != null && s < r.frames.Length && r.frames[s] != null && r.frames[s][Mathf.Min(now, r.frames[s].Length - 1)].rocket;
                    bool ram = r != null && s < r.frames.Length && r.frames[s] != null && r.frames[s][Mathf.Min(now, r.frames[s].Length - 1)].ram;
                    bool rimed = r != null && s < r.frames.Length && r.frames[s] != null && r.frames[s][Mathf.Min(now, r.frames[s].Length - 1)].rime >= Systems.RimeColdAt;
                    AircraftGlow(tapeViews[s], bi >= 0 ? battle.combat[bi] : null, down, rocket, ram, rimed);
                }
            else
                for (int k = 0; k < views.Length && k < battle.Count; k++)
                {
                    bool live = r == null || k >= r.frames.Length || r.frames[k] == null;
                    var f = live ? default : r.frames[k][Mathf.Min(now, r.frames[k].Length - 1)];
                    // the Cloud Duel: a cloud between your plane and this one hides its heat
                    if (cloudDuel && k != 0 && k < battle.Count)
                    {
                        Vec3d eye = live || r.frames[0] == null ? battle.planes[0].state.pos : r.frames[0][Mathf.Min(now, r.frames[0].Length - 1)].pos;
                        if (DuelHidesHeat(eye, live ? battle.planes[k].state.pos : f.pos)) continue;
                    }
                    AircraftGlow(views[k], battle.combat[k], live ? battle.down[k] : f.down, live ? battle.planes[k].RocketBurning : f.rocket, !live && f.ram,
                                 live ? battle.planes[k].systems.RimeCold : f.rime >= Systems.RimeColdAt);
                }

            // Missiles and flares
            if (r != null)
            {
                foreach (var tr in r.traces)
                {
                    if (!tr.missile) continue;
                    var p = tr.At(now);
                    if (p != null) HeatGlow(UnityFrame.Pos(p.Value), Heat.Missile(tr.age0 + (now - tr.startFrame) * r.dt, 2.5));
                }
                foreach (var tr in r.flares)
                {
                    var p = tr.At(now);
                    double age = tr.age0 + (now - tr.startFrame) * r.dt;
                    if (p != null) HeatGlow(UnityFrame.Pos(p.Value), Heat.Flare(age), Heat.ColourFlare(age));
                }
            }
            else
                foreach (var b in battle.bullets)
                {
                    if (b is Missile ms) HeatGlow(UnityFrame.Pos(ms.pos), Heat.Missile(ms.age, ms.burnSec));
                    else if (b is Core.Flare) HeatGlow(UnityFrame.Pos(b.pos), Heat.Flare(b.age), Heat.ColourFlare(b.age));
                }

            irGlowMesh.Clear();
            irGlowMesh.SetVertices(irVerts);
            irGlowMesh.SetColors(irCols);
            irGlowMesh.SetUVs(0, irUvs);
            irGlowMesh.SetTriangles(irTris, 0);
            irGlowMesh.bounds = new Bounds(irCamPos, Vector3.one * 2e5f);
        }

        /// <summary>
        /// Where an aircraft's engines are, in its own frame (m: x right, y up, z forward), by type: the exhausts of a
        /// single piston engine by the nose, the P-38's two out on the booms, the B-17's four along the wing, the F-4's
        /// two nozzles at the tail.
        /// </summary>
        static Vector3[] EngineSpots(string name)
        {
            if (name == null) return OneNose;
            if (name.Contains("P-38")) return TwinBooms;
            if (name.Contains("B-17")) return FourWing;
            if (name.Contains("F-4") || name.Contains("Phantom")) return JetTail;
            if (name.Contains("F-15")) return EagleTail;
            if (name.Contains("Su-27")) return FlankerTail;
            if (name.Contains("Me 262")) return JumoPods;
            return OneNose;
        }
        static readonly Vector3[] OneNose = { new Vector3(0.45f, 0.2f, 2.4f), new Vector3(-0.45f, 0.2f, 2.4f) };
        static readonly Vector3[] TwinBooms = { new Vector3(2.4f, 0.2f, 1.6f), new Vector3(-2.4f, 0.2f, 1.6f) };
        static readonly Vector3[] FourWing = { new Vector3(3.8f, 0.4f, 2.4f), new Vector3(-3.8f, 0.4f, 2.4f), new Vector3(7.8f, 0.4f, 1.6f), new Vector3(-7.8f, 0.4f, 1.6f) };
        static readonly Vector3[] JetTail = { new Vector3(0.65f, 0f, -8.2f), new Vector3(-0.65f, 0f, -8.2f) };
        static readonly Vector3[] EagleTail = { new Vector3(0.75f, -1.2f, -7.5f), new Vector3(-0.75f, -1.2f, -7.5f) };   // f15.py's NozzleL and NozzleR
        static readonly Vector3[] FlankerTail = { new Vector3(1.12f, -1.34f, -7.34f), new Vector3(-1.12f, -1.34f, -7.34f) };   // su27.py's NozzleL and NozzleR
        static readonly Vector3[] JumoPods = { new Vector3(2.15f, -1.22f, -1.28f), new Vector3(-2.15f, -1.22f, -1.28f) };   // me262_hull.py's nacelle tail cones
        static bool IsJetTail(Vector3[] spots) => spots == JetTail || spots == EagleTail || spots == FlankerTail || spots == JumoPods;

        void AircraftGlow(TurnAircraftView v, CombatNumbers c, bool down, bool rocket, bool ram = false, bool rimed = false)
        {
            if (v == null || c == null || !v.isActiveAndEnabled || v.Crashed || v.Model == null) return;
            var t = v.transform;
            if ((irCamPos - t.position).sqrMagnitude < 12f * 12f) return;   // the one you sit in (the cockpit view): its glow would fill the screen
            Vector3 toCam = (irCamPos - t.position).normalized;
            Vec3d fwd = UnityFrame.Dir(t.forward), eye = UnityFrame.Dir(toCam);
            double aspect = IrInColour ? Heat.DuelAspect(fwd, eye) : Heat.Aspect(fwd, eye);
            // the airframe is warm all over: a faint glow the size of the plane, so it shows as a shape
            float span = v.Model.numbers != null && v.Model.numbers.name != null && v.Model.numbers.name.Contains("B-17") ? 16f : 6f;
            if (IrInColour) Glow(t.position, span + Vector3.Distance(irCamPos, t.position) * 0.003f, 0.22f, ColourHues[0]);   // a cold blue shape
            else Glow(t.position, span + Vector3.Distance(irCamPos, t.position) * 0.003f, ram ? 0.7f : 0.16f);
            if (down) { HeatGlow(t.position, 1.5); return; }   // burning
            if (c.iced || rimed) return;   // cased in ice (or rimed over from a snow cloud): as cold as the sky, only its faint shape shows
            if (ram) HeatGlow(t.position, Specials.BladeHeat);   // the heat blade: red hot all over, from every side
            double heat = Heat.Engine(c, v.Model.throttle, v.Wep, rocket) * aspect;
            var spots = EngineSpots(v.Model.numbers?.name);
            double each = heat / spots.Length;
            foreach (var s in spots) HeatGlow(t.TransformPoint(s), each, heat);   // coloured by the whole plane's heat: what the seeker weighs
            // the hot exhaust trailing behind: a plume, long for a jet in afterburner or the rocket
            bool jet = IsJetTail(spots);
            float plume = (v.Wep && jet) || rocket ? 1f : 0.35f;
            Vector3 back = -t.forward, from = jet ? t.TransformPoint(new Vector3(0, spots[0].y, spots[0].z)) : t.position;
            for (int k = 1; k <= 4; k++)
                HeatGlow(from + back * (k * 3.5f * plume * (jet ? 1.6f : 1f)), heat * plume * (1 - k * 0.2f) * 0.6, heat * (1 - k * 0.15f));
        }

        // ---------- flares in playback ----------

        /// <summary>The flares at frame now: a bright flickering spark falling away with a short smoke tail, gone when it burns out.</summary>
        void DrawFlares(TurnResult r, int now)
        {
            if (r == null || r.flares == null) return;
            foreach (var tr in r.flares)
            {
                var head = tr.At(now);
                if (head == null) continue;
                double age = tr.age0 + (now - tr.startFrame) * r.dt;
                float burn = (float)(Heat.Flare(age) / Heat.FlareHeat);
                if (burn <= 0) continue;
                Vector3 h = UnityFrame.Pos(head.Value);
                flareTail.Clear();
                for (int f = now; f >= tr.startFrame && f > now - 30; f -= 3) { var p = tr.At(f); if (p != null) flareTail.Add(UnityFrame.Pos(p.Value)); }
                if (flareTail.Count >= 2) lines.Strip(flareTail, 1.1f, new Color(0.95f, 0.93f, 0.9f, 0.55f * burn), false, new Color(0.9f, 0.9f, 0.9f, 0f));
                float flick = 0.8f + 0.2f * Mathf.Sin(Time.time * 53f + tr.startFrame * 1.7f);
                var c = flareColor; c.a = Mathf.Clamp01(burn * 1.3f);
                Vector3 rgt = view != null ? view.Cam.transform.right : Vector3.right;
                lines.Line(h - rgt * 0.6f * flick, h + rgt * 0.6f * flick, 2.6f * flick, c);
                lines.Line(h - rgt * 0.25f, h + rgt * 0.25f, 1.4f, new Color(1f, 1f, 1f, c.a));
            }
        }

        // ---------- on screen ----------

        /// <summary>
        /// The IR view's mark, and the warning when a missile is tracking you, with what your flares will do. Both go
        /// under the top-centre HUD (the OODA panel, the wave clock), never over it: the warning is the one thing on
        /// screen that must be read at once, so it gets a row and a dark plate of its own, and few words.
        /// </summary>
        /// <summary>
        /// The colour scale under the IR mark (Cloud Duel): a strip from blue to blazing red, the flare's orange marked, and a
        /// tick for how hot you look from behind with the throttle you have planned (or are flying). Returns the next row's top.
        /// </summary>
        float ColourScaleGui(float sw, float top)
        {
            const float W = 360f, H = 10f, MaxX = 1.8f;   // the strip spans heat 0 to 1.8 times a flare's
            float x0 = sw / 2 - W / 2;
            const int Cells = 48;
            for (int k = 0; k < Cells; k++)
                Fill(new Rect(x0 + k * W / Cells, top, W / Cells + 1f, H), HeatColour((k + 0.5f) / Cells * MaxX * Heat.ColourFlareHeat));
            var lab = Kept(GUI.skin.label, "TurnBattle.Heat:ColourScale", g => { g.fontSize = 11; g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.UpperCenter; g.wordWrap = false; });
            lab.normal.textColor = new Color(0.85f, 0.9f, 1f, 0.95f);
            GUI.Label(new Rect(x0 - 30, top + H, 60, 16), "COLD", lab);
            GUI.Label(new Rect(x0 + W / MaxX - 30, top + H, 60, 16), "FLARE", lab);
            GUI.Label(new Rect(x0 + W - 30, top + H, 60, 16), "BLAZING", lab);
            Fill(new Rect(x0 + W / MaxX - 1, top - 2, 2, H + 4), Color.white);

            // you, from behind
            bool planningNow = !replaying && (phase == Phase.Planning || phase == Phase.Thinking);
            var m = battle.planes[0];
            double you = Heat.Engine(battle.combat[0], planningNow ? plan.throttle : m.throttle, planningNow ? plan.wep : m.wepOn, m.RocketBurning);
            float yx = x0 + Mathf.Clamp01((float)(you / Heat.ColourFlareHeat) / MaxX) * W;
            Fill(new Rect(yx - 2, top - 5, 4, H + 10), Color.white);
            Fill(new Rect(yx - 1, top - 4, 2, H + 8), Color.black);
            double lure = Heat.ColourLure(you) / Heat.ColourLure(Heat.ColourFlareHeat);
            string word = lure >= 1.3 ? "flares work well" : lure >= 0.85 ? "flares fair" : "flares weak: throttle back or turn away";
            var y = Kept(GUI.skin.label, "TurnBattle.Heat:ColourYou", g => { g.fontSize = 13; g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.UpperCenter; g.wordWrap = false; });
            y.normal.textColor = HeatColour(you);
            GUI.Label(new Rect(sw / 2 - 260, top + H + 15, 520, 18), $"YOU FROM BEHIND: {Heat.ColourName(you)}  ·  {word}", y);
            return top + H + 36f;
        }

        void IrGui(float sw, float sh)
        {
            if (battle == null || briefing) return;
            bool planningNow = !replaying && (phase == Phase.Planning || phase == Phase.Thinking);
            float top = planningNow ? TopCentreClear : 8f;   // (under the top panel, and the lean screen's heading tape)
            if (irView)
            {
                var s = Kept(GUI.skin.label, "TurnBattle.Heat:336", gs_ => { gs_.fontSize = 18; gs_.fontStyle = FontStyle.Bold; gs_.alignment = TextAnchor.UpperCenter; });
                s.normal.textColor = new Color(0.92f, 1f, 0.94f, 0.95f);
                GUI.Label(new Rect(sw / 2 - 160, top, 320, 26), IrInColour ? "IR  COLOUR HEAT   (I to leave)" : "IR  WHITE HOT   (I to leave)", s);
                top += 28f;
                if (IrInColour) top = ColourScaleGui(sw, top);
            }
            if (replaying || phase != Phase.Planning) return;
            // a seeker on you now
            double nearest = double.PositiveInfinity;
            foreach (var b in battle.bullets)
                if (b is Missile ms && !ms.radar && ms.target == 0) nearest = Math.Min(nearest, (ms.pos - battle.planes[0].state.pos).Length);
            if (double.IsInfinity(nearest)) return;
            var w = Kept(GUI.skin.label, "TurnBattle.Heat:346", gs_ => { gs_.fontSize = 20; gs_.fontStyle = FontStyle.Bold; gs_.alignment = TextAnchor.MiddleCenter; gs_.wordWrap = false; });
            w.normal.textColor = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.5f ? missileWarnColor : new Color(1f, 0.85f, 0.3f);
            string what = battle.flares[0] <= 0 ? "NO FLARES: break across it"
                        : LiveFlaresOn ? $"SPACE in the playout: flare, {battle.flares[0]} left"
                        : plan.holdFlares ? "flares HELD (3 lets them go)"
                        : $"flares auto, {battle.flares[0]} left";
            string text = $"MISSILE ON YOU  {nearest:N0} ft  ·  {what}";
            float ww = Mathf.Min(sw - 20f, w.CalcSize(new GUIContent(text)).x + 32f);
            Rect plate = new Rect((sw - ww) / 2, top, ww, 30f);
            Fill(plate, new Color(0.16f, 0.02f, 0.02f, 0.86f));
            Fill(new Rect(plate.x, plate.y, plate.width, 2f), missileWarnColor);
            GUI.Label(plate, text, w);
        }
    }
}
