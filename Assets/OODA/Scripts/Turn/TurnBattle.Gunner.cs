using System;
using System.Collections.Generic;
using System.Linq;
using Ooda.Flight;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ooda.Turn
{
    /// <summary>
    /// Manual short-range defensive gunner aiming for Bomber Defense dogfights.
    /// There is zero auto-aim: the player aims the bomber's defensive turrets directly by dragging the 3D crosshair
    /// orb on the 1,100 ft firing bubble, dragging on the 2D Azimuth x Elevation Gunner MFD sight pad, or slewing
    /// with IJKL. Pressing F arms/safes the turret burst and B cycles the burst timing window.
    /// </summary>
    public partial class TurnBattle
    {
        // ---------- tuning constants ----------

        /// <summary>Keyboard turret slew rates (degrees per second).</summary>
        const float GunnerAzDps = 82f, GunnerElDps = 62f;
        /// <summary>Vertical elevation limits of the bomber's dorsal + ventral defensive turrets (degrees).</summary>
        const float GunnerElMinDeg = -80f, GunnerElMaxDeg = 85f;
        /// <summary>Screen-space pick radius (px at 1x scale) for grabbing the 3D turret crosshair orb.</summary>
        const float GunnerPickPx = 56f;

        static readonly (string label, double a, double b)[] GunnerBursts =
        {
            ("FULL",  0.0, 3.0),
            ("EARLY", 0.0, 1.5),
            ("MID",   0.8, 2.2),
            ("LATE",  1.5, 3.0),
        };

        static readonly Color GunnerBubbleCol = new Color(1.00f, 0.72f, 0.22f, 0.44f);
        static readonly Color GunnerMeridianCol = new Color(1.00f, 0.72f, 0.22f, 0.20f);
        static readonly Color GunnerAimSafeCol = new Color(0.35f, 0.92f, 1.00f, 0.95f);
        static readonly Color GunnerAimHotCol = new Color(1.00f, 0.54f, 0.16f, 0.98f);
        static readonly Color GunnerAimOnTargetCol = new Color(1.00f, 0.92f, 0.24f, 1.00f);
        static readonly Color GunnerAimHitCol = new Color(0.36f, 1.00f, 0.44f, 1.00f);

        // ---------- state ----------

        Transform gunnerTip;
        Material gunnerTipMat;
        bool dragGunner3D, dragGunnerPad;
        Rect gunnerPadRect;
        int gunnerBurstIdx;

        // 4-Engine Bomber Throttle Quadrant state (ENG 1 Outer-L, ENG 2 Inner-L, ENG 3 Inner-R, ENG 4 Outer-R)
        readonly Rect[] bomberEngRects = new Rect[4];
        Rect bomberQuadRect;
        int dragBomberEng = -1;
        FlightModel bomberEngOwner;
        readonly double[] bomberEngSaved = { 0.82, 0.82, 0.82, 0.82 };

        /// <summary>True when aircraft index i (default: the plane you currently control) uses manual short-range bomber gunners.</summary>
        bool IsManualBomber(int i = 0) =>
            battle != null && i >= 0 && i < battle.Count && battle.combat[i].manualTurret;

        /// <summary>Short defensive turret range in feet for aircraft 0 (1,100 ft by default).</summary>
        double GunnerRangeFt =>
            battle != null && battle.Count > 0 && battle.combat[0].turretRangeFt > 0
                ? battle.combat[0].turretRangeFt
                : CombatNumbers.ShortGunnerRangeFt;

        /// <summary>Short defensive turret range in Unity metres (~335.3 m).</summary>
        float GunnerRangeM => (float)(GunnerRangeFt * 0.3048);

        /// <summary>Normalized world-frame aim vector for the manual turret (defaults straight astern if unset).</summary>
        Vec3d GunnerAimDir =>
            plan.gunnerAim.Length > 1e-4
                ? plan.gunnerAim.Normalized
                : (battle != null && battle.Count > 0 ? -battle.planes[0].Forward : new Vec3d(0, -1, 0));

        /// <summary>Mid-burst time (s) used to anchor the 3D short-range defense bubble and 2D sight bearings.</summary>
        double GunnerMidTimeSec
        {
            get
            {
                double a = Math.Max(0, plan.gunnerStart);
                double b = plan.gunnerEnd > a ? Math.Min(turnSec, plan.gunnerEnd) : turnSec;
                return 0.5 * (a + b);
            }
        }

        /// <summary>World position (Unity m) of the bomber at the middle of the selected gunner burst window.</summary>
        Vector3 GunnerOriginPos
        {
            get
            {
                if (preview != null && preview.frames != null && preview.frames.Length > 0 && preview.frames[0] != null && preview.FrameCount > 1)
                {
                    int fi = Mathf.Clamp(Mathf.RoundToInt((float)(GunnerMidTimeSec / preview.dt)), 0, preview.FrameCount - 1);
                    return UnityFrame.Pos(preview.frames[0][fi].pos);
                }
                return PlayerPos;
            }
        }

        /// <summary>World position (Unity m) of the draggable 3D turret aiming orb at the edge of the 1,100 ft bubble.</summary>
        Vector3 GunnerTipPos => GunnerOriginPos + UnityFrame.Dir(GunnerAimDir) * GunnerRangeM;

        /// <summary>True when firing along the player's manually aimed direction hits any enemy in the gun preview.</summary>
        bool GunnerOnTarget =>
            IsManualBomber(0) && gunPreview != null && gunPreview.hits.Any(h => h.shooter == 0 && h.target != 0);

        /// <summary>True when the armed turret burst is currently predicted to hit an enemy.</summary>
        bool GunnerWillHit =>
            IsManualBomber(0) && plan.gunnerFire && preview != null && preview.hits.Any(h => h.shooter == 0 && h.target != 0);

        // ---------- lifecycle ----------

        void EnsureGunnerTip()
        {
            if (gunnerTip != null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "GunnerAimReticle";
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            gunnerTipMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            gunnerTipMat.color = GunnerAimSafeCol;
            r.sharedMaterial = gunnerTipMat;
            gunnerTip = go.transform;
            gunnerTip.gameObject.SetActive(false);
        }

        /// <summary>Called at the start of planning (or after switching planes) to ready the manual turret and 4-engine throttle state.</summary>
        void InitGunnerPlan()
        {
            dragGunner3D = false;
            dragGunnerPad = false;
            dragBomberEng = -1;
            if (!IsManualBomber(0))
            {
                plan.gunnerFire = false;
                plan.hasEngines = false;
                if (gunnerTip != null) gunnerTip.gameObject.SetActive(false);
                return;
            }
            EnsureGunnerTip();
            // Clear fighter nose-gun bursts; the defensive bomber fires only via its manual turrets.
            plan.burstStart = 0;
            plan.burstEnd = 0;
            plan.gunnerFire = false;
            gunnerBurstIdx = 0;
            plan.gunnerStart = 0;
            plan.gunnerEnd = turnSec;
            // On the very first turn, park the turret astern (6 o'clock tail watch) — never auto-locked onto a bandit.
            if (plan.gunnerAim.Length < 0.1)
                plan.gunnerAim = -battle.planes[0].Forward;
            else
                plan.gunnerAim = plan.gunnerAim.Normalized;

            // Carry forward the player's 4 independent engine levers across turns for this bomber
            var m = battle.planes[0];
            if (bomberEngOwner != m)
            {
                bomberEngOwner = m;
                bomberEngSaved[0] = m.eng1;
                bomberEngSaved[1] = m.eng2;
                bomberEngSaved[2] = m.eng3;
                bomberEngSaved[3] = m.eng4;
            }
            plan.hasEngines = true;
            plan.eng1 = bomberEngSaved[0];
            plan.eng2 = bomberEngSaved[1];
            plan.eng3 = bomberEngSaved[2];
            plan.eng4 = bomberEngSaved[3];
            plan.throttle = 0.25 * (plan.eng1 + plan.eng2 + plan.eng3 + plan.eng4);
        }

        void HideGunnerTip()
        {
            if (gunnerTip != null) gunnerTip.gameObject.SetActive(false);
        }

        // ---------- reference frame (heading-relative azimuth & elevation) ----------

        /// <summary>
        /// Horizontal basis aligned with the bomber's flight heading at mid-burst so 0° azimuth is always dead ahead
        /// (12 o'clock), +90° is starboard (3 o'clock), -90° is port (9 o'clock), and ±180° is dead astern (6 o'clock).
        /// </summary>
        void GunnerBasis(out Vec3d fwdH, out Vec3d rightH)
        {
            Vec3d fwd = battle.planes[0].Forward;
            if (preview != null && preview.frames != null && preview.frames[0] != null && preview.FrameCount > 1)
            {
                int fi = Mathf.Clamp(Mathf.RoundToInt((float)(GunnerMidTimeSec / preview.dt)), 0, preview.FrameCount - 1);
                var v = preview.frames[0][fi].vel;
                if (v.Length > 1e-3) fwd = v.Normalized;
            }
            fwdH = new Vec3d(fwd.x, fwd.y, 0);
            fwdH = fwdH.Length > 1e-4 ? fwdH.Normalized : new Vec3d(0, 1, 0);
            // Flight-core frame is x east, y north, z up: starboard right is (fwdH.y, -fwdH.x, 0)
            rightH = new Vec3d(fwdH.y, -fwdH.x, 0);
        }

        void DirToRelAzEl(Vec3d dir, out float azDeg, out float elDeg)
        {
            GunnerBasis(out var fwdH, out var rightH);
            Vec3d d = dir.Length > 1e-6 ? dir.Normalized : -fwdH;
            double f = Vec3d.Dot(d, fwdH);
            double r = Vec3d.Dot(d, rightH);
            azDeg = (float)(Math.Atan2(r, f) * 180.0 / Math.PI);
            elDeg = (float)(Math.Asin(Math.Max(-1.0, Math.Min(1.0, d.z))) * 180.0 / Math.PI);
        }

        void SetGunnerRelAzEl(float azDeg, float elDeg)
        {
            while (azDeg > 180f) azDeg -= 360f;
            while (azDeg < -180f) azDeg += 360f;
            elDeg = Mathf.Clamp(elDeg, GunnerElMinDeg, GunnerElMaxDeg);
            GunnerBasis(out var fwdH, out var rightH);
            double az = azDeg * Math.PI / 180.0;
            double el = elDeg * Math.PI / 180.0;
            double cEl = Math.Cos(el);
            plan.gunnerAim = (fwdH * (Math.Cos(az) * cEl) + rightH * (Math.Sin(az) * cEl) + new Vec3d(0, 0, Math.Sin(el))).Normalized;
            dirty = true;
        }

        // ---------- pointer & keyboard input ----------

        bool NearGunnerTip(Vector2 screen)
        {
            if (!IsManualBomber(0) || view == null || SightViewOn) return false;
            Vector3 s = view.Cam.WorldToScreenPoint(GunnerTipPos);
            float reach = (Touchscreen.current != null ? 84f : GunnerPickPx) * Mathf.Max(1f, guiScale);
            return s.z > 0 && Vector2.Distance(screen, s) < reach;
        }

        /// <summary>Returns true if pointer press landed on the 2D Gunner MFD sight pad.</summary>
        bool PressGunnerPad(Vector2 gui)
        {
            if (!IsManualBomber(0) || gunnerPadRect.width <= 0 || !gunnerPadRect.Contains(gui)) return false;
            dragGunnerPad = true;
            DragGunnerPad(gui);
            return true;
        }

        /// <summary>Returns true if pointer press grabbed the 3D turret crosshair orb in the sky.</summary>
        bool PressGunner3D(Vector2 screen)
        {
            if (!NearGunnerTip(screen)) return false;
            dragGunner3D = true;
            DragGunner3D(screen);
            return true;
        }

        void DragGunnerPad(Vector2 gui)
        {
            if (gunnerPadRect.width <= 1f || gunnerPadRect.height <= 1f) return;
            float u = Mathf.Clamp01((gui.x - gunnerPadRect.x) / gunnerPadRect.width);
            float v = Mathf.Clamp01((gui.y - gunnerPadRect.y) / gunnerPadRect.height);
            float az = Mathf.Lerp(-180f, 180f, u);
            float el = Mathf.Lerp(GunnerElMaxDeg, GunnerElMinDeg, v);
            SetGunnerRelAzEl(az, el);
        }

        void DragGunner3D(Vector2 screen)
        {
            if (view == null) return;
            Ray ray = view.Cam.ScreenPointToRay(screen);
            Vector3 c = GunnerOriginPos;
            float rad = GunnerRangeM;
            Vector3 oc = ray.origin - c;
            float b = Vector3.Dot(oc, ray.direction);
            float q = oc.sqrMagnitude - rad * rad;
            float disc = b * b - q;
            Vector3 point;
            if (disc >= 0f)
            {
                float s = Mathf.Sqrt(disc);
                Vector3 p1 = ray.GetPoint(-b - s);
                Vector3 p2 = ray.GetPoint(-b + s);
                Vector3 cur = GunnerTipPos;
                point = (p1 - cur).sqrMagnitude < (p2 - cur).sqrMagnitude ? p1 : p2;
            }
            else point = ray.GetPoint(-b);

            Vector3 dirU = (point - c).normalized;
            if (dirU.sqrMagnitude < 1e-5f) return;
            Vec3d d = UnityFrame.Dir(dirU);
            DirToRelAzEl(d, out float az, out float el);
            SetGunnerRelAzEl(az, el);
        }

        void ReleaseGunnerDrag()
        {
            dragGunner3D = false;
            dragGunnerPad = false;
            dragBomberEng = -1;
        }

        /// <summary>Keyboard manual turret aiming: IJKL slew, F toggle fire, B cycle burst window.</summary>
        void HandleGunnerKeys(Keyboard kb, Gamepad pad, float dt)
        {
            if (!IsManualBomber(0)) return;
            bool Pressed(Key k) => kb != null && kb[k].wasPressedThisFrame;

            float dAz = 0f, dEl = 0f;
            if (kb != null)
            {
                if (kb.jKey.isPressed) dAz -= 1f;
                if (kb.lKey.isPressed) dAz += 1f;
                if (kb.iKey.isPressed) dEl += 1f;
                if (kb.kKey.isPressed) dEl -= 1f;
            }
            if (Mathf.Abs(dAz) > 0.01f || Mathf.Abs(dEl) > 0.01f)
            {
                DirToRelAzEl(GunnerAimDir, out float az, out float el);
                SetGunnerRelAzEl(az + dAz * GunnerAzDps * dt, el + dEl * GunnerElDps * dt);
            }

            if (Pressed(Key.F) || (pad != null && pad.rightShoulder.wasPressedThisFrame))
            {
                ToggleGunnerFire();
            }
            if (Pressed(Key.B) || (pad != null && pad.buttonWest.wasPressedThisFrame))
            {
                CycleGunnerBurst();
            }
        }

        void ToggleGunnerFire()
        {
            if (!IsManualBomber(0)) return;
            if (battle.ammo[0] <= 0) { plan.gunnerFire = false; Notice("Turret ammunition exhausted."); return; }
            plan.gunnerFire = !plan.gunnerFire;
            if (plan.gunnerFire && plan.gunnerEnd <= plan.gunnerStart)
            {
                var p = GunnerBursts[gunnerBurstIdx];
                plan.gunnerStart = Math.Min(p.a, turnSec);
                plan.gunnerEnd = Math.Min(p.b, turnSec);
            }
            dirty = true;
        }

        void SetGunnerBurst(int idx)
        {
            gunnerBurstIdx = ((idx % GunnerBursts.Length) + GunnerBursts.Length) % GunnerBursts.Length;
            var p = GunnerBursts[gunnerBurstIdx];
            plan.gunnerStart = Math.Min(p.a, turnSec);
            plan.gunnerEnd = Math.Min(p.b, turnSec);
            if (battle.ammo[0] > 0) plan.gunnerFire = true;
            dirty = true;
        }

        void CycleGunnerBurst() => SetGunnerBurst(gunnerBurstIdx + 1);

        // ---------- 3D short-range defense bubble & manual turret reticle ----------

        /// <summary>Draws the 1,100 ft short-range firing sphere, manual aim beam, 3D reticle orb, and preview tracers.</summary>
        void DrawGunner3D()
        {
            if (!IsManualBomber(0) || SightViewOn)
            {
                HideGunnerTip();
                return;
            }
            EnsureGunnerTip();

            Vector3 origin = GunnerOriginPos;
            float rangeM = GunnerRangeM;
            Vector3 aimU = UnityFrame.Dir(GunnerAimDir);
            Vector3 tipAt = origin + aimU * rangeM;

            // 1. Short-range 1,100 ft spherical firing bubble (equator + two vertical meridians + half-range ring)
            const int Segs = 48;
            var eq = new List<Vector3>(Segs);
            var inner = new List<Vector3>(Segs);
            var merX = new List<Vector3>(Segs);
            var merZ = new List<Vector3>(Segs);
            for (int k = 0; k < Segs; k++)
            {
                float a = 2f * Mathf.PI * k / Segs;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                eq.Add(origin + new Vector3(ca * rangeM, 0f, sa * rangeM));
                inner.Add(origin + new Vector3(ca * rangeM * 0.5f, 0f, sa * rangeM * 0.5f));
                merX.Add(origin + new Vector3(ca * rangeM, sa * rangeM, 0f));
                merZ.Add(origin + new Vector3(0f, sa * rangeM, ca * rangeM));
            }
            lines.Strip(eq, 0.7f, GunnerBubbleCol, true);
            lines.Strip(inner, 0.35f, new Color(GunnerBubbleCol.r, GunnerBubbleCol.g, GunnerBubbleCol.b, 0.16f), true);
            lines.Strip(merX, 0.4f, GunnerMeridianCol, true);
            lines.Strip(merZ, 0.4f, GunnerMeridianCol, true);

            // Highlight any bandit predicted to breach the 1,100 ft bubble during this turn
            if (preview != null && preview.frames != null && preview.FrameCount > 1)
            {
                for (int i = 1; i < battle.Count; i++)
                {
                    if (battle.side[i] == battle.side[0] || battle.Out(i) || HiddenFromMe(i)) continue;
                    double minFt = ClosestBanditDistFt(i, out Vec3d atFoeFt, out Vec3d atMeFt);
                    if (minFt <= GunnerRangeFt)
                    {
                        Vector3 foeW = UnityFrame.Pos(atFoeFt);
                        Vector3 meW = UnityFrame.Pos(atMeFt);
                        lines.Line(meW, foeW, 0.4f, new Color(1f, 0.28f, 0.22f, 0.45f));
                    }
                }
            }

            // 2. Manual turret aim beam & 3D draggable crosshair orb
            Color beamCol = GunnerWillHit ? GunnerAimHitCol
                          : GunnerOnTarget ? GunnerAimOnTargetCol
                          : plan.gunnerFire ? GunnerAimHotCol
                          : GunnerAimSafeCol;

            lines.Line(origin, tipAt, plan.gunnerFire ? 1.35f : 0.9f, beamCol);
            Vector3 right = view != null ? view.Cam.transform.right : Vector3.right;
            Vector3 up = view != null ? view.Cam.transform.up : Vector3.up;
            float ringRad = Mathf.Max(6f, W(tipAt) * 20f);
            var crossRing = new List<Vector3>(24);
            for (int k = 0; k < 24; k++)
            {
                float a = 2f * Mathf.PI * k / 24;
                crossRing.Add(tipAt + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * ringRad);
            }
            lines.Strip(crossRing, 0.9f, beamCol, true);
            lines.Line(tipAt + right * ringRad * 0.65f, tipAt + right * ringRad * 1.65f, 0.85f, beamCol);
            lines.Line(tipAt - right * ringRad * 0.65f, tipAt - right * ringRad * 1.65f, 0.85f, beamCol);
            lines.Line(tipAt + up * ringRad * 0.65f, tipAt + up * ringRad * 1.65f, 0.85f, beamCol);
            lines.Line(tipAt - up * ringRad * 0.65f, tipAt - up * ringRad * 1.65f, 0.85f, beamCol);

            gunnerTip.gameObject.SetActive(true);
            gunnerTip.position = tipAt;
            gunnerTip.localScale = Vector3.one * Mathf.Max(3.5f, W(tipAt) * 10f);
            gunnerTipMat.color = beamCol;

            // 3. Faint aiming tracer preview along the player's manually aimed vector even before pulling the trigger
            if (!plan.gunnerFire && gunPreview != null)
            {
                foreach (var tr in gunPreview.traces)
                {
                    if (tr.owner != 0 || tr.missile) continue;
                    Color tc = OutcomeColor(tr, myTracer);
                    tc.a *= tr.hit ? 0.85f : 0.36f;
                    DrawPreviewTrace(tr, tc, tr.hit ? 0.55f : 0.32f, tc.a * 0.25f);
                }
            }
        }

        /// <summary>Closest slant range (ft) between aircraft 0 and enemy i across the planned 3 s turn.</summary>
        double ClosestBanditDistFt(int i, out Vec3d foeAt, out Vec3d meAt)
        {
            foeAt = battle.planes[i].state.pos;
            meAt = battle.planes[0].state.pos;
            double best = (foeAt - meAt).Length;
            if (preview == null || preview.frames == null || i >= preview.frames.Length || preview.frames[i] == null) return best;
            var fMe = preview.frames[0];
            var fFoe = preview.frames[i];
            int len = Math.Min(fMe.Length, fFoe.Length);
            for (int k = 0; k < len; k++)
            {
                double d = (fFoe[k].pos - fMe[k].pos).Length;
                if (d < best) { best = d; foeAt = fFoe[k].pos; meAt = fMe[k].pos; }
            }
            return best;
        }

        // ---------- 2D Bomber Gunner MFD Sight Pad (replaces fighter funnel MFD for manual bombers) ----------

        /// <summary>
        /// Draws the Manual Defensive Gunner MFD inside the bottom-right weapon MFD bezel:
        /// - Interactive 2D Azimuth x Elevation sight pad with live enemy crossing vectors (red inside 1,100 ft)
        /// - Direct mouse drag to slew turrets manually, plus FIRE GUNNERS (F) toggle and burst timing pills.
        /// </summary>
        void DrawGunnerMfd(Rect r)
        {
            if (mfdText == null)
            {
                mfdText = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0) };
                mfdSmall = new GUIStyle(mfdText) { fontSize = 10, fontStyle = FontStyle.Normal };
            }
            EnsureChessStyles();
            guiRects.Add(r);

            // Outer olive-brass bezel matching GunMfd
            Fill(r, MfdBezelEdge);
            Fill(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), MfdBezel);
            float rim = Mathf.Clamp(r.height * 0.06f, 10f, 16f);
            Rect glass = new Rect(r.x + rim, r.y + rim, r.width - 2 * rim, r.height - 2 * rim);
            Fill(new Rect(glass.x - 2, glass.y - 2, glass.width + 4, glass.height + 4), MfdOsbDark);
            Fill(glass, new Color(0.03f, 0.05f, 0.03f, 0.98f));

            // Closest bandit slant range across this turn
            double closestFt = double.PositiveInfinity;
            for (int i = 1; i < battle.Count; i++)
            {
                if (battle.side[i] == battle.side[0] || battle.Out(i) || HiddenFromMe(i)) continue;
                double d = ClosestBanditDistFt(i, out _, out _);
                if (d < closestFt) closestFt = d;
            }
            bool anyInRange = closestFt <= GunnerRangeFt;
            bool onTarget = GunnerOnTarget;
            bool willHit = GunnerWillHit;

            // Header bar
            var hdr = Derive(mfdText, "gunHdr"); hdr.fontSize = 12; hdr.alignment = TextAnchor.MiddleLeft;
            hdr.normal.textColor = ChessGold;
            GUI.Label(new Rect(glass.x + 8, glass.y + 4, glass.width * 0.62f, 18), $"MANUAL GUNNERS · {GunnerRangeFt:N0} FT", hdr);

            var badge = Derive(mfdText, "gunBadge"); badge.fontSize = 11; badge.alignment = TextAnchor.MiddleRight;
            string statusTxt = willHit ? "HITS LOCKED!"
                             : onTarget ? "AIM ON TARGET"
                             : anyInRange ? "BANDIT IN RANGE"
                             : "OUT OF RANGE";
            badge.normal.textColor = willHit ? ChessGreen : onTarget ? ChessGold : anyInRange ? ChessRed : MfdDim;
            GUI.Label(new Rect(glass.x + glass.width * 0.52f, glass.y + 4, glass.width * 0.48f - 8, 18), statusTxt, badge);

            // Interactive Azimuth (-180..+180) x Elevation (+85..-80) Turret Sight Pad
            float padTop = glass.y + 24f;
            float ctrlH = 56f;
            float padH = Mathf.Max(82f, glass.height - 24f - ctrlH - 20f);
            gunnerPadRect = new Rect(glass.x + 8f, padTop, glass.width - 16f, padH);
            Fill(gunnerPadRect, new Color(0.04f, 0.09f, 0.05f, 1f));
            Color gridCol = new Color(0.35f, 0.72f, 0.42f, 0.25f);
            Color axisCol = new Color(0.45f, 0.90f, 0.52f, 0.48f);

            // Azimuth vertical gridlines (-180, -90, 0, +90, +180) & horizon elevation line (0°)
            for (int k = 1; k <= 3; k++)
            {
                float gx = gunnerPadRect.x + gunnerPadRect.width * (k / 4f);
                Fill(new Rect(gx, gunnerPadRect.y, 1f, gunnerPadRect.height), k == 2 ? axisCol : gridCol);
            }
            float horizY = Mathf.Lerp(gunnerPadRect.y, gunnerPadRect.yMax, GunnerElMaxDeg / (GunnerElMaxDeg - GunnerElMinDeg));
            Fill(new Rect(gunnerPadRect.x, horizY, gunnerPadRect.width, 1f), axisCol);
            // Outer border
            Fill(new Rect(gunnerPadRect.x, gunnerPadRect.y, gunnerPadRect.width, 1f), axisCol);
            Fill(new Rect(gunnerPadRect.x, gunnerPadRect.yMax - 1f, gunnerPadRect.width, 1f), axisCol);
            Fill(new Rect(gunnerPadRect.x, gunnerPadRect.y, 1f, gunnerPadRect.height), axisCol);
            Fill(new Rect(gunnerPadRect.xMax - 1f, gunnerPadRect.y, 1f, gunnerPadRect.height), axisCol);

            // Cardinal bearing captions inside pad
            var axisLbl = Derive(mfdSmall, "gunAxis"); axisLbl.fontSize = 9; axisLbl.alignment = TextAnchor.UpperCenter;
            axisLbl.normal.textColor = new Color(0.65f, 0.85f, 0.65f, 0.72f);
            GUI.Label(new Rect(gunnerPadRect.x + 2, gunnerPadRect.y + 2, 34, 14), "TAIL", axisLbl);
            GUI.Label(new Rect(gunnerPadRect.x + gunnerPadRect.width * 0.25f - 18, gunnerPadRect.y + 2, 36, 14), "PORT", axisLbl);
            GUI.Label(new Rect(gunnerPadRect.x + gunnerPadRect.width * 0.50f - 18, gunnerPadRect.y + 2, 36, 14), "NOSE", axisLbl);
            GUI.Label(new Rect(gunnerPadRect.x + gunnerPadRect.width * 0.75f - 18, gunnerPadRect.y + 2, 36, 14), "STBD", axisLbl);
            GUI.Label(new Rect(gunnerPadRect.xMax - 36, gunnerPadRect.y + 2, 34, 14), "TAIL", axisLbl);

            Vector2 AzElToPad(float azDeg, float elDeg)
            {
                float u = Mathf.InverseLerp(-180f, 180f, azDeg);
                float v = Mathf.InverseLerp(GunnerElMaxDeg, GunnerElMinDeg, elDeg);
                return new Vector2(gunnerPadRect.x + u * gunnerPadRect.width, gunnerPadRect.y + v * gunnerPadRect.height);
            }

            // Plot living bandits on the sight pad (hollow start -> bright mid-turn crossing dot; red if <= 1,100 ft!)
            Vec3d meStart = battle.planes[0].state.pos;
            int midFi = preview != null && preview.FrameCount > 1
                ? Mathf.Clamp(Mathf.RoundToInt((float)(GunnerMidTimeSec / preview.dt)), 0, preview.FrameCount - 1) : 0;
            Vec3d meMid = preview != null && preview.frames != null && preview.frames[0] != null ? preview.frames[0][midFi].pos : meStart;

            for (int i = 1; i < battle.Count; i++)
            {
                if (battle.side[i] == battle.side[0] || battle.Out(i) || HiddenFromMe(i)) continue;
                Vec3d los0 = battle.planes[i].state.pos - meStart;
                DirToRelAzEl(los0, out float az0, out float el0);
                Vector2 p0 = AzElToPad(az0, el0);

                Vec3d foeMid = preview != null && preview.frames != null && i < preview.frames.Length && preview.frames[i] != null
                    ? preview.frames[i][midFi].pos : battle.planes[i].state.pos;
                Vec3d losMid = foeMid - meMid;
                double minDist = ClosestBanditDistFt(i, out _, out _);
                bool inRng = minDist <= GunnerRangeFt;
                DirToRelAzEl(losMid, out float azM, out float elM);
                Vector2 pM = AzElToPad(azM, elM);

                Color dotCol = inRng ? ChessRed : new Color(0.95f, 0.56f, 0.30f, 0.55f);
                // Start-of-turn hollow tick
                Fill(new Rect(p0.x - 3f, p0.y - 3f, 6f, 6f), new Color(dotCol.r, dotCol.g, dotCol.b, 0.38f));
                // Mid-turn target pip (brighter & pulsing if in short range)
                float sz = inRng ? 8f : 6f;
                Fill(new Rect(pM.x - sz * 0.5f, pM.y - sz * 0.5f, sz, sz), dotCol);
                if (i == focus)
                {
                    Fill(new Rect(pM.x - sz * 0.5f - 2f, pM.y - sz * 0.5f - 2f, sz + 4f, 1.5f), ChessCream);
                    Fill(new Rect(pM.x - sz * 0.5f - 2f, pM.y + sz * 0.5f + 0.5f, sz + 4f, 1.5f), ChessCream);
                }
            }

            // Player's manual turret crosshair
            DirToRelAzEl(GunnerAimDir, out float curAz, out float curEl);
            Vector2 aimPt = AzElToPad(curAz, curEl);
            Color xCol = willHit ? GunnerAimHitCol : onTarget ? GunnerAimOnTargetCol : plan.gunnerFire ? GunnerAimHotCol : GunnerAimSafeCol;
            Fill(new Rect(aimPt.x - 11f, aimPt.y - 1f, 22f, 2f), xCol);
            Fill(new Rect(aimPt.x - 1f, aimPt.y - 11f, 2f, 22f), xCol);
            Fill(new Rect(aimPt.x - 5f, aimPt.y - 5f, 10f, 1.5f), xCol);
            Fill(new Rect(aimPt.x - 5f, aimPt.y + 3.5f, 10f, 1.5f), xCol);
            Fill(new Rect(aimPt.x - 5f, aimPt.y - 5f, 1.5f, 10f), xCol);
            Fill(new Rect(aimPt.x + 3.5f, aimPt.y - 5f, 1.5f, 10f), xCol);

            // Live bearing & range strip under the pad
            float infoY = gunnerPadRect.yMax + 3f;
            var infoSt = Derive(mfdSmall, "gunInfo"); infoSt.fontSize = 10; infoSt.alignment = TextAnchor.MiddleLeft;
            infoSt.normal.textColor = MfdGreen;
            string rngStr = double.IsInfinity(closestFt) ? "NO BANDIT" : $"NEAREST {closestFt:N0} FT";
            GUI.Label(new Rect(glass.x + 8f, infoY, glass.width - 16f, 15f),
                $"AZ {curAz:+0;-0;0}°  EL {curEl:+0;-0;0}°  ·  {rngStr}  ·  DRAG PAD / 3D ORB / IJKL", infoSt);

            // Bottom controls: FIRE GUNNERS (F) toggle + Burst window presets
            float btnY = infoY + 18f;
            float btnH = 26f;
            float fireW = Mathf.Min(136f, glass.width * 0.42f);
            bool was = GUI.enabled;
            GUI.enabled = was && !controlsLocked && battle.ammo[0] > 0;
            var fireStyle = plan.gunnerFire ? chessLockBtn : chessPillBtn;
            var fBtn = Derive(fireStyle, "gunFireBtn"); fBtn.fontSize = 12;
            if (GUI.Button(new Rect(glass.x + 8f, btnY, fireW, btnH), plan.gunnerFire ? "FIRING (F)" : "FIRE GUNS (F)", fBtn))
                ToggleGunnerFire();

            float remX = glass.x + 8f + fireW + 6f;
            float remW = glass.xMax - 8f - remX;
            float bw = (remW - 3f * 3f) / 4f;
            var bPill = Derive(chessPillBtn, "gunBurstPill"); bPill.fontSize = 10;
            var bOn = Derive(chessFlyBtn, "gunBurstOn"); bOn.fontSize = 10;
            for (int k = 0; k < GunnerBursts.Length; k++)
            {
                bool active = plan.gunnerFire && gunnerBurstIdx == k;
                if (GUI.Button(new Rect(remX + k * (bw + 3f), btnY, bw, btnH), GunnerBursts[k].label, active ? bOn : bPill))
                    SetGunnerBurst(k);
            }

            // Secondary hint row at bottom
            var subSt = Derive(mfdSmall, "gunSub"); subSt.fontSize = 10; subSt.alignment = TextAnchor.MiddleCenter;
            subSt.normal.textColor = new Color(0.84f, 0.88f, 0.74f, 0.85f);
            string burstDesc = plan.gunnerFire ? $"BURST {plan.gunnerStart:F1}–{plan.gunnerEnd:F1} s  ·  AMMO {battle.ammo[0]:F0} s"
                                               : $"GUNS SAFE  ·  WAIT UNTIL BANDIT CLOSES INSIDE {GunnerRangeFt:N0} FT";
            GUI.Label(new Rect(glass.x + 6f, btnY + btnH + 3f, glass.width - 12f, 15f), burstDesc, subSt);
            GUI.enabled = was;
        }

        // ---------- 4-Engine Bomber Throttle Quadrant (ENG 1 Outer-L .. ENG 4 Outer-R) ----------

        double GetBomberEngine(int k) => k == 0 ? plan.eng1 : k == 1 ? plan.eng2 : k == 2 ? plan.eng3 : plan.eng4;

        void SetBomberEngine(int k, double v)
        {
            v = Math.Max(0.0, Math.Min(1.0, v));
            plan.hasEngines = true;
            if (k == 0) plan.eng1 = v;
            else if (k == 1) plan.eng2 = v;
            else if (k == 2) plan.eng3 = v;
            else if (k == 3) plan.eng4 = v;
            bomberEngSaved[0] = plan.eng1;
            bomberEngSaved[1] = plan.eng2;
            bomberEngSaved[2] = plan.eng3;
            bomberEngSaved[3] = plan.eng4;
            plan.throttle = 0.25 * (plan.eng1 + plan.eng2 + plan.eng3 + plan.eng4);
            dirty = true;
        }

        void SetBomberEngines(double e1, double e2, double e3, double e4)
        {
            plan.hasEngines = true;
            plan.eng1 = Math.Max(0.0, Math.Min(1.0, e1));
            plan.eng2 = Math.Max(0.0, Math.Min(1.0, e2));
            plan.eng3 = Math.Max(0.0, Math.Min(1.0, e3));
            plan.eng4 = Math.Max(0.0, Math.Min(1.0, e4));
            bomberEngSaved[0] = plan.eng1;
            bomberEngSaved[1] = plan.eng2;
            bomberEngSaved[2] = plan.eng3;
            bomberEngSaved[3] = plan.eng4;
            plan.throttle = 0.25 * (plan.eng1 + plan.eng2 + plan.eng3 + plan.eng4);
            dirty = true;
        }

        /// <summary>Shift/Ctrl or gamepad triggers move all 4 bomber engine levers together while preserving their split.</summary>
        void NudgeBomberEngines(double delta)
        {
            SetBomberEngines(plan.eng1 + delta, plan.eng2 + delta, plan.eng3 + delta, plan.eng4 + delta);
        }

        /// <summary>Returns true if pointer press landed on one of the 4 bomber throttle lever tracks.</summary>
        bool PressBomberThrottle(Vector2 gui)
        {
            if (!IsManualBomber(0) || controlsLocked) return false;
            for (int k = 0; k < 4; k++)
            {
                if (bomberEngRects[k].width > 0f && bomberEngRects[k].Contains(gui))
                {
                    dragBomberEng = k;
                    DragBomberThrottle(gui);
                    return true;
                }
            }
            return false;
        }

        void DragBomberThrottle(Vector2 gui)
        {
            if (!IsManualBomber(0) || dragBomberEng < 0 || dragBomberEng > 3) { dragBomberEng = -1; return; }
            Rect r = bomberEngRects[dragBomberEng];
            if (r.height <= 4f) return;
            double v = Math.Max(0.0, Math.Min(1.0, 1.0 - (gui.y - r.y) / r.height));
            var kb = Keyboard.current;
            bool gang = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            if (gang) SetBomberEngines(v, v, v, v);
            else SetBomberEngine(dragBomberEng, v);
        }

        /// <summary>
        /// Draws the 4-lever WW2 bomber throttle quadrant in the bottom-left cockpit bay:
        /// ENG 1 (Outer L), ENG 2 (Inner L), ENG 3 (Inner R), ENG 4 (Outer R), live asymmetric yaw readout,
        /// and quick SYNC / L-YAW / R-YAW / IDLE / MAX preset pills.
        /// </summary>
        void DrawBomberThrottles()
        {
            if (mfdText == null)
            {
                mfdText = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0) };
                mfdSmall = new GUIStyle(mfdText) { fontSize = 10, fontStyle = FontStyle.Normal };
            }
            EnsureChessStyles();

            float sh = Screen.height / guiScale;
            float qW = Mathf.Clamp(ctl.pictures ? ctl.quadrant.xMax - CtlMargin : 310f, 286f, 356f);
            float qH = 216f;
            bomberQuadRect = new Rect(CtlMargin, sh - CtlBottom - qH, qW, qH);
            guiRects.Add(bomberQuadRect);

            // Outer olive-brass bezel matching the Gunner MFD on the right
            Fill(bomberQuadRect, MfdBezelEdge);
            Fill(new Rect(bomberQuadRect.x + 2, bomberQuadRect.y + 2, bomberQuadRect.width - 4, bomberQuadRect.height - 4), MfdBezel);
            Rect inner = new Rect(bomberQuadRect.x + 8, bomberQuadRect.y + 7, bomberQuadRect.width - 16, bomberQuadRect.height - 14);
            Fill(new Rect(inner.x - 1, inner.y - 1, inner.width + 2, inner.height + 2), MfdOsbDark);
            Fill(inner, new Color(0.06f, 0.07f, 0.05f, 0.96f));

            bool livePlayback = phase == Phase.Playing && player != null && player.Model != null;
            double e1 = livePlayback ? player.Model.eng1 : plan.eng1;
            double e2 = livePlayback ? player.Model.eng2 : plan.eng2;
            double e3 = livePlayback ? player.Model.eng3 : plan.eng3;
            double e4 = livePlayback ? player.Model.eng4 : plan.eng4;
            double avg = 0.25 * (e1 + e2 + e3 + e4);
            double asym = (e1 * 1.0 + e2 * 0.55) - (e3 * 0.55 + e4 * 1.0);

            // Header bar: title + average power
            var hdr = Derive(mfdText, "engHdr"); hdr.fontSize = 12; hdr.alignment = TextAnchor.MiddleLeft; hdr.normal.textColor = ChessGold;
            GUI.Label(new Rect(inner.x + 6, inner.y + 3, inner.width * 0.68f, 18), "4-ENGINE THROTTLES", hdr);
            var avgSt = Derive(mfdText, "engAvg"); avgSt.fontSize = 12; avgSt.alignment = TextAnchor.MiddleRight; avgSt.normal.textColor = ChessCream;
            GUI.Label(new Rect(inner.x + inner.width * 0.62f, inner.y + 3, inner.width * 0.38f - 6, 18), $"AVG {avg * 100:F0}%", avgSt);

            // Asymmetric thrust yaw strip
            var yawSt = Derive(mfdSmall, "engYaw"); yawSt.fontSize = 10; yawSt.alignment = TextAnchor.MiddleCenter;
            float yawDeg = (float)(asym * 10.0);
            string yawTxt = Math.Abs(asym) < 0.05 ? "SYMMETRIC THRUST  ·  SHIFT+DRAG ALL 4"
                          : asym > 0 ? $"ASYM YAW RIGHT  +{yawDeg:F0}°  (RIGHT ENGINES LOW)"
                                     : $"ASYM YAW LEFT  {yawDeg:F0}°  (LEFT ENGINES LOW)";
            yawSt.normal.textColor = Math.Abs(asym) < 0.05 ? MfdGreen : ChessGold;
            GUI.Label(new Rect(inner.x + 4, inner.y + 21, inner.width - 8, 15), yawTxt, yawSt);

            // 4 vertical throttle lever tracks (ENG 1 Outer-L, ENG 2 Inner-L, ENG 3 Inner-R, ENG 4 Outer-R)
            string[] engNames = { "ENG 1", "ENG 2", "ENG 3", "ENG 4" };
            string[] engPos = { "OUT L", "IN L", "IN R", "OUT R" };
            double[] vals = { e1, e2, e3, e4 };

            float colGap = 6f;
            float colW = (inner.width - 12f - 3f * colGap) / 4f;
            float trackTop = inner.y + 52f;
            float trackH = 98f;

            var pctSt = Derive(mfdSmall, "engPct"); pctSt.fontSize = 10; pctSt.alignment = TextAnchor.MiddleCenter; pctSt.fontStyle = FontStyle.Bold;
            var nameSt = Derive(mfdSmall, "engName"); nameSt.fontSize = 10; nameSt.alignment = TextAnchor.MiddleCenter; nameSt.normal.textColor = ChessCream;

            for (int k = 0; k < 4; k++)
            {
                float cx = inner.x + 6f + k * (colW + colGap);
                double val = Math.Max(0.0, Math.Min(1.0, vals[k]));
                Color barCol = val < 0.08 ? new Color(0.92f, 0.30f, 0.24f)
                             : val > 0.94 ? new Color(1.00f, 0.62f, 0.16f)
                             : new Color(0.38f, 0.88f, 0.46f);

                // % label above the slot
                pctSt.normal.textColor = barCol;
                GUI.Label(new Rect(cx, inner.y + 36f, colW, 15f), $"{val * 100:F0}%", pctSt);

                // Hit-test track rect (full column height for easy grabbing)
                bomberEngRects[k] = new Rect(cx, trackTop, colW, trackH);

                // Dark quadrant recess + vertical brass slot groove
                Rect well = new Rect(cx + 4f, trackTop, colW - 8f, trackH);
                Fill(well, new Color(0.03f, 0.04f, 0.03f, 0.98f));
                Fill(new Rect(well.x, well.y, well.width, 1f), SwEdge);
                Fill(new Rect(well.x, well.yMax - 1f, well.width, 1f), SwEdge);
                Fill(new Rect(well.x, well.y, 1f, well.height), SwEdge);
                Fill(new Rect(well.xMax - 1f, well.y, 1f, well.height), SwEdge);

                // Filled power column inside the well
                float fillH = (well.height - 4f) * (float)val;
                if (fillH > 1f)
                    Fill(new Rect(well.x + 3f, well.yMax - 2f - fillH, well.width - 6f, fillH), new Color(barCol.r, barCol.g, barCol.b, 0.48f));

                // Center slot rail + 25/50/75% brass ticks
                float midX = cx + colW * 0.5f;
                Fill(new Rect(midX - 2f, well.y + 4f, 4f, well.height - 8f), new Color(0.01f, 0.01f, 0.01f, 1f));
                for (int t = 1; t <= 3; t++)
                {
                    float ty = well.yMax - well.height * (t * 0.25f);
                    Fill(new Rect(well.x + 2f, ty, well.width - 4f, 1f), new Color(0.85f, 0.80f, 0.62f, 0.24f));
                }

                // Tactile horizontal T-handle lever knob (numbered 1..4)
                float knobY = Mathf.Lerp(well.yMax - 9f, well.y + 9f, (float)val);
                Rect knob = new Rect(cx + 1f, knobY - 7f, colW - 2f, 14f);
                Fill(knob, dragBomberEng == k ? ChessGold : new Color(0.84f, 0.78f, 0.60f, 1f));
                Fill(new Rect(knob.x + 2f, knob.y + 2f, knob.width - 4f, 3f), new Color(1f, 0.97f, 0.86f, 0.85f));
                Fill(new Rect(knob.x + 2f, knob.yMax - 4f, knob.width - 4f, 2f), new Color(0.18f, 0.14f, 0.08f, 0.9f));

                // Engine label below track
                GUI.Label(new Rect(cx, trackTop + trackH + 1f, colW, 14f), $"{engNames[k]}", nameSt);
                var posSt = Derive(mfdSmall, "engPos"); posSt.fontSize = 8; posSt.alignment = TextAnchor.MiddleCenter; posSt.normal.textColor = MfdDim;
                GUI.Label(new Rect(cx, trackTop + trackH + 13f, colW, 12f), engPos[k], posSt);
            }

            // Bottom quick-command pills: SYNC | L-YAW | R-YAW | IDLE | MAX
            bool was = GUI.enabled;
            GUI.enabled = was && !controlsLocked;
            float btnY = inner.yMax - 24f;
            float bw = (inner.width - 12f - 4f * 3f) / 5f;
            var pBtn = Derive(chessPillBtn, "engBtn"); pBtn.fontSize = 9;
            float bx = inner.x + 6f;
            if (GUI.Button(new Rect(bx, btnY, bw, 22f), "SYNC", pBtn)) SetBomberEngines(avg, avg, avg, avg); bx += bw + 3f;
            if (GUI.Button(new Rect(bx, btnY, bw, 22f), "L-YAW", pBtn)) SetBomberEngines(0.0, 0.2, 1.0, 1.0); bx += bw + 3f;
            if (GUI.Button(new Rect(bx, btnY, bw, 22f), "R-YAW", pBtn)) SetBomberEngines(1.0, 1.0, 0.2, 0.0); bx += bw + 3f;
            if (GUI.Button(new Rect(bx, btnY, bw, 22f), "IDLE", pBtn)) SetBomberEngines(0.0, 0.0, 0.0, 0.0); bx += bw + 3f;
            if (GUI.Button(new Rect(bx, btnY, bw, 22f), "MAX", pBtn)) SetBomberEngines(1.0, 1.0, 1.0, 1.0);
            GUI.enabled = was;
        }

        /// <summary>
        /// Drives the modded bomber's open-door waist gunners and swivel .50-cal guns toward the manual turret aim,
        /// and previews per-engine propeller RPMs live while dragging the 4 throttle levers during planning.
        /// </summary>
        void UpdateBomberCrewView()
        {
            if (!IsManualBomber(0) || player == null) return;
            var crew = player.GetComponent<BomberCrewView>();
            if (crew != null)
            {
                bool firingNow = phase == Phase.Playing && plan.FiresGunner(playT);
                crew.SetAim(UnityFrame.Dir(GunnerAimDir), firingNow);
            }
            // Live prop RPM preview during planning: pull ENG 4 back and immediately watch propeller #4 slow down!
            if (phase == Phase.Planning && player.Model != null && plan.hasEngines)
            {
                player.Model.eng1 = plan.eng1;
                player.Model.eng2 = plan.eng2;
                player.Model.eng3 = plan.eng3;
                player.Model.eng4 = plan.eng4;
                player.Model.throttle = plan.throttle;
            }
        }
    }
}
