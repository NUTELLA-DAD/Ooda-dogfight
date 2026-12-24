using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The Cloud Duel's weapon sets (WeaponSets in the core): one set live at a time, guns, heat-seekers, radar missiles or
    /// the HARM. F5 picks the next set (Shift+F5 the one before; every letter key is taken, Z by the rudder and S by the stick); the change takes the whole coming turn, in which nothing of
    /// yours fires, and the new set is live from the turn after. Pressing round to the live set again calls the change off.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>The weapon sets are in play (the Cloud Duel).</summary>
        bool DuelSets => cloudDuel && battle != null && battle.weaponSets;

        /// <summary>Your live set: the one you fire from this turn.</summary>
        WeaponSet LiveSet => DuelSets && battle.weaponSet.Length > 0 ? battle.weaponSet[0] : WeaponSet.Guns;

        /// <summary>The set you're changing to this turn, or null if you aren't.</summary>
        WeaponSet? PendingSet => DuelSets && plan.switchTo >= 1 && plan.switchTo <= WeaponSets.Count && (WeaponSet)(plan.switchTo - 1) != LiveSet
                                 ? (WeaponSet)(plan.switchTo - 1) : (WeaponSet?)null;

        /// <summary>The set the seeker circle, the lock ring and such should show for: true when s is live and not being changed.</summary>
        bool SetReady(WeaponSet s) => !DuelSets || (LiveSet == s && PendingSet == null);

        /// <summary>
        /// For a key that arms one weapon: true (with a notice saying why) when its set isn't live, or a change is planned,
        /// so the key does nothing.
        /// </summary>
        bool DuelCold(WeaponSet s)
        {
            if (SetReady(s)) return false;
            Notice(PendingSet != null
                ? $"Changing to {WeaponSets.Name(PendingSet.Value)} this turn: nothing fires. Click {WeaponSets.Name(LiveSet)} (or F5 round to it) to call it off."
                : $"{WeaponSets.Name(s)} isn't live ({WeaponSets.Name(LiveSet)} is). Click its button (or F5) to change: it takes a whole turn.");
            return true;
        }

        /// <summary>F5: the next weapon set (step -1 the one before). Changing drops whatever you had armed this turn.</summary>
        void CycleWeaponSet(int step)
        {
            if (!DuelSets || battle.Out(0)) return;
            var from = PendingSet ?? LiveSet;
            var to = (WeaponSet)(((int)from + step + WeaponSets.Count) % WeaponSets.Count);
            if (to == LiveSet)
            {
                plan.switchTo = 0;
                Notice($"Change called off: {WeaponSets.Name(LiveSet)} stays live.");
            }
            else
            {
                plan.switchTo = 1 + (int)to;
                plan.burstStart = plan.burstEnd = 0; plan.missile = false; plan.radarMissile = false; plan.harm = false;
                duelLaunchStep = -1;
                Notice($"Changing to {WeaponSets.Name(to)}: a whole turn with nothing firing, live from the next. F5 again for the next set.");
            }
            dirty = true;
        }

        /// <summary>The weapon-set row for the block at the bottom left, and its colour.</summary>
        string WeaponSetRow(out Color colour)
        {
            colour = ChessCream;
            if (!DuelSets) return null;
            string s;
            if (PendingSet != null)
            {
                colour = ChessAmber;
                s = $"CHANGING {WeaponSets.Name(LiveSet)} > {WeaponSets.Name(PendingSet.Value)}: NOTHING FIRES THIS TURN";
            }
            else s = null;   // (your live set is the gold-framed weapon button, TurnBattle.WeaponButtons.cs: no words for it here)
            int foe = OodaFoe();
            if (foe >= 0 && foe < battle.weaponSet.Length && !battle.Out(foe) && !HiddenFromMe(foe))
                s = (s == null ? "" : s + "   ·   ") + $"BANDIT HAS {WeaponSets.Name(battle.weaponSet[foe])} LIVE";
            return s;
        }
    }
}
