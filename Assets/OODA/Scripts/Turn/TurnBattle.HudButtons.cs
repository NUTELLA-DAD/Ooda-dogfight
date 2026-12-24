using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The head-up display's other buttons, on the Cloud Duel's lean screen. Beside the weapon buttons on the weapons
    /// screen (TurnBattle.MfdStores.cs), and drawn like them (a green rectangle with a small picture and a word), are
    /// the flare button and the speed brake button; they take the place of the old switch boxes. Over the panel at the bottom centre, MAX PULL, ACT! (fly the turn: the A
    /// of OODA) and an ARM / FIRE button for whichever weapon is live stand in a row, ACT! in the middle of the
    /// screen. The three are green outlines (ARM / FIRE solid amber once armed) instead of the detailed view's gold, olive and red.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>The ARM / FIRE button's width (points).</summary>
        const float HudArmW = 190f;
        /// <summary>The amber of ARM / FIRE once armed: something will fire this turn, which needs your eye (it is not the bandit's red).</summary>
        static readonly Color HudOrange = new Color(1f, 0.52f, 0.10f, 1f);

        GUIStyle hudGoBtn, hudPlainBtn, hudArmBtn, hudArmedBtn;

        /// <summary>The three bottom buttons' looks, made once: thin green outlines, ACT! faintly filled, ARM / FIRE solid amber once armed.</summary>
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
            Color clear = new Color(0.02f, 0.06f, 0.03f, 0.22f), hot = new Color(0.1f, 0.34f, 0.16f, 0.6f);
            // ACT! is the one filled button (faintly): it is where every turn ends. The others are outlines.
            hudGoBtn = Make(chessFlyBtn, 22, new Color(HudGreen.r * 0.25f, HudGreen.g * 0.45f, HudGreen.b * 0.3f, 0.55f), HudGreen, new Color(0.16f, 0.5f, 0.24f, 0.8f), HudGreen);
            hudPlainBtn = Make(chessFlyBtn, 14, clear, HudGreen, hot, HudGreen);
            // ARM / FIRE is green like the rest until something will fire this turn; then it is solid amber, since that needs your eye
            hudArmBtn = Make(chessFlyBtn, 14, clear, HudGreen, hot, HudGreen);
            hudArmedBtn = Make(chessFlyBtn, 14, HudOrange, new Color(0.25f, 0.1f, 0f, 1f), Color.Lerp(HudOrange, Color.white, 0.3f), new Color(0.2f, 0.07f, 0f, 1f));
        }

        /// <summary>
        /// ARM / FIRE, right of ACT!: one button for the weapon that is live. With the guns it sets the burst on the
        /// moments the preview says would hit (and takes it off again); with a missile it arms it or makes it safe.
        /// A green outline while safe, solid amber once something will fire this turn.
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

        /// <summary>Where the flare and brake buttons go, one over the other: the weapons screen sets it each frame.</summary>
        Rect utilityArea;

        /// <summary>
        /// The flare button and the speed brake button, in utilityArea on the weapons screen, drawn like the weapon
        /// buttons. Flares: while you plan, a click swaps between AUTO (bright; they go by themselves at each missile
        /// that closes in) and HAND; by hand, a click on it while the turn plays pops one, as Space does. Online and in
        /// the tutorial flares always go by themselves, and the button holds them back for a turn instead. The brake
        /// button puts the speed brake out for the turn being planned, and is bright while it is out.
        /// </summary>
        void HudUtilityButtonsGui()
        {
            if (!HudControlsOn || battle.Out(0) || small == null) return;
            bool planning = phase == Phase.Planning, playing = phase == Phase.Playing && !replaying;
            var name = Kept(small, "HudUtility.Name", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; g.fontSize = 12; g.clipping = TextClipping.Overflow; });
            float ch = (utilityArea.height - WeaponBtnGap) / 2f;
            Color dark = new Color(0.02f, 0.12f, 0.04f, 1f);
            // one button: its frame, its picture, its word. "Lit" is the solid bright block the picked weapon has.
            bool Draw(int row, bool lit, bool canPress, string words, System.Action<Vector2, Color> picture)
            {
                var r = new Rect(utilityArea.x, utilityArea.y + row * (ch + WeaponBtnGap), utilityArea.width, ch);
                guiRects.Add(r);
                Color ink = lit ? dark : canPress ? HudGreen : HudDim;
                Color frame = lit || canPress ? HudGreen : new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.4f);
                Fill(r, lit ? new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.88f) : new Color(0.03f, 0.1f, 0.05f, 0.3f));
                Fill(new Rect(r.x, r.y, r.width, 1), frame); Fill(new Rect(r.x, r.yMax - 1, r.width, 1), frame);
                Fill(new Rect(r.x, r.y, 1, r.height), frame); Fill(new Rect(r.xMax - 1, r.y, 1, r.height), frame);
                picture(new Vector2(r.center.x, r.y + (r.height - 19f) / 2f), ink);
                name.normal.textColor = ink;
                GUI.Label(new Rect(r.x, r.yMax - 19f, r.width, 16f), words, name);
                return canPress && !menuOpen && GUI.Button(r, GUIContent.none, GUIStyle.none);
            }

            if (battle.combat[0].flares > 0)
            {
                bool choice = cloudDuel && !Online && !tutorial;   // the duel alone: flares by hand or by themselves
                bool byHand = LiveFlaresOn;
                int left = byHand && playing && liveBase != null ? liveBase.flares[0] - liveTimes.Count : battle.flares[0];
                bool canPlan = planning && CanPlanCurrentWave;
                if (choice)
                {
                    bool pop = byHand && playing && liveBase != null && newTurn && left > 0;
                    string words = duelAutoFlares ? $"FLARES AUTO  {left}" : playing ? $"FLARE  {left}  (SPACE)" : $"FLARES BY HAND  {left}";
                    if (Draw(0, duelAutoFlares, canPlan || pop, words, FlarePicture))
                    {
                        if (pop) PopLiveFlare();
                        else
                        {
                            duelAutoFlares = !duelAutoFlares;
                            Notice(duelAutoFlares ? "Flares AUTO: a pair goes by itself at each missile that closes in." : "Flares BY HAND: pop each one with Space, or a click here, while the turn plays.");
                        }
                    }
                }
                else if (Draw(0, plan.holdFlares, canPlan && left > 0, plan.holdFlares ? "FLARES HELD" : $"FLARES AUTO  {left}", FlarePicture)) ToggleFlares();
            }
            if (Draw(1, plan.brake, planning && CanPlanCurrentWave, plan.brake ? "BRAKE OUT  (2)" : "SPEED BRAKE  (2)", BrakePicture)) ToggleBrake();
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
