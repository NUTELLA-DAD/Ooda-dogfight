using System;
using System.Collections.Generic;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>What a piece of the room is to the fight.</summary>
    public enum RoomThing
    {
        /// <summary>Solid to the floor (a couch, a bed, a cupboard, a fridge): ground the aircraft fly over or into.</summary>
        Solid,
        /// <summary>A table or a desk: only its top is solid, so there is air to fly under it.</summary>
        Table,
    }

    /// <summary>One piece of the room as a box, in room metres: x right (east), y forward (north), z up, the floor at z = 0.</summary>
    public struct RoomBox
    {
        public RoomThing kind;
        public string label;
        /// <summary>The box's middle, metres.</summary>
        public double x, y, z;
        /// <summary>Its full size along its own x and y (turned by yawDeg) and up, metres.</summary>
        public double sx, sy, sz;
        /// <summary>How far it is turned, degrees clockwise from north (as headings are).</summary>
        public double yawDeg;

        public double TopM => z + sz / 2;
        public double BottomM => z - sz / 2;

        /// <summary>Whether the point (room metres) is over the box's footprint, grown by pad metres all round.</summary>
        public bool Covers(double px, double py, double pad = 0)
        {
            double t = yawDeg * Math.PI / 180, c = Math.Cos(t), s = Math.Sin(t);
            double dx = px - x, dy = py - y;
            double u = dx * c - dy * s, v = dx * s + dy * c;   // into the box's own frame (yaw is clockwise)
            return Math.Abs(u) <= sx / 2 + pad && Math.Abs(v) <= sy / 2 + pad;
        }
    }

    /// <summary>A scanned room (Meta Quest's Space Setup, through the MR Utility Kit): the floor's outline, the ceiling and the furniture.</summary>
    public class Room
    {
        /// <summary>The floor's outline, room metres, in order round it (either way).</summary>
        public List<(double x, double y)> floor = new List<(double x, double y)>();
        public double ceilingM = 2.5;
        public List<RoomBox> boxes = new List<RoomBox>();

        /// <summary>A plain rectangular room w by d metres, centred on the origin, with nothing in it.</summary>
        public static Room Rect(double w, double d, double ceilingM = 2.5)
        {
            var r = new Room { ceilingM = ceilingM };
            r.floor.Add((-w / 2, -d / 2)); r.floor.Add((w / 2, -d / 2)); r.floor.Add((w / 2, d / 2)); r.floor.Add((-w / 2, d / 2));
            return r;
        }

        /// <summary>A living room, 5.2 by 4.2 m, 2.5 m ceiling: a couch on the south wall, a coffee table, a dining table in the north-east corner, a bookcase.</summary>
        public static Room LivingRoom()
        {
            var r = Rect(5.2, 4.2, 2.5);
            r.boxes.Add(new RoomBox { kind = RoomThing.Solid, label = "COUCH", x = 0, y = -1.7, z = 0.42, sx = 2.2, sy = 0.9, sz = 0.84 });
            r.boxes.Add(new RoomBox { kind = RoomThing.Table, label = "TABLE", x = 0, y = -0.6, z = 0.22, sx = 1.1, sy = 0.6, sz = 0.44 });
            r.boxes.Add(new RoomBox { kind = RoomThing.Table, label = "TABLE", x = 1.7, y = 1.3, z = 0.375, sx = 1.6, sy = 0.9, sz = 0.75, yawDeg = 10 });
            r.boxes.Add(new RoomBox { kind = RoomThing.Solid, label = "STORAGE", x = -2.4, y = 1.0, z = 0.95, sx = 0.4, sy = 1.2, sz = 1.9 });
            return r;
        }

        /// <summary>An L-shaped bedroom with a bed and a desk.</summary>
        public static Room Bedroom()
        {
            var r = new Room { ceilingM = 2.4 };
            r.floor.AddRange(new[] { (0.0, 0.0), (4.0, 0.0), (4.0, 2.5), (2.5, 2.5), (2.5, 3.6), (0.0, 3.6) });
            r.boxes.Add(new RoomBox { kind = RoomThing.Solid, label = "BED", x = 1.1, y = 2.5, z = 0.3, sx = 1.6, sy = 2.1, sz = 0.6 });
            r.boxes.Add(new RoomBox { kind = RoomThing.Table, label = "TABLE", x = 3.6, y = 0.4, z = 0.37, sx = 0.7, sy = 0.5, sz = 0.74 });
            return r;
        }

        /// <summary>A sample room by name (living, bedroom, empty), the living room for anything else.</summary>
        public static Room Sample(string name)
        {
            switch ((name ?? "").ToLowerInvariant())
            {
                case "bedroom": return Bedroom();
                case "empty": return Rect(5, 4, 2.5);
                default: return LivingRoom();
            }
        }

        public bool Inside(double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = floor.Count - 1; i < floor.Count; j = i++)
            {
                var (xi, yi) = floor[i]; var (xj, yj) = floor[j];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }

        /// <summary>The distance from the point to the nearest wall, metres.</summary>
        public double WallDistance(double x, double y)
        {
            double best = double.MaxValue;
            for (int i = 0, j = floor.Count - 1; i < floor.Count; j = i++)
            {
                var (ax, ay) = floor[j]; var (bx, by) = floor[i];
                double ex = bx - ax, ey = by - ay, len2 = ex * ex + ey * ey;
                double t = len2 > 1e-12 ? Math.Max(0, Math.Min(1, ((x - ax) * ex + (y - ay) * ey) / len2)) : 0;
                double dx = x - (ax + ex * t), dy = y - (ay + ey * t);
                best = Math.Min(best, Math.Sqrt(dx * dx + dy * dy));
            }
            return best;
        }

        public void Bounds(out double x0, out double y0, out double x1, out double y1)
        {
            x0 = y0 = double.MaxValue; x1 = y1 = double.MinValue;
            foreach (var (x, y) in floor) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
        }
    }

    /// <summary>One puff of a room cloud, room metres.</summary>
    public struct RoomPuff { public double x, y, z, r; public int cloud; }

    /// <summary>
    /// The Quest mixed reality mode's battlefield: the player's own room as a miniature sky, "dogfight chess". The room is
    /// a scale model of a few kilometres of air (one room metre is Ratio metres of it, about 1,000): the floor is the
    /// ground, the walls and the ceiling are cliffs and a lid, the couch and the bed are hills to fly over, and a table is a
    /// bridge deck to fly over or under. A few clouds hang in the open air for cover. The fight starts along the longest
    /// clear run the room has, at about waist height.
    ///
    /// The battle sees all of it the way it sees the island: GroundFt is its ground (the floor, the furniture standing on
    /// it, and the walls standing up to the ceiling), Wires holds the table tops and the ceiling as solid boxes (the AI
    /// pilots plan against them off the main thread), and CloudBetween hides one aircraft from another (Battle.RoomClouds).
    /// Pure C#, no Unity: the Quest side (Quest/QuestRoomScan) fills in a Room from the headset's scene model.
    /// </summary>
    public class RoomArena
    {
        /// <summary>The room mode's arena while it is on, else null. The turn battle reads its ground, obstacles and start from it.</summary>
        public static RoomArena Active;

        /// <summary>The room the next battle is fought in on the PC (the room preview: the title's Room button, or -room [living|bedroom|empty]), else null.</summary>
        public static Room Preview;

        public readonly Room room;
        /// <summary>How many metres of sky one room metre is.</summary>
        public readonly double ratio;
        /// <summary>Feet of sky per room metre (the battle works in feet).</summary>
        public double FtPerRoomM => ratio * Atmosphere.FtPerM;

        public readonly WireSet Wires = new WireSet();
        public readonly List<RoomPuff> Puffs = new List<RoomPuff>();
        public int CloudCount { get; private set; }

        /// <summary>The start line: its middle (room metres), its heading (degrees clockwise from north) and the clear run along it (metres, end to end).</summary>
        public double startX, startY, startZ, axisDeg, runM;
        /// <summary>The lowest and highest the fight may start at, room metres (over the furniture round the start, under the ceiling).</summary>
        public double altLoM, altHiM;

        /// <summary>The usual head-on gap, metres of sky: the Far range (1.7 times it) still fits in the clear run.</summary>
        public double GapM => Math.Min(3000, 0.7 * runM * ratio / 1.7);
        /// <summary>The middle of the start line in the battle's frame, feet.</summary>
        public Vec3d StartCentreFt => new Vec3d(startX * FtPerRoomM, startY * FtPerRoomM, 0);
        public double StartAltFt => startZ * FtPerRoomM;

        /// <summary>A start height (ft) brought inside the room's band (over the furniture there, under the ceiling).</summary>
        public double ClampAltFt(double ft) => Math.Max(altLoM * FtPerRoomM, Math.Min(altHiM * FtPerRoomM, ft));

        /// <summary>
        /// The room as a battlefield. ratio 0 fits it to the room: the Far head-on gap (5.1 km) across about 70% of the
        /// longest clear run, held between 1:600 and 1:1,500. clouds is how many clouds to hang (0 for none); seed picks
        /// where (the same seed and room always give the same clouds, so both players of a shared game see the same sky).
        /// </summary>
        public RoomArena(Room room, double ratio = 0, int clouds = 3, uint seed = 1940)
        {
            if (room == null || room.floor.Count < 3) throw new ArgumentException("A room needs a floor outline of at least three corners.");
            this.room = room;
            FindStart();
            this.ratio = ratio > 0 ? ratio : Math.Max(600, Math.Min(1500, 5100 / (0.7 * Math.Max(0.5, runM))));
            BuildSolids();
            HangClouds(clouds, seed);
        }

        // ---------- the ground ----------

        /// <summary>The ground under a point of the battle (feet): the floor, the top of anything solid standing there, and outside the walls the ceiling (a wall).</summary>
        public double GroundFt(double xFt, double yFt)
        {
            double k = FtPerRoomM;
            return GroundM(xFt / k, yFt / k) * k;
        }

        /// <summary>The same in room metres.</summary>
        public double GroundM(double x, double y)
        {
            if (!room.Inside(x, y)) return room.ceilingM + 1;   // a wall, all the way up
            double g = 0;
            foreach (var b in room.boxes)
                if (b.kind == RoomThing.Solid && b.TopM > g && b.Covers(x, y)) g = b.TopM;
            return g;
        }

        const double TableSlabM = 0.05;

        void BuildSolids()
        {
            double k = FtPerRoomM;
            foreach (var b in room.boxes)
            {
                if (b.kind != RoomThing.Table) continue;
                double t = b.yawDeg * Math.PI / 180;
                // the box's own axes in the battle's frame (x east, y north): yaw is clockwise from north
                var u = new Vec3d(Math.Cos(t), -Math.Sin(t), 0);
                var v = new Vec3d(Math.Sin(t), Math.Cos(t), 0);
                double slab = Math.Min(TableSlabM, b.sz);
                Wires.AddBox(new Vec3d(b.x * k, b.y * k, (b.TopM - slab / 2) * k), u, v, Vec3d.Up, new Vec3d(b.sx / 2 * k, b.sy / 2 * k, slab / 2 * k));
            }
            // the ceiling: a lid over the whole room
            room.Bounds(out double x0, out double y0, out double x1, out double y1);
            Wires.AddBox(new Vec3d((x0 + x1) / 2 * k, (y0 + y1) / 2 * k, (room.ceilingM + 0.5) * k), new Vec3d(1, 0, 0), new Vec3d(0, 1, 0), Vec3d.Up,
                         new Vec3d((x1 - x0) / 2 * k + 1000, (y1 - y0) / 2 * k + 1000, 0.5 * k));
        }

        /// <summary>Whether a point (room metres) is in clear air: in the room, over the ground, under the ceiling, not in a table top, by pad metres.</summary>
        public bool Clear(double x, double y, double z, double pad)
        {
            if (!room.Inside(x, y) || room.WallDistance(x, y) < pad) return false;
            if (z < pad || z > room.ceilingM - pad) return false;
            foreach (var b in room.boxes)
            {
                if (!b.Covers(x, y, pad)) continue;
                if (b.kind == RoomThing.Solid && z < b.TopM + pad) return false;
                if (b.kind == RoomThing.Table && z > b.TopM - TableSlabM - pad && z < b.TopM + pad) return false;
            }
            return true;
        }

        // ---------- the start ----------

        /// <summary>How far the air is clear from (x, y, z) along the heading, metres (up to max).</summary>
        double ClearRun(double x, double y, double z, double hdgRad, double pad, double max)
        {
            double dx = Math.Sin(hdgRad), dy = Math.Cos(hdgRad);
            const double step = 0.05;
            for (double d = step; d <= max; d += step)
                if (!Clear(x + dx * d, y + dy * d, z, pad)) return d - step;
            return max;
        }

        void FindStart()
        {
            room.Bounds(out double x0, out double y0, out double x1, out double y1);
            double ceil = room.ceilingM;
            // waist height by default: over the tables, well under the ceiling
            double z = Math.Max(0.4, Math.Min(ceil - 0.6, Math.Max(1.05, 0.45 * ceil)));
            double best = -1; double grid = Math.Max(0.1, Math.Max(x1 - x0, y1 - y0) / 40);
            const double pad = 0.25, side = 0.35;
            for (double x = x0 + grid / 2; x < x1; x += grid)
                for (double y = y0 + grid / 2; y < y1; y += grid)
                {
                    double zz = z;
                    // over anything taller standing here
                    foreach (var b in room.boxes) if (b.Covers(x, y, pad) && b.TopM + pad > zz) zz = b.TopM + pad;
                    if (zz > ceil - 0.4 || !Clear(x, y, zz, pad)) continue;
                    for (int a = 0; a < 12; a++)   // headings 0 to 165 degrees: the line runs both ways
                    {
                        double h = a * 15 * Math.PI / 180;
                        double fwd = ClearRun(x, y, zz, h, pad, 12), back = ClearRun(x, y, zz, h + Math.PI, pad, 12);
                        double run = 2 * Math.Min(fwd, back);
                        // and room to the sides, for the turns (the start's crossing and side-by-side lay out across the line too)
                        double across = Math.Min(ClearRun(x, y, zz, h + Math.PI / 2, pad, 6), ClearRun(x, y, zz, h - Math.PI / 2, pad, 6));
                        double score = run + Math.Min(across, side * 4) - 0.3 * (zz - z);
                        if (score > best) { best = score; startX = x; startY = y; startZ = zz; axisDeg = a * 15; runM = run; }
                    }
                }
            if (best < 0)
            {   // nowhere clear by the pad: the middle of the room, as high as it goes
                startX = (x0 + x1) / 2; startY = (y0 + y1) / 2; startZ = Math.Max(0.3, ceil - 0.5); axisDeg = 0;
                runM = Math.Max(0.5, Math.Min(x1 - x0, y1 - y0) * 0.6);
            }
            // the band a Low or High start may move it in: over the furniture round the start line's middle, under the ceiling
            altLoM = 0.3;
            foreach (var b in room.boxes)
                if (b.Covers(startX, startY, 0.6) && b.TopM + pad > altLoM) altLoM = b.TopM + pad;
            altLoM = Math.Min(altLoM, startZ);
            altHiM = Math.Max(startZ, ceil - 0.4);
        }

        // ---------- the clouds ----------

        /// <summary>A cloud's core hides what is behind it: a line of sight passing this deep in a puff (of its radius).</summary>
        const double HideCore = 0.8;

        void HangClouds(int count, uint seed)
        {
            if (count <= 0) return;
            room.Bounds(out double x0, out double y0, out double x1, out double y1);
            double hiTop = 0;
            foreach (var b in room.boxes) hiTop = Math.Max(hiTop, b.TopM);
            double zLo = Math.Min(room.ceilingM - 0.6, Math.Max(startZ - 0.25, hiTop + 0.3)), zHi = room.ceilingM - 0.45;
            if (zHi < zLo) zHi = zLo;
            uint s = seed * 2654435761u + 1;
            double Rnd() { s = s * 1664525u + 1013904223u; return (s >> 8) / 16777216.0; }

            // candidates in clear air, off the start line, each scored by how far it is from the clouds already hung
            double hdg = axisDeg * Math.PI / 180, ax = Math.Sin(hdg), ay = Math.Cos(hdg);
            var hearts = new List<(double x, double y, double z)>();
            for (int c = 0; c < count; c++)
            {
                double bestScore = -1; (double x, double y, double z) pick = default;
                for (int tries = 0; tries < 300; tries++)
                {
                    double x = x0 + (x1 - x0) * Rnd(), y = y0 + (y1 - y0) * Rnd(), z = zLo + (zHi - zLo) * Rnd();
                    if (!Clear(x, y, z, 0.3)) continue;
                    // off the start line's corridor: the first pass should be in the open
                    double rx = x - startX, ry = y - startY, along = rx * ax + ry * ay, offLine = Math.Abs(rx * ay - ry * ax);
                    if (offLine < 0.45 && Math.Abs(along) < runM / 2 + 0.2) continue;
                    double near = 10;
                    foreach (var h in hearts) near = Math.Min(near, Math.Sqrt((x - h.x) * (x - h.x) + (y - h.y) * (y - h.y)));
                    double score = near + 0.3 * Rnd();
                    if (score > bestScore) { bestScore = score; pick = (x, y, z); }
                }
                if (bestScore < 0) break;
                hearts.Add(pick);
                // a cloud: a big middle puff and a few smaller ones round it, flattened a little at the base
                int puffs = 4 + (int)(Rnd() * 3);
                double main = 0.14 + 0.06 * Rnd();
                Puffs.Add(new RoomPuff { x = pick.x, y = pick.y, z = pick.z, r = main, cloud = c });
                for (int p = 1; p < puffs; p++)
                {
                    double ang = Rnd() * 2 * Math.PI, d = main * (0.6 + 0.5 * Rnd()), r = main * (0.5 + 0.35 * Rnd());
                    double px = pick.x + Math.Cos(ang) * d, py = pick.y + Math.Sin(ang) * d, pz = pick.z + (Rnd() - 0.35) * main * 0.7;
                    if (!Clear(px, py, pz, r * 0.5)) continue;
                    Puffs.Add(new RoomPuff { x = px, y = py, z = pz, r = r, cloud = c });
                }
            }
            CloudCount = hearts.Count;
        }

        /// <summary>Cloud between two points of the battle (feet), thick enough to hide one from the other (or either end inside one).</summary>
        public bool CloudBetween(Vec3d a, Vec3d b)
        {
            double k = 1 / FtPerRoomM;
            Vec3d p = a * k, q = b * k, d = q - p;
            double len2 = Vec3d.Dot(d, d);
            foreach (var f in Puffs)
            {
                var c = new Vec3d(f.x, f.y, f.z);
                double t = len2 > 1e-12 ? Math.Max(0, Math.Min(1, Vec3d.Dot(c - p, d) / len2)) : 0;
                Vec3d gap = p + d * t - c;
                double r = f.r * HideCore;
                if (Vec3d.Dot(gap, gap) <= r * r) return true;
            }
            return false;
        }

        /// <summary>How deep in cloud a point of the battle (feet) is: 0 in clear air, 1 at a puff's heart.</summary>
        public double CloudDensity(Vec3d at)
        {
            double k = 1 / FtPerRoomM, best = 0;
            foreach (var f in Puffs)
            {
                double dx = at.x * k - f.x, dy = at.y * k - f.y, dz = at.z * k - f.z;
                double d = Math.Sqrt(dx * dx + dy * dy + dz * dz) / f.r;
                if (d < 1) best = Math.Max(best, 1 - d);
            }
            return best;
        }

        // ---------- on and off ----------

        /// <summary>Make this the arena the turn battle fights in (and its clouds the ones that hide aircraft).</summary>
        public void Activate() { Active = this; Battle.RoomClouds = CloudBetween; }

        /// <summary>Back to the island.</summary>
        public static void Deactivate() { Active = null; Battle.RoomClouds = null; }
    }
}
