using System;
using System.Collections.Generic;
using Ooda.Flight;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// Multiplayer PvP "Frozen-Synapse" What-If Sandbox, 3D Enemy Physical Reach Cone, and Optional Turn Timer:
    /// In PvP Versus, you cannot read a human opponent's mind — AI heuristics never guess their move. Instead:
    /// - You see the enemy's physical 3-second kinematic reach cone (everywhere their airframe can legally reach).
    /// - By default their red ghost shows pure momentum ("Hold course"), AND you can click-drag their red ghost
    ///   in 3D or tap 1-click What-If pills (Hold / Break L / Break R / High Yo-Yo / Dive / Custom) to test your
    ///   gun lead, hit windows, and threat cones against any move you suspect the human pilot might pull.
    /// - An optional Turn Timer (configured in the Host lobby: Off / 20 / 30 / 45 s) keeps PvP matches snappy
    ///   and auto-commits your current plan when the clock runs out.
    /// </summary>
    public partial class TurnBattle
    {
        public enum WhatIfBranch { Hold, BreakLeft, BreakRight, HighYoYo, Dive, Custom }

        static readonly string[] WhatIfLabels = { "Hold", "Break L", "Break R", "High Yo-Yo", "Dive", "Custom" };

        WhatIfBranch whatIfBranch = WhatIfBranch.Hold;
        Vec3d whatIfCustomAim;
        Envelope whatIfEnv;
        int whatIfFocusId = -1;
        bool dragWhatIf;
        bool whatIfDemo;           // -pvpwhatif CLI switch: lets you preview the What-If sandbox solo

        // Optional PvP Turn Timer state
        float turnTimerLeft;
        bool turnTimerActive;

        /// <summary>True when playing an online PvP Versus dogfight against a human opponent.</summary>
        bool PvpVersus => Online && net.setup != null && net.setup.versus;

        /// <summary>
        /// True whenever the What-If Enemy Sandbox should be shown: active in OODA Initiative mode (both Solo and PvP)
        /// whenever it is your wave to plan and the focused enemy has NOT locked in yet (tied or higher OODA than you).
        /// Automatically hides when you out-OODA them and see their exact locked-in maneuver!
        /// </summary>
        bool WhatIfMode => whatIfDemo || (InitiativeOn && CanPlanCurrentWave && focus > 0 && battle != null && focus < battle.Count && !battle.Out(focus) && !IsRevealedLocked(focus));

        /// <summary>
        /// True when enemy index i's maneuver is unknown (not yet locked/revealed in an earlier OODA wave) and
        /// should use the player's What-If hypothesis instead of AI mind-reading.
        /// </summary>
        bool IsHumanEnemy(int i)
        {
            if (battle == null || i <= 0 || i >= battle.Count) return false;
            if (battle.side[i] == battle.side[0] || battle.routes[i] != null) return false;
            if (IsRevealedLocked(i)) return false;   // already locked in: we know their exact maneuver!
            if (InitiativeOn || whatIfDemo) return true;
            if (!PvpVersus || net.seating == null) return false;
            int w = net.seating.wireOf[i];
            return w >= 0 && w < net.seating.seat.Length && net.seating.seat[w] != Seating.Ai;
        }

        void WhatIfInitSwitch()
        {
            var args = System.Environment.GetCommandLineArgs();
            whatIfDemo = System.Array.IndexOf(args, "-pvpwhatif") >= 0;
        }

        /// <summary>Called at BeginPlanning: resets hypothesis to pure momentum (Hold) and starts the optional turn timer.</summary>
        void WhatIfBeginPlanning()
        {
            dragWhatIf = false;
            whatIfBranch = WhatIfBranch.Hold;
            whatIfFocusId = -1;
            EnsureWhatIfEnvelope();

            int limit = Online && net.setup != null ? net.setup.turnTimerSec : 0;
            turnTimerActive = limit > 0 && netBotTurns < 0;
            turnTimerLeft = limit;
        }

        void EnsureWhatIfEnvelope()
        {
            if (!WhatIfMode || battle == null || focus <= 0 || focus >= battle.Count || battle.Out(focus))
            {
                whatIfFocusId = -1;
                return;
            }
            if (whatIfFocusId == focus) return;
            whatIfFocusId = focus;
            whatIfEnv = Envelope.Compute(battle.planes[focus], turnSec);
            whatIfCustomAim = whatIfEnv.fwd;
        }

        /// <summary>Returns the player's chosen What-If hypothesis plan for a human enemy (null = pure Hold momentum).</summary>
        TurnPlan? WhatIfPlanFor(int enemyIdx)
        {
            if (!IsHumanEnemy(enemyIdx) || enemyIdx != focus) return null;
            EnsureWhatIfEnvelope();
            if (whatIfFocusId != enemyIdx) return null;

            double thr = Math.Max(0.85, battle.planes[enemyIdx].throttle);
            switch (whatIfBranch)
            {
                case WhatIfBranch.Hold:
                    return null;   // pure kinematic momentum: keeps current bank/pitch/throttle
                case WhatIfBranch.BreakLeft:
                {
                    double phi = 1.5 * Math.PI;
                    return new TurnPlan { aim = whatIfEnv.Direction(phi, whatIfEnv.MaxAngle(phi) * 0.92), throttle = 1.0 };
                }
                case WhatIfBranch.BreakRight:
                {
                    double phi = 0.5 * Math.PI;
                    return new TurnPlan { aim = whatIfEnv.Direction(phi, whatIfEnv.MaxAngle(phi) * 0.92), throttle = 1.0 };
                }
                case WhatIfBranch.HighYoYo:
                {
                    double phi = 0.0;   // pull up in enemy's local up frame
                    return new TurnPlan { aim = whatIfEnv.Direction(phi, whatIfEnv.MaxAngle(phi) * 0.85), throttle = 1.0 };
                }
                case WhatIfBranch.Dive:
                {
                    double phi = Math.PI;   // unload and dive for speed
                    return new TurnPlan { aim = whatIfEnv.Direction(phi, whatIfEnv.MaxAngle(phi) * 0.78), throttle = 1.0 };
                }
                case WhatIfBranch.Custom:
                    return new TurnPlan { aim = whatIfCustomAim.Length > 1e-6 ? whatIfCustomAim.Normalized : whatIfEnv.fwd, throttle = thr };
                default:
                    return null;
            }
        }

        void SetWhatIfBranch(WhatIfBranch b)
        {
            if (whatIfBranch == b && b != WhatIfBranch.Custom) return;
            whatIfBranch = b;
            EnsureWhatIfEnvelope();
            dirty = true;
            // Recompute gun lead reticle immediately against this new What-If hypothesis (never reads the real human plan)
            if (phase == Phase.Planning) StartReading();
        }

        // ---------- 3D Enemy Physical Reach Cone & Interactive Ghost Drag ----------

        float WhatIfReachLen()
        {
            if (battle == null || focus <= 0 || focus >= battle.Count) return 180f;
            float speedMps = (float)(battle.planes[focus].state.vel.Length * Atmosphere.MPerFt);
            return Mathf.Clamp(speedMps * turnSec * 0.88f, 110f, 680f);
        }

        Vector3 WhatIfGhostEndPos()
        {
            if (preview != null && focus > 0 && focus < preview.frames.Length && preview.frames[focus] != null)
            {
                var fr = preview.frames[focus];
                return UnityFrame.Pos(fr[fr.Length - 1].pos);
            }
            if (battle != null && focus > 0 && focus < battle.Count)
            {
                EnsureWhatIfEnvelope();
                return UnityFrame.Pos(battle.planes[focus].state.pos) + UnityFrame.Dir(whatIfEnv.fwd) * WhatIfReachLen();
            }
            return Vector3.zero;
        }

        /// <summary>Draws the translucent 3D enemy physical reach cone (where they can legally go in 3 s) + draggable ghost ring.</summary>
        void DrawWhatIfReachCone()
        {
            if (!WhatIfMode || phase != Phase.Planning || !showProjection || battle == null) return;
            if (BoardShown) return;   // the lean screen and the Cloud Duel shade a 3D cone for every enemy instead (TurnBattle.Chessboard.cs), with no ring or spokes
            if (focus <= 0 || focus >= battle.Count || battle.Out(focus) || HiddenFromMe(focus)) return;
            EnsureWhatIfEnvelope();
            if (whatIfFocusId != focus) return;

            Vector3 c = UnityFrame.Pos(battle.planes[focus].state.pos);
            float len = WhatIfReachLen();
            const int Spokes = 40;

            Color ringCol = new Color(1f, 0.34f, 0.24f, 0.42f);
            Color spokeCol = new Color(1f, 0.45f, 0.28f, 0.20f);
            var ringPts = new List<Vector3>(Spokes);
            for (int k = 0; k < Spokes; k++)
            {
                double phi = 2.0 * Math.PI * k / Spokes;
                double ang = whatIfEnv.MaxAngle(phi);
                Vector3 dir = UnityFrame.Dir(whatIfEnv.Direction(phi, ang));
                Vector3 rim = c + dir * len;
                ringPts.Add(rim);
                // 4 cardinal spokes (Pull Up, Right, Dive, Left) show the 3D cone volume clearly
                if (k % (Spokes / 4) == 0)
                    lines.Line(c, rim, 0.55f, spokeCol);
            }
            lines.StripMetres(ringPts, Mathf.Max(1.2f, len * 0.012f), ringCol, true);
        }

        /// <summary>Ghost dragging disabled in standard play so clicking near an enemy never intercepts camera orbit.</summary>
        bool PressWhatIfGhost(Vector2 screenPos) => false;

        void DragWhatIfGhost(Vector2 screenPos) { dragWhatIf = false; }

        void ReleaseWhatIfGhost() { dragWhatIf = false; }

        // ---------- Turn Timer Tick & Compact HUD ----------

        void WhatIfTimerUpdate()
        {
            if (!turnTimerActive || phase != Phase.Planning || !CanPlanCurrentWave || netWaiting || replaying || menuOpen || briefing) return;
            turnTimerLeft = Mathf.Max(0f, turnTimerLeft - Time.unscaledDeltaTime);
            if (turnTimerLeft <= 0f)
            {
                turnTimerActive = false;
                Notice("Turn timer expired — locking in your current plan!");
                Commit();
                if (unplannedAsk != null) Commit();
            }
        }

        /// <summary>Draws the optional PvP Wave Clock directly beneath the OODA Initiative bar (predictive selector removed).</summary>
        void DrawWhatIfAndTimerGUI(float sw, float topY)
        {
            if (phase != Phase.Planning && !netWaiting) return;
            if (!Online || net.setup == null || net.setup.turnTimerSec <= 0 || phase != Phase.Planning || !CanPlanCurrentWave) return;

            float bw = 280f, bh = 24f, bx = (sw - bw) * 0.5f;
            float frac = Mathf.Clamp01(turnTimerLeft / Mathf.Max(1f, net.setup.turnTimerSec));
            bool urgent = turnTimerLeft <= 4.5f;
            bool warn = turnTimerLeft <= 9.0f;
            Color fillCol = urgent ? new Color(ChessRed.r, ChessRed.g, ChessRed.b, 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 12f))
                          : warn ? new Color(ChessAmber.r, ChessAmber.g, ChessAmber.b, 0.82f)
                          : new Color(0.54f, 0.62f, 0.34f, 0.85f);
            Rect bar = new Rect(bx, topY, bw, bh);
            topCentreBottom = topY + bh + 6f;
            guiRects.Add(bar);
            DrawChessCard(bar);
            Fill(new Rect(bx + 2, topY + 2, (bw - 4) * frac, bh - 4), fillCol);
            string tText = $"WAVE CLOCK  {Mathf.CeilToInt(turnTimerLeft)} s";
            var ts = Kept(small, "WhatIf.Timer2", g => { g.alignment = TextAnchor.MiddleCenter; g.fontStyle = FontStyle.Bold; g.fontSize = 12; g.wordWrap = false; });
            ts.normal.textColor = ChessCream;
            GUI.Label(bar, tText, ts);
        }
    }
}
