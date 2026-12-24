using System;
using System.Collections.Generic;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The Cloud Duel's head-up display: your own numbers at fixed places round the edge of the overview, so your eyes
    /// stay on the fight in the middle. A speed tape down the left edge (with marks for corner speed and for the speed
    /// the plan ends the turn at), a height tape down the right (with marks for the bandit's height and the plan's), one
    /// line for your turn at the bottom centre, and one small block for what you have left to shoot at the bottom left.
    /// Nothing about your own plane floats in the world any more; what stays out there only means something at a place
    /// (the enemy's cone and its words, your path, the gun funnel and its verdict). The detailed view (a click on the
    /// corner card) goes back to the card and the words under your plane, without the tapes.
    /// </summary>
    public partial class TurnBattle
    {
        // ---------- the head-up display's numbers ----------

        /// <summary>The tapes: how wide and how tall at most (points), and how far in from the screen's edge.</summary>
        const float HudTapeW = 58f, HudTapeMaxH = 280f, HudTapeInset = 16f;
        /// <summary>How far above the stick's top the tapes stop (points), leaving room for the buttons and words down there.</summary>
        const float HudTapeAboveStick = 150f;
        /// <summary>The speed tape shows this many knots either side of your speed, a tick every HudKtTick, a number every second tick.</summary>
        const double HudKtSpan = 100, HudKtTick = 20;
        /// <summary>The height tape shows this many feet either side of your height, a tick every HudFtTick, a number every second tick.</summary>
        const double HudFtSpan = 1000, HudFtTick = 200;
        /// <summary>How dark the plates behind the tapes and lines are (alpha): enough to read over bright cloud, no more.</summary>
        const float HudPlateAlpha = 0.42f;

        /// <summary>The head-up display is drawn: the Cloud Duel's lean screen (not its detailed view).</summary>
        bool DuelHudOn => cloudDuel && !Ooda.App.Progress.HudDetail;

        /// <summary>A mark beside a tape: a value on its scale, a word for it, and its colour.</summary>
        struct HudMark { public double value; public string word; public Color colour; }
        readonly List<HudMark> hudMarks = new List<HudMark>(3);

        /// <summary>The head-up display, while planning (called from CloudDuelGui). It draws the board's words too, kept off its own turn line.</summary>
        void DuelHudGui(float sw, float sh)
        {
            BoardSizes();
            var me = battle.planes[0];
            bool haveEnd = preview != null && preview.frames != null && preview.frames.Length > 0 && preview.frames[0] != null && preview.frames[0].Length > 1;
            var fit = TurnGrid.FitOf(me.Kias, boardCornerKias);
            Color fitColour = fit == TurnGrid.Fit.Corner ? circleCorner : fit == TurnGrid.Fit.Fast ? circleFast : circleSlow;

            // the tapes stand in the clear sky between the top panels and the cockpit, centred in it
            float top = 96f, bottom = Mathf.Max(top + 120f, ctl.stickTop - HudTapeAboveStick);
            float h = Mathf.Min(HudTapeMaxH, bottom - top), y = (top + bottom - h) / 2f;

            // speed, down the left edge: corner speed, and where the plan leaves you
            hudMarks.Clear();
            hudMarks.Add(new HudMark { value = boardCornerKias, word = "CORNER", colour = circleCorner });
            if (haveEnd) hudMarks.Add(new HudMark { value = FrameKias(preview.frames[0][preview.FrameCount - 1]), word = "END", colour = ChessGold });
            HudTape(new Rect(HudTapeInset, y, HudTapeW, h), me.Kias, HudKtSpan, HudKtTick, "KT", fitColour, false);

            // height, down the right edge: the bandit's (while you can see it), and where the plan leaves you
            hudMarks.Clear();
            int foe = OodaFoe();
            if (foe >= 0 && !battle.Out(foe) && !HiddenFromMe(foe)) hudMarks.Add(new HudMark { value = battle.planes[foe].AltFt, word = "BANDIT", colour = ChessRed });
            if (haveEnd) hudMarks.Add(new HudMark { value = preview.frames[0][preview.FrameCount - 1].pos.z, word = "END", colour = ChessGold });
            HudTape(new Rect(sw - HudTapeInset - HudTapeW, y, HudTapeW, h), me.AltFt, HudFtSpan, HudFtTick, "FT", ChessCream, true);

            // your turn, one line at the bottom centre: the rate, the radius, and how much wider than your tightest
            var line = Kept(small, "DuelHud.Line", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; g.fontSize = 14; });
            double rate = TurnGrid.RateDps(me.numbers, me.Kias, me.AltFt, me.systems.LiftFactor);
            double radius = TurnGrid.RadiusFt(me.numbers, me.Kias, me.AltFt, me.systems.LiftFactor);
            string turn = $"TURNS {rate:F0}°/S";
            if (!double.IsInfinity(radius) && boardSquareFt > 0)
            {
                double wider = (radius / boardSquareFt - 1) * 100;
                turn += $"   ·   RADIUS {radius:N0} FT{(wider < TightestWithinPct ? "" : $" (+{wider:F0}%)")}";
            }
            line.normal.textColor = fitColour;
            float tw = line.CalcSize(new GUIContent(turn)).x + 28f;
            // one row above the overpull pill (DrawStickStatusBadge), which itself sits above last turn's miss report
            var turnRect = new Rect((sw - tw) / 2f, ctl.stickTop - MovesPanelLift - 60f - (ghostReport != null ? 30f : 0f), tw, 24f);
            ChessboardGui(sw, sh, turnRect);   // the board's words keep off this line
            Fill(turnRect, new Color(0.06f, 0.08f, 0.05f, HudPlateAlpha));
            Shadow(new Rect(turnRect.x, turnRect.y + 1f, turnRect.width, 22f), turn, line);

            // what you have left to shoot, bottom left: the guns' seconds, missiles and flares, then the missile's state
            var left = Kept(small, "DuelHud.Left", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleLeft; g.wordWrap = false; g.fontSize = 14; });
            Color gunColour = ChessCream;
            string have = battle.gunHeatLimit ? GunHeatWords(out gunColour) : $"GUN {battle.ammo[0]:F1} s";
            if (battle.combat[0].missiles > 0) have += $"   ·   MSL {battle.missiles[0]}{(battle.missiles[0] > 0 && battle.IrLocked(0) ? " · LOCKED" : "")}";
            if (battle.combat[0].flares > 0) have += $"   ·   FLR {battle.flares[0]}";
            if (battle.dopplerRadar) have += DuelRadarWords();   // radar on or off, radar missiles, chaff, the HARM (TurnBattle.DuelRadar)
            bool sun = battle.missiles[0] > 0 && Seeker.SunInCone(battle.sunDir, me.Forward);
            string msl = battle.combat[0].missiles <= 0 ? null
                       : battle.missiles[0] <= 0 ? "NO MISSILES LEFT"
                       : plan.missile ? $"MISSILE FIRES {plan.missileAt:F0} s IN  (G)"
                       : battle.turn < HintTurns ? "MISSILE SAFE  (G: arm · I: infrared)" : "MISSILE SAFE  (G)";
            if (msl != null && sun) msl += "   ·   SUN IN SEEKER";
            float bw = Mathf.Max(left.CalcSize(new GUIContent(have)).x, msl != null ? left.CalcSize(new GUIContent(msl)).x : 0f) + 20f;
            float bh = msl != null ? 46f : 26f;
            var block = new Rect(HudTapeInset, ctl.stickTop - HudTapeAboveStick + 26f, bw, bh);
            Fill(block, new Color(0.06f, 0.08f, 0.05f, HudPlateAlpha));
            left.normal.textColor = battle.gunHeatLimit ? gunColour : battle.ammo[0] > 0 ? ChessCream : ChessRed;
            Shadow(new Rect(block.x + 10f, block.y + 3f, bw, 20f), have, left);
            if (msl != null)
            {
                left.normal.textColor = plan.missile ? (sun ? ChessAmber : ChessGold) : ChessMuted;
                Shadow(new Rect(block.x + 10f, block.y + 23f, bw, 20f), msl, left);
            }
        }

        /// <summary>
        /// The guns' heat in words, for guns that overheat instead of running dry (GunHeat): how hot they are, a warning if
        /// the burst you have planned would cook them, or how long they stay dead once they have. The colour goes cream to
        /// amber as they warm, red when overheated.
        /// </summary>
        string GunHeatWords(out Color colour)
        {
            double heat = battle.gunHeat[0], lockLeft = battle.gunLockUntil[0] - battle.time;
            if (lockLeft > 0)
            {
                colour = ChessRed;
                return $"GUNS OVERHEATED  {lockLeft:F0} s";
            }
            int pct = Mathf.RoundToInt((float)(heat / GunHeat.FullSec * 100));
            bool planningNow = !replaying && (phase == Phase.Planning || phase == Phase.Thinking);
            double burst = planningNow && plan.burstEnd > plan.burstStart ? plan.burstEnd - plan.burstStart : 0;
            colour = heat >= GunHeat.FullSec * 0.6 ? ChessAmber : ChessCream;
            if (burst > 0 && heat + burst >= GunHeat.FullSec) { colour = ChessRed; return $"GUN HEAT {pct}%   THIS BURST OVERHEATS ({GunHeat.LockSec:F0} s)"; }
            return $"GUN HEAT {pct}%";
        }

        /// <summary>
        /// One tape: a scale that slides past a fixed box holding the value now, with the marks in hudMarks written on
        /// the side toward the middle of the screen. A mark off the end of the scale waits at that end. Each mark's word
        /// carries how far it is from the value now (CORNER -51), so it reads without the scale.
        /// </summary>
        void HudTape(Rect r, double value, double span, double tick, string unit, Color valueColour, bool rightEdge)
        {
            var num = Kept(small, "DuelHud.Num", g => { g.wordWrap = false; g.fontSize = 11; g.clipping = TextClipping.Overflow; });
            var box = Kept(small, "DuelHud.Box", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; g.fontSize = 16; g.clipping = TextClipping.Overflow; });
            var word = Kept(small, "DuelHud.Word", g => { g.fontStyle = FontStyle.Bold; g.wordWrap = false; g.fontSize = 12; g.clipping = TextClipping.Overflow; });
            Fill(r, new Color(0.06f, 0.08f, 0.05f, HudPlateAlpha));
            float perUnit = r.height / (float)(2 * span);
            float inner = rightEdge ? r.x : r.xMax;   // the side toward the middle of the screen: the ticks stand on it
            num.normal.textColor = ChessMuted;
            num.alignment = rightEdge ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            int first = (int)Math.Ceiling((value - span) / tick), last = (int)Math.Floor((value + span) / tick);
            for (int k = first; k <= last; k++)
            {
                double v = k * tick;
                if (v < 0) continue;
                float ty = r.center.y - (float)(v - value) * perUnit;
                bool numbered = k % 2 == 0;
                float len = numbered ? 10f : 5f;
                Fill(new Rect(rightEdge ? inner : inner - len, ty - 0.5f, len, 1f), ChessMuted);
                // the number, unless the box in the middle is over it
                if (numbered && Mathf.Abs(ty - r.center.y) > 16f) GUI.Label(new Rect(r.x + 4f, ty - 8f, r.width - 18f, 16f), v.ToString("N0"), num);
            }
            // the value now, in a box across the middle, and the unit over the top
            var mid = new Rect(r.x - 2f, r.center.y - 13f, r.width + 4f, 26f);
            Fill(mid, new Color(0.06f, 0.08f, 0.05f, 0.9f));
            Fill(new Rect(mid.x, mid.y, mid.width, 1f), valueColour); Fill(new Rect(mid.x, mid.yMax - 1f, mid.width, 1f), valueColour);
            box.normal.textColor = valueColour;
            GUI.Label(mid, value.ToString("N0"), box);
            num.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(r.x, r.y - 16f, r.width, 16f), unit, num);
            // the marks, on the side toward the middle; a second mark that would sit on the first moves down a line
            word.alignment = rightEdge ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            float lastY = float.NegativeInfinity;
            foreach (var m in hudMarks)
            {
                float my = Mathf.Clamp(r.center.y - (float)(m.value - value) * perUnit, r.y, r.yMax);
                Fill(new Rect(rightEdge ? inner - 8f : inner, my - 1.5f, 8f, 3f), m.colour);
                float wy = Mathf.Abs(my - lastY) < 15f ? lastY + 15f : my;
                lastY = wy;
                word.normal.textColor = m.colour;
                string text = $"{m.word} {(m.value - value).ToString("+#,0;-#,0;0")}";
                Shadow(new Rect(rightEdge ? inner - 12f - 160f : inner + 12f, wy - 9f, 160f, 18f), text, word);
            }
        }
    }
}
