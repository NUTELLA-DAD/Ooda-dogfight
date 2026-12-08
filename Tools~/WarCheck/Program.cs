// WarCheck: All-Out War (Turn/Core/Warfare.cs) flown headless. The raid down each run-in track over stand-in mountains,
// every fighter on its AI pilot (you too), the flights breaking formation by themselves as the 109s come in; what each
// turn costs (the AI pilots planning, the turn flown and recorded, the planning preview), and how the raid goes.
// dotnet run -c Release [turns]
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Ooda.Flight.Core;
using Ooda.Turn.Core;

static class Program
{
    static int fails;
    static void Check(bool ok, string what) { if (!ok) fails++; Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}"); }

    /// <summary>The same stand-in north as SquadronCheck: the castle's summit as a cone and rolling high ground.</summary>
    static double Ground(double xFt, double yFt)
    {
        double x = xFt * Atmosphere.MPerFt, z = yFt * Atmosphere.MPerFt;
        double d = Math.Sqrt((x - Castle.X) * (x - Castle.X) + (z - Castle.Z) * (z - Castle.Z));
        double peak = Math.Max(0, 1886 * (1 - d / 3500));
        double ridge = 900 + 500 * Math.Sin(x / 1300) * Math.Cos(z / 1700);
        return Math.Max(peak, ridge) * Atmosphere.FtPerM;
    }

    static EnemyAi[] Pilots(Battle b, EnemyAi.Role?[] roles)
    {
        var ais = new EnemyAi[b.Count];
        for (int i = 0; i < b.Count; i++)
            if (b.routes[i] == null) ais[i] = new EnemyAi { me = i, rng = new Lcg((uint)(77 + 13 * i)), ignoreObstacles = true, role = roles[i] ?? EnemyAi.Role.Fighter };
        return ais;
    }

    static bool Plans(Battle b, EnemyAi[] ais, int i) => ais[i] != null && !b.Out(i) && !b.InFormation(i) && (b.strike == null || !b.strike.OnPatrol(i));

    static void Setup()
    {
        Console.WriteLine("The raid as it starts");
        double castleTop = (1886 + Castle.TallM) * Atmosphere.FtPerM;
        var castle = new Vec3d(Castle.X * Atmosphere.FtPerM, Castle.Z * Atmosphere.FtPerM, 1886 * Atmosphere.FtPerM);
        var route = Castle.Route(Castle.Tracks[0], Ground, castleTop);
        var b = Warfare.Raid(route, castle, null, out var roles, groundFt: Ground);
        int bombers = Enumerable.Range(0, b.Count).Count(i => b.routes[i] != null);
        int ours = Enumerable.Range(0, b.Count).Count(i => b.side[i] == 0 && b.routes[i] == null);
        int theirs = Enumerable.Range(0, b.Count).Count(i => b.side[i] != 0);
        Check(b.Count == 48 && bombers == 12 && ours == 16 && theirs == 20, $"48 aircraft: 12 B-17s, 16 P-51s, 20 Bf 109s ({b.Count}: {bombers}, {ours}, {theirs})");
        Check(b.side[0] == 0 && b.routes[0] == null && b.side[1] == 1, "you are aircraft 0, their first leader 1");
        Check(roles.Length == b.Count && Enumerable.Range(0, b.Count).All(i => (roles[i] == null) == (b.routes[i] != null)), "a role for every fighter, none for the bombers");
        foreach (var fl in b.flights)
        {
            var who = Enumerable.Range(0, b.Count).Where(i => b.flights.IndexOf(fl) == b.flightOf[i]).ToArray();
            Console.WriteLine($"  (info) {fl.name,-10} {who.Length} {(b.side[who[0]] == 0 ? (b.routes[who[0]] != null ? "B-17s" : "P-51s") : "Bf 109s")}, {Formations.Name(fl.shape)}, breaks at {fl.breakAtFt:F0} ft{(fl.stationOn >= 0 ? $", station on {b.flights[fl.stationOn].name}" : "")}");
        }
        Check(b.flights.Count(f => f.name.StartsWith("Bombers")) == 3, "the box is three squadrons of four");
        Check(b.flights[b.flightOf[0]].name == "Blue" && b.flights[b.flightOf[0]].breakAtFt == 0, "you lead Blue, which stays on you");
        Check(b.flights.Count(f => f.breakAtFt == Warfare.EscortBreakFt) == 3, "the other three escort flights break by themselves");
        Check(b.flights.Count(f => f.breakAtFt == Warfare.FoeBreakFt) == 5, "five Schwärme, each breaking by itself");
        // nobody starts on top of anybody, or near the ground
        double closest = double.PositiveInfinity, lowest = double.PositiveInfinity;
        for (int i = 0; i < b.Count; i++)
        {
            var p = b.planes[i].state.pos;
            lowest = Math.Min(lowest, p.z - Ground(p.x, p.y));
            for (int j = i + 1; j < b.Count; j++) closest = Math.Min(closest, (p - b.planes[j].state.pos).Length);
        }
        Check(closest > 150, $"no two start closer than 150 ft ({closest:F0})");
        Check(lowest > 800, $"everyone starts well over the ground ({lowest * Atmosphere.MPerFt:F0} m at the least)");
        // nobody is near enough an enemy to break at the start
        var broke = Formations.Engage(b, i => i == 0);
        Check(broke.Count == 0, "no flight breaks before the enemy comes");
        double nearest = double.PositiveInfinity;
        for (int i = 0; i < b.Count; i++) for (int j = 0; j < b.Count; j++) if (b.side[i] == 0 && b.side[j] != 0) nearest = Math.Min(nearest, (b.planes[i].state.pos - b.planes[j].state.pos).Length);
        Console.WriteLine($"  (info) the nearest 109 starts {nearest * Atmosphere.MPerFt / 1000:F1} km from the box");
    }

    static void Raid(int track, int maxTurns, bool timeIt)
    {
        double castleTop = (1886 + Castle.TallM) * Atmosphere.FtPerM;
        var castle = new Vec3d(Castle.X * Atmosphere.FtPerM, Castle.Z * Atmosphere.FtPerM, 1886 * Atmosphere.FtPerM);
        var t = Castle.Tracks[track];
        Console.WriteLine($"\nThe raid down {t.name}");
        var route = Castle.Route(t, Ground, castleTop);
        var flak = Castle.Guns.Select(g => new Vec3d(g.x * Atmosphere.FtPerM, g.z * Atmosphere.FtPerM, Ground(g.x * Atmosphere.FtPerM, g.z * Atmosphere.FtPerM))).ToArray();
        var b = Warfare.Raid(route, castle, flak, out var roles, groundFt: Ground);
        b.groundFt = Ground;
        var ais = Pilots(b, roles);
        int bombers = Enumerable.Range(0, b.Count).Count(i => b.routes[i] != null);
        double plansMs = 0, plansWorst = 0, flyMs = 0, flyWorst = 0, previewMs = 0, previewWorst = 0, serialMs = 0;
        int flewIn = 0, turns = 0, firstBreak = -1, mostBullets = 0, planners = 0;
        double leastBomber = double.PositiveInfinity;
        var sw = new Stopwatch();
        for (; turns < maxTurns && !b.Over; turns++)
        {
            var broke = Formations.Engage(b, i => i == 0);
            if (broke.Count > 0)
            {
                if (firstBreak < 0) firstBreak = turns;
                Console.WriteLine($"  (info) turn {turns}: {string.Join(", ", broke.Select(f => b.flights[f].name))} broke formation");
            }
            // the AI pilots, on every core as in the game
            sw.Restart();
            var plans = new TurnPlan?[b.Count];
            Parallel.For(0, b.Count, i => { if (Plans(b, ais, i)) plans[i] = ais[i].Plan(b, 3); });
            double ms = sw.Elapsed.TotalMilliseconds; plansMs += ms; plansWorst = Math.Max(plansWorst, ms);
            planners = Math.Max(planners, Enumerable.Range(0, b.Count).Count(i => Plans(b, ais, i)));
            if (timeIt && turns % 5 == 2)
            {
                // the same on one core, to see what a slower machine has
                var copy = b.Clone();
                var cais = Pilots(copy, roles);
                sw.Restart();
                for (int i = 0; i < copy.Count; i++) if (Plans(copy, cais, i)) cais[i].Plan(copy, 3);
                serialMs = Math.Max(serialMs, sw.Elapsed.TotalMilliseconds);
            }
            // the planning preview: the battle cloned and the turn flown and recorded with your plan, as each stick move does
            sw.Restart();
            var sim = b.Clone(); sim.dispersion = false;
            sim.Resolve(new TurnPlan?[] { plans[0] }, 3, true);
            ms = sw.Elapsed.TotalMilliseconds; previewMs += ms; previewWorst = Math.Max(previewWorst, ms);
            // the turn
            var flying = Enumerable.Range(0, b.Count).Select(i => !b.down[i]).ToArray();
            sw.Restart();
            var res = b.Resolve(plans, 3, true, (bb, k) =>
            {
                if (k % 10 != 0) return;
                for (int i = 0; i < bb.Count; i++)
                    if (bb.routes[i] != null && !bb.Out(i)) { var p = bb.planes[i].state.pos; leastBomber = Math.Min(leastBomber, p.z - Ground(p.x, p.y)); }
            });
            ms = sw.Elapsed.TotalMilliseconds; flyMs += ms; flyWorst = Math.Max(flyWorst, ms);
            mostBullets = Math.Max(mostBullets, b.bullets.Count);
            for (int i = 0; i < b.Count; i++)
                if (flying[i] && b.crashed[i] && !res.hits.Any(h => h.target == i)) flewIn++;
        }
        var (bLeft, eLeft, fLeft) = Warfare.Count(b);
        Console.WriteLine($"  (info) over: {b.Over} after {turns} turns ({turns * 3 / 60.0:F1} min); castle hit by {b.strike.Struck} of {bombers}; up at the end: {bLeft} B-17s, {eLeft} P-51s, {fLeft} Bf 109s; {flewIn} flew into the ground unhurt that turn");
        Console.WriteLine($"  (info) the most rounds and shells in the air at once: {mostBullets}; the most AI pilots planning in one turn: {planners}");
        if (timeIt)
        {
            Console.WriteLine($"  (info) a turn's AI planning, all cores ({Environment.ProcessorCount}): mean {plansMs / turns:F0} ms, worst {plansWorst:F0} ms; on one core, worst {serialMs:F0} ms");
            Console.WriteLine($"  (info) flying and recording a turn: mean {flyMs / turns:F1} ms, worst {flyWorst:F1} ms");
            Console.WriteLine($"  (info) the planning preview (clone and fly, on a worker thread): mean {previewMs / turns:F1} ms, worst {previewWorst:F1} ms");
        }
        Check(firstBreak >= 0, $"flights break formation by themselves as the 109s come in (first on turn {firstBreak})");
        Check(firstBreak >= 3, "and not at once: the 109s have to fly in first");
        Check(b.strike.Struck > 0 || bLeft == 0, $"the box gets over the castle ({b.strike.Struck} dropped)");
        Check(leastBomber * Atmosphere.MPerFt > 100, $"the box keeps clear of the ground ({leastBomber * Atmosphere.MPerFt:F0} m at the least)");
        Check(fLeft < 20 && eLeft + bLeft < 28, "both sides lose planes: it is a fight");
        if (timeIt)
        {
            Check(flyWorst < 400, $"a turn flies in well under half a second ({flyWorst:F0} ms)");
            Check(previewWorst < 250, $"the preview keeps up with the stick ({previewWorst:F0} ms)");
        }
    }

    static int Main(string[] args)
    {
        int maxTurns = args.Length > 0 && int.TryParse(args[0], out int n) ? n : 70;
        Setup();
        Raid(0, maxTurns, true);
        Raid(1, maxTurns, false);
        Raid(2, maxTurns, false);
        Console.WriteLine(fails == 0 ? "\nAll checks pass." : $"\n{fails} check(s) failed.");
        return fails;
    }
}
