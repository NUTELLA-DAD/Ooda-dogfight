using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The weapons screen: a second screen on the lean display, left of the stick as the gun screen is
    /// right of it. On its glass are the four weapon buttons (click one to make it live; F5 steps through them), the
    /// flare button and the speed brake button. Flares: while you plan, a click swaps them between AUTO (a pair goes by
    /// itself at each missile that closes in) and HAND (you pop each one, with Space or a click on this button while the
    /// turn plays). The buttons themselves are drawn by TurnBattle.WeaponButtons.cs and TurnBattle.HudButtons.cs.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>The share of the glass's width the weapon buttons take; the flare and brake buttons have the rest.</summary>
        const float StoresWeaponShare = 0.64f;

        /// <summary>The weapons screen's place this frame (zero when it isn't drawn).</summary>
        Rect hudStores;
        /// <summary>Flares go by themselves in the Cloud Duel (the screen's AUTO), instead of by hand.</summary>
        bool duelAutoFlares;

        /// <summary>The whole weapons screen in r: the glass in its thin green line, and the buttons on it.</summary>
        void StoresMfd(Rect r)
        {
            if (r.width <= 0 || battle.Out(0)) return;
            if (mfdText == null) return;   // (the gun screen makes the glass's styles; it is drawn in the same frame)
            guiRects.Add(r);
            MfdThinGlass(r);
            float rim = Mathf.Clamp(r.height * 0.09f, 20f, 30f);
            Rect glass = new Rect(r.x + rim, r.y + rim, r.width - 2 * rim, r.height - 2 * rim);

            var st = Derive(mfdText, "stores.head");
            st.wordWrap = false;
            st.alignment = TextAnchor.MiddleLeft; st.normal.textColor = MfdGreen;
            GUI.Label(new Rect(glass.x + 6, glass.y + 2, glass.width - 12, 14), "WEAPONS", st);
            var note = Derive(mfdSmall, "stores.note");
            note.alignment = TextAnchor.MiddleRight; note.normal.textColor = MfdDim; note.wordWrap = false;
            string chaff = battle.dopplerRadar ? $"CHAFF {battle.chaff[0]}   ·   " : "";
            Rect body = new Rect(glass.x + 6, glass.y + 20, glass.width - 12, glass.height - 26);
            // Outside the Cloud Duel there are no weapon sets to pick: the glass has one button for each switch the
            // cockpit would have (missiles, the brake, the rocket, the burner, flares, bombs, the specials).
            if (!cloudDuel)
            {
                GUI.Label(new Rect(glass.x + 6, glass.y + 2, glass.width - 12, 14), $"GUN {battle.ammo[0]:F1} S", note);
                HudSwitchGrid(body);
                SwitchWarnings(r.x, hudPanel.y - HudActionH - 14f, 760f);   // (the flip's, the jammer's and the rime's, over the row of buttons)
                return;
            }
            GUI.Label(new Rect(glass.x + 6, glass.y + 2, glass.width - 12, 14), chaff + "F5: NEXT WEAPON", note);

            float ww = body.width * StoresWeaponShare;
            weaponArea = new Rect(body.x, body.y, ww - 6, body.height);
            utilityArea = new Rect(body.x + ww + 2, body.y, body.width - ww - 2, body.height);
            WeaponButtonsGui();
            HudUtilityButtonsGui();
        }
    }
}
