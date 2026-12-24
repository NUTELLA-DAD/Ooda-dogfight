using System;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// How the Cloud Duel's head-up display is drawn: like a real fighter's, as thin bright green lines and figures
    /// straight on the sky with a slight glow, and no dark plates behind them. A line is a thin bright core over a
    /// wider faint copy of itself (the glow); words are the same, over a thin dark edge so they still read against a
    /// bright cloud. Also here: the heading tape across the top. Green is the colour of everything that is simply so;
    /// amber and red are kept for what needs your attention.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>The glow: how far it spreads past a line (points) and how strong it is beside the line itself.</summary>
        const float HudGlowSpread = 1.5f, HudGlowAlpha = 0.22f;
        /// <summary>The glow round words: how far the faint copies sit from the words (points) and how strong each is.</summary>
        const float HudTextGlowOff = 1f, HudTextGlowAlpha = 0.2f;
        /// <summary>The heading tape: its width and height (points), how many degrees it shows either side of your heading, and a tick every this many degrees.</summary>
        const float HudHeadingW = 300f, HudHeadingH = 20f;
        const float HudHeadingSpanDeg = 35f, HudHeadingTickDeg = 5f;

        /// <summary>
        /// The y under everything at the top centre, for warnings that stack below it: the top panel's foot, and on
        /// the lean screen the heading tape under that.
        /// </summary>
        float TopCentreClear => Mathf.Max(8f, topCentreBottom) + (DuelHudOn ? 14f + HudHeadingH + 6f : 0f);

        /// <summary>A line of the head-up display (a thin rectangle): its glow, then itself.</summary>
        static void HudLine(Rect r, Color c)
        {
            Fill(new Rect(r.x - HudGlowSpread, r.y - HudGlowSpread, r.width + 2 * HudGlowSpread, r.height + 2 * HudGlowSpread), new Color(c.r, c.g, c.b, c.a * HudGlowAlpha));
            Fill(r, c);
        }

        /// <summary>The outline of a box, in head-up display lines.</summary>
        static void HudBox(Rect r, Color c)
        {
            HudLine(new Rect(r.x, r.y, r.width, 1), c); HudLine(new Rect(r.x, r.yMax - 1, r.width, 1), c);
            HudLine(new Rect(r.x, r.y, 1, r.height), c); HudLine(new Rect(r.xMax - 1, r.y, 1, r.height), c);
        }

        /// <summary>
        /// Words of the head-up display: a thin dark edge (so they read on a bright cloud), a glow in their own colour,
        /// then the words. The style must keep one alignment for life (the copies under it are kept styles).
        /// </summary>
        static void HudWords(Rect r, string text, GUIStyle style)
        {
            Color c = style.normal.textColor;
            var dark = Derive(style, "HudStroke.dark");
            dark.normal.textColor = new Color(0, 0, 0, 0.7f * c.a);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, dark);
            var glow = Derive(style, "HudStroke.glow");
            glow.normal.textColor = new Color(c.r, c.g, c.b, c.a * HudTextGlowAlpha);
            float o = HudTextGlowOff;
            GUI.Label(new Rect(r.x - o, r.y, r.width, r.height), text, glow); GUI.Label(new Rect(r.x + o, r.y, r.width, r.height), text, glow);
            GUI.Label(new Rect(r.x, r.y - o, r.width, r.height), text, glow); GUI.Label(new Rect(r.x, r.y + o, r.width, r.height), text, glow);
            GUI.Label(r, text, style);
        }

        static readonly string[] HudCompass = { "N", "E", "S", "W" };

        /// <summary>
        /// The heading tape, centred on x with its top at y: the compass sliding past a caret, a tick every five
        /// degrees, a number every ten in tens of degrees as on a real one (09 is east, 27 west; the four points by
        /// letter), and your heading in a box under the caret.
        /// </summary>
        void HudHeadingTape(float x, float y, double headingDeg)
        {
            var num = Kept(small, "HudStroke.HeadNum", g => { g.wordWrap = false; g.fontSize = 11; g.fontStyle = FontStyle.Bold; g.clipping = TextClipping.Overflow; g.alignment = TextAnchor.UpperCenter; });
            var box = Kept(small, "HudStroke.HeadBox", g => { g.wordWrap = false; g.fontSize = 13; g.fontStyle = FontStyle.Bold; g.clipping = TextClipping.Overflow; g.alignment = TextAnchor.MiddleCenter; });
            float perDeg = HudHeadingW / (2 * HudHeadingSpanDeg);
            HudLine(new Rect(x - HudHeadingW / 2, y, HudHeadingW, 1), HudDim);
            int first = Mathf.CeilToInt(((float)headingDeg - HudHeadingSpanDeg) / HudHeadingTickDeg), last = Mathf.FloorToInt(((float)headingDeg + HudHeadingSpanDeg) / HudHeadingTickDeg);
            num.normal.textColor = HudGreen;
            for (int k = first; k <= last; k++)
            {
                float deg = k * HudHeadingTickDeg, tx = x + (deg - (float)headingDeg) * perDeg;
                int whole = ((Mathf.RoundToInt(deg) % 360) + 360) % 360;
                bool ten = whole % 10 == 0;
                HudLine(new Rect(tx - 0.5f, y, 1, ten ? 7 : 4), HudDim);
                if (!ten || Mathf.Abs(tx - x) < 22f) continue;   // (the box in the middle is over these)
                HudWords(new Rect(tx - 20, y + 7, 40, 13), whole % 90 == 0 ? HudCompass[whole / 90] : (whole / 10).ToString("00"), num);
            }
            // the caret and your heading
            HudLine(new Rect(x - 0.5f, y - 6, 1, 6), HudGreen);
            var mid = new Rect(x - 21, y + 5, 42, 17);
            Fill(mid, new Color(0.02f, 0.06f, 0.03f, 0.35f));
            HudBox(mid, HudGreen);
            box.normal.textColor = HudGreen;
            int h = ((Mathf.RoundToInt((float)headingDeg) % 360) + 360) % 360;
            HudWords(mid, h.ToString("000"), box);
        }
    }
}
