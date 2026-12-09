using System.Collections.Generic;
using Ooda.Flight;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The room preview on the PC: the Quest mode's "dogfight chess" (Turn/Core/RoomArena.cs) without a headset. The
    /// dogfight is fought in a sample room (RoomArena.Preview, set by the title's Room button or -room), drawn at the
    /// room's scale: one room metre is about 1,400 m of sky, so the couch is a 1 km mesa and the coffee table a deck you
    /// can fly under. RoomStage draws the room and keeps the aircraft readable as pieces when the camera stands back.
    /// </summary>
    public partial class TurnBattle
    {
        RoomStage roomStage;

        /// <summary>Called first thing in Start: a room preview asked for puts the room on before the battle is built.</summary>
        void RoomStart()
        {
            if (RoomArena.Preview == null) { if (RoomArena.Active != null && FindFirstObjectByType<RoomStage>() == null) RoomArena.Deactivate(); return; }
            var arena = new RoomArena(RoomArena.Preview);
            arena.Activate();
            mission = Mission.Dogfight;
            roomStage = gameObject.AddComponent<RoomStage>();
            roomStage.Init(this, arena);
            Debug.Log($"OODA: room preview, 1:{arena.ratio:F0}, the start along {arena.runM:F1} m of the room, {arena.CloudCount} clouds");
        }

        /// <summary>Everything drawn as an aircraft: the planes in the fight and their ghosts.</summary>
        internal void RoomPieces(List<GameObject> into)
        {
            into.Clear();
            if (views != null) foreach (var v in views) if (v != null) into.Add(v.gameObject);
            if (holos != null) foreach (var h in holos) if (h != null) into.Add(h);
            if (spreadHolos != null) foreach (var h in spreadHolos) if (h != null) into.Add(h);
            if (holoMine != null) into.Add(holoMine);
            if (holoTheirs != null) into.Add(holoTheirs);
        }

        internal TurnCamera RoomCamera => view;

        // ---------- hands on the board (the Quest's controls, Quest/QuestControls.cs) ----------

        /// <summary>Planning a turn: the controls may steer, set the throttle and fly it.</summary>
        internal bool RoomPlanning => phase == Phase.Planning && battle != null && battle.Count > 0 && !battle.Out(0);

        /// <summary>Your plane, where it is now (world, Unity metres).</summary>
        internal Vector3 RoomPlanePos => battle != null && battle.Count > 0 ? UnityFrame.Pos(battle.planes[0].state.pos) : Vector3.zero;

        /// <summary>Point the nose at a spot in the world (your hand): the flight path wanted at the end of the turn runs from your plane toward it, kept inside what it can reach.</summary>
        internal void RoomAimAt(Vector3 world)
        {
            if (!RoomPlanning) return;
            Vector3 d = world - RoomPlanePos;
            if (d.sqrMagnitude < 1f) return;
            SetAim(UnityFrame.Dir(d.normalized).Normalized);
        }

        /// <summary>Straight ahead, as X does.</summary>
        internal void RoomStraight() { if (RoomPlanning) SetAim(env.fwd); }

        /// <summary>Open or close the throttle by this much a second (as Shift and Ctrl do).</summary>
        internal void RoomThrottle(float perSec, float dt)
        {
            if (!RoomPlanning || Mathf.Abs(perSec) < 0.05f) return;
            plan.throttle = System.Math.Max(0, System.Math.Min(1, plan.throttle + perSec * 0.6 * dt));
            dirty = true;
        }

        /// <summary>A burst where the rounds are predicted to hit (F).</summary>
        internal void RoomFire() { if (RoomPlanning) FireAtPredicted(); }

        /// <summary>Fly the turn (Enter).</summary>
        internal void RoomFly() { if (RoomPlanning) Commit(); }

        /// <summary>The fight is over: fly again.</summary>
        internal bool RoomOver => phase == Phase.Over;
    }
}
