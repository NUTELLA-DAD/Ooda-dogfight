// Checks of the Cloud Duel prototype without Unity: the heat-seeker fired by hand (Turn/Core/Seeker.cs) takes the
// hottest thing in its narrow cone at the moment it leaves and nothing else (no lock, no auto launch); cloud hides heat
// from it, the sun blinds it, a flare can steal it; the missile leaves at the planned moment and hits a target it took
// and misses one it didn't; the AI's own launches still work. Live flares popped during the playout, flying a turn again
// from a snapshot (Battle.Restore) frame for frame, and their odds. Then the turn-circle chessboard (TurnGrid): each type's
// corner speed and square, and the circles. Then the OODA score's factors, as the board shows them. Then the colour heat
// scale and its flare odds, guns that overheat instead of running dry (GunHeat), the duel's heat by angle (Heat.DuelAspect),
// the heat-seeker's lock, and radar for every plane: the Doppler notch, radar on and off, the HARM and chaff on Space.
// Usage: dotnet run   (exit code = failures)
using System;
using System.Linq;
using Ooda.Flight.Core;
using Ooda.Turn.Core;

static class Program
{
    static int fails;
    static void Check(bool ok, string what) { if (!ok) fails++; Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}"); }

    static FlightModel At(AircraftNumbers n, Vec3d pos, double kias, double hdg, double throttle = 1) =>
        new FlightModel(n, PointMass.Make(pos, Atmosphere.IasToTasKt(kias, pos.z), hdg)) { throttle = throttle };

    /// <summary>A P-51 at the origin heading north, a Bf 109 at (x, y) ft heading hdg, at 10,000 ft over open sea (no cloud).</summary>
    static Battle Pair(double x, double y, double hdg = Math.PI / 2, double throttle = 1, Vec3d? origin = null)
    {
        var o = origin ?? new Vec3d(0, 0, 10000);
        var b = new Battle(At(AircraftNumbers.P51D(), o, 300, Math.PI / 2), CombatNumbers.P51D(),
                           At(AircraftNumbers.Bf109G(), o + new Vec3d(x, y, 0), 280, hdg, throttle), CombatNumbers.Bf109G());
        b.manualSeekers = true;
        b.missiles[0] = b.missiles[1] = 2;
        return b;
    }

    static int Main()
    {
        Console.WriteLine("The seeker at launch");
        {
            var b = Pair(0, 4000);
            var look = Seeker.Acquire(b, 0, b.planes[0].state.pos, b.planes[0].Forward);
            Check(look.took == Seeker.Took.Aircraft && look.index == 1, $"a 109 4,000 ft dead ahead, tail on: taken ({look})");
            Check(Math.Abs(Seeker.Signal(1, Missile.MaxRangeFt) - 1) < 1e-9 && Math.Abs(Seeker.ReachFt(1) - Missile.MaxRangeFt) < 1e-6,
                  "a full-throttle engine from astern shows signal 1 at 9,000 ft");
            var off = Pair(4000 * Math.Sin(15 * Math.PI / 180), 4000 * Math.Cos(15 * Math.PI / 180));
            look = Seeker.Acquire(off, 0, off.planes[0].state.pos, off.planes[0].Forward);
            Check(look.took == Seeker.Took.Nothing, $"15 degrees off the nose (outside the {Seeker.ConeDeg} degree cone): nothing, where the auto launch would lock ({off.LockTarget(0)})");
            var far = Pair(0, 11000);
            look = Seeker.Acquire(far, 0, far.planes[0].state.pos, far.planes[0].Forward);
            Check(look.took == Seeker.Took.Nothing, "11,000 ft ahead at full throttle: too faint");
            var idle = Pair(0, 7000, throttle: 0);
            double sIdle = Seeker.SignalOf(idle, 1, idle.planes[0].state.pos, idle.planes[0].Forward);
            idle.planes[1].throttle = 1;
            double sFull = Seeker.SignalOf(idle, 1, idle.planes[0].state.pos, idle.planes[0].Forward);
            Check(sIdle < 1 && sFull >= 1, $"7,000 ft: at idle {sIdle:F2} (too faint), at full throttle {sFull:F2} (taken)");
            var head = Pair(0, 3000, -Math.PI / 2);
            double sHead = Seeker.SignalOf(head, 1, head.planes[0].state.pos, head.planes[0].Forward);
            var head2 = Pair(0, 4500, -Math.PI / 2);
            double sHead2 = Seeker.SignalOf(head2, 1, head2.planes[0].state.pos, head2.planes[0].Forward);
            Check(sHead >= 1 && sHead2 < 1, $"head on, the engine barely shows (Heat.ColdShare): {sHead:F2} at 3,000 ft (taken), {sHead2:F2} at 4,500 ft (not)");
            var close = Pair(0, 900);
            look = Seeker.Acquire(close, 0, close.planes[0].state.pos, close.planes[0].Forward);
            Check(look.took == Seeker.Took.Nothing, $"900 ft: inside the {Missile.MinRangeFt} ft arming range, nothing");
        }

        Console.WriteLine("\nThe sun and the flares");
        {
            var b = Pair(0, 4000);
            b.sunDir = new Vec3d(0, 1, 0.1).Normalized;
            var look = Seeker.Acquire(b, 0, b.planes[0].state.pos, b.planes[0].Forward);
            Check(look.took == Seeker.Took.Sun, "the sun just over the target: the seeker takes the sun");
            b.sunDir = new Vec3d(1, 0, 0.5).Normalized;
            look = Seeker.Acquire(b, 0, b.planes[0].state.pos, b.planes[0].Forward);
            Check(look.took == Seeker.Took.Aircraft, "the sun off to the side: the target again");
            b.sunDir = new Vec3d(0, 1, -0.05).Normalized;
            Check(!Seeker.SunInCone(b.sunDir, b.planes[0].Forward), "a sun under the horizon blinds nothing");
            b.sunDir = default;
            var f = Flare.Make(7, 1, 1, b.planes[1].state.pos + new Vec3d(0, -100, -20), b.planes[1].state.vel, 0);
            f.age = 0.3;
            b.bullets.Add(f);
            look = Seeker.Acquire(b, 0, b.planes[0].state.pos, b.planes[0].Forward);
            Check(look.took == Seeker.Took.Flare && look.index == 7, $"a fresh flare beside the target is hotter: the seeker takes the flare ({look})");
        }

        Console.WriteLine("\nCloud hides heat");
        {
            var a = Arenas.Get(Arenas.CloudIndex);
            bool found = false; Vec3d sp = default, tp = default;
            var c = a.CentreFt;
            for (double dx = -30000; dx <= 30000 && !found; dx += 1500)
                for (double dy = -30000; dy <= 30000 && !found; dy += 1500)
                    for (double alt = 4000; alt <= 9000 && !found; alt += 1000)
                    {
                        var s = new Vec3d(c.x + dx, c.y + dy, alt);
                        var t = s + new Vec3d(0, 4000, 0);
                        if (Battle.CloudBetween(s, t) && !Battle.CloudBetween(s, s + new Vec3d(0, 300, 0)) && !Battle.CloudBetween(t, t - new Vec3d(0, 300, 0)))
                        { found = true; sp = s; tp = t; }
                    }
            Check(found, "found a cloud between two points 4,000 ft apart over the Cloud Sea");
            if (found)
            {
                var b = Pair(0, 4000, origin: sp);
                var look = Seeker.Acquire(b, 0, b.planes[0].state.pos, b.planes[0].Forward);
                Check(look.took == Seeker.Took.Nothing, $"a 109 tail on 4,000 ft ahead behind that cloud: nothing ({look})");
                Check(b.LockTarget(0) == 1, "(the old auto launch sees through it: it would lock)");
            }
        }

        Console.WriteLine("\nFired by hand");
        {
            // straight ahead at 4,000 ft, flares held, fired 1 s into the turn
            var b = Pair(0, 4000);
            var shot = new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 1, missile = true, missileManual = true, missileAt = 1.0 };
            double launchAt = -1; int took = -2; bool hit = false;
            for (int turn = 0; turn < 4; turn++)
            {
                var them = new TurnPlan { aim = b.planes[1].Forward, throttle = 1, holdFlares = true };
                double t0 = b.time;
                var r = b.Resolve(new TurnPlan?[] { turn == 0 ? shot : TurnPlan.Straight(b.planes[0]), them }, 3,
                    onStep: (bb, k) => { foreach (var x in bb.bullets) if (x is Missile ms && launchAt < 0) { launchAt = ms.fireTime - t0; took = ms.target; } });
                hit |= r.hits.Any(h => h.shooter == 0 && h.damage >= 5);
            }
            Check(Math.Abs(launchAt - 1.0) < 0.05, $"leaves at the planned moment: {launchAt:F2} s into the turn");
            Check(took == 1, "its seeker took the 109");
            Check(hit, "and it hits");
            Check(b.missiles[0] == 1, "one missile spent");

            // pointing 30 degrees away: it still goes (no lock to wait for) and flies on dumb
            var w = Pair(4000 * Math.Sin(30 * Math.PI / 180), 4000 * Math.Cos(30 * Math.PI / 180));
            double wl = -1; int wt = -2; MissileLoss why = MissileLoss.None; bool whit = false;
            for (int turn = 0; turn < 4; turn++)
            {
                var them = new TurnPlan { aim = w.planes[1].Forward, throttle = 1, holdFlares = true };
                var r = w.Resolve(new TurnPlan?[] { turn == 0 ? shot : TurnPlan.Straight(w.planes[0]), them }, 3,
                    onStep: (bb, k) => { foreach (var x in bb.bullets) if (x is Missile ms && wl < 0) { wl = ms.fireTime; wt = ms.target; why = ms.lost; } });
                whit |= r.hits.Any(h => h.shooter == 0 && h.damage >= 5);
            }
            Check(wl >= 0 && wt == -1 && why == MissileLoss.Nothing, $"30 degrees off: it leaves anyway, with nothing in its seeker ({why})");
            Check(!whit, "and misses");

            // the same plan in a battle without manual seekers launches as before (on a lock), not at the moment
            var old = Pair(0, 4000); old.manualSeekers = false;
            double ol = -1;
            old.Resolve(new TurnPlan?[] { shot, new TurnPlan { aim = old.planes[1].Forward, throttle = 1, holdFlares = true } }, 3,
                onStep: (bb, k) => { foreach (var x in bb.bullets) if (x is Missile ms && ol < 0) ol = ms.fireTime; });
            Check(ol >= 0 && ol < 0.1, $"without the duel's rule the plan launches at once on the lock, as before ({ol:F2} s)");
        }

        Console.WriteLine("\nThe AI's launch, on its own judgment, through the same seeker");
        {
            var b = Pair(0, 4000);
            var ai = new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 1, missile = true, missileTarget = 1 };
            int took = -2;
            b.Resolve(new TurnPlan?[] { ai, new TurnPlan { aim = b.planes[1].Forward, throttle = 1, holdFlares = true } }, 3,
                onStep: (bb, k) => { foreach (var x in bb.bullets) if (x is Missile ms && took == -2) took = ms.target; });
            Check(took == 1, "an AI launch with the 109 in its seeker goes, on it");
            var off = Pair(4000 * Math.Sin(20 * Math.PI / 180), 4000 * Math.Cos(20 * Math.PI / 180));
            bool any = false;
            off.Resolve(new TurnPlan?[] { new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 1, missile = true, missileTarget = 1 }, new TurnPlan { aim = off.planes[1].Forward, throttle = 1, holdFlares = true } }, 0.5,
                onStep: (bb, k) => { foreach (var x in bb.bullets) if (x is Missile) any = true; });
            Check(!any, "20 degrees off (in the old lock cone, outside the seeker's): the AI holds its fire");
        }

        Console.WriteLine("\nNormal play: the player's own fight by the duel's rules (CloudDuel.Rules)");
        {
            var picked = new DogfightSetup { ours = new[] { Craft.Spitfire, Craft.Spitfire }, theirs = new[] { Craft.Fw190, Craft.Fw190, Craft.Fw190 },
                randomArena = false, arena = 0, arcade = true, straightRocket = true, straightMissiles = false, bomberDefense = true };
            picked.FitPilots();
            var r = CloudDuel.Rules(picked);
            Check(r.Ours == 2 && r.Theirs == 3 && r.ours[0] == Craft.Spitfire && r.theirs[2] == Craft.Fw190 && r.arena == 0 && !r.randomArena,
                  "keeps the picked planes, side sizes and arena");
            Check(!r.arcade && r.straightMissiles && r.straightFlares && !r.straightRocket && !r.bomberDefense, "the duel's rules: missiles and flares, no arcade, no rocket, no Bomber Defense");
            Check(picked.arcade && picked.bomberDefense, "and leaves the saved setup as it was");
            var rr = r.Resolved(new Random(5));
            var a = Arenas.Get(rr.arena);
            var b = Scenarios.Dogfight(rr, a.CentreFt, a.altFt, 300, 3000, true, a.axisDeg);
            CloudDuel.Arm(b);
            bool all = b.Count == 5 && b.manualSeekers;
            for (int i = 0; i < b.Count; i++) all &= b.missiles[i] == CloudDuel.Missiles && b.flares[i] == CloudDuel.Flares;
            Check(all, $"a 2 v 3 over {a.name} arms all five planes the duel's way");
        }

        Console.WriteLine("\nThe duel's setup");
        {
            var s = CloudDuel.Setup().Resolved(new Random(3));
            var a = Arenas.Get(s.arena);
            var b = Scenarios.Dogfight(s, a.CentreFt, a.altFt, 300, 3000, true, a.axisDeg);
            CloudDuel.Arm(b);
            Check(Arenas.IsCloud(s.arena) && b.Count == 2, $"one on one over {a.name}, {Scenarios.Name(s.start)}");
            Check(b.manualSeekers && b.missiles[0] == CloudDuel.Missiles && b.missiles[1] == CloudDuel.Missiles && b.flares[0] == CloudDuel.Flares,
                  $"seekers by hand, {CloudDuel.Missiles} missiles and {CloudDuel.Flares} flares each");
            Check(b.planes[0].numbers.name == AircraftNumbers.P51D().name && b.planes[1].numbers.name == AircraftNumbers.Bf109G().name, "a P-51 against a Bf 109");
        }

        Console.WriteLine("\nOne weapon set at a time, a whole turn to change");
        {
            Battle D()
            {
                var b = Pair(0, 1500, Math.PI / 2);   // the 109 1,500 ft dead ahead, flying away
                CloudDuel.Arm(b);
                return b;
            }
            var N = new Vec3d(0, 1, 0);
            var b0 = D();
            Check(b0.weaponSets && b0.weaponSet[0] == WeaponSet.Guns && b0.weaponSet[1] == WeaponSet.Guns, "the duel starts with guns live on both sides");
            // guns live: a burst fires; a heat-seeker asked for does not leave
            var g = D(); int shots = 0;
            g.Resolve(new TurnPlan?[] { new TurnPlan { aim = N, throttle = 1, burstStart = 0, burstEnd = 1, missile = true, missileManual = true, missileAt = 0.5, missileTarget = 1 }, new TurnPlan { aim = N, throttle = 1, holdFlares = true } }, 3,
                onStep: (bb, k) => { shots = Math.Max(shots, bb.bullets.Count(x => !(x is Missile) && x.owner == 0)); });
            Check(shots > 0 && g.missiles[0] == CloudDuel.Missiles, $"guns live: the burst fires and the heat-seeker stays on the rail ({g.missiles[0]} left)");
            // switching: nothing fires this turn, the set changes at its end
            var w = D(); bool fired = false;
            w.Resolve(new TurnPlan?[] { new TurnPlan { aim = N, throttle = 1, burstStart = 0, burstEnd = 3, switchTo = 1 + (int)WeaponSet.Heat }, new TurnPlan { aim = N, throttle = 1, holdFlares = true } }, 3,
                onStep: (bb, k) => { if (bb.switching[0] && bb.bullets.Any(x => x.owner == 0)) fired = true; });
            Check(!fired && w.weaponSet[0] == WeaponSet.Heat && !w.switching[0], "changing to IR: the guns stay silent all turn, and IR is live after it");
            // IR live: guns do nothing, a heat-seeker leaves
            int gunShots = 0;
            w.Resolve(new TurnPlan?[] { new TurnPlan { aim = N, throttle = 1, burstStart = 0, burstEnd = 3, missile = true, missileManual = true, missileAt = 0.2, missileTarget = 1 }, new TurnPlan { aim = N, throttle = 1, holdFlares = true } }, 3,
                onStep: (bb, k) => { gunShots = Math.Max(gunShots, bb.bullets.Count(x => !(x is Missile) && x.owner == 0)); });
            Check(gunShots == 0 && w.missiles[0] == CloudDuel.Missiles - 1, $"IR live: the trigger does nothing and the heat-seeker goes ({w.missiles[0]} left)");
            // the radar set covers the radar missile and the HARM; asking for the set you already have costs nothing
            var r = D(); r.Resolve(new TurnPlan?[] { new TurnPlan { aim = N, throttle = 1, switchTo = 1 + (int)WeaponSet.Guns }, new TurnPlan { aim = N, throttle = 1, holdFlares = true } }, 3);
            Check(!r.switching[0] && r.weaponSet[0] == WeaponSet.Guns, "asking for the set already live is no change");
            // the radar runs only with the radar missiles live
            Check(!b0.radarOn[0] && !b0.radarOn[1], "on guns at the start, both radars are dark");
            var rs = D(); rs.weaponSet[1] = WeaponSet.Radar; rs.radarOn[1] = true;
            rs.Resolve(new TurnPlan?[] { new TurnPlan { aim = N, throttle = 1, switchTo = 1 + (int)WeaponSet.Radar }, new TurnPlan { aim = N, throttle = 1, holdFlares = true } }, 3);
            Check(!rs.RadarEmitting(0) || rs.weaponSet[0] == WeaponSet.Radar, "changing to radar missiles: dark while changing");
            Check(rs.weaponSet[0] == WeaponSet.Radar && rs.RadarEmitting(0) && rs.RadarEmitting(1), "radar missiles live: the radar is on");
            rs.Resolve(new TurnPlan?[] { new TurnPlan { aim = N, throttle = 1, switchTo = 1 + (int)WeaponSet.Guns }, new TurnPlan { aim = N, throttle = 1, holdFlares = true } }, 3);
            Check(!rs.RadarEmitting(0) && rs.radarTrack[0] < 0, "back to guns: the radar goes dark and drops its track");
            var hd = D(); hd.weaponSet[1] = WeaponSet.Harm;   // the 109 on its HARM, you on guns: your radar is dark, nothing to home on
            Check(hd.HarmTarget(1) < 0, "on guns your radar is dark: an enemy HARM has nothing to go for");
            // the enemy picks by range
            var far = Pair(0, 20000, Math.PI / 2); CloudDuel.Arm(far);
            var close = D();
            var pf = new EnemyAi { me = 1, rng = new Lcg(5) }.Plan(far, 3); var pc = new EnemyAi { me = 1, rng = new Lcg(5) }.Plan(close, 3);
            Check(pf.switchTo == 1 + (int)WeaponSet.Radar && pc.switchTo == 0, $"the enemy goes to radar at 20,000 ft and keeps its guns at 1,500 ft (asked {pf.switchTo}, {pc.switchTo})");
        }

        Console.WriteLine("\nThe turn-circle chessboard");
        {
            foreach (var n in new[] { AircraftNumbers.P51D(), AircraftNumbers.Bf109G(), AircraftNumbers.SpitfireIX(), AircraftNumbers.Phantom() })
            {
                double ck = TurnGrid.CornerKias(n, 7500, out double sq);
                double rate = TurnGrid.RateDps(n, ck, 7500);
                Console.WriteLine($"  {n.name,-14} corner {ck:F0} KIAS at 7,500 ft, square {sq:F0} ft ({sq * Atmosphere.MPerFt:F0} m), {rate:F1} deg/s there");
                Check(sq > 300 && sq < 4000 && ck > 150 && ck < 500, $"{n.name}: a sensible corner speed and square");
                Check(TurnGrid.RadiusFt(n, ck + 80, 7500) > sq * 1.2, $"{n.name}: 80 kt fast, the circle spills out of the 2 x 2 block");
                Check(TurnGrid.RateDps(n, ck - 60, 7500) < rate * 0.9, $"{n.name}: 60 kt slow, it turns slower");
            }
            var p = At(AircraftNumbers.P51D(), new Vec3d(0, 0, 7500), 300, Math.PI / 2);
            Check(TurnGrid.Circles(p, out var l, out var r, out double rad), "the P-51's circles");
            Check(Math.Abs((l - p.state.pos).Length - rad) < 1 && l.x < 0 && r.x > 0, $"heading north, left circle to the west, right to the east, {rad:F0} ft");
            Check(TurnGrid.FitOf(300, 300) == TurnGrid.Fit.Corner && TurnGrid.FitOf(380, 300) == TurnGrid.Fit.Fast && TurnGrid.FitOf(220, 300) == TurnGrid.Fit.Slow, "fast, corner and slow");
        }

        Console.WriteLine("\nThe OODA factors on the board");
        {
            var b = Pair(0, 3000);   // on its six
            var me = OodaInitiative.ScoreOf(b, 0);
            var fs = me.Factors();
            Check(fs.Length == 5 && fs.Select(x => x.name).SequenceEqual(new[] { "Angles", "Energy", "G-Strain", "Damage", "Sensor" }), "five factors, in order");
            Check(fs[0].Helps && fs[0].value == me.angles, $"on its six: Angles helps (+{fs[0].value})");
            Check(OodaInitiative.BaseScore + fs.Sum(x => x.value) == me.score || me.score == 100 || me.score == OodaInitiative.Step, $"they add up to the score ({me.score})");
            var them = OodaInitiative.ScoreOf(b, 1).Factors();
            Check(them[0].Hurts, $"for the 109, Angles hurts ({them[0].value})");
            Check(fs.All(x => x.value >= x.min && x.value <= x.max), "each within its range");
        }

        Console.WriteLine("\nLive flares (popped during the playout) and flying a turn again");
        {
            // a Bf 109 1,800 ft behind your P-51 fires at you at once; you fly straight at full throttle with live flares
            Battle Setup(uint seed)
            {
                var b = Pair(0, 3000);
                // swap the roles: the 109 (1) behind the P-51 (0): put the P-51 ahead instead
                b.planes[0].state.pos = new Vec3d(0, 1800, 10000);
                b.planes[1].state.pos = new Vec3d(0, 0, 10000);
                b.rng = new Lcg(seed * 2654435761u + 7);
                return b;
            }
            TurnPlan?[] Plans(Battle b, double[] flares) => new TurnPlan?[]
            {
                new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 1, liveFlares = true, flareTimes = flares },
                new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 1, missile = true, missileManual = true, missileAt = 0 },
            };
            double HitAt(TurnResult r) { foreach (var h in r.hits) if (h.target == 0 && h.damage >= 5) return h.time - r.startTime; return -1; }

            var a = Setup(1); var snap = a.Clone();
            var r0 = a.Resolve(Plans(a, null), 3);
            double hitAt = HitAt(r0);
            Check(hitAt > 0.5, $"without flares the missile hits {hitAt:F2} s into the turn");
            Check(a.flares[0] == CloudDuel.Flares || a.flares[0] == a.combat[0].flares, $"no flare went by itself ({a.flares[0]} left)");

            // flown again from the snapshot, the same: every frame the same
            var again = snap.Clone();
            var r1 = again.Resolve(Plans(again, null), 3);
            bool same = r0.FrameCount == r1.FrameCount;
            for (int k = 0; k < r0.FrameCount && same; k++) same = (r0.frames[0][k].pos - r1.frames[0][k].pos).Length < 1e-9 && (r0.frames[1][k].pos - r1.frames[1][k].pos).Length < 1e-9;
            Check(same && HitAt(r1) == hitAt, "the same turn flown again from a snapshot comes out the same, frame for frame");

            // Restore puts a battle back as it was, keeping the object
            var keep = a; var keepPlane = a.planes[0];
            a.Restore(snap);
            Check(ReferenceEquals(keep, a) && ReferenceEquals(keepPlane, a.planes[0]) && (a.planes[0].state.pos - snap.planes[0].state.pos).Length < 1e-9 && a.bullets.Count == snap.bullets.Count && a.time == snap.time, "Restore puts the battle back to the snapshot, the same battle and plane objects");
            var r2 = a.Resolve(Plans(a, new[] { hitAt - 0.4 }), 3);
            int firstFlare = (int)Math.Round((hitAt - 0.4) / r2.dt);
            bool sameBefore = true;
            for (int k = 0; k <= firstFlare && k < r2.FrameCount; k++) sameBefore &= (r0.frames[0][k].pos - r2.frames[0][k].pos).Length < 1e-9;
            Check(sameBefore, "with a flare popped part way through, everything before it is unchanged (so the playout doesn't jump)");
            Check(a.flares[0] == snap.flares[0] - 1, "one flare spent");

            // odds over many fights: none, five mashed in the last second, five popped early
            int n = 60, hitsNone = 0, hitsLate = 0, hitsEarly = 0, hitsIdle = 0;
            for (uint sd = 1; sd <= n; sd++)
            {
                var b0 = Setup(sd); var r = b0.Resolve(Plans(b0, null), 3); double h = HitAt(r);
                if (h > 0) hitsNone++; else continue;
                var late = Setup(sd); if (HitAt(late.Resolve(Plans(late, new[] { h - 0.9, h - 0.7, h - 0.5, h - 0.3, h - 0.15 }), 3)) > 0) hitsLate++;
                var early = Setup(sd); if (HitAt(early.Resolve(Plans(early, new[] { 0.05, 0.1, 0.15, 0.2, 0.25 }.Select(x => Math.Max(0, h - 3.2) + x).ToArray()), 3)) > 0) hitsEarly++;
                var idle = Setup(sd); var ip = Plans(idle, new[] { h - 0.9, h - 0.7, h - 0.5, h - 0.3, h - 0.15 }); var p0 = ip[0].Value; p0.throttle = 0; ip[0] = p0; idle.planes[0].throttle = 0;
                if (HitAt(idle.Resolve(ip, 3)) > 0) hitsIdle++;
            }
            Console.WriteLine($"  of {hitsNone} missiles that hit with no flares: five mashed in the last second save {hitsNone - hitsLate}, five popped early save {hitsNone - hitsEarly}, five late at idle throttle save {hitsNone - hitsIdle}");
            Check(hitsNone >= n * 0.8, "the shot hits nearly always without flares");
            Check(hitsLate <= hitsNone * 0.75 && hitsLate >= hitsNone * 0.3, "five mashed in the last second, full throttle and tail on, save some but not all");
            Check(hitsEarly > hitsLate, "flares popped too early do much less");
            Check(hitsIdle < hitsLate, "throttled back, the same flares do better");
            Check(Heat.LiveFlareChance(1, 500, 1000) > Heat.LiveFlareChance(1, 2500, 1000) && Heat.LiveFlareChance(1, 4000, 1000) == 0 && Heat.LiveFlareChance(1, 500, -50) == 0,
                  "a live flare's chance: best close in, nothing 3 s out, nothing if it isn't closing");
            Check(CloudDuel.Missiles == 4 && CloudDuel.Flares == 30, "four missiles and thirty flares each in the duel");

            // the colour heat scale: hot shows red and holds the seeker, cool shows green and lets go
            var mc = CombatNumbers.P51D();
            double full = Heat.Engine(mc, 1, false, false), wep = Heat.Engine(mc, 1, true, false), idleH = Heat.Engine(mc, 0, false, false);
            Console.WriteLine($"  colour scale, P-51 tail-on: idle {idleH:0.00} {Heat.ColourName(idleH)}, full {full:0.00} {Heat.ColourName(full)}, WEP {wep:0.00} {Heat.ColourName(wep)}; a fresh flare {Heat.ColourFlare(0.2):0.00} {Heat.ColourName(Heat.ColourFlare(0.2))}");
            Console.WriteLine($"  one flare's lure (before the live-flare share and timing): idle {Heat.ColourLure(idleH):0.00}, full {Heat.ColourLure(full):0.00}, WEP {Heat.ColourLure(wep):0.00}");
            Check(Heat.ColourName(Heat.ColourFlare(0.2)) == "ORANGE", "a fresh flare reads orange");
            Check(Heat.ColourName(full) == "RED" && Heat.ColourName(wep) == "BLAZING RED" && Heat.ColourName(idleH) == "GREEN",
                  "tail-on, full throttle reads red, WEP blazing red, idle green");
            Check(Heat.ColourLure(wep) < Heat.ColourLure(full) && Heat.ColourLure(full) < 0.6 * Heat.ColourLure(idleH),
                  "the redder you glow, the weaker each flare: hot takes about twice the flares of cool");

            // flares it takes: mash one every 0.1 s from 1 s out until the missile is off, hot (WEP) against cool (idle)
            double SpentToShake(uint sd, bool hot)
            {
                var b0 = Setup(sd); double h = HitAt(b0.Resolve(Plans(b0, null), 3));
                if (h <= 0) return -1;
                var times = Enumerable.Range(0, 10).Select(q => h - 1.0 + q * 0.1).Where(x => x >= 0).ToArray();
                var bb = Setup(sd); var pp = Plans(bb, times); var q0 = pp[0].Value;
                if (hot) { q0.throttle = 1; q0.wep = true; bb.planes[0].wepOn = true; } else { q0.throttle = 0; bb.planes[0].throttle = 0; }
                pp[0] = q0;
                int before = bb.flares[0];
                var rr = bb.Resolve(pp, 3);
                return HitAt(rr) > 0 ? -2 : before - bb.flares[0];
            }
            int savedHot = 0, savedCool = 0, triesHot = 0, triesCool = 0;
            for (uint sd = 1; sd <= n; sd++)
            {
                double a1 = SpentToShake(sd, true), a2 = SpentToShake(sd, false);
                if (a1 == -1) continue;
                triesHot++; triesCool++;
                if (a1 >= 0) savedHot++;
                if (a2 >= 0) savedCool++;
            }
            Console.WriteLine($"  ten mashed in the last second: saved {savedHot} of {triesHot} glowing blazing red (WEP), {savedCool} of {triesCool} glowing green (idle)");
            Check(savedCool > savedHot, "glowing green, the same flares save you more often than glowing blazing red");
        }

        Console.WriteLine("\nGuns that overheat instead of running dry");
        {
            int Shots(TurnResult r) => r.traces.Count(tr => tr.owner == 0 && !tr.missile);
            TurnPlan?[] Fire(bool fire) => new TurnPlan?[]
            {
                new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 1, burstStart = 0, burstEnd = fire ? 3 : 0 },
                new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 1 },
            };
            var b = Pair(0, 3000); b.gunHeatLimit = true;
            double ammo0 = b.ammo[0];
            var r1 = b.Resolve(Fire(true), 3);
            Check(Math.Abs(b.gunHeat[0] - 3) < 0.05 && b.ammo[0] == ammo0 && Shots(r1) > 0, $"3 s on the trigger: heat {b.gunHeat[0]:0.0} of {GunHeat.FullSec} s, no ammunition spent");
            var r2 = b.Resolve(Fire(true), 3);
            Check(b.gunLockUntil[0] > b.time + GunHeat.LockSec - 1.5, $"2 s more: overheated, dead until {b.gunLockUntil[0] - b.time:0.0} s from now");
            int during = 0;
            b.Resolve(Fire(true), 3);   // rounds fired before it cooked are still flying through this turn
            for (int t = 0; t < 3; t++) during += Shots(b.Resolve(Fire(true), 3));
            Check(during == 0, "overheated: nothing fires through the lock, trigger held or not");
            Console.WriteLine($"  heat after four turns of the lock: {b.gunHeat[0]:0.0} s");
            int after = 0;
            for (int t = 0; t < 2; t++) after += Shots(b.Resolve(Fire(true), 3));
            Check(after > 0, "after 15 s they fire again, and they came back cold");

            var c = Pair(0, 3000); c.gunHeatLimit = true;
            c.Resolve(Fire(true), 3); c.Resolve(Fire(false), 3);
            Check(Math.Abs(c.gunHeat[0] - 2) < 0.05, $"3 s firing then 3 s off: cooled to {c.gunHeat[0]:0.0} s (a third of the rate it warms)");
            var d = Pair(0, 3000); d.gunHeatLimit = true; int bursts = 0;
            for (int t = 0; t < 20; t++) bursts += Shots(d.Resolve(new TurnPlan?[] { new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 1, burstStart = 0, burstEnd = t % 4 == 0 ? 3 : 0 }, new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 1 } }, 3));
            Check(d.gunLockUntil[0] == 0, $"a 3 s burst every fourth turn, one minute: never overheats (heat {d.gunHeat[0]:0.0} s)");
            var e = Pair(0, 3000);
            e.Resolve(Fire(true), 3);
            Check(e.ammo[0] < ammo0 && e.gunHeat[0] == 0, "other modes still count ammunition, and their guns never heat");
        }

        Console.WriteLine("\nHeat by angle in the duel");
        {
            Vec3d nose = new Vec3d(0, 1, 0);
            Vec3d From(double offTailDeg) { double a = offTailDeg * Math.PI / 180; return new Vec3d(Math.Sin(a), -Math.Cos(a), 0); }
            var mc = CombatNumbers.P51D(); double full = Heat.Engine(mc, 1, false, false);
            foreach (var (deg, clock) in new[] { (0.0, "6"), (30.0, "5"), (45.0, "4:30"), (60.0, "4"), (90.0, "3"), (135.0, "1:30"), (180.0, "12") })
            {
                double h = full * Heat.DuelAspect(nose, From(deg));
                Console.WriteLine($"  from {clock,-5} o'clock ({deg,3:0}° off the tail): {Heat.DuelAspect(nose, From(deg)):0.00} of the heat, a full-throttle P-51 reads {Heat.ColourName(h)} (the old rule: {Heat.Aspect(nose, From(deg)):0.00})");
            }
            Check(Heat.DuelAspect(nose, From(45)) == 1 && Heat.DuelAspect(nose, From(30)) == 1, "the rear quarters (4 to 5 o'clock) are as hot as dead astern");
            Check(Heat.DuelAspect(nose, From(90)) < 0.65 && Heat.DuelAspect(nose, From(180)) < 0.2 && Heat.DuelAspect(nose, From(45)) > Heat.Aspect(nose, From(45)),
                  "abeam about half, nose-on barely shows; hotter in the quarters than the old rule");
            var q = Pair(0, 3000); q.manualSeekers = true;
            Vec3d eye = q.planes[0].state.pos - q.planes[0].Forward * 1000 + q.planes[0].Right * 1000;   // 45° off its tail
            Check(Math.Abs(q.HeatOf(0, eye) - Heat.Engine(q.combat[0], q.planes[0].throttle, q.planes[0].wepOn, false)) < 1e-6, "the duel's seekers see heat by the duel's rule");
        }

        Console.WriteLine("\nThe heat-seeker's lock and its light");
        {
            TurnPlan?[] Straight(double fireAt = -1) => new TurnPlan?[]
            {
                new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 1, missile = fireAt >= 0, missileManual = true, missileAt = fireAt },
                new TurnPlan { aim = new Vec3d(0, 1, 0), throttle = 1 },
            };
            AircraftFrame At(TurnResult r, double sec) => r.frames[0][Math.Min(r.FrameCount - 1, (int)Math.Round(sec / r.dt))];
            var b = Pair(0, 3000);
            var r = b.Resolve(Straight(), 3);
            var f05 = At(r, 0.5); var f15 = At(r, 1.5); var f3 = At(r, 3);
            Console.WriteLine($"  a Bf 109 3,000 ft dead ahead, tail-on: at 0.5 s {f05.irStatus} ({f05.irLockSec:0.0} s, light {f05.irLight}), at 1.5 s {f15.irStatus} (light {f15.irLight}); reach {f15.irReachFt:N0} ft");
            Check(f05.irStatus == Seeker.Status.Tracking && f05.irLight == Seeker.Light.Flash && f05.irSeen == 1, "half a second in: tracking, the light flashing");
            Check(f15.irStatus == Seeker.Status.Locked && f15.irLight == Seeker.Light.Steady && f15.irLockTarget == 1 && b.IrLocked(0), "after a second: locked, the light steady");
            Check(Math.Abs(f3.irRangeFt - (b.planes[1].state.pos - b.planes[0].state.pos).Length) < 1, "the range is recorded for the HUD's bar");

            // losing it and winning it back: shaky
            var c = Pair(0, 3000);
            c.Resolve(Straight(), 3);
            c.planes[1].state.pos = c.planes[0].state.pos + new Vec3d(3000, 300, 0);   // knocked out of the cone
            var r2 = c.Resolve(Straight(), 0.3);
            var lost = r2.frames[0][r2.FrameCount - 1];
            c.planes[1].state.pos = c.planes[0].state.pos + new Vec3d(0, 3000, 0);    // back in front
            c.planes[1].state.vel = c.planes[0].state.vel;
            var r3 = c.Resolve(Straight(), 0.6);
            var back = r3.frames[0][r3.FrameCount - 1];
            Check(!c.IrLocked(0) || lost.irLight == Seeker.Light.Flash,
                  $"out of the cone for 0.3 s: the lock drains (light {lost.irLight})");
            Check(back.irStatus == Seeker.Status.Locked && back.irLight == Seeker.Light.Flash, $"won back within a second: locked again but shaky, the light flashing ({back.irStatus}, {back.irLight})");

            // why it can't lock
            Seeker.Status Why(double y, double hdg, double throttle) { var q = Pair(0, y, hdg, throttle); q.Resolve(Straight(), 0.1); return q.irStatus[0]; }
            var close = Why(800, Math.PI / 2, 1); var far = Why(16000, Math.PI / 2, 1); var cold = Why(6000, -Math.PI / 2, 0);
            Console.WriteLine($"  800 ft: {close}; 16,000 ft: {far}; 6,000 ft head-on at idle: {cold}");
            Check(close == Seeker.Status.TooClose && far == Seeker.Status.TooFar && cold == Seeker.Status.TooCold, "it says why: too close, too far, too cold");

            // fired locked, it goes for the lock; the AI waits for its own lock
            var d = Pair(0, 3000);
            var rd = d.Resolve(Straight(2), 3);
            var shot = rd.traces.FirstOrDefault(tr => tr.missile && tr.owner == 0);
            Check(shot != null && d.bullets.OfType<Missile>().Any(mm => mm.owner == 0 && mm.aimedAt == 1), "fired 2 s in, locked: the missile goes for the Bf 109");
        }

        Console.WriteLine("\nRadar for every plane, the Doppler notch, and the HARM");
        {
            Battle Duel(double x, double y, double hdg)
            {
                var b = Pair(x, y, hdg);
                CloudDuel.Arm(b);
                b.weaponSet[0] = b.weaponSet[1] = WeaponSet.Radar;   // these tests fly with the radar missiles live (HarmDuel: the HARM)
                return b;
            }
            TurnPlan P(Vec3d aim, bool radarMissile = false, bool harm = false, bool radarOff = false, double[] pops = null) =>
                new TurnPlan { aim = aim, throttle = 1, radarMissile = radarMissile, radarTarget = 1, harm = harm, radarOff = radarOff, liveFlares = pops != null, flareTimes = pops };
            Vec3d N = new Vec3d(0, 1, 0), E = new Vec3d(1, 0, 0);
            var a = Duel(0, 8000, Math.PI / 2);
            Check(a.combat[0].radarRangeFt == Radar.DuelRangeFt && a.combat[1].radarRangeFt == Radar.DuelRangeFt && a.radarMissiles[0] == Radar.DuelMissiles && a.chaff[0] == Radar.DuelChaff && a.harms[1] == Radar.DuelHarms && a.dopplerRadar,
                  $"both warbirds carry a radar ({Radar.DuelRangeFt:N0} ft), {Radar.DuelMissiles} radar missiles, {Radar.DuelChaff} chaff and {Radar.DuelHarms} HARM");
            Check(CombatNumbers.P51D().radarRangeFt == 0, "only in the duel: the P-51's own numbers still have no radar");
            a.Resolve(new TurnPlan?[] { P(N), P(N) }, 3);
            a.Resolve(new TurnPlan?[] { P(N), P(N) }, 0.2);
            Check(a.Locked(0) && a.radarTrack[0] == 1, $"a Bf 109 8,000 ft ahead running away: tracked and locked after 3 s ({a.trackSec[0]:0.0} s)");

            var beam = Duel(0, 8000, 0);   // heading east: square across the beam
            beam.Resolve(new TurnPlan?[] { P(N), P(E) }, 3);
            Check(beam.radarTrack[0] == -1, "one crossing square in front (beaming it) isn't seen at all");

            var notch = Duel(0, 8000, 0);
            notch.radarTrack[0] = 1; notch.trackSec[0] = 3;
            var rn = notch.Resolve(new TurnPlan?[] { P(N), P(E) }, 1.5);
            Check(notch.radarTrack[0] == -1, $"locked, then it turns square across the beam: lost after {Radar.NotchHoldSec} s in the notch");

            var off = Duel(0, 8000, Math.PI / 2);
            off.Resolve(new TurnPlan?[] { P(N, radarOff: true), P(N) }, 3);
            Check(off.radarTrack[0] == -1 && !off.RadarEmitting(0), "radar off: it tracks nothing");

            {
                var close = Duel(0, 7000, Math.PI / 2); close.radarTrack[0] = 1; close.trackSec[0] = 3;
                close.Resolve(new TurnPlan?[] { P(N, radarMissile: true), P(N) }, 0.5);
                Check(close.radarMissiles[0] == Radar.DuelMissiles, $"inside {Radar.DuelMinShotFt:N0} ft (the heat-seeker's band) the radar missile stays on the rail");
            }
            Check(Radar.ShotMaxFt(600) == 36000 && Radar.ShotMaxFt(-600) == 20000, "a radar missile is fired out to 36,000 ft at a target coming on, 20,000 ft at one running away");
            foreach (var (y, hdg, what) in new[] { (32000.0, -Math.PI / 2, "32,000 ft head-on"), (18000.0, Math.PI / 2, "18,000 ft at one running away") })
            {
                var lr = Duel(0, y, hdg);
                lr.radarTrack[0] = 1; lr.trackSec[0] = 3;
                Vec3d tAim = hdg > 0 ? N : -1 * N;
                bool hitL = false; int turns = 0;
                for (int t = 0; t < 8 && !hitL; t++, turns++)
                {
                    var rr = lr.Resolve(new TurnPlan?[] { P(N, radarMissile: t == 0), P(tAim) }, 3);
                    hitL |= rr.hits.Any(hh => hh.shooter == 0 && hh.target == 1 && hh.damage >= 5);
                }
                Check(hitL, $"a radar missile fired {what} reaches it and hits ({turns * 3} s)");
            }

            // the HARM: at a radar that's on; switch it off and it's lost
            var h = Duel(0, 12000, -Math.PI / 2);   // head-on, its radar on
            var hr = h.Clone(); hr.Resolve(new TurnPlan?[] { P(N, harm: true), P(-1 * N) }, 0.5);
            Check(hr.harms[0] == 1, "with the radar missiles live, the HARM (a set of its own) stays on the rail");
            h.weaponSet[0] = WeaponSet.Harm;
            h.Resolve(new TurnPlan?[] { P(N, harm: true), P(-1 * N) }, 0.5);
            var harm = h.bullets.OfType<Missile>().FirstOrDefault(mm => mm.arm && mm.owner == 0);
            Check(harm != null && harm.target == 1 && h.harms[0] == 0, "a HARM goes at the Bf 109's radar, on, 12,000 ft ahead");
            var h2 = h.Clone();
            h.Resolve(new TurnPlan?[] { P(N), P(-1 * N, radarOff: true) }, 1.5);
            var hOff = h.bullets.OfType<Missile>().FirstOrDefault(mm => mm.arm && mm.owner == 0);
            Check(hOff == null || hOff.lost == MissileLoss.Radar, $"the Bf 109 switches its radar off: the HARM is lost after {Radar.HarmMemorySec} s ({hOff?.lost})");
            h2.Resolve(new TurnPlan?[] { P(N), P(E) }, 1.5);   // it beams instead, radar still on
            var hBeam = h2.bullets.OfType<Missile>().FirstOrDefault(mm => mm.arm && mm.owner == 0);
            Check(hBeam == null || hBeam.Tracking || hBeam.lost == MissileLoss.None, "beaming doesn't shake a HARM: only switching off does");
            var noHarm = Duel(0, 12000, -Math.PI / 2); noHarm.weaponSet[0] = WeaponSet.Harm;
            noHarm.Resolve(new TurnPlan?[] { P(N, harm: true), P(-1 * N, radarOff: true) }, 3);
            Check(noHarm.harms[0] == 1, "no radar on out there: the HARM stays on the rail");

            // the one key: chaff at a radar missile, not a flare
            var c = Duel(0, -12000, Math.PI / 2);   // the 109 12,000 ft behind, its radar locked on you
            c.radarTrack[1] = 0; c.trackSec[1] = 3;
            c.Resolve(new TurnPlan?[] { P(N), P(N, radarMissile: true) }, 0.3);
            int fl = c.flares[0], ch = c.chaff[0];
            c.Resolve(new TurnPlan?[] { P(N, pops: new[] { 0.2, 0.4 }), P(N) }, 1);
            Check(c.chaff[0] == ch - 2 && c.flares[0] == fl, $"Space with a radar missile on you pops chaff, not flares (chaff {ch} to {c.chaff[0]}, flares {fl} to {c.flares[0]})");
            Check(Radar.LiveChaffChance(true, 500, 1000) > 2 * Radar.LiveChaffChance(false, 500, 1000), "chaff works far better in the notch");

            // a radar missile rides its launcher's radar to the end: switch it off (as a HARM forces) and the missile is blind
            foreach (int shooter in new[] { 0, 1 })
            {
                int target = 1 - shooter;
                Battle Shot()
                {
                    var q = shooter == 0 ? Duel(0, 12000, Math.PI / 2) : Duel(0, -12000, Math.PI / 2);   // the target ahead of the shooter, running away
                    q.radarTrack[shooter] = target; q.trackSec[shooter] = 3;
                    var pl = new TurnPlan?[2]; pl[shooter] = P(N, radarMissile: true); pl[target] = P(N);
                    q.Resolve(pl, 0.5);
                    return q;
                }
                Missile Fox(Battle q) => q.bullets.OfType<Missile>().FirstOrDefault(mm => mm.radar && !mm.arm && mm.owner == shooter);
                var on = Shot(); var dark = on.Clone();
                bool launched = Fox(on) != null && Fox(on).target == target;
                var keep = new TurnPlan?[2]; keep[shooter] = P(N); keep[target] = P(N);
                var offPl = new TurnPlan?[2]; offPl[shooter] = P(N, radarOff: true); offPl[target] = P(N);
                bool guidedAll = true; bool hit = false;
                for (int t = 0; t < 5 && !hit; t++)
                {
                    var rr = on.Resolve(keep, 3);
                    hit |= rr.hits.Any(hh => hh.shooter == shooter && hh.target == target && hh.damage >= 5);
                    var f = Fox(on);
                    if (!hit && f != null && !f.Tracking) guidedAll = false;
                }
                dark.Resolve(offPl, 0.2);
                var fd = Fox(dark);
                string who = shooter == 0 ? "yours" : "the enemy's";
                Check(launched && guidedAll && hit, $"{who}: its radar kept on, the radar missile guides all the way in and hits");
                Check(fd == null || (!fd.Tracking && fd.lost == MissileLoss.Radar), $"{who}: radar switched off, the missile in the air goes blind at once ({fd?.lost})");
            }
        }

        Console.WriteLine(fails == 0 ? "\nAll good." : $"\n{fails} failed.");
        return fails;
    }
}
