using System;
using System.Collections.Generic;
using System.Linq;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// All-Out War (Turn/Core/Warfare.cs): the big raid on the Adlerhorst. A combat box of 12 B-17s in three squadrons,
    /// 16 P-51s round it in four flights (you lead Blue), and 20 Bf 109s coming at it in five Schwärme, in waves: head-on
    /// down the run-in, then from the right flank, out of the sun. It starts on the Squadron's run-in map (pick the track),
    /// and is won like the raid: every bomber still flying gets over the castle. The other escort flights hold station on
    /// the box until the 109s come near, then go to fight by themselves; the 109s hold their Schwarm until the shooting
    /// starts; your own flight stays on you until you order it (the orders bar, as in the Squadron).
    ///
    /// With this many aircraft the screen is kept readable and the frame rate up: the ghosts and the paths show only for
    /// those within ghostRangeM of you (and your target), and every aircraft gets CrowdDetail (no shadows, then no pilot,
    /// then nothing, the further it is from the camera).
    /// </summary>
    public partial class TurnBattle
    {
        [Header("All-Out War")]
        [Tooltip("The box's B-17s (squadrons of four), your side's P-51s (you and your wingmen, in flights of four) and the Bf 109s (Schwärme of four).")]
        public int warBombers = Warfare.Bombers, warEscorts = Warfare.Escorts, warFoes = Warfare.Foes;
        [Tooltip("How far down the run-in the first wave of 109s starts, m (at most four fifths of the way to the castle).")]
        public float warGapM = 9000;
        [Tooltip("From this many aircraft on, the battle is crowded: ghosts and paths only near you, and CrowdDetail on every aircraft.")]
        public int crowdFrom = 14;
        [Tooltip("When crowded, the ghosts and the paths show for aircraft within this of you, m (and always for your target).")]
        public float ghostRangeM = 3000;

        EnemyAi.Role?[] warRoles;

        bool AtWar => Playing == Mission.AllOutWar;

        /// <summary>A raid on the castle with its run-in map first: the Squadron, or All-Out War.</summary>
        bool Raiding => Playing == Mission.Squadron || AtWar;

        bool Crowded => battle != null && battle.Count >= crowdFrom;

        Battle WarBattle()
        {
            if (CanCastle)
            {
                var route = RunInRoute(RunIn);
                return Warfare.Raid(route, CastleFt, HeavyGunsFt(), out warRoles, warBombers, warEscorts, warFoes, Math.Max(160, bomberKias),
                                    Math.Min(warGapM, 0.8 * ToCastleM(route)), WorldGroundFt);
            }
            // no castle in this scene: the box flies the valley route, through the flak, and wins by getting to its end
            var valley = escortRoute.Select(Ft).ToArray();
            var flak = flakSites == null ? new Vec3d[0] : flakSites.Where(f => f != null).Select(f => Ft(f.position)).ToArray();
            return Warfare.Raid(valley, null, flak, out warRoles, warBombers, warEscorts, warFoes, bomberKias, warGapM, WorldGroundFt);
        }

        /// <summary>How far a run-in runs to the castle (its last turn point before the run on past it), m.</summary>
        static double ToCastleM(Vec3d[] route)
        {
            double ft = 0;
            for (int k = 0; k + 2 < route.Length; k++)
            {
                Vec3d leg = route[k + 1] - route[k];
                ft += Math.Sqrt(leg.x * leg.x + leg.y * leg.y);
            }
            return ft * Atmosphere.MPerFt;
        }

        /// <summary>After the AI pilots are made: each one's job in the war (the escorts' close flights guard the box, the others hunt fighters; most Schwärme go for the bombers).</summary>
        void WarPilots()
        {
            if (!AtWar || warRoles == null) return;
            for (int i = 1; i < ais.Length && i < warRoles.Length; i++)
                if (ais[i] != null && warRoles[i] is EnemyAi.Role r) ais[i].role = r;
        }

        /// <summary>After the views are made: detail by distance on every aircraft when the battle is crowded, off otherwise.</summary>
        void CrowdViews()
        {
            bool on = Crowded;
            foreach (var v in views)
            {
                if (v == null) continue;
                var c = v.GetComponent<CrowdDetail>();
                if (c == null) { if (!on) continue; c = v.gameObject.AddComponent<CrowdDetail>(); }
                c.enabled = on;
            }
            // the scene's own planes, when this battle doesn't use them, are left as they were
            foreach (var v in new[] { player, enemy, bomber })
                if (v != null && Array.IndexOf(views, v) < 0) { var c = v.GetComponent<CrowdDetail>(); if (c != null) c.enabled = false; }
        }

        /// <summary>
        /// At the start of each turn's planning: any flight that can break by itself and sees an enemy near breaks (not the
        /// plane you are on, nor any you control). Says so when it is one of yours.
        /// </summary>
        void WarEngage()
        {
            if (battle == null) return;
            var broke = Formations.Engage(battle, i => i == 0 || battle.orders[i] == Order.YouControl);
            if (broke.Count == 0) return;
            var ours = broke.Where(f => FlightSide(f) == SideOf0).Select(f => battle.flights[f].name).ToList();
            var theirs = broke.Count(f => FlightSide(f) != SideOf0);
            if (ours.Count > 0)
                Notice(ours.Count == 1 ? $"{ours[0]} flight is breaking to engage!" : $"{string.Join(" and ", ours)} flights are breaking to engage!");
            else if (theirs > 0)
                Notice(theirs == 1 ? "A Schwarm of 109s is breaking up to attack!" : $"{theirs} Schwärme of 109s are breaking up to attack!");
        }

        int FlightSide(int f)
        {
            for (int i = 0; i < battle.Count; i++) if (battle.flightOf[i] == f) return battle.side[i];
            return -1;
        }

        /// <summary>In a crowded battle, whether aircraft i's ghost and path show: near you, or your target.</summary>
        bool GhostShown(int i)
        {
            if (!Crowded || i == 0 || i == focus) return true;
            if (i < 0 || i >= battle.Count) return false;
            double r = ghostRangeM * Atmosphere.FtPerM;
            Vec3d d = battle.planes[i].state.pos - battle.planes[0].state.pos;
            return Vec3d.Dot(d, d) < r * r;
        }

        /// <summary>The war's tally for the outcome: what each side lost.</summary>
        string WarTally()
        {
            if (!AtWar || battle == null) return "";
            int foes = 0, foesDown = 0, ours = 0, oursDown = 0, bombers = 0, bombersDown = 0;
            for (int i = 0; i < battle.Count; i++)
            {
                bool gone = battle.down[i] || battle.crashed[i];
                if (battle.routes[i] != null) { bombers++; if (gone) bombersDown++; }
                else if (battle.side[i] == 0) { ours++; if (gone) oursDown++; }
                else { foes++; if (gone) foesDown++; }
            }
            return $" {foesDown} of {foes} Bf 109s shot down; lost {oursDown} of {ours} P-51s and {bombersDown} of {bombers} B-17s.";
        }

        /// <summary>The mission's name on its button.</summary>
        string MissionName => AtWar ? "All-Out War" : Playing.ToString();

        /// <summary>The war's line on the run-in map and the title.</summary>
        string WarNote => $"{warBombers} B-17s in a combat box and {warEscorts} P-51s against {warFoes} Bf 109s in waves, and the flak";
    }
}
