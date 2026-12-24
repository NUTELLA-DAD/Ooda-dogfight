using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// The Cloud Duel, a prototype of the trimmed-down game: one on one in the Cloud Sea, your P-51 against a Bf 109, both
    /// carrying four heat-seekers and a big bucket of flares, popped live with Space while the turn plays (see
    /// Heat.LiveFlareChance). The missiles are fired by hand, no auto launch: hold the bandit in the seeker's cone for a
    /// second to lock (the light goes steady), then pick the moment; unlocked, the seeker takes whatever looks hottest in its narrow cone then (see Seeker), so you judge the shot from the IR view. A cloud between a seeker and its target hides the heat. The turn-circle chessboard (TurnGrid) lies
    /// under the fight. The rest is the ordinary dogfight, so it can grow (radar, debris, bigger flights) without a new engine.
    /// </summary>
    public static class CloudDuel
    {
        /// <summary>Heat-seekers each plane carries in the duel.</summary>
        public const int Missiles = 4;
        /// <summary>Flares each plane carries in the duel.</summary>
        public const int Flares = 30;

        /// <summary>The duel's setup: P-51 against a Bf 109 over the Cloud Sea, a random start, missiles and flares on, no arcade.</summary>
        public static DogfightSetup Setup() => new DogfightSetup
        {
            ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 },
            randomStart = true, randomArena = false, arena = Arenas.CloudIndex,
            arcade = false, straightMissiles = true, straightFlares = true, straightRocket = false, straightPredictor = true,
        };

        /// <summary>
        /// The player's own fight played by the duel's rules: this is what Play on the title screen flies (the game's normal
        /// play). Their planes, pilots, side sizes, arena and start are kept; the rules are the duel's (no arcade, missiles
        /// and flares on, no rocket, the enemy predictor) and Bomber Defense is off.
        /// </summary>
        public static DogfightSetup Rules(DogfightSetup picked)
        {
            var s = picked.Copy();
            s.arcade = false;
            s.straightMissiles = true; s.straightFlares = true; s.straightRocket = false; s.straightPredictor = true;
            s.bomberDefense = false;
            return s;
        }

        /// <summary>Make a battle built from Setup a Cloud Duel: seekers by hand, and everyone's missiles and flares as above.</summary>
        public static void Arm(Battle b)
        {
            b.manualSeekers = true;
            b.gunHeatLimit = true;   // guns never run dry, but overheat (GunHeat)
            b.weaponSets = true;     // one weapon set live at a time, a whole turn to change (WeaponSets)
            b.dopplerRadar = true;   // every plane a Doppler radar, radar missiles and a HARM (Radar.DuelRangeFt)
            b.combat = (CombatNumbers[])b.combat.Clone();
            for (int i = 0; i < b.Count; i++)
            {
                if (b.combat[i].manualTurret) continue;
                b.missiles[i] = Missiles;
                b.flares[i] = Flares;
                var c = b.combat[i].Copy();
                c.radarRangeFt = Radar.DuelRangeFt; c.radarMissiles = Radar.DuelMissiles; c.chaff = Radar.DuelChaff;
                b.combat[i] = c;
                b.radarMissiles[i] = Radar.DuelMissiles;
                b.chaff[i] = Radar.DuelChaff;
                b.harms[i] = Radar.DuelHarms;
                b.radarOn[i] = b.RadarSetLive(i);   // dark until the radar missiles are the live set
            }
        }
    }
}
