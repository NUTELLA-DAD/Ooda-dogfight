// Checks of the pieces online play stands on, without a network: a turn flown twice from the same plans comes out
// the same to the bit, a snapshot brings another battle exactly in step, two machines keeping the aircraft in
// different orders still fly the same turn, plans survive the trip to bytes, and the planes are shared out fairly.
// Usage: dotnet run   (exit code = failures)
using System;
using System.Linq;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using Ooda.Net;

static class Program
{
    static int fails;
    static void Check(bool ok, string what) { if (!ok) fails++; Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}"); }

    const double TurnSec = 3;

    static Battle Fight(int ours, int theirs) => Scenarios.Dogfight(Scenarios.Start.HeadOn, new Vec3d(0, 0, 0), ours: ours, theirs: theirs);

    /// <summary>An AI pilot in every seat (by index), as the host would run them.</summary>
    static EnemyAi[] Pilots(Battle b) => Enumerable.Range(0, b.Count).Select(i => new EnemyAi
    {
        me = i, rng = new Lcg(100u + (uint)i), ignoreObstacles = true,
        role = b.side[i] == 0 ? EnemyAi.Role.Fighter : EnemyAi.Role.Hunter,
    }).ToArray();

    static TurnPlan?[] Plan(Battle b, EnemyAi[] pilots)
    {
        var plans = new TurnPlan?[b.Count];
        for (int i = 0; i < b.Count; i++) if (!b.Out(i) && !b.InFormation(i)) plans[i] = pilots[i].Plan(b, TurnSec);
        return plans;
    }

    static int Main()
    {
        Console.WriteLine("Same plans, same turn");
        {
            var b = Fight(3, 3); var pilots = Pilots(b);
            bool same = true; int turns = 0, hits = 0;
            for (int t = 0; t < 12 && !b.Over; t++)
            {
                var plans = Plan(b, pilots);
                var again = b.Clone();
                var r = b.Resolve(plans, TurnSec, true);
                again.Resolve(plans, TurnSec, false);
                same &= Wire.Hash(b) == Wire.Hash(again);
                hits += r.hits.Count; turns++;
            }
            Check(same, $"{turns} turns of a 3 v 3, each flown twice (recorded and not), hash the same every time ({hits} hits along the way)");
            var c = b.Clone(); c.planes[2].state.pos = c.planes[2].state.pos + new Vec3d(0, 0, 1e-9);
            Check(Wire.Hash(c) != Wire.Hash(b), "a billionth of a foot on one plane changes the hash");
        }

        Console.WriteLine("\nSnapshot");
        {
            var host = Fight(2, 2); var pilots = Pilots(host);
            for (int t = 0; t < 12 && (t < 2 || host.bullets.Count == 0); t++)
            {
                var p = Plan(host, pilots);
                if (t >= 1 && p[0].HasValue) { var p0 = p[0].Value; p0.burstStart = 2.4; p0.burstEnd = 3.0; p[0] = p0; }
                host.Resolve(p, TurnSec, true);   // until rounds are in the air
            }
            var snap = Wire.Encode(host);
            var client = Fight(2, 2);   // the same mission, still at the start
            var myNumbers = client.planes[0].numbers;
            Wire.Restore(client, snap);
            Check(Wire.Hash(client) == Wire.Hash(host), $"a fresh battle restored from a {snap.Length / 1024.0:F1} KB snapshot hashes the same as the host's");
            Check(ReferenceEquals(client.planes[0].numbers, myNumbers), "the client keeps its own aircraft numbers");
            Check(host.bullets.Count > 0 && client.bullets.Count == host.bullets.Count && client.bullets.Select(x => x.GetType()).SequenceEqual(host.bullets.Select(x => x.GetType())), $"the {host.bullets.Count} rounds in the air come across");
            bool same = true;
            for (int t = 0; t < 6 && !host.Over; t++)
            {
                var plans = Plan(host, pilots);
                host.Resolve(plans, TurnSec, true); client.Resolve(plans, TurnSec, true);
                same &= Wire.Hash(client) == Wire.Hash(host);
            }
            Check(same, "and both fly on in step for 6 more turns from the same plans");
            bool threw = false;
            try { Wire.Restore(Fight(2, 3), snap); } catch (System.IO.InvalidDataException) { threw = true; }
            Check(threw, "a snapshot of a 2 v 2 refuses to land on a 2 v 3");
        }

        Console.WriteLine("\nTwo orders, one turn");
        {
            // the host keeps wire order; the friend has Tabbed about, so its lists are in another order
            var host = Fight(4, 4); var pilots = Pilots(host);
            var friend = host.Clone();   // Swap gives the friend its own side and combat arrays: a clone shares them until then
            var seats = new Seating(friend.Count, 1);
            var rnd = new Random(7);
            for (int k = 0; k < 20; k++) { int a = rnd.Next(friend.Count), c = rnd.Next(friend.Count); friend.Swap(a, c); seats.Swapped(a, c); }
            Check(!Enumerable.Range(0, seats.Count).All(i => seats.wireOf[i] == i), "the friend's order is shuffled");
            var hostSeats = new Seating(host.Count, 0);
            bool same = true, framesMatch = true, hitsMatch = true; int turns = 0;
            for (int t = 0; t < 10 && !host.Over; t++)
            {
                var wirePlans = Plan(host, pilots);   // by wire id
                var rh = host.Resolve(wirePlans, TurnSec, true);
                var rf = seats.ResolveInWireOrder(friend, seats.PlansToLocal(wirePlans), TurnSec, true);
                same &= hostSeats.Hash(host) == seats.Hash(friend);
                for (int l = 0; l < friend.Count; l++)
                    framesMatch &= rf.frames[l].Last().pos.Equals(rh.frames[seats.wireOf[l]].Last().pos);
                hitsMatch &= rf.hits.Count == rh.hits.Count && rf.hits.Zip(rh.hits, (f, h) => seats.wireOf[f.target] == h.target).All(x => x);
                turns++;
            }
            Check(same, $"{turns} turns of a 4 v 4, the friend's in its own order: the wire-order hash agrees every turn");
            Check(framesMatch && hitsMatch, "the friend's playback frames and hits come back under its own numbering");
            var snap = seats.Snapshot(friend);
            var fresh = Fight(4, 4);
            new Seating(fresh.Count, 0).Restore(fresh, snap);
            Check(Wire.Hash(fresh) == Wire.Hash(host), "the friend's snapshot, taken in wire order, lands on a battle in wire order");
        }

        Console.WriteLine("\nPlans on the wire");
        {
            var b = Fight(2, 2);
            var plans = new TurnPlan?[]
            {
                new TurnPlan { aim = new Vec3d(0.6, 0.8, 0), throttle = 0.75, wep = true, burstStart = 0.5, burstEnd = 1.25, missile = true, missileTarget = 3, overpull = 0.2 },
                null,
                new TurnPlan { throttle = 1, marks = new[] { new Mark(0, 0, 1), new Mark(1.0) { bankDeg = 60 }, new Mark(2.0) { throttle = 0, wep = false } } },
                TurnPlan.Holding(),
            };
            var bytes = Wire.Encode(plans);
            var back = Wire.Decode<TurnPlan?[]>(bytes);
            Check(Wire.Encode(back).SequenceEqual(bytes) && back[1] == null && back[2].Value.marks[1].bankDeg == 60 && back[2].Value.marks[2].g == null && back[0].Value.missileTarget == 3,
                  $"four plans (one empty, one with timeline points) in {bytes.Length} bytes and back");
            var r1 = b.Clone(); r1.Resolve(plans, TurnSec, false);
            var r2 = b.Clone(); r2.Resolve(back, TurnSec, false);
            Check(Wire.Hash(r1) == Wire.Hash(r2), "they fly the same turn as the originals");
            var seats = new Seating(b.Count, 0); seats.Swapped(0, 3);
            var w = seats.PlansToWire(seats.PlansToLocal(plans));
            Check(w[0].Value.missileTarget == 3 && seats.PlansToLocal(plans)[3].Value.missileTarget == 0, "a missile's target is renamed with the planes");
        }

        Console.WriteLine("\nSharing the planes");
        {
            string Seats(Battle b, Seating s) => string.Join(" ", Enumerable.Range(0, b.Count).Select(i => s.SeatOf(i) == Seating.Ai ? "ai" : $"p{s.SeatOf(i)}"));
            var four = Fight(4, 4); var s4 = new Seating(four.Count, 0); s4.ShareOurs(four, 2);
            int Of(Seating s, int p) => s.seat.Count(x => x == p);
            Check(Of(s4, 0) == 2 && Of(s4, 1) == 2 && Of(s4, Seating.Ai) == 4, $"4 v 4 co-op between two: two each, the 109s to the AI ({Seats(four, s4)})");
            var three = Fight(3, 2); var s3 = new Seating(three.Count, 1); s3.ShareOurs(three, 2);
            Check(Of(s3, 0) == 2 && Of(s3, 1) == 1 && s3.Mine(s3.FirstMine()) && three.side[s3.FirstMine()] == 0, $"3 v 2 co-op: the host two, the friend one ({Seats(three, s3)})");
            var vs = Fight(2, 3); var sv = new Seating(vs.Count, 1); sv.SideAgainstSide(vs);
            Check(Enumerable.Range(0, vs.Count).All(i => sv.SeatOf(i) == vs.side[i]), $"2 v 3 player against player: each flies a side ({Seats(vs, sv)})");
            vs.Swap(0, 1); sv.Swapped(0, 1);
            Check(sv.Mine(0) && vs.side[0] == 1 && !sv.Mine(1), "after a swap (Tab) the seats follow the planes");
        }


        Console.WriteLine("\nOver the network (localhost)");
        {
            bool Until(Func<bool> done, double sec = 5)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (!done() && sw.Elapsed.TotalSeconds < sec) System.Threading.Thread.Sleep(5);
                return done();
            }
            var host = NetSession.Host("test", "Kenny", 0);
            var friend = NetSession.Join("127.0.0.1", host.link.Port, "test", "Sam");
            Check(Until(() => { host.Pump(); friend.Pump(); return host.Ready && friend.Ready; }), $"host and friend connect on port {host.link.Port} and say hello");
            Check(host.friendName == "Sam" && friend.friendName == "Kenny", "each knows the other's name");

            foreach (bool versus in new[] { false, true })
            {
                var dog = new DogfightSetup { ours = new[] { Craft.Mustang, Craft.Spitfire, Craft.Phantom }, theirs = new[] { Craft.Bf109, Craft.Bf109, Craft.Mustang }, randomStart = true, easyAimOurs = !versus }.Resolved(new Random(versus ? 3 : 4));
                var setup = new SetupMsg { dogfight = dog.ToBytes(), versus = versus, fight = versus ? 2 : 1 };
                host.Send(Msg.Setup, setup);
                Check(Until(() => { friend.Pump(); if (friend.TryNext(out var ty, out var d) && ty == Msg.Setup) friend.setup = NetSession.Read<SetupMsg>(d); else if (ty != 0) Console.WriteLine("got " + ty); return friend.setup != null && friend.setup.fight == setup.fight; }), $"the friend gets the {(versus ? "versus" : "co-op")} fight's setup");
                host.setup = setup;
                Battle Build(SetupMsg st) => Scenarios.Dogfight(DogfightSetup.FromBytes(st.dogfight), new Vec3d(0, 0, 0));
                var hb = Build(host.setup); var fb = Build(friend.setup);
                host.SeatFor(hb); friend.SeatFor(fb);
                // the friend sits in its own first plane, as the battle screen does
                int first = friend.seating.FirstMine(); fb.Swap(0, first); friend.seating.Swapped(0, first);
                Check(friend.seating.Mine(0) && fb.side[0] == (versus ? 1 : 0), $"the friend is in its own plane, a {fb.planes[0].numbers.name}");
                var hp = Pilots(hb); var fp = Pilots(fb);
                for (int i = 0; i < fb.Count; i++) fp[i].me = i;
                bool same = true, ordersCame = true; int turns = 0;
                for (int t = 0; t < 8 && !hb.Over; t++)
                {
                    // each plans its own planes (the host the AI's too); the friend changes an order on its plane
                    var fplans = Plan(fb, fp);
                    fb.orders[0] = t % 2 == 0 ? Order.YouControl : Order.AutoFight;
                    friend.Send(Msg.Plans, Lockstep.Mine(fb, friend.seating, fplans, false, setup.fight));
                    var hplans = Plan(hb, hp);
                    var mine = Lockstep.Mine(hb, host.seating, hplans, true, setup.fight);
                    PlansMsg got = null;
                    Until(() => { host.Pump(); if (host.TryNext(out var ty, out var d) && ty == Msg.Plans) got = NetSession.Read<PlansMsg>(d); return got != null; });
                    var turn = Lockstep.Merge(hb, host.seating, mine, got, 1, TurnSec);
                    Lockstep.Apply(hb, host.seating, turn);
                    host.seating.ResolveInWireOrder(hb, host.seating.PlansToLocal(turn.plans), turn.turnSec);
                    turn.hash = host.seating.Hash(hb);
                    host.Send(Msg.Turn, turn);
                    TurnMsg tm = null;
                    Until(() => { friend.Pump(); if (friend.TryNext(out var ty, out var d) && ty == Msg.Turn) tm = NetSession.Read<TurnMsg>(d); return tm != null; });
                    Lockstep.Apply(fb, friend.seating, tm);
                    ordersCame &= hb.orders[host.seating.LocalOf(friend.seating.wireOf[0])] == fb.orders[0];
                    friend.seating.ResolveInWireOrder(fb, friend.seating.PlansToLocal(tm.plans), tm.turnSec);
                    same &= friend.seating.Hash(fb) == tm.hash;
                    turns++;
                }
                Check(same && turns > 3, $"{(versus ? "versus" : "co-op")} 3 v 3 of mixed types ({dog.start}): {turns} turns through the sockets, the friend's hash matches the host's every turn");
                Check(ordersCame, "the friend's orders for its planes reach the host's battle");
            }

            // a resync: the friend's battle knocked out of step takes the host's snapshot
            {
                host.setup = new SetupMsg(); friend.setup = new SetupMsg();   // co-op
                var hb = Scenarios.Dogfight(Scenarios.Start.HeadOn, new Vec3d(0, 0, 0), ours: 2, theirs: 2); host.SeatFor(hb);
                var fb = hb.Clone(); friend.SeatFor(fb); fb.Swap(0, 2); friend.seating.Swapped(0, 2);
                fb.planes[2].state.pos = fb.planes[2].state.pos + new Vec3d(5, 0, 0);
                Check(friend.seating.Hash(fb) != host.seating.Hash(hb), "a friend's battle out of step by 5 ft hashes differently");
                host.Send(Msg.Snapshot, new SnapshotMsg { data = host.seating.Snapshot(hb) });
                SnapshotMsg sm = null;
                Until(() => { friend.Pump(); if (friend.TryNext(out var ty, out var d) && ty == Msg.Snapshot) sm = NetSession.Read<SnapshotMsg>(d); return sm != null; });
                friend.seating.Restore(fb, sm.data);
                Check(friend.seating.Hash(fb) == host.seating.Hash(hb) && friend.seating.Mine(0), $"after the {sm.data.Length} byte snapshot it is back in step, still in its own plane");
            }

            friend.Close();
            Check(Until(() => host.link.Lost, 3), $"the friend leaves and the host knows at once: \"{host.Problem}\"");
            host.Close();

            var other = NetSession.Host("build A", "Kenny", 0);
            var wrong = NetSession.Join("127.0.0.1", other.link.Port, "build B", "Sam");
            Until(() => { other.Pump(); wrong.Pump(); return other.Problem != null && wrong.Problem != null; });
            Check(!other.Online && !wrong.Online && other.Problem != null, $"two different builds refuse each other: \"{other.Problem}\"");
            other.Close(); wrong.Close();

            var nobody = NetSession.Join("127.0.0.1", 1, "test", "Sam");
            Check(Until(() => nobody.link.Lost, 12), $"joining where no one hosts gives up with a reason: \"{nobody.Problem}\"");
            Check(NetLink.ParseAddress("100.64.1.2:9000", out var hh, out var pp) && hh == "100.64.1.2" && pp == 9000 && NetLink.ParseAddress("kenny-pc", out hh, out pp) && pp == NetLink.DefaultPort, "addresses with and without a port");
        }

        Console.WriteLine("\nThe dogfight setup");
        {
            var setup = new DogfightSetup
            {
                ours = new[] { Craft.Spitfire, Craft.Phantom, Craft.Mustang }, theirs = new[] { Craft.Bf109, Craft.Mustang },
                randomStart = true, range = DogfightSetup.Range.Far, height = DogfightSetup.Height.High, speed = DogfightSetup.Pace.Fast, easyAimOurs = false, straightMissiles = true,
                oursPilots = new[] { PilotKind.Wizard, PilotKind.Usual, PilotKind.Skeleton }, theirsPilots = new[] { PilotKind.Bear, PilotKind.Tiger },
            };
            var fixedOne = setup.Resolved(new Random(5));
            var back = DogfightSetup.FromBytes(fixedOne.ToBytes());
            Check(!fixedOne.randomStart && back.ToBytes().SequenceEqual(fixedOne.ToBytes()) && back.ours.SequenceEqual(setup.ours) && back.theirs.SequenceEqual(setup.theirs),
                  $"a setup survives the trip to bytes ({fixedOne.ToBytes().Length} bytes), its random start fixed ({fixedOne.start})");
            Check(back.oursPilots.SequenceEqual(setup.oursPilots) && back.theirsPilots.SequenceEqual(setup.theirsPilots),
                  $"the pilots survive it too ({string.Join(", ", back.oursPilots)} against {string.Join(", ", back.theirsPilots)})");
            var resized = setup.Copy(); resized.ours = DogfightSetup.Resize(resized.ours, 4); resized.theirs = DogfightSetup.Resize(resized.theirs, 1); resized.FitPilots();
            Check(resized.oursPilots.Length == 4 && resized.oursPilots[3] == PilotKind.Usual && resized.oursPilots[0] == PilotKind.Wizard && resized.theirsPilots.Length == 1,
                  "resizing a side keeps its pilots and gives new planes the usual one");
            var v1 = fixedOne.ToBytes().Take(1 + 1 + 3 + 1 + 2 + 6).ToArray(); v1[0] = 1;
            var old = DogfightSetup.FromBytes(v1);
            Check(old.oursPilots.Length == 3 && old.oursPilots.All(x => x == PilotKind.Usual) && old.theirs.SequenceEqual(setup.theirs),
                  "a setup saved by the build before the pilots still reads, everyone with the usual pilot");
            var centre = new Vec3d(0, -26000, 0);
            var a = Scenarios.Dogfight(fixedOne, centre, 3600, 300, 3000);
            var b = Scenarios.Dogfight(back, centre, 3600, 300, 3000);
            Check(Wire.Hash(a) == Wire.Hash(b), "the same bytes build the same battle on both machines");
            bool types = a.Count == 5 && DogfightSetup.Of(a.planes[0].numbers) == Craft.Spitfire && DogfightSetup.Of(a.planes[1].numbers) == Craft.Bf109
                      && DogfightSetup.Of(a.planes[2].numbers) == Craft.Phantom && DogfightSetup.Of(a.planes[3].numbers) == Craft.Mustang && DogfightSetup.Of(a.planes[4].numbers) == Craft.Mustang
                      && a.side[2] == 0 && a.side[3] == 0 && a.side[4] == 1 && a.missiles[2] == 4;
            Check(types, "each plane flies its own type, in the battle's order (you, their lead, your wingmen, their others), the F-4 with 4 missiles");
            Check(Math.Abs(a.planes[0].state.pos.z - (3600 + 4400)) < 1500 && Math.Abs(a.planes[0].Kias - 380) < 2 && a.combat[3].hitRadiusFt < 28,
                  $"high and fast: {a.planes[0].state.pos.z:F0} ft, {a.planes[0].Kias:F0} KIAS; no easy aim for side against side");
            var lightning = new DogfightSetup { ours = new[] { Craft.P38, Craft.Mustang }, theirs = new[] { Craft.Bf109, Craft.P38 }, randomStart = false,
                                                oursPilots = new[] { PilotKind.Spectre, PilotKind.Wolf }, theirsPilots = new[] { PilotKind.Weasel, PilotKind.Wizard } };
            var lb = DogfightSetup.FromBytes(lightning.ToBytes());
            var lf = Scenarios.Dogfight(lb, centre, 3600, 300, 3000);
            Check(lb.ours.SequenceEqual(lightning.ours) && lb.theirs.SequenceEqual(lightning.theirs) && lb.theirsPilots[1] == PilotKind.Wizard && lb.oursPilots[0] == PilotKind.Spectre && lb.theirsPilots[0] == PilotKind.Weasel
                  && DogfightSetup.Of(lf.planes[0].numbers) == Craft.P38 && DogfightSetup.Of(lf.planes[3].numbers) == Craft.P38 && lf.combat[3].guns.StartsWith("20 mm + 4"),
                  "the P-38 (and the spectre and the weasel flying them) survives the trip to bytes and flies as a P-38 with its nose guns, on either side");
            var zeros = new DogfightSetup { ours = new[] { Craft.Zero, Craft.Spitfire }, theirs = new[] { Craft.Zero }, randomStart = false,
                                            oursPilots = new[] { PilotKind.Koi, PilotKind.Lion }, theirsPilots = new[] { PilotKind.Penguin } };
            var zb = DogfightSetup.FromBytes(zeros.ToBytes());
            var zf = Scenarios.Dogfight(zb, centre, 3600, 300, 3000);
            Check(zb.ours.SequenceEqual(zeros.ours) && zb.oursPilots.SequenceEqual(zeros.oursPilots) && zb.theirsPilots[0] == PilotKind.Penguin
                  && DogfightSetup.Of(zf.planes[0].numbers) == Craft.Zero && DogfightSetup.Of(zf.planes[1].numbers) == Craft.Zero && zf.combat[1].toughness < zf.combat[2].toughness,
                  "the Zero, the koi, the lion and the penguin survive the trip to bytes; the Zero flies as a Zero on either side, and breaks easier");
            var eagles = new DogfightSetup { ours = new[] { Craft.F15 }, theirs = new[] { Craft.Zero, Craft.F15 }, randomStart = false, straightMissiles = true,
                                             oursPilots = new[] { PilotKind.Bear }, theirsPilots = new[] { PilotKind.Usual, PilotKind.Usual } };
            var eb = DogfightSetup.FromBytes(eagles.ToBytes());
            var ef = Scenarios.Dogfight(eb, centre, 3600, 300, 3000);
            Check(eb.ours.SequenceEqual(eagles.ours) && eb.theirs.SequenceEqual(eagles.theirs) && eb.oursPilots[0] == PilotKind.Bear
                  && DogfightSetup.Of(ef.planes[0].numbers) == Craft.F15 && DogfightSetup.Of(ef.planes[2].numbers) == Craft.F15 && ef.missiles[0] == 4 && ef.planes[0].numbers.thrustV0Kt > 1000,
                  "the F-15 survives the trip to bytes and flies as a jet with 4 missiles, on either side, with any pilot");
            var flankers = new DogfightSetup { ours = new[] { Craft.Su27, Craft.F15 }, theirs = new[] { Craft.Su27 }, randomStart = false, straightMissiles = true,
                                               oursPilots = new[] { PilotKind.Usual, PilotKind.Fox }, theirsPilots = new[] { PilotKind.Tiger } };
            var fb = DogfightSetup.FromBytes(flankers.ToBytes());
            var ff = Scenarios.Dogfight(fb, centre, 3600, 300, 3000);
            Check(fb.ours.SequenceEqual(flankers.ours) && fb.theirs.SequenceEqual(flankers.theirs) && fb.theirsPilots[0] == PilotKind.Tiger
                  && DogfightSetup.Of(ff.planes[0].numbers) == Craft.Su27 && DogfightSetup.Of(ff.planes[1].numbers) == Craft.Su27 && DogfightSetup.Of(ff.planes[2].numbers) == Craft.F15
                  && ff.planes[0].numbers.thrustV0Kt > 1000 && ff.combat[0].radarRangeFt > 0 && ff.combat[0].radarMissiles == 2 && ff.planes[0].numbers.rocketG == 0,
                  "the Su-27 survives the trip to bytes and flies as a jet with a radar and two radar missiles and no rocket, on either side, with any pilot");
            var easy = Scenarios.Dogfight(new DogfightSetup { ours = new[] { Craft.Bf109 }, theirs = new[] { Craft.Mustang }, randomStart = false }, centre);
            Check(easy.combat[0].hitRadiusFt == 28 && easy.combat[1].hitRadiusFt < 28, "against the AI your guns get the easy aim whatever you fly, and an enemy P-51 doesn't");

            // every start: the two leads apart, nobody on top of anybody, and each flies a few turns
            bool allOk = true; string worst = "";
            foreach (Scenarios.Start st in Enum.GetValues(typeof(Scenarios.Start)))
                foreach (DogfightSetup.Range rg in Enum.GetValues(typeof(DogfightSetup.Range)))
                {
                    var s4 = new DogfightSetup { ours = DogfightSetup.Resize(new[] { Craft.Mustang }, 4), theirs = DogfightSetup.Resize(new[] { Craft.Phantom }, 4), randomStart = false, start = st, range = rg };
                    var f = Scenarios.Dogfight(s4, centre, 3600, 300, 3000);
                    double closest = double.MaxValue;
                    for (int i = 0; i < f.Count; i++) for (int j = i + 1; j < f.Count; j++) closest = Math.Min(closest, (f.planes[i].state.pos - f.planes[j].state.pos).Length);
                    double apart = (f.planes[0].state.pos - f.planes[1].state.pos).Length;
                    for (int t = 0; t < 3; t++) f.Resolve(new TurnPlan?[f.Count], Scenarios.TurnSec, false);
                    bool ok = closest > 250 && apart > 800 && Enumerable.Range(0, f.Count).All(i => !f.Out(i));
                    if (!ok) { allOk = false; worst += $" {st}/{rg} (closest {closest:F0} ft, leads {apart:F0} ft)"; }
                }
            Check(allOk, $"all {Scenarios.StartCount} starts at every range, 4 v 4: nobody within 250 ft, the leads at least 800 ft apart, all still flying after 3 turns{worst}");
            Check(Scenarios.StartCount == Enum.GetValues(typeof(Scenarios.Start)).Length, "a random start can be any of them");

            // the arena: picked at random and fixed like the start, carried in the bytes, and an older setup gets a random one
            Check(fixedOne.arena >= 0 && fixedOne.arena < Arenas.Count && !fixedOne.randomArena && back.arena == fixedOne.arena && !back.randomArena,
                  $"the arena is fixed by Resolved and survives the trip ({Arenas.Get(back.arena).name})");
            var picked = setup.Copy(); picked.randomArena = false; picked.arena = 2;
            Check(DogfightSetup.FromBytes(picked.ToBytes()).arena == 2, "a picked arena survives it too");
            var v2 = fixedOne.ToBytes(); v2 = v2.Take(v2.Length - 2).ToArray(); v2[0] = 2;
            var older = DogfightSetup.FromBytes(v2);
            Check(older.randomArena && older.oursPilots.SequenceEqual(setup.oursPilots), "a setup saved by the build before the arenas still reads, over a random arena");
            var seen = new System.Collections.Generic.HashSet<int>();
            var dice = new Random(1);
            for (int k = 0; k < 200; k++) seen.Add(new DogfightSetup().Resolved(dice).arena);
            Check(seen.Count == Arenas.Count, $"a random arena can be any of the {Arenas.Count}");

            // turned to an arena's axis: 90 degrees, head-on, puts you west of the middle flying east, them east flying west
            var ho = new DogfightSetup { randomStart = false, start = Scenarios.Start.HeadOn, randomArena = false };
            var east = Scenarios.Dogfight(ho, centre, 3600, 300, 3000, true, 90);
            var me0 = east.planes[0].state; var them0 = east.planes[1].state;
            Check(me0.pos.x < centre.x - 4000 && Math.Abs(me0.pos.y - centre.y) < 400 && me0.vel.x > 0 && Math.Abs(me0.vel.y) < 1
                  && them0.pos.x > centre.x + 4000 && them0.vel.x < 0,
                  $"an arena's axis turns the start: you at ({me0.pos.x - centre.x:F0}, {me0.pos.y - centre.y:F0}) ft heading east, them heading west");
            var north = Scenarios.Dogfight(ho, centre, 3600, 300, 3000, true, 0);
            Check(Wire.Hash(north) == Wire.Hash(Scenarios.Dogfight(ho, centre, 3600, 300, 3000)), "no axis is the same as before");

            // lifted clear of a ridge under the start, all together, and not at all over flat ground
            var low = Scenarios.Dogfight(new DogfightSetup { randomStart = false, start = Scenarios.Start.Perch, range = DogfightSetup.Range.Far, height = DogfightSetup.Height.Low,
                                                            ours = DogfightSetup.Resize(new[] { Craft.Mustang }, 4), theirs = DogfightSetup.Resize(new[] { Craft.Bf109 }, 4) }, centre, 3600, 300, 3000);
            double gap02 = low.planes[0].state.pos.z - low.planes[2].state.pos.z;   // you and your wingman
            double lift = Scenarios.LiftClear(low, (x, y) => 3000);
            double lowest = Enumerable.Range(0, low.Count).Min(i => low.planes[i].state.pos.z);
            Check(lift > 0 && lowest >= 3500 - 1 && Math.Abs(low.planes[0].state.pos.z - low.planes[2].state.pos.z - gap02) < 1e-6,
                  $"a start under a 3,000 ft ridge goes up {lift:F0} ft, each flight together, the lowest 500 ft over it");
            var ridge = Scenarios.Dogfight(new DogfightSetup { randomStart = false, start = Scenarios.Start.HeadOn }, centre, 3600, 300, 3000);
            double meZ = ridge.planes[0].state.pos.z;
            Scenarios.LiftClear(ridge, (x, y) => y > centre.y ? 5000 : 0);   // a ridge under their side only
            Check(ridge.planes[0].state.pos.z == meZ && ridge.planes[1].state.pos.z >= 5500 - 1, "a ridge under one side lifts only that side");
            Check(Scenarios.LiftClear(Scenarios.Dogfight(ho, centre, 3600, 300, 3000), (x, y) => 0) == 0, "over low ground nothing moves");

            // PvP Turn Timer + Ready ping + OODA Initiative wire round-trip (Protocol v3)
            var setupMsg = new SetupMsg { mission = 2, dogfight = fixedOne.ToBytes(), versus = true, fight = 3, turnTimerSec = 30 };
            var setupBack = Wire.Decode<SetupMsg>(Wire.Encode(setupMsg));
            var readyBack = Wire.Decode<ReadyMsg>(Wire.Encode(new ReadyMsg { fight = 3, turn = 4, wave = 1 }));
            var wpBack = Wire.Decode<WavePlansMsg>(Wire.Encode(new WavePlansMsg { fight = 3, turn = 4, wave = 0, plans = new TurnPlan?[] { TurnPlan.Straight(north.planes[0]), null } }));
            var wrBack = Wire.Decode<WaveRevealMsg>(Wire.Encode(new WaveRevealMsg { fight = 3, turn = 4, wave = 0, maneuvers = new TurnPlan?[] { OodaInitiative.ManeuverOnly(TurnPlan.Straight(north.planes[0])), null } }));
            Check(setupBack.versus && setupBack.fight == 3 && setupBack.turnTimerSec == 30 && readyBack.wave == 1 && wpBack.wave == 0 && wpBack.plans[0].HasValue && wrBack.maneuvers[0].HasValue,
                  $"Protocol v3 Setup/Ready/WavePlans/WaveReveal survive wire encoding (timer={setupBack.turnTimerSec}s)");
        }

        Console.WriteLine("\nOODA Initiative turn order");
        {
            var centre = new Vec3d(0, 0, 0);
            // 1. Symmetric Head-On: exact equal OODA scores -> 1 simultaneous wave
            var headOn = Scenarios.Dogfight(new DogfightSetup { randomStart = false, start = Scenarios.Start.HeadOn }, centre, 3600, 300, 3000);
            var sHead = OodaInitiative.Build(headOn);
            Check(sHead.scores[0].score == sHead.scores[1].score && sHead.waves.Length == 1 && sHead.waves[0].planes.Length == 2,
                  $"symmetric Head-On ties cleanly (OODA {sHead.scores[0].score} = {sHead.scores[1].score}, {sHead.waves.Length} simultaneous wave)");

            // 2. Perch / Offensive start: attacker has higher OODA -> defender locks in wave 0, attacker in wave 1
            var perch = Scenarios.Dogfight(new DogfightSetup { randomStart = false, start = Scenarios.Start.Perch }, centre, 3600, 300, 3000);
            var sPerch = OodaInitiative.Build(perch);
            Check(sPerch.scores[0].score > sPerch.scores[1].score && sPerch.waves.Length == 2 && sPerch.waves[0].planes[0] == 1 && sPerch.waves[1].planes[0] == 0,
                  $"Perch gives attacker higher OODA ({sPerch.scores[0].score} vs {sPerch.scores[1].score}): defender locks wave 0, attacker plans wave 1");

            // 3. Wire-order determinism: Host and swapped Client compute bit-identical schedules
            var clientPerch = perch.Clone();
            var seats = new Seating(clientPerch.Count, 1);
            clientPerch.Swap(0, 1); seats.Swapped(0, 1);
            var sClient = OodaInitiative.Build(clientPerch, seats);
            Check(sClient.waves.Length == sPerch.waves.Length
                  && sClient.scores[0].score == sPerch.scores[0].score && sClient.scores[1].score == sPerch.scores[1].score
                  && sClient.waves[0].planes[0] == sPerch.waves[0].planes[0] && sClient.waves[1].planes[0] == sPerch.waves[1].planes[0],
                  "Host and swapped Client compute identical OODA Initiative scores and wave order");

            // 4. ManeuverOnly strips offensive weapons while preserving exact flight path
            var armed = TurnPlan.Straight(perch.planes[1]);
            armed.throttle = 0.85; armed.wep = true; armed.burstStart = 0.5; armed.burstEnd = 2.0; armed.missile = true;
            var stripped = OodaInitiative.ManeuverOnly(armed);
            Check((stripped.aim - armed.aim).Length < 1e-9 && stripped.throttle == 0.85 && stripped.wep && stripped.burstStart == 0 && stripped.burstEnd == 0 && !stripped.missile,
                  "ManeuverOnly keeps exact flight path and strips gun burst / missile triggers");

            // 5. Higher-OODA AI reacts cleanly via PlanAgainst when opponent's maneuver is locked in
            var ai0 = new EnemyAi { me = 0, role = EnemyAi.Role.Fighter, ignoreObstacles = true };
            var counter = ai0.PlanAgainst(perch, TurnSec, new TurnPlan?[] { null, stripped });
            Check(counter.aim.Length > 0.5, "EnemyAi.PlanAgainst plans a counter-move against a locked-in maneuver");

            // 6. Consecutive same-side wave merging: 2 friendly planes with different scores below an enemy merge into 1 friendly wave
            var b2v1 = Scenarios.Dogfight(new DogfightSetup { ours = new[] { Craft.Mustang, Craft.Mustang }, theirs = new[] { Craft.Bf109 }, randomStart = false, start = Scenarios.Start.Perch }, centre, 3600, 300, 3000);
            b2v1.planes[0].state.pos = b2v1.planes[0].state.pos + new Vec3d(0, 0, 2500);   // plane 0 gets higher energy than wingman 2, both still above bandit 1
            b2v1.orders[2] = Order.YouControl;
            var sMerged = OodaInitiative.Build(b2v1);
            Check(sMerged.waves.Length == 2 && sMerged.waves[0].planes.Length == 1 && sMerged.waves[1].planes.Length == 2,
                  $"consecutive same-side scores merge cleanly (bandit wave 0: {sMerged.waves[0].ScoreLabel}, friendly flight wave 1: {sMerged.waves[1].ScoreLabel})");
        }

        Console.WriteLine("\n3D Chess Board heights & Bomber Defense manual gunners");
        {
            var centre = new Vec3d(0, 0, 0);
            // 1. DogfightSetup v7 round-trips Bomber Defense + custom 3D Chess Board height offsets
            var bd = new DogfightSetup
            {
                ours = new[] { Craft.Mustang, Craft.Spitfire },
                theirs = new[] { Craft.Bf109, Craft.Fw190 },
                randomStart = false, start = Scenarios.Start.Neutral,
                bomberDefense = true, bomberKind = BomberKind.Lancaster,
                oursAltOffsetFt = 1500, theirsAltOffsetFt = -1000,
            };
            var back = DogfightSetup.FromBytes(bd.ToBytes());
            Check(back.bomberDefense && back.bomberKind == BomberKind.Lancaster && back.oursAltOffsetFt == 1500 && back.theirsAltOffsetFt == -1000,
                  "DogfightSetup v7 preserves bomberDefense, bomberKind, and custom per-side altitude offsets");

            // 2. Custom altitude offsets shift each side's starting height accurately
            var b = Scenarios.Dogfight(bd, centre, 5000, 220, 2500);
            double dz = b.planes[0].state.pos.z - b.planes[1].state.pos.z;
            Check(Math.Abs(dz - 2500) < 10 && b.combat[0].manualTurret && b.combat[0].turretRangeFt == CombatNumbers.ShortGunnerRangeFt,
                  $"3D Chess Board altitudes applied (+1,500 vs -1,000 => delta {dz:F0} ft) and bomber armed with short {b.combat[0].turretRangeFt:F0} ft manual turrets");

            // 3. Zero auto-aim: unarmed manual bomber fires ZERO rounds even with a bandit 700 ft dead astern
            var closeSetup = new DogfightSetup { ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 }, randomStart = false, start = Scenarios.Start.Neutral, bomberDefense = true, bomberKind = BomberKind.B17 };
            Battle MakeRangeTest(double distFt)
            {
                var t = Scenarios.Dogfight(closeSetup, centre, 6000, 170, 2000);
                t.dispersion = false;
                // Place bandit directly behind bomber at distFt, matching speed so separation stays fixed across the turn
                var p0 = t.planes[0].state;
                t.planes[1].state.pos = p0.pos - t.planes[0].Forward * distFt;
                t.planes[1].state.vel = p0.vel;
                t.planes[1].state.up = p0.up;
                t.planes[1].throttle = 0.45;
                return t;
            }

            var bSafe = MakeRangeTest(750);
            var safePlan = TurnPlan.Straight(bSafe.planes[0]);
            safePlan.gunnerFire = false; safePlan.gunnerAim = -bSafe.planes[0].Forward;
            var resSafe = bSafe.Resolve(new TurnPlan?[] { safePlan, TurnPlan.Straight(bSafe.planes[1]) }, TurnSec, true);
            Check(resSafe.traces.All(tr => tr.owner != 0) && resSafe.hits.All(h => h.shooter != 0),
                  "manual bomber never auto-fires when gunnerFire is false");

            // 4. Aiming manually onto a bandit at 750 ft (inside 1,100 ft short range) scores hits
            var bNear = MakeRangeTest(750);
            var nearPlan = TurnPlan.Straight(bNear.planes[0]);
            nearPlan.gunnerFire = true; nearPlan.gunnerStart = 0; nearPlan.gunnerEnd = TurnSec;
            nearPlan.gunnerAim = (bNear.planes[1].state.pos - bNear.planes[0].state.pos).Normalized;
            var resNear = bNear.Resolve(new TurnPlan?[] { nearPlan, TurnPlan.Straight(bNear.planes[1]) }, TurnSec, true);
            int nearHits = resNear.hits.Count(h => h.shooter == 0 && h.target == 1);
            Check(nearHits > 0, $"manually aimed short-range turret hits bandit at 750 ft ({nearHits} hits)");

            // 5. Aiming straight at a bandit at 1,650 ft (outside 1,100 ft short range) scores ZERO hits (rounds expire short)
            var bFar = MakeRangeTest(1650);
            var farPlan = TurnPlan.Straight(bFar.planes[0]);
            farPlan.gunnerFire = true; farPlan.gunnerStart = 0; farPlan.gunnerEnd = TurnSec;
            farPlan.gunnerAim = (bFar.planes[1].state.pos - bFar.planes[0].state.pos).Normalized;
            var resFar = bFar.Resolve(new TurnPlan?[] { farPlan, TurnPlan.Straight(bFar.planes[1]) }, TurnSec, true);
            int farHits = resFar.hits.Count(h => h.shooter == 0 && h.target == 1);
            Check(farHits == 0, $"short-range {CombatNumbers.ShortGunnerRangeFt:F0} ft turret expires before reaching bandit at 1,650 ft ({farHits} hits)");

            // 6. Aiming away from a close bandit (wrong direction) misses completely (proving player must genuinely aim)
            var bMiss = MakeRangeTest(750);
            var missPlan = TurnPlan.Straight(bMiss.planes[0]);
            missPlan.gunnerFire = true; missPlan.gunnerStart = 0; missPlan.gunnerEnd = TurnSec;
            missPlan.gunnerAim = bMiss.planes[0].Right;   // aimed 90 deg off
            var resMiss = bMiss.Resolve(new TurnPlan?[] { missPlan, TurnPlan.Straight(bMiss.planes[1]) }, TurnSec, true);
            int missHits = resMiss.hits.Count(h => h.shooter == 0 && h.target == 1);
            Check(missHits == 0, $"turret aimed 90 deg off misses close bandit completely ({missHits} hits)");

            // 7. DogfightSetup v8 free-placement 3D Chess Board round-trips and spawns aircraft at exact dropped coordinates & headings
            var freeBoard = new DogfightSetup
            {
                ours = new[] { Craft.Mustang, Craft.Spitfire },
                theirs = new[] { Craft.Bf109 },
                bomberDefense = true, bomberKind = BomberKind.B17,
                customBoard = true,
                oursBoard = new[]
                {
                    new DogfightSetup.ChessPlacement { xFt = -2400f, yFt = -1800f, altOffsetFt = 1200f, headingDeg = 45f },
                    new DogfightSetup.ChessPlacement { xFt = -1100f, yFt = -2600f, altOffsetFt = 1800f, headingDeg = 30f },
                },
                theirsBoard = new[]
                {
                    new DogfightSetup.ChessPlacement { xFt = 3100f, yFt = 2200f, altOffsetFt = -900f, headingDeg = 225f },
                },
            };
            var freeBack = DogfightSetup.FromBytes(freeBoard.ToBytes());
            Check(freeBack.customBoard && freeBack.oursBoard.Length == 2 && Math.Abs(freeBack.oursBoard[0].xFt - (-2400f)) < 1e-3 && Math.Abs(freeBack.theirsBoard[0].headingDeg - 225f) < 1e-3,
                  "DogfightSetup v8 round-trips customBoard dropped piece positions, heights, and headings");
            var bFree = Scenarios.Dogfight(freeBack, new Vec3d(1000, -2000, 0), 5000, 220, 2500);
            Check(Math.Abs(bFree.planes[0].state.pos.x - (1000 - 2400)) < 1 && Math.Abs(bFree.planes[0].state.pos.y - (-2000 - 1800)) < 1
                  && Math.Abs(bFree.planes[0].state.pos.z - (5000 + 1200)) < 1
                  && Math.Abs(bFree.planes[1].state.pos.x - (1000 + 3100)) < 1 && Math.Abs(bFree.planes[1].state.pos.z - (5000 - 900)) < 1,
                  $"custom 3D Chess Board spawns pieces at exact dropped coords (bomber alt {bFree.planes[0].state.pos.z:F0} ft, bandit alt {bFree.planes[1].state.pos.z:F0} ft)");

            // 8. Bomber Defense automatic win: killing all bombers ends the battle immediately even while friendly escorts are still flying
            var bAutoWin = Scenarios.Dogfight(freeBack, centre, 5000, 220, 2500);
            Check(bAutoWin.HasDefenseBombers && !bAutoWin.AllDefenseBombersDown && !bAutoWin.OverWith(false),
                  "Bomber Defense starts active with live bomber and escort");
            bAutoWin.down[0] = true;   // kill only the B-17 bomber; friendly Spitfire escort (index 2) is still alive!
            Check(!bAutoWin.Out(2) && bAutoWin.AllDefenseBombersDown && bAutoWin.DefenseBomberSide == 0 && bAutoWin.OverWith(false),
                  "destroying all bombers immediately ends Bomber Defense (automatic win for attackers) even with friendly escorts alive");

            // 9. Bomber 4-engine independent throttles: asymmetric power yaws the bomber and records per-engine frames
            var bSym = Scenarios.Dogfight(closeSetup, centre, 6000, 170, 2000);
            var bAsym = bSym.Clone();
            var symPlan = TurnPlan.Straight(bSym.planes[0]);
            symPlan.hasEngines = true; symPlan.eng1 = symPlan.eng2 = symPlan.eng3 = symPlan.eng4 = 0.5;
            var asymPlan = TurnPlan.Straight(bAsym.planes[0]);
            asymPlan.hasEngines = true; asymPlan.eng1 = 1.0; asymPlan.eng2 = 1.0; asymPlan.eng3 = 0.0; asymPlan.eng4 = 0.0;
            var resSym = bSym.Resolve(new TurnPlan?[] { symPlan, TurnPlan.Straight(bSym.planes[1]) }, TurnSec, true);
            var resAsym = bAsym.Resolve(new TurnPlan?[] { asymPlan, TurnPlan.Straight(bAsym.planes[1]) }, TurnSec, true);
            // Bomber starts heading North (+y); left engines full + right engines cut should swing velocity right (+x)
            double dxSym = bSym.planes[0].state.pos.x - centre.x;
            double dxAsym = bAsym.planes[0].state.pos.x - centre.x;
            var lastF = resAsym.frames[0][resAsym.FrameCount - 1];
            Check(dxAsym > dxSym + 25 && lastF.eng1 > 0.95 && lastF.eng4 < 0.05 && Math.Abs(lastF.throttle - 0.5) < 0.08,
                  $"4-engine asymmetric throttle yaws bomber right (dx {dxAsym - dxSym:+0.0} ft; eng1={lastF.eng1:F2}, eng4={lastF.eng4:F2}, avg={lastF.throttle:F2})");
        }

        Console.WriteLine(fails == 0 ? "\nAll checks pass." : $"\n{fails} check(s) failed.");
        return fails;
    }
}
