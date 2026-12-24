using System;
using System.Collections.Generic;
using System.Linq;
using Ooda.Flight;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ooda.Turn
{
    /// <summary>
    /// Live flares in the Cloud Duel: your flares are a reflex, not a plan. They never go by themselves; you pop one with
    /// Space (or the pad's A) while the turn plays out, and it goes out at that moment. Each has a chance to pull a missile
    /// on you off onto itself, best in the last second before it arrives and nothing three seconds out
    /// (Heat.LiveFlareChance), and better the cooler you look to it (throttle back, turn your tail away: what you planned
    /// still counts). The bucket is big (CloudDuel.Flares), so you can mash, but it drains.
    ///
    /// How a flare can change a turn already flown: the turn is flown in full before it plays (Battle.Resolve). Here the
    /// battle as it stood before the turn is kept, with everyone's plans. A press adds its moment to your plan's flare
    /// times, puts the battle back (Battle.Restore) and flies the same turn again. Everything before the press comes out the
    /// same to the frame (the same plans, the same dice), so the playout carries on from where it was without a jump, and
    /// only what follows the flare can change. The turn's record (the replay tape, your hits and the debrief line) is made
    /// again from the new result, and whether the fight is over is settled only when the playout ends.
    /// </summary>
    public partial class TurnBattle
    {
        /// <summary>The shortest time between two flares by hand, s (so a held key or a bounce doesn't empty the bucket).</summary>
        const float LiveFlareGapSec = 0.12f;

        /// <summary>The battle as it was before the turn now playing, and the plans it was flown with; null when there is none to fly again.</summary>
        Battle liveBase;
        TurnPlan?[] livePlans;
        /// <summary>The moments in the turn now playing when you popped a flare, s.</summary>
        readonly List<double> liveTimes = new List<double>();
        float liveLastPress = -1f;
        /// <summary>The fight ended in the turn now playing: settled (outcome, debrief) when the playout ends, since a flare may yet change it.</summary>
        bool liveOverPending;

        /// <summary>Flares by hand: the Cloud Duel, offline (online, both machines must fly the same turn).</summary>
        bool LiveFlaresOn => cloudDuel && !Online && !tutorial && !duelAutoFlares;   // (AUTO on the weapons screen: they go by themselves)

        /// <summary>Just before a turn is flown: your flares go live, and the battle and plans are kept to fly it again.</summary>
        void LiveFlaresBeforeTurn(TurnPlan?[] plans)
        {
            liveBase = null; livePlans = null; liveTimes.Clear(); liveOverPending = false; liveLastPress = -1f;
            if (!LiveFlaresOn || plans == null || plans.Length == 0) return;
            if (plans[0] is TurnPlan p0) { p0.liveFlares = true; p0.flareTimes = null; plans[0] = p0; }
            liveBase = battle.Clone();
            livePlans = (TurnPlan?[])plans.Clone();
        }

        /// <summary>Every frame of the playout: Space (or A) pops a flare now.</summary>
        void LiveFlaresInput()
        {
            if (liveBase == null || !newTurn || replaying || phase != Phase.Playing || menuOpen) return;
            var kb = Keyboard.current; var pad = Gamepad.current;
            bool press = kb != null && kb.spaceKey.wasPressedThisFrame || pad != null && pad.buttonSouth.wasPressedThisFrame;
            if (press) PopLiveFlare();
        }

        /// <summary>Pops a flare at this moment of the playout (Space, the pad's A, or a click on the head-up display's flare button).</summary>
        void PopLiveFlare()
        {
            if (liveBase == null || !newTurn || replaying || phase != Phase.Playing) return;
            if (battle.Out(0) && !LiveWasUpAt(playT)) return;   // already down at this moment: too late
            if (liveBase.flares[0] - liveTimes.Count <= 0) { Notice("No flares left."); return; }
            if (liveLastPress >= 0 && playT - liveLastPress < LiveFlareGapSec) return;
            double t = Math.Min(playT, turnSec - Battle.StepSec);
            liveLastPress = playT;
            liveTimes.Add(t);
            FlyTurnAgain();
            AddCallout("FLARE", ChessAmber, UnityFrame.Pos(battle.planes[0].state.pos), false);
        }

        /// <summary>Your plane was still flying at this moment of the turn now playing.</summary>
        bool LiveWasUpAt(float t)
        {
            if (last == null || last.frames.Length == 0 || last.frames[0] == null) return false;
            int k = Mathf.Clamp(Mathf.RoundToInt(t / (float)last.dt), 0, last.frames[0].Length - 1);
            return !last.frames[0][k].down;
        }

        /// <summary>Fly the turn now playing again from its start, with every flare popped so far, and make its record again.</summary>
        void FlyTurnAgain()
        {
            var old = last;
            int oldHits = old.hits.Count(h => h.shooter == 0), oldTaken = old.hits.Count(h => h.target == 0), oldKills = old.hits.Count(h => h.shooter == 0 && h.downed);
            battle.Restore(liveBase);
            var plans = (TurnPlan?[])livePlans.Clone();
            if (plans[0] is TurnPlan p0) { p0.flareTimes = liveTimes.ToArray(); plans[0] = p0; }
            last = battle.Resolve(plans, turnSec, true);
            // the record of the turn: the tape's last turn made again, your hits as they now fall, the one-line debrief
            if (tape.Count > 0) tape.RemoveAt(tape.Count - 1);
            RecordTurn();
            fightHits += last.hits.Count(h => h.shooter == 0) - oldHits;
            fightTaken += last.hits.Count(h => h.target == 0) - oldTaken;
            fightKills += last.hits.Count(h => h.shooter == 0 && h.downed) - oldKills;
            ChessAfterTurn();
            bool over = FightIsOver();
            phaseAfterPlayback = over ? Phase.Over : Phase.Planning;
            liveOverPending = over;
        }

        /// <summary>FlyTurn found the fight over: with live flares the ending waits for the playout (a flare may still save you).</summary>
        bool LiveFlaresHoldEnding(bool over)
        {
            if (!over || liveBase == null) return false;
            liveOverPending = true;
            return true;
        }

        /// <summary>The playout has ended: if the fight is over after all, settle it now (the outcome, the debrief, the log).</summary>
        void LiveFlaresPlayoutEnds()
        {
            if (liveOverPending && phaseAfterPlayback == Phase.Over) { outcome = Outcome(); FightOver(); TutorialFightOver(); }
            liveOverPending = false;
            liveBase = null; livePlans = null;
        }

        /// <summary>The line over the playout while missiles are about: how many flares are left and how to pop one.</summary>
        void LiveFlaresGui(float sw, float sh)
        {
            if (liveBase == null || !newTurn || replaying || phase != Phase.Playing || small == null) return;
            bool missileOnYou = false;
            if (last != null)
                foreach (var tr in last.traces)
                    if (tr.missile && tr.owner >= 0 && tr.owner < battle.Count && battle.side[tr.owner] != battle.side[0]) { missileOnYou = true; break; }
            int left = liveBase.flares[0] - liveTimes.Count;
            var s = Kept(small, "LiveFlares.Line", g => { g.fontStyle = FontStyle.Bold; g.alignment = TextAnchor.MiddleCenter; g.wordWrap = false; g.fontSize = missileOnYou ? 18 : 13; });
            s.normal.textColor = missileOnYou ? (Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.35f ? missileWarnColor : ChessAmber) : ChessMuted;
            // how hot you glow to it, on the colour scale: the redder, the more flares it takes (Heat.ColourLure)
            var me = battle.planes[0];
            string glow = Heat.ColourName(Heat.Engine(battle.combat[0], me.throttle, me.wepOn, me.RocketBurning));
            string text = missileOnYou ? $"MISSILE!  SPACE: FLARE  ({left} left, best in the last second, you glow {glow})" : $"SPACE: flare ({left} left)";
            // On the lean display the flare button counts the flares, so only the warning is written, clear of the
            // bottom panel; elsewhere the line is as it was.
            if (HudControlsOn && hudPanel.height > 0)
            {
                if (missileOnYou) Shadow(new Rect(sw / 2 - 400, hudPanel.y - 40f, 800, 26), $"MISSILE!  FLARE: SPACE  ({left} left, you glow {glow})", s);
                return;
            }
            Shadow(new Rect(sw / 2 - 400, sh * 0.70f, 800, 26), text, s);
        }
    }
}
