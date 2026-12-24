using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The Cloud Duel's flat controls: on the lean screen the painted cockpit (the dash, the steam dials, the pictures
    /// of the stick, the throttle lever and the pedals) is gone, and what you fly with is drawn as part of the head-up
    /// display instead, in its green. One panel at the bottom centre holds, left to right: the throttle as a bar you
    /// drag up and down, the engine's switches, the stick as a pad (a dot for where the stick is, a ring for the hardest
    /// clean turn, the rudder bar under it), and the gun screen with the timeline. The system lamps are a strip over the
    /// panel, with MAX PULL and FLY TURN over that. Your speed and height are on the tapes, so there are no dials.
    /// The detailed view (F6) has the painted cockpit as before, and so has every other mode.
    /// </summary>
    public partial class TurnBattle
    {
        // ---------- the flat controls' numbers ----------

        /// <summary>The bottom panel: its height as a share of the screen's and its least and most (points), and its width likewise.</summary>
        const float HudPanelHShare = 0.25f, HudPanelMinH = 200f, HudPanelMaxH = 240f, HudPanelWShare = 0.5f, HudPanelMaxW = 820f;
        /// <summary>The throttle bar's width, the space inside the panel's edge, and the gun screen's most width (points).</summary>
        const float HudThrottleW = 34f, HudPanelPad = 10f, HudMfdMaxW = 300f;
        /// <summary>MAX PULL and FLY TURN over the lamps: their widths, their height, and the gap between them (points).</summary>
        const float HudPullW = 150f, HudFlyW = 236f, HudActionH = 44f, HudActionGap = 10f;
        /// <summary>How many dots draw each of the stick pad's rings.</summary>
        const int HudPadDots = 56;

        /// <summary>The bottom panel's frame this frame (zero when the flat controls aren't drawn).</summary>
        Rect hudPanel;

        /// <summary>The flat controls take the place of the painted cockpit: the Cloud Duel's lean screen, in a fighter.</summary>
        bool HudControlsOn => DuelHudOn && battle != null && !IsManualBomber(0);

        /// <summary>
        /// Where the flat controls go: one panel at the bottom centre (throttle, engine switches, stick pad over the
        /// rudder bar, gun screen), the lamps in a strip over its left half, the weapon switches right of it. No dials.
        /// </summary>
        static ControlsLayout LayoutHudControls(float sw, float sh, out Rect panel)
        {
            var c = new ControlsLayout { pictures = true };
            float h = Mathf.Clamp(sh * HudPanelHShare, HudPanelMinH, HudPanelMaxH), w = Mathf.Min(sw * HudPanelWShare, HudPanelMaxW);
            panel = new Rect((sw - w) / 2, sh - CtlBottom - h, w, h);
            float qh = 2 * QuadRow + SwitchH;
            c.throttle = new Rect(panel.x + HudPanelPad, panel.y + 30, HudThrottleW, h - 30 - HudPanelPad);
            c.quadrant = new Rect(c.throttle.xMax + 14, panel.y + HudPanelPad + 2, QuadW, qh);
            float mw = Mathf.Min((h - 2 * HudPanelPad) * 1.3f, HudMfdMaxW);
            c.weapons = new Rect(panel.xMax - HudPanelPad - mw, panel.y + (h - mw / 1.3f) / 2, mw, mw / 1.3f);
            // the stick pad in the room between the switches and the gun screen, the rudder bar under it
            float gap = c.weapons.x - c.quadrant.xMax, mid = c.quadrant.xMax + gap / 2;
            float side = Mathf.Max(80f, Mathf.Min(h - 2 * HudPanelPad - PedalH - 6, gap - 24));
            c.stick = new Rect(mid - side / 2, panel.y + HudPanelPad, side, side);
            float pw = Mathf.Min(gap - 16, Mathf.Max(side, 220f));
            c.pedals = new Rect(mid - pw / 2, c.stick.yMax + 6, pw, PedalH);
            c.panelTop = panel.y;
            c.lights = new Rect(panel.x, panel.y - 26, Mathf.Min(420f, w * 0.55f), 20);
            // MAX PULL and FLY TURN stand over the lamps, so what is written "above the stick" starts over them
            c.stickTop = c.lights.y - HudActionH - 16;
            c.weaponsRowW = Mathf.Max(140f, Mathf.Min(340f, sw - panel.xMax - 12 - CtlMargin));
            c.switchRow = new Rect(panel.xMax + 12, sh - CtlBottom - SwitchH, c.weaponsRowW, SwitchH);
            return c;
        }

        /// <summary>Where FLY TURN goes on the lean screen: over the lamps at the bottom centre, MAX PULL to its left.</summary>
        Rect DuelHudActionsRect(float sw)
        {
            float pair = HudPullW + HudActionGap + HudFlyW;
            return new Rect(sw / 2 - pair / 2 + HudPullW + HudActionGap, ctl.lights.y - HudActionH - 8, HudFlyW, HudActionH);
        }

        /// <summary>A panel of the head-up display: a faint dark-green plate with a thin green edge.</summary>
        static void HudFrame(Rect r)
        {
            Fill(r, new Color(0.03f, 0.1f, 0.05f, 0.38f));
            Color e = HudDim;
            Fill(new Rect(r.x, r.y, r.width, 1), e); Fill(new Rect(r.x, r.yMax - 1, r.width, 1), e);
            Fill(new Rect(r.x, r.y, 1, r.height), e); Fill(new Rect(r.xMax - 1, r.y, 1, r.height), e);
        }

        /// <summary>A ring of dots (the pad's rings: IMGUI has no circles).</summary>
        static void HudRing(Vector2 c, float radius, Color col, float dot)
        {
            for (int k = 0; k < HudPadDots; k++)
            {
                float a = 2 * Mathf.PI * k / HudPadDots;
                Fill(new Rect(c.x + Mathf.Cos(a) * radius - dot / 2, c.y + Mathf.Sin(a) * radius - dot / 2, dot, dot), col);
            }
        }

        /// <summary>
        /// The flat controls, in place of the painted cockpit (called from DrawGauge). The stick pad: the centre is the
        /// stick let go, down is back (a pull, as the stick comes toward you, and as you drag it), sideways is the
        /// roll. The inner ring is the hardest clean turn; past it is the overpull band, where the dot turns red.
        /// </summary>
        void DrawHudControls(float sw, float sh)
        {
            bool planning = phase == Phase.Planning;
            HudFrame(hudPanel);
            guiRects.Add(hudPanel);
            Vector2 stick = Vector2.zero; float over = 0, throttle = (float)plan.throttle; bool wep = plan.wep;
            if (player != null && !battle.Out(0) && (planning || phase == Phase.Thinking || phase == Phase.Playing))
                GaugeInput(out stick, out over, out throttle, out wep);
            var cap = Kept(small, "HudControls.Cap", g => { g.alignment = TextAnchor.MiddleCenter; g.fontStyle = FontStyle.Bold; g.fontSize = 11; g.wordWrap = false; g.clipping = TextClipping.Overflow; });

            // the throttle: a bar that fills from the bottom; drag it up to open it. A piston engine's last notch is WEP.
            Rect t = ctl.throttle;
            cap.normal.textColor = HudGreen;
            GUI.Label(new Rect(t.x - 12, t.y - 20, t.width + 24, 16), "THR", cap);
            HudFrame(t);
            bool hot = wep || (!Jet && throttle >= 0.995f);
            float fill = (t.height - 4) * Mathf.Clamp01(throttle);
            Fill(new Rect(t.x + 2, t.yMax - 2 - fill, t.width - 4, fill), hot ? ChessAmber : new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.75f));
            for (int k = 1; k < 4; k++) Fill(new Rect(t.x, t.yMax - 2 - (t.height - 4) * k / 4f, 6, 1), HudDim);   // quarter marks

            // the stick pad
            Rect p = ctl.stick;
            Vector2 c = p.center;
            float rad = p.width / 2 - 6, ring = rad * Ooda.UI.StickThrottleGauge.RingTravel;
            Fill(new Rect(c.x - rad, c.y, 2 * rad, 1), new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.25f));
            Fill(new Rect(c.x, c.y - rad, 1, 2 * rad), new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.25f));
            HudRing(c, rad, new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.35f), 1.5f);
            HudRing(c, ring, HudGreen, 2f);
            Vector2 at = c + new Vector2(stick.x, stick.y) * rad;   // (the stick's "back" is down the screen)
            Color dot = over > 0.01f ? ChessRed : HudGreen;
            for (int k = 1; k < 6; k++) { Vector2 q = Vector2.Lerp(c, at, k / 6f); Fill(new Rect(q.x - 1, q.y - 1, 2, 2), new Color(dot.r, dot.g, dot.b, 0.6f)); }
            float jig = gauge != null ? gauge.Shake * 3f : 0f;   // the shaker rattles the dot at the ring
            at += new Vector2(jig * Mathf.Sin(Time.unscaledTime * 131f), jig * Mathf.Sin(Time.unscaledTime * 97f + 1f));
            Fill(new Rect(at.x - 6, at.y - 6, 12, 12), dot);
            Fill(new Rect(at.x - 3, at.y - 3, 6, 6), new Color(0.03f, 0.1f, 0.05f, 0.9f));
            bool steer = planning && !plan.HasMarks;
            cap.normal.textColor = over > 0.01f ? ChessRed : HudDim;
            string word = over > 0.01f ? "OVERPULL: STALL RISK" : steer && battle.turn < HintTurns ? "STICK: DRAG  (DOWN PULLS)" : "";
            if (word.Length > 0) GUI.Label(new Rect(p.x - 40, p.y - 1, p.width + 80, 14), word, cap);

            stickRect = p;
            throttleRect = planning ? t : Rect.zero;
            DrawPedals(ctl.pedals, Derive(small, "cap"));
            if (ctl.lights.width > 0) SystemLights(ctl.lights);
        }
    }
}
