using System;
using Ooda.Flight;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ooda.Turn
{
    /// <summary>
    /// The Cloud Duel, now the game's normal play: Play on the title screen flies the player's picked fight by its rules
    /// (planes, side sizes, arena from the quick setup list; CloudDuel.Rules). -cloudduel on the command line still opens the
    /// original fixed one on one in the Cloud Sea, your P-51 against a Bf 109, two heat-seekers and six flares each
    /// (Turn/Core CloudDuel). The missile is yours to fire by hand: G steps when in the turn it leaves (0, 1, 2 or 3 s, then
    /// safe). Locked (hold the bandit in the seeker's cone a second: TurnBattle.IrLock.cs) it goes for the lock; unlocked
    /// it takes whatever is hottest ahead then. The MFD never says LOCK and the preview doesn't fly it: you judge the shot. A ring ahead of your ghost at that moment shows the seeker's cone (Seeker.ConeDeg), and a red mark
    /// where the enemy's likeliest move puts it then; the IR view (I) shows how hot it looks. Cloud between you hides its
    /// heat from the IR view and from the seeker, and the sun blinds it. The turn-circle chessboard lies under you
    /// (TurnBattle.Chessboard.cs).
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>Set by the title screen before loading the battle: open the Cloud Duel.</summary>
        public static bool CloudDuelRequested;
        /// <summary>Set with CloudDuelRequested by the title's Play: fly the player's own setup by the duel's rules (CloudDuel.Rules)
        /// rather than the fixed P-51 against a Bf 109 over the Cloud Sea that -cloudduel opens.</summary>
        public static bool CloudDuelKeepsSetup;
        static bool cloudDuelArgRead;

        bool cloudDuel;

        [Header("Cloud Duel")]
        [Tooltip("How far ahead of the ghost the seeker's ring is drawn, m.")]
        public float seekerRingAtM = 600f;
        public Color seekerRingColor = new Color(0.95f, 0.98f, 1f, 0.85f);

        /// <summary>The moments G steps the hand-fired missile through, seconds into the turn; then safe.</summary>
        static readonly double[] DuelLaunchMoments = { 0, 1, 2, 3 };
        int duelLaunchStep = -1;   // index into DuelLaunchMoments, -1 safe

        Light duelSun;

        /// <summary>In Start, before the first Restart: the Cloud Duel if the title screen (or the command line) asked for it.</summary>
        void CloudDuelSetUp()
        {
            var args = Environment.GetCommandLineArgs();
            if (!cloudDuelArgRead && Array.IndexOf(args, "-cloudduel") >= 0) { cloudDuelArgRead = true; CloudDuelRequested = true; }
            bool keep = CloudDuelKeepsSetup;
            CloudDuelKeepsSetup = false;
            if (!CloudDuelRequested || bot || tutorial) { CloudDuelRequested = false; return; }
            CloudDuelRequested = false;
            cloudDuel = true;
            mission = Mission.Dogfight;
            dogSetup = keep ? CloudDuel.Rules(dogSetup) : CloudDuel.Setup();   // Play: the picked fight; -cloudduel: the fixed one
        }

        /// <summary>A dogfight battle just built: in the duel, seekers by hand and the duel's missiles and flares.</summary>
        void CloudDuelArm(Battle b)
        {
            if (!cloudDuel || b == null) return;
            CloudDuel.Arm(b);
            duelLaunchStep = -1;
            DuelSun(b);
        }

        /// <summary>Toward the scene's sun for the seekers (it moves with the time of day, F8).</summary>
        void DuelSun(Battle b)
        {
            if (b == null) return;
            if (duelSun == null || !duelSun.isActiveAndEnabled)
            {
                duelSun = RenderSettings.sun;
                if (duelSun == null)
                    foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.type == LightType.Directional && l.isActiveAndEnabled) { duelSun = l; break; }
            }
            b.sunDir = duelSun != null ? UnityFrame.Dir(-duelSun.transform.forward).Normalized : default;
        }

        /// <summary>G in the duel: the missile leaves at 0, 1, 2 or 3 s into the turn, then safe again.</summary>
        void CycleDuelMissile()
        {
            if (battle.missiles[0] <= 0) { duelLaunchStep = -1; plan.missile = false; Notice("No missiles left."); return; }
            duelLaunchStep = duelLaunchStep + 1 >= DuelLaunchMoments.Length ? -1 : duelLaunchStep + 1;
            ApplyDuelMissile();
            Notice(plan.missile ? $"Missile fires {plan.missileAt:F0} s into the turn, at whatever is in the ring. No lock: judge it in IR (I)." : "Missile safe.");
        }

        /// <summary>Put the chosen launch moment on the plan.</summary>
        void ApplyDuelMissile()
        {
            plan.missile = duelLaunchStep >= 0 && battle.missiles[0] > 0;
            plan.missileManual = true;
            plan.missileAt = duelLaunchStep >= 0 ? DuelLaunchMoments[duelLaunchStep] : 0;
            plan.missileTarget = -1;
            dirty = true;
        }

        /// <summary>A new turn's plan: the missile goes back to safe (one shot a turn, on purpose).</summary>
        void DuelNewTurn()
        {
            if (!cloudDuel) return;
            duelLaunchStep = -1;
            plan.missile = false;
            plan.missileManual = true;
            plan.radarOff = duelRadarOff;   // the radar switch stays where you left it (TurnBattle.DuelRadar)
            plan.harm = false;
            plan.switchTo = 0;   // a change of weapon set is for one turn only (TurnBattle.WeaponSets)
            if (battle != null) DuelSun(battle);
        }

        /// <summary>In the duel, cloud between the eye and a heat source hides its heat (the IR view and the seeker alike).</summary>
        bool DuelHidesHeat(Vec3d eye, Vec3d at) => cloudDuel && Battle.CloudBetween(eye, at);

        /// <summary>The preview flies without your hand-fired missile: where it goes is for you to judge, not to be shown.</summary>
        TurnPlan DuelPreviewPlan(TurnPlan p)
        {
            if (cloudDuel && p.missileManual) p.missile = false;
            return p;
        }

        // ---------- the seeker's ring, while planning ----------

        readonly System.Collections.Generic.List<Vector3> seekerRing = new System.Collections.Generic.List<Vector3>(48);

        /// <summary>Where your ghost is when the missile leaves: a ring for the seeker's cone ahead of its nose, and the enemy's likeliest place then.</summary>
        void DrawDuelSeeker()
        {
            if (!cloudDuel || !plan.missile || preview == null || preview.frames == null || preview.frames.Length == 0) return;
            var mine = preview.frames[0];
            if (mine == null || mine.Length == 0) return;
            int k = Mathf.Clamp(Mathf.RoundToInt((float)(plan.missileAt / preview.dt)), 0, mine.Length - 1);
            var f = mine[k];
            Vector3 p = UnityFrame.Pos(f.pos);
            Vector3 fwd = UnityFrame.Dir(f.vel).normalized;
            if (fwd.sqrMagnitude < 0.5f) return;
            Vector3 side = Vector3.Cross(fwd, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(fwd, Vector3.right);
            side.Normalize();
            Vector3 up = Vector3.Cross(side, fwd);
            float rad = seekerRingAtM * Mathf.Tan((float)(Seeker.ConeDeg * Mathf.Deg2Rad));
            Vector3 c = p + fwd * seekerRingAtM;
            seekerRing.Clear();
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2;
                seekerRing.Add(c + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * rad);
            }
            lines.Strip(seekerRing, 0.6f, seekerRingColor, true);
            lines.Line(p + fwd * 20f, c - fwd * 2f, 0.25f, new Color(seekerRingColor.r, seekerRingColor.g, seekerRingColor.b, 0.35f));
            // the enemies where the preview puts them at that moment (the likeliest move): a small red diamond each
            for (int j = 1; j < preview.frames.Length && j < battle.Count; j++)
            {
                if (battle.side[j] == battle.side[0] || battle.Out(j)) continue;
                var fr = preview.frames[j];
                if (fr == null || fr.Length == 0) continue;
                var e = fr[Mathf.Min(k, fr.Length - 1)];
                if (e.down) continue;
                Vector3 q = UnityFrame.Pos(e.pos);
                float s = Mathf.Max(3f, W(q) * 6f);
                var col = new Color(1f, 0.3f, 0.25f, 0.9f);
                lines.Line(q + Vector3.up * s, q + side * s, 0.5f, col);
                lines.Line(q + side * s, q - Vector3.up * s, 0.5f, col);
                lines.Line(q - Vector3.up * s, q - side * s, 0.5f, col);
                lines.Line(q - side * s, q + Vector3.up * s, 0.5f, col);
            }
        }

        // ---------- on screen ----------

        /// <summary>
        /// The duel's one line, above the stick (and above the timeline, the overpull pill and last turn's miss report):
        /// the missile's state and the key that changes it, with no word of a lock. Safe, it is a quiet reminder of the
        /// keys, shown only for a fight's first turns; set to fire (or with the sun in the seeker), it is bright and stays. How many missiles and flares are left is on the card at the top left.
        /// </summary>
        void CloudDuelGui(float sw, float sh)
        {
            if (battle == null || briefing || replaying || small == null) return;
            // every other dogfight: only the head-up display, on the lean screen, while you plan (the line below is the duel's)
            if (!cloudDuel) { if (DuelHudOn && phase == Phase.Planning && !battle.Out(0)) DuelHudGui(sw, sh); return; }
            if (phase != Phase.Planning) { ChessboardGui(sw, sh, Rect.zero); return; }
            // the lean screen: the head-up display says all of this (TurnBattle.DuelHud.cs); the line below is the detailed view's
            if (DuelHudOn) { DuelHudGui(sw, sh); return; }
            bool sun = Seeker.SunInCone(battle.sunDir, battle.planes[0].Forward) && battle.missiles[0] > 0;
            // safe, with nothing to warn of, the line is only a reminder of the keys: it shows for the first turns, then goes
            if (!plan.missile && !sun && battle.turn >= HintTurns) { ChessboardGui(sw, sh, Rect.zero); return; }
            var s = Kept(small, "Duel.Line", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; g.fontSize = 14; });
            string text = battle.missiles[0] <= 0 ? "NO MISSILES LEFT"
                        : plan.missile ? $"MISSILE FIRES {plan.missileAt:F0} s INTO THE TURN   ·   G: change   ·   I: see its heat"
                        : "MISSILE SAFE   ·   G: set when it fires   ·   I: infrared";
            if (sun) text += "   ·   SUN IN THE SEEKER";
            s.normal.textColor = plan.missile ? (sun ? ChessAmber : ChessGold) : ChessMuted;
            float w = Mathf.Min(sw - 40f, s.CalcSize(new GUIContent(text)).x + 28f);
            // one row above the overpull pill (DrawStickStatusBadge), which itself sits above last turn's miss report
            float y = ctl.stickTop - MovesPanelLift - 60f - (ghostReport != null ? 30f : 0f);
            ChessboardGui(sw, sh, new Rect((sw - w) / 2f, y, w, 24f));   // the board's words keep off this line
            Fill(new Rect((sw - w) / 2f, y, w, 24f), new Color(0.06f, 0.08f, 0.05f, plan.missile ? 0.78f : 0.5f));
            Shadow(new Rect((sw - w) / 2f, y + 1f, w, 22f), text, s);
        }
    }
}
