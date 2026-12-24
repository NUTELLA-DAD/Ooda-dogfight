using System;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The timeline as a page of the gun MFD, down in the cockpit (T, or the MFD's TIME button). It used to be a panel
    /// over the middle of the view, across the very sky you plan in. On the glass, in place of the little funnel (the gun
    /// funnel is drawn in the world, in the big view, all the while): a slider through the turn with a tick for each
    /// point, set right over the trigger bar so the two clocks line up; then the bank, pull, rudder and throttle in
    /// force at the slider's moment, each with a slider of its own; then Level, Max pull, Delete and Clear. Changing a setting sets
    /// it from that moment on (a point is made there); the x at the end of a row the point sets lets that setting carry
    /// on from before instead. A bomber flown by hand has its own MFD, so it keeps the old panel (MovesPanel).
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>The timeline shows on the gun MFD's glass now: it is open (or the plan has points) and the cockpit takes clicks.
        /// On the lean screen (the flat controls) it is always there while you plan, unless you picked the radar scope or the systems or options page is up.</summary>
        bool MfdTimePage => (HudControlsOn ? !mfdSystems && !mfdOptions && (plan.HasMarks || !(mfdPagePicked && mfdRadar)) : showMoves || plan.HasMarks) && !controlsLocked && !IsManualBomber(0);

        /// <summary>
        /// How far (points) the things written above the stick are lifted to clear the old timeline panel. Only a bomber
        /// flown by hand still has that panel; for everyone else the timeline is in the MFD and nothing is lifted.
        /// </summary>
        float MovesPanelLift => (showMoves || plan.HasMarks) && IsManualBomber(0) ? 214f : 0f;

        /// <summary>
        /// The gun funnel is drawn in the big overview too, all through planning, not only lined up behind your ghost:
        /// the arc of your rounds off your ghost's nose is the thing you aim with, and with the timeline on the MFD's
        /// glass the overview is the only place it shows. K turns the funnel off.
        /// </summary>
        bool FunnelInOverview => showSight && phase == Phase.Planning;

        // The TIME page's sizes, in points.
        const float TimeRowMin = 12f, TimeRowMax = 20f;   // a row is between these heights, by the glass's room
        const float TimeLabelW = 104f;                    // the words at the start of a row; its slider takes the rest
        const int TimeRows = 6;                           // the slider, four settings and the buttons; a small glass drops the buttons

        /// <summary>The TIME page on the MFD's glass, above the trigger bar (bar), which stays.</summary>
        void MfdTimeline(Rect glass, Rect bar)
        {
            var m = battle.planes[0];
            var n = m.numbers;
            double avail = n.AvailableG(m.Kias);
            int at = PointAt(plan.marks, markT);
            Mark here = at >= 0 ? plan.marks[at] : new Mark(markT);
            var st = plan.StateAt(markT);
            bool marks = plan.HasMarks;

            // the line across the top: the moment, and whether a point sits there
            var hd = Derive(mfdText, "time.head");
            Rect hr = new Rect(glass.x + 6, glass.y + 2, glass.width - 12, 14);
            hd.alignment = TextAnchor.MiddleLeft; hd.normal.textColor = MfdGreen;
            GUI.Label(hr, $"TIME {markT:F1} S", hd);
            hd.alignment = TextAnchor.MiddleRight; hd.normal.textColor = MfdDim;
            GUI.Label(hr, !marks ? "FOLLOWING THE ARROW" : at >= 0 ? "POINT HERE" : "NO POINT HERE", hd);

            // the rows share the room between that line and the trigger bar's caption
            float top = glass.y + 18, room = bar.y - 16 - top;
            int rows = room >= TimeRows * 14f ? TimeRows : TimeRows - 1;
            float step = Mathf.Clamp(room / rows, TimeRowMin, TimeRowMax);

            // row 1, the slider through the turn: as wide as the trigger bar under it, a tick for each point (red where
            // it asks more G than the wing has), the white line at the moment being set; < and > jump between points
            movesRect = new Rect(bar.x, top + 1, bar.width, step - 4);
            Fill(movesRect, new Color(MfdGreen.r, MfdGreen.g, MfdGreen.b, 0.12f));
            Fill(new Rect(movesRect.x, movesRect.y, movesRect.width, 1), MfdDim);
            Fill(new Rect(movesRect.x, movesRect.yMax - 1, movesRect.width, 1), MfdDim);
            if (marks)
                foreach (var k in plan.marks)
                {
                    bool over = k.g != null && k.g.Value > avail;
                    Fill(new Rect(movesRect.x + (float)(k.time / turnSec) * movesRect.width - 2, movesRect.y, 4, movesRect.height), over ? MfdRed : MfdGreen);
                }
            Fill(new Rect(movesRect.x + markT / turnSec * movesRect.width - 1, movesRect.y - 2, 2, movesRect.height + 4), Color.white);
            float jw = (bar.x - glass.x - 14) / 2;
            if (GlassButton(new Rect(glass.x + 6, top, jw, step - 2), "<", marks)) JumpPoint(-1);
            if (GlassButton(new Rect(glass.x + 8 + jw, top, jw, step - 2), ">", marks)) JumpPoint(1);

            // rows 2 to 5, the settings at that moment: bright when this point sets it, dim when it carries on from before
            var rowSt = Derive(mfdText, "time.row");
            rowSt.fontSize = 11; rowSt.alignment = TextAnchor.MiddleLeft; rowSt.wordWrap = false;
            float x0 = glass.x + 6, sx = x0 + TimeLabelW, xEnd = glass.xMax - 6;
            void Setting(int row, string text, bool red, bool setHere, float value, float lo, float hi, float sliderEnd, Action<float> set, Action unset)
            {
                float y = top + row * step;
                rowSt.normal.textColor = red ? MfdRed : !marks || setHere ? MfdGreen : MfdDim;
                GUI.Label(new Rect(x0, y, TimeLabelW, step), text, rowSt);
                float v = GUI.HorizontalSlider(new Rect(sx, y + (step - 12) / 2, sliderEnd - 18 - sx, 12), value, lo, hi);
                if (Math.Abs(v - value) > (hi - lo) * 0.004f) set(v);
                if (marks && setHere && GlassButton(new Rect(sliderEnd - 14, y + 1, 14, step - 3), "x", true)) unset();
            }
            double bankNow = BankAtSlider();
            Setting(1, st.bankDeg == null ? $"BANK HOLD {(bankNow >= 0 ? "R" : "L")} {Math.Abs(bankNow):F0}" : $"BANK {(st.bankDeg >= 0 ? "R" : "L")} {Math.Abs(st.bankDeg.Value):F0}",
                    false, here.bankDeg != null, (float)bankNow, -180, 180, xEnd, v => SetBank(v), () => EditPoint(k => { k.bankDeg = null; return k; }));
            Setting(2, $"PULL {st.g:F1} OF {avail:F1} G", st.g > avail, here.g != null, (float)st.g, (float)n.minG, (float)n.maxG + 2, xEnd,
                    v => SetG(v), () => EditPoint(k => { k.g = null; return k; }));
            Setting(3, st.rudder == 0 ? "RUDDER MID" : $"RUDDER {(st.rudder > 0 ? "R" : "L")} {Math.Abs(st.rudder) * 100:F0}%",
                    false, here.rudder != null, (float)st.rudder, -1, 1, xEnd, v => SetRudder(v), () => EditPoint(k => { k.rudder = null; return k; }));
            // the throttle, and beside it the burner's switch on a jet (a piston fighter has none: full throttle is WEP)
            float wepW = Burner ? 58f : 0f;
            Setting(4, $"THROTTLE {st.throttle * 100:F0}%", false, here.throttle != null, (float)st.throttle, 0, 1, xEnd - wepW,
                    v => { double t = Math.Round(v * 20) / 20; EditPoint(k => { k.throttle = t; return k; }); }, () => EditPoint(k => { k.throttle = null; return k; }));
            if (Burner && GlassButton(new Rect(xEnd - wepW + 4, top + 4 * step + 1, wepW - 4, step - 3), st.wep ? $"{WepName} ON" : WepName, true))
            {
                bool wep = !st.wep;
                EditPoint(k => { k.wep = wep; return k; });
            }

            // row 6 (when the glass has the room): level at 1 G from here, all the G the wing has from here, take this
            // point away, take them all away
            if (rows < TimeRows) return;
            // (the lean screen has MAX PULL as a button of its own, so the row has three there)
            bool pull = !HudControlsOn;
            int n4 = pull ? 4 : 3, col = 0;
            float by = top + 5 * step + 1, bw = (glass.width - 12 - 4 * (n4 - 1)) / n4;
            if (GlassButton(new Rect(x0 + col++ * (bw + 4), by, bw, step - 3), "LEVEL", true)) EditPoint(k => { k.bankDeg = 0; k.g = 1; return k; });
            if (pull && GlassButton(new Rect(x0 + col++ * (bw + 4), by, bw, step - 3), "MAX PULL", true)) SetG(avail);
            if (GlassButton(new Rect(x0 + col++ * (bw + 4), by, bw, step - 3), "DELETE", at >= 0)) DeleteMarkAtSlider();
            if (GlassButton(new Rect(x0 + col++ * (bw + 4), by, bw, step - 3), "CLEAR", marks)) ClearMarks();
        }

        /// <summary>A button drawn on the MFD's glass: its words in a thin green box, dim when it can't be pressed. True when pressed.</summary>
        bool GlassButton(Rect r, string text, bool enabled)
        {
            Color c = enabled ? MfdGreen : new Color(MfdGreen.r, MfdGreen.g, MfdGreen.b, 0.35f);
            Fill(new Rect(r.x, r.y, r.width, 1), c); Fill(new Rect(r.x, r.yMax - 1, r.width, 1), c);
            Fill(new Rect(r.x, r.y, 1, r.height), c); Fill(new Rect(r.xMax - 1, r.y, 1, r.height), c);
            var st = Derive(mfdText, "time.button");
            st.fontSize = 10; st.alignment = TextAnchor.MiddleCenter; st.wordWrap = false;
            st.normal.textColor = c;
            GUI.Label(r, text, st);
            return enabled && !controlsLocked && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }
    }
}
