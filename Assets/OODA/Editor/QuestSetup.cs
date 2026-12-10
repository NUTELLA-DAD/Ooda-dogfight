using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace Ooda.EditorTools
{
    /// <summary>
    /// The Quest side of the project (see Quest/QuestRoomMode.cs): XR, Meta's settings and the Android player settings, all for
    /// the Android target only, so the Windows game keeps its own settings and runs without XR.
    ///   OODA > Quest > Set Up Android For Quest: OpenXR as the Android XR provider with Meta's feature group, Meta Quest
    ///     support and the Touch controller profiles; Meta's project config (scene, anchors, passthrough); IL2CPP ARM64,
    ///     Vulkan, API 32+; then Meta's Project Setup Tool fixes for Android.
    ///   OODA > Quest > Build Quest APK: the Quest build profile (QuestSceneBuilder makes it) into an APK.
    /// From the command line (the Android target must be active, so -buildTarget Android):
    ///   Unity -batchmode -quit -buildTarget Android -projectPath . -executeMethod Ooda.EditorTools.QuestSetup.SetUpAndroid
    ///   ... -executeMethod Ooda.EditorTools.QuestSceneBuilder.Build
    ///   ... -executeMethod Ooda.EditorTools.QuestSetup.BuildApk -buildPath C:\OODA\quest\OODA-Quest.apk
    /// </summary>
    public static class QuestSetup
    {
        public const string ProfilePath = "Assets/Settings/Build Profiles/Quest.asset";
        public const string AndroidId = "com.nutelladad.furball";
        static readonly NamedBuildTarget Android = NamedBuildTarget.Android;

        [MenuItem("OODA/Quest/Set Up Android For Quest")]
        public static void SetUpAndroid()
        {
            // shared with the Windows game, so kept as they are whatever Meta's fixes say
            var colourBefore = PlayerSettings.colorSpace;
            var stereoBefore = PlayerSettings.stereoRenderingPath;
            var standaloneDefines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone);
            XrForAndroid();
            MetaProjectConfig();
            AndroidPlayer();
            MetaFixes();
            if (PlayerSettings.colorSpace != colourBefore)
            {
                Debug.Log($"OODA Quest: colour space put back to {colourBefore} (it is shared with the Windows game)");
                PlayerSettings.colorSpace = colourBefore;
            }
            if (PlayerSettings.stereoRenderingPath != stereoBefore)
            {
                Debug.Log($"OODA Quest: stereo rendering path put back to {stereoBefore} (shared; OpenXR sets its own on Android)");
                PlayerSettings.stereoRenderingPath = stereoBefore;
            }
            if (PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone) != standaloneDefines)
            {
                Debug.Log($"OODA Quest: Standalone defines put back to '{standaloneDefines}'");
                PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Standalone, standaloneDefines);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("OODA Quest: Android set up for Quest.");
            if (Application.isBatchMode) EditorApplication.Exit(0);   // some of Meta's checks leave async work that would time the batch run out
        }

        /// <summary>OpenXR as the Android provider, the Meta XR feature group, Meta Quest support and the Touch profiles.
        /// Standalone gets no loader, so the Windows game starts without XR.</summary>
        static void XrForAndroid()
        {
            var getOrCreate = typeof(XRGeneralSettingsPerBuildTarget).GetMethod("GetOrCreate", BindingFlags.NonPublic | BindingFlags.Static);
            var perTarget = (XRGeneralSettingsPerBuildTarget)getOrCreate.Invoke(null, null);
            if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
                perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            var general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            general.InitManagerOnStart = true;
            bool assigned = XRPackageMetadataStore.AssignLoader(general.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Android);
            EditorUtility.SetDirty(perTarget); EditorUtility.SetDirty(general); EditorUtility.SetDirty(general.Manager);
            var standalone = perTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.Standalone);
            Debug.Log($"OODA Quest: OpenXR loader on Android {(assigned ? "assigned" : "already there")}; Standalone loaders: {(standalone == null ? 0 : standalone.activeLoaders.Count)}");

            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            var set = OpenXRFeatureSetManager.GetFeatureSetWithId(BuildTargetGroup.Android, "com.meta.openxr.featureset.metaxr");
            if (set != null) { set.isEnabled = true; OpenXRFeatureSetManager.SetFeaturesFromEnabledFeatureSets(BuildTargetGroup.Android); }
            else Debug.LogWarning("OODA Quest: no Meta XR feature group found for Android");
            var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            foreach (var f in openxr.GetFeatures())
            {
                bool want = f is MetaQuestFeature || f is OculusTouchControllerProfile || f is MetaQuestTouchPlusControllerProfile
                            || f.GetType().Name == "MetaXRFeature";
                if (want && !f.enabled) f.enabled = true;
                EditorUtility.SetDirty(f);
            }
            EditorUtility.SetDirty(openxr);
            Debug.Log("OODA Quest: Android OpenXR features on: " + string.Join(", ", openxr.GetFeatures().Where(f => f.enabled).Select(f => f.GetType().Name)));
        }

        /// <summary>Meta's project config: the room scan (scene), anchors and passthrough, which put the permissions and
        /// features (com.oculus.permission.USE_SCENE, passthrough) into the Android manifest at build time.</summary>
        static void MetaProjectConfig()
        {
            var c = OVRProjectConfig.CachedProjectConfig;
            c.sceneSupport = OVRProjectConfig.FeatureSupport.Required;
            c.anchorSupport = OVRProjectConfig.AnchorSupport.Enabled;
            c.insightPassthroughSupport = OVRProjectConfig.FeatureSupport.Required;
            c.handTrackingSupport = OVRProjectConfig.HandTrackingSupport.ControllersOnly;
            OVRProjectConfig.CommitProjectConfig(c);
            Debug.Log("OODA Quest: Meta project config: scene required, anchors on, passthrough required, controllers only");
        }

        /// <summary>The Android player settings Quest needs. Each one is per platform, so the Windows settings don't move.</summary>
        static void AndroidPlayer()
        {
            PlayerSettings.SetApplicationIdentifier(Android, AndroidId);
            PlayerSettings.SetScriptingBackend(Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            if (PlayerSettings.Android.minSdkVersion < AndroidSdkVersions.AndroidApiLevel32)
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            EditorUserBuildSettings.buildAppBundle = false;
            Debug.Log($"OODA Quest: Android player: {AndroidId}, IL2CPP ARM64, Vulkan, min API {(int)PlayerSettings.Android.minSdkVersion}, target {PlayerSettings.Android.targetSdkVersion}");
        }

        /// <summary>Meta's Project Setup Tool: every outstanding fix it can apply for Android (required and recommended), logged.</summary>
        static void MetaFixes()
        {
            var setup = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("OVRProjectSetup")).FirstOrDefault(t => t != null);
            var fix = setup?.GetMethods(BindingFlags.NonPublic | BindingFlags.Static).FirstOrDefault(m => m.Name == "FixTasks" && m.GetParameters().Length == 6);
            if (fix == null) { Debug.LogWarning("OODA Quest: Meta's Project Setup Tool not found"); return; }
            var ps = fix.GetParameters();
            var taskType = ps[1].ParameterType.GetGenericArguments()[0].GetGenericArguments()[0];
            var filter = Delegate.CreateDelegate(ps[1].ParameterType, typeof(QuestSetup).GetMethod(nameof(Skip), BindingFlags.NonPublic | BindingFlags.Static).MakeGenericMethod(taskType));
            for (int pass = 0; pass < 3; pass++)   // a fix can open up another
                fix.Invoke(null, new object[] { BuildTargetGroup.Android, filter, Enum.ToObject(ps[2].ParameterType, 3), true, null, false });
            LogOutstanding(setup);
        }

        /// <summary>
        /// Which of Meta's fixes to leave alone: the Rendering, Quality and Physics groups change the URP asset, its renderer,
        /// the quality levels and physics, which the Windows game shares (HDR and the depth texture off, one pixel light...),
        /// and the XR Simulator task downloads and installs Meta's simulator. Everything else (Android, manifest, features) runs.
        /// </summary>
        static System.Collections.Generic.List<T> Skip<T>(System.Collections.Generic.IEnumerable<T> tasks)
        {
            var keep = new System.Collections.Generic.List<T>();
            foreach (var t in tasks)
            {
                var tt = t.GetType();
                string group = tt.GetProperty("Group")?.GetValue(t)?.ToString() ?? "";
                string msg = Describe(tt.GetProperty("Message")?.GetValue(t));
                bool skip = group == "Rendering" || group == "Quality" || group == "Physics" || msg.Contains("Simulator");
                Debug.Log($"OODA Quest: Meta setup {(skip ? "SKIPPED" : "fixing")} [{group}] {msg}");
                if (!skip) keep.Add(t);
            }
            return keep;
        }

        static string Describe(object lambda)
        {
            if (lambda == null) return "";
            var get = lambda.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .FirstOrDefault(m => m.Name == "GetValue" && m.GetParameters().Length == 1);
            try { return get?.Invoke(lambda, new object[] { BuildTargetGroup.Android })?.ToString() ?? lambda.ToString(); }
            catch { return lambda.ToString(); }
        }

        /// <summary>What Meta's tool still reports for Android after the fixes (for the log).</summary>
        static void LogOutstanding(Type setup)
        {
            try
            {
                var registry = setup.GetProperty("Registry", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
                var getTasks = registry?.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).FirstOrDefault(m => m.Name == "GetTasks" && m.GetParameters().Length >= 1);
                if (getTasks == null) return;
                var args = getTasks.GetParameters().Select(p => p.ParameterType == typeof(BuildTargetGroup) ? (object)BuildTargetGroup.Android : p.ParameterType == typeof(bool) ? (object)false : null).ToArray();
                foreach (var t in (System.Collections.IEnumerable)getTasks.Invoke(registry, args))
                {
                    var tt = t.GetType();
                    bool done = (bool)tt.GetMethod("IsDone").Invoke(t, new object[] { BuildTargetGroup.Android });
                    if (done) continue;
                    object level = tt.GetMethod("ComputeLevel")?.Invoke(t, new object[] { BuildTargetGroup.Android });
                    object msg = tt.GetMethod("GetMessage")?.Invoke(t, new object[] { BuildTargetGroup.Android });
                    Debug.Log($"OODA Quest: Meta setup still open ({level}): {msg}");
                }
            }
            catch (Exception e) { Debug.Log("OODA Quest: couldn't list Meta's open tasks: " + e.Message); }
        }

        const string ArtFolder = "Assets/OODA/Art";
        const int QuestMaxSize = 1024;

        /// <summary>
        /// Android-only import overrides for the aircraft, pilot and scenery art: at most 1024 px, ASTC 6x6. On the Quest the
        /// aircraft are chess pieces a hand's width long, so 1024 is plenty (it quarters the 2048 and 4096 liveries). The
        /// default (Windows) settings are left as they are; a texture already set this way isn't touched, so a rerun is quiet.
        /// </summary>
        [MenuItem("OODA/Quest/Shrink Textures For Quest")]
        public static void ShrinkTextures()
        {
            int changed = 0, seen = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;
                seen++;
                var android = ti.GetPlatformTextureSettings("Android");
                int size = Math.Min(QuestMaxSize, ti.maxTextureSize);   // never larger than the texture's own cap
                if (android.overridden && android.maxTextureSize == size && android.format == TextureImporterFormat.ASTC_6x6) continue;
                android.overridden = true;
                android.maxTextureSize = size;
                android.format = TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(android);
                ti.SaveAndReimport();
                changed++;
            }
            Debug.Log($"OODA Quest: Android texture overrides (max {QuestMaxSize}, ASTC 6x6) on {changed} of {seen} textures under {ArtFolder}");
        }

        [MenuItem("OODA/Quest/Build Quest APK")]
        public static void BuildApk()
        {
            ShrinkTextures();
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-buildPath");
            string path = at >= 0 && at + 1 < args.Length ? args[at + 1] : Path.Combine("Builds", "Quest", "OODA-Quest.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if (profile == null) { Debug.LogError($"OODA Quest: no build profile at {ProfilePath}: run OODA > Quest > Build Quest Room Scene first"); if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            EditorUserBuildSettings.buildAppBundle = false;
            // Meta's plugin under OpenXR only builds with Linear colour, but the colour space is one setting for every
            // platform and the Windows game is made in Gamma: so Linear just for this build, then back
            var colour = PlayerSettings.colorSpace;
            BuildReport report;
            try
            {
                if (colour != ColorSpace.Linear) { Debug.Log("OODA Quest: Linear colour for the Quest build only"); PlayerSettings.colorSpace = ColorSpace.Linear; }
                report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions { buildProfile = profile, locationPathName = path, options = BuildOptions.None });
            }
            finally
            {
                if (PlayerSettings.colorSpace != colour) { PlayerSettings.colorSpace = colour; AssetDatabase.SaveAssets(); Debug.Log($"OODA Quest: colour space back to {colour}"); }
            }
            Debug.Log($"OODA: Quest build {report.summary.result} to {path}: {report.summary.totalErrors} errors, {report.summary.totalSize / 1048576} MB");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>The Android build profile with the Quest scenes, made or updated (the Windows scene list is untouched).</summary>
        public static BuildProfile Profile(params string[] scenes)
        {
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if (profile == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath));
                var util = typeof(BuildProfile).Assembly.GetType("UnityEditor.Build.Profile.BuildProfileModuleUtil");
                var guid = (GUID)util.GetMethod("GetPlatformId", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                    .Invoke(null, new object[] { BuildTarget.Android, StandaloneBuildSubtarget.Default });
                var create = typeof(BuildProfile).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                    .First(m => m.Name == "CreateInstance" && m.GetParameters().Length == 2 && m.GetParameters()[1].ParameterType == typeof(string));
                create.Invoke(null, new object[] { guid, ProfilePath });
                AssetDatabase.Refresh();
                profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            }
            profile.overrideGlobalScenes = true;
            profile.scenes = scenes.Select(s => new EditorBuildSettingsScene(s, true)).ToArray();
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            Debug.Log($"OODA Quest: build profile {ProfilePath}: {string.Join(", ", scenes)}");
            return profile;
        }
    }
}
