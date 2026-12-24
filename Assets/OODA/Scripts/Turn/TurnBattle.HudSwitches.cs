using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The weapons screen's buttons in every dogfight but the Cloud Duel (which has its four weapon sets instead):
    /// one thin green button for each switch the painted cockpit would have. First the missiles you carry (a click
    /// arms one for this turn, or makes it safe), then the engine's (rocket, speed brake, a jet's burner), then the
    /// rest (holding flares back, the bomb release, the arcade specials). A button that is on for this turn is a solid
    /// green block; one you cannot use is faint. Each shows its key, and how many are left, under its name. What a
    /// click does is the cockpit switch's own action (TurnBattle.Switches.cs), so the two screens cannot disagree.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>The tallest a button gets (points), and the gap between two.</summary>
        const float HudSwitchMaxH = 58f, HudSwitchGap = 6f;

        readonly List<SwitchSpec> hudSwitches = new List<SwitchSpec>(16);

        /// <summary>How many columns the buttons stand in, for n of them: few buttons are big, many are small.</summary>
        static int HudSwitchColumns(int n) => n <= 2 ? Mathf.Max(1, n) : n <= 4 ? 2 : n <= 9 ? 3 : 4;

        /// <summary>The buttons, filling area from its top left.</summary>
        void HudSwitchGrid(Rect area)
        {
            if (battle.Out(0) || small == null) return;
            var load = battle.combat[0];
            hudSwitches.Clear();
            if (load.missiles > 0)
                hudSwitches.Add(Sw(plan.missile ? "IR ARMED" : "IR MISSILE", $"G  ({battle.missiles[0]})", plan.missile, plan.missile || battle.missiles[0] > 0, LampRed, () => ArmMissile(!plan.missile)));
            if (load.radarMissiles > 0)
                hudSwitches.Add(Sw(plan.radarMissile ? "RADAR ARMED" : "RADAR MSL", $"J  ({battle.radarMissiles[0]})", plan.radarMissile, plan.radarMissile || battle.radarMissiles[0] > 0, LampRed, () => ArmRadarMissile(!plan.radarMissile)));
            hudSwitches.AddRange(EngineSpecs());
            hudSwitches.AddRange(WeaponSpecs());
            int n = hudSwitches.Count;
            if (n == 0) return;

            int cols = HudSwitchColumns(n), rows = (n + cols - 1) / cols;
            float cw = (area.width - HudSwitchGap * (cols - 1)) / cols;
            float ch = Mathf.Min(HudSwitchMaxH, (area.height - HudSwitchGap * (rows - 1)) / rows);
            var name = Kept(small, "HudSwitch.Name", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; g.fontSize = 12; g.clipping = TextClipping.Overflow; });
            var key = Kept(small, "HudSwitch.Key", g => { g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; g.fontSize = 10; g.clipping = TextClipping.Overflow; });
            Color dark = new Color(0.02f, 0.12f, 0.04f, 1f);
            Action clicked = null;
            for (int k = 0; k < n; k++)
            {
                var s = hudSwitches[k];
                var r = new Rect(area.x + (k % cols) * (cw + HudSwitchGap), area.y + (k / cols) * (ch + HudSwitchGap), cw, ch);
                guiRects.Add(r);
                // on for this turn: a solid bright block with dark words; off: a thin outline; no use: a faint one
                Color ink = s.on ? dark : s.enabled ? HudGreen : HudDim;
                Color frame = s.on || s.enabled ? HudGreen : new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.4f);
                Fill(r, s.on ? new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.88f) : new Color(0.03f, 0.1f, 0.05f, 0.3f));
                HudBox(r, frame);
                bool two = ch >= 30f;   // room for the key under the name
                name.normal.textColor = ink;
                GUI.Label(two ? new Rect(r.x, r.center.y - 15f, r.width, 16f) : r, s.name, name);
                if (two)
                {
                    key.normal.textColor = s.on ? dark : HudDim;
                    GUI.Label(new Rect(r.x, r.center.y + 1f, r.width, 14f), s.key, key);
                }
                if (s.enabled && !controlsLocked && !menuOpen && GUI.Button(r, GUIContent.none, GUIStyle.none)) clicked = s.click;
            }
            clicked?.Invoke();
        }
    }
}
