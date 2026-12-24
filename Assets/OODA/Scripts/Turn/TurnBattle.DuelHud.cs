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
    /// It is drawn as a real fighter's is, in thin green lines and figures on the sky with a slight glow (TurnBattle.HudStroke.cs).
    /// Green is the colour of it all; amber and red are kept for what needs attention and for the bandit. F6 (or a click on the
    /// detailed view's corner card) swaps this for the detailed view: the card, the words under the planes, no cluster.
    /// </summary>
    public partial class TurnBattle
    {
        // ---------- the head-up display's numbers ----------

        /// <summary>The tapes: how wide, and how tall at least and at most (points).</summary>
        const float HudTapeW = 58f, HudTapeMinH = 170f, HudTapeMaxH = 640f;
        /// <summary>The tapes' spans below are for a tape this tall (points); a taller tape shows more in proportion, so its ticks keep their spacing.</summary>
        const float HudTapeSpanH = 300f;
        /// <summary>How many rows of words there is room for under the height tape (the bandit's).</summary>
        const int HudRightRows = 4;
        /// <summary>
        /// The two columns: how far each tape's outer edge is from the middle of the screen, as a share of its width and
        /// in points at most; how far down the screen they start at least, and how far under the panels at the top
        /// centre; and how far above the screen's foot the left column (the tape, its rows, the weapon buttons) ends.
        /// </summary>
        const float HudHalfShare = 0.33f, HudHalfMax = 540f, HudTopMin = 120f, HudUnderPanels = 30f, HudColumnFoot = 20f;
        /// <summary>How many rows of words there is room for under the speed tape.</summary>
        const int HudLeftRows = 3;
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

        /// <summary>
        /// The head-up display is drawn: the lean screen, not the detailed view with its painted cockpit (F6 swaps the
        /// two, and the choice is kept). It is the screen of the Cloud Duel and of every other dogfight. Two fights keep
        /// the cockpit: the tutorial, whose lessons point at the cockpit's parts, and a bomber you fly by hand, whose
        /// screens are its gunners'.
        /// </summary>
        bool DuelHudOn => !Ooda.App.Progress.HudDetail && (cloudDuel || LeanElsewhere);
        /// <summary>A fight other than the Cloud Duel that the lean screen can show.</summary>
        bool LeanElsewhere => battle != null && !tutorial && !IsManualBomber(0);

        /// <summary>A mark beside a tape: a value on its scale, a word for it, and its colour.</summary>
        struct HudMark { public double value; public string word; public Color colour; }
        readonly List<HudMark> hudMarks = new List<HudMark>(3);

        /// <summary>
        /// Where the two tapes stand: left and right of centre, from under the top panels down to the bottom panel's
        /// buttons, less the room for the rows of words under each (the weapon buttons are on the weapons screen).
        /// </summary>
        void HudTapeRects(float sw, float sh, out Rect speed, out Rect height)
        {
            float half = Mathf.Min(sw * HudHalfShare, HudHalfMax), top = Mathf.Max(HudTopMin, topCentreBottom + HudUnderPanels);
            // they end over the bottom panel and its row of buttons (or over the screen's foot, with no panel)
            float foot = hudPanel.height > 0 ? hudPanel.y - HudActionH - 20f : sh - HudColumnFoot;
            float h = Mathf.Clamp(foot - top - 14f - HudLeftRows * HudRowH, HudTapeMinH, HudTapeMaxH);
            float hr = Mathf.Clamp(foot - top - 14f - HudRightRows * HudRowH, HudTapeMinH, HudTapeMaxH);
            speed = new Rect(sw / 2f - half, top, HudTapeW, h);
            height = new Rect(sw / 2f + half - HudTapeW, top, HudTapeW, hr);
        }

        /// <summary>The head-up display, while planning (called from CloudDuelGui). It draws the board's words too.</summary>
        void DuelHudGui(float sw, float sh)
        {
            BoardSizes();
            ChessboardGui(sw, sh, Rect.zero);
            var me = battle.planes[0];
            bool haveEnd = preview != null && preview.frames != null && preview.frames.Length > 0 && preview.frames[0] != null && preview.frames[0].Length > 1;
            HudTapeRects(sw, sh, out Rect speedTape, out Rect heightTape);

            // speed, left of centre: corner speed, and where the plan leaves you
            hudMarks.Clear();
            hudMarks.Add(new HudMark { value = boardCornerKias, word = "CORNER", colour = HudGreen });
            if (haveEnd) hudMarks.Add(new HudMark { value = FrameKias(preview.frames[0][preview.FrameCount - 1]), word = "END", colour = HudGreen });
            HudTape(speedTape, me.Kias, HudKtSpan * speedTape.height / HudTapeSpanH, HudKtTick, "KT", HudGreen, false);

            // height, right of centre: the bandit's (while you can see it), and where the plan leaves you
            hudMarks.Clear();
            int foe = OodaFoe();
            bool foeSeen = foe >= 0 && !battle.Out(foe) && !HiddenFromMe(foe);
            // The bandit's numbers are your radar's to give: they show only while it is on (with the radar missiles
            // live) and the bandit is in sight or tracked. On guns, heat-seekers or the HARM you have its plane to look at.
            bool foeKnown = foe >= 0 && !battle.Out(foe) && (battle.dopplerRadar ? RadarOnNow(0) && (foeSeen || battle.radarTrack[0] == foe) : foeSeen);
            if (foeKnown) hudMarks.Add(new HudMark { value = battle.planes[foe].AltFt, word = "BANDIT", colour = ChessRed });
            if (haveEnd) hudMarks.Add(new HudMark { value = preview.frames[0][preview.FrameCount - 1].pos.z, word = "END", colour = HudGreen });
            HudTape(heightTape, me.AltFt, HudFtSpan * heightTape.height / HudTapeSpanH, HudFtTick, "FT", HudGreen, true);

            // across the top, under the OODA panel: the heading tape (TurnBattle.HudStroke.cs)
            HudHeadingTape(sw / 2f, topCentreBottom + 14f, (Math.Atan2(me.Forward.x, me.Forward.y) * 180 / Math.PI + 360) % 360);

            // your turn: the rate, the radius, and how much wider than your tightest (the first row under the speed tape)
            double rate = TurnGrid.RateDps(me.numbers, me.Kias, me.AltFt, me.systems.LiftFactor);
            double radius = TurnGrid.RadiusFt(me.numbers, me.Kias, me.AltFt, me.systems.LiftFactor);
            // (the G is what the plan asks for at the turn's start; a real head-up display has it by the speed)
            string turn = $"G {plan.StateAt(0).g:F1}  ·  {rate:F0}°/S";
            if (!double.IsInfinity(radius) && boardSquareFt > 0)
            {
                double wider = (radius / boardSquareFt - 1) * 100;
                turn += $"  ·  R {radius:N0} FT{(wider < TightestWithinPct ? "" : $" (+{wider:F0}%)")}";
            }

            // under the speed tape: what you are shooting with. The guns' heat, the flares and chaff, then the state
            // of the live weapon (how many of each are left is on the weapon buttons).
            hudRows.Clear();
            if (PendingSet != null) hudRows.Add(($"CHANGING TO {WeaponSets.Name(PendingSet.Value)}: NOTHING FIRES", ChessAmber));
            else hudRows.Add((turn, HudGreen));
            Color gunColour = HudGreen;
            if (battle.gunHeatLimit) { string heat = GunHeatWords(out gunColour); hudRows.Add((heat, gunColour == ChessCream ? HudGreen : gunColour)); }
            else hudRows.Add(($"GUN {battle.ammo[0]:F1} s", battle.ammo[0] > 0 ? HudGreen : ChessRed));
            // (flares are on their button and whether the weapon is armed is on ARM / FIRE, so neither has a row)
            // (and the chaff is counted on the weapons screen)
            bool heatLive = (!DuelSets || LiveSet == WeaponSet.Heat) && battle.missiles[0] > 0;
            if (heatLive && Seeker.SunInCone(battle.sunDir, me.Forward)) hudRows.Add(("SUN IN SEEKER", ChessAmber));
            else if (heatLive && battle.IrLocked(0)) hudRows.Add(("IR LOCKED", HudGreen));
            else if (DuelSets && LiveSet == WeaponSet.Radar && battle.dopplerRadar)
            {
                // the radar's own word (ON, LOCK, OFF...) is the first piece of the radar words (TurnBattle.DuelRadar)
                string[] pieces = DuelRadarWords().Split('·');
                hudRows.Add((pieces.Length > 1 ? pieces[1].Trim() : "RDR", HudGreen));
            }
            var left = Kept(small, "DuelHud.RowLeft", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleLeft; g.wordWrap = false; g.fontSize = 13; g.clipping = TextClipping.Overflow; });
            for (int k = 0; k < hudRows.Count; k++)
            {
                left.normal.textColor = hudRows[k].colour;
                HudWords(new Rect(speedTape.x, speedTape.yMax + 14f + k * HudRowH, 320f, HudRowH), hudRows[k].text, left);
            }

            // under the height tape: the bandit, while your radar gives it. Its range, its turn rate and the weapon it has
            // live, in its red. (How far above or below you it is, is the tape's BANDIT mark.)
            hudRows.Clear();
            if (foeKnown)
            {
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
                HudWords(new Rect(heightTape.xMax - 320f, heightTape.yMax + 14f + k * HudRowH, 320f, HudRowH), hudRows[k].text, right);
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
            // no plate: the scale is a line down the side toward the middle of the screen, with its ticks and numbers
            // outside it, straight on the sky
            float perUnit = r.height / (float)(2 * span);
            float inner = rightEdge ? r.x : r.xMax;   // the side toward the middle of the screen: the scale's line
            HudLine(new Rect(inner - 0.5f, r.y, 1f, r.height), HudDim);
            var numSide = rightEdge
                ? Kept(small, "DuelHud.NumRight", g => { g.wordWrap = false; g.fontSize = 11; g.clipping = TextClipping.Overflow; g.alignment = TextAnchor.MiddleLeft; })
                : Kept(small, "DuelHud.NumLeft", g => { g.wordWrap = false; g.fontSize = 11; g.clipping = TextClipping.Overflow; g.alignment = TextAnchor.MiddleRight; });
            numSide.normal.textColor = HudGreen;
            int first = (int)Math.Ceiling((value - span) / tick), last = (int)Math.Floor((value + span) / tick);
            for (int k = first; k <= last; k++)
            {
                double v = k * tick;
                if (v < 0) continue;
                float ty = r.center.y - (float)(v - value) * perUnit;
                bool numbered = k % 2 == 0;
                float len = numbered ? 10f : 5f;
                HudLine(new Rect(rightEdge ? inner : inner - len, ty - 0.5f, len, 1f), HudDim);
                // the number, unless the box in the middle is over it
                if (numbered && Mathf.Abs(ty - r.center.y) > 18f)
                    HudWords(rightEdge ? new Rect(inner + 14f, ty - 8f, r.width - 14f, 16f) : new Rect(r.x, ty - 8f, r.width - 14f, 16f), v.ToString("N0"), numSide);
            }
            // the value now, in a box across the middle with a point toward the scale, and the unit over the top
            var mid = new Rect(rightEdge ? inner + 8f : r.x - 10f, r.center.y - 13f, r.width + 2f, 26f);
            Fill(mid, new Color(0.02f, 0.06f, 0.03f, 0.35f));
            HudBox(mid, valueColour);
            HudLine(new Rect(rightEdge ? inner : mid.xMax, r.center.y - 0.5f, 8f, 1f), valueColour);
            box.normal.textColor = valueColour;
            HudWords(mid, value.ToString("N0"), box);
            num.alignment = TextAnchor.MiddleCenter;
            num.normal.textColor = HudDim;
            GUI.Label(new Rect(r.x, r.y - 16f, r.width, 16f), unit, num);
            // the marks, on the side toward the middle; a second mark that would sit on the first moves down a line
            float lastY = float.NegativeInfinity;
            foreach (var m in hudMarks)
            {
                float my = Mathf.Clamp(r.center.y - (float)(m.value - value) * perUnit, r.y, r.yMax);
                HudLine(new Rect(rightEdge ? inner - 8f : inner, my - 1f, 8f, 2f), m.colour);
                float wy = Mathf.Abs(my - lastY) < 15f ? lastY + 15f : my;
                lastY = wy;
                word.normal.textColor = m.colour;
                string text = $"{m.word} {(m.value - value).ToString("+#,0;-#,0;0")}";
                HudWords(new Rect(rightEdge ? inner - 12f - 160f : inner + 12f, wy - 9f, 160f, 18f), text, word);
            }
        }
    }
}
