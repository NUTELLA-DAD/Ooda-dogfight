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
    }
}
