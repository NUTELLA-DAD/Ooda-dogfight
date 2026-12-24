using Ooda.Turn.Core;
using System.Collections.Generic;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The OODA score on the Cloud Duel's lean screen: a strip at the top centre drawn as the head-up display is, in
    /// thin lines on the sky with no box. One line says what the score decides this turn (who plans first, and who
    /// sees whose move). Under it is one ruler of scores: you are a green mark over the line with your score, each
    /// enemy a red mark under it with its name and score, so two that tie do not sit on each other; further right
    /// plans later, which is better. Under that are the parts of your score that are helping (green) or hurting
    /// (amber) just now, by name; these used to float on the board by the planes. A click on the strip opens the
    /// detailed view, as F6 does.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>The strip's ruler: its width, and the height of the whole strip (points).</summary>
        const float OodaStripW = 340f, OodaStripH = 78f;

        /// <summary>The parts of your score that are not nil this frame (name and value), for the strip.</summary>
        readonly List<(string name, int value)> oodaWhyParts = new List<(string, int)>(5);

        /// <summary>The strip, with its top at y. Gives the y under it (as the panel it replaces does).</summary>
        float DuelOodaStrip(float sw, float y, int myWave, int nWaves, int lo, int hi, List<(string name, int value)> parts)
        {
            float cx = sw / 2f, x0 = cx - OodaStripW / 2f;
            var area = new Rect(x0 - 20f, y, OodaStripW + 40f, OodaStripH);
            guiRects.Add(area);
            if (GUI.Button(area, GUIContent.none, GUIStyle.none)) Ooda.App.Progress.HudDetail = !Ooda.App.Progress.HudDetail;

            // what the score decides: green when it is good for you or even, amber when they see your move
            var head = Kept(small, "OodaStrip.Head", g => { g.alignment = TextAnchor.MiddleCenter; g.fontStyle = FontStyle.Bold; g.fontSize = 14; g.wordWrap = false; g.clipping = TextClipping.Overflow; });
            string text; Color col = HudGreen;
            if (oodaWaitingWave) { text = "WAITING FOR OPPONENT"; col = HudDim; }
            else if (nWaves == 1 || myWave < 0) text = "EVEN  ·  BOTH PLAN BLIND";
            else if (myWave == nWaves - 1) text = "YOU PLAN LAST  ·  YOU SEE THEIR MOVE";
            else if (myWave == 0) { text = "YOU PLAN FIRST  ·  THEY SEE YOUR MOVE"; col = ChessAmber; }
            else { text = $"YOU PLAN {myWave + 1} OF {nWaves}"; col = ChessAmber; }
            head.normal.textColor = col;
            HudWords(new Rect(x0 - 60f, y + 2f, OodaStripW + 120f, 18f), text, head);

            // the ruler: a tick every 5, a longer one every 10
            float baseY = y + 42f;
            float X(int score) => x0 + (score - lo) / (float)Mathf.Max(1, hi - lo) * OodaStripW;
            HudLine(new Rect(x0, baseY, OodaStripW, 1f), HudDim);
            for (int s = (lo + 4) / 5 * 5; s <= hi; s += 5) HudLine(new Rect(X(s) - 0.5f, baseY - (s % 10 == 0 ? 5f : 3f), 1f, s % 10 == 0 ? 5f : 3f), HudDim);
            var mark = Kept(small, "OodaStrip.Mark", g => { g.alignment = TextAnchor.MiddleCenter; g.fontStyle = FontStyle.Bold; g.fontSize = 12; g.wordWrap = false; g.clipping = TextClipping.Overflow; });
            for (int w = 0; w < nWaves; w++)
                foreach (int wire in oodaSched.waves[w].planes)
                {
                    int l = LocalOf(wire);
                    if (l < 0 || l >= battle.Count || wire < 0 || wire >= oodaSched.scores.Length) continue;
                    int s = oodaSched.scores[wire].score;
                    bool mine = l == 0, ours = battle.side[l] == battle.side[0];
                    float px = X(s);
                    if (ours)
                    {
                        // over the line: a mark pointing down at the score
                        HudLine(new Rect(px - 0.5f, baseY - 9f, 1f, 9f), HudGreen);
                        HudLine(new Rect(px - 4f, baseY - 10f, 8f, 2f), HudGreen);
                        mark.normal.textColor = HudGreen;
                        HudWords(new Rect(px - 60f, baseY - 25f, 120f, 14f), $"{(mine ? "YOU" : CallSign(l).ToUpperInvariant())} {s}", mark);
                    }
                    else
                    {
                        // under the line, in the bandit's red
                        HudLine(new Rect(px - 0.5f, baseY + 1f, 1f, 9f), ChessRed);
                        HudLine(new Rect(px - 4f, baseY + 9f, 8f, 2f), ChessRed);
                        mark.normal.textColor = ChessRed;
                        HudWords(new Rect(px - 60f, baseY + 11f, 120f, 14f), $"{EnemyName(l).ToUpperInvariant()} {s}", mark);
                    }
                }

            // what is helping and hurting your score: side by side, centred, each in its colour
            if (parts.Count > 0)
            {
                var part = Kept(small, "OodaStrip.Part", g => { g.alignment = TextAnchor.MiddleCenter; g.fontStyle = FontStyle.Bold; g.fontSize = 11; g.wordWrap = false; g.clipping = TextClipping.Overflow; });
                const float cell = 92f;
                float px0 = cx - parts.Count * cell / 2f;
                for (int k = 0; k < parts.Count; k++)
                {
                    part.normal.textColor = parts[k].value > 0 ? HudGreen : ChessAmber;
                    HudWords(new Rect(px0 + k * cell, y + OodaStripH - 15f, cell, 14f), $"{parts[k].name.ToUpperInvariant()} {Signed(parts[k].value)}", part);
                }
            }
            return y + OodaStripH + 6f;
        }

        /// <summary>The order strip is used from this many aircraft planning, and up to this many (past that the full panel folds them into counts).</summary>
        const int OodaOrderMin = 3, OodaOrderMax = 16;
        /// <summary>The order strip: its widest (points), the widest one aircraft's slot gets, the gap between two waves, and its height.</summary>
        const float OodaOrderMaxW = 780f, OodaOrderSlotMax = 92f, OodaOrderWaveGap = 16f, OodaOrderH = 86f;

        /// <summary>
        /// The OODA strip for a fight with wingmen: a timeline of who plans when. Every aircraft has a slot, in the
        /// order they plan, left (first, blind) to right (last, seeing every move before it); the waves that plan
        /// together are set a little apart, each with its number under the line. Your side's names are over the line in
        /// green, the enemy's under it in red, each with its score. A wave that has locked in is faint; the wave
        /// planning now has a bright bracket round it, so what happens next is always the first bright thing after it.
        /// </summary>
        float DuelOodaOrder(float sw, float y, int myWave, int nWaves, int planners, List<(string name, int value)> parts)
        {
            float cx = sw / 2f;
            float slot = Mathf.Min(OodaOrderSlotMax, (Mathf.Min(OodaOrderMaxW, sw - 80f) - (nWaves - 1) * OodaOrderWaveGap) / Mathf.Max(1, planners));
            float w = planners * slot + (nWaves - 1) * OodaOrderWaveGap, x0 = cx - w / 2f;
            var area = new Rect(x0 - 20f, y, w + 40f, OodaOrderH);
            guiRects.Add(area);
            if (GUI.Button(area, GUIContent.none, GUIStyle.none)) Ooda.App.Progress.HudDetail = !Ooda.App.Progress.HudDetail;

            // what is happening now, in a line: whose wave it is, and which of how many
            var head = Kept(small, "OodaStrip.Head", g => { g.alignment = TextAnchor.MiddleCenter; g.fontStyle = FontStyle.Bold; g.fontSize = 14; g.wordWrap = false; g.clipping = TextClipping.Overflow; });
            bool mineNow = oodaWave >= 0 && oodaWave < nWaves && WaveHasMyPlane(oodaWave) && !oodaWaitingWave;
            string text; Color col = HudGreen;
            if (oodaWaitingWave) { text = "WAITING FOR OPPONENT"; col = HudDim; }
            else if (nWaves == 1) text = "ALL PLAN AT ONCE  ·  BLIND";
            else if (mineNow) text = $"YOUR SIDE PLANS NOW  ·  WAVE {oodaWave + 1} OF {nWaves}";
            else { text = $"ENEMY PLANS  ·  WAVE {Mathf.Clamp(oodaWave + 1, 1, nWaves)} OF {nWaves}"; col = HudDim; }
            head.normal.textColor = col;
            HudWords(new Rect(cx - 300f, y + 2f, 600f, 18f), text, head);

            float baseY = y + 46f;
            var name = Kept(small, "OodaOrder.Name", g => { g.alignment = TextAnchor.MiddleCenter; g.fontStyle = FontStyle.Bold; g.fontSize = 11; g.wordWrap = false; g.clipping = TextClipping.Clip; });
            var num = Kept(small, "OodaOrder.Wave", g => { g.alignment = TextAnchor.MiddleCenter; g.fontSize = 10; g.wordWrap = false; g.clipping = TextClipping.Overflow; });
            bool scores = slot >= 64f;   // (narrow slots have room for the name only)
            float x = x0;
            for (int wv = 0; wv < nWaves; wv++)
            {
                var planes = oodaSched.waves[wv].planes;
                bool done = wv < oodaWave, active = wv == oodaWave;
                float wx = x, ww = planes.Length * slot;
                float strength = done ? 0.4f : 1f;
                Color green = new Color(HudGreen.r, HudGreen.g, HudGreen.b, strength), red = new Color(ChessRed.r, ChessRed.g, ChessRed.b, strength);
                // the wave's piece of the line, and its number under the middle of it
                HudLine(new Rect(wx + 2f, baseY, ww - 4f, 1f), done ? new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.3f) : HudDim);
                foreach (int wire in planes)
                {
                    int l = LocalOf(wire);
                    if (l >= 0 && l < battle.Count && wire >= 0 && wire < oodaSched.scores.Length)
                    {
                        bool mine = l == 0, ours = battle.side[l] == battle.side[0];
                        string who = mine ? "YOU" : ours ? CallSign(l).ToUpperInvariant() : EnemyName(l).ToUpperInvariant();
                        if (scores) who += $" {oodaSched.scores[wire].score}";
                        float mx = x + slot / 2f;
                        // one of yours in the wave planning now that still has no plan from you: amber, it wants your eye
                        bool needsPlan = ours && active && !mine && battle.orders[l] == Order.YouControl && !manual.ContainsKey(battle.planes[l]);
                        name.normal.textColor = needsPlan ? ChessAmber : ours ? green : red;
                        if (ours)
                        {
                            HudLine(new Rect(mx - 0.5f, baseY - 7f, 1f, 7f), green);
                            HudWords(new Rect(x + 1f, baseY - 22f, slot - 2f, 14f), who, name);
                        }
                        else
                        {
                            HudLine(new Rect(mx - 0.5f, baseY + 1f, 1f, 7f), red);
                            HudWords(new Rect(x + 1f, baseY + 9f, slot - 2f, 14f), who, name);
                        }
                    }
                    x += slot;
                }
                // the wave planning now: a bright bracket round it (green when it is yours to plan, amber while they do)
                if (active)
                {
                    Color b = mineNow ? HudGreen : ChessAmber;
                    var box = new Rect(wx - 3f, baseY - 25f, ww + 6f, 50f);
                    HudLine(new Rect(box.x, box.y, 1f, box.height), b); HudLine(new Rect(box.xMax - 1f, box.y, 1f, box.height), b);
                    HudLine(new Rect(box.x, box.y, 6f, 1f), b); HudLine(new Rect(box.xMax - 6f, box.y, 6f, 1f), b);
                    HudLine(new Rect(box.x, box.yMax - 1f, 6f, 1f), b); HudLine(new Rect(box.xMax - 6f, box.yMax - 1f, 6f, 1f), b);
                }
                num.normal.textColor = active ? (mineNow ? HudGreen : ChessAmber) : new Color(HudGreen.r, HudGreen.g, HudGreen.b, done ? 0.35f : HudDimAlpha);
                HudWords(new Rect(wx, baseY + 25f, ww, 12f), done ? $"{wv + 1} DONE" : active ? $"{wv + 1} NOW" : $"{wv + 1}", num);
                x += OodaOrderWaveGap;
            }

            // what is helping and hurting your own score, beside the head line's foot (as on the duel's strip)
            if (parts.Count > 0)
            {
                var part = Kept(small, "OodaStrip.Part", g => { g.alignment = TextAnchor.MiddleCenter; g.fontStyle = FontStyle.Bold; g.fontSize = 11; g.wordWrap = false; g.clipping = TextClipping.Overflow; });
                const float cell = 92f;
                float px0 = cx - parts.Count * cell / 2f;
                for (int k = 0; k < parts.Count; k++)
                {
                    part.normal.textColor = parts[k].value > 0 ? HudGreen : ChessAmber;
                    HudWords(new Rect(px0 + k * cell, y + OodaOrderH - 1f, cell, 14f), $"{parts[k].name.ToUpperInvariant()} {Signed(parts[k].value)}", part);
                }
                return y + OodaOrderH + 20f;
            }
            return y + OodaOrderH + 6f;
        }
    }
}
