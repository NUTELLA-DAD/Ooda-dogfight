using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ooda.EditorTools
{
    /// <summary>
    /// Renders sunlit studio close-up PNG verification shots of the modded crewed bomber models
    /// (flight-deck pilots visible through the clear glass greenhouse + cartoon animal waist gunners in the open
    /// port &amp; starboard doors behind their swivel .50-cal machine guns) into Shots~/bomber_crew/.
    /// </summary>
    public static class BomberModShots
    {
        [MenuItem("OODA/Bomber Crew Shots")]
        public static void Capture()
        {
            string outDir = Path.GetFullPath("Shots~/bomber_crew");
            Directory.CreateDirectory(outDir);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.66f, 0.72f);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.45f;
            sun.color = new Color(1.0f, 0.96f, 0.88f);
            sun.transform.rotation = Quaternion.Euler(34f, 210f, 0f);

            var fill = new GameObject("FillLight").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.55f;
            fill.color = new Color(0.75f, 0.86f, 1.0f);
            fill.transform.rotation = Quaternion.Euler(20f, 35f, 0f);

            var camGo = new GameObject("ShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.45f, 0.68f, 0.92f, 1f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            cam.fieldOfView = 34f;

            void Shoot(string fileName, Vector3 pos, Vector3 lookAt, int w = 1280, int h = 720)
            {
                cam.transform.position = pos;
                cam.transform.LookAt(lookAt, Vector3.up);
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
                cam.targetTexture = null;
                RenderTexture.active = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }

            void PoseAnimators(GameObject go)
            {
                foreach (var anim in go.GetComponentsInChildren<Animator>(true))
                {
                    if (!anim.gameObject.activeInHierarchy || anim.runtimeAnimatorController == null) continue;
                    anim.Rebind();
                    anim.Update(0.5f);
                }
            }

            // 1. B-17G Hero + Cockpit Close-up + Open Waist Door Gunner Close-ups
            var b17Prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/OODA/Prefabs/B17.prefab");
            if (b17Prefab != null)
            {
                var b17 = (GameObject)PrefabUtility.InstantiatePrefab(b17Prefab);
                PoseAnimators(b17);
                Shoot("b17_cockpit_closeup.png", new Vector3(-2.6f, 2.35f, 9.6f), new Vector3(0.0f, 0.95f, 6.40f));
                Shoot("b17_door_port.png",       new Vector3(-3.8f, 0.90f, -3.5f), new Vector3(-0.35f, 0.18f, -5.08f));
                Shoot("b17_door_stbd.png",       new Vector3(+3.8f, 0.90f, -3.5f), new Vector3(+0.35f, 0.18f, -5.08f));
                Shoot("b17_hero_3q.png",         new Vector3(-16.5f, 7.2f, 13.5f), new Vector3(0.0f, 0.2f, 0.5f));
                Object.DestroyImmediate(b17);
            }

            // 2. B-25J, Lancaster, He 111 quick visual sanity shots
            void ShootOther(string prefabName, string tag, Vector3 cockCam, Vector3 cockAt, Vector3 doorCam, Vector3 doorAt)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/OODA/Prefabs/{prefabName}.prefab");
                if (pf == null) return;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                PoseAnimators(go);
                Shoot($"{tag}_cockpit.png", cockCam, cockAt, 960, 540);
                Shoot($"{tag}_door.png", doorCam, doorAt, 960, 540);
                Object.DestroyImmediate(go);
            }

            ShootOther("B25",       "b25",   new Vector3(-2.2f, 1.9f, 7.6f),  new Vector3(0f, 0.65f, 4.65f), new Vector3(-3.0f, 0.7f, -2.0f), new Vector3(-0.25f, 0.10f, -3.22f));
            ShootOther("Lancaster", "lanc",  new Vector3(-2.6f, 2.9f, 9.1f),  new Vector3(0f, 1.40f, 5.95f), new Vector3(-3.5f, 0.8f, -3.6f), new Vector3(-0.30f, 0.15f, -5.05f));
            ShootOther("He111",     "he111", new Vector3(-2.3f, 1.6f, 8.9f),  new Vector3(0f, 0.45f, 6.00f), new Vector3(-3.0f, 0.6f, -2.0f), new Vector3(-0.25f, 0.08f, -3.20f));

            Debug.Log($"OODA: Bomber crew verification shots saved to {outDir}.");
        }
    }
}
