using System;
using System.Collections.Generic;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// All-Out War: the big raid. A combat box of B-17s (squadrons of four: the lead squadron on the route, the high
    /// squadron above and to the right, the low squadron below and to the left, a fourth trailing low behind) flies the
    /// route to the target, with fighter flights of P-51s round it: yours close on the right (you lead Blue), another
    /// close on the left, top cover high behind and a sweep out ahead. The enemy comes in waves of Bf 109 Schwärme, each
    /// flight in formation on its leader: the first head-on down the route (two flights for the bombers, one high as top
    /// cover), the second in from the right flank further along, out of the sun, more after them from the left.
    ///
    /// Every flight but yours breaks formation by itself when an enemy comes near (FlightGroup.breakAtFt, Formations.Engage):
    /// the escorts hold station on the bombers until the 109s are close, then go to fight; the 109s stay in their Schwarm
    /// until the shooting starts. Your own flight stays on you, as in the Squadron, until you give it orders.
    /// </summary>
    public static class Warfare
    {
        /// <summary>The usual sizes: 12 B-17s, 16 P-51s (you and 15) and 20 Bf 109s.</summary>
        public const int Bombers = 12, Escorts = 16, Foes = 20;

        /// <summary>The most of each the battle takes (each flight is four; past these the frame rate suffers).</summary>
        public const int MaxBombers = 16, MaxEscorts = 24, MaxFoes = 32;

        /// <summary>An escort flight breaks when an enemy is this close to it or to the bombers (ft, about 2.7 km).</summary>
        public const double EscortBreakFt = 9000;

        /// <summary>A Schwarm breaks when one of ours is this close (ft, about 1.8 km): its leader leads it in until then.</summary>
        public const double FoeBreakFt = 6000;

        /// <summary>How near the target a stick must land to hit it, ft: the castle's own (Castle.BombHitFt). The box drops on its leads' bombsights (Strike.Bombardiers), so its pattern is wide and the outer sticks can miss.</summary>
        public const double BombHitFt = Castle.BombHitFt;

        /// <summary>The squadrons of the box, each a diamond of four on its lead: lateral (right positive), back, up from the lead bomber (ft).</summary>
        static readonly (double lat, double back, double up)[] Squadrons = { (0, 0, 0), (700, 450, 300), (-700, 450, -300), (0, 950, -550) };

        /// <summary>A diamond of four (lead, left, right, slot), in units of the bombers' spacing (Scenarios.BomberUnit).</summary>
        static readonly (double lat, double back, double up)[] Diamond = { (0, 0, 0), (-1, 1, 0), (1, 1, 0), (0, 2, -1) };

        /// <summary>A finger-four (lead, his wingman left, the element right), in units of the fighters' spacing.</summary>
        static readonly (double lat, double back, double up)[] Finger = { (0, 0, 0), (-1, 1, 1), (1, 1, -1), (2, 2, -2) };

        /// <summary>Where each escort flight's lead starts on the lead bomber: lateral, back, up (ft). Yours (Blue) first.</summary>
        static readonly (double lat, double back, double up)[] EscortPosts =
        {
            (1300, 300, 800),      // Blue: close escort, right and above
            (-1300, 300, 1000),    // Red: close escort, left
            (0, 1300, 2300),       // Green: top cover, high behind
            (500, -3800, 1500),    // Gold: the sweep, out ahead
            (2200, 1500, 1600),    // White: wide right
            (-2200, 1500, 1800),   // Purple: wide left
        };
        static readonly string[] EscortNames = { "Blue", "Red", "Green", "Gold", "White", "Purple" };

        /// <summary>The Schwärme: where each comes from (wave, lateral and back in its own frame, up over the route) and whether it goes for the bombers.</summary>
        static readonly (int wave, double lat, double back, double up, bool hunts)[] Schwarms =
        {
            (0, -1200, 0, 1500, true),    // wave 1, head-on: two for the bombers
            (0, 1200, 0, 1500, true),
            (0, 0, 1500, 3500, false),    // and top cover, high
            (1, -900, 0, 4000, true),     // wave 2, from the right flank
            (1, 900, 1200, 4800, false),
            (2, 900, 0, 3800, true),      // wave 3, from the left flank
            (2, -900, 1200, 4500, false),
            (0, 0, 3000, 2500, true),     // more behind the first wave
        };
        static readonly string[] FoeNames = { "Yellow", "White", "Black", "Brown", "Grey", "Red", "Green", "Blue" };

        /// <summary>
        /// The raid along route (feet; the first point is where the box's lead starts), against foes Bf 109s coming at it
        /// from aheadM along it (the first wave; the others from the flanks). target: where the box drops (its place in feet),
        /// or null for no target (the bombers win by getting to the end of the route). groundFt, if given, lifts any enemy
        /// flight that would start low over high ground. roles: the AI pilot's role for each aircraft (null for a bomber).
        /// Order: 0 you, 1 the first Schwarm's leader, then the bombers (squadron by squadron), then your escorts (flight by
        /// flight, yours first), then the other 109s (Schwarm by Schwarm).
        /// </summary>
        public static Battle Raid(Vec3d[] route, Vec3d? target, Vec3d[] flakSites, out EnemyAi.Role?[] roles,
                                  int bombers = Bombers, int escorts = Escorts, int foes = Foes,
                                  double bomberKias = 160, double aheadM = 9000, Func<double, double, double> groundFt = null)
        {
            bombers = Math.Max(1, Math.Min(MaxBombers, bombers));
            escorts = Math.Max(1, Math.Min(MaxEscorts, escorts));
            foes = Math.Max(1, Math.Min(MaxFoes, foes));
            Vec3d start = route[0];
            Vec3d dir = Flat(route[1] - start), right = new Vec3d(dir.y, -dir.x, 0);
            double heading = Math.Atan2(dir.y, dir.x);
            FlightModel Make(AircraftNumbers n, Vec3d pos, double kias, double hdg, double thr) =>
                new FlightModel(n, PointMass.Make(pos, Atmosphere.IasToTasKt(kias, pos.z), hdg)) { throttle = thr };
            Vec3d Around(Vec3d c, Vec3d d, Vec3d r, double lat, double back, double up) => c + r * lat - d * back + new Vec3d(0, 0, up);

            // ---- where everyone starts ----
            // the box
            var bomberAt = new List<(Vec3d pos, double lat, double up)>();
            for (int b = 0; b < bombers; b++)
            {
                var sq = Squadrons[(b / 4) % Squadrons.Length];
                var d = Diamond[b % 4];
                double lat = sq.lat + d.lat * Scenarios.BomberUnit.x, back = sq.back + d.back * Scenarios.BomberUnit.y + 1400 * (b / (4 * Squadrons.Length));
                double up = sq.up + d.up * Scenarios.BomberUnit.z;
                bomberAt.Add((Around(start, dir, right, lat, back, up), lat, up));
            }
            // the escorts, in finger-fours
            var escortAt = new List<Vec3d>();
            for (int e = 0; e < escorts; e++)
            {
                var post = EscortPosts[(e / 4) % EscortPosts.Length];
                var f = Finger[e % 4];
                double back = post.back + f.back * EscortUnit.y + 2500 * (e / (4 * EscortPosts.Length));
                escortAt.Add(Around(start, dir, right, post.lat + f.lat * EscortUnit.x, back, post.up + f.up * EscortUnit.z));
            }
            // the 109s, Schwarm by Schwarm, each wave from its own point and heading
            double aheadFt = aheadM / Atmosphere.MPerFt;
            var foeAt = new List<(Vec3d pos, double hdg, int schwarm)>();
            int schwarms = (foes + 3) / 4;
            for (int s = 0; s < schwarms; s++)
            {
                var sw = Schwarms[s % Schwarms.Length];
                double extraBack = 3500 * (s / Schwarms.Length);
                Vec3d anchor, fwd;   // where the Schwarm's frame is, and the way it flies
                if (sw.wave == 0)
                {
                    anchor = Scenarios.PointAlong(route, aheadFt, out Vec3d edir);
                    fwd = edir * -1;   // back down the route at the box
                }
                else
                {
                    // the flanks: abeam a point further along the route, 10 km out, flying in at it
                    Vec3d along = Scenarios.PointAlong(route, aheadFt * 0.75, out Vec3d edir);
                    Vec3d side = new Vec3d(edir.y, -edir.x, 0) * (sw.wave == 1 ? 1 : -1);
                    anchor = along + side * (10000 / Atmosphere.MPerFt) - edir * (aheadFt * 0.15);
                    fwd = (side * -1 + edir * 0.35).Normalized;   // in at the route, leading the box a little
                }
                Vec3d fright = new Vec3d(fwd.y, -fwd.x, 0);
                double hdg = Math.Atan2(fwd.y, fwd.x);
                for (int k = 0; k < 4 && foeAt.Count < foes; k++)
                {
                    var f = Finger[k];
                    Vec3d p = anchor + fright * (sw.lat + f.lat * FoeUnit.x) - fwd * (sw.back + extraBack + f.back * FoeUnit.y) + new Vec3d(0, 0, sw.up + f.up * FoeUnit.z);
                    foeAt.Add((p, hdg, s));
                }
            }
            // a Schwarm that would start low over high ground comes in higher, all of it together
            if (groundFt != null)
                for (int s = 0; s < schwarms; s++)
                {
                    double lift = 0;
                    foreach (var f in foeAt)
                        if (f.schwarm == s)
                        {
                            Vec3d ahead = new Vec3d(Math.Cos(f.hdg), Math.Sin(f.hdg), 0) * 1500;
                            for (int k = 0; k <= 4; k++)
                            {
                                Vec3d q = f.pos + ahead * k;
                                lift = Math.Max(lift, groundFt(q.x, q.y) + 1500 - f.pos.z);
                            }
                        }
                    if (lift > 0)
                        for (int k = 0; k < foeAt.Count; k++)
                            if (foeAt[k].schwarm == s) foeAt[k] = (foeAt[k].pos + new Vec3d(0, 0, lift), foeAt[k].hdg, s);
                }

            // ---- the battle: you, their first leader, the box, your escorts, the rest of them ----
            var battle = new Battle(
                Make(AircraftNumbers.P51D(), escortAt[0], bomberKias, heading, 0.6), CombatNumbers.P51D(),
                Make(AircraftNumbers.Bf109G(), foeAt[0].pos, 300, foeAt[0].hdg, 1), CombatNumbers.Bf109G());
            var rolesList = new List<EnemyAi.Role?> { EnemyAi.Role.Escort, Schwarms[0].hunts ? EnemyAi.Role.Hunter : EnemyAi.Role.Fighter };
            var foeIndex = new List<int> { 1 };
            for (int b = 0; b < bombers; b++)
            {
                var (pos, lat, up) = bomberAt[b];
                var pts = Scenarios.Offset(route, lat);
                if (up != 0) { var raised = new Vec3d[pts.Length]; for (int k = 0; k < pts.Length; k++) raised[k] = pts[k] + new Vec3d(0, 0, up); pts = raised; }
                var r = new Route { kias = bomberKias, points = pts, next = 1 };
                battle.Add(Make(AircraftNumbers.B17G(), pos, bomberKias, heading, 0.8), CombatNumbers.B17G(), 0, r);
                rolesList.Add(null);
            }
            for (int e = 1; e < escorts; e++)
            {
                battle.Add(Make(AircraftNumbers.P51D(), escortAt[e], bomberKias, heading, 0.6), CombatNumbers.P51D(), 0);
                int flight = e / 4;   // Blue and Red guard the bombers, the rest go for the fighters
                rolesList.Add(flight % EscortPosts.Length < 2 ? EnemyAi.Role.Escort : EnemyAi.Role.Fighter);
            }
            for (int f = 1; f < foeAt.Count; f++)
            {
                battle.Add(Make(AircraftNumbers.Bf109G(), foeAt[f].pos, 300, foeAt[f].hdg, 1), CombatNumbers.Bf109G(), 1);
                rolesList.Add(Schwarms[foeAt[f].schwarm % Schwarms.Length].hunts ? EnemyAi.Role.Hunter : EnemyAi.Role.Fighter);
                foeIndex.Add(battle.Count - 1);
            }

            if (flakSites != null && flakSites.Length > 0)
            {
                battle.flak = new FlakSite[flakSites.Length];
                for (int k = 0; k < flakSites.Length; k++)
                {
                    var g = FlakSite.SquadronGun(flakSites[k]);
                    g.phase = g.burstSec + g.pauseSec - 0.05 - 0.37 * k % (g.burstSec + g.pauseSec - 0.1);
                    battle.flak[k] = g;
                }
            }
            Scenarios.AddGunners(battle);

            // ---- the flights ----
            // ours: the box's squadrons, then the escorts in fours (you lead Blue), each holding station on the lead squadron
            Formations.Organise(battle, 0, EscortUnit, Scenarios.BomberUnit);
            for (int f = 0; f < battle.flights.Count; f++)
            {
                var fl = battle.flights[f];
                if (fl.stationOn < 0) continue;   // a squadron of the box
                int k = f - FirstEscortFlight(battle);
                fl.name = EscortNames[k % EscortNames.Length] + (k >= EscortNames.Length ? " " + (k / EscortNames.Length + 1) : "");
                fl.breakAtFt = k == 0 ? 0 : EscortBreakFt;   // yours stays on you
            }
            // theirs: each Schwarm a flight on its leader, which flies itself (no station to hold) until it breaks
            for (int s = 0; s < schwarms; s++)
            {
                var who = new List<int>();
                for (int f = 0; f < foeAt.Count; f++) if (foeAt[f].schwarm == s) who.Add(foeIndex[f]);
                var fl = Formations.Make(battle, who, FoeUnit, FoeNames[s % FoeNames.Length], -1);
                fl.breakAtFt = FoeBreakFt;
            }

            if (target.HasValue)
            {
                for (int i = 0; i < battle.Count; i++)
                    if (battle.routes[i] != null) { battle.routes[i].maxClimbDeg = Scenarios.StrikeClimbDeg; battle.routes[i].maxDescentDeg = Scenarios.StrikeDescentDeg; }
                var st = new Strike { target = target.Value, bombHitFt = BombHitFt, alerted = true, alertBy = "castle" };
                st.Size(battle.Count);
                battle.strike = st;
            }
            roles = rolesList.ToArray();
            return battle;
        }

        /// <summary>The fighters' spacing in a flight (lateral, back, up per unit of the shape, ft): looser than the Squadron's, there are more of them.</summary>
        public static readonly Vec3d EscortUnit = new Vec3d(150, 150, 30), FoeUnit = new Vec3d(250, 220, 40);

        static int FirstEscortFlight(Battle b)
        {
            for (int f = 0; f < b.flights.Count; f++) if (b.flights[f].stationOn >= 0) return f;
            return b.flights.Count;
        }

        /// <summary>How many of each side are still up: bombers, our fighters, theirs.</summary>
        public static (int bombers, int escorts, int foes) Count(Battle b)
        {
            int bombers = 0, escorts = 0, foes = 0;
            for (int i = 0; i < b.Count; i++)
            {
                if (b.Out(i)) continue;
                if (b.routes[i] != null) bombers++;
                else if (b.side[i] == 0) escorts++;
                else foes++;
            }
            return (bombers, escorts, foes);
        }

        static Vec3d Flat(Vec3d d) => new Vec3d(d.x, d.y, 0).Normalized;
    }
}
