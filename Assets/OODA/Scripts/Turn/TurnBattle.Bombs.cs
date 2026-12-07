using System;
using System.Collections.Generic;
using Ooda.Flight;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ooda.Turn
{
    /// <summary>
    /// The bombsight and the bombs (the rules: Turn/Core/Bombing.cs for how a bomb falls, Strike for who lets go).
    ///
    /// On a plane that carries bombs (Tab onto a B-17), you are its bombardier unless you've told it to Auto Fight: its
    /// route still flies it, but the bombs go only when you say. The BOMBS switch (Insert) arms the stick for this turn at
    /// the moment the bombsight picks: the moment the middle bomb lands nearest the target on your planned path. Drag the
    /// gold marker on the trigger bar to let go earlier or later. The wing bombers holding their spots drop with you.
    ///
    /// While planning: the target's ring on the ground (a bomb inside it hits), and with the bombs armed, a mark on your
    /// path where they go, the middle bomb's fall, and a cross where each bomb of the stick lands, green on the target
    /// and orange off it. Not armed, a faint ring shows where the stick would land if let go at the end of this turn.
    /// The panel under the raid's says how far off the stick is, or how long until the release point comes. Bombs
    /// already falling show with a cross where each will land. Every one of these comes from Bombing.Fall, the same steps
    /// the bombs fall by, so the marks are where the bombs land.
    ///
    /// In playback: the bombs fall, dark and small, and burst where they land (smoke over the target when they hit it).
    /// </summary>
    public partial class TurnBattle
    {
        [Header("Bombs")]
        public Color bombColor = new Color(1f, 0.78f, 0.18f, 1f);
        public Color bombOnColor = new Color(0.35f, 1f, 0.4f, 1f);
        public Color bombOffColor = new Color(1f, 0.5f, 0.15f, 1f);

        bool dragBomb;

        /// <summary>The plane you are on carries bombs still.</summary>
        bool BombsAboard => battle != null && battle.strike != null && battle.strike.SticksLeft(battle, 0) > 0;

        /// <summary>You are its bombardier: it carries bombs, it's yours, and you haven't told it to fight by itself.</summary>
        bool BombardierMine => BombsAboard && battle.side[0] == SideOf0 && battle.orders[0] != Order.AutoFight && !battle.Out(0);

        /// <summary>Every frame while planning: the plan says whose bombardier it is (the bombs go only when planned, if yours).</summary>
        void SyncBombHand()
        {
            if (battle == null || phase != Phase.Planning) return;
            bool h = BombardierMine;
            if (plan.bombHand == h && (h || !plan.bomb)) return;
            plan.bombHand = h;
            if (!h) plan.bomb = false;
            dirty = true;
        }

        // ---------- planning ----------

        void ToggleBombs()
        {
            if (!plan.bomb && !BombardierMine) { Notice(BombsAboard ? "On Auto Fight its own bombardier drops. Give it Rejoin to drop yourself." : "No bombs aboard."); return; }
            plan.bomb = !plan.bomb;
            plan.bombHand = BombardierMine;
            if (plan.bomb)
            {
                var s = Sight();
                plan.bombAt = s.ok && s.bestK > 0 ? Math.Max(0, (s.bestK - 1) * Battle.StepSec + 0.001) : turnSec;
                sightFor = null;   // armed now: work it out again
                BombNotice();
            }
            dirty = true;
        }

        void BombNotice()
        {
            var s = Sight();
            if (!s.ok) { Notice($"Bombs: let go {plan.bombAt:0.00} s into the turn (drag the gold marker on the trigger bar, or Ins to disarm)."); return; }
            if (s.passed) Notice("Bombs: the release point is behind you. Let go now and they fall long; or come round for another run.");
            else if (!s.inTurn) Notice($"Bombs armed for the end of the turn, but the release point is {s.toReleaseSec:0.0} s ahead: they'd fall {Metres(s.bestShortFt)} short. Wait for it.");
            else Notice($"Bombs: let go {plan.bombAt:0.00} s into the turn, on the bombsight's mark. Drag the gold marker on the trigger bar to adjust.");
        }

        Rect BombMarker => new Rect(burstRect.x + (float)(Math.Min(plan.bombAt, turnSec) / turnSec) * burstRect.width - 8, burstRect.y - 9, 16, burstRect.height + 12);

        bool PressBomb(Vector2 gui) => plan.bomb && burstRect.width > 0 && BombMarker.Contains(gui);

        void SetBombFromBar(float guiX)
        {
            float t = Mathf.Clamp01((guiX - burstRect.x) / burstRect.width) * turnSec;
            plan.bombAt = Mathf.Round(t / 0.02f) * 0.02f;
            dirty = true;
        }

        /// <summary>The bombs on the trigger bar: a gold bomb on a stalk at its moment, the sight's best moment as a tick, and the time.</summary>
        void BombOnBar(Rect bar, GUIStyle lbl)
        {
            if (!BombardierMine && !plan.bomb) return;
            var s = Sight();
            if (s.ok && s.inTurn && s.bestK > 0)
            {
                float bx = bar.x + (float)(Math.Min(turnSec, s.bestK * Battle.StepSec) / turnSec) * bar.width;
                Fill(new Rect(bx - 1, bar.yMax - 5, 2, 9), bombOnColor);   // where the sight would let go
            }
            if (!plan.bomb) return;
            float x = bar.x + (float)(Math.Min(plan.bombAt, turnSec) / turnSec) * bar.width;
            Fill(new Rect(x - 1, bar.y - 2, 2, bar.height + 4), bombColor);
            Fill(new Rect(x - 3, bar.y - 10, 6, 9), bombColor);
            Fill(new Rect(x - 4, bar.y - 11, 8, 2), bombColor);   // the fins
            var st = Kept(lbl, "TurnBattle.Bombs:bar", gs_ => { gs_.alignment = TextAnchor.MiddleRight; });
            st.normal.textColor = bombColor;
            GUI.Label(new Rect(bar.x, bar.y - 14, bar.width, 12), $"BOMBS {plan.bombAt:0.00} S", st);
        }

        /// <summary>Insert: arm the stick at the bombsight's moment, or disarm it.</summary>
        void BombsInput(Keyboard kb)
        {
            if (kb != null && kb[Key.Insert].wasPressedThisFrame) ToggleBombs();
        }

        // ---------- the bombsight ----------

        /// <summary>What the bombsight makes of the planned turn (worked out once for each preview and release moment).</summary>
        struct BombSight
        {
            public bool ok;
            /// <summary>Armed: the step the stick goes in, where it goes from, each bomb's landing, the nearest to the target (ft).</summary>
            public int releaseK;
            public Vec3d releasePos;
            public Vec3d[] impacts;
            public double nearestFt, shortFt, rightFt;
            public bool onTarget;
            /// <summary>The middle bomb's fall from the release (armed) or from the end of the turn (not), for drawing.</summary>
            public List<Vector3> arc;
            /// <summary>The step this turn that puts the middle bomb nearest the target along the run, and how short it is then.</summary>
            public int bestK;
            public double bestShortFt, bestRightFt;
            /// <summary>The release point falls in this turn; or it's still ahead (toReleaseSec from the turn's start); or behind.</summary>
            public bool inTurn, passed;
            public double toReleaseSec;
            /// <summary>Not armed: where the stick's middle bomb would land if let go at the end of the turn.</summary>
            public Vec3d endImpact;
        }

        BombSight sight;
        TurnResult sightFor;
        double sightAt = -1;
        bool sightArmed;

        BombSight Sight()
        {
            if (preview == null || battle?.strike == null || !BombsAboard) return default;
            if (preview == sightFor && sightAt == plan.bombAt && sightArmed == plan.bomb) return sight;
            sightFor = preview; sightAt = plan.bombAt; sightArmed = plan.bomb;
            sight = WorkOutSight(preview, battle, plan, turnSec);
            return sight;
        }

        static BombSight WorkOutSight(TurnResult pv, Battle b, TurnPlan p, double turnSec)
        {
            var s = new BombSight { ok = true };
            var fr = pv.frames[0];
            int steps = pv.steps;
            var target = b.strike.target;
            int n = Math.Max(1, b.combat[0].bombsPerStick), mid = (n - 1) / 2;
            Func<double, double, double> ground = b.groundFt;

            // the middle bomb's landing, let go at the end of step k (as Battle lets go: the state the frame records)
            double ShortAt(int k, out double right, out Vec3d impact)
            {
                var f = fr[k];
                Bombing.Release(f.pos, f.vel, f.up, out var rp, out var rv);
                Bombing.Fall(Bombing.StickStart(rp, rv, mid), rv, ground, out impact, out _);
                Bombing.Miss(impact, target, rv, out double sh, out right);
                return sh;
            }

            // the best moment: the step where the middle bomb falls nearest along the run (the short distance shrinks as you fly on)
            double best = double.PositiveInfinity;
            for (int k = 1; k <= steps; k += 2)
            {
                double sh = ShortAt(k, out double rt, out _);
                if (Math.Abs(sh) < best) { best = Math.Abs(sh); s.bestK = k; s.bestShortFt = sh; s.bestRightFt = rt; }
            }
            foreach (int k in new[] { s.bestK - 1, s.bestK + 1 })
                if (k >= 1 && k <= steps)
                {
                    double sh = ShortAt(k, out double rt, out _);
                    if (Math.Abs(sh) < best) { best = Math.Abs(sh); s.bestK = k; s.bestShortFt = sh; s.bestRightFt = rt; }
                }
            double endShort = ShortAt(steps, out _, out s.endImpact);
            double startShort = ShortAt(1, out _, out _);
            var vEnd = fr[steps].vel;
            double gs = Math.Max(50, Math.Sqrt(vEnd.x * vEnd.x + vEnd.y * vEnd.y));
            s.passed = startShort < -200 && endShort < startShort;
            s.inTurn = !s.passed && Math.Abs(s.bestShortFt) < 250 && s.bestK < steps;
            s.toReleaseSec = s.inTurn ? s.bestK * Battle.StepSec : turnSec + Math.Max(0, endShort) / gs;

            if (p.bomb)
            {
                int k = 1;
                while (k < steps && k * Battle.StepSec <= p.bombAt + 1e-9) k++;   // the step Battle lets go in
                s.releaseK = k;
                var f = fr[k];
                Bombing.Release(f.pos, f.vel, f.up, out var rp, out var rv);
                s.releasePos = f.pos;
                s.impacts = Bombing.StickImpacts(rp, rv, n, ground);
                s.nearestFt = double.PositiveInfinity;
                foreach (var at in s.impacts) s.nearestFt = Math.Min(s.nearestFt, Bombing.Flat(at, target));
                s.onTarget = s.nearestFt <= b.strike.bombHitFt;
                Bombing.Miss(s.impacts[mid], target, rv, out s.shortFt, out s.rightFt);
                s.arc = FallArc(Bombing.StickStart(rp, rv, mid), rv, ground);
            }
            else
            {
                var f = fr[steps];
                Bombing.Release(f.pos, f.vel, f.up, out var rp, out var rv);
                s.arc = FallArc(Bombing.StickStart(rp, rv, mid), rv, ground);
            }
            return s;
        }

        /// <summary>A bomb's fall for drawing: a point every few steps of Bombing's own, ending where it lands.</summary>
        static List<Vector3> FallArc(Vec3d pos, Vec3d vel, Func<double, double, double> ground)
        {
            var pts = new List<Vector3> { UnityFrame.Pos(pos) };
            int n = (int)(Bombing.MaxFallSec / Battle.StepSec);
            for (int s = 1; s <= n; s++)
            {
                if (Bombing.Advance(ref pos, ref vel, ground, Battle.StepSec, out var hit, out _)) { pts.Add(UnityFrame.Pos(hit)); break; }
                if (s % 10 == 0) pts.Add(UnityFrame.Pos(pos));
            }
            return pts;
        }

        static string Metres(double ft) => $"{Math.Abs(ft) * Atmosphere.MPerFt:F0} m";

        /// <summary>The bombsight's line, under the raid's panel at the top: how the stick will fall, or when to let go.</summary>
        void BombSightPanel(float sw)
        {
            if (battle?.strike == null || phase == Phase.Over) return;
            bool mine = BombardierMine;
            int falling = 0;
            foreach (var bm in battle.strike.bombs) if (bm.side == SideOf0) falling++;
            if (!mine && falling == 0) return;
            Rect r = new Rect(sw / 2 - 230, 64, 460, 26);
            guiRects.Add(r);
            GUI.Box(r, GUIContent.none);
            var st = Kept(label, "TurnBattle.Bombs:panel", gs_ => { gs_.alignment = TextAnchor.MiddleCenter; gs_.fontStyle = FontStyle.Bold; });
            string text;
            Color col = bombColor;
            var s = mine && phase == Phase.Planning ? Sight() : default;
            if (!mine || !s.ok) text = falling > 0 ? $"Bombs falling: {falling}" : "BOMBSIGHT: working it out...";
            else if (plan.bomb)
            {
                string off = s.onTarget ? $"ON TARGET: the nearest bomb {Metres(s.nearestFt)} from it"
                           : $"OFF TARGET: {Metres(s.shortFt)} {(s.shortFt > 0 ? "short" : "long")}, {Metres(s.rightFt)} {(s.rightFt > 0 ? "right" : "left")}";
                text = $"BOMBS AWAY at {plan.bombAt:0.00} s: {off}";
                col = s.onTarget ? bombOnColor : bombOffColor;
            }
            else if (s.passed) { text = "BOMBSIGHT: the release point is behind you"; col = bombOffColor; }
            else if (s.inTurn) { text = $"BOMBSIGHT: release at {s.bestK * Battle.StepSec:0.00} s this turn ({Metres(s.bestRightFt)} {(s.bestRightFt > 0 ? "right" : "left")} of the line). Ins arms it"; col = bombOnColor; }
            else text = $"BOMBSIGHT: release point in {s.toReleaseSec:0.0} s ({Math.Ceiling(s.toReleaseSec / turnSec) - 1:0} turn{(Math.Ceiling(s.toReleaseSec / turnSec) - 1 == 1 ? "" : "s")} after this)";
            st.normal.textColor = col;
            GUI.Label(r, text, st);
        }

        // ---------- drawing ----------

        /// <summary>A ring on the ground round c (feet), radius ft, following the ground.</summary>
        void GroundRing(Vec3d c, double radiusFt, float width, Color col)
        {
            var pts = new List<Vector3>(49);
            for (int k = 0; k < 48; k++)
            {
                double a = k * Math.PI * 2 / 48;
                double x = c.x + Math.Cos(a) * radiusFt, y = c.y + Math.Sin(a) * radiusFt;
                pts.Add(UnityFrame.Pos(new Vec3d(x, y, battle.groundFt(x, y) + 8)));
            }
            lines.Strip(pts, width, col, true);
        }

        /// <summary>A cross flat on the ground at p (feet).</summary>
        void GroundCross(Vec3d p, float sizeM, float width, Color col)
        {
            Vector3 c = UnityFrame.Pos(p) + Vector3.up * 2f;
            lines.Line(c - new Vector3(sizeM, 0, sizeM), c + new Vector3(sizeM, 0, sizeM), width, col);
            lines.Line(c - new Vector3(sizeM, 0, -sizeM), c + new Vector3(sizeM, 0, -sizeM), width, col);
        }

        /// <summary>While planning: the target ring, the bombs falling now and where they'll land, and the bombsight's marks.</summary>
        void DrawBombSight()
        {
            var st = battle?.strike;
            if (st == null) return;
            bool mine = BombardierMine;
            if (mine || st.bombs.Count > 0)
            {
                Color ring = new Color(bombColor.r, bombColor.g, bombColor.b, 0.75f);
                GroundRing(st.target, st.bombHitFt, 0.8f, ring);
                GroundRing(st.target, st.bombHitFt * 0.08, 0.6f, ring);
            }
            // the bombs in the air now: each where it is, and a small cross where it will land
            if (liveFallTurn != battle.turn || liveFall == null || liveFall.Count != st.bombs.Count)
            {
                liveFallTurn = battle.turn;
                liveFall = new List<Vec3d>(st.bombs.Count);
                foreach (var bm in st.bombs) { Bombing.Fall(bm.pos, bm.vel, battle.groundFt, out var at, out _); liveFall.Add(at); }
            }
            for (int q = 0; q < st.bombs.Count; q++)
            {
                var bm = st.bombs[q];
                if (bm.wait == 0) BombBody(UnityFrame.Pos(bm.pos), UnityFrame.Dir(bm.vel).normalized);
                bool on = Bombing.Flat(liveFall[q], st.target) <= st.bombHitFt;
                GroundCross(liveFall[q], 6f, 0.5f, on ? bombOnColor : bombOffColor);
            }
            if (!mine || phase != Phase.Planning) return;
            var s = Sight();
            if (!s.ok) return;
            if (plan.bomb && s.impacts != null)
            {
                Color c = s.onTarget ? bombOnColor : bombOffColor;
                // where they go, on your path: a gold ring facing you
                var at = UnityFrame.Pos(s.releasePos);
                Vector3 right = view != null ? view.Cam.transform.right : Vector3.right, up = view != null ? view.Cam.transform.up : Vector3.up;
                float rr = Mathf.Max(2f, W(at) * 6f);
                var mark = new List<Vector3>(12);
                for (int k = 0; k < 12; k++) { float a = k * Mathf.PI / 6; mark.Add(at + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * rr); }
                lines.Strip(mark, 0.6f, bombColor, true);
                if (s.arc != null && s.arc.Count >= 2) lines.Strip(s.arc, 0.45f, new Color(c.r, c.g, c.b, 0.6f));
                foreach (var p in s.impacts) GroundCross(p, 8f, 0.8f, c);
            }
            else if (s.arc != null && s.arc.Count >= 2)
            {
                // not armed: where the stick would land let go at the end of this turn, faint
                lines.Strip(s.arc, 0.3f, new Color(bombColor.r, bombColor.g, bombColor.b, 0.25f));
                GroundRing(s.endImpact, 60, 0.5f, new Color(bombColor.r, bombColor.g, bombColor.b, 0.45f));
            }
        }

        List<Vec3d> liveFall;
        int liveFallTurn = -1;

        /// <summary>A bomb: a short dark body along its path, its tail a little lighter.</summary>
        void BombBody(Vector3 p, Vector3 dir)
        {
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.down;
            lines.Line(p - dir * 0.9f, p + dir * 0.9f, 1.6f, new Color(0.16f, 0.17f, 0.13f, 1f));
            lines.Line(p - dir * 1.2f, p - dir * 0.8f, 1.1f, new Color(0.4f, 0.42f, 0.35f, 1f));
        }

        /// <summary>During playback: every bomb falling at frame now of the turn.</summary>
        void DrawBombs(TurnResult r, int now)
        {
            if (r == null || r.bombs == null) return;
            foreach (var tr in r.bombs)
            {
                var head = tr.At(now);
                if (head == null) continue;
                var prev = tr.At(now - 1) ?? head.Value;
                Vector3 dir = UnityFrame.Pos(head.Value) - UnityFrame.Pos(prev);
                BombBody(UnityFrame.Pos(head.Value), dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector3.down);
            }
        }

        float lastBombBoom = -10f;

        /// <summary>During playback: each bomb bursts where it lands (from, to: battle time); smoke rises where they hit the target. notice: say so on screen (not on the replay tape).</summary>
        void BombPlayback(TurnResult r, double from, double to, bool notice)
        {
            if (r == null || r.bombs == null) return;
            var fx = Ooda.Fx.ToonFx.Get();
            float now = Ooda.Fx.ToonFx.Now;
            bool onNow = false;
            int k = 0;
            foreach (var tr in r.bombs)
            {
                if (!tr.landed || tr.landTime <= from || tr.landTime > to) continue;
                Vector3 p = UnityFrame.Pos(tr.impact) + Vector3.up * 2f;
                fx.Blast(p, tr.onTarget ? 7f : 5.5f, ground: true, t0: now + 0.02f * (k++ % 4));
                if (tr.onTarget) { onNow = true; if (k % 4 == 1) fx.SmokeColumn(p, 12f, -1f, now + 0.6f); }
                if (Time.time - lastBombBoom > 0.25f) { lastBombBoom = Time.time; Ooda.Audio.GameAudio.PlayAt(Ooda.Audio.Sfx.Blast, p, 1f, 0.75f); }
            }
            if (onNow && notice)
            {
                Notice(CastleStrike ? "Bombs on the Adlerhorst!" : "Bombs on the target!");
                noticeUntil = Time.time + 3f;
            }
        }
    }
}
