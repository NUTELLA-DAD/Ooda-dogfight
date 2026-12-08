// The dogfight balance run, without Unity: AI against AI, one on one, every pairing of the fighters from every start, and a
// table of how it went. Each pair flies both ways round (A on side 0 and on side 1) so neither side's role decides it.
// For tuning the guns (CombatNumbers) and the pace of a fight: how long until the first hit, how long a fight lasts, how
// many go the distance, what does the killing (guns, missiles, the ground), and who wins.
// Usage: dotnet run [seeds per start, default 3] [-missiles] [-craft P38,Bf109]   (straight dogfight; guns only unless -missiles)
using System;
using System.Collections.Generic;
using System.Linq;
using Ooda.Flight.Core;
using Ooda.Turn.Core;

static class Program
{
    const int MaxTurns = 40;   // two minutes: past it the fight is a draw
    const double TurnSec = 3;

    class Tally
    {
        public int playerCrashes, foeCrashes, fights, wins, losses, draws, gunKills, missileKills, crashes, turnsSum, firstHitSum, firstHitN, hitsSum, ttkN; public double ttkSum;
    }

    static int Main(string[] args)
    {
        int seeds = args.Length > 0 && int.TryParse(args[0], out int s) ? s : 3;
        bool missiles = args.Contains("-missiles");
        player = args.Contains("-player"); verbose = args.Contains("-v"); trace = args.Contains("-trace");
        int ri = Array.IndexOf(args, "-radius"); if (ri >= 0) radiusScale = double.Parse(args[ri + 1]);
        int ci = Array.IndexOf(args, "-craft");
        var craft = ci >= 0 ? args[ci + 1].Split(',').Select(n => (Craft)Enum.Parse(typeof(Craft), n)).ToArray()
                            : new[] { Craft.Mustang, Craft.Spitfire, Craft.Bf109, Craft.P38, Craft.Zero };
        int vi = Array.IndexOf(args, "-vs");
        var cols = vi >= 0 ? args[vi + 1].Split(',').Select(n => (Craft)Enum.Parse(typeof(Craft), n)).ToArray() : craft;
        var tallies = new Dictionary<(Craft, Craft), Tally>();
        var all = new Tally();
        Console.WriteLine("Guns (damage a second on target, seconds of fire, toughness):");
        foreach (var c in Enum.GetValues(typeof(Craft)).Cast<Craft>())
        {
            var g = DogfightSetup.Guns(c, false);
            Console.WriteLine($"  {DogfightSetup.Short(c),-8} {g.guns,-24} dmg {g.damage:F2}  dps {g.damage / g.packetSec,5:F1}  ammo {g.ammoSec,4:F1}s  spread {g.spreadMil:F1}  tough {g.toughness,4:F0}  a fighter's tail in {Math.Ceiling(0.6 * 12 / g.damage - 1e-9):F0} hits");
        }
        foreach (var a in craft)
            foreach (var b in cols)
            {
                var t = new Tally();
                for (int st = 0; st < Scenarios.StartCount; st++)
                    for (int sd = 0; sd < seeds; sd++)
                    {
                        Fly(a, b, (Scenarios.Start)st, (uint)(sd * 7919 + st * 31 + 1), missiles, t);
                    }
                tallies[(a, b)] = t;
                Add(all, t);
            }
        Console.WriteLine($"\nWin rate of the row against the column ({(missiles ? "guns and missiles" : "guns only")}, {seeds} seeds x {Scenarios.StartCount} starts x {(player ? "a player in the row's seat" : "both sides")}):");
        Console.Write("          ");
        foreach (var b in cols) Console.Write($"{DogfightSetup.Short(b),8}");
        Console.WriteLine("   overall");
        foreach (var a in craft)
        {
            Console.Write($"  {DogfightSetup.Short(a),-8}");
            int w = 0, n = 0;
            foreach (var b in cols) { var t = tallies[(a, b)]; Console.Write($"{100.0 * (t.wins + 0.5 * t.draws) / Math.Max(1, t.fights),7:F0}%"); if (a != b) { w += t.wins; n += t.wins + t.losses; } }
            Console.WriteLine($"   {100.0 * w / Math.Max(1, n),5:F0}%");
        }
        Console.WriteLine("\nPace, every fight:");
        Console.WriteLine($"  fights {all.fights}, draws (no kill in {MaxTurns} turns) {100.0 * all.draws / all.fights:F0}%");
        Console.WriteLine($"  first hit on turn {all.firstHitSum / (double)Math.Max(1, all.firstHitN):F1} (in {100.0 * all.firstHitN / all.fights:F0}% of fights)");
        Console.WriteLine($"  first kill on turn {all.turnsSum / (double)Math.Max(1, all.fights - all.draws):F1}");
        Console.WriteLine($"  from first hit to kill: {all.ttkSum / Math.Max(1, all.ttkN):F1} turns");
        Console.WriteLine($"  kills: guns {all.gunKills}, missiles {all.missileKills}, the ground {all.crashes} (the row's plane {all.playerCrashes}, the column's {all.foeCrashes})");
        Console.WriteLine($"  hits a fight {all.hitsSum / (double)all.fights:F1}");
        Console.WriteLine($"RAW {all.fights} {all.draws} {all.firstHitSum} {all.firstHitN} {all.turnsSum} {all.ttkSum:F2} {all.ttkN} {all.gunKills} {all.missileKills} {all.crashes} {all.playerCrashes} {all.foeCrashes} {all.hitsSum} {all.wins} {all.losses}");
        return 0;
    }

    static void Add(Tally all, Tally t)
    {
        all.fights += t.fights; all.wins += t.wins; all.losses += t.losses; all.draws += t.draws; all.gunKills += t.gunKills; all.missileKills += t.missileKills;
        all.crashes += t.crashes; all.playerCrashes += t.playerCrashes; all.foeCrashes += t.foeCrashes; all.turnsSum += t.turnsSum; all.firstHitSum += t.firstHitSum; all.firstHitN += t.firstHitN; all.hitsSum += t.hitsSum; all.ttkSum += t.ttkSum; all.ttkN += t.ttkN;
    }

    // one pairing from one start, flown both ways round; the tally is from a's point of view
    static bool player, verbose, trace;
    static double radiusScale = 1;

    /// <summary>
    /// A player in seat 0 who uses what the screen shows (as TutorialCheck's student): the foe's likeliest move, arrows
    /// tried across the reach, the one with the most hits (else onto its six), and the burst only where the preview hits.
    /// </summary>
    static TurnPlan Player(Battle b, EnemyAi foe)
    {
        var env = Envelope.Compute(b.planes[0], TurnSec);
        TurnPlan? bright = foe.Predict(b, TurnSec, 1).plans[0];
        TurnPlan best = TurnPlan.Straight(b.planes[0]);
        double bestScore = double.NegativeInfinity;
        (double a, double z) bestWindow = (0, 0);
        for (int d = 0; d < Envelope.Directions; d += 2)
            for (double frac = 0; frac <= 1.001; frac += 0.25)
            {
                double phi = 2 * Math.PI * d / Envelope.Directions;
                var p = new TurnPlan { aim = frac == 0 ? env.fwd : env.Direction(phi, env.MaxAngle(phi) * frac), throttle = 1, burstStart = 0, burstEnd = TurnSec };
                var s = b.Clone(); s.dispersion = false; s.Spare(1);
                var r = s.Resolve(new TurnPlan?[] { p, bright }, TurnSec, false);
                if (s.Out(0)) continue;
                var on = r.hits.Where(h => h.shooter == 0 && h.target == 1).Select(h => h.fireTime - r.startTime).ToList();
                Tutorial.OnSix(s, 0, 1, out double range, out double nose, out double tail);
                // the ground warning: keep a turn's dive in hand
                var m = s.planes[0];
                double low = m.AltFt - Math.Max(0, -m.state.vel.z) * 6 - 1500;
                double score = on.Count * 10 - Math.Abs(range - 1000) / 1000 - nose / 30 - tail / 30 + (low < 0 ? low / 100 : 0);
                if (score > bestScore) { bestScore = score; best = p; bestWindow = on.Count > 0 ? (on.Min() - 0.05, on.Max() + 0.05) : (0, 0); }
            }
        best.burstStart = Math.Max(0, bestWindow.a); best.burstEnd = Math.Min(TurnSec, bestWindow.z);
        return best;
    }

    static void Fly(Craft a, Craft b, Scenarios.Start start, uint seed, bool missiles, Tally t)
    {
        for (int way = 0; way < (player ? 1 : 2); way++)
        {
            var setup = new DogfightSetup
            {
                ours = new[] { way == 0 ? a : b }, theirs = new[] { way == 0 ? b : a }, randomStart = false, start = start,
                arcade = false, easyAimOurs = player, straightMissiles = missiles, straightRocket = true, straightFlares = true,
            };
            var battle = Scenarios.Dogfight(setup, new Vec3d(0, 0, 0), 6000, 300, 3000, true);
            battle.rng = new Lcg(seed * 2654435761u + (uint)way);
            for (int i = 0; i < battle.Count; i++) battle.combat[i].hitRadiusFt *= radiusScale;
            var ais = new EnemyAi[battle.Count];
            for (int i = 0; i < battle.Count; i++)
                ais[i] = new EnemyAi { me = i, rng = new Lcg(seed * 13 + (uint)i * 101 + 7), ignoreObstacles = true, role = i == 0 ? EnemyAi.Role.Fighter : EnemyAi.Role.Hunter, sloppiness = player ? 0.3 : 0.15 };
            int aIdx = way == 0 ? 0 : 1, bIdx = 1 - aIdx;
            int firstHit = -1, turn = 0; double firstHitT = -1; int hits = 0;
            bool over = false;
            for (turn = 1; turn <= MaxTurns && !over; turn++)
            {
                var plans = new TurnPlan?[battle.Count];
                for (int i = 0; i < battle.Count; i++) if (!battle.Out(i)) plans[i] = player && i == 0 ? Player(battle, ais[1]) : ais[i].Plan(battle, TurnSec);
                var r = battle.Resolve(plans, TurnSec, false);
                if (trace)
                {
                    Tutorial.OnSix(battle, 0, 1, out double rg, out double nz, out double tl);
                    Console.WriteLine($"      t{turn,2} range {rg,6:F0} nose {nz,4:F0} tail {tl,4:F0}  alt {battle.planes[0].AltFt,5:F0}/{battle.planes[1].AltFt,5:F0}  kias {battle.planes[0].Kias,3:F0}/{battle.planes[1].Kias,3:F0}  burst0 {plans[0]?.burstEnd - plans[0]?.burstStart:F2} burst1 {plans[1]?.burstEnd - plans[1]?.burstStart:F2}  hits {r.hits.Count(h => h.shooter == 0)}/{r.hits.Count(h => h.shooter == 1)}");
                }
                foreach (var h in r.hits)
                {
                    if (h.shooter < 0) continue;
                    hits++;
                    if (firstHit < 0) { firstHit = turn; firstHitT = h.time; }
                    if (h.downed) { if (h.system < 0) t.missileKills++; else t.gunKills++; }
                }
                if (battle.Out(0) || battle.Out(1))
                {
                    over = true;
                    if (battle.crashed[0] && !battle.Out(1) || battle.crashed[1] && !battle.Out(0)) if (!r.hits.Any(h => h.downed)) { t.crashes++; if (battle.crashed[aIdx]) t.playerCrashes++; else t.foeCrashes++; }
                    if (verbose) Console.WriteLine($"    {a} v {b} {start} way {way}: turn {turn}, out {battle.Out(0)}/{battle.Out(1)} crashed {battle.crashed[0]}/{battle.crashed[1]}, alt {battle.planes[0].AltFt:F0}/{battle.planes[1].AltFt:F0}, hits {hits}");
                    bool aOut = battle.Out(aIdx), bOut = battle.Out(bIdx);
                    if (aOut && !bOut) t.losses++; else if (bOut && !aOut) t.wins++; else t.draws++;
                    if (aOut != bOut) t.turnsSum += turn;
                    if (firstHitT >= 0) { t.ttkSum += (battle.time - firstHitT) / TurnSec; t.ttkN++; }
                    break;
                }
            }
            if (!over) t.draws++;
            t.fights++;
            t.hitsSum += hits;
            if (firstHit >= 0) { t.firstHitSum += firstHit; t.firstHitN++; }
        }
    }
}
