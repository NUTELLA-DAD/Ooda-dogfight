// The Quest mixed reality mode ("dogfight chess"): the turn battle played as a miniature in the player's own room, seen
// through passthrough. Compiled only with the OODA_QUEST scripting define, which goes on once Meta's XR Core SDK and MR
// Utility Kit (MRUK) are in the project, so the Windows game builds as before without them.
//
// How it works:
//  - MRUK loads the room the player scanned in Space Setup. Its floor outline, ceiling and furniture become a Room
//    (Turn/Core/RoomArena.cs: tables are slabs to fly under, everything else is solid to the floor, the walls and the
//    ceiling close it in) and RoomArena.Activate makes it the battle's ground, obstacles and clouds.
//  - The player becomes a giant: the camera rig is scaled up by the arena's ratio (about 1:1,000), so the battle keeps
//    its own frame and sizes (metres, feet, the flight model untouched) and the room lines up with it through passthrough.
//    One room metre is ratio metres of sky; a 3 s turn at 300 kt is about half a metre across the carpet.
//  - Aircraft at true scale would be a centimetre long, so each one is drawn pieceScale times bigger (a chess piece).
//  - The island, the sea and the sky are switched off (hideInRoom) and the camera clears to see-through for passthrough.
#if OODA_QUEST
using System.Collections;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using Ooda.Turn;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Quest
{
    [DefaultExecutionOrder(-1000)]
    public class QuestRoomMode : MonoBehaviour
    {
        [Tooltip("The camera rig's root (OVRCameraRig or the XR Origin): scaled up so the player is a giant over the miniature sky.")]
        public Transform rig;
        [Tooltip("The eye camera, for its clip planes and see-through clear.")]
        public Camera eye;
        [Tooltip("The island, the sea, the sky dome and anything else that should not show in the room.")]
        public GameObject[] hideInRoom;
        [Tooltip("How many times bigger than true scale the aircraft are drawn, so they read as pieces on the board.")]
        public float pieceScale = 8f;
        [Tooltip("How many clouds to hang in the room for cover.")]
        public int clouds = 3;
        [Tooltip("Metres of sky per room metre. 0 fits the room (between 1:600 and 1:1,500).")]
        public float ratio = 0f;
        [Tooltip("A cloud puff's look (a soft white, lit). Spheres are used if none is set.")]
        public Material cloudMaterial;
        [Tooltip("Draw the room's furniture boxes as faint outlines (for checking the scan).")]
        public bool showSolids;

        public RoomArena Arena { get; private set; }
        readonly List<GameObject> made = new List<GameObject>();

        void Awake()
        {
            if (MRUK.Instance == null) { Debug.LogWarning("OODA Quest: no MRUK in the scene; staying on the island."); enabled = false; return; }
            MRUK.Instance.RegisterSceneLoadedCallback(OnSceneLoaded);
        }

        void OnDestroy() { RoomArena.Deactivate(); }

        void OnSceneLoaded()
        {
            var mr = MRUK.Instance.GetCurrentRoom();
            if (mr == null) { Debug.LogWarning("OODA Quest: no room scanned. Run Space Setup on the headset."); return; }
            var room = ReadRoom(mr, out Vector3 origin);
            Arena = new RoomArena(room, ratio, clouds);
            Arena.Activate();
            Debug.Log($"OODA Quest: room {room.floor.Count} corners, {room.boxes.Count} pieces, 1:{Arena.ratio:F0}, start run {Arena.runM:F2} m, {Arena.CloudCount} clouds");

            foreach (var g in hideInRoom) if (g != null) g.SetActive(false);
            BecomeGiant(origin);
            HangClouds();
            if (showSolids) DrawSolids();
            var battle = FindFirstObjectByType<TurnBattle>();
            if (battle != null) battle.Restart();   // it may have begun over the island before the scan came in
            StartCoroutine(Pieces());
        }

        /// <summary>
        /// The scanned room in room metres: x right, y forward, z up, from a floor point under the room's middle. Read with the
        /// rig still at its true size (MRUK's anchors are placed in the world as the rig stands).
        /// </summary>
        static Room ReadRoom(MRUKRoom mr, out Vector3 origin)
        {
            var bounds = mr.GetRoomBounds();
            float floorY = mr.FloorAnchor != null ? mr.FloorAnchor.transform.position.y : bounds.min.y;
            float ceilY = mr.CeilingAnchor != null ? mr.CeilingAnchor.transform.position.y : bounds.max.y;
            origin = new Vector3(bounds.center.x, floorY, bounds.center.z);
            var o = origin;
            var room = new Room { ceilingM = Mathf.Max(1.5f, ceilY - floorY) };
            foreach (var p in mr.GetRoomOutline()) room.floor.Add((p.x - o.x, p.z - o.z));

            foreach (var a in mr.Anchors)
            {
                if (a.VolumeBounds is not Bounds vb) continue;   // planes (walls, floor, art, doors) aren't pieces
                if (a.HasAnyLabel(MRUKAnchor.SceneLabels.FLOOR | MRUKAnchor.SceneLabels.CEILING | MRUKAnchor.SceneLabels.WALL_FACE |
                                  MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE |
                                  MRUKAnchor.SceneLabels.GLOBAL_MESH)) continue;
                var t = a.transform;
                Vector3 mid = t.TransformPoint(vb.center);
                // the box's size in the world: a volume's local axes are its own (scaled by the anchor), up is the anchor's z or y
                Vector3 size = Vector3.Scale(vb.size, t.lossyScale);
                Vector3 fwd = t.forward, right = t.right, up = t.up;
                // MRUK volumes stand with their local z up or y up depending on the version: take whichever axis is nearest the world's up
                float hx, hy, hz; Vector3 ax;
                if (Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > Mathf.Abs(Vector3.Dot(up, Vector3.up)))
                { hz = Mathf.Abs(size.z); hx = Mathf.Abs(size.x); hy = Mathf.Abs(size.y); ax = right; }
                else
                { hz = Mathf.Abs(size.y); hx = Mathf.Abs(size.x); hy = Mathf.Abs(size.z); ax = right; }
                float yaw = Mathf.Atan2(ax.z, ax.x) * Mathf.Rad2Deg;   // anticlockwise from east, seen from above
                bool table = a.HasAnyLabel(MRUKAnchor.SceneLabels.TABLE);
                room.boxes.Add(new RoomBox
                {
                    kind = table ? RoomThing.Table : RoomThing.Solid,
                    label = a.Label.ToString(),
                    x = mid.x - o.x, y = mid.z - o.z, z = mid.y - floorY,
                    sx = hx, sy = hy, sz = hz,
                    yawDeg = -yaw,   // the room's yaw is clockwise from north (the box's x axis from east)
                });
            }
            return room;
        }

        /// <summary>Scale the rig up by the ratio about the room's floor point, so room metres become ratio metres of the battle's sky.</summary>
        void BecomeGiant(Vector3 origin)
        {
            if (rig == null) { Debug.LogWarning("OODA Quest: no rig set; the room isn't scaled."); return; }
            float k = (float)Arena.ratio;
            // the room's floor point lands on the battle's origin (the room frame's x, y map to the battle's east, north)
            // (with the rig unturned at scale 1, a tracked point p sits at rig + local; scaled by k it sits at rig' + k local,
            // which is (p - origin) k when rig' = (rig - origin) k)
            rig.localScale = Vector3.one * k;
            rig.position = (rig.position - origin) * k;
            if (eye != null)
            {
                eye.nearClipPlane = 0.05f * k;           // 5 cm from the eye, in the room
                eye.farClipPlane = Mathf.Max(eye.farClipPlane, 30f * k);
                eye.clearFlags = CameraClearFlags.SolidColor;
                eye.backgroundColor = new Color(0, 0, 0, 0);   // see-through: passthrough shows round the battle
            }
        }

        void HangClouds()
        {
            float k = (float)Arena.ratio;
            foreach (var f in Arena.Puffs)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(g.GetComponent<Collider>());
                g.name = $"RoomCloud {f.cloud}";
                g.transform.position = new Vector3((float)f.x, (float)f.z, (float)f.y) * k;
                g.transform.localScale = new Vector3(2f, 1.6f, 2f) * (float)f.r * k;
                if (cloudMaterial != null) g.GetComponent<Renderer>().sharedMaterial = cloudMaterial;
                made.Add(g);
            }
        }

        void DrawSolids()
        {
            float k = (float)Arena.ratio;
            foreach (var b in Arena.room.boxes)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(g.GetComponent<Collider>());
                g.name = "RoomPiece " + b.label;
                float h = b.kind == RoomThing.Table ? 0.05f : (float)b.sz, mid = b.kind == RoomThing.Table ? (float)b.TopM - 0.025f : (float)b.z;
                g.transform.position = new Vector3((float)b.x, mid, (float)b.y) * k;
                g.transform.rotation = Quaternion.Euler(0, (float)b.yawDeg, 0);
                g.transform.localScale = new Vector3((float)b.sx, h, (float)b.sy) * k;
                made.Add(g);
            }
        }

        /// <summary>The aircraft as pieces: pieceScale times their true size, kept so as new ones come in (wingmen, a restart).</summary>
        IEnumerator Pieces()
        {
            var wait = new WaitForSeconds(0.5f);
            while (enabled)
            {
                foreach (var v in FindObjectsByType<TurnAircraftView>(FindObjectsSortMode.None))
                    if (v.transform.localScale.x != pieceScale) v.transform.localScale = Vector3.one * pieceScale;
                yield return wait;
            }
        }
    }
}
#endif
