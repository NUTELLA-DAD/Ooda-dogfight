using System.Collections.Generic;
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
    }
}
