using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The weapons screen: a second screen on the Cloud Duel's lean display, left of the stick as the gun screen is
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

        /// <summary>The whole weapons screen in r: the bezel, the glass, and the buttons on it.</summary>
        void StoresMfd(Rect r)
        {
            if (r.width <= 0 || battle.Out(0)) return;
            if (mfdText == null) return;   // (the gun screen makes the glass's styles; it is drawn in the same frame)
            guiRects.Add(r);
            Fill(r, MfdBezelEdge);
            Fill(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), MfdBezel);
            foreach (var (sx, sy) in new[] { (r.x + 7, r.y + 7), (r.xMax - 11, r.y + 7), (r.x + 7, r.yMax - 11), (r.xMax - 11, r.yMax - 11) })
            { Fill(new Rect(sx, sy, 4, 4), MfdOsbDark); Fill(new Rect(sx + 1, sy + 1, 2, 2), MfdBezelEdge); }
            float rim = Mathf.Clamp(r.height * 0.09f, 20f, 30f);
            Rect glass = new Rect(r.x + rim, r.y + rim, r.width - 2 * rim, r.height - 2 * rim);
            Fill(new Rect(glass.x - 2, glass.y - 2, glass.width + 4, glass.height + 4), MfdOsbDark);
            Fill(glass, MfdGlass);

            var st = Derive(mfdText, "stores.head");
            st.wordWrap = false;
            st.alignment = TextAnchor.MiddleLeft; st.normal.textColor = MfdGreen;
            GUI.Label(new Rect(glass.x + 6, glass.y + 2, glass.width - 12, 14), "WEAPONS", st);
            var note = Derive(mfdSmall, "stores.note");
            note.alignment = TextAnchor.MiddleRight; note.normal.textColor = MfdDim; note.wordWrap = false;
            string chaff = battle.dopplerRadar ? $"CHAFF {battle.chaff[0]}   ·   " : "";
            GUI.Label(new Rect(glass.x + 6, glass.y + 2, glass.width - 12, 14), chaff + "F5: NEXT WEAPON", note);

            Rect body = new Rect(glass.x + 6, glass.y + 20, glass.width - 12, glass.height - 26);
            float ww = body.width * StoresWeaponShare;
            weaponArea = new Rect(body.x, body.y, ww - 6, body.height);
            utilityArea = new Rect(body.x + ww + 2, body.y, body.width - ww - 2, body.height);
            WeaponButtonsGui();
            HudUtilityButtonsGui();
        }
    }
}
