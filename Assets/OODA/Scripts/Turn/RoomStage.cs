using System.Collections;
using System.Collections.Generic;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// The room preview's stage (TurnBattle.Room): the island switched off, the sample room drawn at the arena's scale (the
    /// walls as a dollhouse shell you see into from any side, the floor, the furniture, the clouds), the fog off, the
    /// camera stood back like someone standing at the room's edge, and the aircraft and their ghosts drawn bigger the
    /// further they are from the camera (up to pieceMax times), so they read as pieces on the board from across the room
    /// and as aircraft close up. Made at run time; nothing in the scene changes.
    /// </summary>
    public class RoomStage : MonoBehaviour
    {
        public float pieceMax = 16f;
        /// <summary>Within this far of the camera (m) an aircraft is its true size; further away it grows with the distance.</summary>
        public float pieceNearM = 350f;
        /// <summary>On the headset, through passthrough: the real room is there, so only the clouds are drawn (no walls, floor or furniture) and the camera is the player's own head.</summary>
        public bool passthrough;

        TurnBattle battle;
        RoomArena arena;
        Transform root;
        readonly List<GameObject> hidden = new List<GameObject>();
        readonly List<GameObject> pieces = new List<GameObject>();
        readonly Dictionary<GameObject, Vector3> trueScale = new Dictionary<GameObject, Vector3>();
        readonly List<Material> mats = new List<Material>();
        bool keptFog;

        static readonly string[] World =
        {
            "Town", "Forest", "River", "River bridges", "Clouds", "Sea", "Railway", "Farmhouses", "Air hazards", "Roads",
            "Foothills", "Flak", "Train", "Lakes", "Village", "Alps", "Mountains", "Toon clouds", "East Lands", "Skyline City",
        };

        public void Init(TurnBattle b, RoomArena a) { battle = b; arena = a; }

        IEnumerator Start()
        {
            keptFog = RenderSettings.fog;
            RenderSettings.fog = false;   // 7 km of room would fade into the haze
            HideWorld();
            BuildRoom();
            if (!passthrough) StandBack();
            yield return new WaitForSeconds(1f);
            HideWorld();   // anything the island put up a moment late
            for (int i = 0; i < 4 && !passthrough; i++)   // what the view is doing, for checking the preview from the log
            {
                var tc = battle != null ? battle.RoomCamera : null;
                if (tc != null && tc.player != null)
                    Debug.Log($"OODA: room view {tc.focus}, orbit {tc.distance:F0} m (home {tc.homeDistance:F0}, max {tc.maxDistance:F0}), camera {Vector3.Distance(tc.transform.position, tc.player.position):F0} m from the plane at {tc.transform.position.y / K:F2} room m up, plane drawn x{tc.player.localScale.x:F1}");
                yield return new WaitForSeconds(5f);
            }
        }

        void OnDestroy()
        {
            RenderSettings.fog = keptFog;
            foreach (var m in mats) if (m != null) Destroy(m);
            if (root != null) Destroy(root.gameObject);
            if (RoomArena.Active == arena) RoomArena.Deactivate();
        }

        // ---------- the island off ----------

        void HideWorld()
        {
            foreach (var g in gameObject.scene.GetRootGameObjects())
            {
                if (g == null || !g.activeSelf || root != null && g == root.gameObject) continue;
                if (g.GetComponentInChildren<TurnBattle>(true) != null || g.GetComponentInChildren<Camera>(true) != null ||
                    g.GetComponentInChildren<Light>(true) != null || g.GetComponentInChildren<TurnAircraftView>(true) != null) continue;
                bool world = System.Array.IndexOf(World, g.name) >= 0 || g.GetComponentInChildren<Terrain>(true) != null
                             || g.GetComponentInChildren<HazardMarkers>(true) != null || g.GetComponentInChildren<Ooda.Fx.Forest>(true) != null
                             || g.GetComponentInChildren<Ooda.Fx.IslandDress>(true) != null || g.GetComponentInChildren<Ooda.Fx.IslandSights>(true) != null
                             || g.GetComponentInChildren<Ooda.Fx.RailTrain>(true) != null || g.GetComponentInChildren<Ooda.Fx.CityScape>(true) != null
                             || g.GetComponentInChildren<Ooda.Fx.EastlandScape>(true) != null || g.GetComponentInChildren<Ooda.Fx.CastleScape>(true) != null;
                if (!world) continue;
                g.SetActive(false);
                hidden.Add(g);
            }
        }

        // ---------- the room ----------

        float K => (float)arena.ratio;
        Vector3 W(double x, double y, double z) => new Vector3((float)x, (float)z, (float)y) * K;

        Material Mat(Color c, float smooth = 0.15f)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            mats.Add(m);
            return m;
        }

        void BuildRoom()
        {
            root = new GameObject("Room preview").transform;
            var room = arena.room;
            room.Bounds(out double x0, out double y0, out double x1, out double y1);
            if (passthrough) { Clouds(); return; }

            // the floor: a carpet over the room's bounds (the walls hide what is outside them)
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Place(floor, "Floor", W((x0 + x1) / 2, (y0 + y1) / 2, -0.01), Quaternion.identity, new Vector3((float)(x1 - x0) + 0.1f, 0.02f, (float)(y1 - y0) + 0.1f) * K, Mat(new Color(0.55f, 0.47f, 0.40f)));
            floor.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // the walls: inward-facing, so from outside the near ones vanish and you look in as into a dollhouse
            var shell = new GameObject("Walls", typeof(MeshFilter), typeof(MeshRenderer));
            shell.transform.SetParent(root, false);
            shell.GetComponent<MeshFilter>().sharedMesh = WallMesh(room);
            var wr = shell.GetComponent<MeshRenderer>();
            wr.sharedMaterial = Mat(new Color(0.86f, 0.84f, 0.78f));
            wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            foreach (var b in room.boxes) Furniture(b);
            Clouds();
        }

        void Clouds()
        {
            foreach (var f in arena.Puffs)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Place(g, $"Cloud {f.cloud}", W(f.x, f.y, f.z), Quaternion.identity, new Vector3(2f, 1.7f, 2f) * (float)f.r * K, cloudMat ??= Mat(new Color(0.97f, 0.97f, 1f), 0f));
                g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        Material cloudMat;

        void Furniture(RoomBox b)
        {
            var rot = Quaternion.Euler(0, (float)b.yawDeg, 0);
            if (b.kind == RoomThing.Table)
            {
                var wood = Mat(new Color(0.55f, 0.36f, 0.20f), 0.35f);
                const double slab = 0.05, leg = 0.05;
                Place(GameObject.CreatePrimitive(PrimitiveType.Cube), "Table top", W(b.x, b.y, b.TopM - slab / 2), rot, new Vector3((float)b.sx, (float)slab, (float)b.sy) * K, wood);
                double legH = b.TopM - slab, t = b.yawDeg * Mathf.Deg2Rad, c = System.Math.Cos(t), s = System.Math.Sin(t);
                for (int i = 0; i < 4; i++)
                {
                    double u = (i % 2 == 0 ? -1 : 1) * (b.sx / 2 - leg), v = (i < 2 ? -1 : 1) * (b.sy / 2 - leg);
                    double lx = b.x + u * c + v * s, ly = b.y - u * s + v * c;   // the box's frame to the room's (yaw clockwise)
                    Place(GameObject.CreatePrimitive(PrimitiveType.Cube), "Table leg", W(lx, ly, legH / 2), rot, new Vector3((float)leg, (float)legH, (float)leg) * K, wood);
                }
                return;
            }
            Color col = b.label == "COUCH" ? new Color(0.36f, 0.42f, 0.52f) : b.label == "BED" ? new Color(0.80f, 0.78f, 0.70f)
                      : b.label == "STORAGE" ? new Color(0.48f, 0.33f, 0.22f) : new Color(0.6f, 0.6f, 0.6f);
            Place(GameObject.CreatePrimitive(PrimitiveType.Cube), b.label ?? "Piece", W(b.x, b.y, b.z), rot, new Vector3((float)b.sx, (float)b.sz, (float)b.sy) * K, Mat(col));
        }

        void Place(GameObject g, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material m)
        {
            g.name = name;
            var c = g.GetComponent<Collider>(); if (c != null) Destroy(c);   // the battle's own shapes are the solid ones
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(pos, rot);
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }

        Mesh WallMesh(Room room)
        {
            var v = new List<Vector3>(); var tris = new List<int>();
            int n = room.floor.Count;
            double area = 0;
            for (int i = 0, j = n - 1; i < n; j = i++) area += room.floor[j].x * room.floor[i].y - room.floor[i].x * room.floor[j].y;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var (ax, ay) = room.floor[j]; var (bx, by) = room.floor[i];
                // the inward normal (in the room's x, y): left of a to b when the outline runs anticlockwise
                double nx = -(by - ay), ny = bx - ax;
                if (area < 0) { nx = -nx; ny = -ny; }
                Vector3 a0 = W(ax, ay, 0), b0 = W(bx, by, 0), a1 = W(ax, ay, room.ceilingM), b1 = W(bx, by, room.ceilingM);
                Vector3 inward = new Vector3((float)nx, 0, (float)ny);
                int k = v.Count;
                v.Add(a0); v.Add(b0); v.Add(b1); v.Add(a1);
                // Unity's front face winds clockwise as seen: pick the order whose normal points into the room
                if (Vector3.Dot(Vector3.Cross(b0 - a0, a1 - a0), inward) > 0) { tris.AddRange(new[] { k, k + 1, k + 3, k + 1, k + 2, k + 3 }); }
                else { tris.AddRange(new[] { k, k + 3, k + 1, k + 1, k + 3, k + 2 }); }
            }
            var m = new Mesh { name = "Room walls" };
            m.SetVertices(v); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ---------- the view ----------

        /// <summary>The camera stood back over the whole fight, as if standing at the edge of the room, able to back off across it.</summary>
        void StandBack()
        {
            var cam = battle != null ? battle.RoomCamera : null;
            if (cam == null) return;
            cam.maxDistance = Mathf.Max(cam.maxDistance, 10f * K);
            cam.homeDistance = cam.distance = 4.8f * K;   // the whole room in view, the fight in the middle of it
            cam.homePitch = cam.pitch = 42f;
            cam.framingLift = -0.12f;   // the fight sits a little above the middle of the view, clear of the cockpit panel along the bottom
            cam.focus = TurnCamera.Focus.Both;
            cam.Snap();
            if (cam.Cam.farClipPlane < 20f * K) cam.Cam.farClipPlane = 20f * K;
        }

        void LateUpdate()
        {
            if (battle == null) return;
            var cam = passthrough ? Camera.main : battle.RoomCamera != null ? battle.RoomCamera.Cam : Camera.main;
            if (cam == null) return;
            battle.RoomPieces(pieces);
            Vector3 eye = cam.transform.position;
            foreach (var g in pieces)
            {
                if (!trueScale.TryGetValue(g, out var s0)) trueScale[g] = s0 = g.transform.localScale;
                float d = Vector3.Distance(eye, g.transform.position);
                float k = Mathf.Clamp(d / pieceNearM, 1f, pieceMax);
                g.transform.localScale = s0 * k;
            }
        }
    }
}
