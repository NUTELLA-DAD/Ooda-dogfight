using System;
using System.Collections.Generic;
using Ooda.Flight.Core;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.UI
{
    /// <summary>
    /// Interactive 3D Tactical "Chess Board" view built on the squadron briefing's wooden table:
    /// lays an 8x8 square tactical grid across the tabletop and stands rough tabletop miniature models of the actual
    /// selected aircraft (instantiated from craftPrefabs / bomberPrefabs and stripped to sculpted matte miniatures)
    /// atop vertical altitude rods. Players can click and drag ANY piece freely anywhere on the board, change individual
    /// heights and compass headings, or snap back to any preset start geometry; right-dragging (or dragging empty space)
    /// orbits the 3D camera around the board.
    /// </summary>
    public partial class BriefingStage
    {
        public bool ChessBoardUp => chessRoot != null;

        /// <summary>Runtime handle for one miniature aircraft standing on the 3D Chess Board.</summary>
        public struct ChessPieceInfo
        {
            public bool ours;
            public int index;
            public bool bomber;
            public string label;
            public double altFt;
            public float headingDeg;
            public Vector3 footLocal;
            public Vector3 topLocal;
            public Vector3 footWorld;
            public Vector3 topWorld;
            public Transform holder;
            public Transform disc;
            public Transform rod;
            public Transform model;
            public Transform rangeRing;
        }

        Transform chessRoot, chessPieces, chessSelRing;
        GameObject chessQuad;
        Texture2D chessTex, chessRoughTex;
        Material chessBlue, chessRed, chessGold, chessDarkMini, chessRod, chessRing, chessSelMat;
        string chessKey;
        float chessOrbitDeg = 18f, chessTiltDeg = 36f;
        Vector3 chessOurLeadWorld, chessTheirLeadWorld;
        bool chessHasLeads;
        double chessOurAltFt, chessTheirAltFt;
        double chessAltLo, chessAltHi;
        readonly List<ChessPieceInfo> chessPieceList = new List<ChessPieceInfo>();

        bool chessHasSel;
        bool chessSelOurs;
        int chessSelIdx;

        // Uniform horizontal scale so the 8x8 square board maps cleanly to ±DogfightSetup.BoardMaxFt (±7,000 ft)
        // with zero jumping or rescaling when the user drags a piece near the edge of the board.
        float ChessBoardHalfM => MapD * 0.44f;   // 1.485 m half-side -> 2.97 m square 8x8 board centred on the 5.4 x 3.375 m table
        float ChessScaleMPerFt => ChessBoardHalfM / DogfightSetup.BoardMaxFt;
        const float ChessMaxRodH = 1.65f;        // tallest altitude rod above the tabletop, m
        const float ChessMinRodH = 0.22f;        // lowest altitude rod above the tabletop, m

        public double ChessOurAltFt => chessOurAltFt;
        public double ChessTheirAltFt => chessTheirAltFt;
        public bool ChessHasLeads => chessHasLeads;
        public Vector3 ChessOurLeadScreen() => OnScreen(chessOurLeadWorld);
        public Vector3 ChessTheirLeadScreen() => OnScreen(chessTheirLeadWorld);
        public int ChessPieceCount => chessPieceList.Count;
        public ChessPieceInfo GetChessPiece(int k) => chessPieceList[k];

        public bool TryGetChessPiece(bool oursSide, int idx, out ChessPieceInfo info)
        {
            for (int i = 0; i < chessPieceList.Count; i++)
                if (chessPieceList[i].ours == oursSide && chessPieceList[i].index == idx) { info = chessPieceList[i]; return true; }
            info = default;
            return false;
        }

        /// <summary>Rotate the 3D Chess Board camera around the table when the user drags horizontally/vertically.</summary>
        public void OrbitChessBoard(float dYawDeg, float dPitchDeg)
        {
            chessOrbitDeg = Mathf.Repeat(chessOrbitDeg + dYawDeg + 180f, 360f) - 180f;
            chessTiltDeg = Mathf.Clamp(chessTiltDeg + dPitchDeg, 16f, 70f);
            PlaceChessCamera();
        }

        public void ResetChessOrbit()
        {
            chessOrbitDeg = 18f;
            chessTiltDeg = 36f;
            PlaceChessCamera();
        }

        /// <summary>Highlight the currently selected chess piece with a glowing brass selection ring on the board.</summary>
        public void SetSelectedChessPiece(bool hasSelection, bool oursSide, int idx)
        {
            chessHasSel = hasSelection;
            chessSelOurs = oursSide;
            chessSelIdx = idx;
            UpdateSelectionRing();
        }

        void UpdateSelectionRing()
        {
            if (chessSelRing == null) return;
            if (!chessHasSel || !TryGetChessPiece(chessSelOurs, chessSelIdx, out var p))
            {
                chessSelRing.gameObject.SetActive(false);
                return;
            }
            chessSelRing.gameObject.SetActive(true);
            chessSelRing.localPosition = p.footLocal + Vector3.up * 0.018f;
            float r = p.bomber ? 0.30f : 0.22f;
            chessSelRing.localScale = new Vector3(r, 1f, r);
        }

        /// <summary>Hit-test every 3D miniature plane and its base chess token in GUI pixels; returns true if a piece was clicked.</summary>
        public bool PickChessPiece(Vector2 guiMouse, float guiScale, out bool oursSide, out int idx)
        {
            oursSide = true;
            idx = 0;
            if (chessRoot == null || Cam == null) return false;
            float best = 46f;   // forgiving click radius in 1280x720 scaled GUI pixels
            bool found = false;
            for (int i = 0; i < chessPieceList.Count; i++)
            {
                var p = chessPieceList[i];
                Vector3 topS = OnScreen(p.topWorld);
                Vector3 footS = OnScreen(p.footWorld);
                if (topS.z > 0f)
                {
                    float d = Vector2.Distance(guiMouse, new Vector2(topS.x / guiScale, topS.y / guiScale));
                    if (d < best) { best = d; oursSide = p.ours; idx = p.index; found = true; }
                }
                if (footS.z > 0f)
                {
                    float d = Vector2.Distance(guiMouse, new Vector2(footS.x / guiScale, footS.y / guiScale));
                    if (d < best) { best = d; oursSide = p.ours; idx = p.index; found = true; }
                }
            }
            return found;
        }

        /// <summary>
        /// Intersect the mouse cursor ray with the 3D chessboard tabletop plane and move piece (oursSide, idx)
        /// smoothly to that spot, updating both DogfightSetup.oursBoard/theirsBoard and the live 3D miniature.
        /// </summary>
        public bool DragChessPiece(DogfightSetup setup, Vector2 guiMouse, float guiScale, bool oursSide, int idx)
        {
            if (chessRoot == null || Cam == null || setup == null) return false;
            if (!setup.customBoard) setup.SeedBoardFromPreset(0);
            setup.FitBoard();
            var arr = oursSide ? setup.oursBoard : setup.theirsBoard;
            if (arr == null || idx < 0 || idx >= arr.Length) return false;

            float px = guiMouse.x * guiScale;
            float py = Screen.height - guiMouse.y * guiScale;
            Ray ray = Cam.ScreenPointToRay(new Vector3(px, py, 0f));
            var boardPlane = new Plane(chessRoot.up, chessRoot.position);
            if (!boardPlane.Raycast(ray, out float enter) || enter <= 0f) return false;

            Vector3 hitWorld = ray.GetPoint(enter);
            Vector3 hitLocal = chessRoot.InverseTransformPoint(hitWorld);
            float scale = ChessScaleMPerFt;
            float xFt = DogfightSetup.ClampBoard(hitLocal.x / scale);
            float yFt = DogfightSetup.ClampBoard(hitLocal.z / scale);

            var slot = arr[idx];
            slot.xFt = Mathf.Round(xFt / 50f) * 50f;
            slot.yFt = Mathf.Round(yFt / 50f) * 50f;
            arr[idx] = slot;

            // Update the live piece immediately for butter-smooth dragging without rebuilding meshes every pixel
            float bx = slot.xFt * scale;
            float bz = slot.yFt * scale;
            for (int i = 0; i < chessPieceList.Count; i++)
            {
                var p = chessPieceList[i];
                if (p.ours != oursSide || p.index != idx) continue;
                float rodH = p.topLocal.y;
                p.footLocal = new Vector3(bx, 0f, bz);
                p.topLocal = new Vector3(bx, rodH, bz);
                p.footWorld = chessRoot.TransformPoint(p.footLocal);
                p.topWorld = chessRoot.TransformPoint(p.topLocal);
                if (p.disc != null) p.disc.localPosition = p.footLocal + Vector3.up * 0.012f;
                if (p.rod != null) p.rod.localPosition = new Vector3(bx, rodH * 0.5f, bz);
                if (p.model != null) p.model.localPosition = p.topLocal;
                if (p.rangeRing != null) p.rangeRing.localPosition = p.topLocal;
                chessPieceList[i] = p;
                if (oursSide && idx == 0) chessOurLeadWorld = chessRoot.TransformPoint(p.topLocal + Vector3.up * 0.24f);
                else if (!oursSide && idx == 0) chessTheirLeadWorld = chessRoot.TransformPoint(p.topLocal + Vector3.up * 0.24f);
                break;
            }
            UpdateSelectionRing();
            chessKey = BuildChessKey(setup, lastChessArenaIdx);
            return true;
        }

        int lastChessArenaIdx;

        /// <summary>Switch the briefing table into 3D Chess Board mode (hiding map pins while keeping the wooden table and gathered crew).</summary>
        public void ShowChessBoard(DogfightSetup setup, int arenaIndex)
        {
            if (!Built || table == null) return;
            HideChessBoard();
            foreach (var pin in pins) if (pin != null) pin.gameObject.SetActive(false);
            var mapObj = table.Find("Map");
            if (mapObj != null) mapObj.gameObject.SetActive(false);

            EnsureChessMaterials();
            chessRoot = new GameObject("ChessBoard3D").transform;
            chessRoot.SetParent(table, false);
            chessRoot.localPosition = new Vector3(0, TableH + 0.008f, 0);

            if (chessTex == null) chessTex = PaintChessTexture();
            var boardMat = Textured(chessTex);
            if (boardMat.HasProperty("_Smoothness")) boardMat.SetFloat("_Smoothness", 0.14f);
            chessQuad = Quad("ChessSurface", Vector3.zero, Quaternion.Euler(90, 0, 0), new Vector2(MapW, MapD), boardMat);
            chessQuad.transform.SetParent(chessRoot, false);
            chessQuad.transform.localPosition = Vector3.zero;

            // Vertical altitude ruler posts at the back corners of the 8x8 square board
            float edge = ChessBoardHalfM + 0.12f;
            foreach (float sx in new[] { -edge, edge })
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                UnityEngine.Object.Destroy(post.GetComponent<Collider>());
                post.name = "AltRuler";
                post.transform.SetParent(chessRoot, false);
                post.transform.localPosition = new Vector3(sx, ChessMaxRodH * 0.5f, ChessBoardHalfM);
                post.transform.localScale = new Vector3(0.025f, ChessMaxRodH * 0.5f, 0.025f);
                post.GetComponent<Renderer>().sharedMaterial = chessRod;
                for (int r = 1; r <= 3; r++)
                {
                    var tick = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    UnityEngine.Object.Destroy(tick.GetComponent<Collider>());
                    tick.transform.SetParent(chessRoot, false);
                    tick.transform.localPosition = new Vector3(sx, ChessMaxRodH * r / 3f, ChessBoardHalfM);
                    tick.transform.localScale = new Vector3(0.16f, 0.018f, 0.03f);
                    tick.GetComponent<Renderer>().sharedMaterial = chessGold;
                }
            }

            // Selection halo ring moved beneath whichever piece is picked/dragged
            chessSelRing = BuildSelectionRing(chessRoot);
            chessSelRing.gameObject.SetActive(false);

            chessKey = null;
            SyncChessBoard(setup, arenaIndex);
            PlaceChessCamera();
        }

        /// <summary>Remove the 3D Chess Board overlay and restore the island map and pins on the table.</summary>
        public void HideChessBoard()
        {
            if (chessRoot != null) UnityEngine.Object.Destroy(chessRoot.gameObject);
            chessRoot = null;
            chessPieces = null;
            chessSelRing = null;
            chessQuad = null;
            chessKey = null;
            chessHasLeads = false;
            chessPieceList.Clear();
            if (table != null)
            {
                var mapObj = table.Find("Map");
                if (mapObj != null) mapObj.gameObject.SetActive(true);
                foreach (var pin in pins) if (pin != null) pin.gameObject.SetActive(true);
            }
        }

        /// <summary>Place the camera orbiting the 3D Chess Board so altitude pedestals and miniature planes read clearly.</summary>
        public void PlaceChessCamera()
        {
            if (Cam == null || !Built) return;
            float dist = 6.6f;
            float yaw = chessOrbitDeg * Mathf.Deg2Rad;
            float pitch = chessTiltDeg * Mathf.Deg2Rad;
            Vector3 pivot = TableAt + new Vector3(0f, TableH + 0.62f, 0f);
            Vector3 off = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), -Mathf.Cos(yaw) * Mathf.Cos(pitch)) * dist;
            Cam.transform.position = World(pivot + off);
            Cam.transform.LookAt(World(pivot));
            Cam.fieldOfView = 40f;
            Cam.nearClipPlane = 0.2f;
        }

        string BuildChessKey(DogfightSetup setup, int aIdx)
        {
            var sb = new System.Text.StringBuilder(160);
            sb.Append(setup.Ours).Append(':').Append(setup.Theirs).Append(':')
              .Append(setup.randomStart).Append(':').Append((int)setup.start).Append(':')
              .Append((int)setup.range).Append(':').Append((int)setup.height).Append(':')
              .Append((int)setup.speed).Append(':').Append(setup.bomberDefense).Append(':')
              .Append((int)setup.bomberKind).Append(':').Append(setup.oursAltOffsetFt).Append(':')
              .Append(setup.theirsAltOffsetFt).Append(':').Append(aIdx).Append(':').Append(setup.customBoard);
            for (int k = 0; k < setup.Ours; k++) sb.Append('|').Append((int)setup.ours[k]);
            for (int k = 0; k < setup.Theirs; k++) sb.Append('/').Append((int)setup.theirs[k]);
            if (setup.customBoard)
            {
                setup.FitBoard();
                for (int k = 0; k < setup.oursBoard.Length; k++)
                {
                    var p = setup.oursBoard[k];
                    sb.Append('O').Append(Mathf.RoundToInt(p.xFt)).Append(',').Append(Mathf.RoundToInt(p.yFt))
                      .Append(',').Append(Mathf.RoundToInt(p.altOffsetFt)).Append(',').Append(Mathf.RoundToInt(p.headingDeg));
                }
                for (int k = 0; k < setup.theirsBoard.Length; k++)
                {
                    var p = setup.theirsBoard[k];
                    sb.Append('T').Append(Mathf.RoundToInt(p.xFt)).Append(',').Append(Mathf.RoundToInt(p.yFt))
                      .Append(',').Append(Mathf.RoundToInt(p.altOffsetFt)).Append(',').Append(Mathf.RoundToInt(p.headingDeg));
                }
            }
            return sb.ToString();
        }

        /// <summary>Rebuild the 3D miniature aircraft pieces whenever craft, placements, heights, or Bomber Defense settings change.</summary>
        public void SyncChessBoard(DogfightSetup setup, int arenaIndex)
        {
            if (chessRoot == null || setup == null) return;
            int aIdx = arenaIndex >= 0 && arenaIndex < Arenas.Count ? arenaIndex : 0;
            lastChessArenaIdx = aIdx;
            string key = BuildChessKey(setup, aIdx);
            if (key == chessKey) return;
            chessKey = key;

            if (chessPieces != null) UnityEngine.Object.Destroy(chessPieces.gameObject);
            chessPieces = new GameObject("Pieces").transform;
            chessPieces.SetParent(chessRoot, false);
            chessPieceList.Clear();

            var preview = setup.Copy();
            if (preview.randomStart) { preview.randomStart = false; preview.start = Scenarios.Start.HeadOn; }
            var arena = Arenas.Get(aIdx);
            var b = Scenarios.Dogfight(preview, Vec3d.Zero, arena.altFt, 300, 3000, true, 0);

            float scaleXY = ChessScaleMPerFt;
            double baseAlt = arena.altFt;
            chessAltLo = baseAlt - 4200.0;
            chessAltHi = baseAlt + 7800.0;

            chessHasLeads = b.Count >= 2;
            int ourIdx = 0, theirIdx = 0;
            for (int i = 0; i < b.Count; i++)
            {
                var st = b.planes[i].state;
                bool oursSide = b.side[i] == 0;
                int slotIdx = oursSide ? ourIdx++ : theirIdx++;
                bool isBomber = b.combat[i].manualTurret;

                float bx = Mathf.Clamp((float)st.pos.x * scaleXY, -ChessBoardHalfM, ChessBoardHalfM);
                float bz = Mathf.Clamp((float)st.pos.y * scaleXY, -ChessBoardHalfM, ChessBoardHalfM);
                float hNorm = Mathf.Clamp01((float)((st.pos.z - chessAltLo) / Math.Max(1.0, chessAltHi - chessAltLo)));
                float rodH = Mathf.Lerp(ChessMinRodH, ChessMaxRodH, hNorm);

                Vector3 baseLocal = new Vector3(bx, 0f, bz);
                Vector3 planeLocal = new Vector3(bx, rodH, bz);
                Vec3d fwdFt = b.planes[i].Forward;
                float yawDeg = Mathf.Atan2((float)fwdFt.x, (float)fwdFt.y) * Mathf.Rad2Deg;
                float compassDeg = Mathf.Repeat(yawDeg, 360f);

                Craft craft = oursSide ? preview.ours[Math.Min(slotIdx, preview.ours.Length - 1)]
                                       : preview.theirs[Math.Min(slotIdx, preview.theirs.Length - 1)];
                GameObject prefab = ResolveMiniPrefab(isBomber, preview.bomberKind, craft);
                string label = isBomber
                    ? $"YOUR {DogfightSetup.BomberShort(preview.bomberKind).ToUpperInvariant()}"
                    : (oursSide ? $"OUR {DogfightSetup.Short(craft).ToUpperInvariant()} #{slotIdx + 1}"
                                : $"BANDIT {DogfightSetup.Short(craft).ToUpperInvariant()} #{slotIdx + 1}");

                Material pieceMat = isBomber ? chessGold : oursSide ? chessBlue : chessRed;
                var info = BuildChessPiece(chessPieces, baseLocal, planeLocal, yawDeg, pieceMat, prefab, isBomber, slotIdx == 0);
                info.ours = oursSide;
                info.index = slotIdx;
                info.bomber = isBomber;
                info.label = label;
                info.altFt = st.pos.z;
                info.headingDeg = compassDeg;
                info.footLocal = baseLocal;
                info.topLocal = planeLocal;
                info.footWorld = chessRoot.TransformPoint(baseLocal);
                info.topWorld = chessRoot.TransformPoint(planeLocal);

                // Short-range 1,100 ft gunner threat ring around the defensive bomber miniature
                if (isBomber)
                {
                    float ringR = Mathf.Clamp((float)(CombatNumbers.ShortGunnerRangeFt * scaleXY), 0.24f, 0.72f);
                    info.rangeRing = BuildChessRangeRing(chessPieces, planeLocal, ringR);
                }

                chessPieceList.Add(info);

                if (i == 0)
                {
                    chessOurLeadWorld = chessRoot.TransformPoint(planeLocal + Vector3.up * 0.28f);
                    chessOurAltFt = st.pos.z;
                }
                else if (i == 1)
                {
                    chessTheirLeadWorld = chessRoot.TransformPoint(planeLocal + Vector3.up * 0.28f);
                    chessTheirAltFt = st.pos.z;
                }
            }
            UpdateSelectionRing();
        }

        GameObject ResolveMiniPrefab(bool isBomber, BomberKind bomberKind, Craft craft)
        {
            if (isBomber)
            {
                int bi = (int)bomberKind;
                if (bomberPrefabs != null && bi >= 0 && bi < bomberPrefabs.Length && bomberPrefabs[bi] != null)
                    return bomberPrefabs[bi];
                if (bomberPrefabs != null && bomberPrefabs.Length > 0 && bomberPrefabs[0] != null)
                    return bomberPrefabs[0];
                return null;
            }
            int ci = (int)craft;
            if (craftPrefabs != null && ci >= 0 && ci < craftPrefabs.Length && craftPrefabs[ci] != null)
                return craftPrefabs[ci];
            return craftPrefabs != null && craftPrefabs.Length > 0 ? craftPrefabs[0] : null;
        }

        ChessPieceInfo BuildChessPiece(Transform parent, Vector3 foot, Vector3 top, float yawDeg, Material bodyMat, GameObject prefab, bool bomber, bool lead)
        {
            var holder = new GameObject(bomber ? "BomberPiece" : "FighterPiece").transform;
            holder.SetParent(parent, false);

            // Base chess token disc sitting on the 8x8 square
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(holder, false);
            disc.transform.localPosition = foot + Vector3.up * 0.012f;
            float baseR = bomber ? 0.24f : lead ? 0.17f : 0.13f;
            disc.transform.localScale = new Vector3(baseR, 0.014f, baseR);
            disc.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // Vertical brass altitude pedestal rod rising to the plane's height
            var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.Destroy(rod.GetComponent<Collider>());
            rod.transform.SetParent(holder, false);
            rod.transform.localPosition = new Vector3(foot.x, top.y * 0.5f, foot.z);
            rod.transform.localScale = new Vector3(0.022f, top.y * 0.5f, 0.022f);
            rod.GetComponent<Renderer>().sharedMaterial = chessRod;

            // Rough tabletop miniature of the actual aircraft perched on top of the rod
            var model = new GameObject("MiniPlane").transform;
            model.SetParent(holder, false);
            model.localPosition = top;
            model.localRotation = Quaternion.Euler(0, yawDeg, 0);

            float targetSpan = bomber ? 0.72f : lead ? 0.48f : 0.41f;
            bool builtReal = prefab != null && TryBuildRoughPlaneModel(model, prefab, bodyMat, targetSpan);
            if (!builtReal) BuildFallbackSilhouette(model, bodyMat, bomber, lead);

            // Small brass forward heading pointer ahead of the miniature nose so direction reads clearly from any angle
            var nosePtr = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(nosePtr.GetComponent<Collider>());
            nosePtr.name = "HeadingPtr";
            nosePtr.transform.SetParent(model, false);
            nosePtr.transform.localPosition = new Vector3(0f, 0f, targetSpan * 0.56f);
            nosePtr.transform.localScale = new Vector3(0.020f, 0.014f, 0.16f);
            nosePtr.GetComponent<Renderer>().sharedMaterial = chessGold;

            return new ChessPieceInfo
            {
                holder = holder,
                disc = disc.transform,
                rod = rod.transform,
                model = model,
            };
        }

        /// <summary>
        /// Instantiates the aircraft's real prefab under the inactive holding node, strips all scripts/pilots/FX/colliders,
        /// repaints every surviving airframe mesh with a matte sculpted wargame miniature finish, and scales it to targetSpan.
        /// </summary>
        bool TryBuildRoughPlaneModel(Transform modelParent, GameObject prefab, Material bodyMat, float targetSpan)
        {
            if (holding == null) return false;
            var inst = UnityEngine.Object.Instantiate(prefab, holding);
            inst.name = "RoughMini_" + prefab.name;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            // Strip all runtime scripts, colliders, rigs, particles, trails, lights, audio, and cameras immediately
            foreach (var c in inst.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<ParticleSystem>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<TrailRenderer>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<LineRenderer>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<AudioSource>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(c);

            // Remove cockpit interiors, animal pilots, gunners, prop blur discs, and exhaust flames so the miniature is a clean rough model
            var toStrip = new List<GameObject>();
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t == inst.transform) continue;
                string n = t.name;
                if (n.IndexOf("Pilot", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Crew", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Gunner", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Cockpit", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Pit", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Blur", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Flame", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Burner", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Parachute", StringComparison.OrdinalIgnoreCase) >= 0)
                    toStrip.Add(t.gameObject);
            }
            for (int i = 0; i < toStrip.Count; i++)
                if (toStrip[i] != null) UnityEngine.Object.DestroyImmediate(toStrip[i]);
            // Also strip any skinned meshes (e.g. stray animal bodies) so only rigid airframe geometry stays
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                UnityEngine.Object.DestroyImmediate(smr.gameObject);

            // Measure combined local bounds across every MeshFilter in inst's own coordinate space (safe while inactive!)
            var filters = inst.GetComponentsInChildren<MeshFilter>(true);
            bool anyBounds = false;
            Bounds localB = default;
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;

                // Paint every submesh in rough matte miniature paint (props/wheels get dark gunmetal accent)
                bool accentDark = mf.name.IndexOf("Prop", StringComparison.OrdinalIgnoreCase) >= 0
                               || mf.name.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) >= 0
                               || mf.name.IndexOf("Tire", StringComparison.OrdinalIgnoreCase) >= 0;
                int matCount = Mathf.Max(1, mf.sharedMesh.subMeshCount);
                var mats = new Material[matCount];
                for (int m = 0; m < matCount; m++) mats[m] = accentDark ? chessDarkMini : bodyMat;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                mr.receiveShadows = true;

                Matrix4x4 toRoot = LocalMatrixToRoot(mf.transform, inst.transform);
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center, e = mb.extents;
                for (int cx = -1; cx <= 1; cx += 2)
                    for (int cy = -1; cy <= 1; cy += 2)
                        for (int cz = -1; cz <= 1; cz += 2)
                        {
                            Vector3 pt = toRoot.MultiplyPoint3x4(c + new Vector3(e.x * cx, e.y * cy, e.z * cz));
                            if (!anyBounds) { localB = new Bounds(pt, Vector3.zero); anyBounds = true; }
                            else localB.Encapsulate(pt);
                        }
            }
            if (!anyBounds)
            {
                UnityEngine.Object.DestroyImmediate(inst);
                return false;
            }

            float maxDim = Mathf.Max(localB.size.x, localB.size.y, localB.size.z, 0.25f);
            float s = targetSpan / maxDim;
            inst.transform.SetParent(modelParent, false);
            inst.transform.localScale = Vector3.one * s;
            inst.transform.localPosition = -localB.center * s;
            inst.transform.localRotation = Quaternion.identity;
            return true;
        }

        static Matrix4x4 LocalMatrixToRoot(Transform leaf, Transform root)
        {
            var stack = new List<Transform>();
            for (var cur = leaf; cur != null && cur != root; cur = cur.parent) stack.Add(cur);
            Matrix4x4 m = Matrix4x4.identity;
            for (int i = stack.Count - 1; i >= 0; i--)
                m = m * Matrix4x4.TRS(stack[i].localPosition, stack[i].localRotation, stack[i].localScale);
            return m;
        }

        void BuildFallbackSilhouette(Transform model, Material bodyMat, bool bomber, bool lead)
        {
            float sc = bomber ? 1.48f : lead ? 1.08f : 0.88f;
            void Part(Vector3 lp, Vector3 ls, Material m)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(model, false);
                g.transform.localPosition = lp * sc;
                g.transform.localScale = ls * sc;
                g.GetComponent<Renderer>().sharedMaterial = m;
            }
            Part(new Vector3(0, 0, 0), new Vector3(0.055f, 0.048f, 0.34f), bodyMat);
            Part(new Vector3(0, 0.005f, 0.02f), new Vector3(bomber ? 0.44f : 0.34f, 0.022f, bomber ? 0.085f : 0.068f), bodyMat);
            Part(new Vector3(0, 0.005f, -0.14f), new Vector3(0.14f, 0.018f, 0.042f), bodyMat);
            Part(new Vector3(0, 0.045f, -0.14f), new Vector3(0.020f, 0.075f, 0.055f), bodyMat);
        }

        Transform BuildChessRangeRing(Transform parent, Vector3 centre, float radius)
        {
            var ringRoot = new GameObject("GunnerRangeRing").transform;
            ringRoot.SetParent(parent, false);
            ringRoot.localPosition = centre;
            const int Segs = 28;
            for (int k = 0; k < Segs; k++)
            {
                float a0 = k * Mathf.PI * 2f / Segs;
                float a1 = (k + 1) * Mathf.PI * 2f / Segs;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(seg.GetComponent<Collider>());
                seg.transform.SetParent(ringRoot, false);
                seg.transform.localPosition = (p0 + p1) * 0.5f;
                seg.transform.localRotation = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
                seg.transform.localScale = new Vector3(0.018f, 0.018f, Vector3.Distance(p0, p1) * 0.88f);
                seg.GetComponent<Renderer>().sharedMaterial = chessRing;
            }
            return ringRoot;
        }

        Transform BuildSelectionRing(Transform parent)
        {
            var ringRoot = new GameObject("SelectedPieceRing").transform;
            ringRoot.SetParent(parent, false);
            const int Segs = 24;
            for (int k = 0; k < Segs; k++)
            {
                float a0 = k * Mathf.PI * 2f / Segs;
                float a1 = (k + 1) * Mathf.PI * 2f / Segs;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                Vector3 p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(seg.GetComponent<Collider>());
                seg.transform.SetParent(ringRoot, false);
                seg.transform.localPosition = (p0 + p1) * 0.5f;
                seg.transform.localRotation = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
                seg.transform.localScale = new Vector3(0.09f, 0.032f, Vector3.Distance(p0, p1) * 1.05f);
                seg.GetComponent<Renderer>().sharedMaterial = chessSelMat;
            }
            return ringRoot;
        }

        void EnsureChessMaterials()
        {
            if (chessBlue != null) return;
            if (chessRoughTex == null) chessRoughTex = PaintRoughMiniTexture();
            Material RoughMini(Color c, float smooth = 0.16f, float metal = 0.12f)
            {
                var m = new Material(gold);
                m.SetTexture("_BaseMap", chessRoughTex);
                m.SetTexture("_MainTex", chessRoughTex);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                m.color = c;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                return m;
            }
            Material Solid(Color c, float smooth = 0.5f)
            {
                var m = new Material(gold);
                m.SetTexture("_BaseMap", null);
                m.SetTexture("_MainTex", null);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                m.color = c;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                return m;
            }
            // Rough matte carved-wood / painted-pewter wargame miniature paints
            chessBlue     = RoughMini(new Color(0.26f, 0.66f, 1.00f));
            chessRed      = RoughMini(new Color(0.96f, 0.28f, 0.22f));
            chessGold     = RoughMini(new Color(0.98f, 0.78f, 0.24f), 0.22f, 0.20f);
            chessDarkMini = RoughMini(new Color(0.18f, 0.18f, 0.17f), 0.18f, 0.30f);
            chessRod      = Solid(new Color(0.82f, 0.75f, 0.52f), 0.65f);
            chessRing     = Solid(new Color(1.00f, 0.58f, 0.14f), 0.4f);
            chessSelMat   = Solid(new Color(1.00f, 0.92f, 0.30f), 0.8f);
        }

        /// <summary>Subtle tactile brush-grain texture so the scaled aircraft meshes look like rough hand-painted tabletop wargame miniatures.</summary>
        static Texture2D PaintRoughMiniTexture()
        {
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
            };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float g = 0.87f + 0.08f * Mathf.PerlinNoise(x * 0.28f, y * 0.28f) + 0.05f * (Hash(x * 3, y * 5) - 0.5f);
                    t.SetPixel(x, y, new Color(g, g, g, 1f));
                }
            t.Apply(true);
            return t;
        }

        /// <summary>Paints a true 8x8 square tactical chessboard centred on the wide wooden briefing table with flanking brass map borders.</summary>
        static Texture2D PaintChessTexture()
        {
            const int W = 512, H = 320;   // matches MapW : MapD = 5.4 : 3.375 = 1.6 : 1 exact aspect
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
                hideFlags = HideFlags.HideAndDontSave,
            };
            Color lightSq = new Color(0.86f, 0.81f, 0.66f);
            Color darkSq  = new Color(0.24f, 0.31f, 0.23f);
            Color tableWd = new Color(0.28f, 0.18f, 0.10f);
            Color frameWd = new Color(0.18f, 0.11f, 0.06f);
            Color goldLn  = new Color(0.94f, 0.76f, 0.28f);
            Color ringCol = new Color(0.50f, 0.76f, 0.84f, 0.75f);

            // True 8x8 square grid centred on the table (0.88 * H = 282 px square -> matches ChessBoardHalfM = MapD * 0.44)
            int boardPx = Mathf.RoundToInt(H * 0.88f);
            int x0 = (W - boardPx) / 2, x1 = x0 + boardPx;
            int y0 = (H - boardPx) / 2, y1 = y0 + boardPx;
            float cx = W * 0.5f, cy = H * 0.5f;

            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (x < x0 || x >= x1 || y < y0 || y >= y1)
                    {
                        bool goldTrim = x >= x0 - 3 && x < x1 + 3 && y >= y0 - 3 && y < y1 + 3
                                     && (x < x0 - 1 || x >= x1 + 1 || y < y0 - 1 || y >= y1 + 1);
                        bool outerRim = x < 8 || x >= W - 8 || y < 6 || y >= H - 6;
                        float grain = 0.92f + 0.08f * Mathf.PerlinNoise(x * 0.04f, y * 0.22f);
                        Color wc = outerRim ? frameWd : tableWd * grain;
                        tex.SetPixel(x, y, goldTrim ? goldLn : wc);
                        continue;
                    }
                    int col = (x - x0) * 8 / boardPx;
                    int row = (y - y0) * 8 / boardPx;
                    Color c = (col + row) % 2 == 0 ? lightSq : darkSq;
                    // Subtle tactical range rings centred on the 8x8 board (3,500 ft and 6,000 ft)
                    float r = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (Mathf.Abs(r - boardPx * 0.25f) < 1.15f || Mathf.Abs(r - boardPx * 0.43f) < 1.15f)
                        c = Color.Lerp(c, ringCol, 0.46f);
                    if (Mathf.Abs(x - cx) < 1f || Mathf.Abs(y - cy) < 1f)
                        c = Color.Lerp(c, goldLn, 0.34f);
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return tex;
        }
    }
}
