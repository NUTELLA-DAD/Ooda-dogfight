using System;
using System.Collections.Generic;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The Cloud Duel's head-up display: one cluster of green symbols round the middle of the overview, laid out like a
    /// fighter's head-up display, so everything about your own plane is read without looking away from the fight. A
    /// speed tape stands left of centre (with marks for corner speed and for the speed the plan ends the turn at) and a
    /// height tape right of centre (with marks for the bandit's height and the plan's). Across the top, between them,
    /// are the four weapon buttons and one line for your turn. Under the speed tape are a few short rows on what you
    /// are shooting with; under the height tape, the bandit's range, turn and live weapon, and the MAX PULL and FLY
    /// TURN buttons. Nothing sits in the screen's corners, and nothing about either plane floats in the world; what
    /// stays out there only means something at a place (the enemy's cone, your path, the gun funnel and its verdict).
    /// Green is the colour of it all; amber and red are kept for warnings and for the bandit. F6 (or a click on the
    /// detailed view's corner card) swaps this for the detailed view: the card, the words under the planes, no cluster.
    /// </summary>
    public partial class TurnBattle
    {
        // ---------- the head-up display's numbers ----------

        /// <summary>The tapes: how wide, and how tall at least and at most (points).</summary>
        const float HudTapeW = 58f, HudTapeMinH = 170f, HudTapeMaxH = 300f;
        /// <summary>
        /// The cluster: its half width as a share of the screen's and in points at most (the tapes are its two sides),
        /// how far down the screen it starts at least, how far under the panels at the top centre, and how much room is
        /// left between the tapes' feet and the stick's top for the rows and buttons under them (points).
        /// </summary>
        const float HudHalfShare = 0.29f, HudHalfMax = 470f, HudTopMin = 160f, HudUnderPanels = 70f, HudUnderTapes = 250f;
        /// <summary>The height of one row of words under a tape (points).</summary>
        const float HudRowH = 19f;
        /// <summary>The cluster's green, and how strong its fainter parts are (the scale's ticks and numbers, the buttons not picked).</summary>
        static readonly Color HudGreen = new Color(0.36f, 1f, 0.48f, 1f);
        const float HudDimAlpha = 0.6f;
        static Color HudDim => new Color(HudGreen.r, HudGreen.g, HudGreen.b, HudDimAlpha);
        /// <summary>The speed tape shows this many knots either side of your speed, a tick every HudKtTick, a number every second tick.</summary>
        const double HudKtSpan = 100, HudKtTick = 20;
        /// <summary>The height tape shows this many feet either side of your height, a tick every HudFtTick, a number every second tick.</summary>
        const double HudFtSpan = 1000, HudFtTick = 200;
        /// <summary>How dark the plates behind the tapes are (alpha): just enough for green to read over bright cloud.</summary>
        const float HudPlateAlpha = 0.3f;

        /// <summary>The head-up display is drawn: the Cloud Duel's lean screen (not its detailed view).</summary>
        bool DuelHudOn => cloudDuel && !Ooda.App.Progress.HudDetail;

        /// <summary>A mark beside a tape: a value on its scale, a word for it, and its colour.</summary>
        struct HudMark { public double value; public string word; public Color colour; }
        readonly List<HudMark> hudMarks = new List<HudMark>(3);

        /// <summary>Where the two tapes stand: left and right of centre, from under the top panels down toward the cockpit.</summary>
        void HudTapeRects(float sw, out Rect speed, out Rect height)
        {
            float half = Mathf.Min(sw * HudHalfShare, HudHalfMax), top = Mathf.Max(HudTopMin, topCentreBottom + HudUnderPanels);
            float h = Mathf.Clamp(ctl.stickTop - top - HudUnderTapes, HudTapeMinH, HudTapeMaxH);
            speed = new Rect(sw / 2f - half, top, HudTapeW, h);
            height = new Rect(sw / 2f + half - HudTapeW, top, HudTapeW, h);
        }

        /// <summary>
        /// Where MAX PULL and FLY TURN go on the lean screen: under the height tape and the bandit's rows, in from the
        /// corner (its width is the buttons'; MAX PULL sits at its top and FLY TURN under it).
        /// </summary>
        Rect DuelHudActionsRect(float sw)
        {
            HudTapeRects(sw, out _, out Rect height);
            const float w = 236f;
            return new Rect(height.xMax - w, height.yMax + 14f + 3 * HudRowH + 8f, w, 40f + 48f);
        }

        /// <summary>The head-up display, while planning (called from CloudDuelGui). It draws the board's words too.</summary>
        void DuelHudGui(float sw, float sh)
        {
            BoardSizes();
            ChessboardGui(sw, sh, Rect.zero);
            var me = battle.planes[0];
            bool haveEnd = preview != null && preview.frames != null && preview.frames.Length > 0 && preview.frames[0] != null && preview.frames[0].Length > 1;
            HudTapeRects(sw, out Rect speedTape, out Rect heightTape);

            // speed, left of centre: corner speed, and where the plan leaves you
            hudMarks.Clear();
            hudMarks.Add(new HudMark { value = boardCornerKias, word = "CORNER", colour = HudGreen });
            if (haveEnd) hudMarks.Add(new HudMark { value = FrameKias(preview.frames[0][preview.FrameCount - 1]), word = "END", colour = HudGreen });
            HudTape(speedTape, me.Kias, HudKtSpan, HudKtTick, "KT", HudGreen, false);

            // height, right of centre: the bandit's (while you can see it), and where the plan leaves you
            hudMarks.Clear();
            int foe = OodaFoe();
            bool foeSeen = foe >= 0 && !battle.Out(foe) && !HiddenFromMe(foe);
            if (foeSeen) hudMarks.Add(new HudMark { value = battle.planes[foe].AltFt, word = "BANDIT", colour = ChessRed });
            if (haveEnd) hudMarks.Add(new HudMark { value = preview.frames[0][preview.FrameCount - 1].pos.z, word = "END", colour = HudGreen });
            HudTape(heightTape, me.AltFt, HudFtSpan, HudFtTick, "FT", HudGreen, true);

            // across the top, between the tapes: the four weapon buttons, and under them one line for your turn (the
            // rate, the radius, and how much wider than your tightest) or, while you change weapons, the warning of it
            float rowW = WeaponSets.Count * WeaponBtnW + (WeaponSets.Count - 1) * WeaponBtnGap;
            weaponRowX = sw / 2f - rowW / 2f; weaponRowY = speedTape.y;
            WeaponButtonsGui();
            var mid = Kept(small, "DuelHud.Mid", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; g.fontSize = 14; g.clipping = TextClipping.Overflow; });
            double rate = TurnGrid.RateDps(me.numbers, me.Kias, me.AltFt, me.systems.LiftFactor);
            double radius = TurnGrid.RadiusFt(me.numbers, me.Kias, me.AltFt, me.systems.LiftFactor);
            string turn = $"TURNS {rate:F0}°/S";
            if (!double.IsInfinity(radius) && boardSquareFt > 0)
            {
                double wider = (radius / boardSquareFt - 1) * 100;
                turn += $"   ·   RADIUS {radius:N0} FT{(wider < TightestWithinPct ? "" : $" (+{wider:F0}%)")}";
            }
            bool changing = PendingSet != null;
            if (changing) turn = $"CHANGING TO {WeaponSets.Name(PendingSet.Value)}: NOTHING FIRES THIS TURN";
            mid.normal.textColor = changing ? ChessAmber : HudGreen;
            float midY = weaponRowY + (DuelSets ? WeaponBtnH + 6f : 0f);
            Shadow(new Rect(sw / 2f - 300f, midY, 600f, 20f), turn, mid);

            // under the speed tape: what you are shooting with. The guns' heat, the flares and chaff, then the state
            // of the live weapon (how many of each are left is on the weapon buttons).
            hudRows.Clear();
            Color gunColour = HudGreen;
            if (battle.gunHeatLimit) { string heat = GunHeatWords(out gunColour); hudRows.Add((heat, gunColour == ChessCream ? HudGreen : gunColour)); }
            else hudRows.Add(($"GUN {battle.ammo[0]:F1} s", battle.ammo[0] > 0 ? HudGreen : ChessRed));
            string decoys = battle.combat[0].flares > 0 ? $"FLR {battle.flares[0]}" : "";
            if (battle.dopplerRadar) decoys += (decoys.Length > 0 ? "   ·   " : "") + $"CHF {battle.chaff[0]}";
            if (decoys.Length > 0) hudRows.Add((decoys, HudGreen));
            bool sun = battle.missiles[0] > 0 && Seeker.SunInCone(battle.sunDir, me.Forward);
            if ((!DuelSets || LiveSet == WeaponSet.Heat) && battle.combat[0].missiles > 0)
            {
                string msl = battle.missiles[0] <= 0 ? "NO MISSILES LEFT"
                           : plan.missile ? $"MISSILE FIRES {plan.missileAt:F0} s IN  (G)"
                           : battle.IrLocked(0) ? "MISSILE LOCKED  (G: arm)"
                           : battle.turn < HintTurns ? "MISSILE SAFE  (G: arm · I: infrared)" : "MISSILE SAFE  (G)";
                hudRows.Add((msl, plan.missile ? (sun ? ChessAmber : HudGreen) : HudDim));
                if (sun) hudRows.Add(("SUN IN SEEKER", ChessAmber));
            }
            else if (DuelSets && LiveSet == WeaponSet.Radar && battle.dopplerRadar)
            {
                // the radar's own word (ON, LOCK, OFF...) is the first piece of the radar words (TurnBattle.DuelRadar)
                string[] pieces = DuelRadarWords().Split('·');
                string state = pieces.Length > 1 ? pieces[1].Trim() : "RDR";
                hudRows.Add(($"{state}   ·   {(plan.radarMissile ? "FOX3 ARMED  (J)" : "FOX3 SAFE  (J)")}", plan.radarMissile ? HudGreen : HudDim));
            }
            else if (DuelSets && LiveSet == WeaponSet.Harm)
                hudRows.Add((plan.harm ? "HARM ARMED  (K)" : "HARM SAFE  (K)", plan.harm ? HudGreen : HudDim));
            var left = Kept(small, "DuelHud.RowLeft", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleLeft; g.wordWrap = false; g.fontSize = 13; g.clipping = TextClipping.Overflow; });
            for (int k = 0; k < hudRows.Count; k++)
            {
                left.normal.textColor = hudRows[k].colour;
                Shadow(new Rect(speedTape.x, speedTape.yMax + 14f + k * HudRowH, 320f, HudRowH), hudRows[k].text, left);
            }

            // under the height tape: the bandit. Its range, its turn rate and the weapon it has live, in its red; they
            // used to float under it in the world. (How far above or below you it is, is the tape's BANDIT mark.)
            hudRows.Clear();
            if (foe >= 0 && !battle.Out(foe))
            {
                if (!foeSeen) hudRows.Add(("BANDIT IN CLOUD", ChessRed));
                else
                {
                    var them = battle.planes[foe];
                    hudRows.Add(($"BANDIT {(them.state.pos - me.state.pos).Length:N0} FT", ChessRed));
                    hudRows.Add(($"TURNS {TurnGrid.RateDps(them.numbers, them.Kias, them.AltFt, them.systems.LiftFactor):F0}°/S", ChessRed));
                    if (DuelSets && foe < battle.weaponSet.Length) hudRows.Add(($"HAS {WeaponSets.Name(battle.weaponSet[foe])} LIVE", ChessRed));
                }
            }
            var right = Kept(small, "DuelHud.RowRight", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleRight; g.wordWrap = false; g.fontSize = 13; g.clipping = TextClipping.Overflow; });
            for (int k = 0; k < hudRows.Count; k++)
            {
                right.normal.textColor = hudRows[k].colour;
                Shadow(new Rect(heightTape.xMax - 320f, heightTape.yMax + 14f + k * HudRowH, 320f, HudRowH), hudRows[k].text, right);
            }
        }

        /// <summary>The rows of words under a tape this frame: the words and their colour.</summary>
        readonly List<(string text, Color colour)> hudRows = new List<(string, Color)>(4);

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
            // (a style for each side: the shadow under the words is a kept copy of the style, so its side must never change)
            var word = rightEdge
                ? Kept(small, "DuelHud.WordRight", g => { g.fontStyle = FontStyle.Bold; g.wordWrap = false; g.fontSize = 12; g.clipping = TextClipping.Overflow; g.alignment = TextAnchor.MiddleRight; })
                : Kept(small, "DuelHud.WordLeft", g => { g.fontStyle = FontStyle.Bold; g.wordWrap = false; g.fontSize = 12; g.clipping = TextClipping.Overflow; g.alignment = TextAnchor.MiddleLeft; });
            Fill(r, new Color(0.06f, 0.08f, 0.05f, HudPlateAlpha));
            float perUnit = r.height / (float)(2 * span);
            float inner = rightEdge ? r.x : r.xMax;   // the side toward the middle of the screen: the ticks stand on it
            num.normal.textColor = HudDim;
            num.alignment = rightEdge ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            int first = (int)Math.Ceiling((value - span) / tick), last = (int)Math.Floor((value + span) / tick);
            for (int k = first; k <= last; k++)
            {
                double v = k * tick;
                if (v < 0) continue;
                float ty = r.center.y - (float)(v - value) * perUnit;
                bool numbered = k % 2 == 0;
                float len = numbered ? 10f : 5f;
                Fill(new Rect(rightEdge ? inner : inner - len, ty - 0.5f, len, 1f), HudDim);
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
