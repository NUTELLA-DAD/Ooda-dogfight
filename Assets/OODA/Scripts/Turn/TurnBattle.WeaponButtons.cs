using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The Cloud Duel's weapon buttons: four rectangles stacked under the speed tape of the head-up display, one for each weapon set (guns,
    /// heat-seekers, radar missiles, the HARM), each with a small picture of its weapon. A click picks that set, the same
    /// as stepping to it with F5: the change takes the whole coming turn, in which nothing of yours fires. The live set
    /// is a solid bright green block, a little wider than the rest (the others are faint outlines); the one you are changing to has an amber frame and says NEXT TURN; a click on the live one calls
    /// a change off. They are part of the lean screen's head-up display (TurnBattle.DuelHud.cs).
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>One button's width and height, and the gap between two (points).</summary>
        const float WeaponBtnW = 92f, WeaponBtnH = 42f, WeaponBtnGap = 6f;
        /// <summary>How much wider the picked button is than the others (points).</summary>
        const float WeaponBtnPickedGrow = 16f;
        /// <summary>Where the stack starts (points): the head-up display sets it each frame, under the speed tape and its rows.</summary>
        float weaponRowX = 10f, weaponRowY = 70f;

        /// <summary>Picks a weapon set outright (a click on its button). Picking the live one calls a planned change off.</summary>
        void PickWeaponSet(WeaponSet to)
        {
            if (!DuelSets || battle.Out(0)) return;
            if (to == LiveSet)
            {
                if (PendingSet == null) return;
                plan.switchTo = 0;
                Notice($"Change called off: {WeaponSets.Name(LiveSet)} stays live.");
            }
            else
            {
                if (PendingSet == to) return;
                plan.switchTo = 1 + (int)to;
                plan.burstStart = plan.burstEnd = 0; plan.missile = false; plan.radarMissile = false; plan.harm = false;
                duelLaunchStep = -1;
                Notice($"Changing to {WeaponSets.Name(to)}: a whole turn with nothing firing, live from the next. Click {WeaponSets.Name(LiveSet)} to call it off.");
            }
            dirty = true;
        }

        /// <summary>The row of weapon buttons, while planning (called from the head-up display).</summary>
        void WeaponButtonsGui()
        {
            if (!DuelSets || battle.Out(0)) return;
            bool canPick = phase == Phase.Planning && CanPlanCurrentWave && !controlsLocked && !menuOpen;
            var name = Kept(small, "WeaponBtn.Name", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; g.fontSize = 12; g.clipping = TextClipping.Overflow; });
            for (int k = 0; k < WeaponSets.Count; k++)
            {
                var set = (WeaponSet)k;
                bool live = set == LiveSet, next = PendingSet == set;
                // stacked, under the speed tape; the picked one (live, with no change on) is wider, so it stands out of the stack
                bool picked = live && PendingSet == null;
                var r = new Rect(weaponRowX, weaponRowY + k * (WeaponBtnH + WeaponBtnStackGap), WeaponBtnW + (picked ? WeaponBtnPickedGrow : 0f), WeaponBtnH);
                guiRects.Add(r);
                // the live set stands out; while a change is on, the live one dims (nothing fires) and the next one is amber
                // (green like the rest of the head-up display: bright for the live set, faint for the others)
                // The picked one is a solid bright green block with dark ink; the others are faint outlines.
                Color frame = next ? ChessAmber : picked ? HudGreen : new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.4f);
                Color ink = next ? ChessAmber : picked ? new Color(0.02f, 0.12f, 0.04f, 1f) : HudDim;
                Fill(r, picked ? new Color(HudGreen.r, HudGreen.g, HudGreen.b, 0.88f) : new Color(0.03f, 0.1f, 0.05f, next ? 0.7f : 0.3f));
                float edge = live || next ? 2f : 1f;
                Fill(new Rect(r.x, r.y, r.width, edge), frame); Fill(new Rect(r.x, r.yMax - edge, r.width, edge), frame);
                Fill(new Rect(r.x, r.y, edge, r.height), frame); Fill(new Rect(r.xMax - edge, r.y, edge, r.height), frame);
                WeaponPicture(set, new Vector2(r.center.x, r.y + 15f), ink);
                name.normal.textColor = ink;
                int left = WeaponRoundsLeft(set);
                string words = next ? "NEXT TURN" : left >= 0 ? $"{WeaponSets.Name(set)}  {left}" : WeaponSets.Name(set);
                GUI.Label(new Rect(r.x, r.yMax - 19f, r.width, 16f), words, name);
                if (canPick && GUI.Button(r, GUIContent.none, GUIStyle.none)) PickWeaponSet(set);
            }
        }

        /// <summary>How many rounds a set has left to fire, or -1 for the guns (which overheat instead of running out).</summary>
        int WeaponRoundsLeft(WeaponSet set) =>
            set == WeaponSet.Heat ? battle.missiles[0] : set == WeaponSet.Radar ? battle.radarMissiles[0] : set == WeaponSet.Harm ? battle.harms[0] : -1;

        /// <summary>
        /// A small picture of a weapon, made of plain blocks, centred on a point. The guns are a barrel with three rounds
        /// leaving it. Each missile is the same body, nose to the right, told apart by what is ahead of its nose: a red
        /// dot of heat for the heat-seeker, radar waves for the radar missile, and an aerial for the HARM (it homes on a
        /// radar that is switched on).
        /// </summary>
        void WeaponPicture(WeaponSet set, Vector2 c, Color ink)
        {
            if (set == WeaponSet.Guns)
            {
                Fill(new Rect(c.x - 30f, c.y - 4f, 12f, 8f), ink);    // the breech
                Fill(new Rect(c.x - 18f, c.y - 2f, 20f, 4f), ink);    // the barrel
                for (int k = 0; k < 3; k++) Fill(new Rect(c.x + 8f + k * 9f, c.y - 1f, 5f, 2f), ink);   // three rounds on their way
                return;
            }
            // the missile: body, a stepped nose, and fins at the tail
            Fill(new Rect(c.x - 30f, c.y - 2.5f, 30f, 5f), ink);
            Fill(new Rect(c.x, c.y - 1.5f, 4f, 3f), ink);
            Fill(new Rect(c.x - 30f, c.y - 7f, 5f, 14f), ink);
            Fill(new Rect(c.x - 14f, c.y - 5f, 3f, 10f), ink);
            if (set == WeaponSet.Heat)
            {
                var hot = new Color(ChessRed.r, ChessRed.g, ChessRed.b, ink.a);
                Fill(new Rect(c.x + 16f, c.y - 5f, 10f, 10f), new Color(hot.r, hot.g, hot.b, hot.a * 0.45f));   // the glow
                Fill(new Rect(c.x + 18.5f, c.y - 2.5f, 5f, 5f), hot);                                             // the heat it follows
            }
            else if (set == WeaponSet.Radar)
            {
                for (int k = 0; k < 3; k++) Fill(new Rect(c.x + 11f + k * 6f, c.y - 3f - k * 2.5f, 2f, 6f + k * 5f), ink);   // radar waves, widening
            }
            else
            {
                Fill(new Rect(c.x + 20f, c.y - 6f, 2f, 14f), ink);    // the aerial's mast
                Fill(new Rect(c.x + 15f, c.y - 8f, 12f, 2f), ink);    // and its dish, as a bar across the top
                Fill(new Rect(c.x + 17f, c.y - 4f, 8f, 2f), ink);
            }
        }
    }
}
