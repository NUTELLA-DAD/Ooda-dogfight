// Checks of the Quest room mode's arena (Turn/Core/RoomArena.cs) without Unity or a headset: sample rooms like the ones
// Meta's Space Setup scans stand in for the real one. The ground, the walls, the ceiling and a table to fly under; the
// start along the longest clear run; a few clouds, off the start line, that hide; and AI against AI dogfights in the
// room, counting kills and how often a plane flies into the room.
// Usage: dotnet run   (exit code = failures). dotnet run -- fly N flies N fights per start (default 2).
using System;
using System.Linq;
using Ooda.Flight.Core;
using Ooda.Turn.Core;

static class Program
{
    static int fails;
    static void Check(bool ok, string what) { if (!ok) fails++; Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}"); }

    /// <summary>A living room, 5.2 by 4.2 m, 2.5 m ceiling: a couch on the south wall, a coffee table, a dining table in the north-east corner, a bookcase.</summary>
    static Room LivingRoom()
    {
        var r = Room.Rect(5.2, 4.2, 2.5);
        r.boxes.Add(new RoomBox { kind = RoomThing.Solid, label = "COUCH", x = 0, y = -1.7, z = 0.42, sx = 2.2, sy = 0.9, sz = 0.84 });
        r.boxes.Add(new RoomBox { kind = RoomThing.Table, label = "TABLE", x = 0, y = -0.6, z = 0.22, sx = 1.1, sy = 0.6, sz = 0.44 });
        r.boxes.Add(new RoomBox { kind = RoomThing.Table, label = "TABLE", x = 1.7, y = 1.3, z = 0.375, sx = 1.6, sy = 0.9, sz = 0.75, yawDeg = 10 });
        r.boxes.Add(new RoomBox { kind = RoomThing.Solid, label = "STORAGE", x = -2.4, y = 1.0, z = 0.95, sx = 0.4, sy = 1.2, sz = 1.9 });
        return r;
    }

    /// <summary>An L-shaped bedroom with a bed in it.</summary>
    static Room Bedroom()
    {
        var r = new Room { ceilingM = 2.4 };
        r.floor.AddRange(new[] { (0.0, 0.0), (4.0, 0.0), (4.0, 2.5), (2.5, 2.5), (2.5, 3.6), (0.0, 3.6) });
        r.boxes.Add(new RoomBox { kind = RoomThing.Solid, label = "BED", x = 1.1, y = 2.5, z = 0.3, sx = 1.6, sy = 2.1, sz = 0.6 });
        r.boxes.Add(new RoomBox { kind = RoomThing.Table, label = "TABLE", x = 3.6, y = 0.4, z = 0.37, sx = 0.7, sy = 0.5, sz = 0.74 });
        return r;
    }

    static int Main(string[] args)
    {
        int perStart = args.Length >= 2 && args[0] == "fly" ? int.Parse(args[1]) : 2;

        Console.WriteLine("An empty room, 5 by 4 m");
        var empty = new RoomArena(Room.Rect(5, 4, 2.5));
        Console.WriteLine($"  start ({empty.startX:F2}, {empty.startY:F2}) at {empty.startZ:F2} m, heading {empty.axisDeg:F0}, clear run {empty.runM:F2} m, 1:{empty.ratio:F0}, gap {empty.GapM:F0} m");
        Check(empty.runM > 4.4, "the start runs the room's longest clear way (along the long wall or a diagonal)");
        Check(empty.ratio >= 600 && empty.ratio <= 1500, $"the scale fits the room: 1:{empty.ratio:F0}");
        Check(empty.GapM * 1.7 / empty.ratio < empty.runM, "a Far head-on start fits inside the clear run");
        double k = empty.FtPerRoomM;
        Check(empty.GroundFt(0, 0) == 0 && empty.GroundFt(10 * k, 0) > 2.5 * k, "the floor inside, a wall to the ceiling outside");
        Check(empty.Wires.Hit(new Vec3d(0, 0, 2.0 * k), new Vec3d(0, 0, 2.7 * k)), "the ceiling is solid");
        Check(!empty.Wires.Hit(new Vec3d(-1 * k, 0, 1.2 * k), new Vec3d(1 * k, 0, 1.2 * k)), "the open air isn't");

        Console.WriteLine("\nA living room");
        var lr = new RoomArena(LivingRoom());
        k = lr.FtPerRoomM;
        Console.WriteLine($"  start ({lr.startX:F2}, {lr.startY:F2}) at {lr.startZ:F2} m, heading {lr.axisDeg:F0}, clear run {lr.runM:F2} m, 1:{lr.ratio:F0}, gap {lr.GapM:F0} m, band {lr.altLoM:F2} to {lr.altHiM:F2} m");
        Check(Math.Abs(lr.GroundFt(0, -1.7 * k) - 0.84 * k) < 1, "the couch is ground to its top");
        Check(lr.GroundFt(0, -0.6 * k) == 0, "a table isn't ground: there is air under it");
        Check(lr.Wires.Hit(new Vec3d(-1 * k, -0.6 * k, 0.42 * k), new Vec3d(1 * k, -0.6 * k, 0.42 * k)), "flying through the coffee table's top hits it");
        Check(!lr.Wires.Hit(new Vec3d(-1 * k, -0.6 * k, 0.25 * k), new Vec3d(1 * k, -0.6 * k, 0.25 * k)), "flying under it doesn't");
        Check(lr.Wires.Hit(new Vec3d(1.7 * k, 0.4 * k, 0.73 * k), new Vec3d(1.7 * k, 2.2 * k, 0.73 * k)), "the dining table, turned 10 degrees, is solid along its length");
        Check(lr.Clear(lr.startX, lr.startY, lr.startZ, 0.25), "the start is in clear air");
        Check(lr.ClampAltFt(100 * k) <= (lr.room.ceilingM - 0.39) * k && lr.ClampAltFt(0) >= 0.25 * k, "a High or Low start stays under the ceiling and off the floor");
        var b = new Battle(new FlightModel(DogfightSetup.Numbers(Craft.Mustang), PointMass.Make(new Vec3d(0, 0, 0), 250, 0)), CombatNumbers.P51D(), new FlightModel(DogfightSetup.Numbers(Craft.Bf109), PointMass.Make(new Vec3d(0, 0, 0), 250, 0)), CombatNumbers.Bf109G())
            { groundFt = lr.GroundFt, obstacleHit = lr.Wires.Hit, wires = lr.Wires };
        Check(!b.CanSee(new Vec3d(-2 * k, -1.7 * k, 0.5 * k), new Vec3d(2 * k, -1.7 * k, 0.5 * k)), "the couch blocks a line of sight behind it");
        Check(!b.CanSee(new Vec3d(0, -1.1 * k, 0.42 * k), new Vec3d(0, 0, 0.42 * k)), "so does a table top, edge on");

        Console.WriteLine("\nThe clouds");
        Check(lr.CloudCount == 3, $"{lr.CloudCount} clouds, {lr.Puffs.Count} puffs");
        foreach (var f in lr.Puffs) Check1(lr.Clear(f.x, f.y, f.z, f.r * 0.45), $"puff at ({f.x:F2}, {f.y:F2}, {f.z:F2}) clear of the furniture and walls");
        Console.WriteLine($"  every puff clear of the room: {(cloudBad == 0 ? "yes" : cloudBad + " not")}");
        Check(cloudBad == 0, "the clouds hang in open air");
        var h = lr.Puffs[0];
        Vec3d Ft(double x, double y, double z) => new Vec3d(x * k, y * k, z * k);
        Check(lr.CloudBetween(Ft(h.x - 1, h.y, h.z), Ft(h.x + 1, h.y, h.z)), "a cloud hides what is behind it");
        Check(lr.CloudDensity(Ft(h.x, h.y, h.z)) > 0.9 && lr.CloudDensity(Ft(lr.startX, lr.startY, lr.startZ)) == 0, "inside one is white, the start is clear");
        lr.Activate();
        Check(Battle.CloudBetween(Ft(h.x - 1, h.y, h.z), Ft(h.x + 1, h.y, h.z)) && b.SeesByEye(0, 1), "the battle's eyes go by them once the room is on");
        var again = new RoomArena(LivingRoom());
        Check(again.Puffs.Count == lr.Puffs.Count && again.Puffs.Zip(lr.Puffs, (p, q) => p.x == q.x && p.z == q.z).All(x => x), "the same room and seed hang the same clouds (both players see the same sky)");
        Check(new RoomArena(LivingRoom(), clouds: 0).Puffs.Count == 0, "clouds 0: a clear room");

        Console.WriteLine("\nAn L-shaped bedroom");
        var bed = new RoomArena(Bedroom());
        Console.WriteLine($"  start ({bed.startX:F2}, {bed.startY:F2}) at {bed.startZ:F2} m, heading {bed.axisDeg:F0}, clear run {bed.runM:F2} m, 1:{bed.ratio:F0}");
        Check(bed.room.Inside(bed.startX, bed.startY) && bed.Clear(bed.startX, bed.startY, bed.startZ, 0.25), "the start is in the room, in clear air");
        Check(bed.GroundFt(3.5 * bed.FtPerRoomM, 3.2 * bed.FtPerRoomM) > 2 * bed.FtPerRoomM, "the L's missing corner is wall");

        Console.WriteLine($"\nAI against AI in the living room, {perStart} fights a start (P-51 v Bf 109, 1 v 1, up to 40 turns)");
        Fly(lr, perStart);
        Console.WriteLine($"\nAI against AI in the bedroom");
        Fly(bed, perStart);

        RoomArena.Deactivate();
        Console.WriteLine(fails == 0 ? "\nAll good." : $"\n{fails} failed.");
        return fails;
    }

    static int cloudBad;
    static void Check1(bool ok, string what) { if (!ok) { cloudBad++; Console.WriteLine($"  FAIL {what}"); } }

    static void Fly(RoomArena room, int perStart)
    {
        room.Activate();
        int kills = 0, roomCrashes = 0, fights = 0, draws = 0, turns = 0, startsBad = 0;
        var why = new System.Collections.Generic.Dictionary<string, int>();
        foreach (Scenarios.Start st in Enum.GetValues(typeof(Scenarios.Start)))
            for (int n = 0; n < perStart; n++)
            {
                var s = new DogfightSetup { ours = new[] { Craft.Mustang }, theirs = new[] { Craft.Bf109 }, randomStart = false, start = st, arcade = false };
                double alt = room.ClampAltFt(room.StartAltFt + s.HeightOffsetFt) - s.HeightOffsetFt;
                var b = Scenarios.Dogfight(s, room.StartCentreFt, alt, 300, room.GapM, true, room.axisDeg);
                b.groundFt = room.GroundFt; b.obstacleHit = room.Wires.Hit; b.wires = room.Wires;
                b.rng = new Lcg((uint)(n * 7919 + (int)st * 31 + 1));
                double km = room.FtPerRoomM;
                for (int i = 0; i < b.Count; i++)
                {
                    var p = b.planes[i].state.pos;
                    if (!room.Clear(p.x / km, p.y / km, p.z / km, 0.1)) { startsBad++; Console.WriteLine($"    {st}: plane {i} starts at ({p.x / km:F2}, {p.y / km:F2}, {p.z / km:F2}) m, not in clear air"); }
                }
                var ais = new EnemyAi[b.Count];
                for (int i = 0; i < b.Count; i++) ais[i] = new EnemyAi { me = i, rng = new Lcg((uint)(n * 13 + i * 101 + 7)), ignoreObstacles = true, role = i == 0 ? EnemyAi.Role.Fighter : EnemyAi.Role.Hunter, sloppiness = 0.15 };
                bool over = false;
                for (int t = 1; t <= 40 && !over; t++)
                {
                    var plans = new TurnPlan?[b.Count];
                    for (int i = 0; i < b.Count; i++) if (!b.Out(i)) plans[i] = ais[i].Plan(b, 3);
                    var r = b.Resolve(plans, 3, false);
                    turns++;
                    if (b.Out(0) || b.Out(1))
                    {
                        over = true;
                        if (r.hits.Any(x => x.downed)) kills++;
                        else
                        {
                            roomCrashes++;
                            int c = b.crashed[0] ? 0 : 1;
                            var p = b.planes[c].state.pos;
                            string what = b.hitObstacle[c] ? (p.z / km > room.room.ceilingM - 0.6 ? "ceiling" : "table") : !room.room.Inside(p.x / km, p.y / km) ? "wall" : room.GroundM(p.x / km, p.y / km) > 0 ? "furniture" : "floor";
                            why[what] = why.TryGetValue(what, out int w) ? w + 1 : 1;
                        }
                    }
                }
                if (!over) draws++;
                fights++;
            }
        Console.WriteLine($"  {fights} fights, {turns} turns: {kills} shot down, {roomCrashes} flew into the room ({string.Join(", ", why.Select(x => x.Key + " " + x.Value))}), {draws} still going after 40 turns");
        Check(startsBad == 0, "every start begins in clear air");
        Check(roomCrashes <= fights / 3, $"the AI mostly keeps out of the walls and furniture ({roomCrashes} of {fights})");
    }
}
