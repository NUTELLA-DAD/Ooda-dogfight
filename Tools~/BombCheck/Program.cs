// Checks of the bombs (Turn/Core/Bombing.cs, the drops in Strike.cs), without Unity: a bomb falls the way a real one
// does (gravity, drag growing with its speed, thrown ahead by the bomber's speed, along a dive), the bombsight's
// prediction and the bombs that fall agree exactly (a level run, a dive, a turn, the ground's slope), the player's own
// bombardier lets go only when planned and wherever the route flies the plane, the AI bombardiers and the toggliers of
// a box drop on the castle down every run-in track, and the falling bombs survive a clone, a swap and a snapshot.
// Usage: dotnet run   (exit code = failures)
using System;
using System.Linq;
using Ooda.Flight.Core;
using Ooda.Turn.Core;

static class Program
{
    static int fails;
    static void Check(bool ok, string what) { if (!ok) fails++; Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}"); }

    static FlightModel Plane(AircraftNumbers n, Vec3d pos, double kias, double heading, double thr = 0.8, double gammaRad = 0) =>
        new FlightModel(n, PointMass.Make(pos, Atmosphere.IasToTasKt(kias, pos.z), heading, gammaRad)) { throttle = thr };

    static double Flat0(double x, double y) => 0;

    /// <summary>Stand-in mountains (the SquadronCheck's): the castle's summit a cone, rolling high ground round it.</summary>
    static double Ground(double xFt, double yFt)
    {
        double x = xFt * Atmosphere.MPerFt, z = yFt * Atmosphere.MPerFt;
        double d = Math.Sqrt((x - Castle.X) * (x - Castle.X) + (z - Castle.Z) * (z - Castle.Z));
        double peak = Math.Max(0, 1886 * (1 - d / 3500));
        double ridge = 900 + 500 * Math.Sin(x / 1300) * Math.Cos(z / 1700);
        return Math.Max(peak, ridge) * Atmosphere.FtPerM;
    }

    // ---------- the fall itself ----------

    static void FallChecks()
    {
        Console.WriteLine("\nHow a bomb falls");
        // dropped from rest at 20,000 ft: a vacuum takes 35.3 s; a real 500 lb bomb a little more
        Bombing.Fall(new Vec3d(0, 0, 20000), Vec3d.Zero, Flat0, out var at, out double sec);
        double vac = Math.Sqrt(2 * 20000 / Atmosphere.GFtps2);
        Console.WriteLine($"  (info) from rest at 20,000 ft: {sec:F1} s (a vacuum: {vac:F1} s)");
        Check(sec > vac && sec < vac * 1.15, "from 20,000 ft it falls a little slower than in a vacuum (drag)");
        Check(Math.Abs(at.x) < 1e-6 && Math.Abs(at.y) < 1e-6 && Math.Abs(at.z) < 1e-6, "dropped from rest it lands straight below, on the ground");

        // the speed it reaches falling far: near terminal, never past it (in the thick air low down)
        Vec3d p = new Vec3d(0, 0, 3000), v = new Vec3d(0, 0, -1600);
        for (int s = 0; s < 50; s++) Bombing.Step(ref p, ref v, Battle.StepSec);
        Check(-v.z < 1600 && -v.z > Bombing.TerminalFps, $"thrown down past terminal velocity it slows toward it ({-v.z:F0} ft/s after 1 s)");

        // a B-17's run at 180 KTAS from 1,400 ft: the throw ahead, the trail behind a vacuum's
        double tas = 180 * 1.68781;
        Bombing.Fall(new Vec3d(0, 0, 1400), new Vec3d(0, tas, 0), Flat0, out var lvl, out double lsec);
        double vt = Math.Sqrt(2 * 1400 / Atmosphere.GFtps2), vacThrow = tas * vt;
        Console.WriteLine($"  (info) level at 180 KTAS from 1,400 ft: lands {lvl.y:F0} ft ahead after {lsec:F2} s (a vacuum: {vacThrow:F0} ft, {vt:F2} s): trail {vacThrow - lvl.y:F0} ft");
        Check(lvl.y < vacThrow && lvl.y > vacThrow * 0.95 && Math.Abs(lvl.x) < 1e-6, "level, it is thrown far ahead, trailing a little behind a vacuum's throw, on the line of flight");

        // a 60 degree dive at 300 KTAS from 4,000 ft: it goes almost where the nose points
        double dive = 60 * Math.PI / 180, vd = 300 * 1.68781;
        Bombing.Fall(new Vec3d(0, 0, 4000), new Vec3d(0, vd * Math.Cos(dive), -vd * Math.Sin(dive)), Flat0, out var dv, out double dsec);
        double nose = 4000 / Math.Tan(dive);
        Console.WriteLine($"  (info) 60 deg dive at 300 KTAS from 4,000 ft: lands {dv.y:F0} ft ahead after {dsec:F2} s (the nose points at {nose:F0} ft)");
        Check(dv.y < nose && dv.y > 0.6 * nose && dsec < lsec, "in a dive it lands short of where the nose points (it drops under the line as it falls), and sooner");

        // the ground's slope: the impact sits on the ground, found between the steps
        Func<double, double, double> slope = (x, y) => 500 + 0.4 * y;
        Bombing.Fall(new Vec3d(0, 0, 3000), new Vec3d(0, tas, 0), slope, out var sl, out _);
        Check(Math.Abs(sl.z - slope(sl.x, sl.y)) < 1e-6, $"on a slope it lands on the ground ({sl.y:F0} ft ahead, {sl.z:F0} ft up)");
    }

    // ---------- the bombsight and the bombs agree ----------

    /// <summary>
    /// Aircraft 0 (n, at pos, kias, a dive of gammaDeg) flies a turn on plan (the player's bombardier: bombHand, bomb at
    /// bombAt); a clone flies it first, recorded, as the planning preview does, and the stick's impacts are worked out from
    /// the clone's frame at the release step, as the bombsight does. Then the real battle flies on until every bomb lands:
    /// the largest gap between a bomb's predicted and real landing (ft), and how many landed.
    /// </summary>
    static (double worst, int landed, int predicted) Agree(AircraftNumbers n, CombatNumbers c, Vec3d pos, double kias, double gammaDeg, TurnPlan plan, Func<double, double, double> ground)
    {
        var me = Plane(n, pos, kias, Math.PI / 2, 0.8, gammaDeg * Math.PI / 180);
        var foe = Plane(AircraftNumbers.Bf109G(), new Vec3d(0, 400000, 20000), 300, 0);
        var b = new Battle(me, c, foe, CombatNumbers.Bf109G()) { groundFt = ground, dispersion = false };
        var s = new Strike { target = new Vec3d(0, 1e7, 0), alerted = true, alertBy = "test" };
        s.Size(b.Count);
        b.strike = s;
        var sim = b.Clone();
        var preview = sim.Resolve(new TurnPlan?[] { plan, TurnPlan.Holding() }, 3, true);
        int steps = preview.steps, k = 1;
        while (k < steps && k * Battle.StepSec <= plan.bombAt + 1e-9) k++;
        var f = preview.frames[0][k];
        Bombing.Release(f.pos, f.vel, f.up, out var rp, out var rv);
        var want = Bombing.StickImpacts(rp, rv, c.bombsPerStick, ground);

        var got = new System.Collections.Generic.List<BombTrace>();
        for (int t = 0; t < 40 && (t == 0 || b.strike.bombs.Count > 0); t++)
        {
            var r = b.Resolve(new TurnPlan?[] { t == 0 ? plan : TurnPlan.Straight(b.planes[0]), TurnPlan.Holding() }, 3, true);
            got.AddRange(r.bombs.Where(tr => tr.landed));
        }
        double worst = 0;
        for (int j = 0; j < want.Length; j++)
        {
            // each bomb by its place in the stick: the j-th to land (they land in the order they left, on these grounds)
            if (j >= got.Count) { worst = double.PositiveInfinity; break; }
            worst = Math.Max(worst, (got[j].impact - want[j]).Length);
        }
        return (worst, got.Count, want.Length);
    }

    static void AgreeChecks()
    {
        Console.WriteLine("\nThe bombsight and the bombs agree");
        var b17 = CombatNumbers.B17G();
        var level = new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 0.8, bomb = true, bombHand = true, bombAt = 1.37 };
        var (w, l, p) = Agree(AircraftNumbers.B17G(), b17, new Vec3d(0, 0, 9000), 160, 0, level, Flat0);
        Check(l == p && w < 1e-6, $"a B-17 level at 9,000 ft: all {l} of {p} bombs land where predicted (worst {w:E1} ft)");
        (w, l, p) = Agree(AircraftNumbers.B17G(), b17, new Vec3d(Castle.X * Atmosphere.FtPerM, (Castle.Z - 1500) * Atmosphere.FtPerM, 7600), 160, 0, level, Ground);
        Check(l == p && w < 1e-6, $"over the mountains, the bombs landing on slopes: all {l} where predicted (worst {w:E1} ft)");
        var turning = level; turning.aim = new Vec3d(0.5, 0.85, 0).Normalized; turning.bombAt = 2.6;
        (w, l, p) = Agree(AircraftNumbers.B17G(), b17, new Vec3d(0, 0, 9000), 160, 0, turning, Flat0);
        Check(l == p && w < 1e-6, $"let go in a turn: all {l} where predicted (worst {w:E1} ft)");
        // a fighter-bomber in a dive (the dive bombers to come): one big bomb
        var p51b = CombatNumbers.P51D(); p51b.bombSticks = 1; p51b.bombsPerStick = 1;
        var dive = new TurnPlan { aim = new Vec3d(0, 0.6, -0.8).Normalized, throttle = 0.3, bomb = true, bombHand = true, bombAt = 2.0 };
        (w, l, p) = Agree(AircraftNumbers.P51D(), p51b, new Vec3d(0, 0, 8000), 300, -50, dive, Flat0);
        Check(l == p && w < 1e-6, $"a P-51 let go in a 50 degree dive: its bomb lands where predicted (worst {w:E1} ft)");
    }

    // ---------- who lets go, and when ----------

    static Battle Run(Vec3d start, double heading, Vec3d target, int bombers, double hitFt = 260)
    {
        var p51 = Plane(AircraftNumbers.P51D(), start + new Vec3d(0, -2000, 1000), 160, heading, 0.6);
        var foe = Plane(AircraftNumbers.Bf109G(), new Vec3d(0, 400000, 20000), 300, 0);
        var b = new Battle(p51, CombatNumbers.P51D(), foe, CombatNumbers.Bf109G()) { groundFt = Flat0 };
        Vec3d dir = new Vec3d(Math.Cos(heading), Math.Sin(heading), 0), right = new Vec3d(dir.y, -dir.x, 0);
        var vic = new[] { (0.0, 0.0), (-220.0, 250.0), (220.0, 250.0) };
        for (int k = 0; k < bombers; k++)
        {
            var (lat, back) = vic[k % 3];
            Vec3d at = start + right * lat - dir * back;
            var route = new Route { kias = 160, points = new[] { at, target + right * lat + new Vec3d(0, 0, start.z - target.z), target + right * lat + dir * 20000 + new Vec3d(0, 0, start.z - target.z) }, next = 1 };
            b.Add(Plane(AircraftNumbers.B17G(), at, 160, heading), CombatNumbers.B17G(), 0, route);
        }
        Formations.Organise(b, 0, Scenarios.CloseUnit, Scenarios.BomberUnit);
        var s = new Strike { target = target, bombHitFt = hitFt, alerted = true, alertBy = "test" };
        s.Size(b.Count);
        b.strike = s;
        return b;
    }

    static void WhoChecks()
    {
        Console.WriteLine("\nWho lets go, and when");
        var target = new Vec3d(0, 30000, 0);
        // the AI bombardier: a lone B-17 at 9,000 ft lets go on its sight (error drawn off) and hits
        var b = Run(new Vec3d(0, 0, 9000), Math.PI / 2, target, 1);
        b.strike.aimErrFt[2] = 0;
        for (int t = 0; t < 40 && !b.Over; t++) b.Resolve(new TurnPlan?[b.Count], 3, false);
        double releaseY = 0;
        Console.WriteLine($"  (info) a lone B-17, no aim error: dropped {b.strike.dropped[2]} at {b.strike.droppedAt[2]:F2} s, {b.strike.bombsOnTarget} of {b.strike.bombsLanded} bombs on target");
        Check(b.strike.dropped[2] && b.strike.struck[2] && b.strike.bombsLanded == 12, "a lone AI bombardier drops its stick on the target");
        Check(b.Over, "the run ends once its bombs have landed");

        // the box: the lead aims, the wingmen drop on his signal, together
        b = Run(new Vec3d(0, 0, 9000), Math.PI / 2, target, 3);
        for (int i = 0; i < b.Count; i++) if (i >= 2) b.strike.aimErrFt[i] = i == 2 ? 0 : 5000;   // the wingmen's own sights way off: they mustn't use them
        for (int t = 0; t < 40 && !b.Over; t++) b.Resolve(new TurnPlan?[b.Count], 3, false);
        Console.WriteLine($"  (info) a vic of three: dropped at {string.Join(", ", Enumerable.Range(2, 3).Select(i => $"{b.strike.droppedAt[i]:F2} s"))}; struck {b.strike.Struck}, {b.strike.bombsOnTarget} of {b.strike.bombsLanded} bombs on target");
        Check(Enumerable.Range(2, 3).All(i => b.strike.dropped[i]) && Math.Abs(b.strike.droppedAt[3] - b.strike.droppedAt[2]) < 0.03 && Math.Abs(b.strike.droppedAt[4] - b.strike.droppedAt[2]) < 0.03,
              "the wing bombers drop on their lead's signal, in the same step");
        Check(b.strike.Struck == 3, "and all three sticks land on the target");

        // the player's bombardier: on the lead bomber (its route still flying it), nothing goes until planned
        b = Run(new Vec3d(0, 0, 9000), Math.PI / 2, target, 3);
        b.Swap(0, 2);   // the player takes the lead B-17's seat
        var hand = new TurnPlan { aim = b.planes[0].Forward, throttle = 0.8, bombHand = true };
        int turns = 0;
        for (; turns < 45; turns++) b.Resolve(new TurnPlan?[] { hand }, 3, false);
        Check(!b.strike.dropped[0] && b.strike.Dropped == 0 && b.strike.bombs.Count == 0, "the player's bombardier holds the bombs until told (and the box holds with him)");
        Check(b.routes[0] != null && b.planes[0].state.pos.y > target.y, "while the route flies the lead bomber on past the target");

        // the player times the release from the bombsight: arm it in the turn the release point falls in
        b = Run(new Vec3d(0, 0, 9000), Math.PI / 2, target, 3);
        b.Swap(0, 2);
        bool armed = false; double plannedAt = -1, predictedMiss = double.NaN;
        for (int t = 0; t < 40 && !b.Over; t++)
        {
            var plan = new TurnPlan { aim = b.planes[0].Forward, throttle = 0.8, bombHand = true };
            if (!armed)
            {
                // the bombsight: the preview's frames, the moment the middle bomb lands nearest the target
                var sim = b.Clone();
                var pv = sim.Resolve(new TurnPlan?[] { plan }, 3, true);
                double best = double.PositiveInfinity; int bk = -1;
                for (int k = 1; k <= pv.steps; k++)
                {
                    var f = pv.frames[0][k];
                    Bombing.Release(f.pos, f.vel, f.up, out var rp, out var rv);
                    Bombing.Fall(Bombing.StickStart(rp, rv, 5), rv, b.groundFt, out var at, out _);
                    Bombing.Miss(at, target, rv, out double sh, out _);
                    if (Math.Abs(sh) < best) { best = Math.Abs(sh); bk = k; }
                }
                if (bk > 0 && bk < pv.steps) { armed = true; plan.bomb = true; plan.bombAt = (bk - 1) * Battle.StepSec + 0.001; plannedAt = b.time + bk * Battle.StepSec; predictedMiss = best; }
            }
            b.Resolve(new TurnPlan?[] { plan }, 3, false);
        }
        Console.WriteLine($"  (info) the player's drop: planned for {plannedAt:F2} s (middle bomb {predictedMiss:F0} ft off), let go at {b.strike.droppedAt[0]:F2} s; struck {b.strike.Struck}, {b.strike.bombsOnTarget} of {b.strike.bombsLanded} on target");
        Check(armed && Math.Abs(b.strike.droppedAt[0] - plannedAt) < 1e-6, "the stick goes at the planned moment");
        Check(b.strike.struck[0] && b.strike.Struck == 3, "timed off the bombsight, the lead's stick hits, and the wingmen's on his signal");
    }

    // ---------- the raid down each track ----------

    static void RaidChecks()
    {
        Console.WriteLine("\nThe raid on the castle down each run-in track (the AI bombardiers, their errors drawn)");
        double castleTop = (1886 + Castle.TallM) * Atmosphere.FtPerM;
        var castle = new Vec3d(Castle.X * Atmosphere.FtPerM, Castle.Z * Atmosphere.FtPerM, 1886 * Atmosphere.FtPerM);
        foreach (var t in Castle.Tracks)
        {
            var route = Castle.Route(t, Ground, castleTop);
            var b = Scenarios.CastleRaid(route, castle, null, 8, 3, 160, 8000);
            b.groundFt = Ground;
            for (int i = 0; i < b.Count; i++)
                if (b.side[i] != 0) { var st = b.planes[i].state; st.pos = st.pos + new Vec3d(0, 400000, 0); b.planes[i].state = st; }
            int turns = 0;
            var lands = new System.Collections.Generic.List<BombTrace>();
            for (; turns < 80 && !b.Over; turns++) lands.AddRange(b.Resolve(new TurnPlan?[b.Count], 3, true).bombs.Where(tr => tr.landed));
            var bombers = Enumerable.Range(0, b.Count).Where(i => b.routes[i] != null).ToArray();
            var lead = bombers[0];
            Vec3d runVel = b.planes[lead].state.vel;
            string pattern = string.Join("  ", bombers.Select(i =>
            {
                var mine = lands.Where(l => l.owner == i).Select(l => { Bombing.Miss(l.impact, castle, runVel, out double sh, out double rt); return (sh, rt); }).ToArray();
                return mine.Length == 0 ? "none" : $"short {mine.Max(m => m.sh):F0} to {mine.Min(m => m.sh):F0} ft, right {mine.Average(m => m.rt):F0} ft";
            }));
            Console.WriteLine($"  (info) {t.name}: over in {turns} turns, aim errors {string.Join(", ", bombers.Select(i => $"{b.strike.aimErrFt[i]:F0}"))} ft; dropped {b.strike.Dropped}, hit {b.strike.Struck}, {b.strike.bombsOnTarget} of {b.strike.bombsLanded} bombs on it; {pattern}");
            Check(b.Over && b.strike.Dropped == bombers.Length && b.strike.bombsLanded == 12 * bombers.Length, $"{t.name}: every bomber drops and every bomb lands before the raid ends");
            Check(b.strike.Struck >= 1, $"{t.name}: the castle is hit ({b.strike.Struck} of {bombers.Length} sticks)");
        }

        // how good the AI bombardiers are: many raids with their errors drawn afresh, down the glacier track
        var r0 = Castle.Route(Castle.Tracks[1], Ground, castleTop);
        int raids = 30, hitRaids = 0, sticks = 0, sticksOn = 0;
        for (int s = 0; s < raids; s++)
        {
            var b = Scenarios.CastleRaid(r0, castle, null, 2, 3, 160, 8000);
            b.groundFt = Ground;
            var rng = new Lcg((uint)(77 + 13 * s));
            for (int i = 0; i < b.Count; i++) { b.strike.aimErrFt[i] = b.strike.aimSigmaFt * rng.Gauss(); if (b.side[i] != 0) { var st = b.planes[i].state; st.pos = st.pos + new Vec3d(0, 400000, 0); b.planes[i].state = st; } }
            for (int t = 0; t < 80 && !b.Over; t++) b.Resolve(new TurnPlan?[b.Count], 3, false);
            if (b.strike.Struck > 0) hitRaids++;
            sticks += b.strike.Dropped; sticksOn += b.strike.Struck;
        }
        Console.WriteLine($"  (info) {raids} raids over the glacier: the castle hit in {hitRaids}, {sticksOn} of {sticks} sticks on it");
        Check(hitRaids >= raids * 0.75 && hitRaids < raids, "the AI bombardiers hit the castle in most raids, but not every one (a precise drop of your own is worth it)");
    }

    // ---------- the bombs survive a clone, a swap and a snapshot ----------

    static void SurviveChecks()
    {
        Console.WriteLine("\nThe falling bombs in a clone, a swap and a snapshot");
        var target = new Vec3d(0, 30000, 0);
        var b = Run(new Vec3d(0, 0, 9000), Math.PI / 2, target, 3);
        for (int t = 0; t < 40 && b.strike.bombs.Count == 0; t++) b.Resolve(new TurnPlan?[b.Count], 3, false);
        int falling = b.strike.bombs.Count;
        Check(falling > 0, $"bombs in the air ({falling})");
        var c = b.Clone();
        c.Resolve(new TurnPlan?[c.Count], 3, false);
        Check(b.strike.bombs.Count == falling && b.strike.bombs[0].pos.z > c.strike.bombs.Where(x => x.wait == 0).Select(x => x.pos.z).DefaultIfEmpty(1e9).Min() - 1e-9, "a clone's bombs fall without moving the battle's");
        var d = b.Clone(); d.Swap(0, 2);
        Check(d.strike.bombs.Where(x => x.owner == 0).Count() == b.strike.bombs.Where(x => x.owner == 2).Count() && d.strike.dropped[0] == b.strike.dropped[2] && d.strike.sticksDropped[0] == b.strike.sticksDropped[2],
              "a swap renumbers the bombs' owners and the drops with the aircraft");
        var bytes = Wire.Encode(b);
        var e = b.Clone();
        e.strike.bombs.Clear(); e.strike.dropped = new bool[e.Count];
        Wire.Restore(e, bytes);
        Check(e.strike.bombs.Count == falling && (e.strike.bombs[0].pos - b.strike.bombs[0].pos).Length < 1e-9 && e.strike.dropped.SequenceEqual(b.strike.dropped), "a snapshot carries the falling bombs and who has dropped");
    }

    static int Main()
    {
        FallChecks();
        AgreeChecks();
        WhoChecks();
        RaidChecks();
        SurviveChecks();
        Console.WriteLine(fails == 0 ? "\nAll checks pass." : $"\n{fails} check(s) failed.");
        return fails;
    }
}
