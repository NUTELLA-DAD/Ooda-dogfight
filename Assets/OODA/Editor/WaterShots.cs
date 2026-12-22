using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ooda.EditorTools
{
    /// <summary>
    /// OODA > Water Shots (or -executeMethod Ooda.EditorTools.WaterShots.Capture):
    /// renders six dedicated water benchmark angles into Shots~/water/&lt;tag&gt;/ (set via OODA_SHOT_TAG, default "current")
    /// to audit the Sea of Thieves ocean swells, backlit emerald crests, refraction/caustics, rolling coastal surf,
    /// aircraft carrier hull waves, alpine Chalet Lake shore, and flowing river rapids at any SkyTime preset.
    /// </summary>
    public static class WaterShots
    {
        [MenuItem("OODA/Water Shots")]
        public static void Capture()
        {
            string tag = Environment.GetEnvironmentVariable("OODA_SHOT_TAG");
            if (string.IsNullOrWhiteSpace(tag)) tag = "current";
            string dir = Path.GetFullPath(Path.Combine("Shots~", "water", tag));
            Directory.CreateDirectory(dir);

            var scene = EditorSceneManager.OpenScene("Assets/OODA/Scenes/TurnBattle.unity");
            if (Ooda.Fx.ToonSky.Enabled) Ooda.Fx.ToonSky.Apply(scene);
            Ooda.Fx.ToonLook.Apply();
            Ooda.Fx.CityScape.Ensure();
            Ooda.Fx.EastlandScape.Ensure();
            // Refresh bathymetry after EastlandScape ensures its runtime geometry.
            Ooda.Fx.SeaSurface.Apply(scene);
            Shader.SetGlobalFloat("_ToonTime", 42f);

            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            var camGo = new GameObject("WaterShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.4f;
            cam.farClipPlane = 60000f;
            cam.fieldOfView = 50f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.targetTexture = rt;
            Ooda.Fx.ToonLook.Dress(cam);

            Vector3 sunDir = Shader.GetGlobalVector("_ToonSunDir");
            if (sunDir.sqrMagnitude < 0.01f) sunDir = new Vector3(0.4f, 0.55f, 0.3f).normalized;
            Vector3 sunXZ = new Vector3(sunDir.x, 0f, sunDir.z).normalized;

            // 1. Low open-ocean swell skimming at 14 m looking toward the sun (3D Gerstner silhouettes + backlit emerald SSS + whitecaps).
            Vector3 openOrigin = new Vector3(-13500f, 14f, -6500f);
            Shot(cam, rt, dir, "01_low_swell_sun", openOrigin, openOrigin + sunXZ * 420f + new Vector3(0f, -6f, 0f));

            // 2. Aircraft carrier waterline at 20 m (deep rolling swells + hull contact foam + reflections).
            if (Ooda.Fx.IslandDress.CarrierAt != null)
            {
                Vector3 c = Ooda.Fx.IslandDress.CarrierAt.Value;
                var rot = Quaternion.Euler(0f, Ooda.Fx.IslandDress.CarrierHeadingDeg, 0f);
                Shot(cam, rt, dir, "02_carrier_waves",
                    c + rot * new Vector3(195f, 20f, -85f),
                    c + rot * new Vector3(0f, 8f, 35f));
            }
            else
            {
                Shot(cam, rt, dir, "02_carrier_waves",
                    new Vector3(-11800f, 22f, -3500f),
                    new Vector3(-10200f, 0f, -2600f));
            }

            // 3. Harbour Bay beach shallows & suspension bridge (refraction, Voronoi caustics, rolling coastal surf).
            Shot(cam, rt, dir, "03_harbour_shallows",
                new Vector3(-9600f, 95f, -2680f),
                new Vector3(-8450f, 4f, -2420f));

            // 4. High fighter-altitude coastal ocean overview (anti-aliased swells, zero tiling, crisp surf).
            Shot(cam, rt, dir, "04_high_dogfight_sea",
                new Vector3(-10800f, 680f, -2800f),
                new Vector3(-7800f, 40f, -2400f));

            // 5. Chalet Lake close alpine shoreline (crystal lake refraction, caustics, organic lacy shore ripples, sky reflections).
            Shot(cam, rt, dir, "05_chalet_lake_shore",
                new Vector3(-240f, 228f, -2380f),
                new Vector3(45f, 175f, -1550f));

            // 6. Alpine River close view with flow ripples & rapids foam.
            Shot(cam, rt, dir, "06_alpine_river",
                new Vector3(110f, 165f, -3600f),
                new Vector3(0f, 95f, -2950f));

            // 7. High-altitude 2,250 m downward open-ocean view (verifies anti-tiled multi-km ocean bands).
            Shot(cam, rt, dir, "07_high_altitude_sea",
                new Vector3(-13600f, 2250f, -6800f),
                new Vector3(-9200f, 0f, -3400f));

            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log($"OODA water shots: saved 7 benchmark frames to {dir}");
        }

        static void Shot(Camera cam, RenderTexture rt, string dir, string name, Vector3 from, Vector3 at)
        {
            cam.transform.position = from;
            cam.transform.LookAt(at);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
