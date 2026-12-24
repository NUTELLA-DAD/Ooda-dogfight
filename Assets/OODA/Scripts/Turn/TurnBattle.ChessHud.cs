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
    /// Streamlined dogfighting-chess HUD, energy telemetry, 3D threat cues, and turn-playback polish:
    /// - Replaces the 11-button right-hand tower with a single hero FLY TURN CTA and 2 compact top-right pills
    ///   (moving utility toggles into the Esc Pause Menu).
    /// - Adds an Energy Duel telemetry card (your planned start -> end KIAS &amp; Altitude deltas, corner-speed cue,
    ///   enemy KIAS/Alt, and specific-energy advantage) plus a live CORNER TURN / OVERPULL badge over the stick.
    /// - Draws a pulsing 3D red threat corridor and floating "IN ENEMY SIGHTS" badge whenever your planned path
    ///   crosses an enemy firing solution.
    /// - Smoothly fades the planning HUD out during the 3-second playback for a clean cinematic view, dips playback
    ///   speed briefly into micro slow-mo when hits or kills land, floats punchy combat callouts, and shows a
    ///   compact 1-line tactical debrief banner at the start of the next planning turn.
    /// </summary>
    public partial class TurnBattle
    {
        // ---------- tuning constants ----------

        /// <summary>Seconds to fade the planning HUD out on playback start and back in on planning start.</summary>
        const float HudFadeOutSec = 0.22f, HudFadeInSec = 0.24f;
        /// <summary>Micro slow-mo speed multiplier and real-time duration when a hit or kill lands during live 3 s playback.</summary>
        const float HitSlowScale = 0.38f, HitSlowSec = 0.36f, KillSlowScale = 0.24f, KillSlowSec = 0.65f;
        /// <summary>Seconds a live floating playback callout stays visible.</summary>
        const float CalloutLifeSec = 1.15f;
        /// <summary>Seconds the turn-summary debrief banner lingers at the start of the next planning phase.</summary>
        const float DebriefShowSec = 4.8f;
        /// <summary>Specific-energy difference (ft of energy height) required to declare an energy advantage.</summary>
        const double EnergyEdgeFt = 600.0;

        // Unified olive/brass/amber palette matching BriefingStyle & DogfightSetupScreen
        static readonly Color ChessPanelBg = new Color(0.10f, 0.12f, 0.08f, 0.88f);
        static readonly Color ChessPanelEdge = new Color(0.76f, 0.70f, 0.50f, 0.78f);
        static readonly Color ChessGold = new Color(0.98f, 0.78f, 0.22f, 1f);
        static readonly Color ChessGoldDark = new Color(0.24f, 0.15f, 0.02f, 1f);
        static readonly Color ChessGreen = new Color(0.45f, 0.96f, 0.52f, 1f);
        static readonly Color ChessAmber = new Color(1.00f, 0.78f, 0.24f, 1f);
        static readonly Color ChessRed = new Color(1.00f, 0.28f, 0.24f, 1f);
        static readonly Color ChessCream = new Color(0.95f, 0.91f, 0.78f, 1f);
        static readonly Color ChessMuted = new Color(0.76f, 0.80f, 0.72f, 0.92f);

        // ---------- state ----------

        /// <summary>Current planning-HUD opacity (1 while planning, fades toward 0 during 3 s playback).</summary>
        float hudAlpha = 1f;

        /// <summary>Real-time slow-mo window during live playback when a hit or kill lands (purely visual pacing).</summary>
        float playSlowUntil, playSlowScale = 1f;

        /// <summary>Turn-start specific energy (ft) recorded just before resolving a turn, for the debrief delta.</summary>
        double energyBeforeTurnFt;
        string turnDebriefText;
        float turnDebriefUntil;

        struct CombatCallout
        {
            public string text;
            public Color color;
            public Vector3 world;
            public float born;
            public bool big;
        }
        readonly List<CombatCallout> playbackCallouts = new List<CombatCallout>(8);

        // cached styles & 9-slice textures
        GUIStyle chessFlyBtn, chessLockBtn, chessPillBtn, chessCardTitle, chessBadge, chessCallout, chessCalloutBig;
        Texture2D chessGoldTex, chessGoldHotTex, chessOliveTex, chessOliveHotTex, chessRedTex, chessRedHotTex;

        // ---------- HUD fade & playback slow-mo ----------

        /// <summary>Smoothly fades the planning HUD out during playback and back in when planning resumes.</summary>
        void TickHudFade()
        {
            float target = (phase == Phase.Playing && !replaying) ? 0f : 1f;
            float rate = target < hudAlpha ? (1f / HudFadeOutSec) : (1f / HudFadeInSec);
            hudAlpha = Mathf.MoveTowards(hudAlpha, target, Time.unscaledDeltaTime * rate);
        }

        /// <summary>Visual playback speed multiplier: dips into brief slow-mo on impacts/kills unless fast-forwarding with Tab or running a bot.</summary>
        float PlaySpeedFactor()
        {
            bool fast = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
            if (fast) return 3f;
            if (!bot && Time.unscaledTime < playSlowUntil) return playSlowScale;
            return 1f;
        }

        /// <summary>Clear per-turn playback visuals when starting a fresh playback.</summary>
        void ChessPlaybackStarts()
        {
            playSlowUntil = 0f;
            playSlowScale = 1f;
            playbackCallouts.Clear();
        }

        /// <summary>Called as each hit lands during live 3 s playback: triggers micro slow-mo and a floating stencil callout.</summary>
        void OnPlaybackHit(HitEvent h, bool killed)
        {
            if (battle == null) return;
            Vector3 at = UnityFrame.Pos(h.pos);
            bool ours = h.shooter == 0 || (h.shooter >= 0 && h.shooter < battle.Count && battle.side[h.shooter] == battle.side[0]);
            bool hitUs = h.target == 0;
            if (killed)
            {
                if (Time.unscaledTime + KillSlowSec > playSlowUntil || KillSlowScale < playSlowScale)
                {
                    playSlowScale = KillSlowScale;
                    playSlowUntil = Time.unscaledTime + KillSlowSec;
                }
                string labelText = hitUs ? "AIRCRAFT LOST!" : ours ? "SPLASH!" : "BANDIT DOWN!";
                AddCallout(labelText, hitUs ? ChessRed : ChessGold, at, true);
            }
            else if (ours || hitUs)
            {
                if (Time.unscaledTime >= playSlowUntil)
                {
                    playSlowScale = HitSlowScale;
                    playSlowUntil = Time.unscaledTime + HitSlowSec;
                }
                string sysTag = h.system >= 0 && h.system < Systems.Count ? Systems.Short((SystemId)h.system) : "";
                string text = hitUs
                    ? (sysTag.Length > 0 ? $"TAKING FIRE · {sysTag}" : "TAKING FIRE!")
                    : (sysTag.Length > 0 ? $"HIT · {sysTag}" : "GOOD HIT!");
                AddCallout(text, hitUs ? ChessRed : ChessAmber, at, false);
            }
        }

        void AddCallout(string text, Color col, Vector3 world, bool large)
        {
            // Avoid spamming duplicate identical callouts within 0.2 s
            float now = Time.unscaledTime;
            for (int i = playbackCallouts.Count - 1; i >= 0; i--)
                if (playbackCallouts[i].text == text && now - playbackCallouts[i].born < 0.22f && !large) return;
            playbackCallouts.Add(new CombatCallout { text = text, color = col, world = world, born = now, big = large });
        }

        /// <summary>Capture player specific energy before a turn resolves so we can report the net energy change afterward.</summary>
        void ChessBeforeTurn()
        {
            if (battle == null || battle.Count == 0) return;
            energyBeforeTurnFt = SpecificEnergyFt(battle.planes[0]);
        }

        /// <summary>Build a concise 1-line tactical debrief banner right after a turn finishes resolving.</summary>
        void ChessAfterTurn()
        {
            if (battle == null || last == null || !Dogfighting || tutorial) return;
            int dealt = 0, taken = 0, kills = 0;
            foreach (var h in last.hits)
            {
                if (h.shooter == 0) { dealt++; if (h.downed) kills++; }
                if (h.target == 0) taken++;
            }
            double dEnergy = SpecificEnergyFt(battle.planes[0]) - energyBeforeTurnFt;
            double dKias = 0;
            if (last.frames != null && last.frames.Length > 0 && last.frames[0] != null && last.frames[0].Length > 1)
            {
                var f0 = last.frames[0][0];
                var f1 = last.frames[0][last.frames[0].Length - 1];
                dKias = FrameKias(f1) - FrameKias(f0);
            }
            var parts = new List<string>(4) { $"TURN {battle.turn}" };
            if (kills > 0) parts.Add(kills == 1 ? "SPLASH ONE!" : $"{kills} KILLS!");
            else if (dealt > 0) parts.Add($"{dealt} {(dealt == 1 ? "HIT" : "HITS")} DEALT");
            if (taken > 0) parts.Add($"{taken} {(taken == 1 ? "HIT" : "HITS")} TAKEN");
            if (dealt == 0 && taken == 0) parts.Add(Math.Abs(dEnergy) >= 250 ? (dEnergy > 0 ? "ENERGY GAINED" : "ENERGY TRADED") : "MANEUVER EXCHANGE");
            parts.Add($"SPEED {dKias:+0;-0;0} KT");
            turnDebriefText = string.Join("  ·  ", parts);
            turnDebriefUntil = Time.unscaledTime + DebriefShowSec;
        }

        /// <summary>Clear tactical debrief on restart.</summary>
        void ChessReset()
        {
            hudAlpha = 1f;
            playSlowUntil = 0f;
            turnDebriefText = null;
            turnDebriefUntil = 0f;
            playbackCallouts.Clear();
        }

        // ---------- Energy & kinematics helpers ----------

        /// <summary>Specific energy height H_e = h + v^2 / (2g), in feet: the universal currency of dogfighting chess.</summary>
        static double SpecificEnergyFt(FlightModel m)
        {
            double v = m.state.vel.Length;
            return m.AltFt + (v * v) / (2.0 * Atmosphere.GFtps2);
        }

        /// <summary>Indicated airspeed (KIAS) for a recorded AircraftFrame.</summary>
        static double FrameKias(AircraftFrame f) => Atmosphere.TasToIasKt(f.vel.Length * Atmosphere.FtpsToKt, f.pos.z);

        // ---------- Styles ----------

        void EnsureChessStyles()
        {
            if (chessFlyBtn != null) return;
            chessGoldTex = MakePlateTex(ChessGold, new Color(0.45f, 0.30f, 0.05f), new Color(1f, 0.93f, 0.58f));
            chessGoldHotTex = MakePlateTex(new Color(1f, 0.87f, 0.40f), new Color(0.45f, 0.30f, 0.05f), Color.white);
            chessOliveTex = MakePlateTex(new Color(0.22f, 0.25f, 0.16f, 0.95f), new Color(0.75f, 0.70f, 0.52f, 0.9f), new Color(0.12f, 0.14f, 0.09f));
            chessOliveHotTex = MakePlateTex(new Color(0.32f, 0.36f, 0.22f, 0.98f), ChessGold, new Color(0.14f, 0.16f, 0.10f));
            chessRedTex = MakePlateTex(new Color(0.68f, 0.14f, 0.10f, 0.95f), new Color(1f, 0.75f, 0.55f), new Color(0.30f, 0.05f, 0.04f));
            chessRedHotTex = MakePlateTex(new Color(0.84f, 0.20f, 0.14f, 0.98f), ChessGold, new Color(0.35f, 0.06f, 0.05f));

            chessFlyBtn = new GUIStyle(GUI.skin.label)
            {
                font = Ooda.UI.BriefingStyle.Stencil,
                fontSize = 20,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(5, 5, 5, 5),
                padding = new RectOffset(10, 10, 2, 2),
            };
            chessFlyBtn.normal.background = chessGoldTex;
            chessFlyBtn.hover.background = chessFlyBtn.active.background = chessGoldHotTex;
            chessFlyBtn.normal.textColor = chessFlyBtn.hover.textColor = chessFlyBtn.active.textColor = ChessGoldDark;

            chessLockBtn = new GUIStyle(chessFlyBtn) { fontSize = 15 };
            chessLockBtn.normal.background = chessRedTex;
            chessLockBtn.hover.background = chessLockBtn.active.background = chessRedHotTex;
            chessLockBtn.normal.textColor = chessLockBtn.hover.textColor = chessLockBtn.active.textColor = ChessCream;

            chessPillBtn = new GUIStyle(chessFlyBtn) { fontSize = 14 };
            chessPillBtn.normal.background = chessOliveTex;
            chessPillBtn.hover.background = chessPillBtn.active.background = chessOliveHotTex;
            chessPillBtn.normal.textColor = chessPillBtn.hover.textColor = chessPillBtn.active.textColor = ChessCream;

            chessCardTitle = new GUIStyle(GUI.skin.label)
            {
                font = Ooda.UI.BriefingStyle.Stencil,
                fontSize = 18,
                wordWrap = false,
                clipping = TextClipping.Clip,
                alignment = TextAnchor.MiddleLeft,
            };
            chessCardTitle.normal.textColor = ChessGold;

            chessBadge = new GUIStyle(GUI.skin.label)
            {
                font = Ooda.UI.BriefingStyle.Stencil,
                fontSize = 14,
                wordWrap = false,
                alignment = TextAnchor.MiddleCenter,
            };
            chessBadge.normal.textColor = ChessCream;

            chessCallout = new GUIStyle(GUI.skin.label) { font = Ooda.UI.BriefingStyle.Stencil, fontSize = 22, wordWrap = false, alignment = TextAnchor.MiddleCenter };
            chessCalloutBig = new GUIStyle(chessCallout) { fontSize = 36 };
        }

        static Texture2D MakePlateTex(Color fill, Color rim, Color bevel)
        {
            const int N = 16;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int e = Mathf.Min(Mathf.Min(x, y), Mathf.Min(N - 1 - x, N - 1 - y));
                    bool corner = (x < 1 || x > N - 2) && (y < 1 || y > N - 2);
                    var c = corner ? Color.clear : e < 2 ? rim : e == 2 ? bevel : fill;
                    if (e > 2) c = Color.Lerp(c, Color.black, 0.12f * (1f - (float)y / N));
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        static void DrawChessCard(Rect r)
        {
            Fill(r, ChessPanelBg);
            Fill(new Rect(r.x, r.y, r.width, 2), ChessPanelEdge);
            Fill(new Rect(r.x, r.yMax - 1, r.width, 1), new Color(ChessPanelEdge.r, ChessPanelEdge.g, ChessPanelEdge.b, 0.45f));
            Fill(new Rect(r.x, r.y, 1, r.height), new Color(ChessPanelEdge.r, ChessPanelEdge.g, ChessPanelEdge.b, 0.45f));
            Fill(new Rect(r.xMax - 1, r.y, 1, r.height), new Color(ChessPanelEdge.r, ChessPanelEdge.g, ChessPanelEdge.b, 0.45f));
        }

        // ---------- 1. Top-Left Energy Duel Telemetry Card ----------

        /// <summary>
        /// Draws the unified, chess-focused top-left telemetry card:
        /// your plane + planned end-of-turn KIAS/Alt delta, corner-speed cue, enemy KIAS/Alt/aspect,
        /// specific-energy comparison, ammo (plus missiles/flares only when carried), and systems health.
        /// Returns the Y coordinate directly below the card (for bomber/help stacking).
        /// </summary>
        float DrawChessTelemetry(FlightModel me, FlightModel them, string themName)
        {
            EnsureChessStyles();
            bool planning = phase == Phase.Planning || phase == Phase.Thinking;
            bool ownRow = !ctl.pictures || ctl.lights.width <= 0;
            bool havePlanEnd = planning && preview != null && preview.frames != null && preview.frames.Length > 0 && preview.frames[0] != null && preview.frames[0].Length > 1;

            // Compact by default: your speed and the planned end of the turn, ammo, and one line on the bandit with who
            // has the energy. A click on the card opens the details (the bandit's speed and height, its damage), kept.
            bool detail = Ooda.App.Progress.HudDetail;
            // In the Cloud Duel the board says how your speed stands against corner speed and who has the energy, so the
            // compact card leaves both out (the energy line comes back with the details).
            bool edgeLine = !cloudDuel || detail;
            // The Cloud Duel's compact card is only what nothing else on the screen says: where the plan leaves you at
            // the end of the turn, and what you have left to shoot. Your speed, height and G now are on the dials in the
            // cockpit (when the dials are drawn), and the bandit's range and height are written on the board by it.
            bool lean = cloudDuel && !detail;
            // (On the lean screen the head-up display has your speed, the end of the turn and what you have left to
            // shoot, so the card is down to the plane's name and the turn.)
            bool nowRow = !lean, foeRow = !lean;
            havePlanEnd &= !lean;
            // The lean screen has no corner card at all: the head-up display says everything (F6 brings the card back).
            if (lean) return 10f;
            float cardW = 412f;
            float y = 16f;
            float cardH = 6f + 28f + (nowRow ? 21f : 0f) + (havePlanEnd ? 22f : 0f) + (ownRow ? 20f : 0f) + (lean ? 0f : 23f) + (foeRow ? 6f + 20f : 0f) + (edgeLine ? 22f : 12f)
                        + (detail ? 19f + 20f + 12f : 0f) + 8f;   // (the details end with a row as wide as the card: room under it for the "less")
            Rect card = new Rect(10, 10, cardW, cardH);
            guiRects.Add(card);
            DrawChessCard(card);
            if (GUI.Button(card, GUIContent.none, GUIStyle.none)) Ooda.App.Progress.HudDetail = !detail;
            var moreStyle = Kept(small, "chessMore", gs => { gs.alignment = TextAnchor.LowerRight; gs.fontSize = 11; gs.wordWrap = false; });
            moreStyle.normal.textColor = ChessMuted;
            GUI.Label(new Rect(card.x, card.yMax - 18f, card.width - 8f, 16f), detail ? "click: less" : "click: more", moreStyle);

            var line = Kept(label, "chessLine", gs => { gs.wordWrap = false; gs.fontSize = 15; gs.clipping = TextClipping.Clip; });
            var subLine = Kept(small, "chessSubLine", gs => { gs.wordWrap = false; gs.fontSize = 13; gs.clipping = TextClipping.Clip; });

            string craftTitle;
            if (IsManualBomber(0))
                craftTitle = $"{battle.planes[0].numbers.name} · GUNNER";
            else
            {
                string shortCraft = DogfightSetup.Short(DogfightSetup.Of(battle.planes[0].numbers));
                craftTitle = flight.Count > 1 ? $"{FlightName(0).Split('(')[0].Trim()} · {shortCraft}" : DogfightSetup.Name(DogfightSetup.Of(battle.planes[0].numbers));
            }
            GUI.Label(new Rect(20, y, cardW - 110f, 24), craftTitle.ToUpperInvariant(), chessCardTitle);
            var turnStyle = Derive(chessCardTitle, "turn"); turnStyle.alignment = TextAnchor.MiddleRight; turnStyle.fontSize = 16; turnStyle.wordWrap = false; turnStyle.normal.textColor = ChessCream;
            GUI.Label(new Rect(cardW - 96f, y, 96f, 24), $"TURN {battle.turn + (phase == Phase.Planning ? 1 : 0)}", turnStyle);
            y += 28f;

            // Current speed, altitude, G, plus corner-speed reference
            string extra = me.RocketBurning ? "  ROCKET" : me.brakeOut ? "  BRAKE" : "";
            double corner = me.numbers.CornerKias;
            if (nowRow)
            {
                GUI.Label(new Rect(20, y, cardW - 24f, 20), $"{me.Kias:F0} KT  ·  {me.AltFt:N0} FT  ·  {me.g:F1} G{extra}", line);
                y += 21f;
            }

            // Planned end-of-turn Energy Delta (single crisp non-wrapping line)
            if (havePlanEnd)
            {
                var endF = preview.frames[0][preview.FrameCount - 1];
                double endKias = FrameKias(endF), dKias = endKias - me.Kias;
                double endAlt = endF.pos.z, dAlt = endAlt - me.AltFt;
                var deltaStyle = Derive(subLine, "energyDelta"); deltaStyle.fontStyle = FontStyle.Bold; deltaStyle.wordWrap = false;
                deltaStyle.normal.textColor = plan.overpull > 0 || endKias < me.numbers.stallKias * 1.15 ? ChessRed
                    : Math.Abs(endKias - corner) <= 35 ? ChessGold
                    : dKias >= 0 ? ChessGreen : ChessAmber;
                GUI.Label(new Rect(20, y, cardW - 24f, 19), cloudDuel ? $"END OF TURN  {endKias:F0} KT ({dKias:+0;-0;0})  ·  {dAlt:+0;-0;0} FT"
                                    : $"END {endKias:F0} KT ({dKias:+0;-0;0})  ·  {dAlt:+0;-0;0} FT  ·  CNR {corner:F0}", deltaStyle);
                y += 22f;
            }

            if (ownRow)
            {
                SystemsRow(new Rect(20, y + 2, cardW - 24f, 14), Shown(0), battle.Out(0));
                y += 20f;
            }

            if (lean) return card.yMax + 8f;

            // Show missiles/flares only when this aircraft actually carries them (clean Ammo bar in pure Tactical mode)
            string ordText = IsManualBomber(0)
                ? $"Turret Ammo {battle.ammo[0]:F1} s  ·  MAX {GunnerRangeFt:N0} FT"
                : $"Ammo {battle.ammo[0]:F1} s";
            if (battle.combat[0].missiles > 0) ordText += $"  ·  MSL {battle.missiles[0]}";
            if (battle.combat[0].radarMissiles > 0) ordText += $"  ·  RDR {battle.radarMissiles[0]}";
            if (battle.combat[0].flares > 0) ordText += $"  ·  FLR {battle.flares[0]}";
            Bar(new Rect(20, y + 2, cardW - 24f, 14), battle.ammo[0] / Math.Max(0.1, battle.combat[0].ammoSec),
                new Color(0.9f, 0.75f, 0.2f), ordText);
            y += 23f;

            if (!foeRow) return card.yMax + 8f;

            // Divider between YOU and BANDIT
            Fill(new Rect(20, y, cardW - 24f, 1), new Color(ChessPanelEdge.r, ChessPanelEdge.g, ChessPanelEdge.b, 0.45f));
            y += 6f;

            // Bandit geometry + speed/altitude + specific-energy comparison
            Vec3d los = them.state.pos - me.state.pos;
            double range = los.Length;
            double ata = Envelope.Angle(me.Forward, los) * 180 / Math.PI;
            double aa = Envelope.Angle(them.Forward, los) * 180 / Math.PI;
            string aspect = aa < 45 ? "ON SIX" : aa > 135 ? "HEAD-ON" : "ABEAM";
            var foeStyle = Derive(line, "foe"); foeStyle.fontStyle = FontStyle.Bold; foeStyle.fontSize = 14; foeStyle.wordWrap = false;
            foeStyle.normal.textColor = new Color(1f, 0.55f, 0.48f);
            var foeOoda = OodaScoreOfLocal(focus);
            string foeOodaTag = foeOoda.HasValue ? $" · OODA {foeOoda.Value.score}" : "";
            // one line however long the bandit's call sign: the OODA score goes first (it is in the details), then the type shrinks
            string foeText = $"{themName.ToUpperInvariant()}{(detail ? foeOodaTag : "")}  ·  {range:N0} FT  ·  {ata:F0}° ({aspect})";
            float foeRoom = cardW - 24f;
            if (foeStyle.CalcSize(new GUIContent(foeText)).x > foeRoom) foeText = $"{themName.ToUpperInvariant()}  ·  {range:N0} FT  ·  {ata:F0}° ({aspect})";
            while (foeStyle.fontSize > 10 && foeStyle.CalcSize(new GUIContent(foeText)).x > foeRoom) foeStyle.fontSize--;
            GUI.Label(new Rect(20, y, foeRoom, 20), foeText, foeStyle);
            y += 20f;

            if (detail)
            {
                double dFoeAlt = them.AltFt - me.AltFt;
                string altRel = Math.Abs(dFoeAlt) < 150 ? "CO-ALT" : dFoeAlt > 0 ? $"+{dFoeAlt:F0} FT HIGH" : $"{-dFoeAlt:F0} FT LOW";
                GUI.Label(new Rect(20, y, cardW - 24f, 19), $"BANDIT: {them.Kias:F0} KT  ·  {them.AltFt:N0} FT  ({altRel})", subLine);
                y += 19f;
            }

            // Specific Energy Duel indicator
            double energyDiff = SpecificEnergyFt(me) - SpecificEnergyFt(them);
            var edgeStyle = Derive(subLine, "edge"); edgeStyle.fontStyle = FontStyle.Bold; edgeStyle.wordWrap = false;
            string edgeText;
            if (energyDiff >= EnergyEdgeFt) { edgeText = $"+ ENERGY EDGE (+{energyDiff:F0} FT He)"; edgeStyle.normal.textColor = ChessGreen; }
            else if (energyDiff <= -EnergyEdgeFt) { edgeText = $"- BANDIT ENERGY EDGE ({energyDiff:F0} FT He)"; edgeStyle.normal.textColor = ChessRed; }
            else { edgeText = "= EVEN ENERGY - POSITION DECIDES"; edgeStyle.normal.textColor = ChessAmber; }
            if (edgeLine)
            {
                GUI.Label(new Rect(20, y, cardW - 110f, 19), edgeText, edgeStyle);
                y += 22f;
            }

            if (detail) SystemsRow(new Rect(20, y, cardW - 24f, 14), Shown(focus), battle.Out(focus), themName);
            return card.yMax + 8f;
        }

        // ---------- 2. Streamlined Top-Right Pills & Hero FLY TURN CTA ----------

        /// <summary>
        /// Replaces the 11-button top-right utility tower:
        /// - Top-right has just 2 compact pills: Camera and Menu (Esc); replaying the last turn is R or the menu.
        /// - Lower-right above the MFD has the hero gold FLY TURN (Enter) CTA and a contextual 1-click LOCK BURST pill
        ///   whenever your planned path crosses a firing window.
        /// </summary>
        void DrawStreamlinedActions(float sw, float sh)
        {
            EnsureChessStyles();
            bool planning = phase == Phase.Planning;

            // Compact top-right strip: Menu (Esc) and Camera (V). Replaying the last turn is R, or in the menu.
            float topY = 12f, pillH = 32f, gap = 8f;
            float rx = sw - 12f;

            // (on the lean screen both are on the gun screen's options page while that screen is drawn: TurnBattle.MfdOptions.cs)
            if (!MfdHasMenu)
            {
                Rect menuBtn = new Rect(rx - 122f, topY, 122f, pillH);
                guiRects.Add(menuBtn);
                if (GUI.Button(menuBtn, "MENU (ESC)", chessPillBtn)) OpenMenu(true);
                rx = menuBtn.x - gap;

                if (view != null)
                {
                    Rect camBtn = new Rect(rx - 134f, topY, 134f, pillH);
                    guiRects.Add(camBtn);
                    if (GUI.Button(camBtn, $"CAM: {view.focus}", chessPillBtn)) view.NextFocus();
                }
            }

            // Hero FLY TURN CTA anchored right above the MFD / weapon switches (where planning finishes)
            if (phase == Phase.Planning || phase == Phase.Thinking)
            {
                float flyW = 248f, flyH = 48f;
                float flyX = sw - 14f - flyW;
                bool hasSwitches = HasAnyWeaponSwitch();
                float anchorY = hasSwitches ? Mathf.Min(ctl.switchRow.y, ctl.weapons.y) : ctl.weapons.y;
                float flyY = anchorY - flyH - 10f;
                if (flyY < 60f) flyY = 60f;
                // the Cloud Duel's lean screen keeps the corners clear: the buttons stand over the panel at the bottom centre
                if (DuelHudOn) { var act = DuelHudActionsRect(sw); flyW = act.width; flyH = act.height; flyX = act.x; flyY = act.y; }
                Rect flyRect = new Rect(flyX, flyY, flyW, flyH);
                guiRects.Add(flyRect);
                bool was = GUI.enabled;
                bool canCommit = planning && CanPlanCurrentWave;
                GUI.enabled = canCommit;
                string flyText = !canCommit ? (InitiativeWaiting || netWaiting ? "WAITING FOR OPPONENT..." : "THINKING...")
                    : (InitiativeOn && !IsFinalWave) ? "LOCK IN MOVE (ENTER)" : "FLY TURN (ENTER)";
                // on the lean screen it is ACT!, the A of OODA, in the head-up display's green
                bool hud = DuelHudOn;
                if (hud) { EnsureHudButtonStyles(); if (canCommit) flyText = "ACT!  (ENTER)"; }
                if (GUI.Button(flyRect, flyText, hud ? hudGoBtn : chessFlyBtn)) Commit();
                GUI.enabled = was;

                // Max pull, over FLY TURN: the hardest turn without overpulling, in one press
                if (canCommit && !IsManualBomber(0))
                {
                    Rect pullRect = DuelHudOn ? new Rect(flyX - HudActionGap - HudPullW, flyY, HudPullW, flyH)   // beside FLY TURN, to its left
                                              : new Rect(flyX, flyY - 40f, flyW, 34f);
                    guiRects.Add(pullRect);
                    if (GUI.Button(pullRect, "MAX PULL (Q)", DuelHudOn ? hudPlainBtn : chessPillBtn)) MaxPull();
                }

                // Contextual trigger pill beside FLY TURN: manual bombers fire strictly along their aimed turret line
                if (canCommit && IsManualBomber(0))
                {
                    if (GunnerOnTarget && !plan.gunnerFire && battle.ammo[0] > 0)
                    {
                        Rect fireRect = new Rect(flyRect.x - 214f - 10f, flyY + 4f, 214f, 40f);
                        guiRects.Add(fireRect);
                        if (GUI.Button(fireRect, "FIRE GUNNERS (F)", chessLockBtn)) ToggleGunnerFire();
                    }
                }
                else if (canCommit && DuelHudOn)
                    HudArmFireButton(new Rect(flyRect.xMax + HudActionGap, flyY, HudArmW, flyH));   // right of ACT! (TurnBattle.HudButtons.cs)
                else if (canCommit && hitWindows != null && hitWindows.Count > 0 && plan.burstEnd <= plan.burstStart)
                {
                    Rect lockRect = new Rect(flyRect.x - 210f - 10f, flyY + 4f, 210f, 40f);
                    guiRects.Add(lockRect);
                    string sure = confidencePct >= 0 ? $" · {confidencePct}%" : "";
                    if (GUI.Button(lockRect, $"LOCK BURST (F){sure}", chessLockBtn)) FireAtPredicted();
                }
            }
        }

        /// <summary>True if the current plane has any switch in WeaponSwitches (flares, chaff, bombs or arcade specials).</summary>
        bool HasAnyWeaponSwitch()
        {
            if (battle == null || battle.Count == 0) return false;
            var l = battle.combat[0];
            return l.flares > 0 || l.chaff > 0 || (l.bombSticks > 0 && battle.strike != null)
                || l.balloonMines > 0 || l.heatBlades > 0 || l.stealths > 0 || l.jammers > 0
                || l.wells > 0 || l.slowBombs > 0 || l.blinks > 0 || l.mirrors > 0
                || l.grapples > 0 || l.snowClouds > 0 || l.lanes > 0 || l.flips > 0 || l.portals > 0;
        }

        // ---------- 3. Stick Sweet-Spot / Overpull Cue (no hidden F3 needed) ----------

        /// <summary>Clean corner-turn / overpull status pill stacked cleanly above the stick and any ghostReport line.</summary>
        void DrawStickStatusBadge(float sw)
        {
            if (phase != Phase.Planning || plan.HasMarks || !ctl.pictures) return;
            EnsureChessStyles();
            bool over = plan.overpull > 0.01;
            // (the lean screen's stick pad shows both: the dot on its ring, red past it; no pill there)
            if (HudControlsOn) return;
            bool cornerPull = !over && gauge != null && gauge.Shake > 0.05f;
            if (!over && !cornerPull) return;

            float bw = over ? 268f : 204f, bh = 24f;
            float bx = ctl.stick.center.x - bw / 2f;
            // Clear both the stick caption and the ghostReport line above it (no overlap!)
            float by = ctl.stickTop - bh - 6f - (ghostReport != null ? 30f : 0f);
            by -= MovesPanelLift;
            Rect r = new Rect(bx, by, bw, bh);
            Fill(r, over ? new Color(0.62f, 0.10f, 0.08f, 0.92f) : new Color(0.24f, 0.20f, 0.05f, 0.92f));
            Fill(new Rect(r.x, r.y, r.width, 2), over ? ChessRed : ChessGold);
            var st = Derive(chessBadge, "stickBadge");
            st.normal.textColor = over ? ChessCream : ChessGold;
            GUI.Label(r, over ? "! OVERPULL - STALL RISK" : "PEAK CORNER TURN", st);
        }

        // ---------- 4. 3D Threat-Cone & "IN ENEMY SIGHTS" Warning ----------

        /// <summary>
        /// Draws a pulsing red 3D threat corridor from any enemy whose projected guns hit your planned path,
        /// plus a red warning diamond around your ghost so dodging incoming fire is immediately readable in 3D.
        /// </summary>
        void DrawThreatMarkers3D()
        {
            if (phase != Phase.Planning || preview == null || !showProjection || (!PredictorOn && !WhatIfMode && !InitiativeOn) || JammedNow) return;
            int threats = 0;
            int shooterIdx = -1;
            Vec3d hitPos = Vec3d.Zero;
            double firstHitTime = double.MaxValue;
            foreach (var h in preview.hits)
            {
                if (h.target != 0 || h.shooter == 0) continue;
                threats++;
                if (h.time < firstHitTime) { firstHitTime = h.time; shooterIdx = h.shooter; hitPos = h.pos; }
            }
            if (threats == 0) return;

            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 7f);
            Color warnCol = new Color(1f, 0.18f, 0.15f, pulse);
            Vector3 at = UnityFrame.Pos(hitPos);

            // Red danger diamond at the predicted impact point on your path
            Vector3 right = view != null ? view.Cam.transform.right : Vector3.right;
            Vector3 up = view != null ? view.Cam.transform.up : Vector3.up;
            float rad = Mathf.Max(8f, W(at) * 24f);
            var diamond = new List<Vector3>(4) { at + up * rad, at + right * rad, at - up * rad, at - right * rad };
            lines.Strip(diamond, 1.3f, warnCol, true);

            // Threat line from the shooting enemy's position at fire time to your danger point
            if (shooterIdx >= 0 && shooterIdx < preview.frames.Length && preview.frames[shooterIdx] != null && preview.frames[shooterIdx].Length > 0)
            {
                int fi = Mathf.Clamp((int)Math.Round((firstHitTime - preview.startTime) / Math.Max(1e-4, preview.dt)), 0, preview.frames[shooterIdx].Length - 1);
                Vector3 from = UnityFrame.Pos(preview.frames[shooterIdx][fi].pos);
                lines.Line(from, at, 1.1f, new Color(1f, 0.22f, 0.18f, 0.72f * pulse));
            }
        }

        /// <summary>Floating "IN ENEMY SIGHTS" badge anchored to your ghost when an enemy's projected move hits you.</summary>
        void DrawThreatBadgeGUI()
        {
            if (phase != Phase.Planning || preview == null || !showProjection || (!PredictorOn && !WhatIfMode && !InitiativeOn) || JammedNow) return;
            int hitsOnUs = 0;
            Vec3d firstPos = Vec3d.Zero;
            double firstT = double.MaxValue;
            foreach (var h in preview.hits)
            {
                if (h.target != 0 || h.shooter == 0) continue;
                hitsOnUs++;
                if (h.time < firstT) { firstT = h.time; firstPos = h.pos; }
            }
            if (hitsOnUs == 0) return;
            EnsureChessStyles();
            var pt = GuiPoint(UnityFrame.Pos(firstPos));
            if (pt == null) return;

            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 7f);
            float bw = 228f, bh = 26f;
            Rect r = new Rect(pt.Value.x - bw / 2f, pt.Value.y - 46f, bw, bh);
            Fill(r, new Color(0.68f, 0.08f, 0.08f, 0.88f * pulse));
            Fill(new Rect(r.x, r.y, r.width, 2), ChessRed);
            var st = Derive(chessBadge, "threatBadge");
            st.normal.textColor = ChessCream;
            GUI.Label(r, $"! IN ENEMY SIGHTS ({hitsOnUs} {(hitsOnUs == 1 ? "HIT" : "HITS")})", st);
        }

        // ---------- 5. Live Playback Callouts & Turn Debrief Banner ----------

        /// <summary>Draw floating combat callouts during live 3 s playback (always full alpha even as planning HUD fades).</summary>
        void DrawPlaybackCallouts(float sw, float sh)
        {
            if (playbackCallouts.Count == 0) return;
            EnsureChessStyles();
            float now = Time.unscaledTime;
            for (int i = playbackCallouts.Count - 1; i >= 0; i--)
            {
                var c = playbackCallouts[i];
                float age = now - c.born;
                if (age > CalloutLifeSec) { playbackCallouts.RemoveAt(i); continue; }
                float alpha = Mathf.Clamp01(1f - Mathf.InverseLerp(CalloutLifeSec * 0.55f, CalloutLifeSec, age));
                var sp = GuiPoint(c.world);
                float x = sp.HasValue ? Mathf.Clamp(sp.Value.x, 180f, sw - 180f) : sw * 0.5f;
                float y = (sp.HasValue ? Mathf.Clamp(sp.Value.y, 90f, sh - 160f) : sh * 0.32f) - age * 42f;
                var st = c.big ? chessCalloutBig : chessCallout;
                var col = c.color; col.a = alpha;
                st.normal.textColor = col;
                Shadow(new Rect(x - 200f, y - 22f, 400f, 44f), c.text, st);
            }
        }

        /// <summary>Compact 1-line tactical debrief pill at the top center right after a turn completes.</summary>
        void DrawTurnDebrief(float sw)
        {
            if (phase != Phase.Planning || string.IsNullOrEmpty(turnDebriefText) || Time.unscaledTime > turnDebriefUntil) return;
            EnsureChessStyles();
            float alpha = Mathf.Clamp01((turnDebriefUntil - Time.unscaledTime) / 0.8f);
            float w = Mathf.Min(sw - 680f, 620f);
            if (w < 300f) return;
            Rect r = new Rect((sw - w) / 2f, 14f, w, 30f);
            var keep = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha * hudAlpha);
            DrawChessCard(r);
            var st = Derive(chessBadge, "debrief");
            st.normal.textColor = ChessGold;
            GUI.Label(r, turnDebriefText, st);
            GUI.color = keep;
        }
    }
}
