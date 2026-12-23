using System;
using System.Collections.Generic;
using Ooda.Flight;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The turn-circle chessboard under the Cloud Duel, while planning (Turn/Core TurnGrid). A board of light and dark
    /// squares lies flat at your height, fixed to the world so you see yourself move over it, each square one turn radius
    /// of your aircraft at corner speed: your best turn fits a 2 x 2 block. On it:
    /// - your tightest circles left and right at your speed now, green at corner speed, amber when faster (the circle
    ///   spills past the block), blue when slower (the circle hardly shrinks, but you go round slower);
    /// - each enemy's circles in thin red, and a line dropped from it to the board with how far above or below you it is;
    /// - a gold cross where your planned turn ends;
    /// - what is helping or hurting your OODA initiative score, each where it comes from: Angles on the line to the
    ///   enemy it is scored against, Energy on its drop line, and G-Strain, Damage and Sensor under your plane, green
    ///   when it helps you, red when it hurts, and not written at all when it is even (the sum is in the OODA panel).
    /// The squares are a mesh of their own (one quad each, see-through, rebuilt each frame); the lines go through the
    /// battle's line pool like every other planning line.
    /// </summary>
    public partial class TurnBattle
    {
        [Header("Chessboard (Cloud Duel)")]
        [Tooltip("Squares drawn each way from yours.")]
        public int boardHalf = 7;
        public Color boardLight = new Color(0.95f, 0.91f, 0.78f, 0.20f);
        public Color boardDark = new Color(0.10f, 0.12f, 0.08f, 0.26f);
        public Color circleCorner = new Color(0.45f, 0.96f, 0.52f, 0.95f);
        public Color circleFast = new Color(1f, 0.74f, 0.2f, 0.95f);
        public Color circleSlow = new Color(0.45f, 0.75f, 1f, 0.95f);
        public Color circleEnemy = new Color(1f, 0.32f, 0.26f, 0.45f);   // fainter than yours: they are for reference, yours are for flying

        GameObject boardObj;
        Mesh boardMesh;
        readonly List<Vector3> bv = new List<Vector3>(1024);
        readonly List<Color> bc = new List<Color>(1024);
        readonly List<int> bt = new List<int>(1536);
        readonly List<Vector3> circlePts = new List<Vector3>(65);
        double boardSquareFt, boardCornerKias;
        int boardTurn = -1;
        Battle boardFor;

        bool BoardShown => cloudDuel && battle != null && !battle.Out(0) && !briefing && !replaying;

        /// <summary>The square's size and the corner speed, worked out at the start of each turn at your height.</summary>
        void BoardSizes()
        {
            if (boardFor == battle && boardTurn == battle.turn && boardSquareFt > 0) return;
            boardFor = battle; boardTurn = battle.turn;
            var me = battle.planes[0];
            boardCornerKias = TurnGrid.CornerKias(me.numbers, me.AltFt, out boardSquareFt);
            if (double.IsInfinity(boardSquareFt) || boardSquareFt < 100) boardSquareFt = 1000;
        }

        /// <summary>A point on the board (ft, at the board's height) in the scene.</summary>
        static Vector3 OnBoard(double xFt, double yFt, double zFt) => UnityFrame.Pos(new Vec3d(xFt, yFt, zFt));

        /// <summary>Planning: the circles, drop lines, angle line and the turn's end on the board (between lines.Begin and End).</summary>
        void ChessboardLines()
        {
            if (!BoardShown) return;
            BoardSizes();
            var me = battle.planes[0];
            double z = me.AltFt;
            // yours, coloured by where you stand against corner speed
            var fit = TurnGrid.FitOf(me.Kias, boardCornerKias);
            Color mine = fit == TurnGrid.Fit.Corner ? circleCorner : fit == TurnGrid.Fit.Fast ? circleFast : circleSlow;
            if (TurnGrid.Circles(me, out var l, out var r, out double rad))
            {
                Circle(l, rad, z, mine, 0.7f);
                Circle(r, rad, z, mine, 0.7f);
            }
            // the enemies': thin red circles at their own height dropped to the board, and a line down (or up) to it
            for (int j = 0; j < battle.Count; j++)
            {
                if (battle.side[j] == battle.side[0] || battle.Out(j) || HiddenFromMe(j)) continue;
                var e = battle.planes[j];
                if (TurnGrid.Circles(e, out var el, out var er, out double erad))
                {
                    Circle(el, erad, z, circleEnemy, 0.35f);
                    Circle(er, erad, z, circleEnemy, 0.35f);
                }
                Vector3 at = UnityFrame.Pos(e.state.pos), foot = OnBoard(e.state.pos.x, e.state.pos.y, z);
                lines.Line(at, foot, 0.3f, new Color(1f, 0.4f, 0.35f, 0.55f));
                BoardCross(foot, 0.6f, circleEnemy);
            }
            // the Angles factor's line: to the enemy you are scored against, green if your nose is more on them than theirs on you
            var sc = OodaScoreOfLocal(0);
            int foe = OodaFoe();
            if (foe >= 0 && sc != null && !HiddenFromMe(foe))
            {
                var fp = battle.planes[foe].state.pos;
                lines.Line(OnBoard(me.state.pos.x, me.state.pos.y, z), OnBoard(fp.x, fp.y, z), 0.45f, FactorColor(sc.Value.angles, 0.8f));
            }
            // where the planned turn ends
            if (preview != null && preview.frames != null && preview.frames.Length > 0 && preview.frames[0] != null && preview.frames[0].Length > 0)
            {
                var end = preview.frames[0][preview.frames[0].Length - 1].pos;
                BoardCross(OnBoard(end.x, end.y, z), 0.8f, ChessGold);
            }
        }

        /// <summary>The squares: shown while planning, hidden otherwise (called after the lines, every frame).</summary>
        void ChessboardMesh(bool planning)
        {
            bool show = planning && BoardShown;
            if (!show) { if (boardObj != null && boardObj.activeSelf) boardObj.SetActive(false); return; }
            if (boardObj == null)
            {
                boardObj = new GameObject("Chessboard");
                boardObj.transform.SetParent(transform, false);
                var mr = boardObj.AddComponent<MeshRenderer>();
                mr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));   // vertex colours, see-through, both sides
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                boardMesh = new Mesh { name = "Chessboard" };
                boardMesh.MarkDynamic();
                boardObj.AddComponent<MeshFilter>().sharedMesh = boardMesh;
            }
            if (!boardObj.activeSelf) boardObj.SetActive(true);
            boardObj.transform.position = Vector3.zero; boardObj.transform.rotation = Quaternion.identity; boardObj.transform.localScale = Vector3.one;
            BoardSizes();
            var me = battle.planes[0].state.pos;
            double sq = boardSquareFt, z = me.z;
            var (c0, r0) = TurnGrid.SquareOf(me.x, me.y, sq);
            bv.Clear(); bc.Clear(); bt.Clear();
            int h = Mathf.Clamp(boardHalf, 2, 20);
            for (int dc = -h; dc <= h; dc++)
                for (int dr = -h; dr <= h; dr++)
                {
                    int col = c0 + dc, row = r0 + dr;
                    double x0 = col * sq, y0 = row * sq;
                    // fade toward the edge, by distance from you in squares
                    double cx = x0 + sq / 2 - me.x, cy = y0 + sq / 2 - me.y;
                    float d = (float)(Math.Sqrt(cx * cx + cy * cy) / sq);
                    float fade = Mathf.Clamp01(1f - d / (h + 0.5f));
                    fade *= fade;
                    if (fade <= 0.01f) continue;
                    Color c = ((col + row) & 1) == 0 ? boardLight : boardDark;
                    c.a *= fade;
                    int b = bv.Count;
                    bv.Add(OnBoard(x0, y0, z)); bv.Add(OnBoard(x0 + sq, y0, z)); bv.Add(OnBoard(x0 + sq, y0 + sq, z)); bv.Add(OnBoard(x0, y0 + sq, z));
                    for (int k = 0; k < 4; k++) bc.Add(c);
                    bt.Add(b); bt.Add(b + 1); bt.Add(b + 2); bt.Add(b); bt.Add(b + 2); bt.Add(b + 3);
                }
            boardMesh.Clear();
            boardMesh.SetVertices(bv);
            boardMesh.SetColors(bc);
            boardMesh.SetTriangles(bt, 0);
            boardMesh.RecalculateBounds();
        }

        void Circle(Vec3d centre, double radiusFt, double zFt, Color c, float width)
        {
            circlePts.Clear();
            for (int k = 0; k < 64; k++)
            {
                double a = k / 64.0 * Math.PI * 2;
                circlePts.Add(OnBoard(centre.x + Math.Cos(a) * radiusFt, centre.y + Math.Sin(a) * radiusFt, zFt));
            }
            lines.Strip(circlePts, width, c, true);
        }

        void BoardCross(Vector3 p, float width, Color c)
        {
            float s = Mathf.Max(4f, W(p) * 10f);
            lines.Line(p - new Vector3(s, 0, 0), p + new Vector3(s, 0, 0), width, c);
            lines.Line(p - new Vector3(0, 0, s), p + new Vector3(0, 0, s), width, c);
        }

        /// <summary>The nearest live enemy: the one the OODA score's Angles are worked out against (OodaInitiative.ScoreOf).</summary>
        int OodaFoe()
        {
            int best = -1; double bestD = double.PositiveInfinity;
            var p = battle.planes[0].state.pos;
            for (int j = 0; j < battle.Count; j++)
            {
                if (battle.side[j] == battle.side[0] || battle.Out(j)) continue;
                double d = (battle.planes[j].state.pos - p).Length;
                if (d < bestD) { bestD = d; best = j; }
            }
            return best;
        }

        static Color FactorColor(int v, float a = 1f)
        {
            var c = v > 0 ? ChessGreen : v < 0 ? ChessRed : ChessMuted;
            c.a = a;
            return c;
        }

        static string Signed(int v) => v > 0 ? $"+{v}" : v.ToString();

        // ---------- the labels on the board ----------

        /// <summary>
        /// The words on the board, each said once and where it belongs, with no box: under each enemy how far above or
        /// below you it is; under your own plane how your speed stands against corner speed (what the circles' colour
        /// means); and the parts of your OODA score that are helping or hurting now, each where it comes from (Angles on
        /// the line to the enemy it is scored against, Energy on that enemy's drop line, and G-Strain, Damage and Sensor
        /// under your plane). A part that is even is not written at all. The whole sum is in the OODA panel at the top.
        /// </summary>
        void ChessboardGui(float sw, float sh, Rect keepClear)
        {
            if (!BoardShown || (phase != Phase.Planning && phase != Phase.Thinking)) return;
            boardTagRects.Clear();
            if (keepClear.width > 0) boardTagRects.Add(keepClear);
            var sc = OodaScoreOfLocal(0);
            var me = battle.planes[0];
            double z = me.AltFt;

            // each enemy: how far above or below you, at its foot on the board (its score is on the OODA scale)
            for (int j = 0; j < battle.Count; j++)
            {
                if (battle.side[j] == battle.side[0] || battle.Out(j) || HiddenFromMe(j)) continue;
                var e = battle.planes[j].state.pos;
                var gp = GuiPoint(OnBoard(e.x, e.y, z));
                if (gp == null) continue;
                double dz = e.z - z;
                BoardTag(gp.Value.x, gp.Value.y + 14, Math.Abs(dz) < 150 ? "LEVEL WITH YOU" : $"{Math.Abs(dz):N0} FT {(dz > 0 ? "ABOVE" : "BELOW")}", ChessRed, sw, sh);
            }

            // your own plane: your speed against corner speed, in the colour of your circles, then the parts of the
            // score that come from you alone, only while they hurt or help
            var foot = GuiPoint(UnityFrame.Pos(me.state.pos));
            if (foot != null)
            {
                var fit = TurnGrid.FitOf(me.Kias, boardCornerKias);
                double off = Math.Abs(me.Kias - boardCornerKias);
                float ty = foot.Value.y + 26;
                BoardTag(foot.Value.x, ty, fit == TurnGrid.Fit.Corner ? "AT CORNER SPEED" : $"{off:F0} KT {(fit == TurnGrid.Fit.Fast ? "OVER" : "UNDER")} CORNER",
                         fit == TurnGrid.Fit.Corner ? circleCorner : fit == TurnGrid.Fit.Fast ? circleFast : circleSlow, sw, sh);
                if (sc != null)
                {
                    var s = sc.Value;
                    if (s.gStrain != 0) BoardTag(foot.Value.x, ty += BoardTagStep, $"G-STRAIN {Signed(s.gStrain)}", FactorColor(s.gStrain), sw, sh);
                    if (s.health != 0) BoardTag(foot.Value.x, ty += BoardTagStep, $"DAMAGE {Signed(s.health)}", FactorColor(s.health), sw, sh);
                    if (s.sensor != 0) BoardTag(foot.Value.x, ty += BoardTagStep, $"SENSOR {Signed(s.sensor)}", FactorColor(s.sensor), sw, sh);
                }
            }
            if (sc == null) return;

            // Angles on the line to the enemy it is scored against, at its middle; Energy on that enemy's drop line,
            // halfway up (your height and speed against theirs)
            int foe = OodaFoe();
            if (foe < 0 || HiddenFromMe(foe)) return;
            var fp = battle.planes[foe].state.pos;
            if (sc.Value.angles != 0)
            {
                var mid = GuiPoint(OnBoard((me.state.pos.x + fp.x) / 2, (me.state.pos.y + fp.y) / 2, z));
                if (mid != null) BoardTag(mid.Value.x, mid.Value.y - 10, $"ANGLES {Signed(sc.Value.angles)}", FactorColor(sc.Value.angles), sw, sh);
            }
            if (sc.Value.energy != 0)
            {
                var up = GuiPoint(UnityFrame.Pos(new Vec3d(fp.x, fp.y, (fp.z + z) / 2)));
                if (up != null) BoardTag(up.Value.x + 60, up.Value.y, $"ENERGY {Signed(sc.Value.energy)}", FactorColor(sc.Value.energy), sw, sh);
            }
        }

        /// <summary>The height of one line of words on the board, points: tags stacked under your plane are this far apart.</summary>
        const float BoardTagStep = 17f;

        /// <summary>Where this frame's tags (and the duel's line, which they keep off) already are, so no two are drawn on top of each other.</summary>
        readonly List<Rect> boardTagRects = new List<Rect>(12);

        /// <summary>
        /// A few words on the board, centred on a point of the screen (points) and kept wholly on screen: a tag whose
        /// point is at the edge slides in, never cut off. A tag that would lie over one already placed this frame moves
        /// up, a line at a time, until it is clear (up, because the cockpit is below).
        /// </summary>
        void BoardTag(float cx, float cy, string text, Color colour, float sw, float sh)
        {
            var tag = Kept(small, "Board.Tag2", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; g.fontSize = 13; g.clipping = TextClipping.Overflow; });
            float w = tag.CalcSize(new GUIContent(text)).x + 10f;
            tag.normal.textColor = colour;
            var r = new Rect(Mathf.Clamp(cx - w / 2, 6f, Mathf.Max(6f, sw - w - 6f)), Mathf.Clamp(cy - 9f, 6f, Mathf.Max(6f, sh - 24f)), w, 18f);
            for (int tries = 0; tries < 8; tries++)
            {
                bool clear = true;
                foreach (var placed in boardTagRects)
                    if (placed.Overlaps(r)) { r.y = placed.y - BoardTagStep - 1f; clear = false; }
                if (clear || r.y < 6f) break;
            }
            boardTagRects.Add(r);
            Shadow(r, text, tag);
        }
    }
}
