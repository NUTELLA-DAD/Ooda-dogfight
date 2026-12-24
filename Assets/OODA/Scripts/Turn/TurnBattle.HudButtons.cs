using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The head-up display's other buttons, on the Cloud Duel's lean screen. Beside the weapon buttons, and drawn like
    /// them (a green rectangle with a small picture and a word), are the flare button and the speed brake button; they
    /// take the place of the old switch boxes. Over the panel at the bottom centre, MAX PULL, ACT! (fly the turn: the A
    /// of OODA) and an orange ARM / FIRE button for whichever weapon is live stand in a row, ACT! in the middle of the
    /// screen. The three have the display's green and orange instead of the detailed view's gold, olive and red.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>The gap between the weapon buttons' stack and the column of flare and brake buttons beside it (points).</summary>
        const float HudUtilityGap = 10f;
        /// <summary>The ARM / FIRE button's width (points).</summary>
        const float HudArmW = 190f;
        /// <summary>The orange of ARM / FIRE: a weapon is a thing to be careful with, and it is not the bandit's red.</summary>
        static readonly Color HudOrange = new Color(1f, 0.52f, 0.10f, 1f);

        GUIStyle hudGoBtn, hudPlainBtn, hudArmBtn, hudArmedBtn;

        /// <summary>The three bottom buttons' looks, made once: ACT! solid green, MAX PULL a green outline, ARM / FIRE orange (solid once armed).</summary>
        void EnsureHudButtonStyles()
        {
            if (hudGoBtn != null) return;
            EnsureChessStyles();
            Color ink = new Color(0.02f, 0.12f, 0.04f, 1f), plate = new Color(0.03f, 0.1f, 0.05f, 0.78f);
            GUIStyle Make(GUIStyle from, int size, Color fill, Color rim, Color hot, Color text)
            {
                var s = new GUIStyle(from) { fontSize = size };
                s.normal.background = MakePlateTex(fill, rim, fill);
                s.hover.background = s.active.background = MakePlateTex(hot, rim, hot);
                s.normal.textColor = s.hover.textColor = s.active.textColor = text;
                return s;
            }
            hudGoBtn = Make(chessFlyBtn, 22, new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.92f), ink, Color.Lerp(HudGreen, Color.white, 0.35f), ink);
            hudPlainBtn = Make(chessFlyBtn, 14, plate, HudGreen, new Color(0.08f, 0.26f, 0.12f, 0.9f), HudGreen);
            hudArmBtn = Make(chessFlyBtn, 14, new Color(0.16f, 0.07f, 0.01f, 0.8f), HudOrange, new Color(0.36f, 0.16f, 0.02f, 0.9f), HudOrange);
            hudArmedBtn = Make(chessFlyBtn, 14, HudOrange, new Color(0.25f, 0.1f, 0f, 1f), Color.Lerp(HudOrange, Color.white, 0.3f), new Color(0.2f, 0.07f, 0f, 1f));
        }

        /// <summary>
        /// ARM / FIRE, right of ACT!: one button for the weapon that is live. With the guns it sets the burst on the
        /// moments the preview says would hit (and takes it off again); with a missile it arms it or makes it safe.
        /// Orange outline while safe, solid orange once something will fire this turn.
        /// </summary>
        void HudArmFireButton(Rect r)
        {
            EnsureHudButtonStyles();
            guiRects.Add(r);
            WeaponSet live = DuelSets ? LiveSet : WeaponSet.Guns;
            bool changing = DuelSets && PendingSet != null;
            bool armed; string words; System.Action press;
            if (live == WeaponSet.Heat)
            {
                armed = plan.missile;
                words = battle.missiles[0] <= 0 ? "NO IR LEFT" : armed ? $"IR FIRES AT {plan.missileAt:F0} S" : "ARM IR (G)";
                press = () => ArmMissile(!plan.missile);
            }
            else if (live == WeaponSet.Radar)
            {
                armed = plan.radarMissile;
                words = battle.radarMissiles[0] <= 0 ? "NO RADAR MSL LEFT" : armed ? "RADAR MSL ARMED" : "ARM RADAR MSL (J)";
                press = () => ArmRadarMissile(!plan.radarMissile);
            }
            else if (live == WeaponSet.Harm)
            {
                armed = plan.harm;
                words = battle.harms[0] <= 0 ? "NO HARM LEFT" : armed ? "HARM ARMED" : "ARM HARM (K)";
                press = () => ArmHarm(!plan.harm);
            }
            else
            {
                armed = plan.burstEnd > plan.burstStart;
                bool shot = hitWindows != null && hitWindows.Count > 0;
                words = armed ? "GUNS FIRE: CANCEL" : shot ? (confidencePct >= 0 ? $"FIRE GUNS (F) · {confidencePct}%" : "FIRE GUNS (F)") : "GUNS: NO SHOT";
                press = () => { if (plan.burstEnd > plan.burstStart) { plan.burstStart = plan.burstEnd = 0; dirty = true; } else FireAtPredicted(); };
            }
            if (changing) { armed = false; words = "CHANGING WEAPON"; }
            bool was = GUI.enabled;
            GUI.enabled = was && !changing;
            if (GUI.Button(r, words, armed ? hudArmedBtn : hudArmBtn)) press();
            GUI.enabled = was;
        }

        /// <summary>
        /// The flare button and the speed brake button, in a column right of the weapon buttons (which set weaponRowX
        /// and weaponRowY) and drawn like them. Flares in the duel are popped by hand while the turn plays, so the flare
        /// button is drawn in the playout too and a click there pops one, as Space does; while planning it shows how
        /// many are left. The brake button puts the speed brake out for the turn being planned, and is bright while it is out.
        /// </summary>
        void HudUtilityButtonsGui(float sw, float sh)
        {
            if (!HudControlsOn || battle.Out(0) || small == null) return;
            bool planning = phase == Phase.Planning, playing = phase == Phase.Playing && !replaying;
            if (!planning && !playing) return;
            if (!planning)
            {
                // the weapon buttons aren't drawn in the playout: find where their stack stands
                HudTapeRects(sw, sh, out Rect speedTape, out _);
                weaponRowX = speedTape.x; weaponRowY = speedTape.yMax + 14f + HudLeftRows * HudRowH + 12f;
            }
            var name = Kept(small, "HudUtility.Name", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; g.fontSize = 12; g.clipping = TextClipping.Overflow; });
            float x = weaponRowX + WeaponBtnW + WeaponBtnPickedGrow + HudUtilityGap;
            Color dark = new Color(0.02f, 0.12f, 0.04f, 1f);
            // one button: its frame, its picture, its word. "Lit" is the solid bright block the picked weapon has.
            bool Draw(int row, bool lit, bool canPress, string words, System.Action<Vector2, Color> picture)
            {
                var r = new Rect(x, weaponRowY + row * (WeaponBtnH + WeaponBtnStackGap), WeaponBtnW, WeaponBtnH);
                guiRects.Add(r);
                Color ink = lit ? dark : canPress ? HudGreen : HudDim;
                Color frame = lit || canPress ? HudGreen : new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.4f);
                Fill(r, lit ? new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.88f) : new Color(0.03f, 0.1f, 0.05f, 0.3f));
                Fill(new Rect(r.x, r.y, r.width, 1), frame); Fill(new Rect(r.x, r.yMax - 1, r.width, 1), frame);
                Fill(new Rect(r.x, r.y, 1, r.height), frame); Fill(new Rect(r.xMax - 1, r.y, 1, r.height), frame);
                picture(new Vector2(r.center.x, r.y + 15f), ink);
                name.normal.textColor = ink;
                GUI.Label(new Rect(r.x, r.yMax - 19f, r.width, 16f), words, name);
                return canPress && !menuOpen && GUI.Button(r, GUIContent.none, GUIStyle.none);
            }

            int row = 0;
            if (battle.combat[0].flares > 0)
            {
                bool live = LiveFlaresOn;
                int left = live && playing && liveBase != null ? liveBase.flares[0] - liveTimes.Count : battle.flares[0];
                // by hand: pressable while the turn plays. (Where flares go by themselves, the button holds them back.)
                bool canPress = live ? playing && liveBase != null && newTurn && left > 0 : planning && CanPlanCurrentWave && left > 0;
                if (Draw(row++, !live && plan.holdFlares, canPress, live ? $"FLARE  {left}" : plan.holdFlares ? "FLR HELD" : $"FLARE  {left}", FlarePicture))
                { if (live) PopLiveFlare(); else ToggleFlares(); }
            }
            if (planning && Draw(row++, plan.brake, CanPlanCurrentWave, plan.brake ? "BRAKE OUT" : "BRAKE (2)", BrakePicture)) ToggleBrake();
        }

        /// <summary>A flare, in plain blocks: a bright dot falling away with its smoke trailing up and back.</summary>
        static void FlarePicture(Vector2 c, Color ink)
        {
            Fill(new Rect(c.x + 6f, c.y + 1f, 7f, 7f), ink);                                  // the flare
            for (int k = 0; k < 4; k++) Fill(new Rect(c.x + 1f - k * 7f, c.y - 1f - k * 2f, 5f, 3f), new Color(ink.r, ink.g, ink.b, ink.a * (0.8f - k * 0.17f)));   // its trail
            Fill(new Rect(c.x + 16f, c.y + 3.5f, 6f, 2f), ink); Fill(new Rect(c.x + 8.5f, c.y + 11f, 2f, 3f), ink);   // sparks
        }

        /// <summary>A speed brake, in plain blocks: the fuselage from above, with a slab standing out into the wind on each side.</summary>
        static void BrakePicture(Vector2 c, Color ink)
        {
            Fill(new Rect(c.x - 26f, c.y - 2f, 52f, 4f), ink);      // the fuselage
            Fill(new Rect(c.x + 22f, c.y - 1f, 7f, 2f), ink);       // its nose
            Fill(new Rect(c.x - 8f, c.y - 9f, 4f, 7f), ink);        // the brakes, out
            Fill(new Rect(c.x - 8f, c.y + 2f, 4f, 7f), ink);
            Fill(new Rect(c.x - 27f, c.y - 6f, 3f, 12f), ink);      // the tail
        }
    }
}
