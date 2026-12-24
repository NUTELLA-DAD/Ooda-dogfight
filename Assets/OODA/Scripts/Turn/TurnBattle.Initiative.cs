using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ooda.Flight.Core;
using Ooda.Net;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// OODA Initiative Turn-Order System (both Solo vs AI and Online PvP / Co-op):
    /// Every turn, each living aircraft computes a pure-situation OODA Initiative score (5..100 in steps of 5) from
    /// tactical geometry, energy/altitude advantage, pilot G-strain, damage, and sensors.
    /// Aircraft plan in ascending OODA waves (consecutive same-side waves with no enemy between them merge into one):
    /// - Lowest OODA wave plans and locks in FIRST (blind — seeing the enemy's 3D physical reach cone).
    /// - Equal OODA scores share a wave and plan SIMULTANEOUSLY (both blind).
    /// - Higher OODA waves plan AFTER, seeing the lower-OODA aircraft's EXACT locked-in flight maneuver
    ///   (guns/missiles stay hidden until execution), literally getting inside their opponent's OODA loop.
    /// - Once every wave is locked in, the full 3-second turn resolves and plays back simultaneously.
    /// </summary>
    public partial class TurnBattle
    {
        OodaSchedule oodaSched;
        Seating oodaSoloSeating;         // Tracks wire<->local swaps cleanly in Solo (Online uses net.seating)
        int oodaWave;
        TurnPlan?[] oodaFullWire;        // Host & Solo: full plans (with guns) accumulated across completed waves (wire-indexed)
        TurnPlan?[] oodaRevealWire;      // All machines: maneuver-only locked paths from completed waves 0..oodaWave-1 (wire-indexed)
        Order[] oodaWireOrders;          // Host: orders merged across waves (wire-indexed)
        Formation[] oodaShapes;          // Host: flight shapes merged across waves
        bool oodaWaitingWave;            // true while waiting on another player's wave (or on simultaneous partner after locking in)
        bool oodaWaveSent;               // true once this player has submitted their part of the current wave
        bool oodaPendingOnLead;
        WavePlansMsg oodaHostWavePlans;
        WavePlansMsg oodaFriendWavePlans;
        int friendReadyWave = -1;

        Task<TurnPlan?[]> oodaAiTask;
        Battle oodaAiFor;
        int oodaAiWave = -1;
        bool oodaAiResolveAfter;

        /// <summary>True when OODA Initiative turn-order waves drive planning (all Dogfights, Solo and Online).</summary>
        bool InitiativeOn => Dogfighting && !tutorial && battle != null && battle.Count >= 2;

        /// <summary>Unified seating map: net.seating online, oodaSoloSeating offline (always tracks SwapAll).</summary>
        Seating OodaSeats => Online ? net?.seating : oodaSoloSeating;

        int WireOf(int localIdx)
        {
            var s = OodaSeats;
            return s != null && localIdx >= 0 && localIdx < s.Count ? s.wireOf[localIdx] : localIdx;
        }

        int LocalOf(int wireIdx)
        {
            var s = OodaSeats;
            return s != null && wireIdx >= 0 && wireIdx < s.Count ? s.LocalOf(wireIdx) : wireIdx;
        }

        /// <summary>Returns local aircraft i's OODA score for the current turn, or null if Initiative is off.</summary>
        OodaScore? OodaScoreOfLocal(int localIdx)
        {
            if (!InitiativeOn || oodaSched == null || oodaSched.scores == null) return null;
            int w = WireOf(localIdx);
            return w >= 0 && w < oodaSched.scores.Length ? oodaSched.scores[w] : (OodaScore?)null;
        }

        /// <summary>True if local aircraft index i belongs to the currently active OODA planning wave.</summary>
        bool InCurrentWave(int localIdx)
        {
            if (!InitiativeOn || oodaSched == null || oodaWave < 0 || oodaWave >= oodaSched.waves.Length) return true;
            if (localIdx < 0 || localIdx >= battle.Count) return false;
            return oodaSched.WaveOfWire(WireOf(localIdx)) == oodaWave;
        }

        /// <summary>True if local aircraft index i already locked in during an earlier lower-OODA wave (its maneuver is revealed!).</summary>
        bool IsRevealedLocked(int localIdx)
        {
            if (!InitiativeOn || oodaRevealWire == null || battle == null || localIdx < 0 || localIdx >= battle.Count) return false;
            int w = WireOf(localIdx);
            return w >= 0 && w < oodaRevealWire.Length && oodaRevealWire[w].HasValue;
        }

        /// <summary>Returns the revealed locked-in maneuver for local aircraft i, or null if not yet locked/revealed.</summary>
        TurnPlan? RevealedManeuverFor(int localIdx)
        {
            if (!IsRevealedLocked(localIdx)) return null;
            return oodaRevealWire[WireOf(localIdx)];
        }

        /// <summary>True if this player can currently plan aircraft i in the active wave (including wingmen in formation).</summary>
        bool MyPlaneEditableNow(int localIdx)
        {
            if (battle == null || localIdx < 0 || localIdx >= battle.Count || battle.Out(localIdx)) return false;
            if (!NetMine(localIdx)) return false;
            if (!Online && battle.side[localIdx] != battle.side[0]) return false;
            if (battle.routes[localIdx] != null) return false;
            return !InitiativeOn || InCurrentWave(localIdx);
        }

        /// <summary>True when this player has at least one plane to plan in the current wave and has not locked it in yet.</summary>
        bool CanPlanCurrentWave
        {
            get
            {
                if (!InitiativeOn) return !netWaiting;
                if (oodaWaitingWave || oodaWaveSent || netWaiting || oodaAiTask != null) return false;
                if (oodaSched == null || oodaWave >= oodaSched.waves.Length) return false;
                return WaveHasMyPlane(oodaWave);
            }
        }

        /// <summary>True when planning is paused waiting for an opponent (or lower-OODA wave) to lock in.</summary>
        bool InitiativeWaiting => InitiativeOn && phase == Phase.Planning && (oodaWaitingWave || oodaWaveSent || netWaiting || oodaAiTask != null);

        /// <summary>True if the current wave is the final planning wave of this turn.</summary>
        bool IsFinalWave => !InitiativeOn || oodaSched == null || oodaWave >= oodaSched.waves.Length - 1;

        bool WaveHasMyPlane(int w)
        {
            if (oodaSched == null || w < 0 || w >= oodaSched.waves.Length) return false;
            foreach (int wire in oodaSched.waves[w].planes)
            {
                int l = LocalOf(wire);
                if (l < 0 || l >= battle.Count || battle.Out(l)) continue;
                if (Online ? net.seating.Mine(l) : battle.side[l] == battle.side[0]) return true;
            }
            return false;
        }

        bool WaveHasPlayer(int w, int playerId)
        {
            if (oodaSched == null || w < 0 || w >= oodaSched.waves.Length) return false;
            foreach (int wire in oodaSched.waves[w].planes)
            {
                if (Online && net.seating != null)
                {
                    if (net.seating.seat[wire] == playerId) return true;
                }
                else
                {
                    int l = LocalOf(wire);
                    if (playerId == 0 && l >= 0 && l < battle.Count && battle.side[l] == battle.side[0]) return true;
                }
            }
            return false;
        }

        bool WaveHasAi(int w)
        {
            if (oodaSched == null || w < 0 || w >= oodaSched.waves.Length) return false;
            foreach (int wire in oodaSched.waves[w].planes)
            {
                if (Online && net.seating != null)
                {
                    if (net.seating.seat[wire] == Seating.Ai) return true;
                }
                else
                {
                    int l = LocalOf(wire);
                    if (l >= 0 && l < battle.Count && battle.side[l] != battle.side[0] && ais[l] != null) return true;
                }
            }
            return false;
        }

        /// <summary>Known locked-in maneuvers from earlier waves mapped to local indices (for EnemyAi.PlanAgainst).</summary>
        TurnPlan?[] KnownManeuversLocal()
        {
            if (oodaRevealWire == null || battle == null) return null;
            var loc = new TurnPlan?[battle.Count];
            bool any = false;
            for (int l = 0; l < battle.Count; l++)
            {
                int w = WireOf(l);
                if (w >= 0 && w < oodaRevealWire.Length && oodaRevealWire[w].HasValue)
                {
                    loc[l] = oodaRevealWire[w];
                    any = true;
                }
            }
            return any ? loc : null;
        }

        // ---------- Turn Start & Wave Transitions ----------

        /// <summary>Called at the end of BeginPlanning: builds the deterministic OODA wave schedule and enters wave 0.</summary>
        void InitiativeBeginTurn()
        {
            oodaAiTask = null;
            oodaAiWave = -1;
            oodaHostWavePlans = oodaFriendWavePlans = null;
            friendReadyWave = -1;
            oodaWaitingWave = false;
            oodaWaveSent = false;

            if (!InitiativeOn)
            {
                oodaSched = null;
                oodaSoloSeating = null;
                oodaFullWire = oodaRevealWire = null;
                WhatIfBeginPlanning();
                StartReading();
                return;
            }

            // Always track local<->wire swaps via Seating (in Solo too!) so SwapAll never desyncs OODA scores or plans
            oodaSoloSeating = Online ? null : new Seating(battle.Count, 0);
            oodaSched = OodaInitiative.Build(battle, OodaSeats);
            oodaWave = 0;
            oodaFullWire = new TurnPlan?[battle.Count];
            oodaRevealWire = new TurnPlan?[battle.Count];
            oodaWireOrders = new Order[battle.Count];
            for (int l = 0; l < battle.Count; l++) oodaWireOrders[WireOf(l)] = battle.orders[l];
            oodaShapes = new Formation[battle.flights.Count];
            for (int f = 0; f < oodaShapes.Length; f++) oodaShapes[f] = battle.flights[f].shape;

            if (oodaSched.waves.Length == 0)
            {
                WhatIfBeginPlanning();
                StartReading();
                return;
            }

            InitiativeEnterWave(0);
        }

        /// <summary>Enters planning wave w: selects our active plane (or waits / runs AI-only wave).</summary>
        void InitiativeEnterWave(int w)
        {
            oodaWave = w;
            oodaWaitingWave = false;
            oodaWaveSent = false;
            oodaHostWavePlans = null;
            if (oodaFriendWavePlans != null && (oodaFriendWavePlans.turn != battle.turn || oodaFriendWavePlans.wave != w))
                oodaFriendWavePlans = null;
            if (friendReadyWave != w) friendReadyTurn = -1;

            if (w >= oodaSched.waves.Length)
            {
                if (!Online) FlyTurn(OodaSeats.PlansToLocal(oodaFullWire), oodaPendingOnLead);
                return;
            }

            bool iHavePlane = WaveHasMyPlane(w);

            if (!Online)
            {
                if (!iHavePlane)
                {
                    StartSoloAiWave(w, resolveAfter: w >= oodaSched.waves.Length - 1);
                    return;
                }

                SelectMyPlaneForWave(w);
                phase = Phase.Planning;
                WhatIfBeginPlanning();
                dirty = true;
                StartReading();
                AnnounceWaveStatus(w);
                return;
            }

            // Online (PvP or Co-op)
            bool hostIn = WaveHasPlayer(w, 0);
            bool friendIn = WaveHasPlayer(w, 1);

            if (iHavePlane)
            {
                SelectMyPlaneForWave(w);
                phase = Phase.Planning;
                oodaWaitingWave = false;
                oodaWaveSent = false;
                WhatIfBeginPlanning();
                dirty = true;
                StartReading();
                AnnounceWaveStatus(w);
            }
            else
            {
                phase = Phase.Planning;
                oodaWaitingWave = true;
                oodaWaveSent = true;
                turnTimerActive = false;
                dirty = true;
                StartReading();
                AnnounceWaveStatus(w);
            }

            if (net.IsHost && (!hostIn || oodaHostWavePlans != null) && (!friendIn || oodaFriendWavePlans != null))
                NetTryAdvanceWave();
        }

        /// <summary>Swaps one of this player's planes in wave w into slot 0 and resets stick/envelope for it.</summary>
        void SelectMyPlaneForWave(int w)
        {
            if (MyPlaneEditableNow(0))
            {
                if (manual.TryGetValue(battle.planes[0], out var saved)) plan = saved;
                else ResetPlanForPlane0();
                return;
            }

            foreach (int wire in oodaSched.waves[w].planes)
            {
                int l = LocalOf(wire);
                if (l > 0 && MyPlaneEditableNow(l))
                {
                    SwapAll(0, l);
                    ResetPlanForPlane0();
                    FocusNearest();
                    if (view != null) view.BehindPlayer();
                    return;
                }
            }
        }

        void ResetPlanForPlane0()
        {
            var m = battle.planes[0];
            env = Envelope.Compute(m, turnSec);
            plan = new TurnPlan { aim = m.Forward, throttle = m.throttle, radarTarget = plan.radarTarget };
            plan.aim = env.Clamp(plan.aim, true);
            plan.overpull = env.Overpull(plan.aim);
            plan.marks = null;
            plan.burstStart = plan.burstEnd = 0;
            plan.rudder = 0;
            markT = 0;
            burstPreset = 0;
            untouched = plan;
            unplannedAsk = null;
        }

        void AnnounceWaveStatus(int w)
        {
            if (oodaSched == null || w < 0 || w >= oodaSched.waves.Length) return;
            var wave = oodaSched.waves[w];
            bool mine = WaveHasMyPlane(w);
            bool enemyInThisWave = false;
            bool enemyAlreadyLocked = false;
            for (int i = 0; i < battle.Count; i++)
            {
                if (battle.side[i] == battle.side[0] || battle.Out(i) || battle.routes[i] != null) continue;
                int ew = oodaSched.WaveOfWire(WireOf(i));
                if (ew == w) enemyInThisWave = true;
                else if (ew >= 0 && ew < w) enemyAlreadyLocked = true;
            }

            if (mine && enemyAlreadyLocked && !enemyInThisWave)
                Notice($"OODA {wave.ScoreLabel} — INSIDE THEIR OODA LOOP! Enemy maneuver locked & visible.");
            else if (mine && enemyInThisWave)
                Notice($"TIED OODA {wave.ScoreLabel} — Simultaneous turn! Both lock in blind.");
            else if (mine)
                Notice($"OODA {wave.ScoreLabel} — Lock in first ({CallSign(0)}).");
            else
                Notice($"OODA {wave.ScoreLabel} — Opponent locks in first. Watching...");
        }

        // ---------- Solo AI Wave Background Task ----------

        void StartSoloAiWave(int w, bool resolveAfter)
        {
            var b = battle;
            var pilots = ais;
            float ts = turnSec;
            var seats = OodaSeats.Copy();
            var waveWires = (int[])oodaSched.waves[w].planes.Clone();
            var known = KnownManeuversLocal();
            oodaAiFor = b;
            oodaAiWave = w;
            oodaAiResolveAfter = resolveAfter;
            phase = Phase.Thinking;

            // Returns plans indexed by WIRE id!
            oodaAiTask = Task.Run(() =>
            {
                var resWire = new TurnPlan?[b.Count];
                Parallel.ForEach(waveWires, wire =>
                {
                    int l = seats.LocalOf(wire);
                    if (l < 0 || l >= b.Count || b.Out(l) || b.InFormation(l)) return;
                    if (b.side[l] == b.side[0] && b.orders[l] != Order.AutoFight) return;
                    if (pilots[l] != null) resWire[wire] = pilots[l].PlanAgainst(b, ts, known);
                });
                return resWire;
            });
        }

        void InitiativeUpdate()
        {
            if (oodaAiTask == null || !oodaAiTask.IsCompleted) return;
            var task = oodaAiTask;
            oodaAiTask = null;
            int doneWave = oodaAiWave;
            bool resolveAfter = oodaAiResolveAfter;
            oodaAiWave = -1;

            if (oodaAiFor != battle) return;
            TurnPlan?[] waveResWire;
            if (task.IsFaulted) { Debug.LogException(task.Exception); waveResWire = new TurnPlan?[battle.Count]; }
            else waveResWire = task.Result;

            foreach (int wire in oodaSched.waves[doneWave].planes)
            {
                if (wire < 0 || wire >= battle.Count) continue;
                if (waveResWire[wire].HasValue)
                {
                    oodaFullWire[wire] = waveResWire[wire];
                    oodaRevealWire[wire] = OodaInitiative.ManeuverOnly(waveResWire[wire].Value);
                }
            }

            if (resolveAfter || doneWave + 1 >= oodaSched.waves.Length)
            {
                FlyTurn(OodaSeats.PlansToLocal(oodaFullWire), oodaPendingOnLead);
                return;
            }

            InitiativeEnterWave(doneWave + 1);
        }

        // ---------- Locking In a Wave (Commit) ----------

        /// <summary>Called by Commit() when InitiativeOn is true: locks in this player's planes for the current wave.</summary>
        void InitiativeCommit()
        {
            if (!CanPlanCurrentWave) return;
            if (AskAboutUnplannedWave()) return;

            oodaPendingOnLead = OnLead;
            int w = oodaWave;

            // Gather this player's plans for planes in wave w ONLY (tracked by wire id!)
            var myWaveWirePlans = new TurnPlan?[battle.Count];
            var myWaveLocalMask = new bool[battle.Count];
            foreach (int wire in oodaSched.waves[w].planes)
            {
                int l = LocalOf(wire);
                if (!MyPlaneEditableNow(l)) continue;
                myWaveLocalMask[l] = true;
                if (l == 0)
                {
                    if (battle.orders[0] != Order.AutoFight && !battle.InFormation(0)) myWaveWirePlans[wire] = plan;
                }
                else if (battle.orders[l] == Order.YouControl && manual.TryGetValue(battle.planes[l], out var mp))
                {
                    myWaveWirePlans[wire] = mp;
                }
            }

            // Fill any of our wave planes set to AutoFight or unplanned YouControl via AI (leave InFormation planes null so they hold formation!)
            var known = KnownManeuversLocal();
            foreach (int wire in oodaSched.waves[w].planes)
            {
                int l = LocalOf(wire);
                if (l < 0 || l >= battle.Count || !myWaveLocalMask[l] || myWaveWirePlans[wire].HasValue || battle.InFormation(l)) continue;
                if (ais[l] != null) myWaveWirePlans[wire] = ais[l].PlanAgainst(battle, turnSec, known);
                else myWaveWirePlans[wire] = TurnPlan.Straight(battle.planes[l]);
            }

            if (!Online)
            {
                foreach (int wire in oodaSched.waves[w].planes)
                {
                    if (!myWaveWirePlans[wire].HasValue) continue;
                    oodaFullWire[wire] = myWaveWirePlans[wire];
                    oodaRevealWire[wire] = OodaInitiative.ManeuverOnly(myWaveWirePlans[wire].Value);
                }

                // If AI ALSO shares this simultaneous wave w, plan those AI planes BLIND (seeing ONLY waves 0..w-1!)
                if (WaveHasAi(w))
                {
                    var b = battle;
                    var pilots = ais;
                    float ts = turnSec;
                    var seats = OodaSeats.Copy();
                    var waveWires = (int[])oodaSched.waves[w].planes.Clone();
                    var prevKnown = new TurnPlan?[b.Count];
                    for (int l = 0; l < b.Count; l++)
                    {
                        int wi = seats.wireOf[l];
                        int ww = oodaSched.WaveOfWire(wi);
                        if (ww >= 0 && ww < w && oodaRevealWire[wi].HasValue) prevKnown[l] = oodaRevealWire[wi];
                    }

                    oodaAiFor = b;
                    oodaAiWave = w;
                    oodaAiResolveAfter = w >= oodaSched.waves.Length - 1;
                    phase = Phase.Thinking;
                    oodaAiTask = Task.Run(() =>
                    {
                        var resWire = new TurnPlan?[b.Count];
                        Parallel.ForEach(waveWires, wire =>
                        {
                            int l = seats.LocalOf(wire);
                            if (l < 0 || l >= b.Count || b.Out(l) || b.InFormation(l)) return;
                            if (b.side[l] == b.side[0]) return;
                            if (pilots[l] != null) resWire[wire] = pilots[l].PlanAgainst(b, ts, prevKnown);
                        });
                        return resWire;
                    });
                    return;
                }

                if (w + 1 >= oodaSched.waves.Length) FlyTurn(OodaSeats.PlansToLocal(oodaFullWire), oodaPendingOnLead);
                else InitiativeEnterWave(w + 1);
                return;
            }

            // Online: send Ready ping + WavePlansMsg for wave w
            oodaWaitingWave = true;
            oodaWaveSent = true;
            turnTimerActive = false;
            net.Send(Msg.Ready, new ReadyMsg { fight = net.setup.fight, turn = battle.turn, wave = w });

            var wireOrders = new Order[battle.Count];
            for (int l = 0; l < battle.Count; l++) wireOrders[WireOf(l)] = battle.orders[l];
            var shapes = new Formation[battle.flights.Count];
            for (int f = 0; f < shapes.Length; f++) shapes[f] = battle.flights[f].shape;

            var msg = new WavePlansMsg { fight = net.setup.fight, turn = battle.turn, wave = w, plans = myWaveWirePlans, orders = wireOrders, shapes = shapes };
            if (net.IsHost)
            {
                oodaHostWavePlans = msg;
                NetTryAdvanceWave();
            }
            else
            {
                net.Send(Msg.WavePlans, msg);
            }
        }

        /// <summary>Multi-plane check limited strictly to unplanned planes in the current wave.</summary>
        bool AskAboutUnplannedWave()
        {
            if (unplannedAsk != null) { unplannedAsk = null; return false; }
            var missed = new List<int>();
            foreach (int wire in oodaSched.waves[oodaWave].planes)
            {
                int i = LocalOf(wire);
                if (i <= 0 || !MyPlaneEditableNow(i)) continue;
                if (battle.orders[i] == Order.YouControl && !manual.ContainsKey(battle.planes[i])) missed.Add(i);
            }
            if (missed.Count == 0) return false;
            unplannedAsk = missed;
            return true;
        }

        // ---------- Online Multi-Wave Lockstep (Host & Client) ----------

        void NetTryAdvanceWave()
        {
            if (!Online || !net.IsHost || !InitiativeOn || oodaSched == null || oodaWave >= oodaSched.waves.Length) return;
            int w = oodaWave;
            bool hostIn = WaveHasPlayer(w, 0);
            bool friendIn = WaveHasPlayer(w, 1);
            if (hostIn && (oodaHostWavePlans == null || oodaHostWavePlans.turn != battle.turn || oodaHostWavePlans.wave != w)) return;
            if (friendIn && (oodaFriendWavePlans == null || oodaFriendWavePlans.turn != battle.turn || oodaFriendWavePlans.wave != w)) return;

            var knownBeforeWave = KnownManeuversLocal();
            var revealedThisWave = new TurnPlan?[battle.Count];

            foreach (int wire in oodaSched.waves[w].planes)
            {
                int seat = net.seating.seat[wire];
                TurnPlan? chosen = null;
                if (seat == 0 && oodaHostWavePlans != null)
                {
                    chosen = oodaHostWavePlans.plans[wire];
                    if (oodaHostWavePlans.orders != null && wire < oodaHostWavePlans.orders.Length)
                        oodaWireOrders[wire] = oodaHostWavePlans.orders[wire];
                }
                else if (seat == 1 && oodaFriendWavePlans != null)
                {
                    chosen = oodaFriendWavePlans.plans[wire];
                    if (oodaFriendWavePlans.orders != null && wire < oodaFriendWavePlans.orders.Length)
                        oodaWireOrders[wire] = oodaFriendWavePlans.orders[wire];
                }
                else if (seat == Seating.Ai)
                {
                    int l = LocalOf(wire);
                    if (l >= 0 && l < ais.Length && ais[l] != null && !battle.Out(l) && !battle.InFormation(l))
                        chosen = ais[l].PlanAgainst(battle, turnSec, knownBeforeWave);
                }

                if (chosen.HasValue)
                {
                    oodaFullWire[wire] = chosen;
                    var man = OodaInitiative.ManeuverOnly(chosen.Value);
                    oodaRevealWire[wire] = man;
                    revealedThisWave[wire] = man;
                }
            }

            if (oodaHostWavePlans?.shapes != null)
                for (int f = 0; f < oodaShapes.Length && f < oodaHostWavePlans.shapes.Length; f++)
                    if (FlightLeaderSeat(f) == 0) oodaShapes[f] = oodaHostWavePlans.shapes[f];
            if (oodaFriendWavePlans?.shapes != null)
                for (int f = 0; f < oodaShapes.Length && f < oodaFriendWavePlans.shapes.Length; f++)
                    if (FlightLeaderSeat(f) == 1) oodaShapes[f] = oodaFriendWavePlans.shapes[f];

            oodaHostWavePlans = oodaFriendWavePlans = null;
            friendReadyTurn = -1;
            friendReadyWave = -1;

            if (w + 1 < oodaSched.waves.Length)
            {
                net.Send(Msg.WaveReveal, new WaveRevealMsg { fight = net.setup.fight, turn = battle.turn, wave = w, maneuvers = revealedThisWave });
                InitiativeEnterWave(w + 1);
                return;
            }

            var t = new TurnMsg
            {
                fight = net.setup.fight,
                turn = battle.turn,
                turnSec = turnSec,
                plans = (TurnPlan?[])oodaFullWire.Clone(),
                orders = (Order[])oodaWireOrders.Clone(),
                shapes = (Formation[])oodaShapes.Clone(),
            };
            oodaWaitingWave = false;
            oodaWaveSent = false;
            netWaiting = false;
            Lockstep.Apply(battle, net.seating, t);
            FlyTurn(net.seating.PlansToLocal(t.plans), oodaPendingOnLead);
            t.hash = net.seating.Hash(battle);
            net.Send(Msg.Turn, t);
            netTurnsFlown++;
            NetLog($"fight {t.fight} turn {t.turn + 1} flown, hash {t.hash:x16}");
        }

        int FlightLeaderSeat(int f)
        {
            int lead = battle.Leader(f);
            return lead < 0 ? Seating.Ai : net.seating.SeatOf(lead);
        }

        void NetTakeWaveReveal(WaveRevealMsg r)
        {
            if (!InitiativeOn || oodaSched == null || r.turn != battle.turn || r.wave != oodaWave) return;
            if (r.maneuvers != null)
                for (int wire = 0; wire < r.maneuvers.Length && wire < oodaRevealWire.Length; wire++)
                    if (r.maneuvers[wire].HasValue) oodaRevealWire[wire] = r.maneuvers[wire];
            friendReadyTurn = -1;
            friendReadyWave = -1;
            InitiativeEnterWave(r.wave + 1);
        }

        void InitiativeOnNetLost()
        {
            if (!InitiativeOn) return;
            oodaHostWavePlans = oodaFriendWavePlans = null;
            oodaWaitingWave = false;
            oodaWaveSent = false;
            if (oodaSoloSeating == null && battle != null) oodaSoloSeating = new Seating(battle.Count, 0);
            if (phase == Phase.Planning && oodaSched != null && oodaWave < oodaSched.waves.Length)
                InitiativeEnterWave(oodaWave);
        }

        // ---------- OODA Initiative Turn-Order HUD Strip ----------

        /// <summary>How many pips stand at each score on the OODA scale (kept, so drawing it makes no garbage).</summary>
        readonly Dictionary<int, int> oodaPipStack = new Dictionary<int, int>();

        /// <summary>The names over the pips when there are few enough aircraft to name each one (kept between frames).</summary>
        readonly List<(float x, string text, Color colour)> oodaPipNames = new List<(float, string, Color)>(4);

        /// <summary>Up to this many aircraft, each pip on the OODA scale carries its name and score; above it, pips are told apart by colour alone.</summary>
        const int OodaNamedPips = 4;

        /// <summary>Where the top-centre HUD ends (points from the top), so the missile warning and the IR mark go under it, not over it.</summary>
        float topCentreBottom = 8f;

        /// <summary>
        /// The OODA panel at the top centre, below the roster and orders bar. Three things, each said once:
        /// who plans first (one plain line, the thing the score decides), what the score is made of (only the parts that
        /// are helping or hurting now), and the scale with everyone on it.
        /// </summary>
        float DrawInitiativeBarGUI(float sw)
        {
            // Sit cleanly below RosterGUI + OrdersGUI in multi-plane fights, or right at top-center in 1v1!
            float y = ordersBottom > 0 ? ordersBottom + 8f
                : flight.Count >= 2 ? (Online ? 86f : 60f)
                : (Online ? 34f : 10f);
            if (!InitiativeOn || oodaSched == null || oodaSched.waves == null || oodaSched.waves.Length == 0) return y;
            if (phase != Phase.Planning && phase != Phase.Thinking) return y;

            int myWire = WireOf(0);
            OodaScore myOoda = myWire >= 0 && myWire < oodaSched.scores.Length ? oodaSched.scores[myWire] : default;

            var hdr = Kept(small, "Ooda.Hdr4", g =>
            {
                g.alignment = TextAnchor.MiddleCenter;
                g.fontStyle = FontStyle.Bold;
                g.fontSize = 15;
                g.wordWrap = false;
                g.clipping = TextClipping.Overflow;
            });
            var why = Kept(small, "Ooda.Why", g =>
            {
                g.alignment = TextAnchor.MiddleCenter;
                g.fontStyle = FontStyle.Normal;
                g.fontSize = 12;
                g.wordWrap = false;
                g.richText = true;
                g.clipping = TextClipping.Overflow;
            });
            var chipSt = Kept(small, "Ooda.Chip3", g =>
            {
                g.alignment = TextAnchor.MiddleCenter;
                g.fontStyle = FontStyle.Bold;
                g.fontSize = 12;
                g.wordWrap = false;
                g.clipping = TextClipping.Overflow;
            });

            int nWaves = oodaSched.waves.Length;
            int myWave = -1, planners = 0;
            for (int w = 0; w < nWaves; w++)
            {
                planners += oodaSched.waves[w].planes.Length;
                if (myWave < 0 && WaveHasMyPlane(w)) myWave = w;
            }
            bool named = planners <= OodaNamedPips;
            // Compact (a few aircraft, the details shut): one line and the scale with the names on it, nothing else. A
            // click on the panel, like a click on the card at the top left, opens the details: what the score is made
            // of, the waves' numbers, and which end of the scale is which.
            bool compact = named && !Ooda.App.Progress.HudDetail;

            // The one thing the score decides, in plain words: do you choose before the others, or after seeing their moves.
            string who = flight.Count > 1 ? $"{CallSign(0).ToUpperInvariant()} PLANS" : "YOU PLAN";
            string headerText;
            Color headerColor;
            if (oodaWaitingWave) { headerText = "WAITING FOR OPPONENT"; headerColor = ChessAmber; }
            else if (nWaves == 1 || myWave < 0) { headerText = "ALL PLAN AT ONCE  ·  no one sees a move"; headerColor = ChessCream; }
            else if (myWave == nWaves - 1) { headerText = $"{who} LAST  ·  you see their move"; headerColor = ChessGreen; }
            else if (myWave == 0) { headerText = $"{who} FIRST  ·  they see your move"; headerColor = ChessRed; }
            else { headerText = $"{who} {myWave + 1} OF {nWaves}  ·  you see the moves before yours"; headerColor = ChessAmber; }

            // What the score is made of: the base, then only the parts that are helping (green) or hurting (red) now.
            string whyText = $"OODA {myOoda.score} = {OodaInitiative.BaseScore} base";
            bool anyFactor = false;
            var whyParts = oodaWhyParts; whyParts.Clear();
            foreach (var f in myOoda.Factors())
            {
                if (f.value == 0) continue;
                anyFactor = true;
                whyParts.Add((f.name, f.value));
                whyText += $"   <color=#{ColorUtility.ToHtmlStringRGB(FactorColor(f.value))}>{Signed(f.value)} {f.name}</color>";
            }
            if (!anyFactor) whyText += "   (nothing helping or hurting)";

            // The OODA scale: one ruler of scores, low on the left (plans first) to high on the right (plans last, seeing
            // the moves locked in before it). Each aircraft is a pip at its score (yours gold, your side blue, theirs
            // red), stacked where scores tie; each planning wave is a band over the scores it covers, green once locked in,
            // gold when it is yours to plan now, red while the other side plans, dim when still to come. With a few
            // aircraft each pip carries its name and score; with many (16 a side) pips stack, a tall stack folds into a
            // count, and the ruler's numbers and a colour key take the names' place.
            int lo = 100, hi = 5;
            for (int w = 0; w < nWaves; w++) { lo = Mathf.Min(lo, oodaSched.waves[w].score); hi = Mathf.Max(hi, oodaSched.waves[w].maxScore); }
            lo = Mathf.Max(5, lo - 10); hi = Mathf.Min(100, hi + 10);
            while (hi - lo < 40) { if (lo > 5) lo -= 5; if (hi - lo < 40 && hi < 100) hi += 5; if (lo <= 5 && hi >= 100) break; }

            // the lean screen has its own: thin lines on the sky, no box (TurnBattle.OodaStrip.cs)
            // (with wingmen it is a timeline of who plans when, by name)
            if (DuelHudOn && planners >= OodaOrderMin && planners <= OodaOrderMax) return DuelOodaOrder(sw, y, myWave, nWaves, planners, whyParts);
            if (DuelHudOn && compact) return DuelOodaStrip(sw, y, myWave, nWaves, lo, hi, whyParts);

            float panelW = compact ? Mathf.Max(380f, hdr.CalcSize(new GUIContent(headerText)).x + 28f)
                                   : Mathf.Max(560f, hdr.CalcSize(new GUIContent(headerText)).x + 28f, why.CalcSize(new GUIContent(whyText)).x + 28f);
            float panelH = compact ? 66f : named ? 112f : 126f;
            float px = (sw - panelW) * 0.5f;
            if (y < 235f && px < 432f) px = Mathf.Min(432f, sw - panelW - 12f);

            Rect panel = new Rect(px, y, panelW, panelH);
            guiRects.Add(panel);
            if (DuelHudOn) HudFrame(panel); else DrawChessCard(panel);   // green-edged like the rest of the head-up display
            if (named && GUI.Button(panel, GUIContent.none, GUIStyle.none)) Ooda.App.Progress.HudDetail = !Ooda.App.Progress.HudDetail;

            hdr.normal.textColor = headerColor;
            GUI.Label(new Rect(px + 8f, y + 5f, panelW - 16f, 20f), headerText, hdr);
            why.normal.textColor = ChessMuted;
            if (!compact) GUI.Label(new Rect(px + 8f, y + 25f, panelW - 16f, 16f), whyText, why);

            float rx = px + 22f, rw = panelW - 44f, bandTop = compact ? y + 14f : y + 44f, baseY = compact ? y + 57f : y + 90f;
            float X(int score) => rx + (score - lo) / (float)Mathf.Max(1, hi - lo) * rw;

            // the waves' bands, with their order and state on top
            for (int w = 0; w < nWaves; w++)
            {
                var wave = oodaSched.waves[w];
                bool done = w < oodaWave, active = w == oodaWave, hasMine = WaveHasMyPlane(w);
                Color c = done ? ChessGreen : active && hasMine && !oodaWaitingWave ? ChessGold : active ? ChessRed : ChessPanelEdge;
                float x0 = X(wave.score) - 9f, x1 = X(wave.maxScore) + 9f;
                Fill(new Rect(x0, bandTop + 14f, x1 - x0, baseY - bandTop - 14f), new Color(c.r, c.g, c.b, active ? 0.22f : 0.10f));
                Fill(new Rect(x0, bandTop + 14f, x1 - x0, 2f), new Color(c.r, c.g, c.b, active ? 1f : 0.6f));
                string badge = done ? "done" : active ? (hasMine && !oodaWaitingWave ? "NOW" : "planning") : "next";
                chipSt.normal.textColor = active ? c : done ? ChessGreen : ChessMuted;
                if (!compact) GUI.Label(new Rect((x0 + x1) / 2 - 50f, bandTop - 1f, 100f, 15f), $"{w + 1} {badge}", chipSt);
            }

            // the ruler: a tick every 5, and (when the pips carry no names) a number every 10
            Fill(new Rect(rx, baseY, rw, 1.5f), new Color(ChessCream.r, ChessCream.g, ChessCream.b, 0.7f));
            var tickSt = Kept(small, "Ooda.Tick", g => { g.alignment = TextAnchor.UpperCenter; g.fontSize = 10; g.wordWrap = false; g.clipping = TextClipping.Overflow; });
            tickSt.normal.textColor = ChessMuted;
            for (int s = (lo + 4) / 5 * 5; s <= hi; s += 5)
            {
                bool ten = s % 10 == 0;
                Fill(new Rect(X(s) - 0.5f, baseY, 1f, ten ? 5f : 3f), new Color(ChessCream.r, ChessCream.g, ChessCream.b, ten ? 0.8f : 0.45f));
                if (ten && !named) GUI.Label(new Rect(X(s) - 14f, baseY + 4f, 28f, 12f), s.ToString(), tickSt);
            }

            // the pips: everyone planning this turn, at their score, stacked where they tie
            var stack = oodaPipStack;
            stack.Clear();
            oodaPipNames.Clear();
            float pip = named ? 10f : 8f;
            const float gap = 2f;
            const int maxStack = 4;
            for (int w = 0; w < nWaves; w++)
                foreach (int wire in oodaSched.waves[w].planes)
                {
                    int l = LocalOf(wire);
                    if (l < 0 || l >= battle.Count || wire < 0 || wire >= oodaSched.scores.Length) continue;
                    int s = oodaSched.scores[wire].score;
                    stack.TryGetValue(s, out int k);
                    stack[s] = k + 1;
                    float cx = X(s);
                    if (k >= maxStack) continue;   // counted, drawn as "+n" over the stack below
                    bool mine = l == 0, ours = battle.side[l] == battle.side[0];
                    Color pc = mine ? ChessGold : ours ? new Color(0.45f, 0.72f, 1f, 1f) : ChessRed;
                    var pr = new Rect(cx - pip / 2, baseY - 3f - (k + 1) * (pip + gap), pip, pip);
                    Fill(pr, pc);
                    if (mine)
                    {
                        Fill(new Rect(pr.x - 1.5f, pr.y - 1.5f, pr.width + 3f, 1.5f), ChessCream);
                        Fill(new Rect(pr.x - 1.5f, pr.yMax, pr.width + 3f, 1.5f), ChessCream);
                    }
                    if (named)
                    {
                        // kept in order from left to right, so names that would run into each other can be moved apart
                        string text = $"{(mine ? "YOU" : ours ? CallSign(l).ToUpperInvariant() : EnemyName(l).ToUpperInvariant())} {s}";
                        int at = oodaPipNames.Count;
                        while (at > 0 && oodaPipNames[at - 1].x > cx) at--;
                        oodaPipNames.Insert(at, (cx, text, pc));
                    }
                }
            foreach (var kv in stack)
                if (kv.Value > maxStack)
                {
                    tickSt.normal.textColor = ChessCream;
                    GUI.Label(new Rect(X(kv.Key) - 14f, baseY - 3f - (maxStack + 1) * (pip + gap) - 2f, 28f, 12f), $"+{kv.Value - maxStack}", tickSt);
                }

            // the names: each over its pip, moved right when the one before it is in the way
            if (named)
            {
                var nameSt = Kept(small, "Ooda.PipName", g => { g.alignment = TextAnchor.MiddleLeft; g.fontStyle = FontStyle.Bold; g.fontSize = 12; g.wordWrap = false; g.clipping = TextClipping.Overflow; });
                float nameY = baseY - 3f - (pip + gap) - 17f, prevRight = px + 4f;
                foreach (var n in oodaPipNames)
                {
                    float nw = nameSt.CalcSize(new GUIContent(n.text)).x;
                    float nx = Mathf.Max(n.x - nw / 2, prevRight);
                    nameSt.normal.textColor = n.colour;
                    GUI.Label(new Rect(nx, nameY, nw + 4f, 15f), n.text, nameSt);
                    prevRight = nx + nw + 8f;
                }
            }

            // which end is which, and (only when the pips carry no names) what the colours mean, on a row of its own
            if (compact) return y + panelH + 6f;
            var endSt = Kept(small, "Ooda.Ends", g => { g.fontSize = 10; g.wordWrap = false; g.clipping = TextClipping.Overflow; });
            endSt.normal.textColor = ChessMuted;
            float endY = named ? baseY + 5f : y + panelH - 16f;
            endSt.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(rx, endY, 120f, 14f), "< PLANS FIRST", endSt);
            endSt.alignment = TextAnchor.MiddleRight;
            GUI.Label(new Rect(rx + rw - 120f, endY, 120f, 14f), "PLANS LAST >", endSt);
            if (!named)
            {
                endSt.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(rx + 124f, endY, rw - 248f, 14f), "gold you · blue friends · red bandits", endSt);
            }

            return y + panelH + 6f;
        }
    }
}
