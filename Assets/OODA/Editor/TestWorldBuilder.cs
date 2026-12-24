using System.IO;
using System.Linq;
using Ooda.CameraSystem;
using Ooda.Flight;
using Ooda.Pilot;
using Ooda.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Ooda.EditorTools
{
    /// <summary>
    /// OODA > Build Test World: sets up URP if the project has no pipeline yet, the import settings for the
    /// P-51 and the tiger pilot, their materials, the pilot's animator, the P-51 prefab, and a test scene
    /// (island terrain, sea, clouds, towers, sun, the camera rig). Safe to run again: it rebuilds what it made.
    /// </summary>
    public static class TestWorldBuilder
    {
        const string Root = "Assets/OODA";
        const string Art = Root + "/Art";
        const string Gen = Root + "/Generated";
        const string P51Fbx = Art + "/P51/P51.fbx";
        const string PilotFbx = Art + "/TigerPilot/TigerPilot.fbx";
        internal const string ScenePath = Root + "/Scenes/TestWorld.unity";
        const string PrefabPath = Root + "/Prefabs/P51.prefab";

        const float PlaneSmoothingAngle = 80f;
        /// <summary>The P-51's other paint jobs (Art/P51/P51_&lt;name&gt;_BaseColor.png), for when more than one flies.</summary>
        internal static readonly string[] P51Liveries = { "Blue", "Yellow", "Green" };

        [MenuItem("OODA/Build Test World")]
        public static void Build()
        {
            foreach (var d in new[] { Gen, Root + "/Scenes", Root + "/Prefabs", Root + "/Settings" })
                Directory.CreateDirectory(d);
            EnsureUrp();
            ConfigureImports();
            PilotCast.Prepare();     // all four pilots imported and their animators made before any prefab uses them
            var mats = MakeMaterials();
            var controller = MakePilotAnimator();
            var prefab = MakePlanePrefab(mats, controller);
            MakeScene(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("OODA: test world built. Press Play.");
        }

        // ---------- URP ----------

        static void EnsureUrp()
        {
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset existing) { TuneQuality(existing); return; }
            var data = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(data, Root + "/Settings/OODA_Renderer.asset");
            var urp = UniversalRenderPipelineAsset.Create(data);
            AssetDatabase.CreateAsset(urp, Root + "/Settings/OODA_URP.asset");
            GraphicsSettings.defaultRenderPipeline = urp;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            Debug.Log("OODA: created a URP asset and set it as the render pipeline.");
            TuneQuality(urp);
        }

        /// <summary>
        /// Sharp by default, on every run so existing projects get it too: full render scale, 4x MSAA, HDR, big soft shadows
        /// out to 3 km in 4 cascades, and in every quality level the pipeline, forced anisotropic filtering and full-res textures.
        /// </summary>
        static void TuneQuality(UniversalRenderPipelineAsset urp)
        {
            var so = new SerializedObject(urp);
            void Set(string prop, System.Action<SerializedProperty> set)
            {
                var p = so.FindProperty(prop);
                if (p != null) set(p); else Debug.LogWarning($"OODA: URP asset has no {prop}.");
            }
            Set("m_RenderScale", p => p.floatValue = 1f);
            Set("m_MSAA", p => p.intValue = 4);
            Set("m_SupportsHDR", p => p.boolValue = true);
            Set("m_UpscalingFilter", p => p.intValue = 0); // automatic
            Set("m_MainLightShadowsSupported", p => p.boolValue = true);
            Set("m_MainLightShadowmapResolution", p => p.intValue = 4096);
            Set("m_AdditionalLightsShadowmapResolution", p => p.intValue = 2048);
            Set("m_ShadowDistance", p => p.floatValue = 3000f);
            Set("m_ShadowCascadeCount", p => p.intValue = 4);
            Set("m_Cascade4Split", p => p.vector3Value = new Vector3(0.02f, 0.08f, 0.3f)); // 60 m, 240 m, 900 m, 3 km
            Set("m_SoftShadowsSupported", p => p.boolValue = true);
            Set("m_RequireDepthTexture", p => p.boolValue = true);   // the water reads it for its depth and shore foam
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            ToonWorld.EnsureInk(urp);

            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.globalTextureMipmapLimit = 0;
            }
            QualitySettings.SetQualityLevel(current, false);

            // The planes' and pilots' textures: mipmapped, and filtered well at the grazing angles a wing is seen at.
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art }))
            {
                var ti = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                string tp = AssetDatabase.GUIDToAssetPath(guid);
                int size = tp.EndsWith("_BaseColor.png") || tp.EndsWith("Cockpit_Atlas.png") ? 4096 : 2048;   // the cleaned paint is 4K
                if (ti == null || (ti.mipmapEnabled && ti.anisoLevel == 8 && ti.maxTextureSize == size)) continue;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 8;
                ti.maxTextureSize = size;
                ti.SaveAndReimport();
            }
            Debug.Log($"OODA: quality tuned (URP {urp.name}: MSAA 4x, shadows 4096 to 3 km in 4 cascades; {QualitySettings.names.Length} quality levels, current {QualitySettings.names[current]}).");
        }

        // ---------- imports ----------

        static void ConfigureImports()
        {
            var plane = (ModelImporter)AssetImporter.GetAtPath(P51Fbx);
            plane.materialImportMode = ModelImporterMaterialImportMode.None;
            plane.animationType = ModelImporterAnimationType.None;
            plane.importAnimation = false;
            // The file's own normals are noisy, which shows as jagged glints on the polished metal: let Unity smooth them.
            plane.importNormals = ModelImporterNormals.Calculate;
            plane.normalSmoothingSource = ModelImporterNormalSmoothingSource.FromAngle;
            plane.normalSmoothingAngle = PlaneSmoothingAngle;
            plane.importTangents = ModelImporterTangents.CalculateMikk;
            plane.SaveAndReimport();

            ImportPilot(PilotFbx, "TigerPilot");

            foreach (var t in new[] { Art + "/P51/P51_MetallicSmoothness.png", Art + "/TigerPilot/Pilot_MetallicSmoothness.png" }
                         .Concat(P51Liveries.Select(n => Art + $"/P51/P51_{n}_MetallicSmoothness.png")))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(t);
                ti.sRGBTexture = false;
                ti.SaveAndReimport();
            }
        }

        // ---------- materials ----------

        internal class Mats { public Material plane, canopy, cockpit, pilot, terrain, water, cloud, towerRed, towerWhite; }

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        internal static Material Mat(string name, Color color, float smooth = 0.3f, float metal = 0f)
        {
            string path = $"{Gen}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = Lit;
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The toon look (Fx/ToonLit.shader): two-tone light, rim, drawn horizon in the metal, inked outline.
        /// It keeps Lit's property names, so tints, heat glow and the rest work on it unchanged.</summary>
        internal static Shader Toon => Shader.Find("Ooda/ToonLit");

        internal static Material Textured(string name, string baseMap, string metalSmooth, bool toon = false)
        {
            var m = Mat(name, Color.white, 1f, 1f);
            if (toon && Toon != null) m.shader = Toon;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap));
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap));
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(metalSmooth));
            m.SetFloat("_SmoothnessTextureChannel", 0);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            return m;
        }

        internal static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", 0);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        internal static Mats MakeMaterials()
        {
            var r = new Mats
            {
                plane = Textured("P51", Art + "/P51/P51_BaseColor.png", Art + "/P51/P51_MetallicSmoothness.png", toon: true),
                pilot = Textured("TigerPilot", Art + "/TigerPilot/Pilot_BaseColor.png", Art + "/TigerPilot/Pilot_MetallicSmoothness.png", toon: true),
                canopy = Mat("P51_CanopyGlass", new Color(0.92f, 0.96f, 1f, 0.06f), 0.8f),
                cockpit = Mat("P51_Cockpit", new Color(0.13f, 0.15f, 0.10f), 0.2f),
                water = ToonWorld.Water(Mat("Sea", new Color(0.08f, 0.22f, 0.35f), 0.85f), sea: true),   // (every builder makes it: each keeps it toon)
                cloud = Mat("Cloud", new Color(1f, 1f, 1f), 0f),
                towerRed = Mat("TowerRed", new Color(0.8f, 0.12f, 0.1f), 0.3f),
                towerWhite = Mat("TowerWhite", new Color(0.92f, 0.92f, 0.9f), 0.3f),
            };
            // clear glass: no painted texture (it had baked reflections in it), no sky reflections, only the sun's glint,
            // and seen from outside only, so it is clear from the cockpit
            r.canopy.SetTexture("_BaseMap", null);
            r.canopy.SetTexture("_MainTex", null);
            MakeTransparent(r.canopy);
            r.canopy.SetFloat("_Cull", (float)CullMode.Back);
            r.canopy.SetFloat("_EnvironmentReflections", 0);
            r.canopy.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            r.canopy.SetFloat("_BlendModePreserveSpecular", 0); // straight alpha: the glint fades with the glass
            r.canopy.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            r.cloud.SetColor("_EmissionColor", new Color(0.35f, 0.35f, 0.38f));
            r.cloud.EnableKeyword("_EMISSION");

            var terrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit") ?? Shader.Find("Nature/Terrain/Standard");
            string tp = $"{Gen}/Terrain.mat";
            r.terrain = AssetDatabase.LoadAssetAtPath<Material>(tp);
            if (r.terrain == null) { r.terrain = new Material(terrainShader); AssetDatabase.CreateAsset(r.terrain, tp); }
            return r;
        }

        // ---------- pilot animator ----------

        static RuntimeAnimatorController MakePilotAnimator() => MakePilotController(PilotFbx, "TigerPilot");

        /// <summary>
        /// A pilot with finger bones (LeftIndexProximal and so on) has his clips move every bone of the rig, not only
        /// the Humanoid ones: a Humanoid clip drops the curves of the other bones (fingers, ears, tail) unless its mask
        /// names them. The fingers are left out of the avatar on purpose: mapped, their curls went through the muscle
        /// space and came out as a third of what was authored.
        /// </summary>
        static void AnimateExtraBones(string fbx, ModelImporterClipAnimation[] clips)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (go == null || !go.GetComponentsInChildren<Transform>(true).Any(t => t.name == "LeftIndexProximal")) return;
            var mask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, true);
            mask.AddTransformPath(go.transform, true);
            for (int i = 0; i < mask.transformCount; i++) mask.SetTransformActive(i, true);
            foreach (var c in clips)
            {
                c.maskType = ClipAnimationMaskType.CreateFromThisModel;
                c.ConfigureClipFromMask(mask);
            }
            Object.DestroyImmediate(mask);
        }

        /// <summary>A pilot FBX as a Humanoid with one clip per take (named after the take), the root locked in his seat.</summary>
        internal static void ImportPilot(string fbx, string label)
        {
            var pilot = (ModelImporter)AssetImporter.GetAtPath(fbx);
            pilot.materialImportMode = ModelImporterMaterialImportMode.None;
            pilot.animationType = ModelImporterAnimationType.Human;
            pilot.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            pilot.importAnimation = true;
            pilot.animationCompression = ModelImporterAnimationCompression.Off;   // keyframe reduction roughened the small moves
            pilot.importBlendShapes = true;                                       // the eyelids (PilotFace)
            // a pilot with eyelids also exports an empty take per clip for its shape keys ("Key|..."): not clips
            var clips = pilot.defaultClipAnimations.Where(c => !(c.takeName ?? c.name).StartsWith("Key|")).ToArray();
            foreach (var c in clips)
            {
                string take = c.takeName ?? c.name;
                c.name = take.Substring(take.LastIndexOf('|') + 1);
                c.loopTime = c.name == "Fly" || c.name == "Seated";
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            AnimateExtraBones(fbx, clips);
            pilot.clipAnimations = clips;
            pilot.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
            if (avatar != null && avatar.isValid && avatar.isHuman) Debug.Log($"OODA: {label} avatar is valid (Humanoid), clips: {string.Join(", ", clips.Select(c => c.name))}.");
            else Debug.LogError($"OODA: {label} avatar is not a valid humanoid (found: {avatar != null}, valid: {avatar?.isValid}, human: {avatar?.isHuman}).");
        }

        /// <summary>
        /// The pilot's animator: Fly (hands on the stick and throttle) as the base, and a state per gesture
        /// (Instruments, ShakeFist, CheckSix, Cheer, Flinch), each entered by the trigger of the same name and
        /// going back to Fly when it ends. IK Pass is on for the head look and the hands.
        /// </summary>
        internal static RuntimeAnimatorController MakePilotController(string fbx, string name)
        {
            string path = $"{Gen}/{name}.controller";
            // made again in place when it is there, so the prefabs that already use it (the other pilots seated in
            // every fighter, PilotCast) keep their reference to it
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (ctrl == null || ctrl.layers.Length == 0)
            {
                AssetDatabase.DeleteAsset(path);
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            }
            else
            {
                foreach (var p in ctrl.parameters) ctrl.RemoveParameter(p);
                var old = ctrl.layers[0].stateMachine;
                foreach (var t in old.anyStateTransitions) old.RemoveAnyStateTransition(t);
                foreach (var st in old.states) old.RemoveState(st.state);
                while (ctrl.layers.Length > 1) ctrl.RemoveLayer(ctrl.layers.Length - 1);
            }
            var all = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
            AnimationClip Clip(string n) => all.FirstOrDefault(c => c.name == n);
            var layers = ctrl.layers;
            layers[0].iKPass = true;
            ctrl.layers = layers;
            var sm = ctrl.layers[0].stateMachine;
            var fly = sm.AddState("Fly");
            fly.motion = Clip("Fly") ?? Clip("Seated") ?? all.FirstOrDefault();
            sm.defaultState = fly;
            if (Clip("Fly") == null) Debug.LogWarning($"OODA: no Fly clip in {fbx}; the pilot just sits.");
            foreach (var g in new[] { "Instruments", "ShakeFist", "CheckSix", "Cheer", "Flinch" })
            {
                var clip = Clip(g);
                if (clip == null) continue;
                ctrl.AddParameter(g, AnimatorControllerParameterType.Trigger);
                var st = sm.AddState(g);
                st.motion = clip;
                var go = sm.AddAnyStateTransition(st);
                go.AddCondition(AnimatorConditionMode.If, 0, g);
                go.hasExitTime = false;
                go.duration = g == "Flinch" ? 0.05f : 0.2f;
                go.canTransitionToSelf = false;
                var back = st.AddTransition(fly);
                back.hasExitTime = true;
                back.exitTime = 0.9f;
                back.duration = 0.25f;
            }
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        /// <summary>The cockpit interiors' material: one atlas of flat paint swatches and the instrument panel.</summary>
        internal static Material CockpitMat()
        {
            var m = Mat("Cockpit", Color.white, 0.25f, 0f);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/Cockpit/Cockpit_Atlas.png");
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            return m;
        }

        /// <summary>The pilot works the cockpit: hands on the stick and throttle, the needles live, gestures.</summary>
        internal static void AddPilotControls(GameObject pilot)
        {
            if (pilot.GetComponent<PilotControls>() == null) pilot.AddComponent<PilotControls>();
        }

        // ---------- plane prefab ----------

        /// <summary>
        /// Where a cartoon pilot sits: scaled up so he nearly overfills the cockpit with his head well out, raised by
        /// <c>lift</c>, and his forearms on the rails, which are <c>railHalfWidth</c> either side of the centre line,
        /// <c>railHeight</c> above PilotMount and <c>railForward</c> ahead of it (all in metres of the plane).
        /// </summary>
        internal struct Seat { public float scale, lift, back, railHalfWidth, railHeight, railForward; }

        // Cartoon size, no glass: the tiger nearly overfills the cockpit with his forearms on the rails (1.2 fitted under the canopy).
        static readonly Seat TigerSeat = new Seat { scale = 1.55f, lift = -0.33f, back = 0f, railHalfWidth = 0.45f, railHeight = 0.72f, railForward = 0.28f };

        /// <summary>No glass: the canopy is hidden, so the pilot sits in the open.</summary>
        internal static void HideCanopy(GameObject model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (r.name.Contains("Canopy")) r.enabled = false;
        }

        internal static void SeatPilot(GameObject pilot, Transform mount, Seat seat)
        {
            pilot.transform.SetParent(mount, false);
            pilot.transform.localPosition = new Vector3(0, seat.lift, -seat.back);
            pilot.transform.localRotation = Quaternion.identity;
            pilot.transform.localScale = Vector3.one * seat.scale;
            Transform Rail(string name, float side)
            {
                var old = mount.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var t = new GameObject(name).transform;
                t.SetParent(mount, false);
                t.localPosition = new Vector3(side * seat.railHalfWidth, seat.railHeight, seat.railForward);
                return t;
            }
            var rails = pilot.GetComponent<PilotRails>() ?? pilot.AddComponent<PilotRails>();
            rails.railL = Rail("RailL", -1);
            rails.railR = Rail("RailR", 1);
        }

        internal static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = FindDeep(c, name); if (f != null) return f; }
            return null;
        }

        static GameObject MakePlanePrefab(Mats mats, RuntimeAnimatorController pilotCtrl)
        {
            var root = new GameObject("P51");
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            root.AddComponent<PlaneInput>();
            var ac = root.AddComponent<AircraftController>();

            string perfPath = Root + "/Settings/P51D.asset";
            var perf = AssetDatabase.LoadAssetAtPath<AircraftPerformance>(perfPath);
            if (perf == null) { perf = ScriptableObject.CreateInstance<AircraftPerformance>(); AssetDatabase.CreateAsset(perf, perfPath); }
            ac.performance = perf;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(P51Fbx));
            model.transform.SetParent(root.transform, false);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                Material m = r.name.StartsWith("Pit_") ? CockpitMat() : r.name.Contains("Canopy") ? mats.canopy : r.name.Contains("Cockpit") ? mats.cockpit : mats.plane;
                if (r.name.StartsWith("Pit_")) r.shadowCastingMode = ShadowCastingMode.Off;   // a tub in a tub: its own shadows only add noise
                r.sharedMaterials = Enumerable.Repeat(m, r.sharedMaterials.Length).ToArray();
                if (r.name.Contains("Canopy")) r.shadowCastingMode = ShadowCastingMode.Off;
            }

            var spin = root.AddComponent<PropellerSpin>();
            spin.aircraft = ac;
            spin.propeller = FindDeep(model.transform, "P51_Propeller");
            // a paint job of its own for each P-51 in the air
            var livery = root.AddComponent<PlaneLivery>();
            livery.standard = mats.plane;
            livery.others = P51Liveries.Select(n => Textured("P51_" + n, Art + $"/P51/P51_{n}_BaseColor.png", Art + $"/P51/P51_{n}_MetallicSmoothness.png", toon: true)).ToArray();
            root.AddComponent<ControlSurfaces>();   // ailerons, elevators and rudder swing with the flying

            HideCanopy(model);
            var mount = FindDeep(model.transform, "PilotMount");
            if (mount == null) { Debug.LogWarning("OODA: no PilotMount in P51.fbx."); mount = root.transform; }
            var pilot = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PilotFbx));
            SeatPilot(pilot, mount, TigerSeat);
            foreach (var r in pilot.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = Enumerable.Repeat(mats.pilot, r.sharedMaterials.Length).ToArray();
            var anim = pilot.GetComponent<Animator>();
            if (anim == null) anim = pilot.AddComponent<Animator>();
            anim.runtimeAnimatorController = pilotCtrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var look = pilot.AddComponent<PilotHeadLook>();
            look.aircraft = ac;
            AddPilotControls(pilot);
            PilotCast.AddRoster(root, pilot, Ooda.Turn.Core.PilotKind.Tiger);   // the wolf, the wizard, the skeleton and the bear too, hidden

            var hud = root.AddComponent<FlightHud>();
            hud.aircraft = ac;
            PaintLayout.Bake(root, mats.plane);   // where its parts are, for the player's paint

            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        // ---------- scene ----------

        static void MakeScene(GameObject planePrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var mats = MakeMaterials();

            var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(l => l.type == LightType.Directional);
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 2000f;
            RenderSettings.fogEndDistance = 24000f;
            RenderSettings.fogColor = new Color(0.68f, 0.78f, 0.90f);

            var terrain = AlpineWorld.Build(mats);
            MakeSea(mats);
            AlpineWorld.MakeClouds(terrain);

            // free flight starts low over the lake at the foot of the main valley, heading up it
            var plane = (GameObject)PrefabUtility.InstantiatePrefab(planePrefab);
            plane.transform.SetPositionAndRotation(AlpineWorld.FreeFlightSpawn, Quaternion.identity);

            var cam = Camera.main;
            cam.transform.position = plane.transform.position - Vector3.forward * 16f + Vector3.up * 4f;
            var rig = cam.gameObject.AddComponent<CameraRig>();
            rig.aircraft = plane.GetComponent<AircraftController>();
            rig.cockpitEye = FindDeep(plane.transform, "CockpitCamera");
            rig.pilot = plane.GetComponentInChildren<PilotHeadLook>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        internal static Texture2D MakeNoiseTexture(string name, Color a, Color b)
        {
            string path = $"{Gen}/{name}.png";
            var tex = new Texture2D(256, 256, TextureFormat.RGB24, true);
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.6f + Mathf.PerlinNoise(x * 0.31f, y * 0.29f) * 0.4f;
                    tex.SetPixel(x, y, Color.Lerp(a, b, n));
                }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void MakeSea(Mats mats)
        {
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "Sea";
            sea.transform.position = Vector3.zero;
            sea.transform.localScale = new Vector3(40000f, 1f, 40000f); // 400 km: past the far clip from any height
            sea.GetComponent<Renderer>().sharedMaterial = mats.water;
            sea.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

    }
}
