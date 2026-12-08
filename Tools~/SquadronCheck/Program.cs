// Checks of the Squadron's raid on the castle, without Unity: the B-17s' gunners hit hard only up close, the heavy flak
// (an 88 on a time fuse) hurts less than the old quad 20 mm guns did, and each run-in track flies the bombers over the
// castle clear of the ground, where they drop and the mission ends (Tools~/BombCheck checks the bombs themselves).
// Usage: dotnet run   (exit code = failures)
using System;
using System.Linq;
using Ooda.Flight.Core;
using Ooda.Turn.Core;

static class Program
{
    static int fails;
    static void Check(bool ok, string what) { if (!ok) fails++; Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}"); }

    static FlightModel Plane(AircraftNumbers n, Vec3d pos, double kias, double heading, double thr = 0.8) =>
        new FlightModel(n, PointMass.Make(pos, Atmosphere.IasToTasKt(kias, pos.z), heading)) { throttle = thr };

    // ---------- the gunners ----------

    /// <summary>A P-51 sitting gap ft behind a B-17 (both straight and level, north at 170 KIAS) for 9 s: the gunners' hits on it, and its wear.</summary>
    static (int hits, double wear) Gunners(double gapFt, bool old, uint seed, double lateralFt = 0)
    {
        var bomber = Plane(AircraftNumbers.B17G(), new Vec3d(0, 0, 10000), 170, Math.PI / 2);
        var p51 = Plane(AircraftNumbers.P51D(), new Vec3d(lateralFt, -gapFt, 10000), 170, Math.PI / 2, 0.55);
        var b = new Battle(bomber, CombatNumbers.B17G(), p51, CombatNumbers.P51D()) { rng = new Lcg(seed * 2654435761u + 7) };
        var guns = new FlakSite[3];
        for (int k = 0; k < 3; k++)
        {
            var g = FlakSite.B17Gunner(0, 0);
            if (old) { g.aimErrorMil = 12; g.spreadMil = 4; g.closeErrorMil = 0; }
            g.pos = bomber.state.pos; g.vel = bomber.state.vel;
            g.phase = (g.burstSec + g.pauseSec) * (k + 0.5) / 3;
            guns[k] = g;
        }
        b.flak = guns;
        int hits = 0; double wear = 0;
        for (int t = 0; t < 3; t++)
        {
            var r = b.Resolve(new TurnPlan?[] { TurnPlan.Straight(b.planes[0]), new TurnPlan { aim = b.planes[1].Forward, throttle = 0.55 } }, 3);
            foreach (var h in r.hits) if (h.target == 1 && h.shooter < 0) { hits++; wear += h.wear; }
            // hold the gap (the P-51 is put back where it was relative to the bomber, as if flown station-keeping)
            var bp = b.planes[0].state; var pp = b.planes[1].state;
            pp.pos = bp.pos + new Vec3d(lateralFt, -gapFt, 0); pp.vel = bp.vel; b.planes[1].state = pp;
            if (b.down[1]) break;
        }
        return (hits, wear);
    }

    static void GunnerChecks()
    {
        Console.WriteLine("\nThe B-17s' gunners: a P-51 sitting behind a bomber for 9 s, 60 tries each");
        const int N = 60;
        double Mean(Func<uint, double> f) => Enumerable.Range(1, N).Select(s => f((uint)s)).Average();
        var gaps = new[] { 300.0, 450, 700, 1000, 1500, 2200, 2900 };
        var oldW = new double[gaps.Length]; var newW = new double[gaps.Length];
        for (int k = 0; k < gaps.Length; k++)
        {
            double g = gaps[k];
            double oh = Mean(s => Gunners(g, true, s).hits), nh = Mean(s => Gunners(g, false, s).hits);
            oldW[k] = Mean(s => Gunners(g, true, s).wear); newW[k] = Mean(s => Gunners(g, false, s).wear);
            Console.WriteLine($"  (info) {g,5:F0} ft: old {oh,5:F1} hits, wear {oldW[k],4:F2}   new {nh,5:F1} hits, wear {newW[k],4:F2}   ({(oldW[k] > 0 ? newW[k] / oldW[k] : 0):P0} of the old)");
        }
        Check(newW[0] > 0.25, $"right on top of them (300 ft) they still hurt: {newW[0]:F2} wear in 9 s");
        Check(newW[0] >= 0.7 * oldW[0], "up close (300 ft) about as deadly as before");
        Check(newW[2] < 0.65 * oldW[2], $"at 700 ft well under the harm they did ({newW[2]:F2} against {oldW[2]:F2})");
        for (int k = 3; k < gaps.Length; k++)
            Check(newW[k] < 0.25 * oldW[k] + 0.005, $"at {gaps[k]:F0} ft under a quarter of the harm they did ({newW[k]:F2} against {oldW[k]:F2})");
        Check(newW[3] < 0.35 * newW[0], "at 1,000 ft a third of the harm at 300 ft or less");
    }

    // ---------- the flak ----------

    /// <summary>One plane flying straight and level over a gun at the origin at altFt, from 14,000 ft short of it to past it (36 s): its wear.</summary>
    static (double wear, bool down, int bursts) OverGun(AircraftNumbers n, CombatNumbers c, double altFt, double kias, bool heavy, uint seed)
    {
        var me = Plane(n, new Vec3d(600, -14000, altFt), kias, Math.PI / 2, 0.8);
        var far = Plane(AircraftNumbers.Bf109G(), new Vec3d(0, 200000, 20000), 300, 0);
        var b = new Battle(me, c, far, CombatNumbers.Bf109G()) { rng = new Lcg(seed * 2654435761u + 3) };
        b.groundFt = (x, y) => 0;
        var g = heavy ? FlakSite.SquadronGun(new Vec3d(0, 0, 0)) : new FlakSite { pos = new Vec3d(0, 0, 0), aimErrorMil = 28, spreadMil = 9, pauseSec = 2.5 };
        g.phase = g.burstSec + g.pauseSec - 0.05;
        b.flak = new[] { g };
        double wear = 0; int bursts = 0;
        for (int t = 0; t < 12 && !b.down[0]; t++)
        {
            var r = b.Resolve(new TurnPlan?[] { new TurnPlan { aim = b.planes[0].Forward, throttle = 0.8 }, TurnPlan.Straight(b.planes[1]) }, 3);
            foreach (var h in r.hits) if (h.target == 0) wear += h.wear;
            bursts += r.traces.Count(tr => tr.shell && tr.burst);
        }
        return (wear, b.down[0], bursts);
    }

    static void FlakChecks()
    {
        Console.WriteLine("\nThe ground guns: a plane flying straight over one gun (36 s), 80 tries each");
        const int N = 80;
        foreach (var (name, n, c, alt, kias) in new[] {
            ("P-51 at 3,000 ft", AircraftNumbers.P51D(), CombatNumbers.P51D(), 3000.0, 300.0),
            ("P-51 at 6,000 ft", AircraftNumbers.P51D(), CombatNumbers.P51D(), 6000.0, 300.0),
            ("B-17 at 5,000 ft", AircraftNumbers.B17G(), CombatNumbers.B17G(), 5000.0, 160.0) })
        {
            var olds = Enumerable.Range(1, N).Select(s => OverGun(n, c, alt, kias, false, (uint)s)).ToArray();
            var news = Enumerable.Range(1, N).Select(s => OverGun(n, c, alt, kias, true, (uint)s)).ToArray();
            double ow = olds.Average(o => o.wear), nw = news.Average(o => o.wear);
            double od = olds.Count(o => o.down) / (double)N, nd = news.Count(o => o.down) / (double)N;
            double hurt = news.Count(o => o.wear > 0) / (double)N;
            Console.WriteLine($"  (info) {name}: old 20 mm wear {ow:F2}, down {od:P0}   heavy flak wear {nw:F2}, down {nd:P0}, touched {hurt:P0}, {news.Average(o => o.bursts):F1} bursts");
            Check(news.Average(o => o.bursts) >= 6, $"{name}: the 88 bursts round it all the way over ({news.Average(o => o.bursts):F1} shells)");
            Check(nw < ow * 0.75 + 0.01, $"{name}: the heavy flak hurts less than the old guns ({nw:F2} against {ow:F2})");
            Check(nd <= Math.Max(0.05, od), $"{name}: and brings it down no more often ({nd:P0} against {od:P0})");
            Check(hurt > 0.03, $"{name}: but it is not harmless ({hurt:P0} of passes take some)");
        }
    }

    // ---------- the raid ----------

    /// <summary>A stand-in for the north: the castle's summit as a cone (1,886 m) and a high ridge along each track's way in.</summary>
    static double Ground(double xFt, double yFt)
    {
        double x = xFt * Atmosphere.MPerFt, z = yFt * Atmosphere.MPerFt;
        double d = Math.Sqrt((x - Castle.X) * (x - Castle.X) + (z - Castle.Z) * (z - Castle.Z));
        double peak = Math.Max(0, 1886 * (1 - d / 3500));
        double ridge = 900 + 500 * Math.Sin(x / 1300) * Math.Cos(z / 1700);   // rolling high ground, 400 to 1,400 m
        return Math.Max(peak, ridge) * Atmosphere.FtPerM;
    }

    static void RaidChecks()
    {
        Console.WriteLine("\nThe raid: each run-in track over stand-in mountains");
        double castleTop = (1886 + Castle.TallM) * Atmosphere.FtPerM;
        var castle = new Vec3d(Castle.X * Atmosphere.FtPerM, Castle.Z * Atmosphere.FtPerM, 1886 * Atmosphere.FtPerM);
        foreach (var t in Castle.Tracks)
        {
            var route = Castle.Route(t, Ground, castleTop);
            Console.WriteLine($"  (info) {t.name}: {Castle.LengthM(t) / 1000:F1} km, heights m " + string.Join(" ", route.Select(p => $"{p.z * Atmosphere.MPerFt:F0}")));
            // the profile as flown: climbing and coming down no steeper than the routes allow
            bool climbs = true;
            for (int k = 0; k + 2 < route.Length; k++)   // up to the castle
            {
                Vec3d leg = route[k + 1] - route[k];
                double flat = Math.Sqrt(leg.x * leg.x + leg.y * leg.y), deg = Math.Atan2(leg.z, flat) * 180 / Math.PI;
                if (deg > Scenarios.StrikeClimbDeg || deg < -Scenarios.StrikeDescentDeg) climbs = false;
            }
            Check(climbs, $"{t.name}: the run in climbs no more than {Scenarios.StrikeClimbDeg} degrees and dives no more than {Scenarios.StrikeDescentDeg}");
            int ci = Array.FindIndex(route, p => Math.Abs(p.x - castle.x) < 1 && Math.Abs(p.y - castle.y) < 1);
            Check(ci == route.Length - 2 && route[ci].z >= castleTop + Castle.CrossM * Atmosphere.FtPerM - 1, $"{t.name}: crosses the castle at least {Castle.CrossM:F0} m over its roof ({(route[ci].z - castleTop) * Atmosphere.MPerFt:F0} m)");

            var b = Scenarios.CastleRaid(route, castle, new[] { new Vec3d(castle.x + 3000, castle.y, 0) }, 8, 3, 160, 8000);
            b.groundFt = Ground;
            for (int i = 0; i < b.Count; i++)   // the 109s kept far off: this is about the route, not the fight
                if (b.side[i] != 0) { var st = b.planes[i].state; st.pos = st.pos + new Vec3d(0, 400000, 0); b.planes[i].state = st; }
            int bombers = Enumerable.Range(0, b.Count).Count(i => b.routes[i] != null);
            double least = double.PositiveInfinity; int turns = 0;
            for (; turns < 80 && !b.Over; turns++)
            {
                b.Resolve(new TurnPlan?[b.Count], 3, false, (bb, k) =>
                {
                    for (int i = 0; i < bb.Count; i++)
                    {
                        if (bb.routes[i] != null && !bb.Out(i))
                        {
                            var p = bb.planes[i].state.pos;
                            least = Math.Min(least, p.z - bb.groundFt(p.x, p.y));
                        }
                    }
                });
            }
            int alive = Enumerable.Range(0, b.Count).Count(i => b.routes[i] != null && !b.Out(i));
            Console.WriteLine($"  (info) {t.name}: over in {turns} turns ({turns * 3 / 60.0:F1} min), {b.strike.Dropped} of {bombers} dropped ({b.strike.Struck} on the castle), {alive} still up, least clearance {least * Atmosphere.MPerFt:F0} m");
            Check(b.Over && b.strike.Dropped == alive && alive > 0 && b.strike.bombs.Count == 0, $"{t.name}: every bomber still up drops on the castle, the bombs land and the mission ends");
            Check(least * Atmosphere.MPerFt > 200, $"{t.name}: the bombers stay well clear of the ground ({least * Atmosphere.MPerFt:F0} m at the least)");
            Check(turns >= 20 && turns <= 45, $"{t.name}: a raid of 20 to 45 turns ({turns})");
        }
    }

    static int Main()
    {
        GunnerChecks();
        FlakChecks();
        RaidChecks();
        Console.WriteLine(fails == 0 ? "\nAll checks pass." : $"\n{fails} check(s) failed.");
        return fails;
    }
}
