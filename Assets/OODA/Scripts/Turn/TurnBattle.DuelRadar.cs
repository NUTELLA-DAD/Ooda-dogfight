using System;
using Ooda.Flight;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The Cloud Duel's radar on screen (the rules are Turn/Core Radar, the duel's part, and Battle.dopplerRadar). Every
    /// plane has a Doppler radar, two radar missiles, chaff and a HARM; the jets' radar page, the J key and the SPIKE and
    /// LOCK warnings work as in the other modes (TurnBattle.Radar.cs). What the duel adds:
    ///
    /// Shift+J switches your radar on or off; it stays where you leave it. Off, it sees and locks nothing and your radar
    /// missile in the air goes dumb, but a HARM riding it in loses you a second later. K arms this turn's HARM: it goes the
    /// first moment an enemy radar that is on is within 30 degrees of your nose and 45,000 ft.
    ///
    /// The notch meter (the gamified counter): while a radar tracks you or a radar missile guides on you, a meter under the
    /// middle of the screen shows how square you fly across the threat's line of sight, from NOTCH (dead across, where
    /// a Doppler radar sees no closing speed) to NOSE / TAIL ON, with the notch band green, and under it how long you
    /// have held the notch against the second it takes to vanish from it. It fills, then flashes NOTCHED. While the turn
    /// plays it follows the playout frame by frame.
    ///
    /// The sweep: every enemy radar that is switched on shows as a quick green line sweeping back and forth across its
    /// 60 degree cone from the plane's nose, with a short fading trail, so you see who is radiating and where it looks.
    ///
    /// The radar's targets on the HUD (your radar on): a hollow green square on each enemy it sees; corner brackets and the
    /// track time on the one it tracks; dashed and flashing NOTCHING while that one beams it and is fading; a solid green
    /// diamond on a lock, with SHOOT inside the missile's reach (Radar.ShotMaxFt) or OUT OF RANGE beyond it, and the range.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>Your radar is switched off (Shift+J), from turn to turn.</summary>
        bool duelRadarOff;

        void ToggleDuelRadar()
        {
            duelRadarOff = !duelRadarOff;
            plan.radarOff = duelRadarOff;
            Notice(duelRadarOff ? "Radar OFF: no track, no lock, and a HARM has nothing to follow. Shift+J to switch it on." : DuelSets && LiveSet != WeaponSet.Radar ? "Radar set to ON: it runs once the radar missiles are live (F5)." : "Radar ON: it tracks, and an enemy HARM can ride it in.");
            dirty = true;
        }

        void ArmHarm(bool on)
        {
            if (battle == null || !battle.dopplerRadar) return;
            if (on && battle.harms[0] <= 0) { Notice("No HARM left."); on = false; }
            plan.harm = on;
            if (on) Notice(battle.HarmTarget(0) >= 0 ? "HARM armed: it goes at once, riding their radar in." : "HARM armed: it goes when an enemy radar that is on comes within 30 degrees of your nose (45,000 ft).");
            dirty = true;
        }

        /// <summary>The duel's radar words for the weapons line: on or off, radar missiles, chaff, the HARM.</summary>
        string DuelRadarWords()
        {
            string s = DuelSets && LiveSet != WeaponSet.Radar ? "   ·   RDR DARK (radar missiles not live)" : duelRadarOff ? "   ·   RDR OFF" : battle.Locked(0) ? "   ·   RDR LOCK" : battle.radarTrack[0] >= 0 ? $"   ·   RDR TRK {battle.trackSec[0]:F1}" : "   ·   RDR ON";
            s += $"   ·   FOX3 {battle.radarMissiles[0]}{(plan.radarMissile ? " ARMED" : "")}";
            s += $"   ·   CHF {battle.chaff[0]}";
            s += $"   ·   HARM {battle.harms[0]}{(plan.harm ? " ARMED" : "")}";
            return s;
        }

        /// <summary>The top warning when a HARM rides your radar in; true when it showed.</summary>
        bool DuelHarmWarning(float sw, float y, GUIStyle w, bool blink)
        {
            if (!battle.dopplerRadar) return false;
            double nearest = double.PositiveInfinity;
            foreach (var b in battle.bullets)
                if (b is Missile ms && ms.arm && ms.target == 0 && ms.Tracking) nearest = Math.Min(nearest, (ms.pos - battle.planes[0].state.pos).Length);
            if (double.IsInfinity(nearest)) return false;
            w.normal.textColor = duelRadarOff ? notchColor : blink ? radarWarnColor : spikeColor;
            GUI.Label(new Rect(sw / 2 - 420, y, 840, 28), duelRadarOff
                ? $"HARM  {nearest:N0} ft:  your radar is off, it loses you in {Radar.HarmMemorySec:F0} s"
                : $"HARM  {nearest:N0} ft:  it rides your radar in.  SHIFT+J: RADAR OFF", w);
            return true;
        }

        /// <summary>
        /// The threat the notch meter is measured against now: the nearest radar missile guiding on you, else an enemy radar
        /// tracking you. Its position, whether it is a missile, and how long you have held the notch against it (s).
        /// </summary>
        bool NotchThreat(out Vec3d threat, out bool missile, out double held, out Vec3d myPos, out Vec3d myVel)
        {
            threat = myPos = myVel = default; missile = false; held = 0;
            if (phase == Phase.Playing && last != null && last.frames.Length > 0 && last.frames[0] != null && last.frames[0].Length > 0)
            {
                // the playout: from the recording, frame by frame
                var mine = last.frames[0];
                int now = Mathf.Clamp(Mathf.RoundToInt(playT / (float)last.dt), 0, mine.Length - 1);
                myPos = mine[now].pos; myVel = mine[now].vel;
                Trace mt = null; double best = double.PositiveInfinity;
                foreach (var tr in last.traces)
                {
                    if (!tr.missile || !tr.radar || tr.arm || tr.owner < 0 || tr.owner >= battle.Count || battle.side[tr.owner] == battle.side[0]) continue;
                    var p = tr.At(now);
                    if (p == null) continue;
                    double d = (p.Value - myPos).Length;
                    if (d < best) { best = d; mt = tr; }
                }
                int radarJ = -1;
                var start = liveBase ?? battle;
                for (int j = 0; j < start.Count && mt == null; j++)
                    if (start.side[j] != start.side[0] && start.radarTrack[j] == 0 && j < last.frames.Length && last.frames[j] != null) radarJ = j;
                if (mt == null && radarJ < 0) return false;
                missile = mt != null;
                Vec3d me0 = myPos;   // (an out parameter can't be used inside a local function)
                Vec3d At(int f) => mt != null ? (mt.At(f) ?? me0) : last.frames[radarJ][Mathf.Min(f, last.frames[radarJ].Length - 1)].pos;
                threat = At(now);
                for (int f = now; f >= 0; f--)
                {
                    if (mt != null && mt.At(f) == null) break;
                    if (!Radar.Beaming(mine[f].vel, mine[f].pos - At(f))) break;
                    held += last.dt;
                }
                return true;
            }
            // planning: the battle as the last turn left it
            myPos = battle.planes[0].state.pos; myVel = battle.planes[0].state.vel;
            double near = double.PositiveInfinity;
            foreach (var b in battle.bullets)
                if (b is Missile ms && ms.radar && !ms.arm && ms.target == 0)
                {
                    double d = (ms.pos - myPos).Length;
                    if (d < near) { near = d; threat = ms.pos; held = ms.notchSec; missile = true; }
                }
            if (missile) return true;
            for (int j = 0; j < battle.Count; j++)
                if (battle.side[j] != battle.side[0] && !battle.Out(j) && battle.radarTrack[j] == 0) { threat = battle.planes[j].state.pos; held = battle.radarBeamSec[j]; return true; }
            return false;
        }

        void NotchMeterGui(float sw, float sh)
        {
            if (!cloudDuel || battle == null || !battle.dopplerRadar || briefing || replaying || small == null || battle.Out(0) || RangeViewOn) return;
            if (phase != Phase.Planning && phase != Phase.Playing) return;
            if (!NotchThreat(out Vec3d threat, out bool missile, out double held, out Vec3d myPos, out Vec3d myVel)) return;
            double off = Radar.OffBeamDeg(myVel, myPos - threat);   // 0 dead across its line of sight, 90 straight at or away
            bool inNotch = off < Radar.NotchBandDeg;
            bool notched = held >= Radar.NotchHoldSec - 1e-6;

            const float W = 300f, H = 12f;
            float x0 = sw / 2 - W / 2, y0 = sh * 0.58f;
            // On the lean screen it stands clear over the row of buttons above the bottom panel, in a thin outline like
            // the rest of the head-up display; elsewhere it keeps its dark plate.
            bool lean = HudControlsOn && hudPanel.height > 0;
            if (lean) { y0 = Mathf.Min(y0, hudPanel.y - HudActionH - 78f); HudFrame(new Rect(x0 - 12, y0 - 26, W + 24, 78)); }
            else Fill(new Rect(x0 - 12, y0 - 26, W + 24, 78), new Color(0.04f, 0.06f, 0.05f, 0.72f));
            var t = Kept(small, "Notch.Title", g => { g.fontSize = 13; g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.UpperCenter; g.wordWrap = false; });
            t.normal.textColor = missile ? radarWarnColor : spikeColor;
            Shadow(new Rect(x0, y0 - 24, W, 18), missile ? "RADAR MISSILE ON YOU: NOTCH IT" : "RADAR TRACKING YOU: NOTCH IT", t);
            // the angle: the notch band green at the left, nose or tail on at the right
            Fill(new Rect(x0, y0, W, H), new Color(0.35f, 0.18f, 0.16f, 0.85f));
            float band = (float)(Radar.NotchBandDeg / 90.0) * W;
            Fill(new Rect(x0, y0, band, H), new Color(notchColor.r, notchColor.g, notchColor.b, inNotch ? 0.95f : 0.5f));
            float mx = x0 + Mathf.Clamp01((float)(off / 90.0)) * W;
            Fill(new Rect(mx - 2, y0 - 4, 4, H + 8), Color.white);
            var lab = Kept(small, "Notch.Lab", g => { g.fontSize = 10; g.fontStyle = FontStyle.Bold; g.wordWrap = false; });
            lab.alignment = TextAnchor.UpperLeft; lab.normal.textColor = notchColor;
            Shadow(new Rect(x0, y0 + H + 1, 100, 14), "NOTCH", lab);
            lab.alignment = TextAnchor.UpperRight; lab.normal.textColor = ChessMuted;
            Shadow(new Rect(x0 + W - 140, y0 + H + 1, 140, 14), "NOSE / TAIL ON", lab);
            // the hold: fills over the second it takes to vanish
            float hy = y0 + H + 18;
            Fill(new Rect(x0, hy, W, 8), new Color(0.2f, 0.22f, 0.24f, 0.85f));
            Fill(new Rect(x0, hy, W * Mathf.Clamp01((float)(held / Radar.NotchHoldSec)), 8), notchColor);
            var s = Kept(small, "Notch.Hold", g => { g.fontSize = 13; g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.UpperCenter; g.wordWrap = false; });
            bool flash = Mathf.Repeat(Time.unscaledTime, 0.4f) < 0.25f;
            s.normal.textColor = notched ? (flash ? notchColor : Color.white) : inNotch ? notchColor : ChessCream;
            string words = notched ? (missile ? "NOTCHED! IT'S LOST YOU" : "NOTCHED! YOU'VE FADED FROM ITS RADAR")
                         : inNotch ? $"IN THE NOTCH  {held:F1} / {Radar.NotchHoldSec:F1} s  ·  HOLD IT"
                         : $"TURN {off - Radar.NotchBandDeg:F0}° MORE ACROSS IT  ·  SPACE: CHAFF{(missile ? "" : " (when it fires)")}";
            Shadow(new Rect(x0 - 40, hy + 9, W + 80, 18), words, s);
        }
    
        /// <summary>
        /// The sweep, while you plan: every SweepPeriodSec (real seconds; the one number to change) each radar that is on
        /// sends one full level turn of a green line round the plane, SweepPassSec long, drawn SweepLenM out with a fading
        /// trail behind it. Every plane on the other side it passes that the radar really sees (in its cone and reach, not
        /// beaming it: Radar.DopplerSees) lights up green for IllumSec, brighter the better the return; if that is you, the
        /// screen flashes too.
        /// </summary>
        const float SweepPeriodSec = 30f, SweepPassSec = 2.0f, SweepLenM = 2500f, IllumSec = 1.2f;
        static readonly Color SweepGreen = new Color(0.35f, 1f, 0.45f, 0.85f);
        static readonly Color RadarHudGreen = new Color(0.45f, 1f, 0.55f, 0.95f);
        float[] sweepPrevAng = new float[0], illumAt = new float[0], illumStrength = new float[0];
        float radarFlashAt = -10f, radarFlashStrength;

        /// <summary>Aircraft j's radar is on at the moment on screen: the playout's frame, else the battle.</summary>
        bool RadarOnNow(int j)
        {
            if (phase == Phase.Playing && last != null && j < last.frames.Length && last.frames[j] != null && last.frames[j].Length > 0)
                return last.frames[j][Mathf.Clamp(Mathf.RoundToInt(playT / (float)last.dt), 0, last.frames[j].Length - 1)].radarOn;
            return battle.RadarEmitting(j) && (j != 0 || !duelRadarOff) && battle.RadarSetLive(j);
        }

        /// <summary>
        /// How good a return an enemy radar at pos gets off you: 0 in the notch (beaming it: a Doppler radar sees nothing),
        /// rising to 1 flying straight at or away from it, and weaker with range (to nothing at its reach).
        /// </summary>
        static double ReturnStrength(Vec3d radarPos, double reachFt, Vec3d myPos, Vec3d myVel)
        {
            Vec3d r = myPos - radarPos;
            double range = r.Length;
            if (range > reachFt) return 0;
            double doppler = Math.Max(0, Math.Min(1, (Radar.OffBeamDeg(myVel, r) - Radar.NotchBandDeg) / (90 - Radar.NotchBandDeg)));
            return doppler * Math.Sqrt(Math.Max(0, 1 - range / reachFt));
        }

        /// <summary>Each frame while you plan, with the other world lines: the turning sweep from every radar that is on, and the planes it lights.</summary>
        void DrawRadarSweeps()
        {
            if (!cloudDuel || battle == null || !battle.dopplerRadar || replaying || (phase != Phase.Planning && phase != Phase.Thinking)) return;
            int n = Mathf.Min(views.Length, battle.Count);
            if (sweepPrevAng.Length != n)
            {
                sweepPrevAng = new float[n]; illumAt = new float[n]; illumStrength = new float[n];
                for (int q = 0; q < n; q++) { sweepPrevAng[q] = float.NaN; illumAt[q] = -10f; }
            }
            for (int j = 0; j < n; j++)
            {
                if (views[j] == null || !views[j].isActiveAndEnabled || views[j].Crashed || !RadarOnNow(j)) { sweepPrevAng[j] = float.NaN; continue; }
                float cycle = Mathf.Repeat(Time.time + j * 7.3f, SweepPeriodSec);
                if (cycle > SweepPassSec) { sweepPrevAng[j] = float.NaN; continue; }
                var t = views[j].transform;
                Vector3 fwd = t.forward; fwd.y = 0;
                if (fwd.sqrMagnitude < 1e-4f) continue;
                fwd.Normalize();
                float ang = cycle / SweepPassSec * 360f;   // clockwise from the nose, seen from above
                for (int k = 0; k < 14; k++)
                {
                    float a = ang - k * 4f;
                    if (a < 0) break;
                    Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * fwd;   // level, whatever the plane's bank or pitch
                    var c = SweepGreen; c.a *= Mathf.Pow(1f - k / 14f, 1.5f);
                    lines.Line(t.position + dir * 10f, t.position + dir * SweepLenM, Mathf.Max(0.3f, 1.3f - k * 0.08f), c);
                }
                // each plane on the other side the beam passes: lit if the radar really sees it
                float prev = sweepPrevAng[j];
                for (int i = 0; i < n; i++)
                {
                    if (i == j || battle.side[i] == battle.side[j] || battle.Out(i) || views[i] == null || float.IsNaN(prev)) continue;
                    Vector3 to = views[i].transform.position - t.position; to.y = 0;
                    float a = Mathf.Repeat(Vector3.SignedAngle(fwd, to, Vector3.up), 360f);
                    if (!(prev < a && ang >= a)) continue;
                    if (!Radar.DopplerSees(battle.planes[j].state.pos, battle.planes[j].Forward, battle.combat[j].radarRangeFt, battle.planes[i].state.pos, battle.planes[i].state.vel)) continue;
                    double s = ReturnStrength(battle.planes[j].state.pos, battle.combat[j].radarRangeFt, battle.planes[i].state.pos, battle.planes[i].state.vel);
                    illumAt[i] = Time.unscaledTime; illumStrength[i] = Mathf.Max(0.15f, (float)s);
                    if (i == 0) { radarFlashAt = Time.unscaledTime; radarFlashStrength = illumStrength[i]; }
                }
                sweepPrevAng[j] = ang;
            }
            // the lit planes: a green ring round each, fading
            for (int i = 0; i < n; i++)
            {
                float age = Time.unscaledTime - illumAt[i];
                if (age > IllumSec || views[i] == null || view == null) continue;
                Vector3 p = views[i].transform.position;
                Vector3 toCam = (view.transform.position - p).normalized;
                Vector3 r1 = Vector3.Cross(toCam, Vector3.up); if (r1.sqrMagnitude < 1e-4f) r1 = Vector3.right; r1.Normalize();
                Vector3 r2 = Vector3.Cross(r1, toCam);
                float rad = Mathf.Max(8f, W(p) * 14f);
                var col = SweepGreen; col.a = (0.35f + 0.6f * illumStrength[i]) * (1f - age / IllumSec);
                rvPts.Clear();
                for (int k = 0; k <= 24; k++) { float a = k / 24f * Mathf.PI * 2; rvPts.Add(p + (r1 * Mathf.Cos(a) + r2 * Mathf.Sin(a)) * rad); }
                lines.Strip(rvPts, 1.2f + 1.2f * illumStrength[i], col, false);
            }
        }

        /// <summary>The flash when an enemy sweep paints you: green over the screen, brighter the better its return, fading in a quarter second.</summary>
        void RadarFlashGui(float sw, float sh)
        {
            float age = Time.unscaledTime - radarFlashAt;
            if (age > 0.9f || small == null || Event.current.type != EventType.Repaint) return;
            float k = Mathf.Exp(-age / 0.25f);
            Fill(new Rect(0, 0, sw, sh), new Color(0.3f, 1f, 0.4f, (0.06f + 0.34f * radarFlashStrength) * k));
            var s = Kept(small, "RadarFlash", g => { g.fontSize = 22; g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; });
            s.normal.textColor = new Color(0.5f, 1f, 0.55f, Mathf.Clamp01(k * 1.5f));
            string word = radarFlashStrength > 0.6f ? "PAINTED: STRONG RETURN" : radarFlashStrength > 0.3f ? "PAINTED: GOOD RETURN" : "PAINTED: WEAK RETURN";
            Shadow(new Rect(sw / 2 - 250f, sh * 0.3f, 500f, 30f), word, s);
        }

        /// <summary>The radar's targets on the HUD (see the summary).</summary>
        void RadarTargetsGui(float sw, float sh)
        {
            if (!cloudDuel || battle == null || !battle.dopplerRadar || briefing || replaying || small == null || battle.Out(0) || RangeViewOn) return;
            if (phase != Phase.Planning && phase != Phase.Thinking && phase != Phase.Playing) return;
            if (!SetReady(WeaponSet.Radar)) return;   // the boxes and diamond: only with the radar missiles live
            if (Event.current.type != EventType.Repaint || view == null || view.Cam == null || !RadarOnNow(0)) return;
            var cam = view.Cam;
            bool playing = phase == Phase.Playing && last != null && last.frames.Length > 0 && last.frames[0] != null && last.frames[0].Length > 0;
            int now = playing ? Mathf.Clamp(Mathf.RoundToInt(playT / (float)last.dt), 0, last.frames[0].Length - 1) : 0;
            AircraftFrame Me(int q) => playing && q < last.frames.Length && last.frames[q] != null ? last.frames[q][Mathf.Min(now, last.frames[q].Length - 1)] : default;
            Vec3d myPos = playing ? Me(0).pos : battle.planes[0].state.pos;
            Vec3d myVel = playing ? Me(0).vel : battle.planes[0].state.vel;
            Vec3d myFwd = playing ? Me(0).Nose : battle.planes[0].Forward;
            int track = playing ? Me(0).radarTrack : battle.radarTrack[0];
            bool locked = playing ? Me(0).radarLocked : battle.Locked(0);
            double beam = playing ? Me(0).radarBeam : battle.radarBeamSec[0];
            double trackSec = playing ? (locked ? Radar.LockSec : 0) : battle.trackSec[0];
            var lab = Kept(small, "RadarHud.Lab", g => { g.fontSize = 11; g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.UpperCenter; g.wordWrap = false; });
            for (int j = 0; j < battle.Count && j < views.Length; j++)
            {
                if (battle.side[j] == battle.side[0] || battle.Out(j) || views[j] == null || !views[j].isActiveAndEnabled || views[j].Crashed) continue;
                Vec3d tPos = playing ? Me(j).pos : battle.planes[j].state.pos, tVel = playing ? Me(j).vel : battle.planes[j].state.vel;
                bool tracked = track == j;
                bool seen = tracked || Radar.DopplerSees(myPos, myFwd, battle.combat[0].radarRangeFt, tPos, tVel);
                if (!seen) continue;
                if (!OnGui(cam, views[j].transform.position, out Vector2 p)) continue;
                Vec3d r = tPos - myPos;
                double range = r.Length;
                double closing = range < 1 ? 0 : -Vec3d.Dot(tVel - myVel, r * (1 / range));
                const float S = 15f;
                string word;
                Color c = RadarHudGreen;
                if (tracked && locked)
                {
                    // a solid diamond: a square turned 45 degrees
                    var m = GUI.matrix;
                    GUIUtility.RotateAroundPivot(45f, p);
                    Fill(new Rect(p.x - S * 0.7f, p.y - S * 0.7f, S * 1.4f, S * 1.4f), new Color(c.r, c.g, c.b, 0.9f));
                    GUI.matrix = m;
                    bool inReach = range <= Radar.ShotMaxFt(closing);
                    word = inReach ? "SHOOT" : "OUT OF RANGE";
                    if (!inReach) c = new Color(1f, 0.8f, 0.3f, 0.95f);
                }
                else if (tracked && beam > 0)
                {
                    // dashed and flashing: it beams the radar and is fading into the notch
                    if (Mathf.Repeat(Time.unscaledTime, 0.3f) < 0.18f) DashedBox(p, S, c);
                    word = "NOTCHING";
                }
                else
                {
                    RadarBox(p, S, c, 1.5f);
                    if (tracked) { RadarBox(p, S + 4f, c, 1f); word = playing ? "TRK" : $"TRK {trackSec:F1}/{Radar.LockSec:F0}"; }
                    else word = null;
                }
                lab.normal.textColor = c;
                if (word != null) Shadow(new Rect(p.x - 60f, p.y + S + 3f, 120f, 16f), word, lab);
                Shadow(new Rect(p.x - 60f, p.y - S - 18f, 120f, 16f), $"{range / 1000:0.0}k", lab);
            }
        }

        /// <summary>
        /// With the HARM live (your own radar dark): every enemy radar that is switched on, marked where it is. A purple ring
        /// pulsing on the plane, RADAR ON above it and its range, and HARM READY when it sits in the HARM's cone and reach;
        /// off screen, a marker on the nearest edge pointing to it. With no enemy radar on, one line says so.
        /// </summary>
        void HarmCueGui(float sw, float sh)
        {
            if (!cloudDuel || battle == null || !battle.dopplerRadar || briefing || replaying || small == null || battle.Out(0) || RangeViewOn) return;
            if (phase != Phase.Planning && phase != Phase.Thinking && phase != Phase.Playing) return;
            if (!DuelSets || !SetReady(WeaponSet.Harm) || battle.harms[0] <= 0) return;
            if (Event.current.type != EventType.Repaint || view == null || view.Cam == null) return;
            var cam = view.Cam;
            bool playing = phase == Phase.Playing && last != null && last.frames.Length > 0 && last.frames[0] != null && last.frames[0].Length > 0;
            int now = playing ? Mathf.Clamp(Mathf.RoundToInt(playT / (float)last.dt), 0, last.frames[0].Length - 1) : 0;
            Vec3d myPos = playing ? last.frames[0][now].pos : battle.planes[0].state.pos;
            Vec3d myFwd = playing ? last.frames[0][now].Nose : battle.planes[0].Forward;
            var lab = Kept(small, "HarmCue.Lab", g => { g.fontSize = 12; g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.UpperCenter; g.wordWrap = false; });
            float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 6f);
            bool any = false;
            for (int j = 0; j < battle.Count && j < views.Length; j++)
            {
                if (battle.side[j] == battle.side[0] || battle.Out(j) || views[j] == null || !views[j].isActiveAndEnabled || views[j].Crashed) continue;
                if (!RadarOnNow(j)) continue;
                any = true;
                Vec3d tPos = playing && j < last.frames.Length && last.frames[j] != null ? last.frames[j][Mathf.Min(now, last.frames[j].Length - 1)].pos : battle.planes[j].state.pos;
                Vec3d r = tPos - myPos;
                double range = r.Length;
                double off = range < 1 ? 0 : Math.Acos(Math.Max(-1, Math.Min(1, Vec3d.Dot(r * (1 / range), myFwd)))) * 180 / Math.PI;
                bool ready = off <= Radar.HarmConeDeg && range <= Radar.HarmRangeFt && range >= Radar.MinRangeFt;
                Color c = new Color(HarmCueColour.r, HarmCueColour.g, HarmCueColour.b, pulse);
                bool onScreen = OnGui(cam, views[j].transform.position, out Vector2 p);
                if (onScreen && p.x > 0 && p.x < sw && p.y > 0 && p.y < sh)
                {
                    ScreenRing(p, 22f, c);
                    ScreenRing(p, 14f, c);
                    lab.normal.textColor = HarmCueColour;
                    Shadow(new Rect(p.x - 80f, p.y - 44f, 160f, 18f), $"RADAR ON  {range / 1000:0.0}k", lab);
                    if (ready) Shadow(new Rect(p.x - 80f, p.y + 26f, 160f, 18f), "HARM READY", lab);
                }
                else
                {
                    // off screen (or behind): a marker on the edge, toward it
                    Vector2 centre = new Vector2(sw / 2f, sh / 2f);
                    Vector2 d = onScreen ? p - centre : centre - p;
                    if (d.sqrMagnitude < 1f) d = Vector2.up;
                    d.Normalize();
                    float k = Mathf.Min((sw / 2f - 70f) / Mathf.Max(0.001f, Mathf.Abs(d.x)), (sh / 2f - 50f) / Mathf.Max(0.001f, Mathf.Abs(d.y)));
                    Vector2 e = centre + d * k;
                    ScreenRing(e, 12f, c);
                    lab.normal.textColor = HarmCueColour;
                    Shadow(new Rect(e.x - 80f, e.y + 14f, 160f, 18f), $"RADAR ON  {range / 1000:0.0}k", lab);
                }
            }
            if (!any)
            {
                lab.normal.textColor = new Color(HarmCueColour.r, HarmCueColour.g, HarmCueColour.b, 0.8f);
                Shadow(new Rect(sw / 2f - 160f, sh * 0.62f, 320f, 18f), "HARM: NO ENEMY RADAR ON", lab);
            }
        }

        /// <summary>The HARM cue's purple (the range view's HARM colour).</summary>
        static readonly Color HarmCueColour = new Color(0.85f, 0.5f, 1f, 1f);

        static void RadarBox(Vector2 p, float s, Color c, float w)
        {
            Fill(new Rect(p.x - s, p.y - s, s * 2, w), c); Fill(new Rect(p.x - s, p.y + s - w, s * 2, w), c);
            Fill(new Rect(p.x - s, p.y - s, w, s * 2), c); Fill(new Rect(p.x + s - w, p.y - s, w, s * 2), c);
        }

        static void DashedBox(Vector2 p, float s, Color c)
        {
            float d = s * 0.5f;
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
            {
                Vector2 k = new Vector2(p.x + sx * s, p.y + sy * s);
                Fill(new Rect(sx < 0 ? k.x : k.x - d, k.y - 0.75f, d, 1.5f), c);
                Fill(new Rect(k.x - 0.75f, sy < 0 ? k.y : k.y - d, 1.5f, d), c);
            }
        }
    }
}
