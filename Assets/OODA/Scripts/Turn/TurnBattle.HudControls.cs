using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The Cloud Duel's flat controls: on the lean screen the painted cockpit (the dash, the steam dials, the pictures
    /// of the stick, the throttle lever and the pedals) is gone, and what you fly with is drawn as part of the head-up
    /// display instead, in its green. One panel along the bottom holds, left to right: the weapons screen
    /// (TurnBattle.MfdStores.cs), the throttle as a bar you drag up and down, the stick as a pad in the middle of the screen (a dot for where the stick is, a ring for the hardest
    /// clean turn, the rudder bar under it), and the gun screen with the timeline. The systems are a page of the gun screen
    /// (TurnBattle.MfdSystems.cs). MAX PULL, ACT! and ARM / FIRE stand over the panel (TurnBattle.HudButtons.cs, which also has the flare and
    /// brake buttons that replace the switch boxes). Your speed and height are on the tapes, so there are no dials.
    /// The detailed view (F6) has the painted cockpit as before, and so has every other mode.
    /// </summary>
    public partial class TurnBattle
    {
        // ---------- the flat controls' numbers ----------

        /// <summary>The bottom panel: its height as a share of the screen's and its least and most (points). Its width is what its screens need.</summary>
        const float HudPanelHShare = 0.25f, HudPanelMinH = 200f, HudPanelMaxH = 240f;
        /// <summary>The throttle bar's width, the space inside the panel's edge, and the gun screen's most width (points).</summary>
        const float HudThrottleW = 34f, HudPanelPad = 10f, HudMfdMaxW = 440f;
        /// <summary>The space between the stick pad and what stands beside it (points).</summary>
        const float HudStickGap = 18f;
        /// <summary>How far the panel stands clear of the screen's foot (points): a window's foot can sit under the taskbar.</summary>
        const float HudPanelFoot = 44f;
        /// <summary>MAX PULL and ACT! over the panel: their widths, their height, and the gap between them (points).</summary>
        const float HudPullW = 150f, HudFlyW = 200f, HudActionH = 44f, HudActionGap = 10f;
        /// <summary>How many dots draw each of the stick pad's rings.</summary>
        const int HudPadDots = 56;

        /// <summary>The bottom panel's frame this frame (zero when the flat controls aren't drawn).</summary>
        Rect hudPanel;

        /// <summary>The flat controls take the place of the painted cockpit: the Cloud Duel's lean screen, in a fighter.</summary>
        bool HudControlsOn => DuelHudOn && battle != null && !IsManualBomber(0);

        /// <summary>
        /// Where the flat controls go: one panel along the bottom, with the stick pad (over the rudder bar, the throttle
        /// bar at its left) in the middle of the screen, the weapons screen left of it and the gun screen right. No
        /// dials, no lamps and no switch boxes.
        /// </summary>
        static ControlsLayout LayoutHudControls(float sw, float sh, out Rect panel, out Rect stores)
        {
            var c = new ControlsLayout { pictures = true };
            float h = Mathf.Clamp(sh * HudPanelHShare, HudPanelMinH, HudPanelMaxH), y = sh - HudPanelFoot - h;
            // the stick pad in the middle of the screen, as big as the panel's height lets it be, the rudder bar under
            // it and the throttle bar at its left
            float side = Mathf.Max(80f, h - 2 * HudPanelPad - PedalH - 6), cx = sw / 2;
            c.stick = new Rect(cx - side / 2, y + HudPanelPad, side, side);
            c.pedals = new Rect(cx - side / 2, c.stick.yMax + 6, side, PedalH);
            c.throttle = new Rect(c.stick.x - HudStickGap - HudThrottleW, y + 30, HudThrottleW, h - 30 - HudPanelPad);
            // a screen each side, the same size and the same way from the middle: weapons left, the gun screen right
            float half = side / 2 + HudStickGap + HudThrottleW + HudStickGap;
            float mw = Mathf.Clamp(sw / 2 - half - HudPanelPad - 8, 120f, HudMfdMaxW);
            c.weapons = new Rect(cx + half, y + HudPanelPad, mw, h - 2 * HudPanelPad);
            stores = new Rect(cx - half - mw, y + HudPanelPad, mw, h - 2 * HudPanelPad);
            panel = new Rect(stores.x - HudPanelPad, y, 2 * (half + mw + HudPanelPad), h);
            c.panelTop = panel.y;
            // no lamp strip: the systems are a page of the gun screen (TurnBattle.MfdSystems.cs). This is only the line the buttons stand on.
            c.lights = new Rect(panel.x, panel.y - 4, 0, 0);
            // MAX PULL, ACT! and ARM / FIRE stand over the panel, so what is written "above the stick" starts over them
            c.stickTop = c.lights.y - HudActionH - 16;
            return c;
        }

        /// <summary>Where ACT! (fly the turn) goes on the lean screen: in the middle of the screen, over the panel. MAX PULL is on its left, ARM / FIRE on its right.</summary>
        Rect DuelHudActionsRect(float sw) => new Rect(sw / 2 - HudFlyW / 2, ctl.lights.y - HudActionH - 8, HudFlyW, HudActionH);

        /// <summary>A panel of the head-up display: a thin green outline with only a breath of dark inside it, so the sky shows through.</summary>
        static void HudFrame(Rect r)
        {
            Fill(r, new Color(0.02f, 0.06f, 0.03f, 0.14f));
            HudBox(r, HudDim);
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
            guiRects.Add(hudPanel);   // (no frame round the whole panel: the two screens and the stick stand by themselves on the sky)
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
            Fill(new Rect(t.x + 2, t.yMax - 2 - fill, t.width - 4, fill), new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.6f));
            // war emergency power (a piston engine's last notch) is the top of the bar, in amber: it costs the engine
            if (hot) Fill(new Rect(t.x + 2, t.y + 2, t.width - 4, (t.height - 4) * 0.08f), ChessAmber);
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
            DrawHudPedals(ctl.pedals);
        }

        /// <summary>
        /// The rudder bar under the stick pad, in the head-up display's lines: an outlined bar with a tick at the middle,
        /// filled from the middle out to where the rudder is. A press or a drag on it sets the rudder (pedalRect), as on
        /// the painted cockpit's pedals; Z and C do the same.
        /// </summary>
        void DrawHudPedals(Rect r)
        {
            pedalRect = r;
            guiRects.Add(r);
            bool steer = phase == Phase.Planning && !plan.HasMarks && CanPlanCurrentWave;
            float bh = 10f;
            Rect bar = new Rect(r.x, r.y + 2, r.width, bh);
            HudBox(bar, HudDim);
            HudLine(new Rect(bar.center.x - 0.5f, bar.y - 2, 1, bh + 4), HudDim);
            float rud = (float)plan.rudder, half = bar.width / 2 - 3;
            float at = bar.center.x + rud * half;
            if (Mathf.Abs(rud) > 0.001f) Fill(new Rect(Mathf.Min(bar.center.x, at), bar.y + 2, Mathf.Abs(at - bar.center.x), bh - 4), new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.6f));
            Fill(new Rect(at - 2, bar.y - 1, 4, bh + 2), steer ? HudGreen : HudDim);
            var left = Kept(small, "HudControls.RudLeft", g => { g.alignment = TextAnchor.MiddleLeft; g.fontStyle = FontStyle.Bold; g.fontSize = 10; g.wordWrap = false; g.clipping = TextClipping.Overflow; });
            var right = Kept(small, "HudControls.RudRight", g => { g.alignment = TextAnchor.MiddleRight; g.fontStyle = FontStyle.Bold; g.fontSize = 10; g.wordWrap = false; g.clipping = TextClipping.Overflow; });
            left.normal.textColor = right.normal.textColor = HudDim;
            Rect words = new Rect(r.x, bar.yMax + 1, r.width, r.height - bh - 3);
            GUI.Label(words, "RUDDER", left);
            GUI.Label(words, Mathf.Abs(rud) < 0.01f ? (steer ? "Z / C" : "") : $"{(rud < 0 ? "L" : "R")} {Mathf.Abs(rud) * 100:F0}%", right);
        }
    }
}
