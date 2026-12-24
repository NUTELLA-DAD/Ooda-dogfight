using System;
using System.Collections.Generic;
using Ooda.Flight;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ooda.Turn
{
    /// <summary>
    /// The Cloud Duel's range view, to see every weapon's reach to scale against the chessboard: F4 steps the camera to
    /// straight above your plane, nose up the screen, at three heights (close: guns and the heat-seeker; middle: the radar
    /// missile; far: the whole radar and the HARM), then back to the normal view. Drawn flat at your altitude, from the same
    /// numbers the fight uses:
    ///   guns (yellow): 2 degrees either side, bright to 1,500 ft, dim to 3,000 ft;
    ///   heat-seeker (orange): its 10 degree cone (Seeker.ConeDeg) from 1,200 ft, with the reach on a target nose-on (3,500 ft),
    ///     abeam or at idle (6,400 ft) and tail-on at full throttle (9,000 ft) (Seeker.ReachFt);
    ///   radar missile (blue): the 20 degree lock cone (Radar.LockConeDeg) out to its shot at a target running away (20,000 ft)
    ///     and coming on (36,000 ft) (Radar.ShotMaxFt);
    ///   radar search (dim blue): 60 degrees either side out to 60,000 ft (Radar.DuelRangeFt);
    ///   HARM (violet): 30 degrees either side out to 45,000 ft (Radar.HarmConeDeg, HarmRangeFt).
    /// The enemy gets a red ring and a line from you with its range. The chessboard shows while you plan.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>0 off, then 1 close, 2 middle, 3 far.</summary>
        int rangeView;
        /// <summary>For each height: the range (ft) it frames ahead of you and the camera's field of view (degrees).</summary>
        static readonly double[] RangeViewFt = { 0, 10000, 36000, 60000 };
        static readonly float[] RangeViewFov = { 0, 60f, 70f, 90f };
        static readonly Color RvGun = new Color(1f, 0.85f, 0.3f, 0.95f), RvIr = new Color(1f, 0.45f, 0.2f, 0.95f);
        static readonly Color RvRadar = new Color(0.35f, 0.65f, 1f, 0.95f), RvSearch = new Color(0.35f, 0.6f, 1f, 0.5f), RvHarm = new Color(0.8f, 0.45f, 1f, 0.9f);
        readonly List<Vector3> rvPts = new List<Vector3>(64);

        bool RangeViewOn => rangeView > 0 && cloudDuel && battle != null && !replaying && views.Length > 0 && views[0] != null;

        /// <summary>Each frame: F4 steps the range view, and the camera hangs over you while it is on.</summary>
        void RangeViewUpdate()
        {
            var kb = Keyboard.current;
            if (cloudDuel && kb != null && kb.f4Key.wasPressedThisFrame && !menuOpen && !briefing)
            {
                rangeView = (rangeView + 1) % RangeViewFt.Length;
                Notice(rangeView == 0 ? "Range view off." : $"Range view: {(rangeView == 1 ? "guns and the heat-seeker" : rangeView == 2 ? "the radar missile" : "the whole radar and the HARM")}. F4 for the next.");
            }
            if (view == null) return;
            bool on = RangeViewOn;
            view.overheadPose = on;
            if (!on) return;
            var t = views[0].transform;
            Vector3 fwd = t.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            float R = (float)(RangeViewFt[rangeView] * Atmosphere.MPerFt);
            view.overheadCentre = t.position + fwd * (R * 0.45f);
            view.overheadUp = fwd;
            view.overheadFov = RangeViewFov[rangeView];
            view.overheadHeight = R * 0.62f / Mathf.Tan(RangeViewFov[rangeView] * 0.5f * Mathf.Deg2Rad);
        }

        /// <summary>A point ft ahead of you, deg off your nose (right positive), flat at your altitude.</summary>
        Vector3 RvAt(Vector3 c, Vector3 fwd, double deg, double ft) =>
            c + Quaternion.AngleAxis((float)deg, Vector3.up) * fwd * (float)(ft * Atmosphere.MPerFt);

        void RvArc(Vector3 c, Vector3 fwd, double halfDeg, double ft, Color col, float w)
        {
            rvPts.Clear();
            int n = Mathf.Max(6, (int)(halfDeg / 2));
            for (int k = 0; k <= n; k++) rvPts.Add(RvAt(c, fwd, -halfDeg + 2 * halfDeg * k / n, ft));
            lines.Strip(rvPts, w, col, false);
        }

        void RvWedge(Vector3 c, Vector3 fwd, double halfDeg, double fromFt, double toFt, Color col, float w)
        {
            lines.Line(RvAt(c, fwd, -halfDeg, fromFt), RvAt(c, fwd, -halfDeg, toFt), w, col);
            lines.Line(RvAt(c, fwd, halfDeg, fromFt), RvAt(c, fwd, halfDeg, toFt), w, col);
            RvArc(c, fwd, halfDeg, toFt, col, w);
        }

        /// <summary>A shaded band of the cone, halfDeg either side, from fromFt to toFt: filled with closely spaced arcs.</summary>
        void RvBand(Vector3 c, Vector3 fwd, double halfDeg, double fromFt, double toFt, Color col)
        {
            const int Rows = 18;
            for (int k = 0; k <= Rows; k++) RvArc(c, fwd, halfDeg, fromFt + (toFt - fromFt) * k / Rows, col, 3.0f);
        }

        /// <summary>With the other world lines: every weapon's reach, flat at your altitude.</summary>
        void DrawRangeView()
        {
            if (!RangeViewOn) return;
            var t = views[0].transform;
            Vector3 c = t.position, fwd = t.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 1e-4f) return;
            fwd.Normalize();
            const float W = 1.6f;
            // guns
            RvWedge(c, fwd, 2, 0, 3000, new Color(RvGun.r, RvGun.g, RvGun.b, 0.45f), W);
            RvWedge(c, fwd, 2, 0, 1500, RvGun, W * 1.4f);
            // the heat-seeker
            double cone = Seeker.ConeDeg;
            RvWedge(c, fwd, cone, Missile.MinRangeFt, Seeker.ReachFt(1.0), RvIr, W);
            RvArc(c, fwd, cone, Missile.MinRangeFt, new Color(RvIr.r, RvIr.g, RvIr.b, 0.5f), W);
            RvArc(c, fwd, cone, Seeker.ReachFt(0.5), RvIr, W);
            RvArc(c, fwd, cone, Seeker.ReachFt(Heat.ColdShare), RvIr, W);
            // the IR lock zone: shaded where the seeker takes a hot target (abeam / idle reach to tail-on reach)
            RvBand(c, fwd, cone * 0.8, Seeker.ReachFt(0.5), Seeker.ReachFt(1.0), new Color(1f, 0.2f, 0.12f, 0.28f));
            RvArc(c, fwd, cone * 0.8, Seeker.ReachFt(0.5), new Color(1f, 0.2f, 0.12f, 0.9f), W * 1.4f);
            RvArc(c, fwd, cone * 0.8, Seeker.ReachFt(1.0), new Color(1f, 0.2f, 0.12f, 0.9f), W * 1.4f);
            lines.Line(RvAt(c, fwd, -cone * 0.8, Seeker.ReachFt(0.5)), RvAt(c, fwd, -cone * 0.8, Seeker.ReachFt(1.0)), W * 1.4f, new Color(1f, 0.2f, 0.12f, 0.9f));
            lines.Line(RvAt(c, fwd, cone * 0.8, Seeker.ReachFt(0.5)), RvAt(c, fwd, cone * 0.8, Seeker.ReachFt(1.0)), W * 1.4f, new Color(1f, 0.2f, 0.12f, 0.9f));
            // the radar: its band starts where the heat-seeker's ends, and spreads wide
            RvWedge(c, fwd, Radar.LockConeDeg, Radar.DuelMinShotFt, Radar.ShotMaxFt(500), RvRadar, W);
            RvArc(c, fwd, Radar.LockConeDeg, Radar.ShotMaxFt(-500), RvRadar, W);
            RvWedge(c, fwd, Radar.ConeDeg, Radar.DuelMinShotFt, Radar.DuelRangeFt, RvSearch, W * 1.3f);
            RvArc(c, fwd, Radar.ConeDeg, Radar.DuelMinShotFt, RvRadar, W * 1.4f);
            RvArc(c, fwd, Radar.HarmConeDeg, Radar.HarmRangeFt, RvHarm, W);
            // range rings every 10,000 ft (every 2,000 in the close view), faint
            double step = rangeView == 1 ? 2000 : 10000;
            for (double r = step; r <= RangeViewFt[rangeView] * 1.6; r += step) RvArc(c, fwd, 180, r, new Color(1f, 1f, 1f, 0.12f), W * 0.6f);
            // the enemy
            for (int j = 1; j < views.Length && j < battle.Count; j++)
            {
                if (battle.side[j] == battle.side[0] || views[j] == null || !views[j].isActiveAndEnabled || views[j].Crashed) continue;
                Vector3 e = views[j].transform.position; e.y = c.y;
                rvPts.Clear();
                float rr = (float)(RangeViewFt[rangeView] * Atmosphere.MPerFt) * 0.025f;
                for (int k = 0; k <= 24; k++) { float a = k / 24f * Mathf.PI * 2; rvPts.Add(e + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rr); }
                lines.Strip(rvPts, W * 1.4f, new Color(1f, 0.3f, 0.25f, 0.95f), false);
                lines.Line(c, e, W * 0.7f, new Color(1f, 0.3f, 0.25f, 0.5f));
            }
        }

        /// <summary>The range view's words: each reach labelled where it ends, the enemy's range, and the key.</summary>
        void RangeViewGui(float sw, float sh)
        {
            if (!RangeViewOn || small == null || view == null || view.Cam == null || Event.current.type != EventType.Repaint) return;
            var cam = view.Cam;
            var t = views[0].transform;
            Vector3 c = t.position, fwd = t.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 1e-4f) return;
            fwd.Normalize();
            var s = Kept(small, "RangeView.Lab", g => { g.fontSize = 12; g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleLeft; g.wordWrap = false; });
            void Lab(double deg, double ft, string text, Color col)
            {
                if (ft > RangeViewFt[rangeView] * 1.5 || !OnGui(cam, RvAt(c, fwd, deg, ft), out Vector2 p)) return;
                s.normal.textColor = col;
                Shadow(new Rect(p.x + 6f, p.y - 9f, 320f, 18f), text, s);
            }
            if (rangeView == 1)
            {
                Lab(2, 1500, "GUNS best 1,500 ft", RvGun);
                Lab(2, 3000, "guns 3,000 ft", RvGun);
                Lab(Seeker.ConeDeg, Missile.MinRangeFt, "IR min 1,200", RvIr);
                Lab(Seeker.ConeDeg, Seeker.ReachFt(Heat.ColdShare), $"IR nose-on {Seeker.ReachFt(Heat.ColdShare):N0}", RvIr);
                Lab(Seeker.ConeDeg, Seeker.ReachFt(0.5), $"IR abeam / idle {Seeker.ReachFt(0.5):N0}", RvIr);
                Lab(Seeker.ConeDeg, Seeker.ReachFt(1.0), $"IR tail-on {Seeker.ReachFt(1.0):N0} ft (±{Seeker.ConeDeg:F0}°)", RvIr);
                Lab(-Seeker.ConeDeg - 14, (Seeker.ReachFt(0.5) + Seeker.ReachFt(1.0)) / 2, "IR LOCK ZONE", new Color(1f, 0.35f, 0.25f, 1f));
            }
            Lab(-Radar.ConeDeg, Radar.DuelMinShotFt, $"RADAR from {Radar.DuelMinShotFt:N0} ft", RvRadar);
            Lab(Radar.LockConeDeg, Radar.ShotMaxFt(-500), $"RADAR MSL running away {Radar.ShotMaxFt(-500):N0}", RvRadar);
            Lab(Radar.LockConeDeg, Radar.ShotMaxFt(500), $"RADAR MSL head-on {Radar.ShotMaxFt(500):N0} ft (lock ±{Radar.LockConeDeg:F0}°)", RvRadar);
            Lab(Radar.HarmConeDeg, Radar.HarmRangeFt, $"HARM {Radar.HarmRangeFt:N0} ft (±{Radar.HarmConeDeg:F0}°)", RvHarm);
            Lab(Radar.ConeDeg, Radar.DuelRangeFt, $"RADAR SEARCH {Radar.DuelRangeFt:N0} ft (±{Radar.ConeDeg:F0}°)", RvSearch);
            for (int j = 1; j < views.Length && j < battle.Count; j++)
            {
                if (battle.side[j] == battle.side[0] || views[j] == null || !views[j].isActiveAndEnabled || views[j].Crashed) continue;
                if (!OnGui(cam, views[j].transform.position, out Vector2 p)) continue;
                double ft = (views[j].transform.position - c).magnitude * Atmosphere.FtPerM;
                s.normal.textColor = new Color(1f, 0.45f, 0.4f, 1f);
                Shadow(new Rect(p.x + 12f, p.y - 9f, 200f, 18f), $"ENEMY {ft:N0} ft", s);
            }
            var top = Kept(small, "RangeView.Top", g => { g.fontSize = 14; g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.UpperCenter; g.wordWrap = false; });
            top.normal.textColor = ChessCream;
            Shadow(new Rect(sw / 2 - 300f, sh - 40f, 600f, 22f), $"RANGE VIEW {rangeView}/3   ·   F4: {(rangeView < 3 ? "zoom out" : "back to the fight")}", top);
        }
    }
}
