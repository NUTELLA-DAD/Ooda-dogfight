using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>Starting setups. More complex ones come later.</summary>
    public static class Scenarios
    {
        public const double TurnSec = 3;

        /// <summary>
        /// Head-on: Mustang (player) heading north, Bf 109 heading south, 3 km apart at the same height and
        /// 300 KIAS, offset 300 ft sideways so flying straight is a pass, not a collision. centre is in feet.
        /// </summary>
        public static Battle HeadOn(Vec3d centre, double altFt = 5000, double kias = 300, double gapM = 3000)
        {
            double half = gapM / 0.3048 / 2;
            double ktas = Atmosphere.IasToTasKt(kias, altFt);
            var mustang = new FlightModel(AircraftNumbers.P51D(),
                PointMass.Make(new Vec3d(centre.x - 150, centre.y - half, altFt), ktas, Math.PI / 2));
            var foe = new FlightModel(AircraftNumbers.Bf109G(),
                PointMass.Make(new Vec3d(centre.x + 150, centre.y + half, altFt), ktas, -Math.PI / 2));
            mustang.throttle = foe.throttle = 1;
            return new Battle(mustang, CombatNumbers.P51D(), foe, CombatNumbers.Bf109G());
        }

        /// <summary>The ways a dogfight can begin.</summary>
        public enum Start { HeadOn, Neutral, Offensive, Defensive, Crossing, Perch, Bounced }

        /// <summary>How many ways there are (a random start picks one of them).</summary>
        public const int StartCount = 7;

        public static string Name(Start s) => s == Start.HeadOn ? "head-on" : s == Start.Neutral ? "neutral, side by side"
                                            : s == Start.Offensive ? "you on their tail" : s == Start.Defensive ? "them on your tail"
                                            : s == Start.Crossing ? "crossing, them from your right" : s == Start.Perch ? "you high, on the perch" : "them high, bouncing you";

        /// <summary>The setup screen's short name for a start.</summary>
        public static string Title(Start s) => s == Start.HeadOn ? "Head-on" : s == Start.Neutral ? "Side by side"
                                             : s == Start.Offensive ? "On their six" : s == Start.Defensive ? "Them on your six"
                                             : s == Start.Crossing ? "Crossing" : s == Start.Perch ? "High perch" : "Bounced";

        /// <summary>
        /// A dogfight at 300 KIAS by how it begins, ours P-51s and theirs Bf 109s (1 to 4 each). See the setup overload.
        /// </summary>
        public static Battle Dogfight(Start s, Vec3d centre, double altFt = 5000, double kias = 300, double gapM = 3000, int ours = 1, int theirs = 1)
        {
            var setup = new DogfightSetup
            {
                ours = DogfightSetup.Resize(new[] { Craft.Mustang }, ours), theirs = DogfightSetup.Resize(new[] { Craft.Bf109 }, theirs),
                randomStart = false, start = s,
            };
            return Dogfight(setup, centre, altFt, kias, gapM, false);
        }

        /// <summary>
        /// A dogfight as the setup says (its start must be fixed: see DogfightSetup.Resolved; a random one flies head-on),
        /// round centre (ft) at about altFt. With applySetup the setup's range, height and speed scale and shift gapM, altFt
        /// and kias; without, they are used as given. The starts, before the range scales them:
        /// head-on 3 km apart (gapM), 300 ft off to the side so flying straight is a pass; neutral, side by side 1,500 ft
        /// apart, both heading north; offensive, you 3,000 ft behind them and a little to one side; defensive, the other
        /// way round; crossing, them coming from your right at right angles, both about 1.5 km from where the paths cross;
        /// perch, you 3,500 ft behind and 2,500 ft out to the side of them and 2,500 ft higher, the same way; bounced, the
        /// other way round. Each side flies a finger-four on its leader (side by side, an echelon away from the other side).
        /// All of it is laid out with you heading north, then turned round centre by axisDeg (clockwise from north: an
        /// arena's axis). Order: 0 you, 1 their leader, then your wingmen, then their others.
        /// </summary>
        /// <summary>
        /// Computes the preset starting offsets (ft east/north/up of arena centre) and compass headings (deg clockwise from
        /// north) for both sides of a DogfightSetup. Used both to seed the 3D Chess Board before free dragging and by Dogfight().
        /// </summary>
        public static void ComputePresetBoard(DogfightSetup setup, double axisDeg,
                                              out DogfightSetup.ChessPlacement[] oursOut,
                                              out DogfightSetup.ChessPlacement[] theirsOut,
                                              double gapM = 3000)
        {
            int ours = Math.Max(1, Math.Min(MaxSide, setup.Ours));
            int theirs = Math.Max(1, Math.Min(MaxSide, setup.Theirs));
            double scale = setup.RangeScale;
            gapM *= scale;
            var s = setup.randomStart ? Start.HeadOn : setup.start;
            double half = gapM / 0.3048 / 2;
            double myHdg = Math.PI / 2, foeHdg = Math.PI / 2;
            double turn = axisDeg * Math.PI / 180, cos = Math.Cos(turn), sin = Math.Sin(turn);
            Vec3d Rel(double x, double y, double up) => new Vec3d(x * cos + y * sin, -x * sin + y * cos, up);
            Vec3d me, foe;
            switch (s)
            {
                case Start.HeadOn: me = Rel(-150, -half, 0); foe = Rel(150, half, 0); foeHdg = -Math.PI / 2; break;
                case Start.Neutral: me = Rel(-750 * scale, 0, 0); foe = Rel(750 * scale, 0, 0); break;
                case Start.Offensive: me = Rel(-120, -1500 * scale, 0); foe = Rel(120, 1500 * scale, 100); break;
                case Start.Defensive: me = Rel(120, 1500 * scale, 100); foe = Rel(-120, -1500 * scale, 0); break;
                case Start.Crossing: me = Rel(0, -half, 0); foe = Rel(half, 300, 0); foeHdg = Math.PI; break;
                case Start.Perch: me = Rel(-2500 * scale, -1750 * scale, 1250 * scale); foe = Rel(0, 1750 * scale, -1250 * scale); break;
                default: me = Rel(0, 1750 * scale, -1250 * scale); foe = Rel(-2500 * scale, -1750 * scale, 1250 * scale); break;
            }
            me.z += setup.oursAltOffsetFt;
            foe.z += setup.theirsAltOffsetFt;
            myHdg -= turn; foeHdg -= turn;
            bool echelon = s == Start.Neutral;
            Vec3d Place(Vec3d lead, double hdg, int k, double away)
            {
                Vec3d dir = new Vec3d(Math.Cos(hdg), Math.Sin(hdg), 0), right = new Vec3d(dir.y, -dir.x, 0);
                var (lat, back, up) = echelon ? (500.0 * k * away, 300.0 * k, 50.0 * k) : FingerFour[k];
                return lead + right * lat - dir * back + new Vec3d(0, 0, up);
            }
            float Compass(double hdgRad)
            {
                double deg = (90.0 - hdgRad * 180.0 / Math.PI) % 360.0;
                if (deg < 0) deg += 360.0;
                return (float)deg;
            }
            oursOut = new DogfightSetup.ChessPlacement[ours];
            theirsOut = new DogfightSetup.ChessPlacement[theirs];
            for (int k = 0; k < ours; k++)
            {
                Vec3d p = k == 0 ? me : Place(me, myHdg, k, -1);
                oursOut[k] = new DogfightSetup.ChessPlacement
                {
                    xFt = DogfightSetup.ClampBoard((float)p.x),
                    yFt = DogfightSetup.ClampBoard((float)p.y),
                    altOffsetFt = (float)Math.Max(-3000, Math.Min(3000, p.z)),
                    headingDeg = Compass(myHdg),
                };
            }
            for (int k = 0; k < theirs; k++)
            {
                Vec3d p = k == 0 ? foe : Place(foe, foeHdg, k, 1);
                theirsOut[k] = new DogfightSetup.ChessPlacement
                {
                    xFt = DogfightSetup.ClampBoard((float)p.x),
                    yFt = DogfightSetup.ClampBoard((float)p.y),
                    altOffsetFt = (float)Math.Max(-3000, Math.Min(3000, p.z)),
                    headingDeg = Compass(foeHdg),
                };
            }
        }

        public static Battle Dogfight(DogfightSetup setup, Vec3d centre, double altFt = 5000, double kias = 300, double gapM = 3000, bool applySetup = true,
                                      double axisDeg = 0)
        {
            int ours = Math.Max(1, Math.Min(MaxSide, setup.Ours));
            int theirs = Math.Max(1, Math.Min(MaxSide, setup.Theirs));
            double scale = applySetup ? setup.RangeScale : 1;
            if (applySetup) { altFt += setup.HeightOffsetFt; kias = setup.Kias; gapM *= scale; }
            var s = setup.randomStart ? Start.HeadOn : setup.start;
            double half = gapM / 0.3048 / 2;
            Vec3d me, foe;
            double myHdg = Math.PI / 2, foeHdg = Math.PI / 2;
            // turned clockwise by the axis: offsets round centre, headings anticlockwise from east
            double turn = axisDeg * Math.PI / 180, cos = Math.Cos(turn), sin = Math.Sin(turn);
            Vec3d At(double x, double y, double up) => new Vec3d(centre.x + x * cos + y * sin, centre.y - x * sin + y * cos, altFt + up);
            switch (s)
            {
                case Start.HeadOn: me = At(-150, -half, 0); foe = At(150, half, 0); foeHdg = -Math.PI / 2; break;
                case Start.Neutral: me = At(-750 * scale, 0, 0); foe = At(750 * scale, 0, 0); break;
                case Start.Offensive: me = At(-120, -1500 * scale, 0); foe = At(120, 1500 * scale, 100); break;
                case Start.Defensive: me = At(120, 1500 * scale, 100); foe = At(-120, -1500 * scale, 0); break;
                case Start.Crossing: me = At(0, -half, 0); foe = At(half, 300, 0); foeHdg = Math.PI; break;
                case Start.Perch: me = At(-2500 * scale, -1750 * scale, 1250 * scale); foe = At(0, 1750 * scale, -1250 * scale); break;
                default: me = At(0, 1750 * scale, -1250 * scale); foe = At(-2500 * scale, -1750 * scale, 1250 * scale); break;
            }
            if (applySetup)
            {
                me.z += setup.oursAltOffsetFt;
                foe.z += setup.theirsAltOffsetFt;
            }
            myHdg -= turn; foeHdg -= turn;
            FlightModel Make(Craft c, Vec3d pos, double hdg, double spdKias) =>
                new FlightModel(DogfightSetup.Numbers(c), PointMass.Make(pos, Atmosphere.IasToTasKt(spdKias, pos.z), hdg)) { throttle = 1 };
            // the k-th aircraft's place on its leader: lateral (right positive), back, up, ft
            bool echelon = s == Start.Neutral;
            Vec3d Place(Vec3d lead, double hdg, int k, double away)
            {
                Vec3d dir = new Vec3d(Math.Cos(hdg), Math.Sin(hdg), 0), right = new Vec3d(dir.y, -dir.x, 0);
                var (lat, back, up) = echelon ? (500.0 * k * away, 300.0 * k, 50.0 * k) : FingerFour[k];
                return lead + right * lat - dir * back + new Vec3d(0, 0, up);
            }
            bool easy = setup.easyAimOurs;
            bool bomberDef = setup.bomberDefense;
            // each plane's numbers and guns with its loadout on them (Arcade on): no loadouts picked, everything
            (FlightModel, CombatNumbers) Plane(bool ourSide, int k, Vec3d pos, double hdg)
            {
                if (bomberDef && ourSide && k == 0)
                {
                    var bn = DogfightSetup.BomberNumbers(setup.bomberKind);
                    double bKias = Math.Min(kias, 170);
                    var bm = new FlightModel(bn, PointMass.Make(pos, Atmosphere.IasToTasKt(bKias, pos.z), hdg))
                    {
                        throttle = 0.82, eng1 = 0.82, eng2 = 0.82, eng3 = 0.82, eng4 = 0.82,
                    };
                    var bg = DogfightSetup.BomberGuns(setup.bomberKind);
                    bg.predictor = setup.arcade || setup.straightPredictor;
                    return (bm, bg);
                }
                var c = ourSide ? setup.ours[k] : setup.theirs[k];
                double spd = bomberDef && ourSide ? Math.Min(kias, 215) : kias;
                var m = Make(c, pos, hdg, spd);
                var g = DogfightSetup.Guns(c, ourSide && easy);
                if (setup.arcade)
                {
                    var load = setup.LoadoutOf(ourSide, k);
                    if (load == null) Specials.Arm(g);
                    else load.Value.FitTo(c).Apply(m.numbers, g);
                }
                else setup.ApplyStraight(m.numbers, g);
                return (m, g);
            }
            bool useCustom = applySetup && setup.customBoard && setup.oursBoard != null && setup.oursBoard.Length >= ours
                          && setup.theirsBoard != null && setup.theirsBoard.Length >= theirs;
            (Vec3d pos, double hdg) SlotFor(bool ourSide, int k)
            {
                if (useCustom)
                {
                    var p = ourSide ? setup.oursBoard[k] : setup.theirsBoard[k];
                    double z = altFt + Math.Max(-3000.0, Math.Min(3000.0, p.altOffsetFt));
                    double h = (90.0 - p.headingDeg) * Math.PI / 180.0;
                    return (new Vec3d(centre.x + p.xFt, centre.y + p.yFt, z), h);
                }
                if (ourSide) return (k == 0 ? me : Place(me, myHdg, k, -1), myHdg);
                return (k == 0 ? foe : Place(foe, foeHdg, k, 1), foeHdg);
            }
            var s0 = SlotFor(true, 0);
            var s1 = SlotFor(false, 0);
            var (m0, g0) = Plane(true, 0, s0.pos, s0.hdg);
            var (m1, g1) = Plane(false, 0, s1.pos, s1.hdg);
            var battle = new Battle(m0, g0, m1, g1);
            for (int k = 1; k < ours; k++) { var sk = SlotFor(true, k); var (m, g) = Plane(true, k, sk.pos, sk.hdg); battle.Add(m, g, 0); }
            for (int k = 1; k < theirs; k++) { var sk = SlotFor(false, k); var (m, g) = Plane(false, k, sk.pos, sk.hdg); battle.Add(m, g, 1); }
            Formations.Organise(battle, 0, bomberDef ? CloseUnit : WideUnit, BomberUnit);
            return battle;
        }

        /// <summary>
        /// Raise each side's aircraft together, if it takes it, so none starts less than clearFt over the ground under it or
        /// under where it will be a turn and a half on (so nobody starts nose into a hillside). A side that starts over a ridge
        /// comes in over it; the other stays where it was. groundFt(x, y) is the ground in ft. Returns the most either side went
        /// up, ft (0 if all were clear). The same ground gives the same lift on every machine, so a game over the network stays in step.
        /// </summary>
        public static double LiftClear(Battle b, Func<double, double, double> groundFt, double clearFt = 500)
        {
            var need = new double[2];
            for (int i = 0; i < b.Count; i++)
            {
                var st = b.planes[i].state;
                Vec3d ahead = st.vel * (TurnSec * 1.5);
                foreach (double f in new[] { 0.0, 0.5, 1.0 })
                {
                    Vec3d p = st.pos + ahead * f;
                    int side = b.side[i] == 0 ? 0 : 1;
                    need[side] = Math.Max(need[side], groundFt(p.x, p.y) + clearFt - p.z);
                }
            }
            for (int i = 0; i < b.Count; i++)
            {
                double up = need[b.side[i] == 0 ? 0 : 1];
                if (up > 0) b.planes[i].state.pos.z += up;
            }
            return Math.Max(0, Math.Max(need[0], need[1]));
        }

        /// <summary>Formation spacing (lateral, back, up per unit of a shape, ft): close for escorting, wide for fighting, and the bombers'.</summary>
        public static readonly Vec3d CloseUnit = new Vec3d(60, 60, 15), WideUnit = new Vec3d(450, 350, 60), BomberUnit = new Vec3d(220, 250, 60);

        /// <summary>The most aircraft on each side of a dogfight.</summary>
        public const int MaxSide = 4;

        /// <summary>A finger-four on its leader: lateral (right positive), back, up, ft. Wide, so the AI has room to fight.</summary>
        static readonly (double lat, double back, double up)[] FingerFour = { (0, 0, 0), (-450, 350, 60), (450, 350, -60), (900, 700, -120) };

        /// <summary>
        /// Escort: a B-17 flying its route (waypoints in feet; the first is where it starts) at about 135 KIAS,
        /// the player's Mustang tucked in 600 ft above, 300 ft out to the right and 800 ft behind, and the
        /// Bf 109 coming at them from aheadGapM along the route, 2,000 ft higher, at 300 KIAS.
        /// The bomber is aircraft 2; it is on the player's side.
        /// </summary>
        public static Battle Escort(Vec3d[] route, double bomberKias = 135, double aheadGapM = 5000)
        {
            Vec3d start = route[0];
            Vec3d dir = new Vec3d(route[1].x - start.x, route[1].y - start.y, 0).Normalized;
            Vec3d right = new Vec3d(dir.y, -dir.x, 0);
            double heading = Math.Atan2(dir.y, dir.x);
            double alt = start.z;

            var bomber = new FlightModel(AircraftNumbers.B17G(), PointMass.Make(start, Atmosphere.IasToTasKt(bomberKias, alt), heading));
            bomber.throttle = 0.8;
            Vec3d pPos = start + dir * -800 + right * 300 + new Vec3d(0, 0, 600);
            var mustang = new FlightModel(AircraftNumbers.P51D(), PointMass.Make(pPos, Atmosphere.IasToTasKt(bomberKias + 10, pPos.z), heading));
            mustang.throttle = 0.6;
            Vec3d sPos = start + dir * (aheadGapM / 0.3048) + right * -400 + new Vec3d(0, 0, 2000);
            var foe = new FlightModel(AircraftNumbers.Bf109G(), PointMass.Make(sPos, Atmosphere.IasToTasKt(300, sPos.z), heading + Math.PI));
            foe.throttle = 1;

            var battle = new Battle(mustang, CombatNumbers.P51D(), foe, CombatNumbers.Bf109G());
            var r = new Route { kias = bomberKias, points = route, next = 1 };
            battle.Add(bomber, CombatNumbers.B17G(), 0, r);
            AddGunners(battle);
            Formations.Organise(battle, 0, CloseUnit, BomberUnit);
            return battle;
        }
    
        /// <summary>
        /// The escort battle: a vic of bombers (B-17s, the lead on the route, the others 350 ft out to each side
        /// and 300 ft back) flying the route at bomberKias; the player and wingmen (P-51s) around and above them,
        /// a little faster; and a squadron of Bf 109s coming down the route from aheadM metres away, the first four
        /// 1,500 ft above the route and the second four 1,000 ft higher still. Flak guns sit at flakSites.
        /// Order: 0 the player, 1 the enemy leader, then the bombers, then the wingmen, then the other enemies.
        /// </summary>
        public static Battle Squadron(Vec3d[] route, Vec3d[] flakSites = null, int fighters = 8, int bombers = 3,
                                      double bomberKias = 135, double aheadM = 8000)
        {
            Vec3d start = route[0];
            Vec3d dir = Flat(route[1] - start);
            Vec3d right = new Vec3d(dir.y, -dir.x, 0);
            double heading = Math.Atan2(dir.y, dir.x);
            FlightModel Make(AircraftNumbers n, Vec3d pos, double kias, double hdg, double thr)
            {
                var m = new FlightModel(n, PointMass.Make(pos, Atmosphere.IasToTasKt(kias, pos.z), hdg)) { throttle = thr };
                return m;
            }
            Vec3d Around(Vec3d c, Vec3d d, Vec3d r, double lateral, double back, double up) => c + r * lateral - d * back + new Vec3d(0, 0, up);

            // the escorts (P-51s), in close formation over the bombers: lateral, back, up (ft) from the lead bomber.
            // Two finger-fours, wingtips about a span apart: yours on the right (you lead it), the other on the left, higher.
            // Each four holds its station on the lead bomber until you send it off (Formations.Organise).
            var escort = new[] { (250.0, 450.0, 350.0), (190, 510, 350), (310, 510, 350), (370, 570, 350),
                                 (-250, 650, 550), (-190, 710, 550), (-310, 710, 550), (-370, 770, 550) };
            // the enemy: along the route ahead, coming the other way
            Vec3d at = PointAlong(route, aheadM / 0.3048, out Vec3d edir);
            Vec3d eright = new Vec3d(-edir.y, edir.x, 0);   // their right, flying back down the route
            double ehead = Math.Atan2(-edir.y, -edir.x);
            var foe = new[] { (150.0, 0.0, 1500.0), (-150, 0, 1500), (450, 600, 1500), (-450, 600, 1500), (150, 1500, 2500), (-150, 1500, 2500), (450, 2100, 2500), (-450, 2100, 2500) };

            var battle = new Battle(
                Make(AircraftNumbers.P51D(), Around(start, dir, right, escort[0].Item1, escort[0].Item2, escort[0].Item3), bomberKias, heading, 0.6), CombatNumbers.P51D(),
                Make(AircraftNumbers.Bf109G(), Around(at, -edir, eright, foe[0].Item1, foe[0].Item2, foe[0].Item3), 300, ehead, 1), CombatNumbers.Bf109G());
            var vic = new[] { (0.0, 0.0), (-220, 250), (220, 250) };   // a tight vic: the valley is narrow
            for (int b = 0; b < bombers; b++)
            {
                var (lat, back) = vic[b % vic.Length];
                if (b >= vic.Length) back += 600 * (b / vic.Length);
                var r = new Route { kias = bomberKias, points = Offset(route, lat), next = 1 };
                battle.Add(Make(AircraftNumbers.B17G(), Around(start, dir, right, lat, back, 0), bomberKias, heading, 0.8), CombatNumbers.B17G(), 0, r);
            }
            for (int w = 1; w < fighters; w++)
            {
                var e = escort[w % escort.Length];
                double back = e.Item2 + 900 * (w / escort.Length);
                battle.Add(Make(AircraftNumbers.P51D(), Around(start, dir, right, e.Item1, back, e.Item3), bomberKias, heading, 0.6), CombatNumbers.P51D(), 0);
            }
            for (int w = 1; w < fighters; w++)
            {
                var e = foe[w % foe.Length];
                battle.Add(Make(AircraftNumbers.Bf109G(), Around(at, -edir, eright, e.Item1, e.Item2 + 900 * (w / foe.Length), e.Item3), 300, ehead, 1), CombatNumbers.Bf109G(), 1);
            }
            if (flakSites != null)
            {
                battle.flak = new FlakSite[flakSites.Length];
                for (int k = 0; k < flakSites.Length; k++)
                {
                    var g = FlakSite.SquadronGun(flakSites[k]);
                    g.phase = g.burstSec + g.pauseSec - 0.05 - 0.37 * k % (g.burstSec + g.pauseSec - 0.1);   // staggered, all ready early in the first turn
                    battle.flak[k] = g;
                }
            }
            AddGunners(battle);
            Formations.Organise(battle, 0, CloseUnit, BomberUnit);
            return battle;
        }

        /// <summary>
        /// The Squadron's raid on the castle (Castle): the Squadron's formation (3 B-17s, you and 7 P-51s) flying route, the
        /// run-in track the player picked (Castle.Route: its turn points, the castle, and on past it), with the Bf 109s
        /// coming down it from aheadM away (at most four fifths of the way to the castle, so they always meet you short
        /// of it) and heavy flak at flakSites. The B-17s drop on the castle by their bombsights (the wing bombers on their
        /// lead's), and a stick that lands within Castle.BombHitFt of it hits it; the mission ends when every bomber
        /// still flying has dropped and the bombs have landed (see Strike and Bombing). The castle is the strike's target, already alerted:
        /// there is no look-out and no runway, the 109s are up and waiting. castle: its place in feet.
        /// </summary>
        public static Battle CastleRaid(Vec3d[] route, Vec3d castle, Vec3d[] flakSites = null, int fighters = 8, int bombers = 3,
                                        double bomberKias = 160, double aheadM = 8000)
        {
            double toCastleFt = 0;
            for (int k = 0; k + 1 < route.Length; k++)
            {
                Vec3d leg = route[k + 1] - route[k];
                toCastleFt += Math.Sqrt(leg.x * leg.x + leg.y * leg.y);
                Vec3d c = route[k + 1] - castle;
                if (c.x * c.x + c.y * c.y < 1) break;   // the castle is the last turn point before the run on past it
            }
            var battle = Squadron(route, flakSites, fighters, bombers, bomberKias, Math.Min(aheadM, 0.8 * toCastleFt * Atmosphere.MPerFt));
            for (int i = 0; i < battle.Count; i++)
                if (battle.routes[i] != null) { battle.routes[i].maxClimbDeg = StrikeClimbDeg; battle.routes[i].maxDescentDeg = StrikeDescentDeg; }
            var s = new Strike { target = castle, bombHitFt = Castle.BombHitFt, alerted = true, alertBy = "castle" };
            s.Size(battle.Count);
            battle.strike = s;
            return battle;
        }

        /// <summary>
        /// Valley Run: the player and one P-51 wingman low in the main valley, belowRouteFt under the escort route
        /// (about 250 m over the floor, among the cable-car ropes and the barrage balloons' tethers), startAlongM up the
        /// route and heading up it, chasing two Bf 109s gapM further up the valley at the route's height, heading the same
        /// way. Flak guns sit at flakSites if given. Order: 0 the player, 1 the lead Bf 109, 2 the wingman, 3 the other
        /// Bf 109. Win when both 109s are down. route is in feet, like Escort's.
        /// </summary>
        public static Battle ValleyRun(Vec3d[] route, Vec3d[] flakSites = null, double startAlongM = 4400, double gapM = 1800,
                                       double belowRouteFt = 165, double kias = 280)
        {
            Vec3d start = PointAlong(route, startAlongM / 0.3048, out Vec3d dir);
            Vec3d right = new Vec3d(dir.y, -dir.x, 0);
            double heading = Math.Atan2(dir.y, dir.x);
            Vec3d ahead = PointAlong(route, (startAlongM + gapM) / 0.3048, out Vec3d edir);
            Vec3d eright = new Vec3d(edir.y, -edir.x, 0);
            double ehead = Math.Atan2(edir.y, edir.x);
            FlightModel Make(AircraftNumbers n, Vec3d pos, double ias, double hdg, double thr) =>
                new FlightModel(n, PointMass.Make(pos, Atmosphere.IasToTasKt(ias, pos.z), hdg)) { throttle = thr };

            Vec3d me = start + new Vec3d(0, 0, -belowRouteFt);
            Vec3d wing = me + right * 250 - dir * 400 + new Vec3d(0, 0, 60);              // on your right, a little back and up
            Vec3d lead = ahead + eright * -120 + new Vec3d(0, 0, -100);
            Vec3d second = ahead + eright * 200 - edir * 450 + new Vec3d(0, 0, 50);
            var battle = new Battle(
                Make(AircraftNumbers.P51D(), me, kias, heading, 0.9), CombatNumbers.P51D(),
                Make(AircraftNumbers.Bf109G(), lead, kias - 10, ehead, 0.85), CombatNumbers.Bf109G());
            battle.Add(Make(AircraftNumbers.P51D(), wing, kias, heading, 0.9), CombatNumbers.P51D(), 0);
            battle.Add(Make(AircraftNumbers.Bf109G(), second, kias - 10, ehead, 0.85), CombatNumbers.Bf109G(), 1);
            if (flakSites != null)
            {
                battle.flak = new FlakSite[flakSites.Length];
                for (int k = 0; k < flakSites.Length; k++)
                {
                    var g = new FlakSite { pos = flakSites[k] };
                    g.phase = g.burstSec + g.pauseSec - 0.05 - 0.37 * k % (g.burstSec + g.pauseSec - 0.1);
                    battle.flak[k] = g;
                }
            }
            Formations.Organise(battle, 0, WideUnit, BomberUnit);
            return battle;
        }

        /// <summary>
        /// Town Strike: the Squadron's formation (3 B-17s, you and 7 P-51s) flying route, the path planned on the map,
        /// from the coast to the factory and on past it. Of the 8 Bf 109s, the first patrolFighters fly patrolLoop (a
        /// ring round the town, in feet) in a finger-four, starting on the far side of it from route's start; the rest
        /// wait on the runway (from runwayStart toward runwayEnd) until the strike's look-out sees you. Flak at flakSites.
        /// </summary>
        public static Battle TownStrike(Vec3d[] route, Vec3d factory, Vec3d[] radars, Vec3d[] patrolLoop, Vec3d runwayStart, Vec3d runwayEnd,
                                        Vec3d[] flakSites = null, double bomberKias = 160, int patrolFighters = 4, double patrolKias = 260)
        {
            var battle = Squadron(route, flakSites, 8, 3, bomberKias, 8000);
            for (int i = 0; i < battle.Count; i++)
                if (battle.routes[i] != null) { battle.routes[i].maxClimbDeg = StrikeClimbDeg; battle.routes[i].maxDescentDeg = StrikeDescentDeg; }
            Vec3d along = runwayEnd - runwayStart;
            var s = new Strike
            {
                target = factory, radars = radars ?? new Vec3d[0], runwayStart = runwayStart, runwayDir = Flat(along),
                runwayFt = Math.Sqrt(along.x * along.x + along.y * along.y),
            };
            s.Size(battle.Count);
            battle.strike = s;

            var foes = new System.Collections.Generic.List<int>();
            for (int i = 0; i < battle.Count; i++) if (battle.side[i] != 0) foes.Add(i);

            // the patrol: on the loop, starting at the point furthest from where the bombers come in, flying round it
            int far = 0; double farD = -1;
            for (int k = 0; k < patrolLoop.Length; k++)
            {
                double d = (patrolLoop[k] - route[0]).Length;
                if (d > farD) { farD = d; far = k; }
            }
            var loop = new Vec3d[patrolLoop.Length];
            for (int k = 0; k < loop.Length; k++) loop[k] = patrolLoop[(far + 1 + k) % loop.Length];
            Vec3d at = patrolLoop[far];
            Vec3d dir = Flat(loop[0] - at), right = new Vec3d(dir.y, -dir.x, 0);
            var four = new[] { (0.0, 0.0, 0.0), (-300, 250, 30), (450, 300, -30), (750, 550, -60) };   // a finger-four: lateral, back, up (ft)
            var scramble = new System.Collections.Generic.List<int>();
            for (int f = 0; f < foes.Count; f++)
            {
                int i = foes[f];
                var m = battle.planes[i];
                if (f < patrolFighters)
                {
                    var (lat, back, up) = four[f % four.Length];
                    Vec3d p = at + right * lat - dir * (back + 1200 * (f / four.Length)) + new Vec3d(0, 0, up);
                    m.state = PointMass.Make(p, Atmosphere.IasToTasKt(patrolKias, p.z), Math.Atan2(dir.y, dir.x));
                    m.throttle = 0.8;
                    s.patrols[i] = new Route { points = Offset(loop, lat), kias = patrolKias, maxTurnDeg = 30, maxClimbDeg = 5, reachFt = 2500, loop = true };
                }
                else
                {
                    s.held[i] = true;
                    s.Park(m, scramble.Count);
                    scramble.Add(i);
                }
            }
            s.scramble = scramble.ToArray();
            return battle;
        }

        /// <summary>How steeply the strike's bombers climb (about what a B-17 holds at 160 KIAS) and come down toward the next point's height, degrees.</summary>
        public const double StrikeClimbDeg = 3, StrikeDescentDeg = 6;

        /// <summary>Three gun positions on each bomber (the ones flying routes), after any flak guns, staggered so they don't all fire at once.</summary>
        public static void AddGunners(Battle battle, int perBomber = 3)
        {
            var list = new System.Collections.Generic.List<FlakSite>(battle.flak);
            for (int i = 0; i < battle.Count; i++)
            {
                if (battle.routes[i] == null) continue;
                for (int k = 0; k < perBomber; k++)
                {
                    var g = FlakSite.B17Gunner(i, battle.side[i]);
                    g.pos = battle.planes[i].state.pos; g.vel = battle.planes[i].state.vel;
                    g.phase = (g.burstSec + g.pauseSec) * (k + 0.5) / perBomber;
                    list.Add(g);
                }
            }
            battle.flak = list.ToArray();
        }

        static Vec3d Flat(Vec3d d) => new Vec3d(d.x, d.y, 0).Normalized;

        /// <summary>The point distFt along a route from its start (height included), and the route's direction there.</summary>
        public static Vec3d PointAlong(Vec3d[] route, double distFt, out Vec3d dir)
        {
            for (int i = 0; i + 1 < route.Length; i++)
            {
                Vec3d leg = route[i + 1] - route[i];
                double len = Math.Sqrt(leg.x * leg.x + leg.y * leg.y);
                dir = Flat(leg);
                if (distFt <= len || i + 2 == route.Length) return route[i] + leg * Math.Min(1, distFt / Math.Max(1, len));
                distFt -= len;
            }
            dir = new Vec3d(0, 1, 0);
            return route[0];
        }

        /// <summary>The route moved sideways by lateralFt (right positive), each point along the average of its legs' normals.</summary>
        public static Vec3d[] Offset(Vec3d[] route, double lateralFt)
        {
            if (lateralFt == 0) return route;
            var o = new Vec3d[route.Length];
            for (int i = 0; i < route.Length; i++)
            {
                Vec3d a = Flat(route[Math.Min(i + 1, route.Length - 1)] - route[Math.Max(i - 1, 0)]);
                o[i] = route[i] + new Vec3d(a.y, -a.x, 0) * lateralFt;
            }
            return o;
        }
    }
}
