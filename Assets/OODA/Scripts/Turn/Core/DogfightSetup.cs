using System;
using System.IO;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>The aircraft a dogfight can be flown in.</summary>
    public enum Craft { Mustang, Spitfire, Bf109, Phantom, P38, Zero, F15, Su27, Fw190, Hurricane, Corsair, P47, Hellcat, Yak3, Me262 }   // new types go on the end: the numbers go over the wire

    /// <summary>Who sits in a plane: Usual is the type's own pilot (the tiger in the P-51 and the P-38, the wolf in the Spitfire
    /// and the Bf 109, the fox in the Zero, the bear in the Su-27, both in the F-4, which keeps its crew whatever is picked). New ones go on the end.</summary>
    public enum PilotKind { Usual, Tiger, Wolf, Wizard, Skeleton, Bear, Fox, Koi, Lion, Penguin, Spectre, Weasel }

    /// <summary>The heavy/medium bombers available for Dogfight Bomber Defense.</summary>
    public enum BomberKind { B17, B25, Lancaster, He111 }

    /// <summary>
    /// How a dogfight is set up before it begins, as the setup screen picks it: the aircraft on each side, one entry
    /// per plane (1 to Scenarios.MaxSide each), how the two sides start (or at random), and how far apart, how high
    /// and how fast, and which arena it begins over (or one at random). Scenarios.Dogfight(setup, ...) builds the battle from it.
    ///
    /// For a game over the network the host picks it, fixes a random start and arena with Resolved, and sends ToBytes to the
    /// friend; the same bytes build the same battle on both machines. Pure C#, no Unity.
    /// </summary>
    [Serializable]
    public class DogfightSetup
    {
        public enum Range { Close, Medium, Far }
        public enum Height { Low, Medium, High }
        public enum Pace { Slow, Cruise, Fast }

        /// <summary>Your side's aircraft, your lead first.</summary>
        public Craft[] ours = { Craft.Mustang };
        /// <summary>The other side's, their lead first.</summary>
        public Craft[] theirs = { Craft.Bf109 };
        /// <summary>Who flies each of your planes, in the same order as ours (FitPilots keeps the lengths together).</summary>
        public PilotKind[] oursPilots = { PilotKind.Usual };
        /// <summary>Who flies each of theirs.</summary>
        public PilotKind[] theirsPilots = { PilotKind.Usual };
        /// <summary>Pick the start at random when the fight begins (each restart a new one); else start.</summary>
        public bool randomStart = true;
        public Scenarios.Start start = Scenarios.Start.HeadOn;
        public Range range = Range.Medium;
        public Height height = Height.Medium;
        public Pace speed = Pace.Cruise;
        /// <summary>Pick the arena at random when the fight begins (each restart a new one); else arena.</summary>
        public bool randomArena = true;
        /// <summary>Which of Arenas.All the fight starts over.</summary>
        public int arena = 0;
        /// <summary>Side 0's guns get the forgiving hit radius and the tighter cone (a game liberty for the player against the AI). Off for side against side.</summary>
        public bool easyAimOurs = true;
        /// <summary>Arcade: every fighter brings its loadout (two picks: heat-seekers, the rocket or the specials, see Loadout).
        /// Off (the default), a tactical dogfight: guns, missiles, rocket, flares and the enemy predictor as its switches say (straightMissiles...), no arcade specials.</summary>
        public bool arcade = false;
        /// <summary>
        /// Each plane's loadout with Arcade on, in the same order as ours and theirs (FitLoadouts keeps the lengths together and
        /// each legal for its aircraft). Null: the old arcade, every fighter carrying everything (the tutorial flies that).
        /// </summary>
        public Loadout[] oursLoadouts, theirsLoadouts;
        /// <summary>
        /// With Arcade off (Tactical mode, the default), pure guns + energy dogfighting chess: rockets, missiles and flares
        /// belong to Arcade unless explicitly switched back on here, while the enemy predictor stays on by default.
        /// </summary>
        public bool straightMissiles = false, straightRocket = false, straightFlares = false, straightPredictor = true;
        /// <summary>
        /// Bomber Defense mode in Dogfight: your lead (aircraft 0) is a defensive bomber with really short-range turrets
        /// that you manually aim each turn, escorted by any friendly wingmen against enemy interceptors.
        /// </summary>
        public bool bomberDefense = false;
        /// <summary>Which bomber your lead flies when bomberDefense is enabled.</summary>
        public BomberKind bomberKind = BomberKind.B17;
        /// <summary>Per-side starting height adjustments picked on the 3D Chess Board tab (feet, clamped to -3000..+3000).</summary>
        public int oursAltOffsetFt = 0, theirsAltOffsetFt = 0;

        /// <summary>Custom 3D Chess Board placement for one aircraft relative to the arena centre (ft) and compass heading (deg clockwise from north).</summary>
        [Serializable]
        public struct ChessPlacement
        {
            public float xFt;
            public float yFt;
            public float altOffsetFt;
            public float headingDeg;
        }

        /// <summary>Maximum horizontal offset from the arena centre on the 3D Chess Board, ft (±7,000 ft = 14,000 ft square board).</summary>
        public const float BoardMaxFt = 7000f;
        /// <summary>True once the player has dragged/placed any piece freely on the 3D Chess Board.</summary>
        public bool customBoard = false;
        /// <summary>Free-placed piece coordinates and compass headings for each side (matching ours/theirs lengths when customBoard is true).</summary>
        public ChessPlacement[] oursBoard, theirsBoard;

        public int Ours => ours.Length;
        public int Theirs => theirs.Length;

        public DogfightSetup Copy()
        {
            var c = (DogfightSetup)MemberwiseClone();
            c.ours = (Craft[])ours.Clone();
            c.theirs = (Craft[])theirs.Clone();
            c.oursPilots = (PilotKind[])(oursPilots ?? new PilotKind[0]).Clone();
            c.theirsPilots = (PilotKind[])(theirsPilots ?? new PilotKind[0]).Clone();
            c.oursLoadouts = (Loadout[])oursLoadouts?.Clone();
            c.theirsLoadouts = (Loadout[])theirsLoadouts?.Clone();
            c.oursBoard = (ChessPlacement[])oursBoard?.Clone();
            c.theirsBoard = (ChessPlacement[])theirsBoard?.Clone();
            c.FitPilots();
            if (c.oursLoadouts != null || c.theirsLoadouts != null) c.FitLoadouts();
            if (c.customBoard) c.FitBoard();
            return c;
        }

        /// <summary>Keeps oursBoard and theirsBoard the same lengths as ours and theirs when customBoard is active.</summary>
        public void FitBoard()
        {
            oursBoard = FitBoardSide(oursBoard, ours.Length, true);
            theirsBoard = FitBoardSide(theirsBoard, theirs.Length, false);
        }

        static ChessPlacement[] FitBoardSide(ChessPlacement[] side, int count, bool ourSide)
        {
            if (side != null && side.Length == count) return side;
            var res = new ChessPlacement[count];
            for (int k = 0; k < count; k++)
            {
                if (side != null && k < side.Length) res[k] = side[k];
                else if (k > 0)
                {
                    var prev = res[k - 1];
                    double rad = (90.0 - prev.headingDeg) * Math.PI / 180.0;
                    double dx = Math.Cos(rad), dy = Math.Sin(rad);
                    double rx = dy, ry = -dx;
                    double lat = (k % 2 == 1 ? -450.0 : 450.0);
                    res[k] = new ChessPlacement
                    {
                        xFt = ClampBoard((float)(prev.xFt + rx * lat - dx * 350.0)),
                        yFt = ClampBoard((float)(prev.yFt + ry * lat - dy * 350.0)),
                        altOffsetFt = prev.altOffsetFt,
                        headingDeg = prev.headingDeg,
                    };
                }
                else
                {
                    res[k] = new ChessPlacement
                    {
                        xFt = ourSide ? -150f : 150f,
                        yFt = ourSide ? -3200f : 3200f,
                        altOffsetFt = 0f,
                        headingDeg = ourSide ? 0f : 180f,
                    };
                }
            }
            return res;
        }

        /// <summary>Clamps a horizontal board coordinate (ft) inside the playable 3D Chess Board bounds.</summary>
        public static float ClampBoard(float ft) => Math.Max(-BoardMaxFt, Math.Min(BoardMaxFt, ft));

        /// <summary>Populates customBoard from the current preset Start geometry so dragging any piece starts seamlessly from where it sat.</summary>
        public void SeedBoardFromPreset(double axisDeg = 0)
        {
            Scenarios.ComputePresetBoard(this, axisDeg, out oursBoard, out theirsBoard);
            customBoard = true;
        }

        /// <summary>A side's aircraft at a new size: planes added fly what the last one flies, planes past it go.</summary>
        public static Craft[] Resize(Craft[] side, int count)
        {
            count = Math.Max(1, Math.Min(Scenarios.MaxSide, count));
            var c = new Craft[count];
            for (int k = 0; k < count; k++) c[k] = side.Length == 0 ? Craft.Mustang : side[Math.Min(k, side.Length - 1)];
            return c;
        }

        /// <summary>The pilot lists the same length as the aircraft lists: planes added get the usual pilot, planes past the end go.</summary>
        public void FitPilots()
        {
            oursPilots = FitPilots(oursPilots, ours.Length);
            theirsPilots = FitPilots(theirsPilots, theirs.Length);
        }

        static PilotKind[] FitPilots(PilotKind[] side, int count)
        {
            if (side != null && side.Length == count) return side;
            var p = new PilotKind[count];
            for (int k = 0; k < count && side != null && k < side.Length; k++) p[k] = side[k];
            return p;
        }

        /// <summary>
        /// The loadout lists the same length as the aircraft lists, each legal for its aircraft (a jet that had the rocket
        /// swaps it): with none picked yet, every plane rolls two random picks (Loadout.Random); planes added to a side bring
        /// what the plane before them brings; planes past the end go.
        /// </summary>
        public void FitLoadouts()
        {
            oursLoadouts = FitLoadouts(oursLoadouts, ours);
            theirsLoadouts = FitLoadouts(theirsLoadouts, theirs);
        }

        /// <summary>The dice for a new plane's random loadout (only ever rolled on the machine that picks the setup).</summary>
        static readonly Random Dice = new Random();

        static Loadout[] FitLoadouts(Loadout[] side, Craft[] craft)
        {
            if (side != null && side.Length == craft.Length)
            {
                bool fits = true;
                for (int k = 0; k < craft.Length && fits; k++) fits = side[k].Equals(side[k].FitTo(craft[k]));
                if (fits) return side;
            }
            var l = new Loadout[craft.Length];
            for (int k = 0; k < craft.Length; k++)
            {
                var pick = side != null && k < side.Length ? side[k] : side != null && k > 0 ? l[k - 1] : Loadout.Random(craft[k], Dice);
                l[k] = pick.FitTo(craft[k]);
            }
            return l;
        }

        /// <summary>
        /// Put the straight dogfight's switches on a plane's numbers (copies changed in place), for Arcade off: whatever is
        /// switched off it doesn't carry. The radar itself stays on a jet (it still sees and warns).
        /// </summary>
        public void ApplyStraight(AircraftNumbers plane, CombatNumbers guns)
        {
            if (!straightMissiles) { guns.missiles = 0; guns.radarMissiles = 0; }
            if (!straightRocket) plane.rocketG = 0;
            if (!straightFlares) { guns.flares = 0; guns.chaff = 0; }
            guns.predictor = straightPredictor;
        }

        /// <summary>The tactical dogfight's switches in a few words, for the briefing.</summary>
        public string DescribeStraight()
        {
            if (!straightMissiles && !straightRocket && !straightFlares)
                return straightPredictor ? "GUNS ONLY · PREDICTOR" : "GUNS ONLY";
            var on = new System.Collections.Generic.List<string>();
            if (straightMissiles) on.Add("MSL");
            if (straightRocket) on.Add("RKT");
            if (straightFlares) on.Add("FLR");
            if (straightPredictor) on.Add("PRED");
            return string.Join(" · ", on);
        }

        /// <summary>What plane k of a side brings, or null for everything (no loadouts picked: see oursLoadouts).</summary>
        public Loadout? LoadoutOf(bool ourSide, int k)
        {
            var side = ourSide ? oursLoadouts : theirsLoadouts;
            if (side == null || k < 0 || k >= side.Length) return null;
            return side[k];
        }

        /// <summary>Who flies plane k of a side (ours or theirs): Usual when not picked.</summary>
        public PilotKind PilotOf(bool ourSide, int k)
        {
            var side = ourSide ? oursPilots : theirsPilots;
            return side != null && k >= 0 && k < side.Length ? side[k] : PilotKind.Usual;
        }

        public static string Name(PilotKind p) => p == PilotKind.Tiger ? "Tiger" : p == PilotKind.Wolf ? "Wolf" : p == PilotKind.Wizard ? "Wizard"
                                                 : p == PilotKind.Skeleton ? "Skeleton" : p == PilotKind.Bear ? "Bear" : p == PilotKind.Fox ? "Fox"
                                                 : p == PilotKind.Koi ? "Koi" : p == PilotKind.Lion ? "Lion" : p == PilotKind.Penguin ? "Penguin" : p == PilotKind.Spectre ? "Spectre"
                                                 : p == PilotKind.Weasel ? "Weasel" : "Usual";

        /// <summary>A copy with a random start and a random arena fixed (so every machine flies the same ones); the others are copied unchanged.</summary>
        public DogfightSetup Resolved(Random dice)
        {
            var c = Copy();
            if (c.randomStart) { c.start = (Scenarios.Start)dice.Next(Scenarios.StartCount); c.randomStart = false; }
            if (c.randomArena) { c.arena = dice.Next(Arenas.Count); c.randomArena = false; }
            return c;
        }

        /// <summary>How much further apart (or closer) than the usual starts the two sides begin.</summary>
        public double RangeScale => range == Range.Close ? 0.6 : range == Range.Far ? 1.7 : 1;
        /// <summary>Added to the arena's usual height, ft: low puts you a few hundred metres over the ground, high up among the peaks.</summary>
        public double HeightOffsetFt => height == Height.Low ? -1100 : height == Height.High ? 4400 : 0;
        /// <summary>The starting speed, KIAS.</summary>
        public double Kias => speed == Pace.Slow ? 220 : speed == Pace.Fast ? 380 : 300;

        public static string Name(Range r) => r == Range.Close ? "Close" : r == Range.Far ? "Far" : "Medium";
        public static string Name(Height h) => h == Height.Low ? "Low" : h == Height.High ? "High" : "Medium";
        public static string Name(Pace p) => p == Pace.Slow ? "220 kt" : p == Pace.Fast ? "380 kt" : "300 kt";

        // ---------- the aircraft ----------

        public static string Name(Craft c) => c switch
        {
            Craft.Spitfire => "Spitfire IX", Craft.Bf109 => "Bf 109 G-6", Craft.Phantom => "F-4 Phantom", Craft.P38 => "P-38L Lightning",
            Craft.Zero => "A6M2 Zero", Craft.F15 => "F-15C Eagle", Craft.Su27 => "Su-27 Flanker", Craft.Fw190 => "Fw 190 A-8",
            Craft.Hurricane => "Hurricane IIc", Craft.Corsair => "F4U Corsair", Craft.P47 => "P-47D Thunderbolt", Craft.Hellcat => "F6F Hellcat",
            Craft.Yak3 => "Yak-3", Craft.Me262 => "Me 262", _ => "P-51D Mustang",
        };
        public static string Short(Craft c) => c switch
        {
            Craft.Spitfire => "Spitfire", Craft.Bf109 => "Bf 109", Craft.Phantom => "F-4", Craft.P38 => "P-38", Craft.Zero => "Zero",
            Craft.F15 => "F-15", Craft.Su27 => "Su-27", Craft.Fw190 => "Fw 190", Craft.Hurricane => "Hurricane", Craft.Corsair => "Corsair",
            Craft.P47 => "P-47", Craft.Hellcat => "Hellcat", Craft.Yak3 => "Yak-3", Craft.Me262 => "Me 262", _ => "P-51",
        };

        public static AircraftNumbers Numbers(Craft c) => c switch
        {
            Craft.Spitfire => AircraftNumbers.SpitfireIX(), Craft.Bf109 => AircraftNumbers.Bf109G(), Craft.Phantom => AircraftNumbers.Phantom(),
            Craft.P38 => AircraftNumbers.P38L(), Craft.Zero => AircraftNumbers.A6M2(), Craft.F15 => AircraftNumbers.F15C(), Craft.Su27 => AircraftNumbers.Su27(),
            Craft.Fw190 => AircraftNumbers.Fw190A8(), Craft.Hurricane => AircraftNumbers.HurricaneIIc(), Craft.Corsair => AircraftNumbers.F4U1D(),
            Craft.P47 => AircraftNumbers.P47D(), Craft.Hellcat => AircraftNumbers.F6F5(), Craft.Yak3 => AircraftNumbers.Yak3(), Craft.Me262 => AircraftNumbers.Me262(),
            _ => AircraftNumbers.P51D(),
        };

        /// <summary>Its guns. The P-51's own numbers already carry the forgiving aim; with easy set, any type gets it.</summary>
        public static CombatNumbers Guns(Craft c, bool easy)
        {
            var g = c switch
            {
                Craft.Spitfire => CombatNumbers.SpitfireIX(), Craft.Bf109 => CombatNumbers.Bf109G(), Craft.Phantom => CombatNumbers.Phantom(),
                Craft.P38 => CombatNumbers.P38L(), Craft.Zero => CombatNumbers.A6M2(), Craft.F15 => CombatNumbers.F15C(), Craft.Su27 => CombatNumbers.Su27(),
                Craft.Fw190 => CombatNumbers.Fw190A8(), Craft.Hurricane => CombatNumbers.HurricaneIIc(), Craft.Corsair => CombatNumbers.F4U1D(),
                Craft.P47 => CombatNumbers.P47D(), Craft.Hellcat => CombatNumbers.F6F5(), Craft.Yak3 => CombatNumbers.Yak3(), Craft.Me262 => CombatNumbers.Me262(),
                _ => CombatNumbers.P51D(),
            };
            if (easy) { g.hitRadiusFt = Math.Max(g.hitRadiusFt + 4, 28); g.spreadMil = Math.Min(g.spreadMil, 2.5); }   // (the P-38 keeps its edge: 30)
            else if (c == Craft.Mustang) { var d = new CombatNumbers(); g.hitRadiusFt = d.hitRadiusFt; g.spreadMil = d.spreadMil; }
            return g;
        }

        /// <summary>Which aircraft a set of numbers is (by its name), for the views.</summary>
        public static Craft Of(AircraftNumbers n)
        {
            string s = n?.name ?? "";
            return s.StartsWith("Spitfire") ? Craft.Spitfire : s.StartsWith("Bf 109") ? Craft.Bf109 : s.StartsWith("F-4") ? Craft.Phantom
                 : s.StartsWith("P-38") ? Craft.P38 : s.StartsWith("A6M") ? Craft.Zero : s.StartsWith("F-15") ? Craft.F15 : s.StartsWith("Su-27") ? Craft.Su27
                 : s.StartsWith("Fw 190") ? Craft.Fw190 : s.StartsWith("Hurricane") ? Craft.Hurricane : s.StartsWith("F4U") ? Craft.Corsair
                 : s.StartsWith("P-47") ? Craft.P47 : s.StartsWith("F6F") ? Craft.Hellcat : s.StartsWith("Yak-3") ? Craft.Yak3 : s.StartsWith("Me 262") ? Craft.Me262
                 : Craft.Mustang;
        }

        public static string BomberName(BomberKind b) => b switch
        {
            BomberKind.B25 => "B-25J Mitchell",
            BomberKind.Lancaster => "Avro Lancaster",
            BomberKind.He111 => "Heinkel He 111",
            _ => "B-17G Flying Fortress",
        };
        public static string BomberShort(BomberKind b) => b switch
        {
            BomberKind.B25 => "B-25",
            BomberKind.Lancaster => "Lancaster",
            BomberKind.He111 => "He 111",
            _ => "B-17",
        };
        public static AircraftNumbers BomberNumbers(BomberKind b) => b switch
        {
            BomberKind.B25 => AircraftNumbers.B25J(),
            BomberKind.Lancaster => AircraftNumbers.Lancaster(),
            BomberKind.He111 => AircraftNumbers.He111(),
            _ => AircraftNumbers.B17G(),
        };
        public static CombatNumbers BomberGuns(BomberKind b) => CombatNumbers.BomberDefense(b);

        /// <summary>"2 P-51s", "P-51 + Spitfire", "3 F-4s": a side in a few words.</summary>
        public static string Describe(Craft[] side)
        {
            bool same = true;
            for (int k = 1; k < side.Length; k++) if (side[k] != side[0]) same = false;
            if (same) return side.Length == 1 ? Short(side[0]) : $"{side.Length} {Short(side[0])}s";
            var parts = new string[side.Length];
            for (int k = 0; k < side.Length; k++) parts[k] = Short(side[k]);
            return string.Join(" + ", parts);
        }

        // ---------- over the wire ----------

        // 2 added the pilots, 3 the arena, 4 arcade, 5 the loadouts, 6 the straight dogfight's switches,
        // 7 bomberDefense, bomberKind, and 3D Chess Board per-side altitude offsets, 8 custom free-placement 3D Chess Board;
        // older versions still read cleanly.
        const byte Version = 8;

        public byte[] ToBytes()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Version);
                w.Write((byte)ours.Length); foreach (var c in ours) w.Write((byte)c);
                w.Write((byte)theirs.Length); foreach (var c in theirs) w.Write((byte)c);
                w.Write(randomStart); w.Write((byte)start); w.Write((byte)range); w.Write((byte)height); w.Write((byte)speed); w.Write(easyAimOurs);
                for (int k = 0; k < ours.Length; k++) w.Write((byte)PilotOf(true, k));
                for (int k = 0; k < theirs.Length; k++) w.Write((byte)PilotOf(false, k));
                w.Write(randomArena); w.Write((byte)arena);
                w.Write(arcade);
                bool loads = oursLoadouts != null || theirsLoadouts != null;
                w.Write(loads);
                if (loads)
                {
                    FitLoadouts();
                    foreach (var l in oursLoadouts) { w.Write((byte)l.a); w.Write((byte)l.b); }
                    foreach (var l in theirsLoadouts) { w.Write((byte)l.a); w.Write((byte)l.b); }
                }
                byte straight = (byte)((straightMissiles ? 1 : 0) | (straightRocket ? 2 : 0) | (straightFlares ? 4 : 0) | (straightPredictor ? 8 : 0));
                w.Write(straight);
                w.Write(bomberDefense);
                w.Write((byte)bomberKind);
                w.Write((short)Math.Max(-3000, Math.Min(3000, oursAltOffsetFt)));
                w.Write((short)Math.Max(-3000, Math.Min(3000, theirsAltOffsetFt)));
                w.Write(customBoard);
                if (customBoard)
                {
                    FitBoard();
                    foreach (var p in oursBoard) { w.Write(ClampBoard(p.xFt)); w.Write(ClampBoard(p.yFt)); w.Write(Math.Max(-3000f, Math.Min(3000f, p.altOffsetFt))); w.Write(p.headingDeg); }
                    foreach (var p in theirsBoard) { w.Write(ClampBoard(p.xFt)); w.Write(ClampBoard(p.yFt)); w.Write(Math.Max(-3000f, Math.Min(3000f, p.altOffsetFt))); w.Write(p.headingDeg); }
                }
                w.Flush();
                return ms.ToArray();
            }
        }

        public static DogfightSetup FromBytes(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                byte version = r.ReadByte();
                if (version < 1 || version > Version) throw new InvalidDataException("A dogfight setup from another version of the game.");
                var s = new DogfightSetup();
                s.ours = new Craft[r.ReadByte()]; for (int k = 0; k < s.ours.Length; k++) s.ours[k] = (Craft)r.ReadByte();
                s.theirs = new Craft[r.ReadByte()]; for (int k = 0; k < s.theirs.Length; k++) s.theirs[k] = (Craft)r.ReadByte();
                s.randomStart = r.ReadBoolean(); s.start = (Scenarios.Start)r.ReadByte(); s.range = (Range)r.ReadByte();
                s.height = (Height)r.ReadByte(); s.speed = (Pace)r.ReadByte(); s.easyAimOurs = r.ReadBoolean();
                if (s.ours.Length < 1 || s.ours.Length > Scenarios.MaxSide || s.theirs.Length < 1 || s.theirs.Length > Scenarios.MaxSide)
                    throw new InvalidDataException("A dogfight setup with too many or too few planes.");
                s.oursPilots = new PilotKind[s.ours.Length];
                s.theirsPilots = new PilotKind[s.theirs.Length];
                if (version >= 2)
                {
                    for (int k = 0; k < s.ours.Length; k++) s.oursPilots[k] = (PilotKind)r.ReadByte();
                    for (int k = 0; k < s.theirs.Length; k++) s.theirsPilots[k] = (PilotKind)r.ReadByte();
                }
                if (version >= 3) { s.randomArena = r.ReadBoolean(); s.arena = r.ReadByte(); }
                if (version >= 4) s.arcade = r.ReadBoolean();
                else s.arcade = true;
                if (version >= 5 && r.ReadBoolean())
                {
                    s.oursLoadouts = new Loadout[s.ours.Length];
                    s.theirsLoadouts = new Loadout[s.theirs.Length];
                    for (int k = 0; k < s.ours.Length; k++) s.oursLoadouts[k] = new Loadout((Kit)r.ReadByte(), (Kit)r.ReadByte());
                    for (int k = 0; k < s.theirs.Length; k++) s.theirsLoadouts[k] = new Loadout((Kit)r.ReadByte(), (Kit)r.ReadByte());
                    s.FitLoadouts();
                }
                if (version >= 6)
                {
                    byte straight = r.ReadByte();
                    s.straightMissiles = (straight & 1) != 0; s.straightRocket = (straight & 2) != 0;
                    s.straightFlares = (straight & 4) != 0; s.straightPredictor = (straight & 8) != 0;
                }
                else { s.straightMissiles = s.straightRocket = s.straightFlares = s.straightPredictor = true; }
                if (version >= 7)
                {
                    s.bomberDefense = r.ReadBoolean();
                    byte bk = r.ReadByte();
                    s.bomberKind = bk <= (byte)BomberKind.He111 ? (BomberKind)bk : BomberKind.B17;
                    s.oursAltOffsetFt = Math.Max(-3000, Math.Min(3000, (int)r.ReadInt16()));
                    s.theirsAltOffsetFt = Math.Max(-3000, Math.Min(3000, (int)r.ReadInt16()));
                }
                if (version >= 8)
                {
                    s.customBoard = r.ReadBoolean();
                    if (s.customBoard)
                    {
                        s.oursBoard = new ChessPlacement[s.ours.Length];
                        s.theirsBoard = new ChessPlacement[s.theirs.Length];
                        for (int k = 0; k < s.ours.Length; k++)
                            s.oursBoard[k] = new ChessPlacement { xFt = ClampBoard(r.ReadSingle()), yFt = ClampBoard(r.ReadSingle()), altOffsetFt = Math.Max(-3000f, Math.Min(3000f, r.ReadSingle())), headingDeg = r.ReadSingle() };
                        for (int k = 0; k < s.theirs.Length; k++)
                            s.theirsBoard[k] = new ChessPlacement { xFt = ClampBoard(r.ReadSingle()), yFt = ClampBoard(r.ReadSingle()), altOffsetFt = Math.Max(-3000f, Math.Min(3000f, r.ReadSingle())), headingDeg = r.ReadSingle() };
                    }
                }
                if (s.arena >= Arenas.Count) s.arena = 0;
                return s;
            }
        }
    }
}
