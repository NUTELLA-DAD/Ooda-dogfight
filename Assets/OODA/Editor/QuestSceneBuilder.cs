#if OODA_QUEST
using System.Linq;
using Meta.XR.MRUtilityKit;
using Ooda.Quest;
using Ooda.Turn;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ooda.EditorTools
{
    /// <summary>
    /// OODA > Quest > Build Quest Room Scene: QuestRoom.unity, the turn battle seen through passthrough in the player's room
    /// (Quest/QuestRoomMode.cs). It is a copy of TurnBattle.unity with Meta's camera rig in place of the battle camera, MRUK
    /// loading the room the headset scanned, and the room mode and hand controls on a "Quest Room" object; then it puts the
    /// scene first in the Android (Quest) build profile. Rebuild it after TurnBattle.unity changes. Only with OODA_QUEST,
    /// which is on for the Android target, so switch to Android (or run with -buildTarget Android) to see the menu.
    /// </summary>
    public static class QuestSceneBuilder
    {
        const string Source = "Assets/OODA/Scenes/TurnBattle.unity";
        public const string ScenePath = "Assets/OODA/Scenes/QuestRoom.unity";
        const string RigPrefab = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab";
        const string MrukPrefab = "Packages/com.meta.xr.mrutilitykit/Core/Tools/MRUK.prefab";

        [MenuItem("OODA/Quest/Build Quest Room Scene")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(Source, ScenePath)) { Debug.LogError($"OODA Quest: couldn't copy {Source}"); Fail(); return; }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();

            // the battle's camera stays (TurnBattle steers its TurnCamera) but no longer draws or listens: the headset's eyes do
            var main = roots.FirstOrDefault(r => r.name == "Main Camera");
            if (main != null)
            {
                var cam = main.GetComponent<Camera>(); if (cam != null) cam.enabled = false;
                var ears = main.GetComponent<AudioListener>(); if (ears != null) ears.enabled = false;
                if (cam != null) main.tag = "Untagged";   // the rig's centre eye becomes Camera.main
            }

            // Meta's camera rig, passthrough on, the passthrough drawn under everything
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefab), scene);
            rig.name = "OVRCameraRig";
            var manager = rig.GetComponent<OVRManager>() ?? rig.AddComponent<OVRManager>();
            manager.isInsightPassthroughEnabled = true;
            var passthrough = rig.GetComponent<OVRPassthroughLayer>() ?? rig.AddComponent<OVRPassthroughLayer>();
            var eye = rig.transform.Find("TrackingSpace/CenterEyeAnchor").GetComponent<Camera>();
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(0, 0, 0, 0);
            var rightHand = rig.transform.Find("TrackingSpace/RightHandAnchor");

            // MRUK: the room from the device's Space Setup
            var mrukGo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MrukPrefab), scene);
            mrukGo.name = "MRUK";
            var mruk = mrukGo.GetComponent<MRUK>();
            if (mruk.SceneSettings == null) mruk.SceneSettings = new MRUK.MRUKSettings();
            mruk.SceneSettings.DataSource = MRUK.SceneDataSource.Device;
            mruk.SceneSettings.LoadSceneOnStartup = true;
            EditorUtility.SetDirty(mruk);

            // everything of the island's goes when the room comes in; the battle, the cameras, the light and the aircraft stay
            var keep = new[] { "TurnBattle", "Main Camera", "Directional Light" };
            var hide = roots.Where(r => !keep.Contains(r.name) && r.GetComponent<TurnAircraftView>() == null).ToArray();

            var questRoom = new GameObject("Quest Room");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(questRoom, scene);
            var mode = questRoom.AddComponent<QuestRoomMode>();
            mode.rig = rig.transform;
            mode.eye = eye;
            mode.hideInRoom = hide;
            var controls = questRoom.AddComponent<QuestControls>();
            controls.rightHand = rightHand;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"OODA Quest: {ScenePath} built: rig, passthrough underlay, MRUK from the device; hides {hide.Length} roots ({string.Join(", ", hide.Select(h => h.name))}); keeps {string.Join(", ", roots.Except(hide).Select(r => r.name))}");

            QuestSetup.Profile(ScenePath, "Assets/OODA/Scenes/Title.unity", Source);
        }

        static void Fail() { if (Application.isBatchMode) EditorApplication.Exit(1); }
    }
}
#endif
