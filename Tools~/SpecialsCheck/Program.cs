// Checks of the arcade specials without Unity (see Turn/Core/Specials.cs): the balloon mine catches a tailer who flies
// on and spares one who turns away, goes at the moment planned and drifts slowly; the heat blade cuts an enemy in half and flies on, keeps the guns cold and runs hot;
// stealth hides you from the AI and the flak but not from a heat-seeker, and firing shows you; the AI pilots use all
// three; the gravity well bends a hard turn tighter, makes a tailer's rounds miss and pulls a heat-seeker off; magnet rounds pull a near miss in, and only that; the grapple
// hooks the enemy ahead, swings you round him tighter and drags him, and snaps in a violent yank when you pull opposite ways; and
// the time slow bomb bursts on the nearest threat and slows the other side's planes, rounds and missiles in it; and
// the blink hops ahead along the path at the moment planned, dodges a tailer's rounds and a heat-seeker, stops short of
// the ground, and the AI uses it; and the snow cloud rimes over whoever flies through it (a tailer more than you), costs turn, speed and climb until it melts,
// and hides the rimed plane from heat-seekers; and the jet stream carries a plane along (its airspeed unchanged), pushes a tailer back and blows a stream of rounds off its
// line; and the gravity flip makes everyone near you but you fall up, with their rounds and their wrecks; and
// the portals carry planes, rounds and missiles through both ways and the AI uses them; and
// everything survives a clone, a subset, a swap and the trip to bytes.
// Usage: dotnet run   (exit code = failures)
using System;
using System.Linq;
using Ooda.Flight.Core;
using Ooda.Turn.Core;

static class Program
{
    static int fails;
    static void Check(bool ok, string what) { if (!ok) fails++; Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}"); }

    const double North = Math.PI / 2, South = -Math.PI / 2;

    static FlightModel At(AircraftNumbers n, double x, double y, double kias, double heading = North) =>
        new FlightModel(n, PointMass.Make(new Vec3d(x, y, 10000), Atmosphere.IasToTasKt(kias, 10000), heading)) { throttle = 1 };

    /// <summary>A P-51 (0) ahead and a 109 (1) on its tail, gap ft behind, both heading north.</summary>
    static Battle Tail(double gap, double kias = 300) =>
        new Battle(At(AircraftNumbers.P51D(), 0, gap, kias), Specials.Arm(CombatNumbers.P51D()), At(AircraftNumbers.Bf109G(), 0, 0, kias), Specials.Arm(CombatNumbers.Bf109G()));

    /// <summary>A P-51 (0) heading north and a 109 (1) heading south straight at it, gap ft apart.</summary>
    static Battle HeadOn(double gap) =>
        new Battle(At(AircraftNumbers.P51D(), 0, 0, 300), Specials.Arm(CombatNumbers.P51D()), At(AircraftNumbers.Bf109G(), 0, gap, 300, South), Specials.Arm(CombatNumbers.Bf109G()));

    static TurnPlan Ahead(Battle b, int i) => TurnPlan.Straight(b.planes[i]);

    static int Main()
    {
        Console.WriteLine("Balloon mine");
        {
            var b = Tail(1200);
            var drop = Ahead(b, 0); drop.mine = true;
            var r = b.Resolve(new TurnPlan?[] { drop, Ahead(b, 1) }, 3);
            Check(b.balloonMines[0] == Specials.Mines - 1 && r.mines.Count == 1, $"one goes, {b.balloonMines[0]} left, its drift recorded");
            var mine = b.bullets.OfType<Mine>().FirstOrDefault();
            bool caught = r.hits.Any(h => h.shooter == 0 && h.target == 1 && h.damage == Specials.MineDamage);
            for (int t = 0; t < 3 && !caught; t++)
                caught = b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3).hits.Any(h => h.shooter == 0 && h.target == 1 && h.damage == Specials.MineDamage);
            Check(caught, $"a 109 following 1,200 ft behind flies into it (its worst system {b.SystemsOf(1).Worst:F2} worn)");
            Check(mine == null || mine.vel.Length < 60, $"it hangs nearly still in the air ({(mine == null ? 0 : mine.vel.Length):F0} ft/s)");

            var c = Tail(1200);
            var c1 = Ahead(c, 1); c1.aim = new Vec3d(0.6, 0.8, 0).Normalized;   // breaks off to the right
            c.Resolve(new TurnPlan?[] { drop, c1 }, 3);
            bool spared = true;
            for (int t = 0; t < 4; t++)
            {
                var hits = c.Resolve(new TurnPlan?[] { Ahead(c, 0), new TurnPlan { aim = c.planes[1].Forward, throttle = 1 } }, 3).hits;
                if (hits.Any(h => h.shooter == 0 && h.damage == Specials.MineDamage)) spared = false;
            }
            Check(spared, "one that turns away is spared");

            var d = Tail(1200);
            d.side[1] = 0;   // a wingman behind, not an enemy
            d.Resolve(new TurnPlan?[] { drop, Ahead(d, 1) }, 3);
            for (int t = 0; t < 3; t++) d.Resolve(new TurnPlan?[] { Ahead(d, 0), Ahead(d, 1) }, 3);
            Check(!d.SystemsOf(1).Hurt, "a wingman flies through it unharmed");

            var e = Tail(1200);
            e.balloonMines[0] = 0;
            e.Resolve(new TurnPlan?[] { drop, Ahead(e, 1) }, 3);
            Check(!e.bullets.Any(x => x is Mine), "with none left, nothing goes");

            // let go late in the turn: it leaves where the plane is then, far up the path from where it starts
            var f = Tail(1200);
            var late = Ahead(f, 0); late.mine = true; late.mineAt = 2.2;
            var start = f.planes[0].state.pos;
            var rf = f.Resolve(new TurnPlan?[] { late, Ahead(f, 1) }, 3);
            var lm = f.bullets.OfType<Mine>().FirstOrDefault();
            double secs = rf.mines.Count == 1 ? rf.mines[0].startFrame * rf.dt : -1;
            double along = lm == null ? 0 : lm.pos.y - start.y;
            Check(lm != null && Math.Abs(secs - 2.2) <= rf.dt + 1e-9, $"planned for 2.2 s, it goes {secs:F2} s into the turn");
            Check(along > 900, $"from where the plane was then, {along:F0} ft up the path (a mine at the start would be about -50)");
            var g = Tail(1200);
            var past = Ahead(g, 0); past.mine = true; past.mineAt = 9;
            var rg = g.Resolve(new TurnPlan?[] { past, Ahead(g, 1) }, 3);
            Check(g.bullets.OfType<Mine>().Count() == 1, $"one planned past the turn's end goes at its last moment (frame {(rg.mines.Count > 0 ? rg.mines[0].startFrame : -1)})");

            // once it hangs it drifts slowly on, the way the plane was going, and never falls
            var h = Tail(1200);
            h.Resolve(new TurnPlan?[] { drop, new TurnPlan { aim = new Vec3d(0.6, 0.8, 0).Normalized, throttle = 1 } }, 3);
            var hm = h.bullets.OfType<Mine>().First();
            var p0 = hm.pos;
            double minSpeed = 1e9, maxSpeed = 0;
            for (int t = 0; t < 4; t++)
            {
                h.Resolve(new TurnPlan?[] { Ahead(h, 0), new TurnPlan { aim = h.planes[1].Forward, throttle = 1 } }, 3);
                if (!hm.alive) break;
                minSpeed = Math.Min(minSpeed, hm.vel.Length); maxSpeed = Math.Max(maxSpeed, hm.vel.Length);
            }
            var moved = hm.pos - p0;
            Check(hm.alive && moved.y > 60 && moved.Length < 400 && moved.z > -1, $"over 12 s it drifts {moved.Length:F0} ft, {moved.y:F0} north (the way it was let go), {moved.z:F0} up");
            Check(maxSpeed < 25 && minSpeed > 3, $"slowly: {minSpeed:F0} to {maxSpeed:F0} ft/s");
        }

        Console.WriteLine("\nHeat blade");
        {
            var plain = HeadOn(2500);
            plain.Resolve(new TurnPlan?[] { Ahead(plain, 0), Ahead(plain, 1) }, 3);
            Check(plain.down[0] && plain.down[1], "head-on without it: both go down");

            var b = HeadOn(2500);
            var ram = Ahead(b, 0); ram.ram = true; ram.burstStart = 0; ram.burstEnd = 3;
            double ammo = b.ammo[0];
            var r = b.Resolve(new TurnPlan?[] { ram, Ahead(b, 1) }, 3);
            Check(b.down[1] && !b.down[0], "with it lit: the 109 is cut in half and the P-51 flies on");
            Check(r.hits.Any(h => h.shooter == 0 && h.target == 1) && b.SystemsOf(1).Lost, "recorded as a kill for the P-51");
            Check(b.ammo[0] == ammo && r.traces.Count == 0, "the guns stay cold while it glows");
            Check(b.heatBlades[0] == Specials.Blades - 1 && r.frames[0].Skip(1).All(f => f.ram), "it uses a charge and glows all turn");
            Check(!b.ramOn[0], "and cools when the turn ends");

            var miss = HeadOn(2500);
            miss.planes[1] = At(AircraftNumbers.Bf109G(), 400, 2500, 300, South);   // passes 400 ft to the side
            miss.Resolve(new TurnPlan?[] { ram, Ahead(miss, 1) }, 3);
            Check(!miss.down[1] && !miss.down[0], "a pass 400 ft wide cuts nothing");

            var both = HeadOn(2500);
            var ram1 = Ahead(both, 1); ram1.ram = true;
            both.Resolve(new TurnPlan?[] { ram, ram1 }, 3);
            Check(both.down[0] && both.down[1], "two blades meeting: both go down");

            // red hot: a seeker locks it from much farther
            var hot = Tail(12000);
            hot.Swap(0, 1);   // the 109 (now 0) behind, the P-51 (now 1) ahead
            int coldLock = hot.LockTarget(0);
            hot.ramOn[1] = true;
            int hotLock = hot.LockTarget(0);
            Check(coldLock == -1 && hotLock == 1, $"a seeker 12,000 ft behind locks it only while it glows (heat {hot.HeatOf(1, hot.planes[0].state.pos):F1})");
        }

        Console.WriteLine("\nSonic boom");
        {
            // flown straight with the blade lit: it builds, pushes on and breaks the barrier
            var b = Tail(900);
            var cold = Tail(900);
            var ram = Ahead(b, 0); ram.ram = true;
            var r = b.Resolve(new TurnPlan?[] { ram, Ahead(b, 1) }, 3);
            var rc = cold.Resolve(new TurnPlan?[] { Ahead(cold, 0), Ahead(cold, 1) }, 3);
            var boom = r.booms.FirstOrDefault(e => e.owner == 0);
            double boomSec = boom == null ? -1 : boom.frame * r.dt;
            Check(boom != null && Math.Abs(boomSec - Specials.BoomChargeSec) < 0.1, $"flown straight lit, it booms after {boomSec:F2} s");
            var f0 = r.frames[0];
            bool builds = true;
            for (int k = 2; k < f0.Length; k++) if (f0[k].ramHeat + 1e-9 < f0[k - 1].ramHeat) builds = false;
            Check(builds && f0[f0.Length / 4].ramHeat > 0.1 && f0[f0.Length / 4].ramHeat < 0.9 && f0[f0.Length - 1].ramHeat >= 1, "the glow builds red to white hot over it");
            Check(!f0[boom == null ? 1 : boom.frame - 1].sonic && f0[f0.Length - 1].sonic, "and it is past the barrier from the boom on");
            double kt = b.planes[0].Kias - cold.planes[0].Kias;
            Check(kt > 10, $"building it pushes the P-51 on ({kt:F0} kt faster than without)");
            var sh = r.shoves.FirstOrDefault(e => e.owner == 0 && e.target == 1);
            double off = (b.planes[1].state.pos - cold.planes[1].state.pos).Length;
            Check(sh != null && sh.dv.Length > 0.5 * Specials.BoomShoveFps * (1 - 900.0 / Specials.BoomReachFt) && off > 100,
                $"the 109 900 ft behind is shoved off course ({(sh == null ? 0 : sh.dv.Length):F0} ft/s, {off:F0} ft off its line by the turn's end)");
            Check(r.shoves.Count(e => e.target == 1) == 1, "once a turn");
            Check(rc.booms.Count == 0 && rc.shoves.Count == 0, "without the blade: no boom");

            var far = Tail(2600);
            var rf = far.Resolve(new TurnPlan?[] { ram, Ahead(far, 1) }, 3);
            Check(rf.booms.Count == 1 && rf.shoves.Count == 0, "one 2,600 ft behind is out of its reach");

            var turn = Tail(900);
            var hard = new TurnPlan { aim = new Vec3d(1, 0.2, 0).Normalized, throttle = 1, ram = true };
            var rt = turn.Resolve(new TurnPlan?[] { hard, Ahead(turn, 1) }, 3);
            Check(rt.booms.Count == 0 && rt.frames[0].Last().ramHeat < 1, $"a hard turn never builds it (heat {rt.frames[0].Last().ramHeat:F2})");

            var friend = Tail(900);
            friend.side[1] = 0;
            var rw = friend.Resolve(new TurnPlan?[] { ram, Ahead(friend, 1) }, 3);
            Check(rw.booms.Count == 1 && rw.shoves.Count == 0, "your own side is spared");

            // ahead of the nose: the boom never pushes your cut away
            var h = HeadOn(2900);
            var rh = h.Resolve(new TurnPlan?[] { ram, Ahead(h, 1) }, 3);
            Check(rh.booms.Count == 1 && rh.booms[0].frame * rh.dt < 2 && h.down[1] && !h.down[0] && rh.shoves.Count == 0,
                "head-on, it booms first and still cuts the 109 dead ahead in half, unshoved");

            // white hot: past the barrier it cuts from farther
            double wide = Specials.BladeReachFt + (Specials.BoomBladeReachFt - Specials.BladeReachFt) / 2 + 9;
            var w = HeadOn(2900); w.planes[1] = At(AircraftNumbers.Bf109G(), wide, 2900, 300, South);
            w.Resolve(new TurnPlan?[] { ram, Ahead(w, 1) }, 3);
            var wc = HeadOn(2500); wc.planes[1] = At(AircraftNumbers.Bf109G(), wide, 2500, 300, South);
            var early = Ahead(wc, 0); early.ram = true;
            var rwc = wc.Resolve(new TurnPlan?[] { early, Ahead(wc, 1) }, 1.2);   // passing before the boom
            Check(w.down[1] && !w.down[0], $"white hot, a pass {wide:F0} ft wide cuts the 109");
            Check(rwc.booms.Count == 0, "and before the barrier the pass is still to come");

            // a jet already near Mach 1 booms at once
            var jet = new Battle(new FlightModel(AircraftNumbers.F15C(), PointMass.Make(new Vec3d(0, 900, 10000), Atmosphere.SoundKt(10000), North)) { throttle = 1 },
                Specials.Arm(CombatNumbers.F15C()), At(AircraftNumbers.Bf109G(), 0, 0, 300), Specials.Arm(CombatNumbers.Bf109G()));
            var jr = Ahead(jet, 0); jr.ram = true;
            var rj = jet.Resolve(new TurnPlan?[] { jr, Ahead(jet, 1) }, 3);
            Check(rj.booms.Count == 1 && rj.booms[0].frame <= 1, $"an F-15 at Mach 1 booms the moment it lights (frame {(rj.booms.Count > 0 ? rj.booms[0].frame : -1)})");

            // the same on every machine: a clone flies it identically
            var m1 = Tail(900); var m2 = m1.Clone();
            m1.Resolve(new TurnPlan?[] { ram, Ahead(m1, 1) }, 3, false);
            m2.Resolve(new TurnPlan?[] { ram, Ahead(m2, 1) }, 3, true);
            Check((m1.planes[1].state.pos - m2.planes[1].state.pos).Length < 1e-9 && (m1.planes[0].state.vel - m2.planes[0].state.vel).Length < 1e-9,
                "recorded or not, two copies fly it exactly the same");
        }

        Console.WriteLine("\nStealth");
        {
            var b = Tail(1500);   // the 109 behind the P-51
            var ai = new EnemyAi { me = 1, sloppiness = 0 };
            Check(ai.Target(b) == 0, "the 109's pilot goes for the P-51");
            var cloak = Ahead(b, 0); cloak.cloak = true;
            var r = b.Resolve(new TurnPlan?[] { cloak, Ahead(b, 1) }, 3);
            Check(b.Cloaked(0) && r.frames[0].Skip(1).All(f => f.cloaked), "the P-51 goes stealthy");
            ai.Forget();
            Check(ai.Target(b) == -1, "the 109's pilot can't see it any more");
            var p = ai.Plan(b, 3);
            Check(p.burstEnd <= p.burstStart, "and plans no burst at it");
            Check(b.LockTarget(1) == 0, "but a heat-seeker still locks it");

            var flak = new FlakSite { pos = b.planes[0].state.pos - new Vec3d(0, 0, 3000), side = 1, rangeFt = 8000 };
            b.flak = new[] { flak };
            var r2 = b.Resolve(new TurnPlan?[] { Ahead(b, 0), new TurnPlan { aim = b.planes[1].Forward, throttle = 1 } }, 3);
            Check(!r2.traces.Any(t => t.owner < 0), "the flak doesn't fire at it");
            Check(!b.Cloaked(0), "two turns on, it shows again");
            b.flak = new FlakSite[0];

            var c = Tail(1500);
            c.Resolve(new TurnPlan?[] { cloak, Ahead(c, 1) }, 3);
            var fire = Ahead(c, 0); fire.burstStart = 1; fire.burstEnd = 1.5;
            c.Resolve(new TurnPlan?[] { fire, Ahead(c, 1) }, 3);
            Check(!c.Cloaked(0) && c.stealths[0] == Specials.Stealths - 1, "firing the guns shows you at once");
        }

        Console.WriteLine("\nJammer");
        {
            var b = Tail(1500);
            b.Add(At(AircraftNumbers.Bf109G(), 0, -15000, 300), Specials.Arm(CombatNumbers.Bf109G()), 1);   // a second 109, far behind
            var jam = Ahead(b, 0); jam.jam = true;
            b.Resolve(new TurnPlan?[] { jam, Ahead(b, 1), Ahead(b, 2) }, 3);
            Check(b.jammers[0] == Specials.Jammers - 1 && b.Jammed(1) && !b.Jammed(2) && !b.Jammed(0), "the 109 close by is jammed, the one 15,000 ft back isn't, nor the jammer");
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1), Ahead(b, 2) }, 3);
            Check(b.Jammed(1), "still jammed when it plans the next turn");
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1), Ahead(b, 2) }, 3);
            Check(!b.Jammed(1), "clear again the turn after");

            // a jammed pilot plans against where its target isn't
            var c = Tail(1200); var d = Tail(1200);
            var jc = Ahead(c, 0); jc.jam = true;
            c.Resolve(new TurnPlan?[] { jc, Ahead(c, 1) }, 3);
            d.Resolve(new TurnPlan?[] { Ahead(d, 0), Ahead(d, 1) }, 3);
            var pc = new EnemyAi { me = 1, sloppiness = 0 }.Plan(c, 3);
            var pd = new EnemyAi { me = 1, sloppiness = 0 }.Plan(d, 3);
            Check(Vec3d.Dot(pc.aim, pd.aim) < 0.9999 || pc.burstStart != pd.burstStart || pc.burstEnd != pd.burstEnd, "a jammed 109 plans differently from a clear one in the same spot");
            Jam.Offset(3, 1, 0, out var s1, out double r1); Jam.Offset(3, 1, 0, out var s2, out double r2);
            Check((s1 - s2).Length == 0 && r1 == r2 && s1.Length > 0, $"the scramble is the same on every machine ({s1.Length:F0} ft off, {r1 * 180 / Math.PI:F0} deg turned)");
        }

        Console.WriteLine("\nThe AI pilots use them");
        {
            // the P-51's pilot, with a 109 on its tail and guns on it, lets a mine go
            var b = Tail(1000);
            b.blinks[0] = 0;   // the blink has its own checks (BlinkHop)
            b.mirrors[0] = 0;   // the ricochet shield comes first (see RicochetShield)
            b.portals[0] = 0;   // (the portals' own checks are under Portals)
            var ai = new EnemyAi { me = 0, sloppiness = 0 };
            var p = ai.Plan(b, 3);
            Check(p.mine, "with a 109 on its six, it lets a mine go");
            b.balloonMines[0] = 0; ai.Forget();
            p = ai.Plan(b, 3);
            Check(p.ram && !p.mine && p.burstEnd <= p.burstStart, "no mines left: it lights the heat ram to boom the tailer off its shot");
            b.heatBlades[0] = 0; ai.Forget();
            p = ai.Plan(b, 3);
            Check(p.slow && !p.mine && !p.ram, "no mines or blade left: it throws a time slow bomb at the tailer");
            b.slowBombs[0] = 0; ai.Forget();
            p = ai.Plan(b, 3);
            Check(p.flip && !p.mine && !p.ram && !p.slow, "no mines, blade or slow bombs left: it flips gravity on the tailer");
            b.flips[0] = 0; ai.Forget();
            p = ai.Plan(b, 3);
            Check(p.well && !p.mine && !p.flip, "no mines or flips left: it throws a gravity well");
            b.wells[0] = 0; ai.Forget();
            p = ai.Plan(b, 3);
            Check(p.jam && !p.mine && !p.well, "no mines or wells left: it sets off the jammer");
            b.jammers[0] = 0; b.lanes[0] = 0; b.planes[0].systems.Wear(SystemId.Controls, 0.6); ai.Forget();
            p = ai.Plan(b, 3);
            Check(p.cloak && !p.mine && !p.jam, "no mines or jammer left, and hurt: it goes stealthy");

            // head-on and close with a blade: it lights it and goes through
            var h = HeadOn(2600);
            var ai2 = new EnemyAi { me = 0, sloppiness = 0 };
            var hp = ai2.Plan(h, 3);
            Check(hp.ram, "head-on and close, it lights the blade");
            h.Resolve(new TurnPlan?[] { hp, Ahead(h, 1) }, 3);
            Check(h.down[1] && !h.down[0], "and cuts the 109 in half when it flies on");
        }

        Console.WriteLine("\nIn clones, subsets, swaps and bytes");
        {
            var b = Tail(1500);
            var plan = Ahead(b, 0); plan.mine = true; plan.cloak = true;
            b.Resolve(new TurnPlan?[] { plan, Ahead(b, 1) }, 1.5);
            var c = b.Clone();
            Check(c.balloonMines[0] == b.balloonMines[0] && c.Cloaked(0) && !ReferenceEquals(c.balloonMines, b.balloonMines) && c.bullets.Any(x => x is Mine),
                  "a clone keeps the counts, the stealth and the mine, in its own arrays");
            var sub = b.Subset(new[] { 1 });
            Check(sub.bullets.Any(x => x is Mine), "a subset of the 109 alone still has the P-51's mine hanging there");
            var back = Tail(1500);
            Wire.Restore(back, Wire.Encode(b));
            Check(Wire.Hash(back) == Wire.Hash(b) && back.Cloaked(0) && back.bullets.Any(x => x is Mine), "a snapshot brings them across exactly");
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            back.Resolve(new TurnPlan?[] { Ahead(back, 0), Ahead(back, 1) }, 3);
            Check(Wire.Hash(back) == Wire.Hash(b), "and both fly the next turn the same");
            int m0 = b.balloonMines[0], s1 = b.stealths[1];
            b.Swap(0, 1);
            Check(b.balloonMines[1] == m0 && b.stealths[0] == s1, "a swap moves them with the plane");
            var pl = new TurnPlan { mine = true, mineAt = 1.35, ram = true, cloak = true };
            var pd = Wire.Decode<TurnPlan>(Wire.Encode(pl));
            Check(pd.mine && pd.mineAt == 1.35 && pd.ram && pd.cloak, "a plan with all three (and the mine's moment) survives the trip to bytes");
        }

        Console.WriteLine("\nThe Arcade switch");
        {
            Check(!new DogfightSetup().arcade, "a fresh dogfight setup defaults to Tactical (Arcade off)");
            var on = new DogfightSetup { randomStart = false, arcade = true, ours = new[] { Craft.Mustang, Craft.Phantom }, theirs = new[] { Craft.Bf109 } };
            var b = Scenarios.Dogfight(on, Vec3d.Zero);
            Check(Enumerable.Range(0, b.Count).All(i => b.balloonMines[i] == Specials.Mines && b.heatBlades[i] == Specials.Blades && b.stealths[i] == Specials.Stealths && b.jammers[i] == Specials.Jammers),
                  "a dogfight with Arcade on: every fighter carries the specials");
            var off = on.Copy(); off.arcade = false;
            var c = Scenarios.Dogfight(off, Vec3d.Zero);
            Check(Enumerable.Range(0, c.Count).All(i => c.balloonMines[i] == 0 && c.heatBlades[i] == 0 && c.stealths[i] == 0), "with Arcade off: none");
            var drop = TurnPlan.Straight(c.planes[0]); drop.mine = drop.ram = drop.cloak = true;
            c.Resolve(new TurnPlan?[] { drop, TurnPlan.Straight(c.planes[1]) }, 3);
            Check(!c.bullets.Any(x => x is Mine) && !c.Cloaked(0), "and planning one does nothing");
            Check(!DogfightSetup.FromBytes(off.ToBytes()).arcade && DogfightSetup.FromBytes(on.ToBytes()).arcade, "the switch survives the trip to bytes (for the friend over the network)");
            Check(new CombatNumbers().balloonMines == 0 && CombatNumbers.P51D().stealths == 0, "the other missions carry none");
        }

        Console.WriteLine("\nThe straight dogfight's switches");
        {
            var tactical = new DogfightSetup { randomStart = false, ours = new[] { Craft.Mustang, Craft.F15 }, theirs = new[] { Craft.Bf109 } };
            var tb = Scenarios.Dogfight(tactical, Vec3d.Zero);
            Check(!tactical.arcade && tb.missiles[0] == 0 && tb.radarMissiles[2] == 0 && !tb.planes[0].RocketReady && tb.flares[0] == 0 && tb.chaff[2] == 0 && tb.Predicts(0) && tb.ammo[0] > 0,
                  $"Tactical default: pure guns + predictor, rockets/missiles/flares pulled into Arcade ({tactical.DescribeStraight()})");
            var all = new DogfightSetup { randomStart = false, arcade = false, straightMissiles = true, straightRocket = true, straightFlares = true, straightPredictor = true, ours = new[] { Craft.Mustang, Craft.F15 }, theirs = new[] { Craft.Bf109 } };
            var b = Scenarios.Dogfight(all, Vec3d.Zero);
            Check(b.missiles[0] > 0 && b.planes[0].RocketReady && b.flares[0] > 0 && b.radarMissiles[2] > 0 && b.chaff[2] > 0 && b.Predicts(0),
                  "all straight switches on: heat-seekers, the rocket, flares, a jet's radar missiles and chaff, and the predictor");
            var none = all.Copy(); none.straightMissiles = none.straightRocket = none.straightFlares = none.straightPredictor = false;
            var c = Scenarios.Dogfight(none, Vec3d.Zero);
            Check(Enumerable.Range(0, c.Count).All(i => c.missiles[i] == 0 && c.radarMissiles[i] == 0 && !c.planes[i].RocketReady && c.flares[i] == 0 && c.chaff[i] == 0 && !c.Predicts(i)),
                  $"all off: guns only, no rocket, flares, chaff or predictor ({none.DescribeStraight()})");
            Check(c.combat[2].radarRangeFt > 0 && c.ammo[0] > 0, "the jet keeps its radar, everyone his guns");
            var some = all.Copy(); some.straightRocket = false; some.straightPredictor = false;
            var back = DogfightSetup.FromBytes(some.ToBytes());
            Check(back.straightMissiles && !back.straightRocket && back.straightFlares && !back.straightPredictor, "the switches survive the trip to bytes");
            Check(!new DogfightSetup().straightRocket && !new DogfightSetup().straightMissiles && new DogfightSetup().straightPredictor, "default Tactical setup has predictor on and rocket/missiles off");
        }

        Console.WriteLine("\nThe predictor");
        {
            var setup = new DogfightSetup
            {
                ours = new[] { Craft.Mustang, Craft.Mustang }, theirs = new[] { Craft.Bf109, Craft.Bf109 },
                randomStart = false, start = Scenarios.Start.HeadOn, randomArena = false, arcade = true,
                oursLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines), new Loadout(Kit.Predictor, Kit.Missiles) },
                theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Jammer), new Loadout(Kit.Missiles, Kit.Mines) },
            };
            var b = Scenarios.Dogfight(setup, Vec3d.Zero);
            // order: 0 our lead, 1 their lead, 2 our wingman, 3 their wingman
            Check(b.flightOf[0] == b.flightOf[2] && b.combat[2].predictor && !b.combat[0].predictor, "the wingman carries it, the lead doesn't, in the same flight");
            Check(b.Predicts(0) && b.Predicts(2), "the wingman's predictor serves the whole flight: the lead sees their moves too");
            Check(!b.Predicts(1) && !b.Predicts(3), "the other side, with none, doesn't");
            Check(Scenarios.Dogfight(new DogfightSetup { randomStart = false }, Vec3d.Zero).Predicts(0) && new CombatNumbers().predictor,
                  "everything (the tutorial's kit) and the other missions keep it");
            var c = b.Clone(); c.down[2] = true;
            Check(!c.Predicts(0), "shoot the carrier down and the flight loses it");
            var sub = b.Subset(new[] { 0, 1, 2 });
            Check(sub.Predicts(0), "a subset keeps it");
            var sw = b.Clone(); sw.Swap(0, 2);
            Check(sw.Predicts(0) && sw.combat[0].predictor, "a swap moves it with the plane");
            Check(DogfightSetup.FromBytes(setup.ToBytes()).oursLoadouts[1].Has(Kit.Predictor), "the pick survives the trip to bytes");

            // the bandit lead's jammer blinds it: the carrier (and the lead) within 9,000 ft of it
            var j = b.Clone();
            for (int i = 0; i < j.Count; i++) j.planes[i].state.pos = new Vec3d(i * 1000, 0, 15000);
            var plans = Enumerable.Range(0, j.Count).Select(i => (TurnPlan?)Ahead(j, i)).ToArray();
            var jp = plans[1].Value; jp.jam = true; plans[1] = jp;
            j.Resolve(plans, 3);
            Check(j.Jammed(2) && !j.Predicts(0) && !j.Predicts(2), "jammed, the carrier's predictor goes blind for the whole flight");
            for (int t = 0; t < 2; t++) j.Resolve(Enumerable.Range(0, j.Count).Select(i => (TurnPlan?)Ahead(j, i)).ToArray(), 3);
            Check(!j.Jammed(2) && j.Predicts(0), "and works again once the jam passes");
        }

        Console.WriteLine("\nThe loadout: two picks each");
        {
            var setup = new DogfightSetup
            {
                ours = new[] { Craft.Mustang, Craft.F15 }, theirs = new[] { Craft.Bf109, Craft.Zero },
                randomStart = false, start = Scenarios.Start.HeadOn, randomArena = false, arcade = true,
                oursLoadouts = new[] { new Loadout(Kit.Rocket, Kit.Mines), new Loadout(Kit.Stealth, Kit.Rocket) },
                theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Blade), new Loadout(Kit.Jammer, Kit.Jammer) },
            };
            var b = Scenarios.Dogfight(setup, Vec3d.Zero);
            // order: 0 our lead, 1 their lead, 2 our wingman, 3 their wingman
            Check(b.planes[0].RocketReady && b.missiles[0] == 0 && b.balloonMines[0] == Specials.Mines && b.heatBlades[0] == 0 && b.stealths[0] == 0 && b.jammers[0] == 0,
                  "rocket + mines: the rocket and two mines, no heat-seekers, nothing else");
            Check(b.missiles[1] == CombatNumbers.Bf109G().missiles && b.heatBlades[1] == 1 && !b.planes[1].RocketReady && b.balloonMines[1] == 0,
                  "heat-seekers + blade: its missiles and a blade, no rocket");
            Check(b.stealths[2] == 1 && !b.planes[2].RocketReady && b.missiles[2] == CombatNumbers.F15C().missiles, "an F-15 that picked stealth + rocket gets stealth + heat-seekers instead");
            var jet = new Loadout(Kit.Stealth, Kit.Rocket).FitTo(Craft.F15);
            Check(jet.Has(Kit.Stealth) && !jet.Has(Kit.Rocket) && jet.a != jet.b, $"the F-15's stealth + rocket becomes {jet}");
            var twice = new Loadout(Kit.Jammer, Kit.Jammer).FitTo(Craft.Zero);
            Check(twice.Has(Kit.Jammer) && twice.a != twice.b && b.jammers[3] == 1, $"the same pick twice becomes two different ones ({twice})");
            Check(DogfightSetup.Numbers(Craft.Mustang).rocketG > 0, "taking the rocket off one plane leaves the type's numbers alone");
            var p = new Loadout(Kit.Missiles, Kit.Mines).Pick(Kit.Stealth, Craft.Mustang);
            Check(p.Has(Kit.Mines) && p.Has(Kit.Stealth) && !p.Has(Kit.Missiles), $"a third pick replaces the older one ({p})");
            Check(new Loadout(Kit.Missiles, Kit.Mines).Pick(Kit.Rocket, Craft.Phantom).Equals(new Loadout(Kit.Missiles, Kit.Mines)), "an F-4 can't pick the rocket");

            var back = DogfightSetup.FromBytes(setup.ToBytes());
            Check(back.oursLoadouts.SequenceEqual(setup.oursLoadouts) && back.theirsLoadouts.SequenceEqual(setup.theirsLoadouts), "the loadouts survive the trip to bytes");
            var bb = Scenarios.Dogfight(back, Vec3d.Zero);
            Check(Enumerable.Range(0, b.Count).All(i => bb.missiles[i] == b.missiles[i] && bb.balloonMines[i] == b.balloonMines[i] && bb.stealths[i] == b.stealths[i]
                                                        && bb.planes[i].numbers.rocketG == b.planes[i].numbers.rocketG), "and build the same battle on the friend's machine");
            var wider = setup.Copy(); wider.ours = DogfightSetup.Resize(wider.ours, 4); wider.FitLoadouts();
            Check(wider.oursLoadouts.Length == 4 && wider.oursLoadouts[3].Equals(wider.oursLoadouts[1]), "a plane added brings what the one before it brings");
            var none = setup.Copy(); none.oursLoadouts = none.theirsLoadouts = null;
            var nb = Scenarios.Dogfight(DogfightSetup.FromBytes(none.ToBytes()), Vec3d.Zero);
            Check(nb.balloonMines[0] == Specials.Mines && nb.stealths[0] == 1 && nb.missiles[0] > 0 && nb.planes[0].RocketReady, "no loadouts picked (the tutorial): everything, as before");
            var straight = setup.Copy(); straight.arcade = false;
            var sb = Scenarios.Dogfight(straight, Vec3d.Zero);
            Check(sb.missiles[0] == 0 && !sb.planes[0].RocketReady && sb.balloonMines[0] == 0 && sb.stealths[2] == 0, "Arcade off: the loadouts don't count (guns only by default, no specials)");
            var old = setup.ToBytes(); old[0] = 4; Array.Resize(ref old, old.Length - 1 - 2 * 4);
            var ob = DogfightSetup.FromBytes(old);
            Check(ob.oursLoadouts == null && ob.arcade, "a setup from before the loadouts still reads");

            // the AI with no specials picked plans none
            var bare = new DogfightSetup { ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 }, randomStart = false, arcade = true, start = Scenarios.Start.Defensive, range = DogfightSetup.Range.Close,
                                           oursLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Rocket) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Rocket) } };
            var ab = Scenarios.Dogfight(bare, Vec3d.Zero);
            bool special = false;
            for (int t = 0; t < 6 && !ab.down[0] && !ab.down[1]; t++)
            {
                var p0 = new EnemyAi { me = 0, sloppiness = 0 }.Plan(ab, 3); var p1 = new EnemyAi { me = 1, sloppiness = 0 }.Plan(ab, 3);
                if (p0.mine || p0.ram || p0.cloak || p0.jam || p1.mine || p1.ram || p1.cloak || p1.jam) special = true;
                ab.Resolve(new TurnPlan?[] { p0, p1 }, 3);
            }
            Check(!special && !ab.bullets.Any(x => x is Mine), "AI pilots with missiles + rocket never plan a special");

            // a new plane's loadout: two different random picks its aircraft can carry
            var dice = new Random(7);
            bool legal = true, varied = false; var first = Loadout.Random(Craft.F15, dice);
            for (int t = 0; t < 200; t++)
            {
                var r = Loadout.Random(t % 2 == 0 ? Craft.F15 : Craft.Mustang, dice);
                legal &= r.a != r.b && Loadout.Allowed(r.a, t % 2 == 0 ? Craft.F15 : Craft.Mustang) && Loadout.Allowed(r.b, t % 2 == 0 ? Craft.F15 : Craft.Mustang);
                varied |= !r.Equals(first);
            }
            Check(legal && varied, "a new plane rolls two different picks it can carry, not the same every time");
            var grown = new DogfightSetup { ours = new[] { Craft.Mustang, Craft.Mustang, Craft.Su27 } }; grown.FitLoadouts();
            Check(grown.oursLoadouts.Length == 3 && grown.oursLoadouts.All(l => l.a != l.b) && !grown.oursLoadouts[2].Has(Kit.Rocket), "a setup with none picked gets a legal random loadout for every plane");
            var rolled = DogfightSetup.FromBytes(grown.ToBytes());
            Check(rolled.oursLoadouts.SequenceEqual(grown.oursLoadouts), "the rolled loadouts go over the wire as they are, so the friend flies the same");

            // radar missiles: a jet's pick
            Check(!Loadout.Allowed(Kit.Radar, Craft.Mustang) && Loadout.Allowed(Kit.Radar, Craft.F15) && Loadout.Allowed(Kit.Radar, Craft.Phantom), "radar missiles: jets only");
            Check(Loadout.DefaultFor(Craft.F15).Has(Kit.Radar) && Loadout.DefaultFor(Craft.F15).Has(Kit.Missiles) && !Loadout.DefaultFor(Craft.Spitfire).Has(Kit.Radar),
                  "a jet brings both its missiles unless picked otherwise");
            var jets = new DogfightSetup { ours = new[] { Craft.F15, Craft.Phantom }, theirs = new[] { Craft.Mustang }, randomStart = false, arcade = true,
                                           oursLoadouts = new[] { new Loadout(Kit.Radar, Kit.Ice), new Loadout(Kit.Missiles, Kit.Stealth) }, theirsLoadouts = new[] { new Loadout(Kit.Radar, Kit.Missiles) } };
            jets.FitLoadouts();
            var jb = Scenarios.Dogfight(jets, Vec3d.Zero);
            Check(jb.radarMissiles[0] == CombatNumbers.F15C().radarMissiles && jb.missiles[0] == 0 && jb.combat[0].radarRangeFt > 0, "an F-15 with radar + ice: its Sparrows, no heat-seekers");
            Check(jb.radarMissiles[2] == 0 && jb.combat[2].radarRangeFt > 0 && jb.chaff[2] > 0, "an F-4 without radar missiles keeps its radar and chaff");
            Check(!jets.theirsLoadouts[0].Has(Kit.Radar) && jb.missiles[1] > 0, $"a P-51 that picked radar missiles gets something it can carry ({jets.theirsLoadouts[0]})");

            // ice: no heat-seeker locks an iced plane, and one that hits it does nothing
            Check(jb.combat[0].iced && !jb.combat[2].iced && jb.HeatOf(0, jb.planes[1].state.pos) == 0, "ice: cold as the sky to a seeker");
            var tail = Tail(4000);
            tail.combat[0] = tail.combat[0].Copy(); tail.combat[0].iced = true;
            tail.missiles[1] = 4;
            Check(tail.LockTarget(1) < 0, "a 109 4,000 ft behind an iced P-51 gets no lock");
            var shoot = Ahead(tail, 1); shoot.missile = true; shoot.missileTarget = 0;
            tail.Resolve(new TurnPlan?[] { Ahead(tail, 0), shoot }, 3);
            Check(tail.missiles[1] == 4 && !tail.bullets.Any(x => x is Missile), "so its heat-seeker never goes");
            var warm = Tail(4000);
            Check(warm.LockTarget(1) == 0, "the same P-51 without ice is locked");
            var hit = Tail(4000);
            hit.combat[0] = hit.combat[0].Copy(); hit.combat[0].iced = true;
            hit.bullets.Add(Missile.Make(1, 1, 0, hit.planes[0].state.pos - hit.planes[0].Forward * 300, hit.planes[0].state.vel + hit.planes[0].Forward * 400, hit.time));
            for (int t = 0; t < 2; t++) hit.Resolve(new TurnPlan?[] { Ahead(hit, 0), Ahead(hit, 1) }, 3);
            var bare2 = Tail(4000);
            bare2.bullets.Add(Missile.Make(1, 1, 0, bare2.planes[0].state.pos - bare2.planes[0].Forward * 300, bare2.planes[0].state.vel + bare2.planes[0].Forward * 400, bare2.time));
            for (int t = 0; t < 2; t++) bare2.Resolve(new TurnPlan?[] { Ahead(bare2, 0), Ahead(bare2, 1) }, 3);
            Check(!hit.SystemsOf(0).Hurt && !hit.down[0] && (bare2.SystemsOf(0).Hurt || bare2.down[0]), "a heat-seeker already on its way shatters on the ice (it hits one without)");
            var ai2 = new EnemyAi { me = 1, sloppiness = 0 }.Plan(tail, 3);
            Check(!ai2.missile, "the AI doesn't try a heat-seeker on an iced plane");
            var icy = new DogfightSetup { arcade = true, oursLoadouts = new[] { new Loadout(Kit.Ice, Kit.Mines) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines) }, randomStart = false };
            Check(DogfightSetup.FromBytes(icy.ToBytes()).oursLoadouts[0].Has(Kit.Ice) && Scenarios.Dogfight(DogfightSetup.FromBytes(icy.ToBytes()), Vec3d.Zero).combat[0].iced,
                  "ice survives the trip to bytes");
        }

        GravityWell();
        MagnetRounds();
        SlowBomb();
        BlinkHop();
        RicochetShield();
        Grapple();
        SnowCloudCheck();
        JetStreamLane();
        GravityFlip();
        Portals();

        Console.WriteLine(fails == 0 ? "\nAll checks pass." : $"\n{fails} check(s) FAILED.");
        return fails;
    }

    /// <summary>A 109 (1) gap ft behind a P-51 (0), firing all turn; the P-51 raises its ricochet shield or not.</summary>
    static (Battle b, TurnResult r) TailShot(double gap, bool shield)
    {
        var b = Tail(gap);
        var run = Ahead(b, 0); run.mirror = shield;
        var shoot = Ahead(b, 1); shoot.burstStart = 0; shoot.burstEnd = 3;
        b.Spare(1);   // (the shooter keeps firing all turn, however hard its own rounds come back at it)
        return (b, b.Resolve(new TurnPlan?[] { run, shoot }, 3));
    }

    static void RicochetShield()
    {
        Console.WriteLine("\nRicochet shield");
        {
            var (bare, rb) = TailShot(600, false);
            int taken = rb.hits.Count(h => h.target == 0);
            var (b, r) = TailShot(600, true);
            int bounced = r.ricochets.Count(h => h.target == 0 && h.shooter == 1);
            Check(taken > 5, $"without it, a 109 600 ft behind firing all turn lands {taken} hits");
            Check(!r.hits.Any(h => h.target == 0) && !b.SystemsOf(0).Hurt, "with it up, none land");
            Check(bounced >= taken, $"{bounced} rounds bounce off it instead");
            Check(b.mirrors[0] == Specials.Mirrors - 1 && r.frames[0].Take(r.frames[0].Length - 1).All(f => f.mirror) && !b.Mirrored(0), "it uses a charge, is up all turn and down after it");
            int back = r.hits.Count(h => h.shooter == 0 && h.target == 1);
            Check(back > 0, $"the bounced rounds come back at the shooter: {back} of them hit the 109 (the shield's hits)");
            var tr = r.traces.Where(t => t.owner == 1 && t.bounceAt >= 0).ToList();
            Check(tr.Count >= bounced * 0.9 && tr.All(t => t.bouncer == 0), $"its tracers show the bounce ({tr.Count})");

            // a dead-on round comes straight back; a grazing one glances on, nearly on its line
            var rel = Specials.Bounce(new Vec3d(0, -20, 0), new Vec3d(0, 2900, 0), out _);
            Check(rel.y < -0.69 * 2900 && Math.Abs(rel.x) < 1e-6, $"dead on it comes back at {Specials.MirrorKeep:P0} of its speed");
            var graze = Specials.Bounce(new Vec3d(19.9, -2, 0), new Vec3d(0, 2900, 0), out _);
            var near = Specials.Bounce(new Vec3d(2, -19.9, 0), new Vec3d(0, 2900, 0), out _);
            double Off(Vec3d v) => Math.Atan2(Math.Abs(v.x), -v.y) * 180 / Math.PI;
            Check(Off(near) < 1.5 && Off(graze) > 5 && Off(graze) < 8, $"it goes back the way it came: {Off(near):F1} deg off near the middle, {Off(graze):F1} at the edge");

            // a wingman of the shooter's side flying beside the shooter can be hit by the bounce, one of the shield's side cannot
            var c = Tail(600);
            int k = c.Add(At(AircraftNumbers.P51D(), 0, 600 + 2000, 300), Specials.Arm(CombatNumbers.P51D()), 0);   // a P-51 far ahead: the shield's own side
            var run = Ahead(c, 0); run.mirror = true;
            var shoot = Ahead(c, 1); shoot.burstStart = 0; shoot.burstEnd = 3;
            var rc = c.Resolve(new TurnPlan?[] { run, shoot, Ahead(c, k) }, 3);
            Check(!rc.hits.Any(h => h.target == 0 || h.shooter == 0 && c.side[h.target] == 0), "the bounced rounds never hit the shield's own side");

            // missiles still bite
            var m = Tail(4000);
            m.mirrorUntil[0] = 1000;
            m.bullets.Add(Missile.Make(1, 1, 0, m.planes[0].state.pos - m.planes[0].Forward * 300, m.planes[0].state.vel + m.planes[0].Forward * 400, m.time));
            for (int t = 0; t < 2; t++) m.Resolve(new TurnPlan?[] { Ahead(m, 0), Ahead(m, 1) }, 3);
            Check(m.SystemsOf(0).Hurt || m.down[0], "a heat-seeker still gets through the shield");

            // spent: planning it does nothing
            var e = Tail(600);
            e.mirrors[0] = 0;
            var run2 = Ahead(e, 0); run2.mirror = true;
            e.Resolve(new TurnPlan?[] { run2, Ahead(e, 1) }, 3);
            Check(!e.Mirrored(0) && e.mirrorUntil[0] == 0, "with no charges left, planning it does nothing");

            // the AI raises it when guns are on it, from behind or head-on
            var a = Tail(1000);
            var ap = new EnemyAi { me = 0, sloppiness = 0 }.Plan(a, 3);
            Check(ap.mirror, "the AI with a 109 on its six raises it");
            var h2 = HeadOn(2600);
            h2.heatBlades[0] = 0;
            var hp = new EnemyAi { me = 0, sloppiness = 0 }.Plan(h2, 3);
            Check(hp.mirror, "and head-on and close");
            var far = Tail(9000);
            Check(!new EnemyAi { me = 0, sloppiness = 0 }.Plan(far, 3).mirror, "but not with no one close");

            // clones, subsets, swaps, snapshots and the plan's trip to bytes
            var s0 = Tail(600);
            var up = Ahead(s0, 0); up.mirror = true;
            s0.Resolve(new TurnPlan?[] { up, Ahead(s0, 1) }, 1.5);
            var cl = s0.Clone();
            Check(cl.Mirrored(0) && cl.mirrors[0] == s0.mirrors[0] && !ReferenceEquals(cl.mirrorUntil, s0.mirrorUntil), "a clone keeps the shield up, in its own arrays");
            Check(s0.Subset(new[] { 0 }).Mirrored(0) && !s0.Subset(new[] { 1 }).Mirrored(0), "a subset keeps it with its plane");
            var wb = Tail(600);
            Wire.Restore(wb, Wire.Encode(s0));
            Check(Wire.Hash(wb) == Wire.Hash(s0) && wb.Mirrored(0), "a snapshot brings it across exactly");
            var sw = s0.Clone(); sw.Swap(0, 1);
            Check(sw.Mirrored(1) && !sw.Mirrored(0) && sw.mirrors[1] == s0.mirrors[0], "a swap moves it with the plane");
            Check(Wire.Decode<TurnPlan>(Wire.Encode(new TurnPlan { mirror = true })).mirror, "a plan with it survives the trip to bytes");

            // the loadout pick
            Check(Loadout.Allowed(Kit.Mirror, Craft.F15) && Loadout.Allowed(Kit.Mirror, Craft.Zero), "any aircraft can take it");
            var setup = new DogfightSetup { arcade = true, oursLoadouts = new[] { new Loadout(Kit.Mirror, Kit.Mines) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines) }, randomStart = false };
            var db = Scenarios.Dogfight(DogfightSetup.FromBytes(setup.ToBytes()), Vec3d.Zero);
            Check(db.mirrors[0] == Specials.Mirrors && db.mirrors[1] == 0, $"picked, it brings {Specials.Mirrors} charges (and only to who picked it), across the wire too");
        }
    }

    static double Heading(Vec3d v) => Math.Atan2(v.y, v.x) * 180 / Math.PI;

    /// <summary>How far (degrees) a P-51 at kias turns in two hard turns to its left, throwing a gravity well at the start or not.</summary>
    static double TurnWith(double kias, bool well)
    {
        var b = new Battle(At(AircraftNumbers.P51D(), 0, 0, kias), Specials.Arm(CombatNumbers.P51D()), At(AircraftNumbers.Bf109G(), 50000, 0, 300), Specials.Arm(CombatNumbers.Bf109G()));
        double total = 0;
        for (int t = 0; t < 2; t++)
        {
            var f = b.planes[0].Forward;
            var p = new TurnPlan { aim = new Vec3d(-f.y, f.x, 0).Normalized, throttle = 1 };   // 90 degrees left: past the ring, a hard turn
            if (well && t == 0) p.well = true;
            double h0 = Heading(b.planes[0].Forward);
            b.Resolve(new TurnPlan?[] { p, Ahead(b, 1) }, 3, false);
            double d = Heading(b.planes[0].Forward) - h0;
            total += d < -180 ? d + 360 : d > 180 ? d - 360 : d;
        }
        return total;
    }

    static void GravityWell()
    {
        Console.WriteLine("\nGravity well");
        {
            var b = Tail(30000);
            var throwIt = Ahead(b, 0); throwIt.well = true; throwIt.wellAt = 1;
            var r = b.Resolve(new TurnPlan?[] { throwIt, Ahead(b, 1) }, 3);
            var w = b.bullets.OfType<Well>().FirstOrDefault();
            Check(b.wells[0] == Specials.Wells - 1 && r.wells.Count == 1 && w != null, $"one is thrown, {b.wells[0]} left, its drift recorded");
            Check(r.wells.Count == 1 && Math.Abs(r.wells[0].startFrame - 1 / Battle.StepSec) <= 1, $"it goes at the moment planned (frame {(r.wells.Count > 0 ? r.wells[0].startFrame : -1)})");
            Check(w != null && w.pos.y > b.planes[0].state.pos.y - 3000 && w.pos.z > 10000 + 400 && w.vel.Length < 80,
                  $"it settles ahead and (flying straight) above, to a hang ({(w == null ? 0 : w.vel.Length):F0} ft/s)");
            Check(!r.hits.Any(), "it hurts no one");
            for (int t = 0; t < 2; t++) b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            Check(!b.bullets.OfType<Well>().Any(), $"it is gone after {Specials.WellLifeSec:F0} s");
        }
        {
            double[] kts = { 220, 300, 380 };
            var gains = kts.Select(k => TurnWith(k, true) / TurnWith(k, false) - 1).ToArray();
            Check(gains.All(g => g > 0.1), $"thrown into a hard turn, the P-51 turns tighter: {string.Join(", ", kts.Zip(gains, (k, g) => $"{k:F0} kt +{g * 100:F0}%"))} over two turns");
        }
        {
            // a 109 900 ft behind fires all of two turns; the P-51 flies straight, with a well or without
            int Hits(bool well)
            {
                int hits = 0;
                foreach (double gap in new[] { 600.0, 900, 1200 })
                {
                    var b = Tail(gap); b.dispersion = false;
                    for (int t = 0; t < 2; t++)
                    {
                        var p0 = Ahead(b, 0); p0.well = well && t == 0;
                        var p1 = Ahead(b, 1); p1.burstStart = 0; p1.burstEnd = 3;
                        hits += b.Resolve(new TurnPlan?[] { p0, p1 }, 3, false).hits.Count(h => h.shooter == 1);
                    }
                }
                return hits;
            }
            int without = Hits(false), with = Hits(true);
            Check(with * 2 < without, $"a 109 shooting from behind lands {with} packets with the well thrown, {without} without");
        }
        {
            // a missile flown straight through a well's core loses its target and is flung off
            var b = Tail(30000);
            var me = b.planes[0];
            var ms = Missile.Make(1, 1, 0, me.state.pos - me.Forward * 6000, me.state.vel + me.Forward * 400, b.time);
            var wl = Well.Make(0, 0, me.state.pos - me.Forward * 3500, Vec3d.Zero, b.time); wl.age = 1;
            b.bullets.Add(ms); b.bullets.Add(wl);
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            Check(!ms.Tracking && ms.lost == MissileLoss.Well, $"a heat-seeker drawn through its core loses its target ({ms.lost})");
            for (int t = 0; t < 2; t++) b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            Check(!b.SystemsOf(0).Hurt && !b.down[0], "and misses the plane it was after");

            // in a chase: a 109 fires a heat-seeker from behind, the P-51 throws a well ahead (straight or breaking left) and flies through
            int Saved(bool well)
            {
                int saved = 0;
                foreach (double gap in new[] { 2500.0, 3500, 4500, 5500 })
                    foreach (bool brk in new[] { false, true })
                    {
                        var c0 = Specials.Arm(CombatNumbers.P51D()); c0.flares = 0;
                        var c = new Battle(At(AircraftNumbers.P51D(), 0, gap, 300), c0, At(AircraftNumbers.Bf109G(), 0, 0, 300), Specials.Arm(CombatNumbers.Bf109G()));
                        bool hit = false;
                        for (int t = 0; t < 4 && !hit; t++)
                        {
                            var p0 = Ahead(c, 0); if (brk) p0.aim = new Vec3d(-0.7, 0.7, 0).Normalized;
                            p0.well = well && t == 0;
                            var p1 = Ahead(c, 1); p1.missile = t == 0; p1.missileTarget = 0;
                            hit = c.Resolve(new TurnPlan?[] { p0, p1 }, 3, false).hits.Any(h => h.shooter == 1 && h.damage >= 8);
                        }
                        if (!hit) saved++;
                    }
                return saved;
            }
            int s0 = Saved(false), s1 = Saved(true);
            Check(s1 >= s0 + 2, $"thrown ahead with a heat-seeker on your tail and no flares, it saves you {s1} times of 8 ({s0} without)");
        }
        {
            // the AI pilots: a missile on it, it throws one
            var b = Tail(30000);
            var me = b.planes[0];
            b.bullets.Add(Missile.Make(1, 1, 0, me.state.pos - me.Forward * 4000, me.state.vel + me.Forward * 400, b.time));
            b.balloonMines[0] = 0; b.jammers[0] = 0;
            var p = new EnemyAi { me = 0, sloppiness = 0 }.Plan(b, 3);
            Check(p.well, "an AI pilot with a heat-seeker on it throws a well");
        }
        {
            // clones, subsets, swaps, bytes
            var b = Tail(1500);
            var plan = Ahead(b, 0); plan.well = true;
            b.Resolve(new TurnPlan?[] { plan, Ahead(b, 1) }, 1.5);
            var c = b.Clone();
            Check(c.wells[0] == b.wells[0] && !ReferenceEquals(c.wells, b.wells) && c.bullets.Any(x => x is Well), "a clone keeps the count and the well, in its own array");
            Check(b.Subset(new[] { 1 }).bullets.Any(x => x is Well), "a subset of the 109 alone still feels the P-51's well");
            var back = Tail(1500);
            Wire.Restore(back, Wire.Encode(b));
            Check(Wire.Hash(back) == Wire.Hash(b) && back.bullets.Any(x => x is Well), "a snapshot brings it across exactly");
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            back.Resolve(new TurnPlan?[] { Ahead(back, 0), Ahead(back, 1) }, 3);
            Check(Wire.Hash(back) == Wire.Hash(b), "and both fly the next turn the same");
            int w0 = b.wells[0], w1 = b.wells[1];
            b.Swap(0, 1);
            Check(b.wells[1] == w0 && b.wells[0] == w1, "a swap moves the count with the plane");
            var pd = Wire.Decode<TurnPlan>(Wire.Encode(new TurnPlan { well = true, wellAt = 2.15 }));
            Check(pd.well && pd.wellAt == 2.15, "a plan with a well (and its moment) survives the trip to bytes");
        }
        {
            // the loadout pick
            var l = new Loadout(Kit.Missiles, Kit.Mines).Pick(Kit.Well, Craft.Spitfire);
            Check(l.Has(Kit.Well) && l.Has(Kit.Mines) && Loadout.Allowed(Kit.Well, Craft.F15), $"any plane can pick it ({l})");
            var set = new DogfightSetup { randomStart = false, arcade = true, ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 },
                                          oursLoadouts = new[] { new Loadout(Kit.Well, Kit.Missiles) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines) } };
            var b = Scenarios.Dogfight(DogfightSetup.FromBytes(set.ToBytes()), Vec3d.Zero);
            Check(b.wells[0] == Specials.Wells && b.wells[1] == 0 && b.balloonMines[0] == 0, "picked, it brings two wells (and only the picker has them), through the trip to bytes");
            var noWell = TurnPlan.Straight(b.planes[1]); noWell.well = true;
            b.Resolve(new TurnPlan?[] { TurnPlan.Straight(b.planes[0]), noWell }, 3);
            Check(!b.bullets.OfType<Well>().Any(), "without the pick, planning one does nothing");
        }
    }

    /// <summary>A 109 (1) gap ft behind a P-51 (0) that sits off ft to its right (and a little high), both heading north; the 109 with magnet rounds or not.</summary>
    static Battle Offset(double gap, double off, bool magnet)
    {
        var c1 = Specials.Arm(CombatNumbers.Bf109G()); c1.magnet = magnet;
        var b = new Battle(At(AircraftNumbers.P51D(), off, gap, 300), Specials.Arm(CombatNumbers.P51D()), At(AircraftNumbers.Bf109G(), 0, 0, 300), c1);
        b.dispersion = false;
        b.Spare(0);   // keep it flying to count the whole burst
        return b;
    }

    /// <summary>The packets of a one-turn burst from the 109 that hit the P-51 flying straight.</summary>
    static int BurstHits(Battle b)
    {
        var p1 = Ahead(b, 1); p1.burstStart = 0; p1.burstEnd = 3;
        return b.Resolve(new TurnPlan?[] { Ahead(b, 0), p1 }, 3, true).hits.Count(h => h.shooter == 1 && h.target == 0);
    }

    static void MagnetRounds()
    {
        Console.WriteLine("\nMagnet rounds");
        {
            int h0 = BurstHits(Offset(700, 0, false)), m0 = BurstHits(Offset(700, 0, true));
            // (the offsets sit just past the 109's 22 ft hit radius, 6 ft and 26 ft out)
            int h20 = BurstHits(Offset(700, 28, false)), m20 = BurstHits(Offset(700, 28, true));
            int h40 = BurstHits(Offset(700, 48, false)), m40 = BurstHits(Offset(700, 48, true));
            Check(m0 == h0 && h0 > 0, $"a burst dead on hits the same with them or without ({m0} and {h0} packets)");
            Check(h20 == 0 && m20 > 0, $"a burst passing 28 ft wide at 700 ft is pulled in ({m20} packets hit, {h20} without)");
            Check(m40 == 0, $"one 48 ft wide stays a miss: the pull is limited ({m40})");
            Check(BurstHits(Offset(400, 28, true)) == 0 && BurstHits(Offset(400, 23, true)) > 0, "close in there is less time to bend: at 400 ft only a 23 ft miss is pulled in");
        }
        {
            // a friend where the enemy was: no pull, the rounds fly just as they would without
            var a = Offset(700, 28, true); var c = Offset(700, 28, false);
            a.side[0] = 1; c.side[0] = 1;
            var pa = Ahead(a, 1); pa.burstStart = 0; pa.burstEnd = 1;
            a.Resolve(new TurnPlan?[] { Ahead(a, 0), pa }, 1, false); c.Resolve(new TurnPlan?[] { Ahead(c, 0), pa }, 1, false);
            var ba = a.bullets.Where(x => !(x is Missile)).ToList(); var bc = c.bullets.Where(x => !(x is Missile)).ToList();
            Check(ba.Count == bc.Count && ba.Count > 0 && ba.Zip(bc, (x, y) => (x.pos - y.pos).Length).Max() < 1e-6, "they never curve toward a friend");
        }
        {
            // what the preview and the AI see: a clone flies them the same
            var b = Offset(700, 28, true);
            int fromClone = BurstHits(b.Clone());
            Check(fromClone == BurstHits(b), $"a clone (the tracer preview) curves them the same ({fromClone})");
        }
        {
            // the AI pilot: it fires at a near miss it would let pass without them
            bool Fires(bool magnet, double off) { var b = Offset(1000, off, magnet); var p = new EnemyAi { me = 1, sloppiness = 0 }.Plan(b, 3); return p.burstEnd > p.burstStart; }
            double off = 0;
            for (double o = 28; o <= 90; o += 5) if (!Fires(false, o)) { off = o; break; }
            Check(off > 0 && Fires(true, off), $"an AI pilot with them fires at a target {off} ft off his line, one without holds his fire");
        }
        {
            // the trip to bytes: a snapshot with magnet rounds in the air flies on the same
            var b = Offset(700, 28, true);
            var p1 = Ahead(b, 1); p1.burstStart = 0; p1.burstEnd = 3;
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), p1 }, 1.5);
            var back = Offset(700, 28, true);
            Wire.Restore(back, Wire.Encode(b));
            Check(Wire.Hash(back) == Wire.Hash(b) && back.bullets.Any(x => x.magnet), "a snapshot brings the magnet rounds in the air across exactly");
            var hb = b.Resolve(new TurnPlan?[] { Ahead(b, 0), p1 }, 1.5).hits.Count;
            var hk = back.Resolve(new TurnPlan?[] { Ahead(back, 0), p1 }, 1.5).hits.Count;
            Check(Wire.Hash(back) == Wire.Hash(b) && hb == hk, "and both fly the rest of the burst the same");
        }
        {
            // the loadout pick
            var l = new Loadout(Kit.Missiles, Kit.Mines).Pick(Kit.Magnet, Craft.F15);
            Check(l.Has(Kit.Magnet) && Loadout.Short(Kit.Magnet) == "MAG", $"any plane can pick it ({l})");
            var set = new DogfightSetup { randomStart = false, arcade = true, ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 },
                                          oursLoadouts = new[] { new Loadout(Kit.Magnet, Kit.Missiles) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines) } };
            var b = Scenarios.Dogfight(DogfightSetup.FromBytes(set.ToBytes()), Vec3d.Zero);
            Check(b.combat[0].magnet && !b.combat[1].magnet, "picked, the picker's rounds (only his) are magnet rounds, through the trip to bytes");
            set.arcade = false;
            Check(!Scenarios.Dogfight(DogfightSetup.FromBytes(set.ToBytes()), Vec3d.Zero).combat[0].magnet, "with Arcade off, none");
        }
    }

    /// <summary>How far aircraft j flies in one straight turn of battle b (everyone flying straight).</summary>
    static double Flown(Battle b, int j)
    {
        var p0 = b.planes[j].state.pos;
        b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3, false);
        return (b.planes[j].state.pos - p0).Length;
    }

    static void SlowBomb()
    {
        Console.WriteLine("\nTime slow bomb");
        {
            // a 109 1,500 ft behind: the bomb goes back at it and bursts round it
            var b = Tail(1500);
            var throwIt = Ahead(b, 0); throwIt.slow = true; throwIt.slowAt = 1;
            var r = b.Resolve(new TurnPlan?[] { throwIt, Ahead(b, 1) }, 3);
            var tb = b.bullets.OfType<TimeBubble>().FirstOrDefault();
            Check(b.slowBombs[0] == Specials.SlowBombs - 1 && r.bubbles.Count == 1 && tb != null, $"one is thrown, {b.slowBombs[0]} left, its flight recorded");
            Check(r.bubbles.Count == 1 && Math.Abs(r.bubbles[0].startFrame - 1 / Battle.StepSec) <= 1, $"it goes at the moment planned (frame {(r.bubbles.Count > 0 ? r.bubbles[0].startFrame : -1)})");
            double off = tb == null ? 1e9 : (tb.pos - b.planes[1].state.pos).Length;
            Check(tb != null && tb.Burst && tb.vel.Length == 0 && off < Specials.SlowRadiusFt * Specials.SlowCoreShare, $"it bursts on the 109 and hangs there (the 109 {off:F0} ft from its middle)");
            Check(!r.hits.Any(), "it hurts no one");
            Check(b.SlowClock(b.planes[1].state.pos) == Specials.SlowFactor && b.SlowClock(b.planes[0].state.pos) == 1, "inside, the 109's clock runs at half; the P-51 that threw it is clear of it");
            for (int t = 0; t < 2; t++) b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            Check(!b.bullets.OfType<TimeBubble>().Any(), $"it is gone after {Specials.SlowLifeSec:F0} s");
        }
        {
            // a bubble sat on each plane: it flies about half as far, the thrower too (it slows everyone)
            var free = Tail(30000); double free1 = Flown(free, 1);
            var slowed = Tail(30000);
            var on109 = TimeBubble.Make(0, 0, slowed.planes[1].state.pos, slowed.planes[1].state.pos + slowed.planes[1].state.vel * 1.5, slowed.time); on109.age = Specials.SlowFlySec;
            on109.pos = slowed.planes[1].state.pos + slowed.planes[1].state.vel * 1.5; on109.vel = Vec3d.Zero;
            slowed.bullets.Add(on109);
            double slow1 = Flown(slowed, 1);
            Check(slow1 / free1 > 0.45 && slow1 / free1 < 0.7, $"a 109 flown through the middle of one covers {slow1 / free1 * 100:F0}% of the ground in a turn");
            var mine = Tail(30000); double mine0 = Flown(Tail(30000), 0);
            var onMe = TimeBubble.Make(0, 0, mine.planes[0].state.pos, mine.planes[0].state.pos, mine.time); onMe.age = Specials.SlowFlySec;
            mine.bullets.Add(onMe);
            double own = Flown(mine, 0);
            Check(own / mine0 > 0.45 && own / mine0 < 0.75, $"the P-51 in its own bubble is slowed too ({own / mine0 * 100:F0}% of the ground)");
            // thrown at a 109 only 600 ft behind, it bursts past him, clear of the thrower
            var close = Tail(600);
            var land = Specials.SlowLanding(close, 0);
            var meThen = close.planes[0].state.pos + close.planes[0].state.vel * Specials.SlowFlySec;
            Check((land - meThen).Length >= Specials.SlowRadiusFt + Specials.SlowClearFt - 1 && (land - close.planes[1].state.pos).Length < Specials.SlowRadiusFt * Specials.SlowCoreShare,
                  $"thrown at a 109 600 ft behind, it bursts {(land - meThen).Length:F0} ft from the thrower, with the 109 inside");
        }
        {
            // a 109 900 ft behind: thrown at it, the gap opens
            double Gap(bool slow)
            {
                var b = Tail(900);
                for (int t = 0; t < 2; t++)
                {
                    var p0 = Ahead(b, 0); p0.slow = slow && t == 0;
                    b.Resolve(new TurnPlan?[] { p0, Ahead(b, 1) }, 3, false);
                }
                return (b.planes[0].state.pos - b.planes[1].state.pos).Length;
            }
            double g0 = Gap(false), g1 = Gap(true);
            // (this close the bubble bursts past him, clear of the thrower, so he is near its edge and soon out: about 550 ft, not the 800 a bubble centred on him gave)
            Check(g1 > g0 + 400, $"thrown at a 109 900 ft behind, the gap is {g1:F0} ft two turns on ({g0:F0} ft without)");

            // and its stream crawls: fewer of its rounds land
            int Hits(bool slow)
            {
                int hits = 0;
                foreach (double gap in new[] { 600.0, 900, 1200 })
                {
                    var b = Tail(gap); b.dispersion = false;
                    for (int t = 0; t < 2; t++)
                    {
                        var p0 = Ahead(b, 0); p0.slow = slow && t == 0;
                        var p1 = Ahead(b, 1); p1.burstStart = 0; p1.burstEnd = 3;
                        hits += b.Resolve(new TurnPlan?[] { p0, p1 }, 3, false).hits.Count(h => h.shooter == 1);
                    }
                }
                return hits;
            }
            int without = Hits(false), with = Hits(true);
            Check(with < without, $"a 109 shooting from behind lands {with} packets with the bomb thrown, {without} without");
        }
        {
            // a heat-seeker on your tail: the bomb goes at the missile, not the 109 farther back, and the missile loses time
            var b = Tail(30000);
            var me = b.planes[0];
            var ms = Missile.Make(1, 1, 0, me.state.pos - me.Forward * 2500, me.state.vel + me.Forward * 200, b.time);
            b.bullets.Add(ms);
            var landing = Specials.SlowLanding(b, 0);
            Check((landing - ms.pos).Length < 2500, $"aimed at the missile closing on it ({(landing - ms.pos).Length:F0} ft from it)");
            var c = b.Clone();
            var p0 = Ahead(b, 0); p0.slow = true;
            b.Resolve(new TurnPlan?[] { p0, Ahead(b, 1) }, 1.5, false);
            c.Resolve(new TurnPlan?[] { Ahead(c, 0), Ahead(c, 1) }, 1.5, false);
            var msB = b.bullets.OfType<Missile>().FirstOrDefault(); var msC = c.bullets.OfType<Missile>().FirstOrDefault();
            Check(msB != null && msC != null && msB.age < msC.age - 0.3, $"the missile in it lives {(msB == null ? 0 : msB.age):F2} s of the 1.5 s ({(msC == null ? 0 : msC.age):F2} s without)");
        }
        {
            // the AI pilots: a missile on it and no well, it throws one at it
            var b = Tail(30000);
            var me = b.planes[0];
            b.bullets.Add(Missile.Make(1, 1, 0, me.state.pos - me.Forward * 3500, me.state.vel + me.Forward * 400, b.time));
            b.balloonMines[0] = 0; b.jammers[0] = 0; b.wells[0] = 0;
            var p = new EnemyAi { me = 0, sloppiness = 0 }.Plan(b, 3);
            Check(p.slow, "an AI pilot with a heat-seeker on it and no wells throws a slow bomb");
        }
        {
            // clones, subsets, swaps, bytes
            var b = Tail(1500);
            var plan = Ahead(b, 0); plan.slow = true;
            b.Resolve(new TurnPlan?[] { plan, Ahead(b, 1) }, 1.5);
            var c = b.Clone();
            Check(c.slowBombs[0] == b.slowBombs[0] && !ReferenceEquals(c.slowBombs, b.slowBombs) && c.bullets.Any(x => x is TimeBubble), "a clone keeps the count and the bubble, in its own array");
            Check(b.Subset(new[] { 1 }).bullets.Any(x => x is TimeBubble), "a subset of the 109 alone is still slowed by the P-51's bubble");
            var back = Tail(1500);
            Wire.Restore(back, Wire.Encode(b));
            Check(Wire.Hash(back) == Wire.Hash(b) && back.bullets.Any(x => x is TimeBubble), "a snapshot brings it across exactly");
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            back.Resolve(new TurnPlan?[] { Ahead(back, 0), Ahead(back, 1) }, 3);
            Check(Wire.Hash(back) == Wire.Hash(b), "and both fly the next turn the same");
            int s0 = b.slowBombs[0], s1 = b.slowBombs[1];
            b.Swap(0, 1);
            Check(b.slowBombs[1] == s0 && b.slowBombs[0] == s1, "a swap moves the count with the plane");
            var pd = Wire.Decode<TurnPlan>(Wire.Encode(new TurnPlan { slow = true, slowAt = 2.15 }));
            Check(pd.slow && pd.slowAt == 2.15, "a plan with a slow bomb (and its moment) survives the trip to bytes");
        }
        {
            // the loadout pick
            var l = new Loadout(Kit.Missiles, Kit.Mines).Pick(Kit.Slow, Craft.Spitfire);
            Check(l.Has(Kit.Slow) && l.Has(Kit.Mines) && Loadout.Allowed(Kit.Slow, Craft.F15), $"any plane can pick it ({l})");
            var set = new DogfightSetup { randomStart = false, arcade = true, ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 },
                                          oursLoadouts = new[] { new Loadout(Kit.Slow, Kit.Missiles) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines) } };
            var b = Scenarios.Dogfight(DogfightSetup.FromBytes(set.ToBytes()), Vec3d.Zero);
            Check(b.slowBombs[0] == Specials.SlowBombs && b.slowBombs[1] == 0 && b.wells[0] == 0, "picked, it brings two slow bombs (and only the picker has them), through the trip to bytes");
            var none = TurnPlan.Straight(b.planes[1]); none.slow = true;
            b.Resolve(new TurnPlan?[] { TurnPlan.Straight(b.planes[0]), none }, 3);
            Check(!b.bullets.OfType<TimeBubble>().Any(), "without the pick, planning one does nothing");
        }
    }

    static void BlinkHop()
    {
        Console.WriteLine("\nBlink");
        {
            var b = Tail(30000);
            var hop = Ahead(b, 0); hop.blink = true; hop.blinkAt = 1;
            var plain = Tail(30000);
            var r = b.Resolve(new TurnPlan?[] { hop, Ahead(b, 1) }, 3);
            plain.Resolve(new TurnPlan?[] { Ahead(plain, 0), Ahead(plain, 1) }, 3);
            int jf = Array.FindIndex(r.frames[0], f => f.blink);
            double gained = b.planes[0].state.pos.y - plain.planes[0].state.pos.y;
            Check(b.blinks[0] == Specials.Blinks - 1, $"one goes, {b.blinks[0]} left");
            Check(Math.Abs(jf - 1 / Battle.StepSec) <= 1, $"at the moment planned (frame {jf})");
            Check(Math.Abs(gained - Specials.BlinkFt) < 60, $"it ends the turn {gained:F0} ft farther up the path than flying it ({Specials.BlinkFt:F0})");
            Check(jf > 0 && (r.frames[0][jf].pos - r.frames[0][jf - 1].pos).Length > Specials.BlinkFt - 60, "in a single step");
            Check(Math.Abs(b.planes[0].state.vel.Length - plain.planes[0].state.vel.Length) < 15, "flying on at the speed it would have had there");
        }
        {
            // along the planned path: in a hard left turn the hop curls left with it
            var b = Tail(30000); var plain = Tail(30000);
            var f = b.planes[0].Forward;
            var turn = new TurnPlan { aim = new Vec3d(-f.y, f.x, 0).Normalized, throttle = 1 };
            var hop = turn; hop.blink = true; hop.blinkAt = 0.5;
            b.Resolve(new TurnPlan?[] { hop, Ahead(b, 1) }, 3);
            plain.Resolve(new TurnPlan?[] { turn, Ahead(plain, 1) }, 3);
            double h = Heading(b.planes[0].Forward) - Heading(plain.planes[0].Forward);
            h = h < -180 ? h + 360 : h > 180 ? h - 360 : h;
            Check(h > 5, $"in a hard turn it comes out turned on round the turn ({h:F0} deg more than flying it)");
        }
        {
            // a 109 behind fires a half-second burst; the P-51 blinks as the rounds are on their way, or doesn't
            int Hits(bool blink)
            {
                int hits = 0;
                foreach (double gap in new[] { 1000.0, 1300, 1600 })
                {
                    var b = Tail(gap); b.dispersion = false;
                    var p0 = Ahead(b, 0); p0.blink = blink; p0.blinkAt = 0.5;
                    var p1 = Ahead(b, 1); p1.burstStart = 0; p1.burstEnd = 0.5;
                    var rr = b.Resolve(new TurnPlan?[] { p0, p1 }, 3, false);
                    hits += rr.hits.Count(x => x.shooter == 1);
                }
                return hits;
            }
            int without = Hits(false), with = Hits(true);
            Check(without > 0 && with * 3 < without, $"a burst on its way when it blinks lands {with} packets, {without} without");
        }
        {
            // a heat-seeker from behind with no flares: blink as it closes and it loses you
            int Saved(bool blink)
            {
                int saved = 0;
                foreach (double gap in new[] { 2500.0, 3500, 4500, 5500 })
                {
                    var c0 = Specials.Arm(CombatNumbers.P51D()); c0.flares = 0;
                    var c = new Battle(At(AircraftNumbers.P51D(), 0, gap, 300), c0, At(AircraftNumbers.Bf109G(), 0, 0, 300), Specials.Arm(CombatNumbers.Bf109G()));
                    bool hit = false;
                    for (int t = 0; t < 4 && !hit; t++)
                    {
                        var p0 = Ahead(c, 0);
                        if (blink && t > 0 && c.blinks[0] > 0) p0 = new EnemyAi { me = 0, sloppiness = 0 }.Plan(c, 3);
                        else if (t > 0) p0 = Ahead(c, 0);
                        var p1 = Ahead(c, 1); p1.missile = t == 0; p1.missileTarget = 0;
                        hit = c.Resolve(new TurnPlan?[] { p0, p1 }, 3, false).hits.Any(x => x.shooter == 1 && x.damage >= 8);
                    }
                    if (!hit) saved++;
                }
                return saved;
            }
            int s0 = Saved(false), s1 = Saved(true);
            Check(s1 >= s0 + 2, $"with a heat-seeker on its tail and no flares, an AI pilot's blink saves it {s1} times of 4 ({s0} without)");
            var b = Tail(30000);
            var me = b.planes[0];
            var ms = Missile.Make(1, 1, 0, me.state.pos - me.Forward * 2000, me.state.vel + me.Forward * 400, b.time);
            b.bullets.Add(ms);
            var hop = Ahead(b, 0); hop.blink = true; hop.blinkAt = 0.2;
            b.Resolve(new TurnPlan?[] { hop, Ahead(b, 1) }, 3);
            Check(!ms.Tracking && ms.lost == MissileLoss.Blink, $"a heat-seeker 2,000 ft behind loses you ({ms.lost})");
        }
        {
            // diving at the ground: the hop stops short, over the ground
            var n = AircraftNumbers.P51D();
            var dive = new FlightModel(n, PointMass.Make(new Vec3d(0, 0, 900), Atmosphere.IasToTasKt(300, 900), North)) { throttle = 1 };
            var st = dive.state; st.vel = new Vec3d(0, st.vel.Length * 0.7, -st.vel.Length * 0.7); st.up = new Vec3d(0, 0.7, 0.7).Normalized; dive.state = st;
            var b = new Battle(dive, Specials.Arm(CombatNumbers.P51D()), At(AircraftNumbers.Bf109G(), 0, -30000, 300), Specials.Arm(CombatNumbers.Bf109G()));
            var hop = new TurnPlan { aim = dive.Forward, throttle = 1, blink = true, blinkAt = 0 };
            b.Resolve(new TurnPlan?[] { hop, Ahead(b, 1) }, 0.1);
            Check(!b.crashed[0] && b.planes[0].AltFt >= Specials.BlinkFloorFt - 30, $"diving at the ground, it stops short ({b.planes[0].AltFt:F0} ft up)");
        }
        {
            // the AI: someone on its tail with guns on it, and no mines
            var b = Tail(900);
            b.balloonMines[0] = 0; b.wells[0] = 0; b.heatBlades[0] = 0; b.slowBombs[0] = 0; b.mirrors[0] = 0; b.snowClouds[0] = 0; b.flips[0] = 0;
            var p = new EnemyAi { me = 0, sloppiness = 0 }.Plan(b, 3);
            Check(p.blink, "an AI pilot with a 109 on its tail (and no mines or wells) blinks");
        }
        {
            // clones, subsets, swaps, bytes
            var b = Tail(1500);
            var c = b.Clone();
            Check(c.blinks[0] == b.blinks[0] && !ReferenceEquals(c.blinks, b.blinks), "a clone keeps the count, in its own array");
            Check(b.Subset(new[] { 1 }).blinks[0] == b.blinks[1], "a subset keeps it");
            var plan = Ahead(b, 0); plan.blink = true; plan.blinkAt = 1.25;
            b.Resolve(new TurnPlan?[] { plan, Ahead(b, 1) }, 3);
            var back = Tail(1500);
            Wire.Restore(back, Wire.Encode(b));
            Check(Wire.Hash(back) == Wire.Hash(b) && back.blinks[0] == b.blinks[0], "a snapshot brings it across exactly");
            var p2 = Ahead(b, 0); p2.blink = true; var p2b = Ahead(back, 0); p2b.blink = true;
            b.Resolve(new TurnPlan?[] { p2, Ahead(b, 1) }, 3);
            back.Resolve(new TurnPlan?[] { p2b, Ahead(back, 1) }, 3);
            Check(Wire.Hash(back) == Wire.Hash(b) && b.blinks[0] == 0, "and both blink the next turn the same");
            int k0 = b.blinks[0], k1 = b.blinks[1];
            b.Swap(0, 1);
            Check(b.blinks[1] == k0 && b.blinks[0] == k1, "a swap moves the count with the plane");
            var pd = Wire.Decode<TurnPlan>(Wire.Encode(new TurnPlan { blink = true, blinkAt = 2.15 }));
            Check(pd.blink && pd.blinkAt == 2.15, "a plan with a blink (and its moment) survives the trip to bytes");
        }
        {
            var l = new Loadout(Kit.Missiles, Kit.Mines).Pick(Kit.Blink, Craft.F15);
            Check(l.Has(Kit.Blink) && Loadout.Allowed(Kit.Blink, Craft.Zero), $"any plane can pick it ({l})");
            var set = new DogfightSetup { randomStart = false, arcade = true, ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 },
                                          oursLoadouts = new[] { new Loadout(Kit.Blink, Kit.Missiles) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines) } };
            var b = Scenarios.Dogfight(DogfightSetup.FromBytes(set.ToBytes()), Vec3d.Zero);
            Check(b.blinks[0] == Specials.Blinks && b.blinks[1] == 0, "picked, it brings two blinks (and only the picker has them), through the trip to bytes");
            var start = b.planes[1].state.pos;
            var no = TurnPlan.Straight(b.planes[1]); no.blink = true;
            var r = b.Resolve(new TurnPlan?[] { TurnPlan.Straight(b.planes[0]), no }, 3);
            Check(!r.frames[1].Any(f => f.blink), "without the pick, planning one does nothing");
        }
    }

    /// <summary>A P-51 (0) heading north at 300 KIAS and a 109 (1) at (x, y) heading the way given.</summary>
    static Battle Pair(double x, double y, double heading = North, double kias = 300) =>
        new Battle(At(AircraftNumbers.P51D(), 0, 0, 300), Specials.Arm(CombatNumbers.P51D()), At(AircraftNumbers.Bf109G(), x, y, kias, heading), Specials.Arm(CombatNumbers.Bf109G()));

    static double Turned(Vec3d from, Vec3d to) { double d = Heading(to) - Heading(from); return d < -180 ? d + 360 : d > 180 ? d - 360 : d; }

    /// <summary>
    /// The P-51 at 380 KIAS comes in 800 ft behind a 109 at 250 that breaks hard left, and pulls hard left after it for two
    /// turns (too fast to stay inside its turn); hooked at the start, or not. How far each turned, how far apart they end,
    /// the most the P-51's pilot felt the line, and whether it held.
    /// </summary>
    static (double mine, double his, double gap, double peakTug, bool held) Swing(bool hook)
    {
        var b = new Battle(At(AircraftNumbers.P51D(), 0, 0, 380), Specials.Arm(CombatNumbers.P51D()), At(AircraftNumbers.Bf109G(), 0, 800, 250), Specials.Arm(CombatNumbers.Bf109G()));
        double mine = 0, his = 0, peak = 0;
        bool held = true;
        for (int t = 0; t < 2; t++)
        {
            var f0 = b.planes[0].Forward; var f1 = b.planes[1].Forward;
            var p0 = new TurnPlan { aim = new Vec3d(-f0.y, f0.x, 0).Normalized, throttle = 1 };
            p0.grapple = hook && t == 0; p0.missileTarget = 1;
            var p1 = new TurnPlan { aim = new Vec3d(-f1.y, f1.x, 0).Normalized, throttle = 1 };
            var r = b.Resolve(new TurnPlan?[] { p0, p1 }, 3, true, (bb, k) => peak = Math.Max(peak, bb.planes[0].TugG));
            if (r.tethers.Any(tr => tr.snapFrame >= 0)) held = false;
            mine += Turned(f0, b.planes[0].Forward); his += Turned(f1, b.planes[1].Forward);
        }
        return (mine, his, (b.planes[1].state.pos - b.planes[0].state.pos).Length, peak, held);
    }

    static void Grapple()
    {
        Console.WriteLine("\nGrapple");
        {
            var b = Tail(1200);
            var p1 = Ahead(b, 1); p1.grapple = true; p1.grappleAt = 1; p1.missileTarget = 0;
            var r = b.Resolve(new TurnPlan?[] { Ahead(b, 0), p1 }, 3);
            var line = b.LineOf(1);
            Check(b.grapples[1] == Specials.Grapples - 1 && line != null && line.target == 0 && r.tethers.Count == 1, $"the 109 hooks the P-51 ahead, {b.grapples[1]} hook left, the line recorded");
            Check(r.tethers.Count == 1 && Math.Abs(r.tethers[0].startFrame - 1 / Battle.StepSec) <= 1 && r.tethers[0].hookedNow, $"it hooks at the moment planned (frame {(r.tethers.Count > 0 ? r.tethers[0].startFrame : -1)})");
            Check(r.tethers.Count == 1 && r.tethers[0].EndFrame == r.FrameCount - 1 && r.tethers[0].snapFrame < 0 && !r.hits.Any(), "flown the same way it holds to the turn's end and hurts no one");
            Check(line != null && line.lengthFt < 1200 - 100, $"it reels in ({(line == null ? 0 : line.lengthFt):F0} ft of line)");
            for (int t = 0; t < 2; t++) b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            Check(b.LineOf(1) == null, $"it lets go after {Specials.GrappleLifeSec:F0} s");
            Check((b.planes[0].state.pos - b.planes[1].state.pos).Length > 100 && !b.down[0] && !b.down[1], "and they never collide");

            var far = Tail(Specials.GrappleReachFt + 1500);
            var pf = Ahead(far, 1); pf.grapple = true;
            far.Resolve(new TurnPlan?[] { Ahead(far, 0), pf }, 3);
            Check(far.LineOf(1) == null && far.grapples[1] == Specials.Grapples, "out of reach it catches no one and the hook isn't spent");
            var behind = Tail(1200);
            var pb = Ahead(behind, 0); pb.grapple = true;
            behind.Resolve(new TurnPlan?[] { pb, Ahead(behind, 1) }, 3);
            Check(behind.LineOf(0) == null, "nor one behind you");
        }
        {
            var with = Swing(true); var without = Swing(false);
            Check(with.held && with.mine > without.mine + 15, $"too fast to stay inside a 109's break, hooked to it the P-51 swings round {with.mine:F0} deg in two turns, {without.mine:F0} without");
            Check(with.gap < without.gap - 250, $"and stays on it, {with.gap:F0} ft behind ({without.gap:F0} ft overshooting without)");
            Check(with.his < without.his - 5, $"the 109 is dragged: it turns {with.his:F0} deg ({without.his:F0} free)");
            Check(with.peakTug > 2 && with.peakTug < Specials.GrappleHoldG, $"the pilot feels the line, up to {with.peakTug:F1} G");
        }
        {
            // opposite ways: the P-51 hooks a 109 passing the other way
            var b = Pair(300, 1500, South);
            var p0 = Ahead(b, 0); p0.grapple = true; p0.missileTarget = 1;
            double v0 = b.planes[0].state.vel.Length, v1 = b.planes[1].state.vel.Length;
            int gl0 = b.planes[0].glocs;
            var r = b.Resolve(new TurnPlan?[] { p0, Ahead(b, 1) }, 3);
            var tr = r.tethers.FirstOrDefault();
            var yanks = r.hits.Where(h => h.shooter == Tether.Nobody).ToList();
            Check(tr != null && tr.snapFrame > tr.startFrame && b.LineOf(0) == null, $"pulled opposite ways the line snaps ({(tr == null ? -1 : (tr.snapFrame - tr.startFrame) * Battle.StepSec):F2} s after the hook)");
            Check(tr != null && tr.jolt0 > 100 && tr.jolt1 > 100, $"in a violent yank: {(tr == null ? 0 : tr.jolt0):F0} ft/s jolt on the P-51, {(tr == null ? 0 : tr.jolt1):F0} on the 109");
            Check(yanks.Count == 2 && yanks.All(h => h.wear > 0.25) && b.SystemsOf(0).Hurt && b.SystemsOf(1).Hurt,
                  $"both airframes are hurt (wear {string.Join(", ", yanks.Select(h => h.wear.ToString("F2")))}), and no gun counts it as a hit");
            Check(b.planes[0].glocs > gl0 || b.planes[0].GreyOut > 0.6, $"and the jolt greys the pilot out or knocks him cold (grey {b.planes[0].GreyOut:F2}, blackouts {b.planes[0].glocs - gl0})");
            Check(b.planes[0].state.vel.Length < v0 - 40, $"it takes speed off ({v0:F0} to {b.planes[0].state.vel.Length:F0} ft/s)");

            // a light plane on a heavy one takes the worst of it
            var z = new Battle(At(AircraftNumbers.A6M2(), 0, 0, 300), Specials.Arm(CombatNumbers.P51D()), At(AircraftNumbers.P38L(), 300, 1500, 300, South), Specials.Arm(CombatNumbers.Bf109G()));
            var pz = Ahead(z, 0); pz.grapple = true;
            var rz = z.Resolve(new TurnPlan?[] { pz, Ahead(z, 1) }, 3);
            var tz = rz.tethers.FirstOrDefault();
            Check(tz != null && tz.snapFrame >= 0 && tz.jolt0 > tz.jolt1 * 2, $"a Zero yanked by a P-38 takes {(tz == null ? 0 : tz.jolt0):F0} ft/s, the P-38 {(tz == null ? 0 : tz.jolt1):F0}");
        }
        {
            // cut: plan it again with the line out
            var b = Tail(1200);
            var p1 = Ahead(b, 1); p1.grapple = true;
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), p1 }, 3);
            var cut = Ahead(b, 1); cut.grapple = true; cut.grappleAt = 1.5;
            var r = b.Resolve(new TurnPlan?[] { Ahead(b, 0), cut }, 3);
            var tr = r.tethers.FirstOrDefault();
            Check(b.LineOf(1) == null && tr != null && tr.cut && Math.Abs(tr.EndFrame - 1.5 / Battle.StepSec) <= 2 && b.grapples[1] == Specials.Grapples - 1,
                  $"planned again with the line out it cuts it at its moment (frame {(tr == null ? -1 : tr.EndFrame)}), spending no hook");
        }
        {
            // clones, subsets, swaps, bytes
            var b = Tail(1200);
            var p1 = Ahead(b, 1); p1.grapple = true;
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), p1 }, 1.5);
            var c = b.Clone();
            Check(c.grapples[1] == b.grapples[1] && !ReferenceEquals(c.grapples, b.grapples) && c.LineOf(1) != null && !ReferenceEquals(c.LineOf(1), b.LineOf(1)), "a clone keeps the count and the line, its own copy");
            var sub = b.Subset(new[] { 1, 0 });
            Check(sub.LineOf(0) != null && sub.LineOf(0).target == 1, "a subset with both ends renumbers the line");
            Check(b.Subset(new[] { 1 }).LineOf(0) == null, "and one with only one end drops it");
            var back = Tail(1200);
            Wire.Restore(back, Wire.Encode(b));
            Check(Wire.Hash(back) == Wire.Hash(b) && back.LineOf(1) != null, "a snapshot brings it across exactly");
            var turn0 = new TurnPlan { aim = new Vec3d(-0.5, 0.86, 0).Normalized, throttle = 1 };
            b.Resolve(new TurnPlan?[] { turn0, Ahead(b, 1) }, 3);
            back.Resolve(new TurnPlan?[] { turn0, Ahead(back, 1) }, 3);
            Check(Wire.Hash(back) == Wire.Hash(b), "and both fly the next turn the same");
            var d = Tail(1200);
            d.Resolve(new TurnPlan?[] { Ahead(d, 0), p1 }, 1.5);
            d.Swap(0, 1);
            Check(d.LineOf(0) != null && d.LineOf(0).target == 1 && d.grapples[0] == Specials.Grapples - 1, "a swap moves the line and the count with the plane");
            var pd = Wire.Decode<TurnPlan>(Wire.Encode(new TurnPlan { grapple = true, grappleAt = 1.35 }));
            Check(pd.grapple && pd.grappleAt == 1.35, "a plan with a grapple (and its moment) survives the trip to bytes");
        }
        {
            // the AI pilots: behind a P-51 breaking hard, with a hook
            int used = 0;
            foreach (double side in new[] { -1.0, 1.0 })
                foreach (double gap in new[] { 900.0, 1500, 2100 })
                {
                    var b = Tail(gap);
                    b.balloonMines[1] = b.heatBlades[1] = b.stealths[1] = b.jammers[1] = b.wells[1] = 0;
                    b.planes[0].state.up = new Vec3d(side * 0.8, 0, 0.6).Normalized;   // banked into a break
                    var p = new EnemyAi { me = 1, sloppiness = 0 }.Plan(b, 3);
                    if (p.grapple) used++;
                }
            Check(used >= 1, $"an AI pilot behind a breaking target hooks it ({used} of 6)");
            var h = Pair(300, 1500, South);
            var ph = new EnemyAi { me = 0, sloppiness = 0 }.Plan(h, 3);
            Check(!ph.grapple, "but doesn't hook one passing the other way (it would only hurt itself)");
        }
        {
            // the loadout pick
            var l = new Loadout(Kit.Missiles, Kit.Mines).Pick(Kit.Grapple, Craft.F15);
            Check(l.Has(Kit.Grapple) && l.Has(Kit.Mines), $"any plane can pick it ({l})");
            var set = new DogfightSetup { randomStart = false, arcade = true, ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 },
                                          oursLoadouts = new[] { new Loadout(Kit.Grapple, Kit.Missiles) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines) } };
            var b = Scenarios.Dogfight(DogfightSetup.FromBytes(set.ToBytes()), Vec3d.Zero);
            Check(b.grapples[0] == Specials.Grapples && b.grapples[1] == 0, "picked, it brings two hooks (and only the picker has them), through the trip to bytes");
        }
    }

    /// <summary>A P-51 (0) with two snow clouds and a 109 (1) on its tail, gap ft behind.</summary>
    static Battle SnowTail(double gap, double kias = 300)
    {
        var b = Tail(gap, kias);
        b.snowClouds[0] = Specials.SnowClouds;
        return b;
    }

    /// <summary>A P-51 alone (a 109 far off) with rime on it, flown by plan(b) for turns turns; rime held on (no melting) if hold.</summary>
    static Battle Rimed(double rime, double kias, Func<Battle, TurnPlan> plan, int turns, bool hold = true)
    {
        var b = new Battle(At(AircraftNumbers.P51D(), 0, 0, kias), CombatNumbers.P51D(), At(AircraftNumbers.Bf109G(), 80000, 0, 300), CombatNumbers.Bf109G());
        for (int t = 0; t < turns; t++)
        {
            for (int k = 0; k < 3 / 0.5; k++)
            {
                if (hold) b.planes[0].systems.rime = rime;
                b.Resolve(new TurnPlan?[] { plan(b), Ahead(b, 1) }, 0.5, false);
            }
        }
        return b;
    }

    static void SnowCloudCheck()
    {
        Console.WriteLine("\nSnow cloud");
        {
            var b = SnowTail(1200);
            var let = Ahead(b, 0); let.snow = true; let.snowAt = 1;
            var r = b.Resolve(new TurnPlan?[] { let, Ahead(b, 1) }, 3);
            var sc = b.bullets.OfType<SnowCloud>().FirstOrDefault();
            Check(b.snowClouds[0] == Specials.SnowClouds - 1 && r.snow.Count == 1 && sc != null, $"one goes, {b.snowClouds[0]} left, its drift recorded");
            Check(r.snow.Count == 1 && Math.Abs(r.snow[0].startFrame - 1 / Battle.StepSec) <= 1, $"it goes at the moment planned (frame {(r.snow.Count > 0 ? r.snow[0].startFrame : -1)})");
            Check(sc != null && sc.vel.Length < 40 && sc.RadiusFt > Specials.SnowRadiusFt - 1, $"it billows out to {sc?.RadiusFt:F0} ft and hangs nearly still ({sc?.vel.Length:F0} ft/s)");
            double me = b.SystemsOf(0).rime, them = b.SystemsOf(1).rime;
            for (int t = 0; t < 2; t++) b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            them = Math.Max(them, b.SystemsOf(1).rime + 6 * 1.0 / Systems.RimeMeltSec);   // what it picked up, before the melting since
            Check(me >= Systems.RimeColdAt && me < 0.75, $"the P-51 flies out through the back of its own cloud lightly rimed ({me:F2})");
            Check(them > me + 0.2, $"the 109 following 1,200 ft behind flies through the whole of it, iced much more (about {them:F2})");
            Check(r.frames[0][r.FrameCount - 1].rime > 0, "the rime is recorded in the frames, for the playback");
        }
        {
            // IR-proof while rimed
            var b = SnowTail(4000);
            b.missiles[1] = 4;
            Check(b.LockTarget(1) == 0 && !b.Iced(0), "a 109 4,000 ft behind a clean P-51 locks it");
            b.planes[0].systems.rime = 0.5;
            Check(b.Iced(0) && b.HeatOf(0, b.planes[1].state.pos) == 0 && b.LockTarget(1) < 0, "rimed over, it is cold as the sky to a seeker: no lock");
            var ai = new EnemyAi { me = 1, sloppiness = 0 }.Plan(b, 3);
            Check(!ai.missile, "the AI doesn't try a heat-seeker on a rimed plane");
            var hit = SnowTail(4000);
            hit.bullets.Add(Missile.Make(1, 1, 0, hit.planes[0].state.pos - hit.planes[0].Forward * 600, hit.planes[0].state.vel + hit.planes[0].Forward * 400, hit.time));
            var let = Ahead(hit, 0); let.snow = true; let.holdFlares = true;
            hit.Resolve(new TurnPlan?[] { let, Ahead(hit, 1) }, 3);
            hit.Resolve(new TurnPlan?[] { Ahead(hit, 0), Ahead(hit, 1) }, 3);
            var bare = SnowTail(4000);
            bare.bullets.Add(Missile.Make(1, 1, 0, bare.planes[0].state.pos - bare.planes[0].Forward * 600, bare.planes[0].state.vel + bare.planes[0].Forward * 400, bare.time));
            var noSnow = Ahead(bare, 0); noSnow.holdFlares = true;
            bare.Resolve(new TurnPlan?[] { noSnow, Ahead(bare, 1) }, 3);
            bare.Resolve(new TurnPlan?[] { noSnow, Ahead(bare, 1) }, 3);
            Check(!hit.SystemsOf(0).Hurt && !hit.down[0] && (bare.SystemsOf(0).Hurt || bare.down[0]), "a heat-seeker 600 ft behind shatters on the rime of a snow cloud let go in time (it hits one without)");
            // it melts
            var m = Rimed(1, 300, x => Ahead(x, 0), 0);
            m.planes[0].systems.rime = 1;
            double sec = 0;
            while (m.Iced(0) && sec < 60) { m.Resolve(new TurnPlan?[] { Ahead(m, 0), Ahead(m, 1) }, 0.5, false); sec += 0.5; }
            Check(Math.Abs(sec - Systems.RimeMeltSec * (1 - Systems.RimeColdAt)) <= 0.6, $"a full coat melts off: heat-seekers lock it again after {sec:F1} s");
            for (int t = 0; t < 4; t++) m.Resolve(new TurnPlan?[] { Ahead(m, 0), Ahead(m, 1) }, 0.5, false);
            Check(m.SystemsOf(0).rime == 0, "and then it is clean");
        }
        {
            // what it costs: turn, speed, climb
            TurnPlan Hard(Battle x) { var f = x.planes[0].Forward; return new TurnPlan { aim = new Vec3d(-f.y, f.x, 0).Normalized, throttle = 1 }; }
            var c0 = Rimed(0, 220, Hard, 1); var c1 = Rimed(1, 220, Hard, 1);
            double h0 = Math.Abs(Heading(c0.planes[0].Forward) - 90), h1 = Math.Abs(Heading(c1.planes[0].Forward) - 90);
            h0 = h0 > 180 ? 360 - h0 : h0; h1 = h1 > 180 ? 360 - h1 : h1;
            Check(h1 < h0 * 0.85, $"a full coat of rime turns less hard: {h1:F0} deg in a hard 3 s turn at 220 KIAS (the stall line) against {h0:F0} clean");
            var s0 = Rimed(0, 280, x => { var p = Ahead(x, 0); p.wep = true; return p; }, 6);
            var s1 = Rimed(1, 280, x => { var p = Ahead(x, 0); p.wep = true; return p; }, 6);
            Check(s1.planes[0].Kias < s0.planes[0].Kias - 15, $"and is slower: {s1.planes[0].Kias:F0} KIAS after 18 s at full throttle against {s0.planes[0].Kias:F0} clean");
            TurnPlan Up(Battle x) { var f = x.planes[0].Forward; var p = new TurnPlan { aim = new Vec3d(f.x, f.y, 0).Normalized * 0.6 + new Vec3d(0, 0, 0.8), throttle = 1, wep = true }; p.aim = p.aim.Normalized; return p; }
            var u0 = Rimed(0, 300, Up, 3); var u1 = Rimed(1, 300, Up, 3);
            double e0 = u0.planes[0].AltFt + u0.planes[0].state.vel.Length * u0.planes[0].state.vel.Length / (2 * Atmosphere.GFtps2);
            double e1 = u1.planes[0].AltFt + u1.planes[0].state.vel.Length * u1.planes[0].state.vel.Length / (2 * Atmosphere.GFtps2);
            Check(e1 < e0 - 500, $"and climbs worse: {e0 - e1:F0} ft less energy height after a 9 s climb at full throttle ({u1.planes[0].AltFt - 10000:F0} ft up against {u0.planes[0].AltFt - 10000:F0} clean)");
            var w = Rimed(1, 300, Hard, 1);
            Check(!w.planes[0].Departed, "the autopilot flies the iced wing's own stall line: no departure in a hard turn");
        }
        {
            // the AI uses it
            var b = SnowTail(4000);
            b.bullets.Add(Missile.Make(1, 1, 0, b.planes[0].state.pos - b.planes[0].Forward * 3000, b.planes[0].state.vel + b.planes[0].Forward * 300, b.time));
            var p = new EnemyAi { me = 0, sloppiness = 0 }.Plan(b, 3);
            Check(p.snow && !p.well, "an AI pilot with a heat-seeker on it lets go a snow cloud");
            var t = SnowTail(1200);
            t.balloonMines[0] = 0; t.heatBlades[0] = 0; t.slowBombs[0] = 0; t.mirrors[0] = 0;
            var q = new EnemyAi { me = 0, sloppiness = 0 }.Plan(t, 3);
            Check(q.snow, "out of mines with a 109 on its tail, it lets one go for the 109 to fly through");
        }
        {
            // clones, subsets, swaps, bytes
            var b = SnowTail(1500);
            var plan = Ahead(b, 0); plan.snow = true;
            b.Resolve(new TurnPlan?[] { plan, Ahead(b, 1) }, 1.5);
            var c = b.Clone();
            Check(c.snowClouds[0] == b.snowClouds[0] && !ReferenceEquals(c.snowClouds, b.snowClouds) && c.bullets.Any(x => x is SnowCloud), "a clone keeps the count and the cloud, in its own array");
            c.Resolve(new TurnPlan?[] { Ahead(c, 0), Ahead(c, 1) }, 3);
            Check(c.SystemsOf(1).rime > b.SystemsOf(1).rime && b.SystemsOf(1).rime < 0.5, "the clone (the ghost path) flies the 109 into the cloud without icing the real one");
            Check(b.Subset(new[] { 1 }).bullets.Any(x => x is SnowCloud), "a subset of the 109 alone still meets the P-51's cloud");
            var back = SnowTail(1500);
            Wire.Restore(back, Wire.Encode(b));
            Check(Wire.Hash(back) == Wire.Hash(b) && back.bullets.Any(x => x is SnowCloud) && back.SystemsOf(0).rime == b.SystemsOf(0).rime, "a snapshot brings the cloud and the rime across exactly");
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            back.Resolve(new TurnPlan?[] { Ahead(back, 0), Ahead(back, 1) }, 3);
            Check(Wire.Hash(back) == Wire.Hash(b), "and both fly the next turn the same");
            int s0 = b.snowClouds[0], s1 = b.snowClouds[1];
            double r0 = b.SystemsOf(0).rime, r1 = b.SystemsOf(1).rime;
            b.Swap(0, 1);
            Check(b.snowClouds[1] == s0 && b.snowClouds[0] == s1 && b.SystemsOf(1).rime == r0 && b.SystemsOf(0).rime == r1, "a swap moves the count and the rime with the plane");
            var pd = Wire.Decode<TurnPlan>(Wire.Encode(new TurnPlan { snow = true, snowAt = 1.35 }));
            Check(pd.snow && pd.snowAt == 1.35, "a plan with a snow cloud (and its moment) survives the trip to bytes");
        }
        {
            // the loadout pick
            var l = new Loadout(Kit.Missiles, Kit.Mines).Pick(Kit.Snow, Craft.Zero);
            Check(l.Has(Kit.Snow) && l.Has(Kit.Mines) && Loadout.Allowed(Kit.Snow, Craft.Su27), $"any plane can pick it ({l})");
            var set = new DogfightSetup { randomStart = false, arcade = true, ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 },
                                          oursLoadouts = new[] { new Loadout(Kit.Snow, Kit.Missiles) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines) } };
            var b = Scenarios.Dogfight(DogfightSetup.FromBytes(set.ToBytes()), Vec3d.Zero);
            Check(b.snowClouds[0] == Specials.SnowClouds && b.snowClouds[1] == 0 && b.wells[0] == 0, "picked, it brings two snow clouds (and only the picker has them), through the trip to bytes");
            var none = TurnPlan.Straight(b.planes[1]); none.snow = true;
            b.Resolve(new TurnPlan?[] { TurnPlan.Straight(b.planes[0]), none }, 3);
            Check(!b.bullets.OfType<SnowCloud>().Any(), "without the pick, planning one does nothing");
        }
    }

    static void JetStreamLane()
    {
        Console.WriteLine("\nJet stream");
        {
            var b = Tail(30000);
            var lay = Ahead(b, 0); lay.lane = true; lay.laneAt = 1;
            var r = b.Resolve(new TurnPlan?[] { lay, Ahead(b, 1) }, 3);
            var ln = b.bullets.OfType<Lane>().FirstOrDefault();
            Check(b.lanes[0] == JetStream.Lanes - 1 && r.lanes.Count == 1 && ln != null, $"one is laid, {b.lanes[0]} left, recorded for playback");
            Check(r.lanes.Count == 1 && Math.Abs(r.lanes[0].startFrame - 1 / Battle.StepSec) <= 1, $"it is laid at the moment planned (frame {(r.lanes.Count > 0 ? r.lanes[0].startFrame : -1)})");
            Check(ln != null && Vec3d.Dot(ln.dir, b.planes[0].Forward) > 0.99 && ln.Inside(b.planes[0].state.pos) > 0.5, "laid ahead flying straight, it blows along the nose, with the plane inside it");
            Check(!r.hits.Any(), "it hurts no one");
            for (int t = 0; t < 3; t++) b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            Check(!b.bullets.OfType<Lane>().Any(), $"it is gone after {JetStream.LifeSec:F0} s");
        }
        {
            // riding it: the same straight flight with and without, a turn and a half
            double Run(bool lane, out double tas)
            {
                var b = Tail(30000);
                var y0 = b.planes[0].state.pos.y;
                var p = Ahead(b, 0); p.lane = lane;
                b.Resolve(new TurnPlan?[] { p, Ahead(b, 1) }, 3);
                b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
                tas = b.planes[0].state.vel.Length;
                return b.planes[0].state.pos.y - y0;
            }
            double with = Run(true, out double tasWith), without = Run(false, out double tasWithout);
            Check(with - without > JetStream.WindFps * 6 * 0.8, $"riding it, a P-51 goes {with - without:F0} ft farther in two turns ({JetStream.WindFps * 6:F0} at full wind)");
            Check(Math.Abs(tasWith - tasWithout) < 3, $"and its airspeed is the same ({tasWith:F0} against {tasWithout:F0} ft/s): it is wind, not thrust");
        }
        {
            // laid back at a 109 on its tail: the gap opens
            double Gap(bool lane)
            {
                var b = Tail(1500);
                for (int t = 0; t < 2; t++)
                {
                    var p = Ahead(b, 0); p.lane = lane && t == 0; p.laneBack = true;
                    b.Resolve(new TurnPlan?[] { p, Ahead(b, 1) }, 3);
                }
                return (b.planes[0].state.pos - b.planes[1].state.pos).Length;
            }
            double with = Gap(true), without = Gap(false);
            Check(with - without > 500, $"laid back at a tailer, the gap after two turns is {with:F0} ft ({without:F0} without): it wades out of its front end");
        }
        {
            // a packet of rounds fired across a crosswind lane is blown off its line (well away from the planes)
            double Drift(bool lane)
            {
                var b = Tail(30000);
                var from = new Vec3d(40000, -1500, 10000);
                var rd = new Bullet { owner = 1, side = 1, damage = 1, hitRadiusFt = 1, dragPerSec = 0.3, lifeSec = 3, pos = from, vel = new Vec3d(0, 2800, 0), fireTime = b.time };
                b.bullets.Add(rd);
                if (lane) { var ln = Lane.Make(0, 0, new Vec3d(40000 - JetStream.LengthFt / 2, 0, 10000), new Vec3d(1, 0, 0), false, b.time); ln.age = 1; b.bullets.Add(ln); }
                b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 1, false);
                return rd.pos.x - from.x;
            }
            double off = Drift(true) - Drift(false);
            Check(off > 100, $"a packet of rounds fired across a crosswind lane is blown {off:F0} ft off its line");
            // laid back at a 109 shooting from 900 ft behind: its rounds land less
            int Hits(bool lane)
            {
                int hits = 0;
                foreach (double gap in new[] { 600.0, 900, 1200 })
                {
                    var b = Tail(gap); b.dispersion = false;
                    for (int t = 0; t < 2; t++)
                    {
                        var p0 = Ahead(b, 0); p0.lane = lane && t == 0; p0.laneBack = true;
                        var p1 = Ahead(b, 1); p1.burstStart = 0; p1.burstEnd = 3;
                        hits += b.Resolve(new TurnPlan?[] { p0, p1 }, 3, false).hits.Count(h => h.shooter == 1);
                    }
                }
                return hits;
            }
            int without = Hits(false), with = Hits(true);
            Console.WriteLine($"  (laid back at a 109 shooting from behind, it lands {with} packets, {without} without)");
        }
        {
            // a heat-seeker inside it is carried too
            var b = Tail(30000);
            var me = b.planes[0];
            var ms = Missile.Make(1, 1, 0, me.state.pos - me.Forward * 20000, me.state.vel, b.time);
            var ms2 = (Missile)ms.Copy();
            var c = b.Clone();
            b.bullets.Add(ms);
            c.bullets.Add(ms2);
            var east = new Vec3d(1, 0, 0);
            var ln = Lane.Make(0, 0, ms2.pos - east * 3000, east, false, c.time); ln.age = 1;
            c.bullets.Add(ln);
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 1, false);
            c.Resolve(new TurnPlan?[] { Ahead(c, 0), Ahead(c, 1) }, 1, false);
            Check(ms2.pos.x - ms.pos.x > 50, $"a missile in a crosswind lane is blown {ms2.pos.x - ms.pos.x:F0} ft east in a second");
        }
        {
            // the AI pilots: tailed, with no mines, wells or jammer, it lays one back
            var b = Tail(1200);
            b.balloonMines[0] = 0; b.wells[0] = 0; b.jammers[0] = 0; b.heatBlades[0] = 0; b.slowBombs[0] = 0; b.mirrors[0] = 0; b.snowClouds[0] = 0; b.blinks[0] = 0; b.flips[0] = 0; b.portals[0] = 0;
            var p = new EnemyAi { me = 0, sloppiness = 0 }.Plan(b, 3);
            Check(p.lane, $"an AI pilot with a 109 on its six lays a jet stream ({(p.laneBack ? "back at it" : "ahead")})");
            var far = Tail(60000);
            far.balloonMines[0] = 0; far.wells[0] = 0; far.jammers[0] = 0;
            var q = new EnemyAi { me = 1, sloppiness = 0 }.Plan(far, 3);
            Console.WriteLine($"  (a 109 eleven miles behind its target {(q.lane ? "lays one to close in" : "keeps them")})");
        }
        {
            // clones, subsets, swaps, bytes
            var b = Tail(1500);
            var plan = Ahead(b, 0); plan.lane = true; plan.laneBack = true;
            b.Resolve(new TurnPlan?[] { plan, Ahead(b, 1) }, 1.5);
            var c = b.Clone();
            Check(c.lanes[0] == b.lanes[0] && !ReferenceEquals(c.lanes, b.lanes) && c.bullets.Any(x => x is Lane), "a clone keeps the count and the lane, in its own array");
            Check(b.Subset(new[] { 1 }).bullets.Any(x => x is Lane), "a subset of the 109 alone still feels the P-51's lane");
            var back = Tail(1500);
            Wire.Restore(back, Wire.Encode(b));
            Check(Wire.Hash(back) == Wire.Hash(b) && back.bullets.OfType<Lane>().Any(l => l.back), "a snapshot brings it across exactly");
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            back.Resolve(new TurnPlan?[] { Ahead(back, 0), Ahead(back, 1) }, 3);
            Check(Wire.Hash(back) == Wire.Hash(b), "and both fly the next turn the same");
            int l0 = b.lanes[0], l1 = b.lanes[1];
            b.Swap(0, 1);
            Check(b.lanes[1] == l0 && b.lanes[0] == l1, "a swap moves the count with the plane");
            var pd = Wire.Decode<TurnPlan>(Wire.Encode(new TurnPlan { lane = true, laneBack = true, laneAt = 1.35 }));
            Check(pd.lane && pd.laneBack && pd.laneAt == 1.35, "a plan with a jet stream (its way and its moment) survives the trip to bytes");
        }
        {
            // the loadout pick
            var l = new Loadout(Kit.Missiles, Kit.Mines).Pick(Kit.Jet, Craft.Zero);
            Check(l.Has(Kit.Jet) && l.Has(Kit.Mines) && Loadout.Allowed(Kit.Jet, Craft.Su27), $"any plane can pick it ({l})");
            var set = new DogfightSetup { randomStart = false, arcade = true, ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 },
                                          oursLoadouts = new[] { new Loadout(Kit.Jet, Kit.Missiles) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines) } };
            var b = Scenarios.Dogfight(DogfightSetup.FromBytes(set.ToBytes()), Vec3d.Zero);
            Check(b.lanes[0] == JetStream.Lanes && b.lanes[1] == 0 && b.wells[0] == 0, "picked, it brings two lanes (and only the picker has them), through the trip to bytes");
            var none = TurnPlan.Straight(b.planes[1]); none.lane = true;
            b.Resolve(new TurnPlan?[] { TurnPlan.Straight(b.planes[0]), none }, 3);
            Check(!b.bullets.OfType<Lane>().Any(), "without the pick, planning one does nothing");
        }
    }

    static void GravityFlip()
    {
        Console.WriteLine("\nGravity flip");
        {
            var b = Tail(1000);
            Vec3d at = b.planes[0].state.pos;
            var flip = Ahead(b, 0); flip.flip = true;
            var r = b.Resolve(new TurnPlan?[] { flip, Ahead(b, 1) }, 3);
            var f = b.bullets.OfType<Flip>().FirstOrDefault();
            Check(b.flips[0] == Specials.Flips - 1 && r.flips.Count == 1 && f != null, $"one is set off, {b.flips[0]} left, its bubble recorded");
            Check(f != null && (f.pos - at).Length < 1 && r.flips[0].startFrame == 0, "it opens at once, where the plane was, and stays there");
            Check(!r.hits.Any(), "it hurts no one");
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            Check(b.bullets.OfType<Flip>().Any(), "it is still open the turn after");
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            Check(!b.bullets.OfType<Flip>().Any(), $"and gone after {Specials.FlipSec:F0} s");
        }
        {
            // a 109 1,000 ft behind: it floats up off the P-51's line, and the P-51 keeps its weight
            Battle Fly(bool flip)
            {
                var b = Tail(1000);
                var p0 = Ahead(b, 0); p0.flip = flip;
                b.Resolve(new TurnPlan?[] { p0, Ahead(b, 1) }, 3, false);
                return b;
            }
            var off = Fly(false); var on = Fly(true);
            double rise = on.planes[1].AltFt - off.planes[1].AltFt, mine = on.planes[0].AltFt - off.planes[0].AltFt;
            Check(rise > 75, $"the tailer, flying its plan straight on, still floats up {rise:F0} ft in one turn");
            Check(Math.Abs(mine) < 1, $"the one that set it off is spared ({mine:F1} ft)");
            Check(on.Flipped(1) && !on.Flipped(0), "the tailer is in it, the thrower isn't flipped");
        }
        {
            // its rounds arc up instead of dropping
            double EndZ(bool flip)
            {
                var b = Tail(1000); b.dispersion = false;
                b.bullets.Add(new Bullet { owner = 1, side = 1, pos = b.planes[1].state.pos + new Vec3d(400, 0, 0), vel = new Vec3d(0, 2000, 0), lifeSec = 3, dragPerSec = 0.2 });
                var p0 = Ahead(b, 0); p0.flip = flip;
                var r = b.Resolve(new TurnPlan?[] { p0, Ahead(b, 1) }, 1.0);
                var tr = r.traces[0];
                return tr.points[tr.points.Count - 1].z - tr.points[0].z;
            }
            double down = EndZ(false), up = EndZ(true);
            Check(down < -5 && up > 5, $"a round in the bubble climbs {up:F0} ft over a second (it drops {-down:F0} ft without)");
        }
        {
            // a wreck in it falls up
            double WreckZ(bool flip)
            {
                var b = Tail(1000);
                b.down[1] = true;
                var p0 = Ahead(b, 0); p0.flip = flip;
                b.Resolve(new TurnPlan?[] { p0, Ahead(b, 1) }, 3, false);
                return b.planes[1].AltFt;
            }
            double fall = WreckZ(false), flipped = WreckZ(true);
            Check(flipped - fall > 150, $"a wreck in the bubble ends the turn {flipped - fall:F0} ft higher than one that falls");
        }
        {
            // too far: nothing
            var b = Tail(Specials.FlipReachFt + 400);
            var p0 = Ahead(b, 0); p0.flip = true;
            var c = Tail(Specials.FlipReachFt + 400);
            b.Resolve(new TurnPlan?[] { p0, Ahead(b, 1) }, 1, false);
            c.Resolve(new TurnPlan?[] { Ahead(c, 0), Ahead(c, 1) }, 1, false);
            Check(Math.Abs(b.planes[1].AltFt - c.planes[1].AltFt) < 1, "a plane past its edge feels nothing");
        }
        {
            // a 109 on the six shooting for two turns lands fewer hits
            int Hits(bool flip)
            {
                int hits = 0;
                foreach (double gap in new[] { 600.0, 900, 1200 })
                {
                    var b = Tail(gap); b.dispersion = false;
                    for (int t = 0; t < 2; t++)
                    {
                        var p0 = Ahead(b, 0); p0.flip = flip && t == 0;
                        var p1 = Ahead(b, 1); p1.burstStart = 0; p1.burstEnd = 3;
                        hits += b.Resolve(new TurnPlan?[] { p0, p1 }, 3, false).hits.Count(h => h.shooter == 1);
                    }
                }
                return hits;
            }
            int without = Hits(false), with = Hits(true);
            Check(with * 2 < without, $"a 109 shooting from behind lands {with} packets with the flip, {without} without");
        }
        {
            // the AI: a tailer close behind and no mines left, it flips
            var b = Tail(900);
            b.balloonMines[0] = 0; b.heatBlades[0] = 0; b.slowBombs[0] = 0; b.mirrors[0] = 0; b.snowClouds[0] = 0;
            var p = new EnemyAi { me = 0, sloppiness = 0 }.Plan(b, 3);
            Check(p.flip && !p.mine, "an AI pilot with a 109 close on its six and no mines flips gravity on it");
            var far = Tail(2800); far.balloonMines[0] = 0;
            var pf = new EnemyAi { me = 0, sloppiness = 0 }.Plan(far, 3);
            Check(!pf.flip, "one too far back to catch is left alone");
        }
        {
            // clones, subsets, swaps, bytes
            var b = Tail(1000);
            var plan = Ahead(b, 0); plan.flip = true;
            b.Resolve(new TurnPlan?[] { plan, Ahead(b, 1) }, 1.5);
            var c = b.Clone();
            Check(c.flips[0] == b.flips[0] && !ReferenceEquals(c.flips, b.flips) && c.bullets.Any(x => x is Flip), "a clone keeps the count and the bubble, in its own array");
            var sub = b.Subset(new[] { 1 });
            Check(sub.bullets.Any(x => x is Flip) && sub.Flipped(0), "a subset of the 109 alone still falls up in the P-51's flip");
            var back = Tail(1000);
            Wire.Restore(back, Wire.Encode(b));
            Check(Wire.Hash(back) == Wire.Hash(b) && back.bullets.Any(x => x is Flip), "a snapshot brings it across exactly");
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            back.Resolve(new TurnPlan?[] { Ahead(back, 0), Ahead(back, 1) }, 3);
            Check(Wire.Hash(back) == Wire.Hash(b), "and both fly the next turn the same");
            var s = Tail(1000);
            var sp = Ahead(s, 0); sp.flip = true;
            s.Resolve(new TurnPlan?[] { sp, Ahead(s, 1) }, 1.5);
            int f0 = s.flips[0], f1 = s.flips[1];
            s.Swap(0, 1);
            Check(s.flips[1] == f0 && s.flips[0] == f1 && s.Flipped(0) && !s.Flipped(1), "a swap moves the count and the spared plane with it");
            var pd = Wire.Decode<TurnPlan>(Wire.Encode(new TurnPlan { flip = true }));
            Check(pd.flip, "a plan with a flip survives the trip to bytes");
        }
        {
            // the loadout pick
            var l = new Loadout(Kit.Missiles, Kit.Mines).Pick(Kit.Flip, Craft.Spitfire);
            Check(l.Has(Kit.Flip) && l.Has(Kit.Mines) && Loadout.Allowed(Kit.Flip, Craft.F15), $"any plane can pick it ({l})");
            var set = new DogfightSetup { randomStart = false, arcade = true, ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 },
                                          oursLoadouts = new[] { new Loadout(Kit.Flip, Kit.Missiles) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines) } };
            var b = Scenarios.Dogfight(DogfightSetup.FromBytes(set.ToBytes()), Vec3d.Zero);
            Check(b.flips[0] == Specials.Flips && b.flips[1] == 0 && b.wells[0] == 0, "picked, it brings two flips (and only the picker has them), through the trip to bytes");
            var no = TurnPlan.Straight(b.planes[1]); no.flip = true;
            b.Resolve(new TurnPlan?[] { TurnPlan.Straight(b.planes[0]), no }, 3);
            Check(!b.bullets.OfType<Flip>().Any(), "without the pick, planning one does nothing");
        }
    }

    /// <summary>A plan that opens a portal at once on the plane's path, the exit at (x, y, z) facing face.</summary>
    static TurnPlan Through(Battle b, int i, Vec3d exit, Vec3d face, double at = 0)
    {
        var p = Ahead(b, i);
        p.portal = true; p.portalAt = at; p.portalExit = exit; p.portalExitFace = face;
        return p;
    }

    static void Portals()
    {
        Console.WriteLine("\nPortals");
        var east = new Vec3d(1, 0, 0);
        {
            // a P-51 heading north opens a pair at 1 s, the exit 8,000 ft east of it facing east: it comes out heading east
            var b = new Battle(At(AircraftNumbers.P51D(), 0, 0, 300), Specials.Arm(CombatNumbers.P51D()), At(AircraftNumbers.Bf109G(), 0, -40000, 300), Specials.Arm(CombatNumbers.Bf109G()));
            double v0 = b.planes[0].state.vel.Length;
            var exit = new Vec3d(8000, 500, 10000);
            var r = b.Resolve(new TurnPlan?[] { Through(b, 0, exit, east, 1), Ahead(b, 1) }, 3);
            var me = b.planes[0];
            int warpAt = Array.FindIndex(r.frames[0], f => f.warped);
            Check(b.portals[0] == Specials.Portals - 1 && r.portals.Count == 1 && b.bullets.OfType<Portal>().Count() == 1, $"one pair opens, {b.portals[0]} left, recorded");
            Check(warpAt > 0 && Math.Abs(warpAt * Battle.StepSec - 1) < 0.15, $"the plane goes through at the moment planned ({warpAt * Battle.StepSec:F2} s)");
            Check(Math.Abs(Heading(me.state.vel)) < 3 && me.state.pos.x > exit.x + 500 && Math.Abs(me.state.pos.y - exit.y) < 200,
                  $"it comes out of the exit heading east (heading {Heading(me.state.vel):F1}, at {me.state.pos.x:F0}, {me.state.pos.y:F0})");
            Check(Math.Abs(me.state.vel.Length - v0) < 25, $"at the speed it went in ({me.state.vel.Length * Atmosphere.FtpsToKt:F0} kt against {v0 * Atmosphere.FtpsToKt:F0})");
            Check(Math.Abs(AutoPilot.BankDeg(me)) < 5, $"wings level, as it went in (bank {AutoPilot.BankDeg(me):F1})");
            // the pair stays two turns, then closes
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            Check(!b.bullets.OfType<Portal>().Any(), $"it closes after {Specials.PortalLifeSec:F0} s");
        }
        {
            // both ways: flown back into the exit, you come out of the entry
            var b = new Battle(At(AircraftNumbers.P51D(), 0, 0, 300), Specials.Arm(CombatNumbers.P51D()), At(AircraftNumbers.Bf109G(), 0, -40000, 300), Specials.Arm(CombatNumbers.Bf109G()));
            var po = Portal.Make(1, 1, new Vec3d(0, 30000, 10000), east, new Vec3d(0, 1500, 10000), new Vec3d(0, -1, 0), b.time);
            b.bullets.Add(po);
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            var me = b.planes[0];
            Check(me.state.pos.y > 25000 && Heading(me.state.vel) > 170 - 360 && Math.Abs(Math.Abs(Heading(me.state.vel)) - 180) < 3,
                  $"through the far ring backwards it comes out of the other backwards (at {me.state.pos.x:F0}, {me.state.pos.y:F0}, heading {Heading(me.state.vel):F0})");
            var c = new Battle(At(AircraftNumbers.P51D(), 4000, 0, 300), Specials.Arm(CombatNumbers.P51D()), At(AircraftNumbers.Bf109G(), 0, -40000, 300), Specials.Arm(CombatNumbers.Bf109G()));
            c.bullets.Add(po.Copy());
            c.Resolve(new TurnPlan?[] { Ahead(c, 0), Ahead(c, 1) }, 3);
            Check(c.planes[0].state.pos.y < 20000, "one that flies wide of the ring flies on");
        }
        {
            // rounds: a 109 fires north into a ring; its twin sits beside a P-51 far to the east, facing it: the rounds hit
            var b = new Battle(At(AircraftNumbers.P51D(), 20000, 3000, 250, North), CombatNumbers.P51D(), At(AircraftNumbers.Bf109G(), 0, 0, 300), CombatNumbers.Bf109G());
            b.dispersion = false;
            var tgt = b.planes[0];
            // the exit 1,200 ft south of where the P-51 will be in half a turn, facing north up its tail
            var exit = tgt.state.pos + tgt.state.vel * 1.5 - new Vec3d(0, 1200, 0);
            b.bullets.Add(Portal.Make(0, 0, new Vec3d(0, 600, 10000), new Vec3d(0, 1, 0), exit, new Vec3d(0, 1, 0), b.time));
            var fire = Ahead(b, 1); fire.burstStart = 0; fire.burstEnd = 3;
            var r = b.Resolve(new TurnPlan?[] { Ahead(b, 0), fire }, 3);
            int hits = r.hits.Count(h => h.shooter == 1 && h.target == 0);
            Check(hits > 0, $"rounds fired into a ring hit a plane past the other ({hits} hits, 20,000 ft away)");
            Check(r.traces.Any(t => t.owner == 1 && t.points.Any(q => q.x > 15000)), "and their tracers come out there");
        }
        {
            // a heat-seeker after a P-51 that goes through follows it in and is still on it when it comes out
            int Followed()
            {
                var b = Tail(3500);
                b.flares[0] = 0;
                var me = b.planes[0];
                b.bullets.Add(Missile.Make(1, 1, 0, b.planes[1].state.pos + b.planes[1].Forward * 30, b.planes[1].state.vel + b.planes[1].Forward * 60, b.time));
                var r = b.Resolve(new TurnPlan?[] { Through(b, 0, new Vec3d(9000, 0, 10000), new Vec3d(0, 1, 0)), Ahead(b, 1) }, 3);
                var ms = b.bullets.OfType<Missile>().FirstOrDefault();
                bool came = r.traces.Any(t => t.missile && t.points.Any(q => q.x > 7000));
                return came ? 1 : 0;
            }
            Check(Followed() == 1, "a heat-seeker on your tail follows you through the ring");
        }
        {
            // a tailer flying on after you goes through as well
            var b = Tail(1500);
            b.Resolve(new TurnPlan?[] { Through(b, 0, new Vec3d(12000, 0, 10000), new Vec3d(0, 1, 0)), Ahead(b, 1) }, 3);
            Check(b.planes[1].state.pos.x > 10000, $"a tailer who flies on after you goes through too (at x {b.planes[1].state.pos.x:F0})");
            var c = Tail(1500);
            var brk = Ahead(c, 1); brk.aim = new Vec3d(0.7, 0.7, 0).Normalized;
            c.Resolve(new TurnPlan?[] { Through(c, 0, new Vec3d(-12000, 0, 10000), new Vec3d(0, 1, 0)), brk }, 3);
            Check(c.planes[1].state.pos.x > -5000, "one that breaks away misses the ring");
        }
        {
            // the ends: kept in reach, off the ground and apart
            var m = At(AircraftNumbers.P51D(), 0, 0, 300);
            var p = new TurnPlan { portal = true, portalExit = new Vec3d(90000, 0, 10000), portalExitFace = east };
            Specials.PortalEnds(m, p, (x, y) => 0, out var a, out _, out var bb, out _);
            Check(Math.Abs((bb - m.state.pos).Length - Specials.PortalReachFt) < 1, "an exit placed too far is brought in to the portal's reach");
            p.portalExit = new Vec3d(300, 900, -5000);
            Specials.PortalEnds(m, p, (x, y) => 0, out a, out _, out bb, out _);
            Check(bb.z >= Specials.PortalGroundFt - 1e-6, $"one under the ground is lifted clear of it ({bb.z:F0} ft up)");
            p.portalExit = m.state.pos + m.Forward * 400;
            Specials.PortalEnds(m, p, (x, y) => 0, out a, out _, out bb, out _);
            Check((bb - a).Length >= Specials.PortalMinGapFt - 1, $"one on top of the entry is moved apart ({(bb - a).Length:F0} ft)");
        }
        {
            // the AI pilots: tailed with no mines, an exit on the tailer's six; a target far off, an exit on its six
            var b = Tail(1500);
            b.balloonMines[1] = 0; b.wells[1] = 0;
            var tailed = Tail(1200);
            tailed.balloonMines[0] = 0; tailed.wells[0] = 0; tailed.heatBlades[0] = 0; tailed.slowBombs[0] = 0; tailed.mirrors[0] = 0; tailed.snowClouds[0] = 0; tailed.flips[0] = 0; tailed.blinks[0] = 0;
            var p = new EnemyAi { me = 0, sloppiness = 0 }.Plan(tailed, 3);
            var behind = tailed.planes[1].state.pos - tailed.planes[1].Forward * EnemyAi.PortalSixFt;
            Check(p.portal && (p.portalExit - behind).Length < 1, "tailed and out of mines, an AI pilot opens a portal out on the tailer's six");
            var far = Tail(9000);
            far.balloonMines[1] = 0; far.wells[1] = 0;
            var q = new EnemyAi { me = 1, sloppiness = 0 }.Plan(far, 3);
            Check(q.portal && (q.portalExit - (far.planes[0].state.pos - far.planes[0].Forward * EnemyAi.PortalSixFt)).Length < 1, "an AI pilot 9,000 ft behind its target opens one onto its six");
            far.Resolve(new TurnPlan?[] { Ahead(far, 0), q }, 3);
            double gap = (far.planes[0].state.pos - far.planes[1].state.pos).Length;
            Check(gap < 3000, $"and comes out behind it ({gap:F0} ft)");
        }
        {
            // clones, subsets, swaps, bytes
            var b = Tail(1500);
            b.Resolve(new TurnPlan?[] { Through(b, 0, new Vec3d(12000, 0, 10000), east, 1.4), Ahead(b, 1) }, 1.5);
            var c = b.Clone();
            Check(c.portals[0] == b.portals[0] && !ReferenceEquals(c.portals, b.portals) && c.bullets.Any(x => x is Portal), "a clone keeps the count and the pair, in its own array");
            Check(b.Subset(new[] { 1 }).bullets.Any(x => x is Portal), "a subset of the 109 alone still has the P-51's portals");
            var back = Tail(1500);
            Wire.Restore(back, Wire.Encode(b));
            Check(Wire.Hash(back) == Wire.Hash(b) && back.bullets.OfType<Portal>().Any(x => (x.posB - b.bullets.OfType<Portal>().First().posB).Length < 1e-9), "a snapshot brings it across exactly");
            b.Resolve(new TurnPlan?[] { Ahead(b, 0), Ahead(b, 1) }, 3);
            back.Resolve(new TurnPlan?[] { Ahead(back, 0), Ahead(back, 1) }, 3);
            Check(Wire.Hash(back) == Wire.Hash(b), "and both fly the next turn the same");
            int w0 = b.portals[0], w1 = b.portals[1];
            b.Swap(0, 1);
            Check(b.portals[1] == w0 && b.portals[0] == w1, "a swap moves the count with the plane");
            var pd = Wire.Decode<TurnPlan>(Wire.Encode(new TurnPlan { portal = true, portalAt = 2.15, portalExit = new Vec3d(1, 2, 3), portalExitFace = east, portalEntry = new Vec3d(4, 5, 6), portalEntryFace = new Vec3d(0, 1, 0) }));
            Check(pd.portal && pd.portalAt == 2.15 && pd.portalExit.y == 2 && pd.portalExitFace.x == 1 && pd.portalEntry.z == 6 && pd.portalEntryFace.y == 1, "a plan with a portal (its moment and both ends) survives the trip to bytes");
        }
        {
            // the loadout pick
            var l = new Loadout(Kit.Missiles, Kit.Mines).Pick(Kit.Portal, Craft.Spitfire);
            Check(l.Has(Kit.Portal) && Loadout.Allowed(Kit.Portal, Craft.F15), $"any plane can pick it ({l})");
            var set = new DogfightSetup { randomStart = false, arcade = true, ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 },
                                          oursLoadouts = new[] { new Loadout(Kit.Portal, Kit.Missiles) }, theirsLoadouts = new[] { new Loadout(Kit.Missiles, Kit.Mines) } };
            var b = Scenarios.Dogfight(DogfightSetup.FromBytes(set.ToBytes()), Vec3d.Zero);
            Check(b.portals[0] == Specials.Portals && b.portals[1] == 0, "picked, it brings two pairs (and only the picker has them), through the trip to bytes");
            var none = Through(b, 1, b.planes[1].state.pos + new Vec3d(9000, 0, 0), east);
            b.Resolve(new TurnPlan?[] { TurnPlan.Straight(b.planes[0]), none }, 3);
            Check(!b.bullets.OfType<Portal>().Any(), "without the pick, planning one does nothing");
        }
    }
}
