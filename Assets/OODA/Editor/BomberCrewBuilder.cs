using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ooda.Flight;
using Ooda.Pilot;
using Ooda.Turn;
using Ooda.Turn.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ooda.EditorTools
{
    /// <summary>
    /// Modifies the bomber models (B-17G, B-25J, Avro Lancaster, He 111) inside the Unity build pipeline:
    /// 1. Splits fuselage triangles cleanly along 6-plane AABB boundaries so the flight-deck greenhouse windows become
    ///    translucent crystal glass (on a non-shadow-casting child mesh) and both port &amp; starboard waist gunner doors
    ///    cut cleanly open through the hull with zero jagged edges.
    /// 2. Builds dark-olive interior flight deck tubs (floor, glare shield, twin armored seats, dual control yokes)
    ///    plus open waist-door bays (floor, riveted aluminum door frames, slid-open door panels, ammo crates, and
    ///    articulated pintle-mounted swivel .50-cal Browning machine guns).
    /// 3. Seats 2 animated cartoon animal pilots in the flight deck (Captain with full PilotRoster + PilotHeadLook +
    ///    PilotControls + yoke hand IK, Co-Pilot beside him) and stands 2 cartoon animal gunners inside the open waist
    ///    doors gripping the swivel machine guns via PilotRails hand IK, wired to BomberCrewView.
    /// 4. Wires CockpitCamera inside the flight deck and assigns PropellerSpin.engineIndex strictly left-to-right (0..3)
    ///    for independent 4-engine bomber throttle control.
    /// </summary>
    internal static class BomberCrewBuilder
    {
        const string Art = "Assets/OODA/Art";
        const string Gen = "Assets/OODA/Generated";

        struct CutBox
        {
            public float minX, maxX, minY, maxY, minZ, maxZ;
            public bool Overlaps(Vector3 a, Vector3 b, Vector3 c)
            {
                float x0 = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), x1 = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                if (x1 < minX || x0 > maxX) return false;
                float y0 = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), y1 = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                if (y1 < minY || y0 > maxY) return false;
                float z0 = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), z1 = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                return !(z1 < minZ || z0 > maxZ);
            }
        }

        struct CrewSpec
        {
            public string prefix;
            public CutBox cockpitGlass;
            public CutBox portDoor;
            public CutBox stbdDoor;
            public float seatX, seatY, seatZ, pilotScale;
            public float deckFloorY, glareZ;
            public Vector3 cockpitCam;
            public float doorWallX, doorFloorY, doorCenterZ, doorGunY, gunnerX, gunnerY, gunnerScale;
            public PilotKind captain, copilot, portGunner, stbdGunner;
        }

        static readonly Dictionary<string, CrewSpec> Specs = new Dictionary<string, CrewSpec>(StringComparer.OrdinalIgnoreCase)
        {
            ["B17"] = new CrewSpec
            {
                prefix = "B17",
                // Stepped flight deck greenhouse: Unity +z nose, +y up, +x starboard (from b17_hull.py)
                cockpitGlass = new CutBox { minX = -1.25f, maxX = 1.25f, minY = 0.68f, maxY = 1.52f, minZ = 5.75f, maxZ = 7.55f },
                // Open waist gunner doors (also removes static stub waist barrels at z = -5.10, |x| = 0.95..1.65)
                portDoor = new CutBox { minX = -1.85f, maxX = -0.52f, minY = -0.32f, maxY = 0.86f, minZ = -5.85f, maxZ = -4.30f },
                stbdDoor = new CutBox { minX = 0.52f, maxX = 1.85f, minY = -0.32f, maxY = 0.86f, minZ = -5.85f, maxZ = -4.30f },
                seatX = 0.44f, seatY = 0.10f, seatZ = 6.32f, pilotScale = 0.96f,
                deckFloorY = 0.04f, glareZ = 7.08f,
                cockpitCam = new Vector3(-0.44f, 1.18f, 6.46f),
                doorWallX = 0.93f, doorFloorY = -0.36f, doorCenterZ = -5.08f, doorGunY = 0.24f,
                gunnerX = 0.42f, gunnerY = -0.34f, gunnerScale = 0.94f,
                captain = PilotKind.Tiger, copilot = PilotKind.Bear, portGunner = PilotKind.Fox, stbdGunner = PilotKind.Wolf,
            },
            ["B25"] = new CrewSpec
            {
                prefix = "B25",
                cockpitGlass = new CutBox { minX = -0.86f, maxX = 0.86f, minY = 0.42f, maxY = 1.12f, minZ = 3.98f, maxZ = 5.55f },
                portDoor = new CutBox { minX = -1.10f, maxX = -0.36f, minY = -0.26f, maxY = 0.62f, minZ = -3.92f, maxZ = -2.52f },
                stbdDoor = new CutBox { minX = 0.36f, maxX = 1.10f, minY = -0.26f, maxY = 0.62f, minZ = -3.92f, maxZ = -2.52f },
                seatX = 0.30f, seatY = -0.02f, seatZ = 4.60f, pilotScale = 0.78f,
                deckFloorY = -0.06f, glareZ = 5.20f,
                cockpitCam = new Vector3(-0.30f, 0.86f, 4.72f),
                doorWallX = 0.66f, doorFloorY = -0.30f, doorCenterZ = -3.22f, doorGunY = 0.16f,
                gunnerX = 0.28f, gunnerY = -0.28f, gunnerScale = 0.74f,
                captain = PilotKind.Tiger, copilot = PilotKind.Penguin, portGunner = PilotKind.Fox, stbdGunner = PilotKind.Lion,
            },
            ["Lanc"] = new CrewSpec
            {
                prefix = "Lanc",
                // Raised canopy hood over the Lancaster flight deck (from lancaster_hull.py:65)
                cockpitGlass = new CutBox { minX = -0.92f, maxX = 0.92f, minY = 1.04f, maxY = 2.06f, minZ = 4.55f, maxZ = 7.42f },
                // Open side waist doors aft of the mid-upper turret
                portDoor = new CutBox { minX = -1.25f, maxX = -0.44f, minY = -0.26f, maxY = 0.76f, minZ = -5.75f, maxZ = -4.35f },
                stbdDoor = new CutBox { minX = 0.44f, maxX = 1.25f, minY = -0.26f, maxY = 0.76f, minZ = -5.75f, maxZ = -4.35f },
                seatX = 0.34f, seatY = 0.56f, seatZ = 5.88f, pilotScale = 0.90f,
                deckFloorY = 0.50f, glareZ = 6.66f,
                cockpitCam = new Vector3(-0.34f, 1.62f, 5.98f),
                doorWallX = 0.85f, doorFloorY = -0.30f, doorCenterZ = -5.05f, doorGunY = 0.22f,
                gunnerX = 0.36f, gunnerY = -0.28f, gunnerScale = 0.86f,
                captain = PilotKind.Lion, copilot = PilotKind.Bear, portGunner = PilotKind.Wolf, stbdGunner = PilotKind.Penguin,
            },
            ["He111"] = new CrewSpec
            {
                prefix = "He111",
                cockpitGlass = new CutBox { minX = -0.96f, maxX = 0.96f, minY = 0.16f, maxY = 0.98f, minZ = 4.95f, maxZ = 7.60f },
                // Replaces static beam guns at Blender y=3.20 -> Unity z=-3.20
                portDoor = new CutBox { minX = -1.45f, maxX = -0.36f, minY = -0.30f, maxY = 0.58f, minZ = -3.92f, maxZ = -2.48f },
                stbdDoor = new CutBox { minX = 0.36f, maxX = 1.45f, minY = -0.30f, maxY = 0.58f, minZ = -3.92f, maxZ = -2.48f },
                seatX = 0.32f, seatY = -0.24f, seatZ = 5.92f, pilotScale = 0.78f,
                deckFloorY = -0.28f, glareZ = 6.65f,
                cockpitCam = new Vector3(-0.32f, 0.70f, 6.02f),
                doorWallX = 0.70f, doorFloorY = -0.34f, doorCenterZ = -3.20f, doorGunY = 0.14f,
                gunnerX = 0.30f, gunnerY = -0.32f, gunnerScale = 0.74f,
                captain = PilotKind.Wolf, copilot = PilotKind.Skeleton, portGunner = PilotKind.Fox, stbdGunner = PilotKind.Bear,
            },
        };

        // ---------- entry point ----------

        /// <summary>Modifies the bomber's hull mesh, builds interior &amp; open doors, seats 2 pilots + 2 door gunners, and wires 4-engine props.</summary>
        internal static void OutfitBomber(GameObject root, GameObject model, string prefix, Material bodyMat)
        {
            WireBomberEngines(root);
            if (!Specs.TryGetValue(prefix, out var spec)) return;

            PilotCast.Prepare();
            var interiorMat = TestWorldBuilder.Mat("BomberInterior", new Color(0.24f, 0.28f, 0.20f), 0.18f, 0.05f);
            var seatMat = TestWorldBuilder.Mat("BomberSeat", new Color(0.32f, 0.20f, 0.12f), 0.22f, 0.05f);
            var frameMat = TestWorldBuilder.Mat("BomberFrame", new Color(0.36f, 0.38f, 0.34f), 0.35f, 0.45f);
            var gunMetalMat = TestWorldBuilder.Mat("BomberGunMetal", new Color(0.14f, 0.15f, 0.16f), 0.42f, 0.65f);
            var brassMat = TestWorldBuilder.Mat("BomberBrass", new Color(0.76f, 0.60f, 0.22f), 0.55f, 0.72f);
            var glassMat = MakeBomberGlassMaterial();

            // 1. Cut translucent cockpit greenhouse & open left/right waist doors from the main fuselage mesh(es)
            int totalGlassTris = 0, totalDoorTris = 0, moddedFilters = 0;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                string n = mf.name;
                if (n.IndexOf("Prop", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Aileron", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Elevator", StringComparison.OrdinalIgnoreCase) >= 0
                 || n.IndexOf("Rudder", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                Mesh src = mf.sharedMesh;
                if (!src.isReadable) continue;

                Matrix4x4 localToRoot = root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                if (CarveMesh(src, localToRoot, spec, out Mesh hullMesh, out Mesh glassMesh, out int glassTris, out int doorTris))
                {
                    string suffix = moddedFilters == 0 ? "" : $"_{moddedFilters}";
                    hullMesh = PersistMesh(hullMesh, $"{Gen}/{prefix}_HullMod{suffix}.asset");
                    mf.sharedMesh = hullMesh;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sharedMaterials = new[] { bodyMat };

                    if (glassMesh != null && glassTris > 0)
                    {
                        glassMesh = PersistMesh(glassMesh, $"{Gen}/{prefix}_GlassMod{suffix}.asset");
                        var glassGo = new GameObject("FlightDeckGlass");
                        glassGo.transform.SetParent(mf.transform, false);
                        glassGo.AddComponent<MeshFilter>().sharedMesh = glassMesh;
                        var gmr = glassGo.AddComponent<MeshRenderer>();
                        gmr.sharedMaterial = glassMat;
                        gmr.shadowCastingMode = ShadowCastingMode.Off;   // never cast shadow onto the pilots' faces!
                        gmr.receiveShadows = false;
                    }
                    totalGlassTris += glassTris;
                    totalDoorTris += doorTris;
                    moddedFilters++;
                }
            }

            // 2. Build interior flight deck, dual yokes, seats, open waist-door frames, slid-open doors, and swivel .50-cal guns
            var crewRoot = new GameObject("BomberCrew").transform;
            crewRoot.SetParent(root.transform, false);

            BuildFlightDeck(root, crewRoot, spec, interiorMat, seatMat, frameMat, gunMetalMat, out Transform yokeL, out Transform yokeR);
            BuildWaistCompartment(crewRoot, spec, interiorMat, frameMat, gunMetalMat, brassMat, bodyMat,
                                  out Transform portGunPivot, out Transform stbdGunPivot,
                                  out Transform portGripL, out Transform portGripR,
                                  out Transform stbdGripL, out Transform stbdGripR);

            // 3. Seat Captain (with full PilotRoster) + Co-Pilot in the flight deck
            var captain = SpawnCrewMember(spec.captain, crewRoot, "CaptainMount",
                new Vector3(-spec.seatX, spec.seatY, spec.seatZ), Quaternion.identity, spec.pilotScale,
                yokeL.Find("GripL"), yokeL.Find("GripR"), headLook: true, controls: true);
            if (captain != null) PilotCast.AddRoster(root, captain, spec.captain);

            SpawnCrewMember(spec.copilot, crewRoot, "CoPilotMount",
                new Vector3(+spec.seatX, spec.seatY, spec.seatZ), Quaternion.identity, spec.pilotScale,
                yokeR.Find("GripL"), yokeR.Find("GripR"), headLook: true, controls: false);

            // 4. Stand Port & Starboard cartoon animal gunners inside the open waist doors gripping their swivel .50-cal guns
            var portGunner = SpawnCrewMember(spec.portGunner, crewRoot, "PortGunnerMount",
                new Vector3(-spec.gunnerX, spec.gunnerY, spec.doorCenterZ), Quaternion.Euler(0f, -90f, 0f), spec.gunnerScale,
                portGripL, portGripR, headLook: false, controls: false);

            var stbdGunner = SpawnCrewMember(spec.stbdGunner, crewRoot, "StbdGunnerMount",
                new Vector3(+spec.gunnerX, spec.gunnerY, spec.doorCenterZ), Quaternion.Euler(0f, +90f, 0f), spec.gunnerScale,
                stbdGripL, stbdGripR, headLook: false, controls: false);

            // 5. Wire BomberCrewView for live runtime gun & door-gunner aiming
            var crewView = root.GetComponent<BomberCrewView>() ?? root.AddComponent<BomberCrewView>();
            crewView.portGunPivot = portGunPivot;
            crewView.stbdGunPivot = stbdGunPivot;
            crewView.portGunner = portGunner != null ? portGunner.transform.parent : null;
            crewView.stbdGunner = stbdGunner != null ? stbdGunner.transform.parent : null;

            // 6. Add CockpitCamera empty inside the flight deck so Cockpit View (V) flies from the bomber captain's seat
            var camEmpty = new GameObject("CockpitCamera").transform;
            camEmpty.SetParent(crewRoot, false);
            camEmpty.localPosition = spec.cockpitCam;
            camEmpty.localRotation = Quaternion.identity;

            Debug.Log($"OODA: Modded {prefix} bomber: carved {totalGlassTris} cockpit glass tris & {totalDoorTris} open waist door tris across {moddedFilters} mesh(es); seated 2 pilots + 2 open-door waist gunners.");
        }

        /// <summary>Sorts PropellerSpin components strictly left-to-right (-X to +X) and wires independent 4-engine indices.</summary>
        internal static void WireBomberEngines(GameObject root)
        {
            var spins = root.GetComponents<PropellerSpin>().Where(s => s != null && s.propeller != null)
                            .OrderBy(s => root.transform.InverseTransformPoint(s.propeller.position).x).ToList();
            if (spins.Count == 4)
            {
                for (int i = 0; i < 4; i++) { spins[i].engineIndex = i; spins[i].engineIndex2 = -1; }
            }
            else if (spins.Count == 2)
            {
                // Twin-engine bombers pair left levers (0+1) onto port engine and right levers (2+3) onto starboard engine
                spins[0].engineIndex = 0; spins[0].engineIndex2 = 1;
                spins[1].engineIndex = 2; spins[1].engineIndex2 = 3;
            }
        }

        // ---------- flight deck & waist compartment geometry ----------

        static void BuildFlightDeck(GameObject root, Transform parent, CrewSpec s,
                                    Material interiorMat, Material seatMat, Material frameMat, Material metalMat,
                                    out Transform yokeL, out Transform yokeR)
        {
            var deck = new GameObject("FlightDeckInterior").transform;
            deck.SetParent(parent, false);
            // Narrow interior deck width to fit cleanly inside the curved oval fuselage cross-section (zero exterior poke-out)
            float innerW = Mathf.Min((s.cockpitGlass.maxX - s.cockpitGlass.minX) * 0.72f, (s.seatX + 0.25f) * 2f);
            float zMid = 0.5f * (s.cockpitGlass.minZ + s.cockpitGlass.maxZ);
            float zLen = (s.cockpitGlass.maxZ - s.cockpitGlass.minZ) * 0.78f;

            // Cockpit floor tucked inside the hull, rounded aft bulkhead disc, and compact dark instrument glare shield
            Part(deck, "DeckFloor", new Vector3(0f, s.deckFloorY, zMid - 0.06f), new Vector3(innerW, 0.06f, zLen), interiorMat);
            float aftH = Mathf.Max(0.45f, (s.cockpitGlass.maxY - s.deckFloorY) * 0.68f);
            DiscBulkhead(deck, "DeckAftWall", new Vector3(0f, s.deckFloorY + aftH * 0.52f, s.cockpitGlass.minZ + 0.08f), innerW * 0.96f, aftH, 0.06f, interiorMat);
            float dashW = innerW * 0.86f;
            float dashY = s.cockpitGlass.minY - 0.06f;
            float dashZ = Mathf.Min(s.glareZ - 0.14f, s.seatZ + 0.60f * s.pilotScale);
            Part(deck, "GlareShield", new Vector3(0f, dashY, dashZ), new Vector3(dashW, 0.24f, 0.28f), metalMat);

            // Center throttle pedestal with 4 miniature chrome throttle knobs right between the pilots
            Part(deck, "CenterPedestal", new Vector3(0f, s.deckFloorY + 0.28f, s.seatZ + 0.38f * s.pilotScale), new Vector3(0.20f, 0.52f, 0.44f), metalMat);
            for (int e = 0; e < 4; e++)
            {
                float lx = -0.054f + e * 0.036f;
                Part(deck, $"QuadLever_{e}", new Vector3(lx, s.deckFloorY + 0.58f, s.seatZ + 0.40f * s.pilotScale), new Vector3(0.014f, 0.14f, 0.028f), frameMat);
            }

            // Twin armored pilot seats + dual control yokes with left/right hand-IK grip points
            Transform MakeSeatAndYoke(string sideName, float sx)
            {
                Part(deck, $"SeatPan_{sideName}", new Vector3(sx, s.seatY + 0.16f, s.seatZ), new Vector3(0.36f, 0.07f, 0.38f), seatMat);
                Part(deck, $"SeatBack_{sideName}", new Vector3(sx, s.seatY + 0.46f, s.seatZ - 0.18f), new Vector3(0.36f, 0.58f, 0.06f), seatMat);
                var yoke = new GameObject($"Yoke_{sideName}").transform;
                yoke.SetParent(deck, false);
                yoke.localPosition = new Vector3(sx, s.seatY + 0.54f * s.pilotScale, s.seatZ + 0.34f * s.pilotScale);
                Part(yoke, "Column", new Vector3(0f, -0.20f, 0.04f), new Vector3(0.05f, 0.40f, 0.05f), metalMat);
                Part(yoke, "Crossbar", new Vector3(0f, 0f, 0f), new Vector3(0.30f * s.pilotScale, 0.038f, 0.038f), metalMat);
                Part(yoke, "HornL", new Vector3(-0.14f * s.pilotScale, 0.08f, 0f), new Vector3(0.032f, 0.16f, 0.032f), metalMat);
                Part(yoke, "HornR", new Vector3(+0.14f * s.pilotScale, 0.08f, 0f), new Vector3(0.032f, 0.16f, 0.032f), metalMat);
                var gL = new GameObject("GripL").transform; gL.SetParent(yoke, false); gL.localPosition = new Vector3(-0.14f * s.pilotScale, 0.09f, -0.02f);
                var gR = new GameObject("GripR").transform; gR.SetParent(yoke, false); gR.localPosition = new Vector3(+0.14f * s.pilotScale, 0.09f, -0.02f);
                return yoke;
            }
            yokeL = MakeSeatAndYoke("Captain", -s.seatX);
            yokeR = MakeSeatAndYoke("CoPilot", +s.seatX);
        }

        static void BuildWaistCompartment(Transform parent, CrewSpec s,
                                          Material interiorMat, Material frameMat, Material gunMetalMat, Material brassMat, Material bodyMat,
                                          out Transform portGunPivot, out Transform stbdGunPivot,
                                          out Transform portGripL, out Transform portGripR,
                                          out Transform stbdGripL, out Transform stbdGripR)
        {
            var waist = new GameObject("WaistDoorBay").transform;
            waist.SetParent(parent, false);
            float zMin = s.stbdDoor.minZ, zMax = s.stbdDoor.maxZ;
            float yMin = s.stbdDoor.minY, yMax = s.stbdDoor.maxY;
            float zMid = s.doorCenterZ;
            float zLen = zMax - zMin;
            float yH = yMax - yMin;
            float yMid = 0.5f * (yMin + yMax);
            float wallX = s.doorWallX;

            // Oval curved bulkheads & narrowed interior deck/roof fit 100% INSIDE the tapered fuselage skin (zero corner poke-out!)
            Part(waist, "WaistFloor", new Vector3(0f, yMin - 0.04f, zMid), new Vector3(wallX * 1.44f, 0.06f, zLen + 0.10f), interiorMat);
            Part(waist, "WaistRoof", new Vector3(0f, yMax + 0.02f, zMid), new Vector3(wallX * 1.26f, 0.05f, zLen + 0.06f), interiorMat);
            DiscBulkhead(waist, "WaistFwdBulk", new Vector3(0f, yMid - 0.02f, zMax + 0.06f), wallX * 1.56f, yH * 1.04f, 0.06f, interiorMat);
            DiscBulkhead(waist, "WaistAftBulk", new Vector3(0f, yMid - 0.02f, zMin - 0.06f), wallX * 1.42f, yH * 0.98f, 0.06f, interiorMat);
            // Center ammo storage crate between the two waist gunners
            Part(waist, "AmmoCrate", new Vector3(0f, yMin + 0.16f, zMid), new Vector3(0.28f, 0.34f, 0.52f), brassMat);

            // Build each open waist doorway frame flush with the fuselage skin, slid-open door panel, pintle post, and swivel .50-cal gun
            (Transform gunPivot, Transform gripL, Transform gripR) BuildDoorSide(string tag, float sign)
            {
                float fx = sign * (wallX - 0.05f);
                // Slim riveted metallic door frame hugging the curved rectangular cutout
                Part(waist, $"DoorSill_{tag}", new Vector3(fx, yMin, zMid), new Vector3(0.065f, 0.055f, zLen + 0.04f), frameMat);
                Part(waist, $"DoorLintel_{tag}", new Vector3(fx, yMax, zMid), new Vector3(0.065f, 0.055f, zLen + 0.04f), frameMat);
                Part(waist, $"DoorJambFwd_{tag}", new Vector3(fx, yMid, zMax), new Vector3(0.065f, yH + 0.04f, 0.055f), frameMat);
                Part(waist, $"DoorJambAft_{tag}", new Vector3(fx, yMid, zMin), new Vector3(0.065f, yH + 0.04f, 0.055f), frameMat);
                // Compact slid-open door hatch tucked flush behind the aft jamb along the outer fuselage curve
                Part(waist, $"OpenDoorHatch_{tag}", new Vector3(fx + sign * 0.015f, yMid, zMin - zLen * 0.36f), new Vector3(0.032f, yH * 0.72f, zLen * 0.56f), frameMat);
                // Pintle gun mount post rising from the sill
                Part(waist, $"GunPintle_{tag}", new Vector3(fx + sign * 0.02f, 0.5f * (yMin + s.doorGunY), zMid), new Vector3(0.055f, Mathf.Max(0.16f, s.doorGunY - yMin), 0.055f), gunMetalMat);

                // Articulated swivel .50-cal Browning machine gun (local +Z points down the barrel!)
                var pivot = new GameObject($"WaistGunPivot_{tag}").transform;
                pivot.SetParent(waist, false);
                pivot.localPosition = new Vector3(fx + sign * 0.04f, s.doorGunY, zMid);
                pivot.localRotation = Quaternion.LookRotation(new Vector3(sign, 0f, -0.05f).normalized, Vector3.up);

                // Receiver box, cooling jacket, heavy barrel sticking out the open door, ammo chute, and twin spade grips
                Part(pivot, "Receiver", new Vector3(0f, 0f, 0.08f), new Vector3(0.10f, 0.13f, 0.48f), gunMetalMat);
                Part(pivot, "CoolingJacket", new Vector3(0f, 0.01f, 0.54f), new Vector3(0.072f, 0.072f, 0.44f), gunMetalMat);
                Part(pivot, "Barrel", new Vector3(0f, 0.01f, 0.92f), new Vector3(0.040f, 0.040f, 0.58f), gunMetalMat);
                Part(pivot, "FlashHider", new Vector3(0f, 0.01f, 1.22f), new Vector3(0.058f, 0.058f, 0.09f), gunMetalMat);
                Part(pivot, "AmmoBelt", new Vector3(-sign * 0.10f, -0.02f, 0.06f), new Vector3(0.10f, 0.055f, 0.16f), brassMat);
                Part(pivot, "RingSight", new Vector3(0f, 0.10f, 0.16f), new Vector3(0.08f, 0.08f, 0.018f), brassMat);
                Part(pivot, "SpadeBar", new Vector3(0f, 0f, -0.20f), new Vector3(0.22f, 0.032f, 0.032f), gunMetalMat);
                Part(pivot, "GripBarL", new Vector3(-0.10f, 0f, -0.24f), new Vector3(0.030f, 0.13f, 0.030f), gunMetalMat);
                Part(pivot, "GripBarR", new Vector3(+0.10f, 0f, -0.24f), new Vector3(0.030f, 0.13f, 0.030f), gunMetalMat);

                var gL = new GameObject("GunGripL").transform; gL.SetParent(pivot, false); gL.localPosition = new Vector3(-0.11f, 0.02f, -0.24f);
                var gR = new GameObject("GunGripR").transform; gR.SetParent(pivot, false); gR.localPosition = new Vector3(+0.11f, 0.02f, -0.24f);
                return (pivot, gL, gR);
            }

            (portGunPivot, portGripL, portGripR) = BuildDoorSide("Port", -1f);
            (stbdGunPivot, stbdGripL, stbdGripR) = BuildDoorSide("Stbd", +1f);
        }

        /// <summary>An oval bulkhead disc (cylinder rotated along Z) that matches the curved fuselage cross-section with zero sharp corners poking out.</summary>
        static GameObject DiscBulkhead(Transform parent, string name, Vector3 pos, float widthX, float heightY, float thickZ, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            g.transform.localScale = new Vector3(widthX, thickZ * 0.5f, heightY);
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        static GameObject SpawnCrewMember(PilotKind kind, Transform parent, string mountName,
                                          Vector3 localPos, Quaternion localRot, float scale,
                                          Transform gripL, Transform gripR, bool headLook, bool controls)
        {
            (string label, string tex) = PilotAssetInfo(kind);
            string fbx = $"{Art}/{label}/{label}.fbx";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{Gen}/{label}.controller");
            if (asset == null || ctrl == null)
            {
                Debug.LogWarning($"OODA: BomberCrewBuilder missing {fbx} or {label}.controller.");
                return null;
            }
            var mount = new GameObject(mountName).transform;
            mount.SetParent(parent, false);
            mount.localPosition = localPos;
            mount.localRotation = localRot;

            var p = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            p.name = label;
            p.transform.SetParent(mount, false);
            p.transform.localPosition = Vector3.zero;
            p.transform.localRotation = Quaternion.identity;
            p.transform.localScale = Vector3.one * scale;

            var mat = TestWorldBuilder.Textured(label, $"{Art}/{label}/{tex}_BaseColor.png", $"{Art}/{label}/{tex}_MetallicSmoothness.png", toon: true);
            foreach (var r in p.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();

            var anim = p.GetComponent<Animator>() ?? p.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if (gripL != null && gripR != null)
            {
                var rails = p.GetComponent<PilotRails>() ?? p.AddComponent<PilotRails>();
                rails.railL = gripL;
                rails.railR = gripR;
                rails.elbowOut = 0.24f;
                rails.elbowBack = 0.20f;
                rails.elbowDown = 0.08f;
            }
            if (headLook) p.AddComponent<PilotHeadLook>();
            if (controls) TestWorldBuilder.AddPilotControls(p);
            return p;
        }

        static (string label, string tex) PilotAssetInfo(PilotKind k) => k switch
        {
            PilotKind.Wolf => ("WolfPilot", "Wolf"),
            PilotKind.Wizard => ("WizardPilot", "Wizard"),
            PilotKind.Skeleton => ("SkeletonPilot", "Skeleton"),
            PilotKind.Bear => ("BearPilot", "Bear"),
            PilotKind.Fox => ("FoxPilot", "Fox"),
            PilotKind.Koi => ("KoiPilot", "Koi"),
            PilotKind.Lion => ("LionPilot", "Lion"),
            PilotKind.Penguin => ("PenguinPilot", "Penguin"),
            PilotKind.Spectre => ("SpectrePilot", "Spectre"),
            PilotKind.Weasel => ("WeaselPilot", "Weasel"),
            _ => ("TigerPilot", "Pilot"),
        };

        static GameObject Part(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        /// <summary>Crystal-clear lightly sky-tinted greenhouse canopy glass so both seated pilots read brightly from outside.</summary>
        static Material MakeBomberGlassMaterial()
        {
            string path = $"{Gen}/BomberGlass.mat";
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);   // double-sided glass
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            var tint = new Color(0.62f, 0.84f, 0.96f, 0.18f);
            m.SetColor("_BaseColor", tint);
            m.SetColor("_Color", tint);
            m.SetFloat("_Smoothness", 0.92f);
            m.SetFloat("_Metallic", 0.08f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh PersistMesh(Mesh mesh, string assetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mesh, assetPath);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // ---------- exact 6-plane AABB polygon splitting ----------

        struct Vert
        {
            public Vector3 pos;      // mesh local space
            public Vector3 rootPos;  // aircraft root space (for exact cutout box tests)
            public Vector3 norm;
            public Vector4 tan;
            public Vector2 uv;

            public static Vert Lerp(in Vert a, in Vert b, float t)
            {
                Vector3 n = Vector3.Lerp(a.norm, b.norm, t);
                if (n.sqrMagnitude > 1e-8f) n.Normalize();
                Vector4 tn = Vector4.Lerp(a.tan, b.tan, t);
                Vector3 t3 = new Vector3(tn.x, tn.y, tn.z);
                if (t3.sqrMagnitude > 1e-8f) t3.Normalize();
                return new Vert
                {
                    pos = Vector3.Lerp(a.pos, b.pos, t),
                    rootPos = Vector3.Lerp(a.rootPos, b.rootPos, t),
                    norm = n,
                    tan = new Vector4(t3.x, t3.y, t3.z, a.tan.w),
                    uv = Vector2.Lerp(a.uv, b.uv, t),
                };
            }
        }

        struct Tri { public Vert a, b, c; }

        static bool CarveMesh(Mesh src, Matrix4x4 localToRoot, CrewSpec spec,
                              out Mesh hullMesh, out Mesh glassMesh, out int glassTrisCount, out int doorTrisCount)
        {
            var verts = src.vertices;
            var norms = src.normals;
            var tans = src.tangents;
            var uvs = src.uv;
            bool hasNorms = norms != null && norms.Length == verts.Length;
            bool hasTans = tans != null && tans.Length == verts.Length;
            bool hasUvs = uvs != null && uvs.Length == verts.Length;

            // Precompute root-space positions once
            var rootPts = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++) rootPts[i] = localToRoot.MultiplyPoint3x4(verts[i]);

            Vert MakeVert(int idx) => new Vert
            {
                pos = verts[idx],
                rootPos = rootPts[idx],
                norm = hasNorms ? norms[idx] : Vector3.up,
                tan = hasTans ? tans[idx] : new Vector4(1, 0, 0, 1),
                uv = hasUvs ? uvs[idx] : Vector2.zero,
            };

            var hullTris = new List<Tri>(src.triangles.Length / 3 + 256);
            var glassTris = new List<Tri>(256);
            doorTrisCount = 0;

            var scratchA = new List<Tri>(16);
            var scratchB = new List<Tri>(16);
            var scratchIn = new List<Tri>(8);

            for (int sub = 0; sub < src.subMeshCount; sub++)
            {
                var idx = src.GetTriangles(sub);
                for (int t = 0; t + 2 < idx.Length; t += 3)
                {
                    int i0 = idx[t], i1 = idx[t + 1], i2 = idx[t + 2];
                    Vector3 p0 = rootPts[i0], p1 = rootPts[i1], p2 = rootPts[i2];

                    bool hitCockpit = spec.cockpitGlass.Overlaps(p0, p1, p2);
                    bool hitPort = spec.portDoor.Overlaps(p0, p1, p2);
                    bool hitStbd = spec.stbdDoor.Overlaps(p0, p1, p2);

                    var tri = new Tri { a = MakeVert(i0), b = MakeVert(i1), c = MakeVert(i2) };
                    if (!hitCockpit && !hitPort && !hitStbd)
                    {
                        hullTris.Add(tri);
                        continue;
                    }

                    scratchA.Clear();
                    scratchA.Add(tri);

                    // 1. Split against cockpit greenhouse box -> inside goes to glassTris, outside continues
                    if (hitCockpit)
                    {
                        scratchB.Clear();
                        scratchIn.Clear();
                        for (int k = 0; k < scratchA.Count; k++)
                            SplitTriByBox(scratchA[k], spec.cockpitGlass, scratchIn, scratchB);
                        glassTris.AddRange(scratchIn);
                        (scratchA, scratchB) = (scratchB, scratchA);
                    }

                    // 2. Split against port waist door box -> inside is removed cleanly
                    if (hitPort && scratchA.Count > 0)
                    {
                        scratchB.Clear();
                        scratchIn.Clear();
                        for (int k = 0; k < scratchA.Count; k++)
                            SplitTriByBox(scratchA[k], spec.portDoor, scratchIn, scratchB);
                        doorTrisCount += scratchIn.Count;
                        (scratchA, scratchB) = (scratchB, scratchA);
                    }

                    // 3. Split against starboard waist door box -> inside is removed cleanly
                    if (hitStbd && scratchA.Count > 0)
                    {
                        scratchB.Clear();
                        scratchIn.Clear();
                        for (int k = 0; k < scratchA.Count; k++)
                            SplitTriByBox(scratchA[k], spec.stbdDoor, scratchIn, scratchB);
                        doorTrisCount += scratchIn.Count;
                        (scratchA, scratchB) = (scratchB, scratchA);
                    }

                    hullTris.AddRange(scratchA);
                }
            }

            glassTrisCount = glassTris.Count;
            if (glassTrisCount == 0 && doorTrisCount == 0)
            {
                hullMesh = null;
                glassMesh = null;
                return false;
            }

            hullMesh = BuildMesh(src.name + "_HullMod", hullTris);
            glassMesh = glassTrisCount > 0 ? BuildMesh(src.name + "_GlassMod", glassTris) : null;
            return true;
        }

        /// <summary>Partitions a triangle cleanly along the 6 axis-aligned planes of box into insideTris and outsideTris.</summary>
        static void SplitTriByBox(in Tri tri, in CutBox box, List<Tri> insideTris, List<Tri> outsideTris)
        {
            var cur = new List<Vert>(8) { tri.a, tri.b, tri.c };
            var inPoly = new List<Vert>(8);
            var outPoly = new List<Vert>(8);

            // 6 inward-pointing plane tests (signed distance >= 0 means on the inside side of the plane)
            for (int plane = 0; plane < 6; plane++)
            {
                if (cur.Count < 3) return;
                inPoly.Clear();
                outPoly.Clear();

                int count = cur.Count;
                for (int i = 0; i < count; i++)
                {
                    Vert v0 = cur[i];
                    Vert v1 = cur[(i + 1) % count];
                    float d0 = PlaneDist(v0.rootPos, box, plane);
                    float d1 = PlaneDist(v1.rootPos, box, plane);
                    bool in0 = d0 >= -1e-5f;
                    bool in1 = d1 >= -1e-5f;

                    if (in0) inPoly.Add(v0);
                    else outPoly.Add(v0);

                    if (in0 != in1)
                    {
                        float t = Mathf.Clamp01(d0 / (d0 - d1));
                        Vert mid = Vert.Lerp(v0, v1, t);
                        inPoly.Add(mid);
                        outPoly.Add(mid);
                    }
                }

                // Anything strictly outside this plane is definitely outside the AABB -> emit to outsideTris immediately
                if (outPoly.Count >= 3) FanTriangulate(outPoly, outsideTris);

                cur.Clear();
                cur.AddRange(inPoly);
            }

            // Whatever survived all 6 planes lies strictly inside the box!
            if (cur.Count >= 3) FanTriangulate(cur, insideTris);
        }

        static float PlaneDist(in Vector3 p, in CutBox b, int plane) => plane switch
        {
            0 => p.x - b.minX,
            1 => b.maxX - p.x,
            2 => p.y - b.minY,
            3 => b.maxY - p.y,
            4 => p.z - b.minZ,
            _ => b.maxZ - p.z,
        };

        static void FanTriangulate(List<Vert> poly, List<Tri> dest)
        {
            Vert v0 = poly[0];
            for (int i = 1; i + 1 < poly.Count; i++)
                dest.Add(new Tri { a = v0, b = poly[i], c = poly[i + 1] });
        }

        static Mesh BuildMesh(string name, List<Tri> tris)
        {
            int n = tris.Count * 3;
            var v = new Vector3[n];
            var nm = new Vector3[n];
            var tn = new Vector4[n];
            var uv = new Vector2[n];
            var idx = new int[n];
            for (int i = 0; i < tris.Count; i++)
            {
                int k = i * 3;
                var t = tris[i];
                v[k] = t.a.pos; nm[k] = t.a.norm; tn[k] = t.a.tan; uv[k] = t.a.uv; idx[k] = k;
                v[k + 1] = t.b.pos; nm[k + 1] = t.b.norm; tn[k + 1] = t.b.tan; uv[k + 1] = t.b.uv; idx[k + 1] = k + 1;
                v[k + 2] = t.c.pos; nm[k + 2] = t.c.norm; tn[k + 2] = t.c.tan; uv[k + 2] = t.c.uv; idx[k + 2] = k + 2;
            }
            var m = new Mesh { name = name, indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.vertices = v;
            m.normals = nm;
            m.tangents = tn;
            m.uv = uv;
            m.triangles = idx;
            m.RecalculateBounds();
            return m;
        }
    }
}
