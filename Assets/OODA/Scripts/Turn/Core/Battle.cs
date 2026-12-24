using System;
using System.Collections.Generic;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>Everything that happened in one movement turn, for playback.</summary>
    public class TurnResult
    {
        public double startTime, dt;
        /// <summary>The steps flown (frames run 0 to steps).</summary>
        public int steps;
        public AircraftFrame[][] frames;
        public List<Trace> traces = new List<Trace>();
        public List<HitEvent> hits = new List<HitEvent>();
        /// <summary>The flares' paths (kept apart from the rounds' traces: they hit nothing), age0 their age at startFrame.</summary>
        public List<Trace> flares = new List<Trace>();
        /// <summary>The balloon mines' drift (see Specials), apart too: a hit means it went off.</summary>
        public List<Trace> mines = new List<Trace>();
        /// <summary>The gravity wells' drift (see Specials), apart too: they hit nothing.</summary>
        public List<Trace> wells = new List<Trace>();
        /// <summary>The time slow bombs' flight and bubble (see Specials), apart too: they hit nothing.</summary>
        public List<Trace> bubbles = new List<Trace>();
        /// <summary>The grapples' lines (see Specials), each from the frame it was out to the last it held.</summary>
        public List<TetherTrace> tethers = new List<TetherTrace>();
        /// <summary>The snow clouds' drift (see Specials), apart too: they hit nothing.</summary>
        public List<Trace> snow = new List<Trace>();
        /// <summary>The jet stream lanes (see JetStream) blowing at some time in the turn: they lie still and hit nothing.</summary>
        public List<LaneTrace> lanes = new List<LaneTrace>();
        /// <summary>The gravity flips' bubbles (see Specials), apart too: they hit nothing.</summary>
        public List<Trace> flips = new List<Trace>();
        /// <summary>The portal pairs open in the turn (see Specials), apart too: they hit nothing.</summary>
        public List<Trace> portals = new List<Trace>();
        /// <summary>The chaff clouds' drift (see Radar), apart too: they hit nothing and show nothing to a heat-seeker.</summary>
        public List<Trace> chaff = new List<Trace>();
        /// <summary>The sonic booms this turn and the planes they shoved (see Specials): kept even when frames aren't recorded.</summary>
        public List<BoomEvent> booms = new List<BoomEvent>();
        public List<BoomShoveEvent> shoves = new List<BoomShoveEvent>();
        /// <summary>Rounds bouncing off a ricochet shield (see Specials): when, where, and whose shield (target) and whose round (shooter). Nothing is worn.</summary>
        public List<HitEvent> ricochets = new List<HitEvent>();
        /// <summary>The bombs falling in the turn (see Bombing and Strike), each from the frame it leaves the bay to the one it lands in.</summary>
        public List<BombTrace> bombs = new List<BombTrace>();
        public int FrameCount => frames[0].Length;
    }

    /// <summary>
    /// The aircraft (0 the player, 1 the enemy, then any others, such as the bomber the player escorts), their
    /// sides, their guns and the rounds in the air. Rounds hit aircraft on the other side. Resolve flies one
    /// simultaneous turn from everyone's plans in small steps, firing, moving and checking every packet, and
    /// reports frames for playback. An aircraft with a route flies it by itself. Pure C#, feet, x east, y north, z up; the ground comes in as a function.
    /// A Clone flies a "what if" without touching the real battle (the ghost path, tracer preview, the AI).
    /// </summary>
    public class Battle
    {
        public const double StepSec = 0.02;
        /// <summary>
        /// Heat-seekers by hand (the Cloud Duel; see Seeker): no lock is shown or waited for. A missile fired by hand
        /// leaves when its plan says and takes what its narrow seeker sees then; every heat-seeker loses a target that a
        /// cloud hides from it. Off (every other fight), they launch on a lock and see through cloud, as before.
        /// </summary>
        public bool manualSeekers;
        /// <summary>Toward the sun (unit, world: x east, y north, z up), for the seekers; zero for no sun. Set by the scene.</summary>
        public Vec3d sunDir;
        public const double CollisionFt = 25;

        public FlightModel[] planes = new FlightModel[0];
        public CombatNumbers[] combat = new CombatNumbers[0];
        public int[] side = new int[0];              // 0 the player's side, 1 the enemy's
        public Route[] routes = new Route[0];        // set for an aircraft that flies a route by itself
        /// <summary>The flights (see Formations.Organise); flightOf and number place each aircraft in one, -1 and 0 for none.</summary>
        public List<FlightGroup> flights = new List<FlightGroup>();
        public int[] flightOf = new int[0];
        public int[] number = new int[0];             // 1 the lead to 4
        public Order[] orders = new Order[0];         // what each one does when nobody plans its turn
        public double[] ammo = new double[0];        // seconds of trigger left
        /// <summary>
        /// Guns that never run dry but overheat (the Cloud Duel; see GunHeat). gunHeat is each one's heat in seconds of fire
        /// stored (0 cold, GunHeat.FullSec overheated), and gunLockUntil the battle time an overheated set is usable again.
        /// </summary>
        public bool gunHeatLimit;
        public double[] gunHeat = new double[0], gunLockUntil = new double[0];
        /// <summary>
        /// The heat-seekers' locks, with manualSeekers (see Seeker.Watch, TrackIrLocks): whom each one is locking (-1 no
        /// one) and for how long it has held them (s, locked at Seeker.LockSec), when it last lost a lock (battle time, for
        /// the shaky light), and the last look (status, the enemy in the cone, range and reach, ft).
        /// </summary>
        /// <summary>
        /// The Cloud Duel's radar (see Radar.DuelRangeFt): a Doppler radar that loses a beaming target. radarOn is each
        /// radar switched on (TurnPlan.radarOff), radarBeamSec how long the target it tracks has beamed it, harms the HARMs left.
        /// </summary>
        public bool dopplerRadar;
        public bool[] radarOn = new bool[0];
        public double[] radarBeamSec = new double[0];
        public int[] harms = new int[0];
        /// <summary>
        /// One weapon set live at a time (the Cloud Duel, see WeaponSets): weaponSet is each plane's live set, and switching
        /// marks a plane spending this turn changing set (TurnPlan.switchTo), when none of its weapons fire.
        /// </summary>
        public bool weaponSets;
        public WeaponSet[] weaponSet = new WeaponSet[0];
        public bool[] switching = new bool[0];
        public int[] irLockTarget = new int[0], irSeen = new int[0];
        public double[] irLockSec = new double[0], irLostAt = new double[0], irRangeFt = new double[0], irReachFt = new double[0];
        public Seeker.Status[] irStatus = new Seeker.Status[0];
        public int[] missiles = new int[0];          // missiles left
        public int[] flares = new int[0];            // flares left
        /// <summary>Radar missiles and chaff left (see Radar); jets only.</summary>
        public int[] radarMissiles = new int[0], chaff = new int[0];
        /// <summary>Who each radar is tracking (-1 no one) and for how long without a break: locked from Radar.LockSec.</summary>
        public int[] radarTrack = new int[0];
        public double[] trackSec = new double[0];
        /// <summary>The specials left (see Specials): balloon mines, heat-blade charges, stealth charges.</summary>
        public int[] balloonMines = new int[0], heatBlades = new int[0], stealths = new int[0], jammers = new int[0];
        /// <summary>Gravity wells left (see Specials).</summary>
        public int[] wells = new int[0];
        /// <summary>Time slow bombs left (see Specials).</summary>
        public int[] slowBombs = new int[0];
        /// <summary>Blink charges left (see Specials).</summary>
        public int[] blinks = new int[0];
        /// <summary>Ricochet shield charges left, and the shield up until this battle time (see Specials).</summary>
        public int[] mirrors = new int[0];
        public double[] mirrorUntil = new double[0];
        /// <summary>Grapple hooks left (see Specials).</summary>
        public int[] grapples = new int[0];
        /// <summary>Snow clouds left (see Specials).</summary>
        public int[] snowClouds = new int[0];
        /// <summary>Jet stream lanes left (see JetStream).</summary>
        public int[] lanes = new int[0];
        /// <summary>Gravity flips left (see Specials).</summary>
        public int[] flips = new int[0];
        /// <summary>Portal pairs left (see Specials).</summary>
        public int[] portals = new int[0];
        /// <summary>Jammed (seeing scrambled ghosts) until this battle time.</summary>
        public double[] jammedUntil = new double[0];
        /// <summary>The heat blade glowing this turn; stealthy until this battle time.</summary>
        public bool[] ramOn = new bool[0];
        public double[] cloakUntil = new double[0];
        int nextFlareId = 1;
        public bool[] down = new bool[0];            // shot down or collided: out of the fight, falling
        public bool[] crashed = new bool[0];         // hit the ground or sea: stopped
        public bool[] hitObstacle = new bool[0];     // crashed into an obstacle (a cable, a bridge, a building) rather than the ground
        public int Count => planes.Length;
        public List<Bullet> bullets = new List<Bullet>();
        public double time;
        public int turn;
        public bool dispersion = true;
        public Lcg rng = new Lcg(1940);
        public Func<double, double, double> groundFt = (x, y) => 0;
        /// <summary>Solid things above the ground (bridges, tunnel mouths, buildings): true if the segment from a to b (feet) hits one.</summary>
        public Func<Vec3d, Vec3d, bool> obstacleHit;
        /// <summary>The air hazards as plain shapes (thread-safe), for AI pilots planning where obstacleHit can't be used. May be null.</summary>
        public WireSet wires;
        /// <summary>Guns on the ground.</summary>
        public FlakSite[] flak = new FlakSite[0];
        /// <summary>The town strike's look-out, patrol, runway and target, or null in the other missions.</summary>
        public Strike strike;

        double[] fireClock = new double[0];

        public Battle(FlightModel a, CombatNumbers ca, FlightModel b, CombatNumbers cb)
        {
            Add(a, ca, 0);
            Add(b, cb, 1);
        }

        /// <summary>Add an aircraft on a side (0 the player's, 1 the enemy's), flying a route by itself if one is given. Returns its index.</summary>
        public int Add(FlightModel m, CombatNumbers c, int onSide, Route route = null)
        {
            int n = planes.Length;
            Array.Resize(ref planes, n + 1); planes[n] = m;
            Array.Resize(ref combat, n + 1); combat[n] = c;
            Array.Resize(ref side, n + 1); side[n] = onSide;
            Array.Resize(ref routes, n + 1); routes[n] = route?.Copy();
            Array.Resize(ref flightOf, n + 1); flightOf[n] = -1;
            Array.Resize(ref number, n + 1);
            Array.Resize(ref orders, n + 1); orders[n] = Order.AutoFight;
            Array.Resize(ref ammo, n + 1); ammo[n] = c.ammoSec;
            Array.Resize(ref gunHeat, n + 1); Array.Resize(ref gunLockUntil, n + 1);
            Array.Resize(ref radarOn, n + 1); radarOn[n] = true; Array.Resize(ref radarBeamSec, n + 1); Array.Resize(ref harms, n + 1);
            Array.Resize(ref weaponSet, n + 1); weaponSet[n] = WeaponSets.Start; Array.Resize(ref switching, n + 1);
            Array.Resize(ref irLockTarget, n + 1); irLockTarget[n] = -1; Array.Resize(ref irSeen, n + 1); irSeen[n] = -1;
            Array.Resize(ref irLockSec, n + 1); Array.Resize(ref irLostAt, n + 1); irLostAt[n] = double.NegativeInfinity;
            Array.Resize(ref irRangeFt, n + 1); Array.Resize(ref irReachFt, n + 1); Array.Resize(ref irStatus, n + 1);
            Array.Resize(ref missiles, n + 1); missiles[n] = c.missiles;
            Array.Resize(ref flares, n + 1); flares[n] = c.flares;
            Array.Resize(ref radarMissiles, n + 1); radarMissiles[n] = c.radarRangeFt > 0 ? c.radarMissiles : 0;
            Array.Resize(ref chaff, n + 1); chaff[n] = c.chaff;
            Array.Resize(ref radarTrack, n + 1); radarTrack[n] = -1;
            Array.Resize(ref trackSec, n + 1);
            Array.Resize(ref balloonMines, n + 1); balloonMines[n] = c.balloonMines;
            Array.Resize(ref heatBlades, n + 1); heatBlades[n] = c.heatBlades;
            Array.Resize(ref stealths, n + 1); stealths[n] = c.stealths;
            Array.Resize(ref jammers, n + 1); jammers[n] = c.jammers;
            Array.Resize(ref wells, n + 1); wells[n] = c.wells;
            Array.Resize(ref slowBombs, n + 1); slowBombs[n] = c.slowBombs;
            Array.Resize(ref blinks, n + 1); blinks[n] = c.blinks;
            Array.Resize(ref mirrors, n + 1); mirrors[n] = c.mirrors;
            Array.Resize(ref mirrorUntil, n + 1);
            Array.Resize(ref grapples, n + 1); grapples[n] = c.grapples;
            Array.Resize(ref snowClouds, n + 1); snowClouds[n] = c.snowClouds;
            Array.Resize(ref lanes, n + 1); lanes[n] = c.lanes;
            Array.Resize(ref flips, n + 1); flips[n] = c.flips;
            Array.Resize(ref portals, n + 1); portals[n] = c.portals;
            Array.Resize(ref jammedUntil, n + 1);
            Array.Resize(ref ramOn, n + 1);
            Array.Resize(ref cloakUntil, n + 1);
            Array.Resize(ref down, n + 1);
            Array.Resize(ref crashed, n + 1);
            Array.Resize(ref hitObstacle, n + 1);
            Array.Resize(ref fireClock, n + 1);
            strike?.Size(n + 1);
            return n;
        }

        /// <summary>True when this fight includes manual-turret defensive bombers (Dogfight Bomber Defense).</summary>
        public bool HasDefenseBombers
        {
            get
            {
                for (int i = 0; i < Count; i++) if (combat[i].manualTurret) return true;
                return false;
            }
        }

        /// <summary>
        /// Which side owns the defensive bombers (0 or 1), or -1 if this fight has none.
        /// If any side has lost all its bombers, returns that defeated side.
        /// </summary>
        public int DefenseBomberSide
        {
            get
            {
                bool has0 = false, alive0 = false, has1 = false, alive1 = false;
                for (int i = 0; i < Count; i++)
                {
                    if (!combat[i].manualTurret) continue;
                    if (side[i] == 0) { has0 = true; if (!Out(i)) alive0 = true; }
                    else { has1 = true; if (!Out(i)) alive1 = true; }
                }
                if (has0 && !alive0) return 0;
                if (has1 && !alive1) return 1;
                return has0 ? 0 : has1 ? 1 : -1;
            }
        }

        /// <summary>
        /// True once a Bomber Defense side has lost every one of its bombers: automatic win for the other team,
        /// even while escort fighters are still airborne.
        /// </summary>
        public bool AllDefenseBombersDown
        {
            get
            {
                bool has0 = false, alive0 = false, has1 = false, alive1 = false;
                for (int i = 0; i < Count; i++)
                {
                    if (!combat[i].manualTurret) continue;
                    if (side[i] == 0) { has0 = true; if (!Out(i)) alive0 = true; }
                    else { has1 = true; if (!Out(i)) alive1 = true; }
                }
                return (has0 && !alive0) || (has1 && !alive1);
            }
        }

        /// <summary>
        /// The fight is over when the player is out, or all Bomber Defense bombers on a side are destroyed, or the enemy
        /// has no aircraft left, or there are aircraft flying routes (the bombers) and none of them is still flying one.
        /// </summary>
        public bool Over => OverWith(Out(0));

        /// <summary>Over, with playerOut saying whether the player counts as out (not when they can carry on in another of theirs).</summary>
        public bool OverWith(bool playerOut)
        {
            {
                if (playerOut || AllDefenseBombersDown) return true;
                bool enemyLeft = false, anyRoute = false, routeFlying = false;
                for (int i = 0; i < Count; i++)
                {
                    if (side[i] != side[0] && (!Out(i) || strike != null && strike.Held(i))) enemyLeft = true;
                    if (routes[i] == null) continue;
                    anyRoute = true;
                    // a strike's bombers are through once they have let their bombs go and seen them land
                    if (!Out(i) && !routes[i].Done && (strike == null || !strike.Through(this, i))) routeFlying = true;
                }
                // a strike goes on to the factory even with the sky clear, and until the last bomb has landed
                return (!enemyLeft && strike == null) || (anyRoute && !routeFlying && (strike == null || strike.bombs.Count == 0));
            }
        }
        /// <summary>
        /// Trade two aircraft's places in every list, so aircraft b becomes index a and the other way round (the rounds,
        /// missiles, gunners and formation slots are renumbered with them). For the player taking over a wingman: Swap(0, k).
        /// Each aircraft keeps what it carries (its route, its formation slot, its place on the strike's runway or patrol),
        /// so swapping back restores everything. Any side, any role.
        /// </summary>
        public void Swap(int a, int b)
        {
            if (a == b || a < 0 || b < 0 || a >= Count || b >= Count) return;
            void S<T>(T[] arr) { var t = arr[a]; arr[a] = arr[b]; arr[b] = t; }
            int Map(int i) => i == a ? b : i == b ? a : i;
            side = (int[])side.Clone(); combat = (CombatNumbers[])combat.Clone();   // new arrays: clones share these two
            S(planes); S(combat); S(side); S(routes); S(flightOf); S(number); S(orders); S(ammo); S(gunHeat); S(gunLockUntil); S(radarOn); S(radarBeamSec); S(harms); S(weaponSet); S(switching); S(irLockTarget); S(irSeen); S(irLockSec); S(irLostAt); S(irRangeFt); S(irReachFt); S(irStatus); S(missiles); S(flares); S(radarMissiles); S(chaff); S(radarTrack); S(trackSec); S(balloonMines); S(heatBlades); S(stealths); S(jammers); S(wells); S(slowBombs); S(blinks); S(mirrors); S(mirrorUntil); S(grapples); S(snowClouds); S(lanes); S(flips); S(portals); S(jammedUntil); S(ramOn); S(cloakUntil); S(down); S(crashed); S(hitObstacle); S(fireClock);
            foreach (var bl in bullets)
            {
                if (bl.owner >= 0) bl.owner = Map(bl.owner);
                if (bl.missed >= 0) bl.missed = Map(bl.missed);
                if (bl is Missile ms && ms.target >= 0) ms.target = Map(ms.target);
                if (bl is Missile ma && ma.aimedAt >= 0) ma.aimedAt = Map(ma.aimedAt);
                if (bl is Tether tl && tl.target >= 0) tl.target = Map(tl.target);
            }
            for (int i = 0; i < Count; i++) if (radarTrack[i] >= 0) radarTrack[i] = Map(radarTrack[i]);
            for (int i = 0; i < Count; i++) { if (irLockTarget[i] >= 0) irLockTarget[i] = Map(irLockTarget[i]); if (irSeen[i] >= 0) irSeen[i] = Map(irSeen[i]); }
            foreach (var g in flak)
            {
                if (g.carrier >= 0) g.carrier = Map(g.carrier);
                if (g.target >= 0) g.target = Map(g.target);
            }
            if (strike != null)
            {
                S(strike.patrols); S(strike.held); S(strike.struck); S(strike.struckAt);
                S(strike.sticksDropped); S(strike.dropped); S(strike.droppedAt); S(strike.aimErrFt);
                foreach (var bm in strike.bombs) bm.owner = Map(bm.owner);
                var sc = new int[strike.scramble.Length];   // a new array: clones share the old one
                for (int k = 0; k < sc.Length; k++) sc[k] = Map(strike.scramble[k]);
                strike.scramble = sc;
            }
        }

        /// <summary>Out of the fight: down, crashed, or (in the strike) still waiting on the runway.</summary>
        public bool Out(int i) => down[i] || crashed[i] || strike != null && strike.Held(i);

        /// <summary>Jammed now (see Specials).</summary>
        public bool Jammed(int i) => i >= 0 && i < Count && !Out(i) && time < jammedUntil[i] - 1e-9;

        /// <summary>
        /// Aircraft i sees the other side's likely moves (their projected paths, ghosts and tracers): someone still flying in
        /// its flight carries the predictor (CombatNumbers.predictor; a plane in no flight counts only its own), and neither i
        /// nor that carrier is jammed. A jammer blinds the predictor it reaches, and a jammed pilot's own picture with it.
        /// </summary>
        public bool Predicts(int i)
        {
            if (i < 0 || i >= Count || Jammed(i)) return false;
            int f = i < flightOf.Length ? flightOf[i] : -1;
            for (int j = 0; j < Count; j++)
            {
                if (j != i && (f < 0 || flightOf[j] != f || side[j] != side[i])) continue;
                if (combat[j].predictor && !Out(j) && !Jammed(j)) return true;
            }
            return false;
        }

        /// <summary>Stealthy now (see Specials): the other side's pilots, flak and gunners don't see it; heat-seekers still do.</summary>
        public bool Cloaked(int i) => i >= 0 && i < Count && !Out(i) && time < cloakUntil[i] - 1e-9;

        /// <summary>The ricochet shield is up now (see Specials): rounds bounce off it.</summary>
        public bool Mirrored(int i) => i >= 0 && i < Count && !Out(i) && time < mirrorUntil[i] - 1e-9;

        /// <summary>Aircraft i's heat as a seeker at eye sees it: its engines, and the heat blade's glow on top.</summary>
        public double HeatOf(int i, Vec3d eye)
        {
            if (Iced(i)) return 0;   // cased in ice (see Loadout) or rimed (a snow cloud): nothing for a seeker to see
            double h = Heat.Of(planes[i], combat[i], eye, manualSeekers);   // the Cloud Duel sees heat by its sharper angle rule
            return ramOn[i] ? h + Specials.BladeHeat : h;
        }

        /// <summary>
        /// Cold to a heat-seeker: cased in ice all fight (the Ice pick), or rimed over from a snow cloud until it melts
        /// (Systems.RimeCold). No seeker locks it, and one already on its way shatters on it.
        /// </summary>
        public bool Iced(int i) => i >= 0 && i < Count && (combat[i].iced || planes[i].systems.RimeCold);

        /// <summary>Frames from an old recorded turn for the next Resolve to write into (it takes them, once), or null. See Resolve.</summary>
        [NonSerialized] public AircraftFrame[][] frameStore;

        public Battle Clone()
        {
            var c = (Battle)MemberwiseClone();
            c.frameStore = null;
            c.planes = new FlightModel[Count];
            c.routes = new Route[Count];
            for (int i = 0; i < Count; i++) { c.planes[i] = planes[i].Clone(); c.routes[i] = routes[i]?.Copy(); }
            c.flightOf = (int[])flightOf.Clone(); c.number = (int[])number.Clone(); c.orders = (Order[])orders.Clone();
            c.flights = flights.ConvertAll(f => f.Copy());
            c.ammo = (double[])ammo.Clone(); c.missiles = (int[])missiles.Clone(); c.flares = (int[])flares.Clone();
            c.gunHeat = (double[])gunHeat.Clone(); c.gunLockUntil = (double[])gunLockUntil.Clone();
            c.radarOn = (bool[])radarOn.Clone(); c.radarBeamSec = (double[])radarBeamSec.Clone(); c.harms = (int[])harms.Clone();
            c.weaponSet = (WeaponSet[])weaponSet.Clone(); c.switching = (bool[])switching.Clone();
            c.irLockTarget = (int[])irLockTarget.Clone(); c.irSeen = (int[])irSeen.Clone(); c.irLockSec = (double[])irLockSec.Clone(); c.irLostAt = (double[])irLostAt.Clone();
            c.irRangeFt = (double[])irRangeFt.Clone(); c.irReachFt = (double[])irReachFt.Clone(); c.irStatus = (Seeker.Status[])irStatus.Clone();
            c.radarMissiles = (int[])radarMissiles.Clone(); c.chaff = (int[])chaff.Clone(); c.radarTrack = (int[])radarTrack.Clone(); c.trackSec = (double[])trackSec.Clone();
            c.balloonMines = (int[])balloonMines.Clone(); c.heatBlades = (int[])heatBlades.Clone(); c.stealths = (int[])stealths.Clone(); c.jammers = (int[])jammers.Clone(); c.wells = (int[])wells.Clone(); c.slowBombs = (int[])slowBombs.Clone(); c.blinks = (int[])blinks.Clone(); c.mirrors = (int[])mirrors.Clone(); c.mirrorUntil = (double[])mirrorUntil.Clone(); c.grapples = (int[])grapples.Clone(); c.snowClouds = (int[])snowClouds.Clone(); c.lanes = (int[])lanes.Clone(); c.flips = (int[])flips.Clone(); c.portals = (int[])portals.Clone(); c.jammedUntil = (double[])jammedUntil.Clone();
            c.ramOn = (bool[])ramOn.Clone(); c.cloakUntil = (double[])cloakUntil.Clone();
            c.down = (bool[])down.Clone(); c.crashed = (bool[])crashed.Clone(); c.hitObstacle = (bool[])hitObstacle.Clone();
            c.fireClock = (double[])fireClock.Clone();
            c.flak = new FlakSite[flak.Length];
            for (int k = 0; k < flak.Length; k++) c.flak[k] = flak[k].Copy();
            c.bullets = new List<Bullet>(bullets.Count);
            foreach (var b in bullets) c.bullets.Add(b.Copy());
            c.strike = strike?.Copy();
            return c;
        }

        /// <summary>
        /// Put this battle back as snapshot was (a Clone of it taken earlier, with the same aircraft), keeping this object,
        /// its planes array and each aircraft's FlightModel object, so everything holding them (the replay's tape knows a
        /// plane by its object) still does. Every field is copied from a fresh clone of the snapshot, so the snapshot can be
        /// restored again. For the Cloud Duel's live flares: a turn is flown again from its start with a flare added where
        /// the pilot pressed.
        /// </summary>
        public void Restore(Battle snapshot)
        {
            if (snapshot.Count != Count) throw new ArgumentException("Restore needs a snapshot of the same aircraft");
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var c = snapshot.Clone();
            var keepPlanes = planes;
            foreach (var f in typeof(Battle).GetFields(all)) f.SetValue(this, f.GetValue(c));
            var modelFields = typeof(FlightModel).GetFields(all);
            for (int i = 0; i < keepPlanes.Length; i++)
                foreach (var f in modelFields) f.SetValue(keepPlanes[i], f.GetValue(c.planes[i]));
            planes = keepPlanes;
            frameStore = null;
        }

        /// <summary>
        /// Each step with manualSeekers: every plane with a heat-seeker left looks down its seeker (Seeker.Watch). An enemy
        /// it could take adds the step to the lock on it (a new one starts afresh); anything else drains the lock at
        /// Seeker.LockDrain. Losing a held lock notes the moment, so a lock won back soon after shows shaky.
        /// </summary>
        void TrackIrLocks()
        {
            for (int i = 0; i < Count; i++)
            {
                if (Out(i) || missiles[i] <= 0 || combat[i].manualTurret)
                {
                    irStatus[i] = Seeker.Status.None; irSeen[i] = irLockTarget[i] = -1; irLockSec[i] = 0;
                    continue;
                }
                var st = Seeker.Watch(this, i, out int seen, out double range, out double reach);
                irSeen[i] = seen; irRangeFt[i] = range; irReachFt[i] = reach;
                bool wasLocked = IrLocked(i);
                if (st == Seeker.Status.Tracking)
                {
                    if (irLockTarget[i] != seen) { irLockTarget[i] = seen; irLockSec[i] = 0; }
                    irLockSec[i] = Math.Min(Seeker.LockSec, irLockSec[i] + StepSec);   // held no longer than a lock: so it drains in a fraction of a second
                }
                else
                {
                    irLockSec[i] = Math.Max(0, irLockSec[i] - StepSec * Seeker.LockDrain);
                    if (irLockSec[i] <= 0) irLockTarget[i] = -1;
                }
                if (irLockTarget[i] >= 0 && Out(irLockTarget[i])) { irLockTarget[i] = -1; irLockSec[i] = 0; }
                if (wasLocked && !IrLocked(i)) irLostAt[i] = time + StepSec;
                irStatus[i] = IrLocked(i) && st == Seeker.Status.Tracking ? Seeker.Status.Locked : st;
            }
        }

        /// <summary>Plane i's heat-seeker holds a lock (Seeker.LockSec on one target).</summary>
        public bool IrLocked(int i) => i >= 0 && i < irLockSec.Length && irLockTarget[i] >= 0 && irLockSec[i] >= Seeker.LockSec - 1e-9;

        /// <summary>Plane i's lock light: steady on a lock held since it was last lost ShakySec ago, flashing while tracking or shaky.</summary>
        public Seeker.Light IrLight(int i)
        {
            if (!manualSeekers || i >= irLockSec.Length) return Seeker.Light.Off;
            if (IrLocked(i) && time - irLostAt[i] >= Seeker.ShakySec) return Seeker.Light.Steady;
            return irLockSec[i] > 0 ? Seeker.Light.Flash : Seeker.Light.Off;
        }

        /// <summary>
        /// With weaponSets: a plan changing set fires nothing this turn (switching marks it), and any other fires only from
        /// its live set (guns; the heat-seeker; the radar missile; the HARM).
        /// </summary>
        /// <summary>
        /// With weaponSets the radar runs only while the radar missiles are the live set (and not being changed): on guns,
        /// IR or the HARM it is dark, so it tracks nothing and gives an enemy HARM nothing to home on. Without sets, always.
        /// </summary>
        public bool RadarSetLive(int i) => !weaponSets || (weaponSet[i] == WeaponSet.Radar && !switching[i]);

        void KeepToSet(int i, ref TurnPlan p)
        {
            switching[i] = p.switchTo >= 1 && p.switchTo <= WeaponSets.Count && (WeaponSet)(p.switchTo - 1) != weaponSet[i] && !Out(i);
            var live = weaponSet[i];
            if (switching[i] || live != WeaponSet.Guns) { p.burstStart = p.burstEnd = 0; }
            if (switching[i] || live != WeaponSet.Heat) p.missile = false;
            if (switching[i] || live != WeaponSet.Radar) p.radarMissile = false;
            if (switching[i] || live != WeaponSet.Harm) p.harm = false;
        }

        /// <summary>A step of firing with gunHeatLimit: the guns warm by the seconds fired, and lock for GunHeat.LockSec when full.</summary>
        void HeatGuns(int i, double fired)
        {
            gunHeat[i] += fired;
            if (gunHeat[i] < GunHeat.FullSec) return;
            gunHeat[i] = GunHeat.FullSec;
            gunLockUntil[i] = time + StepSec + GunHeat.LockSec;
        }

        /// <summary>
        /// A step off the trigger with gunHeatLimit: the guns cool at GunHeat.CoolRate seconds of heat a second; overheated,
        /// they cool from full to cold across the lock instead, so they come back cold.
        /// </summary>
        void CoolGuns(int i)
        {
            double end = time + StepSec;
            if (end < gunLockUntil[i]) gunHeat[i] = GunHeat.FullSec * (gunLockUntil[i] - end) / GunHeat.LockSec;
            else gunHeat[i] = Math.Max(0, gunHeat[i] - StepSec * GunHeat.CoolRate);
        }

        /// <summary>The direction the guns point: the nose, which sits the angle of attack above the flight path.</summary>
        public static Vec3d GunLine(FlightModel m)
        {
            double a = m.AlphaDeg * Math.PI / 180;
            return (m.Forward * Math.Cos(a) + m.Up * Math.Sin(a)).Normalized;
        }

        /// <summary>
        /// Fly one turn. With record false nothing is stored for playback (faster, for previews and the AI);
        /// hits and outcomes still happen. onStep sees the battle after each step (the AI scores along the way).
        /// p0 and p1 are the player's and the enemy's plans; aircraft with routes plan for themselves.
        /// </summary>
        public TurnResult Resolve(TurnPlan p0, TurnPlan p1, double turnSec, bool record = true, Action<Battle, int> onStep = null)
            => Resolve(new TurnPlan?[] { p0, p1 }, turnSec, record, onStep);

        /// <summary>Fly one turn from a plan for each aircraft by index; a missing one holds (or flies its route).</summary>
        public TurnResult Resolve(TurnPlan?[] given, double turnSec, bool record = true, Action<Battle, int> onStep = null)
        {
            int n = Count;
            var plans = new TurnPlan[n];
            var keeping = new bool[n];   // flying its slot in its flight's formation this turn (the station keeper has it)
            for (int i = 0; i < n; i++)
            {
                var slot = InFormation(i) ? FormationSlot(i) : null;
                keeping[i] = slot != null;
                bool mine = i < given.Length && given[i].HasValue;
                plans[i] = strike != null && strike.OnPatrol(i) ? strike.patrols[i].Plan(planes[i])
                         : slot != null ? slot.Plan(this, i, turnSec)
                         : routes[i] != null && !(orders[i] == Order.YouControl && mine) ? routes[i].Plan(planes[i])
                         : mine ? given[i].Value : TurnPlan.Holding();
                // the player's bombardier lets go when the player says, whoever flies the plane (its route, its slot)
                if (mine && given[i].Value.bombHand) { plans[i].bombHand = true; plans[i].bomb = given[i].Value.bomb; plans[i].bombAt = given[i].Value.bombAt; }
            }
            if (weaponSets) for (int i = 0; i < n; i++) KeepToSet(i, ref plans[i]);
            int steps = (int)Math.Round(turnSec / StepSec);
            var launched = new bool[n];
            var radarLaunched = new bool[n];
            var harmLaunched = new bool[n];
            for (int i = 0; i < n; i++) radarOn[i] = !plans[i].radarOff && RadarSetLive(i);
            var dropBombs = new bool[n];
            strike?.TurnStarts();
            bool[] dropMine = new bool[n], throwWell = new bool[n], throwSlow = new bool[n], blinkNow = new bool[n], blinked = new bool[n], hookArmed = new bool[n], cutArmed = new bool[n], letSnow = new bool[n], layLane = new bool[n], openPortal = new bool[n];
            for (int i = 0; i < n; i++)
            {
                ramOn[i] = false;
                if (Out(i)) continue;
                if (plans[i].ram && heatBlades[i] > 0) { ramOn[i] = true; heatBlades[i]--; }
                if (plans[i].cloak && stealths[i] > 0) { cloakUntil[i] = time + Specials.CloakSec; stealths[i]--; }
                if (plans[i].mine && balloonMines[i] > 0) { dropMine[i] = true; balloonMines[i]--; }
                if (plans[i].well && wells[i] > 0) { throwWell[i] = true; wells[i]--; }
                if (plans[i].slow && slowBombs[i] > 0) { throwSlow[i] = true; slowBombs[i]--; }
                if (plans[i].blink && blinks[i] > 0) { blinkNow[i] = true; blinks[i]--; }
                if (plans[i].mirror && mirrors[i] > 0 && !Mirrored(i)) { mirrorUntil[i] = time + Specials.MirrorSec; mirrors[i]--; }
                if (plans[i].grapple) { if (LineOf(i) != null) cutArmed[i] = true; else if (grapples[i] > 0) hookArmed[i] = true; }   // a hook is spent only when it catches
                if (plans[i].snow && snowClouds[i] > 0) { letSnow[i] = true; snowClouds[i]--; }
                if (plans[i].lane && lanes[i] > 0) { layLane[i] = true; lanes[i]--; }
                // Gravity flip: a bubble of upside-down gravity opens where it is now, at once
                if (plans[i].flip && flips[i] > 0) { flips[i]--; bullets.Add(Flip.Make(i, side[i], planes[i].state.pos, time)); }
                if (plans[i].portal && portals[i] > 0) { openPortal[i] = true; portals[i]--; }
                if (strike != null && plans[i].bombHand && plans[i].bomb && strike.SticksLeft(this, i) > 0) dropBombs[i] = true;
            }
            for (int i = 0; i < n; i++)
            {
                if (Out(i) || !plans[i].jam || jammers[i] <= 0) continue;
                jammers[i]--;
                // every enemy near it, and any enemy radar tracking it from farther out: their picture scrambled, their
                // predictors blind, and their radars' tracks and locks broken for as long (TrackRadars)
                for (int j = 0; j < n; j++)
                    if (side[j] != side[i] && !Out(j) && ((planes[j].state.pos - planes[i].state.pos).Length <= Specials.JamRangeFt || radarTrack[j] == i))
                    {
                        jammedUntil[j] = Math.Max(jammedUntil[j], time + Specials.JamSec);
                        radarTrack[j] = -1; trackSec[j] = 0;
                    }
            }
            // the sonic boom, built and spent inside the turn (the blade cools as it ends): each one's build, whether it has
            // broken the barrier, and whom its shock cone has shoved already
            var ramHeat = new double[n];
            var sonic = new bool[n];
            var shoved = new bool[n, n];
            // a recorded turn can write into frames handed back from an old one (frameStore: the planning preview's, so the
            // preview flown every frame the stick moves doesn't make a quarter of a megabyte of garbage each time); every
            // frame is written below, so nothing of the old turn is left in them
            var store = frameStore; frameStore = null;
            bool reuse = record && store != null && store.Length == n;
            for (int i = 0; reuse && i < n; i++) reuse = store[i] != null && store[i].Length == steps + 1;
            var res = new TurnResult { startTime = time, dt = StepSec, steps = steps, frames = reuse ? store : new AircraftFrame[n][] };
            var traceOf = record ? new Dictionary<Bullet, Trace>() : null;
            if (record)
            {
                for (int i = 0; i < n; i++) { if (!reuse) res.frames[i] = new AircraftFrame[steps + 1]; res.frames[i][0] = Frame(i, false, ramHeat[i], sonic[i]); }
                foreach (var b in bullets) StartTrace(res, traceOf, b, 0);
            }

            // each step's scratch, made once a turn (not 150 times) and cleared or filled at every step
            bool[] firing = new bool[n], warped = new bool[n];
            var before = new Vec3d[n];
            var velBefore = new Vec3d[n];
            var clock = new double[n];
            for (int k = 1; k <= steps; k++)
            {
                double t = (k - 1) * StepSec;   // time into the turn at the start of this step
                Array.Clear(firing, 0, n); Array.Clear(warped, 0, n);
                for (int i = 0; i < n; i++) { before[i] = planes[i].state.pos; velBefore[i] = planes[i].state.vel; }
                // Time slow bubbles: how much of this step each aircraft lives (1 outside any bubble)
                bool anySlow = AnyBubbleUp();
                for (int i = 0; i < n; i++) clock[i] = anySlow ? SlowClock(planes[i].state.pos) : 1;

                // Aircraft
                for (int i = 0; i < n; i++)
                {
                    if (crashed[i] || strike != null && strike.Held(i)) continue;
                    var m = planes[i];
                    FlightControls c = down[i]
                        ? new FlightControls { pitch = -0.1, roll = 0.25 * (i % 2 == 0 ? 1 : -1), throttle = 0 }
                        : plans[i].ControlsFor(m, t);
                    double dti = StepSec * clock[i];   // slowed time: it flies, turns and burns less of the step
                    m.Step(c, dti);
                    if (!down[i]) { m.systems.Step(dti); if (m.systems.Lost) GoDown(i); }   // the leak runs the tanks dry
                    if (m.AltFt <= groundFt(m.state.pos.x, m.state.pos.y)) { crashed[i] = true; down[i] = true; }
                    else if (obstacleHit != null && obstacleHit(before[i], m.state.pos)) { crashed[i] = true; down[i] = true; hitObstacle[i] = true; }
                }

                // Gravity wells: every open one pulls on every plane still flying (both sides: it bends your own turn too)
                PullPlanes(clock);

                // Blink: in the step its plan's moment falls in (the last step at the latest), a hop ahead along the path. The
                // step's sweep for rounds and collisions starts from where it would have been, so nothing it jumped past touches it.
                for (int i = 0; i < n; i++)
                {
                    blinked[i] = false;
                    if (!blinkNow[i] || k < steps && t + StepSec <= Math.Max(0, plans[i].blinkAt) + 1e-9) continue;
                    blinkNow[i] = false;
                    if (Out(i)) continue;
                    Vec3d hop = Blink(i, plans[i], t + StepSec);
                    before[i] = before[i] + hop;
                    blinked[i] = hop.Length > 1;
                }
                // Grapples: hooks catch (or lines are cut) from their planned moment, then every line pulls its two ends
                Grapple(plans, hookArmed, cutArmed, t, res, traceOf, k);
                // Snow clouds: every plane inside one picks up rime (both sides: you fly out through yours)
                IcePlanes();
                // Jet streams: every plane inside one rides its wind (both sides: you too)
                BlowPlanes();
                // Gravity flips: everyone inside one falls up, all but the plane that set it off (wrecks too)
                FlipPlanes();

                // Portals: a plane that flew through a ring comes out of its twin (its plan's aim turned with it)
                WarpPlanes(before, plans, warped);

                for (int i = 0; i < n; i++) routes[i]?.Advance(planes[i]);
                TrackRadars(plans);

                // Balloon mines: let go behind, in the step its plan's moment falls in (the last step at the latest)
                for (int i = 0; i < n; i++)
                {
                    if (!dropMine[i] || k < steps && t + StepSec <= Math.Max(0, plans[i].mineAt) + 1e-9) continue;
                    dropMine[i] = false;
                    if (Out(i)) continue;
                    var m = planes[i];
                    var mn = Mine.Make(i, side[i], m.state.pos - m.Forward * 50 - m.Up * 6, m.state.vel * 0.25, time + StepSec, k);
                    bullets.Add(mn);
                    if (record) StartTrace(res, traceOf, mn, k);
                }
                // Gravity wells: thrown ahead and into the turn, in the step its plan's moment falls in (the last step at the latest)
                for (int i = 0; i < n; i++)
                {
                    if (!throwWell[i] || k < steps && t + StepSec <= Math.Max(0, plans[i].wellAt) + 1e-9) continue;
                    throwWell[i] = false;
                    if (Out(i)) continue;
                    var m = planes[i];
                    Vec3d from = m.state.pos + m.Forward * 40, to = Specials.WellLanding(m, plans[i]);
                    to.z = Math.Max(to.z, groundFt(to.x, to.y) + 300);   // it hangs clear of the ground
                    var wl = Well.Make(i, side[i], from, (to - from) * Specials.WellDragPerSec, time + StepSec);
                    bullets.Add(wl);
                    if (record) StartTrace(res, traceOf, wl, k);
                }
                // Time slow bombs: thrown at the nearest threat, in the step its plan's moment falls in (the last step at the latest)
                for (int i = 0; i < n; i++)
                {
                    if (!throwSlow[i] || k < steps && t + StepSec <= Math.Max(0, plans[i].slowAt) + 1e-9) continue;
                    throwSlow[i] = false;
                    if (Out(i)) continue;
                    var m = planes[i];
                    Vec3d from = m.state.pos + m.Forward * 30, to = Specials.SlowLanding(this, i);
                    to.z = Math.Max(to.z, groundFt(to.x, to.y) + 100);
                    var tb = TimeBubble.Make(i, side[i], from, to, time + StepSec);
                    bullets.Add(tb);
                    if (record) StartTrace(res, traceOf, tb, k);
                }
                // Snow clouds: let go round you, in the step its plan's moment falls in (the last step at the latest)
                for (int i = 0; i < n; i++)
                {
                    if (!letSnow[i] || k < steps && t + StepSec <= Math.Max(0, plans[i].snowAt) + 1e-9) continue;
                    letSnow[i] = false;
                    if (Out(i)) continue;
                    var m = planes[i];
                    Vec3d at = m.state.pos - m.Forward * Specials.SnowBehindFt;
                    var sc = SnowCloud.Make(i, side[i], at, m.state.vel * 0.3, time + StepSec);
                    bullets.Add(sc);
                    if (record) StartTrace(res, traceOf, sc, k);
                }
                // Jet streams: laid in the step its plan's moment falls in (the last step at the latest)
                for (int i = 0; i < n; i++)
                {
                    if (!layLane[i] || k < steps && t + StepSec <= Math.Max(0, plans[i].laneAt) + 1e-9) continue;
                    layLane[i] = false;
                    if (Out(i)) continue;
                    var ln = JetStream.Lay(i, side[i], planes[i], plans[i], time + StepSec);
                    bullets.Add(ln);
                    if (record) StartTrace(res, traceOf, ln, k);
                }
                // Portals: a pair opened in the step its plan's moment falls in (the last step at the latest)
                for (int i = 0; i < n; i++)
                {
                    if (!openPortal[i] || k < steps && t + StepSec <= Math.Max(0, plans[i].portalAt) + 1e-9) continue;
                    openPortal[i] = false;
                    if (Out(i)) continue;
                    Specials.PortalEnds(planes[i], plans[i], groundFt, out var pa, out var fa, out var pb, out var fb);
                    var po = Portal.Make(i, side[i], pa, fa, pb, fb, time + StepSec);
                    bullets.Add(po);
                    if (record) StartTrace(res, traceOf, po, k);
                }
                if (strike != null) for (int i = 0; i < n; i++) if (strike.OnPatrol(i)) strike.patrols[i].Advance(planes[i]);

                // Bombs: those already falling fall a step; then the player's bombardiers let go at their planned moment (the
                // last step at the latest) and the AI's as their sights come on, from where they are at the end of this step
                if (strike != null)
                {
                    strike.StepBombs(this, k, record ? res : null);
                    for (int i = 0; i < n; i++)
                    {
                        if (!dropBombs[i] || k < steps && t + StepSec <= Math.Max(0, plans[i].bombAt) + 1e-9) continue;
                        dropBombs[i] = false;
                        if (!Out(i)) strike.Drop(this, i, time + StepSec);
                    }
                    strike.Bombardiers(this, plans, time + StepSec);
                }

                // Guns: a packet each packetSec of trigger while there is ammunition (or, with gunHeatLimit, while they aren't overheated).
                // Manual-turret bombers (Bomber Defense) fire strictly along the player's aimed gunnerAim up to turretRangeFt (really short range).
                for (int i = 0; i < n; i++)
                {
                    var cn = combat[i];
                    bool turret = cn.manualTurret;
                    bool want = turret ? plans[i].FiresGunner(t) : plans[i].Fires(t);
                    bool dry = gunHeatLimit ? time < gunLockUntil[i] : ammo[i] <= 0;
                    if (Out(i) || ramOn[i] || !want || dry) { fireClock[i] = 0; if (gunHeatLimit) CoolGuns(i); continue; }   // the blade's heat keeps the guns cold
                    firing[i] = true;
                    cloakUntil[i] = Math.Min(cloakUntil[i], time);   // the muzzle flash shows you
                    if (gunHeatLimit) HeatGuns(i, StepSec * clock[i]);
                    else ammo[i] = Math.Max(0, ammo[i] - StepSec * clock[i]);   // slowed, the guns fire slower too
                    fireClock[i] -= StepSec * clock[i];
                    while (fireClock[i] <= 0)
                    {
                        double late = -fireClock[i];   // how long ago in this step the packet was due: it has flown that long
                        fireClock[i] += cn.packetSec;
                        var b = turret ? FireTurret(i, plans[i].gunnerAim, late) : Fire(i, late);
                        bullets.Add(b);
                        if (record) StartTrace(res, traceOf, b, k);
                    }
                }
                for (int f = 0; f < flak.Length; f++) FireFlak(f, res, traceOf, k);

                // Missiles: one a turn for each plan that asks, the first moment a target is in the lock cone
                for (int i = 0; i < n; i++)
                {
                    if (!plans[i].missile || launched[i] || missiles[i] <= 0 || Out(i)) continue;
                    var m = planes[i];
                    Missile ms;
                    if (plans[i].missileManual && manualSeekers)
                    {
                        // fired by hand: at its moment, whatever is ahead; the seeker takes what it sees then (see Seeker)
                        if (k < steps && t + StepSec <= Math.Max(0, plans[i].missileAt) + 1e-9) continue;
                        ms = Missile.Make(i, side[i], -1, m.state.pos + m.Forward * 20 - m.Up * 4, m.state.vel + m.Forward * 60, time + StepSec);
                        var look = Seeker.Acquire(this, i, m.state.pos, m.Forward);
                        if (IrLocked(i)) { ms.target = irLockTarget[i]; ms.aimedAt = irLockTarget[i]; }   // locked: it goes for the lock
                        else if (look.took == Seeker.Took.Aircraft) { ms.target = look.index; ms.aimedAt = look.index; }
                        else if (look.took == Seeker.Took.Flare) ms.decoy = look.index;
                        else ms.lost = look.took == Seeker.Took.Sun ? MissileLoss.Sun : MissileLoss.Nothing;
                    }
                    else
                    {
                        int tgt = LockTarget(i, plans[i].missileTarget);
                        if (tgt < 0) continue;
                        if (manualSeekers)
                        {
                            // the AI's launch on its own judgment waits for its seeker's lock, as yours would
                            if (!IrLocked(i)) continue;
                            tgt = irLockTarget[i];
                        }
                        ms = Missile.Make(i, side[i], tgt, m.state.pos + m.Forward * 20 - m.Up * 4, m.state.vel + m.Forward * 60, time + StepSec);
                    }
                    bullets.Add(ms);
                    missiles[i]--; launched[i] = true;
                    cloakUntil[i] = Math.Min(cloakUntil[i], time);
                    if (record) StartTrace(res, traceOf, ms, k);
                }

                // Radar missiles: one a turn for each plan that asks, the first moment its radar is locked on someone in range
                for (int i = 0; i < n; i++)
                {
                    if (!plans[i].radarMissile || radarLaunched[i] || radarMissiles[i] <= 0 || Out(i) || !Locked(i)) continue;
                    int tgt = radarTrack[i];
                    Vec3d rr = planes[tgt].state.pos - planes[i].state.pos;
                    if (rr.Length < (dopplerRadar ? Radar.DuelMinShotFt : Radar.MinRangeFt)) continue;   // the duel: the radar missile's band starts where the heat-seeker's ends
                    if (dopplerRadar && rr.Length > Radar.ShotMaxFt(-Vec3d.Dot(planes[tgt].state.vel - planes[i].state.vel, rr * (1 / rr.Length)))) continue;   // out of the missile's reach
                    var m = planes[i];
                    var ms = Missile.MakeRadar(i, side[i], tgt, m.state.pos + m.Forward * 20 - m.Up * 5, m.state.vel + m.Forward * 50, time + StepSec);
                    if (dopplerRadar) ms.lifeSec = Radar.DuelMissileLifeSec;   // the duel's long shots
                    bullets.Add(ms);
                    radarMissiles[i]--; radarLaunched[i] = true;
                    cloakUntil[i] = Math.Min(cloakUntil[i], time);
                    if (record) StartTrace(res, traceOf, ms, k);
                }

                // HARMs: one a turn for each plan that asks, the first moment an enemy radar that is on is in its cone and range
                for (int i = 0; i < n; i++)
                {
                    if (!plans[i].harm || harmLaunched[i] || harms[i] <= 0 || Out(i)) continue;
                    int tgt = HarmTarget(i);
                    if (tgt < 0) continue;
                    var m = planes[i];
                    var hm = Missile.MakeRadar(i, side[i], tgt, m.state.pos + m.Forward * 20 - m.Up * 5, m.state.vel + m.Forward * 50, time + StepSec);
                    hm.arm = true;
                    hm.lifeSec = Radar.DuelMissileLifeSec;
                    bullets.Add(hm);
                    harms[i]--; harmLaunched[i] = true;
                    if (record) StartTrace(res, traceOf, hm, k);
                }

                // Flares: a seeker on someone closing inside FlareWarnFt makes them let go a pair, unless they hold them
                DropFlares(plans, res, traceOf, k);
                // Live flares: the ones a pilot popped by hand at moments in this step (the Cloud Duel)
                LiveFlares(plans, res, traceOf, k, t);
                DropChaff(plans, res, traceOf, k);

                // Rounds: gravity and drag, then a check against each other aircraft over the step
                bool anyWell = AnyWellOpen(), anyLane = AnyLaneOpen(), anyFlip = AnyFlipOpen(), anyPortal = AnyPortalOpen();
                anySlow = AnyBubbleUp();
                for (int bi = bullets.Count - 1; bi >= 0; bi--)
                {
                    var b = bullets[bi];
                    Vec3d p0b = b.pos;
                    Trace bt = null;
                    if (record) traceOf.TryGetValue(b, out bt);
                    if (b is TimeBubble tb)
                    {
                        tb.Step(StepSec);
                        if (tb.age > tb.lifeSec) tb.alive = false;
                        if (bt != null) bt.points.Add(b.pos);
                        if (!b.alive) bullets.RemoveAt(bi);
                        continue;
                    }
                    // inside a time slow bubble it lives only part of the step
                    double dt = anySlow ? StepSec * SlowClock(b.pos) : StepSec;
                    if (b is Tether) continue;   // the lines move with their planes (Grapple)
                    if (b is SnowCloud sn)
                    {
                        sn.Step(StepSec);
                        if (sn.age > sn.lifeSec) sn.alive = false;
                        if (bt != null) bt.points.Add(b.pos);
                        if (!b.alive) bullets.RemoveAt(bi);
                        continue;
                    }
                    if (b is Portal po)
                    {
                        po.Step(StepSec);
                        if (!po.Open) po.alive = false;
                        if (bt != null) bt.points.Add(b.pos);
                        if (!b.alive) bullets.RemoveAt(bi);
                        continue;
                    }
                    if (b is Well wl)
                    {
                        wl.Step(StepSec);
                        if (wl.age > wl.lifeSec) wl.alive = false;
                        if (bt != null) bt.points.Add(b.pos);
                        if (!b.alive) bullets.RemoveAt(bi);
                        continue;
                    }
                    if (b is Lane lnb)
                    {
                        lnb.Step(StepSec);
                        if (lnb.age > lnb.lifeSec) { lnb.alive = false; bullets.RemoveAt(bi); }
                        continue;
                    }
                    // the jet streams carry it along, whatever it is (a round, a missile, a mine, a flare or chaff)
                    if (anyLane) b.pos = b.pos + LaneWind(b.pos) * StepSec;
                    if (b is Flip fp)
                    {
                        fp.Step(StepSec);
                        if (fp.age > fp.lifeSec) fp.alive = false;
                        if (bt != null) bt.points.Add(b.pos);
                        if (!b.alive) bullets.RemoveAt(bi);
                        continue;
                    }
                    // the gravity flips: in one, it falls up (a balloon mine holds itself where it is)
                    if (anyFlip && !(b is Mine)) b.vel = b.vel + FlipLift(b.pos) * StepSec;
                    if (anyWell && !(b is Mine) && !(b is Flare) && !(b is Chaff))
                    {
                        // the gravity wells bend it: a missile hard, a round (light) harder still
                        Vec3d pull = WellPull(b.pos, b is Missile ? Specials.WellMissileG : Specials.WellRoundG);
                        b.vel = b.vel + pull * dt;
                        if (b is Missile cm && cm.Tracking && InWellCore(cm.pos)) cm.Lose(MissileLoss.Well);
                    }
                    if (b is Missile ms)
                    {
                        if (ms.decoy >= 0)
                        {
                            var fl = FlareById(ms.decoy);
                            ms.Step(fl != null ? fl.pos : default, fl != null ? fl.vel : default, fl != null, dt);
                        }
                        else
                        {
                            // a radar missile rides the shooter's radar: it goes dumb once that lets go of the target
                            if (ms.arm && ms.target >= 0)
                            {
                                // a HARM rides the target's own radar: dark long enough, and it has nothing to follow
                                ms.offSec = RadarEmitting(ms.target) ? 0 : ms.offSec + dt;
                                if (ms.offSec >= Radar.HarmMemorySec - 1e-9) ms.Lose(MissileLoss.Radar);
                            }
                            else if (ms.radar && ms.target >= 0 && !Illuminating(ms.owner, ms.target)) ms.Lose(MissileLoss.Radar);
                            bool ok = ms.target >= 0 && ms.target < n && !Out(ms.target);
                            // by hand, a heat-seeker sees only what no cloud hides: a cloud between it and the target, and it is lost
                            if (ok && manualSeekers && !ms.radar && CloudBetween(ms.pos, planes[ms.target].state.pos)) { ms.Lose(MissileLoss.Cloud); ok = false; }
                            ms.Step(ok ? planes[ms.target].state.pos : default, ok ? planes[ms.target].state.vel : default, ok, dt);
                        }
                    }
                    else if (b is Mine mn)
                    {
                        mn.Step(dt);
                        if (!mn.Armed)
                        {
                            if (bt != null) bt.points.Add(b.pos);
                            continue;
                        }
                    }
                    else if (b is Flare || b is Chaff)
                    {
                        // a flare: it falls away and slows, burns out, and hits nothing
                        double decay = Math.Exp(-b.dragPerSec * dt);
                        Vec3d vAir = b.vel;
                        b.vel = new Vec3d(vAir.x * decay, vAir.y * decay, vAir.z * decay - Atmosphere.GFtps2 * dt);
                        b.pos = b.pos + (vAir + b.vel) * (dt / 2);
                        b.age += dt;
                        if (anyPortal && b is Flare) WarpBullet(b, ref p0b);
                        if (b.age > b.lifeSec || b.pos.z < groundFt(b.pos.x, b.pos.y)) b.alive = false;
                        if (bt != null) bt.points.Add(b.pos);
                        if (!b.alive) bullets.RemoveAt(bi);
                        continue;
                    }
                    else
                    {
                        if (b.magnet) b.vel = b.vel + Magnet.Pull(this, b.pos, b.vel, b.side, out _) * dt;   // curves toward the nearest enemy it passes
                        double decay = Math.Exp(-b.dragPerSec * dt);
                        Vec3d vAir = b.vel;
                        b.vel = new Vec3d(vAir.x * decay, vAir.y * decay, vAir.z * decay - Atmosphere.GFtps2 * dt);
                        b.pos = b.pos + (vAir + b.vel) * (dt / 2);
                        b.age += dt;
                    }
                    if (anyPortal && !(b is Mine)) WarpBullet(b, ref p0b);   // rounds and missiles go through the portals too
                    if (b is FlakShell shell)
                    {
                        // a heavy flak shell hits nothing on its way: it bursts where its fuse runs out
                        if (shell.age >= shell.fuseSec) { FlakBurst(shell, res); shell.alive = false; if (bt != null) bt.burst = true; }
                        else if (shell.age > shell.lifeSec || shell.pos.z < groundFt(shell.pos.x, shell.pos.y)) shell.alive = false;
                        if (bt != null) bt.points.Add(b.pos);
                        if (!b.alive) bullets.RemoveAt(bi);
                        continue;
                    }
                    for (int target = 0; target < n && b.alive; target++)
                    {
                        if (side[target] == b.side || b.missed == target || crashed[target] || strike != null && strike.Held(target)) continue;
                        Vec3d r0 = p0b - before[target], r1 = b.pos - planes[target].state.pos;
                        double reach = b.hitRadiusFt + combat[target].sizeFt;
                        if (bt != null)
                        {
                            // the closest pass so far, against whichever target it comes nearest to hitting (for the preview's near-miss colour)
                            double d = Closest(r0, r1);
                            if (bt.closestTarget < 0 || d / Math.Max(1e-6, reach) < bt.closestFt / Math.Max(1e-6, bt.reachFt))
                            { bt.closestFt = d; bt.reachFt = reach; bt.closestTarget = target; }
                        }
                        if (Passes(r0, r1, reach) && Mirrored(target) && !(b is Missile) && !(b is Mine))
                        {
                            Ricochet(b, target, res, r0, r1, reach);
                            if (bt != null && bt.bounceAt < 0) { bt.bounceAt = bt.points.Count; bt.bouncer = target; }
                            break;   // it is the shield's now: it flies on from the bubble next step
                        }
                        if (Passes(r0, r1, reach))
                        {
                            Hit(b, target, res, r0, r1, reach);
                            b.alive = false;
                            if (bt != null) bt.hit = true;
                        }
                    }
                    if (b.age > b.lifeSec || b.pos.z < groundFt(b.pos.x, b.pos.y)) b.alive = false;
                    else if (b.alive && obstacleHit != null && obstacleHit(p0b, b.pos)) b.alive = false;
                    if (bt != null) bt.points.Add(b.pos);
                    if (!b.alive) bullets.RemoveAt(bi);
                }

                // Mid-air collision: both go down, unless one has the heat blade lit and the other is an enemy without: that
                // one is cut in half and the blade flies on (and the blade reaches farther)
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        if (crashed[i] || crashed[j] || strike != null && (strike.Held(i) || strike.Held(j))) continue;
                        bool foes = side[i] != side[j];
                        // two of one flight both flying their slots in close order don't run into each other: the station
                        // keeper can't see the leader's turn coming, and a wingman sliding a wingspan wide in a turn is no crash
                        if (!foes && keeping[i] && keeping[j] && flightOf[i] == flightOf[j] && flightOf[i] >= 0) continue;
                        bool bi = foes && ramOn[i] && !down[i], bj = foes && ramOn[j] && !down[j];
                        double blade = bi && sonic[i] || bj && sonic[j] ? Specials.BoomBladeReachFt : Specials.BladeReachFt;   // white hot past the barrier
                        double reach = (bi || bj ? blade : CollisionFt) + combat[i].sizeFt + combat[j].sizeFt;
                        if (!Passes(before[i] - before[j], planes[i].state.pos - planes[j].state.pos, reach)) continue;
                        if (bi && !bj) Slice(i, j, res);
                        else if (bj && !bi) Slice(j, i, res);
                        else down[i] = down[j] = true;
                    }

                // The heat blade's sonic boom (after the cut, so the shock never pushes a plane out of the blade's way): built
                // by flying straight, then the shock cone scatters the enemies level with and behind the booming plane
                SonicBoom(k, velBefore, ramHeat, sonic, shoved, res);
                if (manualSeekers) TrackIrLocks();

                time += StepSec;
                strike?.Step(this);
                if (record) for (int i = 0; i < n; i++) { res.frames[i][k] = Frame(i, firing[i], ramHeat[i], sonic[i]); res.frames[i][k].blink = blinked[i]; res.frames[i][k].warped = warped[i]; }
                onStep?.Invoke(this, k);
            }
            for (int i = 0; i < n; i++) ramOn[i] = false;   // the blade cools as the turn ends
            if (weaponSets)   // a change of set is done as the turn ends
                for (int i = 0; i < n; i++)
                    if (switching[i]) { weaponSet[i] = (WeaponSet)(plans[i].switchTo - 1); switching[i] = false; radarOn[i] = !plans[i].radarOff && RadarSetLive(i); }
            turn++;
            return res;
        }

        /// <summary>
        /// Aircraft i blinks (see Specials), at t seconds into a turn flown on plan p: a copy flies the plan on ahead until it
        /// has gone BlinkFt (stopping short of the ground, BlinkFloorFt over it, or an obstacle), and the aircraft takes its
        /// place, speed and attitude. The other side's rounds and missiles in the air near it can no longer hit it (a missile on it
        /// loses it), and enemy radars tracking it start over. Returns the hop.
        /// </summary>
        public Vec3d Blink(int i, TurnPlan p, double t)
        {
            var m = planes[i];
            var ghost = m.Clone();
            var land = m.state;
            double flown = 0, tt = t;
            for (int s = 0; s < 600 && flown < Specials.BlinkFt; s++)
            {
                Vec3d a = ghost.state.pos;
                ghost.Step(p.ControlsFor(ghost, tt), StepSec);
                tt += StepSec;
                Vec3d b = ghost.state.pos;
                if (b.z <= groundFt(b.x, b.y) + Specials.BlinkFloorFt || obstacleHit != null && obstacleHit(a, b)) break;
                flown += (b - a).Length;
                land = ghost.state;
            }
            Vec3d from = m.state.pos, hop = land.pos - from;
            if (hop.Length < 1) return Vec3d.Zero;
            m.state = land;
            foreach (var bl in bullets)
            {
                // every round and missile of theirs in the air near it is now flying at empty sky: it can't hit this one
                if (bl.side == side[i] || bl is Mine || bl is Well || bl is Flare || bl is Chaff || (bl.pos - from).Length > Specials.BlinkShakeFt) continue;
                bl.missed = i;
                if (bl is Missile ms && ms.target == i) ms.Lose(MissileLoss.Blink);
            }
            for (int j = 0; j < Count; j++)
                if (radarTrack[j] == i && side[j] != side[i]) trackSec[j] = 0;
            return hop;
        }

        /// <summary>Any jet stream blowing now.</summary>
        bool AnyLaneOpen()
        {
            foreach (var b in bullets) if (b is Lane l && l.Strength > 0) return true;
            return false;
        }

        /// <summary>The wind of every jet stream blowing now at p, ft/s (see JetStream).</summary>
        public Vec3d LaneWind(Vec3d p)
        {
            Vec3d w = Vec3d.Zero;
            foreach (var b in bullets) if (b is Lane l) w = w + l.Wind(p);
            return w;
        }

        /// <summary>One step of the jet streams on every plane still flying: carried along with the wind, airspeed unchanged.</summary>
        void BlowPlanes()
        {
            if (!AnyLaneOpen()) return;
            for (int i = 0; i < Count; i++)
            {
                if (crashed[i] || strike != null && strike.Held(i)) continue;
                Vec3d w = LaneWind(planes[i].state.pos);
                if (w.Length < 1e-9) continue;
                var m = planes[i];
                m.state.pos = m.state.pos + w * StepSec;
                if (m.AltFt <= groundFt(m.state.pos.x, m.state.pos.y)) { crashed[i] = true; down[i] = true; }   // blown into the ground
            }
        }

        /// <summary>Any portal pair open now.</summary>
        bool AnyPortalOpen()
        {
            foreach (var b in bullets) if (b is Portal p && p.Open) return true;
            return false;
        }

        /// <summary>
        /// A plane that flew through a portal ring this step comes out of its twin: its place, path, lift line and nose turned
        /// to the other ring, and its plan's aim with them (so it flies on as it meant to, seen from the ring). before[i] moves
        /// with it, so the collision check this step looks at where it is now.
        /// </summary>
        void WarpPlanes(Vec3d[] before, TurnPlan[] plans, bool[] warped)
        {
            if (!AnyPortalOpen()) return;
            for (int i = 0; i < Count; i++)
            {
                if (crashed[i] || strike != null && strike.Held(i)) continue;
                var m = planes[i];
                foreach (var b in bullets)
                {
                    if (!(b is Portal po) || !po.Crosses(before[i], m.state.pos, out bool fromA)) continue;
                    var st = m.state;
                    st.pos = po.MapPoint(st.pos, fromA);
                    st.vel = po.MapDir(st.vel, fromA);
                    st.up = po.MapDir(st.up, fromA).Normalized;
                    m.state = st;
                    if (m.nose.Length > 0.5) m.nose = po.MapDir(m.nose, fromA).Normalized;
                    before[i] = po.MapPoint(before[i], fromA);
                    if (plans[i].aim.Length > 0.5) plans[i].aim = po.MapDir(plans[i].aim, fromA).Normalized;
                    warped[i] = true;
                    break;
                }
            }
        }

        /// <summary>A round, missile or flare that crossed a portal ring this step comes out of its twin (p0 with it, for the hit check).</summary>
        void WarpBullet(Bullet b, ref Vec3d p0)
        {
            foreach (var x in bullets)
            {
                if (!(x is Portal po) || !po.Crosses(p0, b.pos, out bool fromA)) continue;
                b.pos = po.MapPoint(b.pos, fromA);
                b.vel = po.MapDir(b.vel, fromA);
                p0 = po.MapPoint(p0, fromA);
                return;
            }
        }

        /// <summary>Any gravity well open now.</summary>
        bool AnyWellOpen()
        {
            foreach (var b in bullets) if (b is Well w && w.Open) return true;
            return false;
        }

        /// <summary>The pull of every open gravity well on something at p, ft/s², for a strongest pull of peakG (see Specials).</summary>
        public Vec3d WellPull(Vec3d p, double peakG)
        {
            Vec3d a = Vec3d.Zero;
            foreach (var b in bullets) if (b is Well w && w.Open) a = a + w.Pull(p, peakG);
            return a;
        }

        /// <summary>Inside an open gravity well's capture: a missile there loses its target.</summary>
        bool InWellCore(Vec3d p)
        {
            foreach (var b in bullets) if (b is Well w && w.Strength > 0.5 && (w.pos - p).Length < Specials.WellCaptureFt) return true;
            return false;
        }

        /// <summary>One step of the snow clouds' icing on every plane still flying: rime by how thick the cloud is where it flies.</summary>
        void IcePlanes()
        {
            bool any = false;
            foreach (var b in bullets) if (b is SnowCloud) { any = true; break; }
            if (!any) return;
            for (int i = 0; i < Count; i++)
            {
                if (down[i] || crashed[i] || strike != null && strike.Held(i)) continue;
                Vec3d p = planes[i].state.pos;
                double d = 0;
                foreach (var b in bullets) if (b is SnowCloud sc) d = Math.Max(d, sc.Density(p));
                if (d > 0) planes[i].systems.Ice(d * Specials.RimePerSec * StepSec);
            }
        }

        /// <summary>The thickest snow cloud at p now, 0 to 1 (0 outside them all).</summary>
        public double SnowAt(Vec3d p)
        {
            double d = 0;
            foreach (var b in bullets) if (b is SnowCloud sc) d = Math.Max(d, sc.Density(p));
            return d;
        }

        /// <summary>One step of the gravity wells' pull on every plane still flying (clock: each one's share of the step, see SlowClock).</summary>
        void PullPlanes(double[] clock)
        {
            if (!AnyWellOpen()) return;
            for (int i = 0; i < Count; i++)
            {
                if (down[i] || crashed[i] || strike != null && strike.Held(i)) continue;
                Vec3d a = WellPull(planes[i].state.pos, Specials.WellPlaneG);
                if (a.Length > 1e-9) planes[i].Push(a, StepSec * clock[i]);
            }
        }

        /// <summary>
        /// One step of the sonic boom (see Specials) for every plane with the blade lit: flying straight it is pushed on and
        /// builds toward the barrier (a jet past BoomMach breaks it at once); once broken, its shock cone shoves each enemy
        /// beside or behind it within reach off course, once a turn.
        /// </summary>
        void SonicBoom(int k, Vec3d[] velBefore, double[] ramHeat, bool[] sonic, bool[,] shoved, TurnResult res)
        {
            int n = Count;
            for (int i = 0; i < n; i++)
            {
                if (!ramOn[i] || Out(i) || sonic[i]) continue;
                var m = planes[i];
                double turnDegPerSec = Envelope.Angle(velBefore[i], m.state.vel) * 180 / Math.PI / StepSec;
                if (m.Mach >= Specials.BoomMach) ramHeat[i] = 1;
                else if (turnDegPerSec < Specials.BoomStraightDegPerSec)
                {
                    m.Push(m.Forward * (Specials.BoomPushG * Atmosphere.GFtps2), StepSec);
                    ramHeat[i] = Math.Min(1, ramHeat[i] + StepSec / Specials.BoomChargeSec);
                }
                if (ramHeat[i] < 1 - 1e-9) continue;
                ramHeat[i] = 1; sonic[i] = true;
                res.booms.Add(new BoomEvent { owner = i, frame = k, pos = m.state.pos, dir = m.Forward });
            }
            for (int i = 0; i < n; i++)
            {
                if (!sonic[i] || !ramOn[i] || Out(i)) continue;
                var mi = planes[i];
                for (int j = 0; j < n; j++)
                {
                    if (j == i || shoved[i, j] || side[j] == side[i] || Out(j)) continue;
                    Vec3d dv = Specials.BoomShove(planes[j].state.pos - mi.state.pos, mi.Forward);
                    if (dv.Length < 1e-6) continue;
                    shoved[i, j] = true;
                    planes[j].Push(dv * (1 / StepSec), StepSec);
                    res.shoves.Add(new BoomShoveEvent { owner = i, target = j, frame = k, pos = planes[j].state.pos, dv = dv });
                }
            }
        }

        /// <summary>Any time slow bubble burst and up now.</summary>
        public bool AnyBubbleUp()
        {
            foreach (var b in bullets) if (b is TimeBubble tb && tb.Strength > 0) return true;
            return false;
        }

        /// <summary>
        /// The share of the clock anything at p runs at (see Specials): the slowest of the time slow bubbles it is in (either
        /// side's: they slow everyone), 1 in none.
        /// </summary>
        public double SlowClock(Vec3d p)
        {
            double c = 1;
            foreach (var b in bullets) if (b is TimeBubble tb) c = Math.Min(c, tb.Clock(p));
            return c;
        }

        /// <summary>
        /// A round strikes aircraft target's ricochet shield (see Specials): it bounces off the bubble where it struck, mirrored
        /// about it, and is the shield's from now on (its side, its owner, for the kill), with MirrorDamage of its punch.
        /// </summary>
        void Ricochet(Bullet b, int target, TurnResult res, Vec3d r0, Vec3d r1, double reach)
        {
            var m = planes[target];
            Vec3d d = r1 - r0;
            double dd = Vec3d.Dot(d, d);
            double s = dd > 1e-12 ? Math.Max(0, Math.Min(1, -Vec3d.Dot(r0, d) / dd)) : 0;
            Vec3d c = r0 + d * s;
            Vec3d entry = dd > 1e-12 ? c - d * (Math.Sqrt(Math.Max(0, reach * reach - Vec3d.Dot(c, c)) / dd)) : r1;
            Vec3d rel = Specials.Bounce(entry, b.vel - m.state.vel, out var normal);
            int shooter = b.owner;
            b.pos = m.state.pos + normal * (reach + 1);
            b.vel = m.state.vel + rel;
            b.owner = target; b.side = side[target];
            b.damage *= Specials.MirrorDamage;
            res.ricochets.Add(new HitEvent { time = time + StepSec, shooter = shooter, target = target, pos = b.pos, fireTime = b.fireTime, local = normal, system = -1 });
        }

        /// <summary>Aircraft i's grapple line out now, or null.</summary>
        public Tether LineOf(int i)
        {
            foreach (var b in bullets) if (b is Tether t && t.owner == i && t.alive) return t;
            return null;
        }

        /// <summary>The line holding aircraft i, either end (its own first), or null.</summary>
        public Tether LineOn(int i)
        {
            Tether on = null;
            foreach (var b in bullets) if (b is Tether t && t.alive) { if (t.owner == i) return t; if (t.target == i) on = t; }
            return on;
        }

        /// <summary>
        /// Who aircraft i's grapple can hook now: the wanted one if in reach, else the enemy nearest its nose inside
        /// GrappleConeDeg and GrappleReachFt (not one it can't see: stealthy, or in cloud); -1 none.
        /// </summary>
        public int GrappleTarget(int i, int wanted = -1)
        {
            var m = planes[i];
            double cos = Math.Cos(Specials.GrappleConeDeg * Math.PI / 180);
            int best = -1; double bestCos = cos;
            for (int j = 0; j < Count; j++)
            {
                if (side[j] == side[i] || Out(j) || !SeesByEye(i, j)) continue;
                Vec3d r = planes[j].state.pos - m.state.pos;
                double range = r.Length;
                if (range > Specials.GrappleReachFt || range < 1) continue;
                double c = Vec3d.Dot(r * (1 / range), m.Forward);
                if (c < cos) continue;
                if (j == wanted) return j;
                if (c > bestCos) { bestCos = c; best = j; }
            }
            return best;
        }

        /// <summary>
        /// One step of the grapples: a hook planned for now catches the first enemy in reach (from its moment on, through the
        /// rest of the turn), a cut planned for now lets its line go, then every line pulls (Tether.Step). A line that snaps
        /// yanks both ends (Yank); one whose time is up, or with an end down, just goes.
        /// </summary>
        void Grapple(TurnPlan[] plans, bool[] hookArmed, bool[] cutArmed, double t, TurnResult res, Dictionary<Bullet, Trace> traceOf, int k)
        {
            int n = Count;
            for (int i = 0; i < n; i++)
            {
                if (!hookArmed[i] && !cutArmed[i]) continue;
                if (t + StepSec <= Math.Max(0, plans[i].grappleAt) + 1e-9) continue;
                if (Out(i)) { hookArmed[i] = cutArmed[i] = false; continue; }
                if (cutArmed[i])
                {
                    cutArmed[i] = false;
                    var line = LineOf(i);
                    if (line != null)
                    {
                        line.alive = false;
                        if (traceOf != null && traceOf.TryGetValue(line, out var tr0) && tr0 is TetherTrace tc) tc.cut = true;
                    }
                    continue;
                }
                int j = GrappleTarget(i, plans[i].missileTarget);
                if (j < 0 || grapples[i] <= 0) continue;   // nobody in reach yet: it keeps looking to the turn's end
                hookArmed[i] = false;
                grapples[i]--;
                var m = planes[i];
                var tl = Tether.Make(i, side[i], j, m.state.pos, (planes[j].state.pos - m.state.pos).Length, time + StepSec);
                bullets.Add(tl);
                if (traceOf != null) StartTrace(res, traceOf, tl, k);
            }
            for (int bi = bullets.Count - 1; bi >= 0; bi--)
            {
                if (!(bullets[bi] is Tether tl)) continue;
                TetherTrace tt = null;
                if (traceOf != null && traceOf.TryGetValue(tl, out var tr)) tt = tr as TetherTrace;
                int a = tl.owner, b = tl.target;
                bool holds = tl.alive && a >= 0 && a < n && b >= 0 && b < n && !Out(a) && !Out(b) && tl.age < tl.lifeSec;
                if (holds)
                {
                    bool fresh = tt != null && tt.startFrame == k;   // hooked this very step: its first point is already down
                    if (tl.Step(planes[a], planes[b], StepSec, out Vec3d ja, out Vec3d jb))
                    {
                        Yank(a, b, ja, res);
                        Yank(b, a, jb, res);
                        if (tt != null) { tt.snapFrame = k; tt.jolt0 = ja.Length; tt.jolt1 = jb.Length; }
                        holds = false;
                    }
                    if (tt != null)
                    {
                        if (fresh) { tt.points[0] = planes[a].state.pos; tt.tensionG[0] = (float)tl.tensionG; }
                        else { tt.points.Add(planes[a].state.pos); tt.tensionG.Add((float)tl.tensionG); }
                    }
                }
                if (!holds) bullets.RemoveAt(bi);
            }
        }

        /// <summary>
        /// A grapple's line snapping yanks aircraft i (the other end is by): its speed changes by dv at once, its pilot takes
        /// the jolt as G-seconds (it can knock him cold) and every system wears with it (recorded as a hit, from no one).
        /// </summary>
        void Yank(int i, int by, Vec3d dv, TurnResult res)
        {
            var m = planes[i];
            double jolt = dv.Length;
            m.Jolt(dv, Specials.GrappleStressPerG * jolt / Atmosphere.GFtps2);
            var e = new HitEvent
            {
                time = time + StepSec, shooter = Tether.Nobody, target = i, pos = m.state.pos, fireTime = time, damage = 0,
                local = Vec3d.Zero, system = -1, wear = Math.Min(0.9, Specials.GrappleWearPerFps * jolt),
            };
            if (!down[i] && !m.systems.spared)
            {
                for (int s = 0; s < Systems.Count; s++) m.systems.Wear((SystemId)s, e.wear);
                if (m.systems.Lost) { GoDown(i); e.downed = true; }
            }
            res.hits.Add(e);
        }

        /// <summary>Any gravity flip open now.</summary>
        bool AnyFlipOpen()
        {
            foreach (var b in bullets) if (b is Flip f && f.Open) return true;
            return false;
        }

        /// <summary>The push up of every open gravity flip on something at p, ft/s² (who: the plane there, spared its own; -1 a round).</summary>
        public Vec3d FlipLift(Vec3d p, int who = -1)
        {
            Vec3d a = Vec3d.Zero;
            foreach (var b in bullets) if (b is Flip f && f.Open) a = a + f.Lift(p, who);
            return a;
        }

        /// <summary>In someone else's gravity flip now: aircraft i falls up here.</summary>
        public bool Flipped(int i)
        {
            if (i < 0 || i >= Count || crashed[i]) return false;
            foreach (var b in bullets) if (b is Flip f && f.Open && f.owner != i && f.Holds(planes[i].state.pos)) return true;
            return false;
        }

        /// <summary>One step of the gravity flips' push on every plane in one, the wrecks falling too (not the one that set it off).</summary>
        void FlipPlanes()
        {
            if (!AnyFlipOpen()) return;
            for (int i = 0; i < Count; i++)
            {
                if (crashed[i] || strike != null && strike.Held(i)) continue;
                Vec3d a = FlipLift(planes[i].state.pos, i);
                if (a.Length > 1e-9) planes[i].Push(a, StepSec);
            }
        }

        /// <summary>The heat blade on aircraft a cuts aircraft b in half: down at once, recorded as a hit for the flash and the tally.</summary>
        void Slice(int a, int b, TurnResult res)
        {
            if (down[b]) return;
            var mb = planes[b];
            res.hits.Add(new HitEvent
            {
                time = time + StepSec, shooter = a, target = b, pos = mb.state.pos, fireTime = time, damage = 1,
                local = Vec3d.Zero, system = (int)SystemId.Wings, wear = 1, downed = true,
            });
            mb.systems.wings = 1;   // cut in half: even a spared one (it is not a hit the guns could hold back)
            down[b] = true;
        }

        AircraftFrame Frame(int i, bool firing, double heat = 0, bool sonic = false)
        {
            var m = planes[i];
            return new AircraftFrame
            {
                radarOn = i < radarOn.Length && radarOn[i] && combat[i].radarRangeFt > 0 && !Out(i), radarTrack = i < radarTrack.Length ? radarTrack[i] : -1,
                radarLocked = Locked(i), radarBeam = i < radarBeamSec.Length ? radarBeamSec[i] : 0,
                irStatus = i < irStatus.Length ? irStatus[i] : Seeker.Status.None, irSeen = i < irSeen.Length ? irSeen[i] : -1,
                irLockTarget = i < irLockTarget.Length ? irLockTarget[i] : -1, irLockSec = i < irLockSec.Length ? irLockSec[i] : 0,
                irRangeFt = i < irRangeFt.Length ? irRangeFt[i] : 0, irReachFt = i < irReachFt.Length ? irReachFt[i] : 0, irLight = IrLight(i),
                time = time, pos = m.state.pos, vel = m.state.vel, up = m.state.up,
                alphaDeg = m.AlphaDeg, g = m.g, throttle = m.throttle, eng1 = m.eng1, eng2 = m.eng2, eng3 = m.eng3, eng4 = m.eng4,
                firing = firing, stalled = m.stalled, departed = m.Departed, down = down[i],
                rocket = m.RocketBurning, brake = m.brakeOut, wep = m.wepOn, ram = ramOn[i] && !down[i], cloaked = Cloaked(i), mirror = Mirrored(i), nose = m.Forward,
                ramHeat = ramOn[i] && !down[i] ? heat : 0, sonic = ramOn[i] && !down[i] && sonic,
                greyOut = down[i] ? 0 : m.GreyOut, tugG = m.TugG, rime = m.systems.rime, bailed = m.systems.bailed, bailAt = m.systems.bailAt, bailPos = m.systems.bailPos, bailVel = m.systems.bailVel,
            };
        }

        static void StartTrace(TurnResult res, Dictionary<Bullet, Trace> traceOf, Bullet b, int frame)
        {
            if (b is Tether tl)
            {
                var tt = new TetherTrace { owner = tl.owner, target = tl.target, startFrame = frame, tether = true, age0 = tl.age, hookedNow = frame > 0 };
                tt.points.Add(tl.pos); tt.tensionG.Add((float)tl.tensionG);
                traceOf[b] = tt;
                res.tethers.Add(tt);
                return;
            }
            if (b is Lane ln)
            {
                res.lanes.Add(new LaneTrace { owner = b.owner, startFrame = frame, age0 = b.age, start = ln.pos, dir = ln.dir, back = ln.back });
                return;
            }
            var tr = new Trace { owner = b.owner, startFrame = frame, missile = b is Missile, radar = b is Missile rm && rm.radar, arm = b is Missile am && am.arm, chaff = b is Chaff, mine = b is Mine, well = b is Well, magnet = b.magnet, bubble = b is TimeBubble, snow = b is SnowCloud, flip = b is Flip, shell = b is FlakShell, age0 = b.age };
            if (b is Portal po) { tr.portal = true; tr.portalB = po.posB; tr.portalFaceA = po.faceA; tr.portalFaceB = po.faceB; }
            // room for a point each frame it can still live in this turn, so the list isn't regrown (and copied) as it goes
            int room = res.steps - frame + 1;
            if (b.lifeSec > 0) room = (int)Math.Min(room, (b.lifeSec - b.age) / StepSec + 3);
            tr.points.Capacity = Math.Max(4, room);
            tr.points.Add(b.pos);
            traceOf[b] = tr;
            if (b is Flare) res.flares.Add(tr); else if (b is Chaff) res.chaff.Add(tr); else if (b is Mine) res.mines.Add(tr); else if (b is Well) res.wells.Add(tr); else if (b is TimeBubble) res.bubbles.Add(tr); else if (b is SnowCloud) res.snow.Add(tr); else if (b is Flip) res.flips.Add(tr); else if (b is Portal) res.portals.Add(tr); else res.traces.Add(tr);
        }

        /// <summary>Aircraft i's radar can see aircraft j: an enemy still flying, not stealthy, inside its cone and out to range (times rangeFactor).</summary>
        public bool InRadarCone(int i, int j, double rangeFactor = 1)
        {
            if (i < 0 || j < 0 || i >= Count || j >= Count || side[i] == side[j] || Out(i) || Out(j) || Cloaked(j)) return false;
            double reach = combat[i].radarRangeFt * rangeFactor;
            if (reach <= 0) return false;
            Vec3d r = planes[j].state.pos - planes[i].state.pos;
            double range = r.Length;
            if (range > reach || range < 1) return false;
            return Vec3d.Dot(r * (1 / range), planes[i].Forward) >= Math.Cos(Radar.ConeDeg * Math.PI / 180);
        }

        /// <summary>The Doppler notch: aircraft j flying square across the line from aircraft i's radar (Radar.Beaming).</summary>
        public bool BeamingFrom(int i, int j) => Radar.Beaming(planes[j].state.vel, planes[j].state.pos - planes[i].state.pos);

        /// <summary>Aircraft j within deg of aircraft i's nose.</summary>
        public bool InRadarConeDeg(int i, int j, double deg)
        {
            Vec3d r = planes[j].state.pos - planes[i].state.pos;
            double range = r.Length;
            return range >= 1 && Vec3d.Dot(r * (1 / range), planes[i].Forward) >= Math.Cos(deg * Math.PI / 180);
        }

        /// <summary>Aircraft j's radar is on and sending: it has one, it's switched on, and j still flies.</summary>
        public bool RadarEmitting(int j) => j >= 0 && j < Count && combat[j].radarRangeFt > 0 && radarOn[j] && !Out(j);

        /// <summary>The enemy radar a HARM from aircraft i would go for now: on, inside Radar.HarmConeDeg and its range, nearest the nose; -1 none.</summary>
        public int HarmTarget(int i)
        {
            int pick = -1; double best = -2;
            for (int j = 0; j < Count; j++)
            {
                if (j == i || side[j] == side[i] || !RadarEmitting(j)) continue;
                Vec3d r = planes[j].state.pos - planes[i].state.pos;
                double range = r.Length;
                if (range < Radar.MinRangeFt || range > Radar.HarmRangeFt) continue;
                double c = Vec3d.Dot(r * (1 / range), planes[i].Forward);
                if (c >= Math.Cos(Radar.HarmConeDeg * Math.PI / 180) && c > best) { best = c; pick = j; }
            }
            return pick;
        }

        /// <summary>Aircraft i's radar is locked: it has tracked the same target for a whole turn (Radar.LockSec).</summary>
        public bool Locked(int i) => i >= 0 && i < Count && radarTrack[i] >= 0 && trackSec[i] >= Radar.LockSec - 1e-9;

        /// <summary>
        /// The radar that fired a missile still lights its target, so the missile can guide: it still tracks that target in its
        /// cone. A shooter left out of a smaller battle (the AI's quick tries, owner &lt; 0) is taken to hold it.
        /// </summary>
        public bool Illuminating(int owner, int target)
        {
            if (owner < 0 || owner >= Count) return true;
            return radarTrack[owner] == target && InRadarCone(owner, target, Radar.HoldRangeFactor);
        }

        /// <summary>
        /// Each step, every radar picks who it tracks (see Radar): the one asked for if it is in the cone, else the one it
        /// was tracking if it still is, else the one nearest the nose. The same one again adds to the time tracked; anyone
        /// else starts it over.
        /// </summary>
        void TrackRadars(TurnPlan[] plans)
        {
            for (int i = 0; i < Count; i++)
            {
                if (combat[i].radarRangeFt <= 0 || Out(i) || Jammed(i) || !radarOn[i]) { radarTrack[i] = -1; trackSec[i] = 0; radarBeamSec[i] = 0; continue; }   // jammed or switched off: no track, no lock, its radar missiles go dumb
                int want = plans[i].radarTarget, cur = radarTrack[i], pick = -1;
                // the Doppler radar: the one it tracks may beam it for NotchHoldSec before it fades; a new one beaming isn't seen at all
                if (dopplerRadar && cur >= 0)
                {
                    radarBeamSec[i] = BeamingFrom(i, cur) ? radarBeamSec[i] + StepSec : 0;
                    if (radarBeamSec[i] >= Radar.NotchHoldSec - 1e-9) { radarTrack[i] = -1; trackSec[i] = 0; radarBeamSec[i] = 0; continue; }   // notched: lost
                }
                // a radar missile in the air keeps the radar on its target (switching would drop it)
                foreach (var b in bullets) if (b is Missile ms && ms.radar && ms.owner == i && ms.target >= 0 && ms.target == cur) { want = cur; break; }
                if (InRadarCone(i, want, Radar.HoldRangeFactor) && (want == cur || InRadarCone(i, want))) pick = want;
                else if (InRadarCone(i, cur, Radar.HoldRangeFactor)) pick = cur;
                else
                {
                    double best = -2;
                    for (int j = 0; j < Count; j++)
                    {
                        if (!InRadarCone(i, j) || dopplerRadar && BeamingFrom(i, j)) continue;
                        Vec3d r = (planes[j].state.pos - planes[i].state.pos).Normalized;
                        double c = Vec3d.Dot(r, planes[i].Forward);
                        if (c > best) { best = c; pick = j; }
                    }
                }
                if (dopplerRadar && pick >= 0 && pick != cur && BeamingFrom(i, pick)) pick = -1;   // a new one beaming: not seen
                bool lockCone = !dopplerRadar || pick < 0 || InRadarConeDeg(i, pick, Radar.LockConeDeg);
                if (pick != cur) { radarTrack[i] = pick; trackSec[i] = pick >= 0 && lockCone ? StepSec : 0; radarBeamSec[i] = 0; }
                else if (pick >= 0) { if (lockCone) trackSec[i] += StepSec; }   // the duel's lock builds only near the nose
                else trackSec[i] = 0;
            }
        }

        /// <summary>
        /// Each step: for every radar missile still on its target and closing inside Radar.ChaffWarnFt, the target lets go a
        /// bundle of chaff (if it has any and isn't holding its countermeasures), up to ChaffPerMissile, ChaffGapSec apart.
        /// Each has one chance to break the missile: Radar.ChaffBreak, far better while the target is in the notch.
        /// </summary>
        void DropChaff(TurnPlan[] plans, TurnResult res, Dictionary<Bullet, Trace> traceOf, int k)
        {
            for (int bi = 0; bi < bullets.Count; bi++)
            {
                if (!(bullets[bi] is Missile ms) || !ms.radar || ms.arm || ms.target < 0 || ms.target >= Count) continue;
                int i = ms.target;
                if (Out(i) || plans[i].holdFlares || plans[i].liveFlares || chaff[i] <= 0) continue;
                if (ms.chaffDrawn >= Radar.ChaffPerMissile || time + 1e-9 < ms.nextChaffAt) continue;
                if ((planes[i].state.pos - ms.pos).Length > Radar.ChaffWarnFt) continue;
                var m = planes[i];
                var c = Chaff.Make(i, side[i], m.state.pos - m.Forward * 15 + m.Up * 2, m.state.vel * 0.6 + m.Up * 20, time + StepSec);
                bullets.Add(c);
                chaff[i]--;
                ms.chaffDrawn++;
                ms.nextChaffAt = time + Radar.ChaffGapSec;
                if (traceOf != null) StartTrace(res, traceOf, c, k);
                bool notching = Radar.Beaming(m.state.vel, m.state.pos - ms.pos);
                if (rng.Next() < Radar.ChaffBreak(notching)) ms.Lose(MissileLoss.Chaff);
            }
        }

        /// <summary>
        /// Each step: every flare a pilot popped by hand (TurnPlan.flareTimes) whose moment falls in this step goes out behind
        /// the plane, as an automatic one does, and has one chance on every heat-seeker tracking that plane: the usual lure
        /// (Heat.ColourLure, against how hot the plane looks to it) scaled by how close the missile is to arriving
        /// (Heat.LiveFlareChance). Popped early, the seeker sees the flare fall away and keeps on the plane.
        /// </summary>
        void LiveFlares(TurnPlan[] plans, TurnResult res, Dictionary<Bullet, Trace> traceOf, int k, double t)
        {
            for (int i = 0; i < Count; i++)
            {
                var times = plans[i].flareTimes;
                if (!plans[i].liveFlares || times == null || Out(i)) continue;
                foreach (double at in times)
                {
                    if (at < t - 1e-9 || at >= t + StepSec - 1e-9) continue;   // not in this step
                    // the one key pops what the missiles on you call for: chaff at a radar missile, a flare at a heat-seeker (or at nothing)
                    bool irOn = false, radarOnMe = false;
                    foreach (var b in bullets)
                        if (b is Missile q && q.target == i) { if (q.radar) radarOnMe |= !q.arm; else irOn = true; }
                    bool popFlare = (irOn || !radarOnMe) && flares[i] > 0, popChaff = radarOnMe && chaff[i] > 0;
                    if (!popFlare && !popChaff) { if (flares[i] <= 0 && chaff[i] <= 0) break; continue; }
                    var m = planes[i];
                    if (popChaff)
                    {
                        var cb = Chaff.Make(i, side[i], m.state.pos - m.Forward * 15 + m.Up * 2, m.state.vel * 0.6 + m.Up * 20, time + StepSec);
                        bullets.Add(cb);
                        chaff[i]--;
                        if (traceOf != null) StartTrace(res, traceOf, cb, k);
                        foreach (var b in bullets)
                        {
                            if (!(b is Missile mm) || !mm.radar || mm.arm || mm.target != i) continue;
                            Vec3d r = m.state.pos - mm.pos;
                            double range = r.Length;
                            double closing = range < 1 ? 1 : -Vec3d.Dot(m.state.vel - mm.vel, r * (1 / range));
                            double chance = Radar.LiveChaffChance(Radar.Beaming(m.state.vel, r), range, closing);
                            if (chance > 0 && rng.Next() < chance) mm.Lose(MissileLoss.Chaff);
                        }
                    }
                    if (!popFlare) continue;
                    double kick = (nextFlareId % 2 == 0 ? 1 : -1) * 15;
                    var f = Flare.Make(nextFlareId++, i, side[i], m.state.pos - m.Forward * 15 - m.Up * 3,
                                       m.state.vel * 0.85 - m.Up * 40 + m.Right * kick, time + StepSec);
                    bullets.Add(f);
                    flares[i]--;
                    if (traceOf != null) StartTrace(res, traceOf, f, k);
                    foreach (var b in bullets)
                    {
                        if (!(b is Missile mm) || mm.radar || mm.target != i) continue;
                        Vec3d r = m.state.pos - mm.pos;
                        double range = r.Length;
                        double closing = range < 1 ? 1 : -Vec3d.Dot(m.state.vel - mm.vel, r * (1 / range));
                        double chance = Heat.LiveFlareChance(HeatOf(i, mm.pos), range, closing);
                        if (chance > 0 && rng.Next() < chance) { mm.target = -1; mm.decoy = f.id; }
                    }
                }
            }
        }

        Flare FlareById(int id)
        {
            foreach (var b in bullets) if (b is Flare f && f.id == id) return f;
            return null;
        }

        /// <summary>
        /// Each step: for every seeker still on its target and closing inside FlareWarnFt, the target lets go a flare (if it has
        /// any and isn't holding them), up to FlaresPerMissile for that missile, FlareGapSec apart. Each flare has one chance
        /// (Heat.Lure, against how hot the target looks to that seeker) to pull every seeker on that target, close by, off onto itself.
        /// In a battle with hand-fired seekers (the Cloud Duel) it is Heat.ColourLure instead, the same rule the player's live flares use.
        /// </summary>
        void DropFlares(TurnPlan[] plans, TurnResult res, Dictionary<Bullet, Trace> traceOf, int k)
        {
            for (int bi = 0; bi < bullets.Count; bi++)
            {
                if (!(bullets[bi] is Missile ms) || ms.radar || ms.target < 0 || ms.target >= Count) continue;
                int i = ms.target;
                if (Out(i) || plans[i].holdFlares || plans[i].liveFlares || flares[i] <= 0) continue;
                if (ms.flaresDrawn >= Heat.FlaresPerMissile || time + 1e-9 < ms.nextFlareAt) continue;
                if ((planes[i].state.pos - ms.pos).Length > Heat.FlareWarnFt) continue;
                var m = planes[i];
                // out behind and below, kicked off the airflow
                double kick = (nextFlareId % 2 == 0 ? 1 : -1) * 15;   // left, then right
                var f = Flare.Make(nextFlareId++, i, side[i], m.state.pos - m.Forward * 15 - m.Up * 3,
                                   m.state.vel * 0.85 - m.Up * 40 + m.Right * kick, time + StepSec);
                bullets.Add(f);
                flares[i]--;
                if (traceOf != null) StartTrace(res, traceOf, f, k);
                // the flare's one chance on every seeker after this aircraft, close enough to see the flare beside it
                foreach (var b in bullets)
                {
                    if (!(b is Missile mm) || mm.radar || mm.target != i) continue;
                    if ((m.state.pos - mm.pos).Length > Heat.FlareWarnFt * 1.5) continue;
                    mm.flaresDrawn++;
                    mm.nextFlareAt = time + Heat.FlareGapSec;
                    double seen = HeatOf(i, mm.pos);
                    if (rng.Next() < (manualSeekers ? Heat.ColourLure(seen) : Heat.Lure(seen))) { mm.target = -1; mm.decoy = f.id; }
                }
            }
        }

        Bullet Fire(int i, double late)
        {
            var m = planes[i];
            var cn = combat[i];
            Vec3d dir = GunLine(m);
            if (dispersion)
            {
                double s = cn.spreadMil / 1000;
                dir = (dir + m.Right * (rng.Gauss() * s) + m.Up * (rng.Gauss() * s)).Normalized;
            }
            Vec3d vel = m.state.vel + dir * cn.muzzleFps;
            // Leave from just ahead of the aircraft; a packet fired partway through the step has flown a little already
            return new Bullet
            {
                owner = i, side = side[i], damage = cn.damage, hitRadiusFt = cn.hitRadiusFt, dragPerSec = cn.dragPerSec, lifeSec = cn.lifeSec,
                pos = m.state.pos + dir * 12 + vel * late, vel = vel, age = late, fireTime = time + StepSec - late, magnet = cn.magnet,
            };
        }

        /// <summary>
        /// A manual defensive bomber turret packet (Bomber Defense): fires strictly along the player's aimed world direction
        /// (no auto-aim), capped to CombatNumbers.turretRangeFt so the player must wait until bandits close to short range.
        /// </summary>
        Bullet FireTurret(int i, Vec3d aimDir, double late)
        {
            var m = planes[i];
            var cn = combat[i];
            Vec3d dir = aimDir.Length > 1e-6 ? aimDir.Normalized : -m.Forward;
            if (dispersion)
            {
                double s = cn.spreadMil / 1000;
                Vec3d sideA = Vec3d.Cross(dir, new Vec3d(0, 0, 1));
                sideA = sideA.Length < 1e-6 ? new Vec3d(1, 0, 0) : sideA.Normalized;
                Vec3d upA = Vec3d.Cross(sideA, dir);
                dir = (dir + sideA * (rng.Gauss() * s) + upA * (rng.Gauss() * s)).Normalized;
            }
            Vec3d vel = m.state.vel + dir * cn.muzzleFps;
            double maxLife = cn.turretRangeFt > 0 ? cn.turretRangeFt / Math.Max(1.0, cn.muzzleFps) : cn.lifeSec;
            // Choose dorsal (+up) or ventral (-up) turret offset based on whether the player aimed above or below the fuselage
            double upSign = Vec3d.Dot(dir, m.Up) >= -0.05 ? 4.5 : -4.0;
            Vec3d muzzle = m.state.pos + m.Up * upSign + dir * (cn.sizeFt + 6);
            return new Bullet
            {
                owner = i, side = side[i], damage = cn.damage, hitRadiusFt = cn.hitRadiusFt, dragPerSec = cn.dragPerSec, lifeSec = maxLife,
                pos = muzzle + vel * late, vel = vel, age = late, fireTime = time + StepSec - late, magnet = cn.magnet,
            };
        }

        /// <summary>A flak gun's step: start a burst at whoever it can see, fire packets through it, then pause.</summary>
        void FireFlak(int f, TurnResult res, Dictionary<Bullet, Trace> traceOf, int k)
        {
            var g = flak[f];
            if (g.carrier >= 0)
            {
                if (g.carrier >= Count || Out(g.carrier)) return;   // the gunner went down with the bomber
                g.pos = planes[g.carrier].state.pos; g.vel = planes[g.carrier].state.vel;
            }
            double cycle = g.burstSec + g.pauseSec;
            g.phase += StepSec;
            if (g.phase >= cycle)
            {
                g.phase -= cycle; g.target = PickFlakTarget(g); g.fireClock = 0;
                // the error is held through the burst; a bomber's gunners aim worse the further off the fighter is
                double err = g.AimErrorMil(g.target >= 0 ? (planes[g.target].state.pos - g.pos).Length : g.rangeFt) / 1000;
                g.errA = rng.Gauss() * err; g.errB = rng.Gauss() * err;
                g.errFuze = g.heavy ? rng.Gauss() * g.fuzeError : 0;
            }
            if (g.phase >= g.burstSec || g.target < 0 || Out(g.target) || Cloaked(g.target) || CloudBetween(g.pos, planes[g.target].state.pos)) return;
            g.fireClock -= StepSec;
            while (g.fireClock <= 0)
            {
                double late = -g.fireClock;
                g.fireClock += g.packetSec;
                Vec3d dir = g.Aim(planes[g.target], out double flightSec);
                if (dispersion)
                {
                    double s = g.spreadMil / 1000;
                    dir = (dir + new Vec3d(rng.Gauss() * s, rng.Gauss() * s, rng.Gauss() * s)).Normalized;
                }
                Vec3d vel = dir * g.muzzleFps + g.vel;
                var b = g.heavy
                    ? new FlakShell { fuseSec = Math.Max(0.5, flightSec * (1 + g.errFuze)), burstInnerFt = g.burstInnerFt, burstOuterFt = g.burstOuterFt }
                    : new Bullet();
                b.owner = -1 - f; b.side = g.side; b.damage = g.damage; b.hitRadiusFt = g.hitRadiusFt; b.dragPerSec = g.dragPerSec; b.lifeSec = g.lifeSec;
                b.pos = g.pos + dir * (g.carrier >= 0 ? 40 : 6) + vel * late; b.vel = vel; b.age = late; b.fireTime = time + StepSec - late;
                bullets.Add(b);
                if (traceOf != null) StartTrace(res, traceOf, b, k);
            }
        }

        /// <summary>
        /// A heavy flak shell bursts: every aircraft of the other side within its splinters' reach is hurt all over (like a
        /// mine's blast), fully within burstInnerFt of its skin, fading to nothing at burstOuterFt.
        /// </summary>
        void FlakBurst(FlakShell b, TurnResult res)
        {
            for (int target = 0; target < Count; target++)
            {
                if (side[target] == b.side || crashed[target] || down[target] || strike != null && strike.Held(target)) continue;
                var m = planes[target];
                Vec3d rel = b.pos - m.state.pos;
                double d = rel.Length - combat[target].sizeFt;
                if (d >= b.burstOuterFt) continue;
                double f = d <= b.burstInnerFt ? 1 : 1 - (d - b.burstInnerFt) / (b.burstOuterFt - b.burstInnerFt);
                f *= f;
                var e = new HitEvent
                {
                    time = time + StepSec, shooter = b.owner, target = target, pos = b.pos, fireTime = b.fireTime, damage = b.damage * f,
                    local = new Vec3d(Vec3d.Dot(rel, m.Right), Vec3d.Dot(rel, m.Forward), Vec3d.Dot(rel, m.Up)), system = -1,
                };
                if (!m.systems.spared)
                {
                    e.wear = e.damage / Math.Max(1e-6, combat[target].toughness);
                    for (int k = 0; k < Systems.Count; k++) m.systems.Wear((SystemId)k, e.wear);
                    if (m.systems.Lost) { GoDown(target); e.downed = true; }
                }
                res.hits.Add(e);
            }
        }

        int PickFlakTarget(FlakSite g)
        {
            // the gunners go for fighters first: they are the low, fast threat; a bomber only when no fighter is in reach
            int best = -1; double bestR = double.PositiveInfinity;
            for (int i = 0; i < Count; i++)
            {
                if (side[i] == g.side || Out(i) || Cloaked(i)) continue;
                double r = (planes[i].state.pos - g.pos).Length;
                if (r > g.rangeFt) continue;
                double cost = r + (routes[i] != null ? g.rangeFt * g.bomberReluctance : 0);
                if (cost < bestR && CanSee(g.pos + new Vec3d(0, 0, 8), planes[i].state.pos) && !CloudBetween(g.pos, planes[i].state.pos)) { bestR = cost; best = i; }
            }
            return best;
        }

        /// <summary>
        /// Who aircraft i's seeker can lock now: the wanted one if it is in the cone and range, else the one nearest the nose; -1 none.
        /// </summary>
        public int LockTarget(int i, int wanted = -1)
        {
            var m = planes[i];
            double cos = Math.Cos(Missile.LockConeDeg * Math.PI / 180);
            int best = -1; double bestCos = cos;
            for (int j = 0; j < Count; j++)
            {
                if (side[j] == side[i] || Out(j) || Iced(j)) continue;   // iced or rimed: nothing for a seeker to see
                Vec3d r = planes[j].state.pos - m.state.pos;
                double range = r.Length;
                if (range < Missile.MinRangeFt || range > Heat.LockRangeFt(HeatOf(j, m.state.pos))) continue;   // a hot one locks from farther
                double c = Vec3d.Dot(r * (1 / range), m.Forward);
                if (c < cos) continue;
                if (Vec3d.Dot(r * (-1 / range), planes[j].Forward) > Math.Cos(Missile.NoLockNoseDeg * Math.PI / 180)) continue;   // head-on: no heat to see
                if (j == wanted) return j;
                if (c > bestCos) { bestCos = c; best = j; }
            }
            return wanted >= 0 ? (best >= 0 ? best : -1) : best;
        }

        /// <summary>
        /// Cloud between two points (ft), thick enough to hide one from the other (the Cloud Sea's, Skyscape): eyes, the AI
        /// pilots and the gunners can't see through it; radar can. Anywhere else, never.
        /// </summary>
        public static bool CloudBetween(Vec3d a, Vec3d b)
        {
            double m = Atmosphere.MPerFt;
            if (!Skyscape.Over(a.x * m, a.y * m) && !Skyscape.Over(b.x * m, b.y * m)) return false;
            return Skyscape.Sky.Hides((float)(a.x * m), (float)(a.z * m), (float)(a.y * m), (float)(b.x * m), (float)(b.z * m), (float)(b.y * m));
        }

        /// <summary>Aircraft i can see aircraft j by eye: j isn't stealthy, and no cloud hides it.</summary>
        public bool SeesByEye(int i, int j) => !Cloaked(j) && !CloudBetween(planes[i].state.pos, planes[j].state.pos);

        /// <summary>Aircraft i knows where enemy j is: it sees it, or its radar has it in its cone (radar sees through cloud).</summary>
        public bool Sees(int i, int j) => SeesByEye(i, j) || InRadarCone(i, j);

        /// <summary>A clear line between two points: over the ground all the way and through no obstacle.</summary>
        public bool CanSee(Vec3d a, Vec3d b)
        {
            int n = Math.Max(4, (int)((b - a).Length / 300));
            for (int s = 1; s < n; s++)
            {
                Vec3d p = a + (b - a) * ((double)s / n);
                if (p.z < groundFt(p.x, p.y)) return false;
            }
            return obstacleHit == null || !obstacleHit(a, b);
        }

        /// <summary>
        /// A smaller battle with only some of the aircraft (by index, in that order), for the AI to try plans in
        /// quickly. Rounds fired by the others are left out; the flak and the ground stay.
        /// </summary>
        /// <summary>
        /// True while aircraft i flies its formation spot this turn (and so plans for itself, like a route): its order is
        /// Rejoin and it has a spot to fly to. A wingman that has fallen behind is still in it, closing up.
        /// </summary>
        public bool InFormation(int i) => i >= 0 && i < Count && orders[i] == Order.Rejoin && !Out(i) && FormationSlot(i) != null;

        /// <summary>The flight's lead: the lowest number still flying, or -1.</summary>
        public int Leader(int f)
        {
            int best = -1;
            for (int i = 0; i < Count; i++)
                if (flightOf[i] == f && !Out(i) && (best < 0 || number[i] < number[best])) best = i;
            return best;
        }

        /// <summary>
        /// Where aircraft i belongs in its flight: its number's spot on the lead, or for the lead its station on the flight it
        /// escorts. Null when it has none (no flight, or a lead with nothing to escort).
        /// </summary>
        public Slot FormationSlot(int i)
        {
            int f = i < flightOf.Length ? flightOf[i] : -1;
            if (f < 0 || f >= flights.Count) return null;
            var fl = flights[f];
            int lead = Leader(f);
            if (lead < 0) return null;
            if (lead != i)
            {
                Vec3d s = Formations.SpotFt(fl, number[i], number[lead]);
                return new Slot { leader = lead, lateralFt = s.x, backFt = s.y, upFt = s.z };
            }
            if (fl.stationOn < 0) return null;
            int on = Leader(fl.stationOn);
            if (on < 0 || on == i) return null;
            return new Slot { leader = on, lateralFt = fl.stationLat, backFt = fl.stationBack, upFt = fl.stationUp };
        }

        public Battle Subset(int[] keep)
        {
            var c = (Battle)MemberwiseClone();
            int n = keep.Length;
            c.planes = new FlightModel[n]; c.combat = new CombatNumbers[n]; c.side = new int[n]; c.routes = new Route[n];
            c.ammo = new double[n]; c.missiles = new int[n]; c.flares = new int[n]; c.down = new bool[n];
            c.gunHeat = new double[n]; c.gunLockUntil = new double[n];
            c.radarOn = new bool[n]; c.radarBeamSec = new double[n]; c.harms = new int[n];
            c.weaponSet = new WeaponSet[n]; c.switching = new bool[n];
            c.irLockTarget = new int[n]; c.irSeen = new int[n]; c.irLockSec = new double[n]; c.irLostAt = new double[n]; c.irRangeFt = new double[n]; c.irReachFt = new double[n]; c.irStatus = new Seeker.Status[n];
            c.radarMissiles = new int[n]; c.chaff = new int[n]; c.radarTrack = new int[n]; c.trackSec = new double[n];
            c.balloonMines = new int[n]; c.heatBlades = new int[n]; c.stealths = new int[n]; c.jammers = new int[n]; c.wells = new int[n]; c.portals = new int[n]; c.flips = new int[n]; c.lanes = new int[n]; c.snowClouds = new int[n]; c.grapples = new int[n]; c.slowBombs = new int[n]; c.blinks = new int[n]; c.mirrors = new int[n]; c.mirrorUntil = new double[n]; c.jammedUntil = new double[n]; c.ramOn = new bool[n]; c.cloakUntil = new double[n]; c.crashed = new bool[n]; c.hitObstacle = new bool[n]; c.fireClock = new double[n];
            var map = new Dictionary<int, int>();
            for (int j = 0; j < n; j++)
            {
                int i = keep[j]; map[i] = j;
                c.planes[j] = planes[i].Clone(); c.combat[j] = combat[i]; c.side[j] = side[i]; c.routes[j] = routes[i]?.Copy();
                c.ammo[j] = ammo[i]; c.missiles[j] = missiles[i]; c.flares[j] = flares[i];
                c.gunHeat[j] = gunHeat[i]; c.gunLockUntil[j] = gunLockUntil[i];
                c.radarOn[j] = radarOn[i]; c.radarBeamSec[j] = radarBeamSec[i]; c.harms[j] = harms[i];
                c.weaponSet[j] = weaponSet[i]; c.switching[j] = switching[i];
                c.irLockSec[j] = irLockSec[i]; c.irLostAt[j] = irLostAt[i]; c.irRangeFt[j] = irRangeFt[i]; c.irReachFt[j] = irReachFt[i]; c.irStatus[j] = irStatus[i];
                c.radarMissiles[j] = radarMissiles[i]; c.chaff[j] = chaff[i]; c.trackSec[j] = trackSec[i];
                c.balloonMines[j] = balloonMines[i]; c.heatBlades[j] = heatBlades[i]; c.stealths[j] = stealths[i]; c.jammers[j] = jammers[i]; c.wells[j] = wells[i]; c.slowBombs[j] = slowBombs[i]; c.blinks[j] = blinks[i]; c.mirrors[j] = mirrors[i]; c.mirrorUntil[j] = mirrorUntil[i]; c.grapples[j] = grapples[i]; c.snowClouds[j] = snowClouds[i]; c.lanes[j] = lanes[i]; c.flips[j] = flips[i]; c.portals[j] = portals[i]; c.jammedUntil[j] = jammedUntil[i]; c.ramOn[j] = ramOn[i]; c.cloakUntil[j] = cloakUntil[i];
                c.down[j] = down[i]; c.crashed[j] = crashed[i]; c.hitObstacle[j] = hitObstacle[i]; c.fireClock[j] = fireClock[i];
            }
            for (int j = 0; j < n; j++)
            {
                int t = radarTrack[keep[j]];
                c.radarTrack[j] = t >= 0 && map.TryGetValue(t, out int tj) ? tj : -1;
                if (c.radarTrack[j] < 0) c.trackSec[j] = 0;
            }
            c.flightOf = new int[n]; c.number = new int[n]; c.orders = new Order[n];
            for (int j = 0; j < n; j++) { c.flightOf[j] = flightOf[keep[j]]; c.number[j] = number[keep[j]]; c.orders[j] = orders[keep[j]]; }
            c.flights = flights.ConvertAll(f => f.Copy());
            c.bullets = new List<Bullet>();
            foreach (var b in bullets)
            {
                if (b is Tether tt0)
                {
                    // a line holds only with both its ends kept
                    if (!map.TryGetValue(tt0.owner, out int to) || !map.TryGetValue(tt0.target, out int tg)) continue;
                    var tc = (Tether)tt0.Copy(); tc.owner = to; tc.target = tg;
                    c.bullets.Add(tc);
                    continue;
                }
                var ms = b as Missile;
                bool aimedIn = ms != null && ms.target >= 0 && map.ContainsKey(ms.target);
                if (b.owner >= 0 && !map.ContainsKey(b.owner) && !aimedIn && !(b is Mine) && !(b is Well) && !(b is TimeBubble) && !(b is SnowCloud) && !(b is Lane) && !(b is Flip) && !(b is Portal)) continue;   // keep a missile chasing someone kept, whoever fired it, and every mine, well and snow cloud hanging there
                var bc = b.Copy();
                if (b.owner >= 0) bc.owner = map.TryGetValue(b.owner, out int oj) ? oj : -1000;
                if (b.missed >= 0) bc.missed = map.TryGetValue(b.missed, out int mj) ? mj : -1;
                if (bc is Missile mc) { mc.target = aimedIn ? map[ms.target] : -1; mc.aimedAt = ms.aimedAt >= 0 && map.TryGetValue(ms.aimedAt, out int aj) ? aj : -1; }
                c.bullets.Add(bc);
            }
            var kept = new List<FlakSite>();
            foreach (var g0 in flak)
            {
                var g = g0.Copy();
                if (g.carrier >= 0)
                {
                    if (!map.TryGetValue(g.carrier, out int cj)) continue;   // its bomber is left out: so is the gunner
                    g.carrier = cj; g.pos = planes[g0.carrier].state.pos; g.vel = planes[g0.carrier].state.vel;
                }
                g.target = g0.target >= 0 && map.TryGetValue(g0.target, out int t) ? t : -1;
                kept.Add(g);
            }
            c.flak = kept.ToArray();
            for (int j = 0; j < n; j++)
            {
                int i = keep[j];
                c.irLockTarget[j] = irLockTarget[i] >= 0 && map.TryGetValue(irLockTarget[i], out int lj) ? lj : -1;
                c.irSeen[j] = irSeen[i] >= 0 && map.TryGetValue(irSeen[i], out int sj) ? sj : -1;
                if (c.irLockTarget[j] < 0) c.irLockSec[j] = 0;
            }
            c.strike = null;   // the AI's quick tries leave out the look-out and the runway (the ones waiting are left out of them anyway)
            return c;
        }

        /// <summary>What share of its toughness each system takes before it is knocked out (the wings, bigger, take more).</summary>
        public const double SystemShare = 0.6, WingsShare = 0.8;

        /// <summary>The damage a system of aircraft i takes before it is knocked out.</summary>
        public double Capacity(int i, SystemId s) => Math.Max(1e-6, combat[i].toughness * (s == SystemId.Wings ? WingsShare : SystemShare));

        /// <summary>What hits have done to aircraft i (see Systems).</summary>
        public Systems SystemsOf(int i) => planes[i].systems;

        /// <summary>A system is gone: down, and with the engine dead the pilot bails out (a parachute; the aircraft falls on and crashes).</summary>
        void GoDown(int i)
        {
            down[i] = true;
            var m = planes[i];
            if (m.systems.EngineDead && !m.systems.bailed)
            {
                m.systems.bailed = true; m.systems.bailAt = time; m.systems.bailPos = m.state.pos; m.systems.bailVel = m.state.vel;
            }
        }

        /// <summary>Wear a copy of an aircraft's systems by one recorded hit (playback rebuilds the damage hit by hit this way).</summary>
        public static void Apply(ref Systems s, HitEvent h)
        {
            if (h.system < 0) for (int k = 0; k < Systems.Count; k++) s.Wear((SystemId)k, h.wear);
            else s.Wear((SystemId)h.system, h.wear);
        }

        /// <summary>Everyone's systems as they stand now.</summary>
        public Systems[] AllSystems()
        {
            var a = new Systems[Count];
            for (int i = 0; i < Count; i++) a[i] = planes[i].systems;
            return a;
        }

        /// <summary>Hits on aircraft i land but do nothing (a "what if" keeps a target flying to see the whole burst).</summary>
        public void Spare(int i) => planes[i].systems.spared = true;

        /// <summary>
        /// A packet strikes. A gun round knocks at one system, the one where it enters the target's hit sphere (see
        /// Systems.Struck); a missile's or a mine's blast wears every system by its share of the airframe's toughness.
        /// r0 and r1 are the round's position relative to the target over the step, reach the hit sphere's radius.
        /// </summary>
        void Hit(Bullet b, int target, TurnResult res, Vec3d r0, Vec3d r1, double reach)
        {
            if (b is Missile ir && !ir.radar && Iced(target)) return;   // a heat-seeker shatters on the ice (or the rime)
            var m = planes[target];
            // where it enters the sphere: back along its path from the closest pass
            Vec3d d = r1 - r0;
            double dd = Vec3d.Dot(d, d);
            double s = dd > 1e-12 ? Math.Max(0, Math.Min(1, -Vec3d.Dot(r0, d) / dd)) : 0;
            Vec3d c = r0 + d * s;
            Vec3d entry = dd > 1e-12 ? c - d * (Math.Sqrt(Math.Max(0, reach * reach - Vec3d.Dot(c, c)) / dd)) : r1;
            var local = new Vec3d(Vec3d.Dot(entry, m.Right), Vec3d.Dot(entry, m.Forward), Vec3d.Dot(entry, m.Up));
            bool blast = b is Missile || b is Mine;
            var sys = Systems.Struck(local.x, local.y, local.z);
            var e = new HitEvent
            {
                time = time + StepSec, shooter = b.owner, target = target, pos = b.pos, fireTime = b.fireTime, damage = b.damage,
                local = local, system = blast ? -1 : (int)sys,
            };
            if (!down[target] && !m.systems.spared)
            {
                if (blast)
                {
                    e.wear = b.damage / Math.Max(1e-6, combat[target].toughness);
                    for (int k = 0; k < Systems.Count; k++) m.systems.Wear((SystemId)k, e.wear);
                }
                else
                {
                    e.wear = b.damage / Capacity(target, sys);
                    m.systems.Wear(sys, e.wear);
                }
                if (m.systems.Lost) { GoDown(target); e.downed = true; }
            }
            res.hits.Add(e);
        }

        /// <summary>How close a straight relative move from r0 to r1 comes to the origin.</summary>
        static double Closest(Vec3d r0, Vec3d r1)
        {
            Vec3d d = r1 - r0;
            double dd = Vec3d.Dot(d, d);
            double s = dd > 1e-12 ? Math.Max(0, Math.Min(1, -Vec3d.Dot(r0, d) / dd)) : 0;
            Vec3d c = r0 + d * s;
            return Math.Sqrt(Vec3d.Dot(c, c));
        }

        /// <summary>Whether a straight relative move from r0 to r1 comes within radius of the origin.</summary>
        static bool Passes(Vec3d r0, Vec3d r1, double radius)
        {
            Vec3d d = r1 - r0;
            double dd = Vec3d.Dot(d, d);
            double s = dd > 1e-12 ? Math.Max(0, Math.Min(1, -Vec3d.Dot(r0, d) / dd)) : 0;
            Vec3d c = r0 + d * s;
            return Vec3d.Dot(c, c) < radius * radius;
        }
    }
}
