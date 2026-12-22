using System;
using System.IO;
using Ooda.Fx;
using Ooda.Turn.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ooda.EditorTools
{
    /// <summary>
    /// OODA > Island Overhaul Shots (or -executeMethod Ooda.EditorTools.IslandOverhaulShots.Capture):
    /// renders 11 benchmark angles into Shots~/overhaul/&lt;tag&gt;/ (set via OODA_SHOT_TAG, default "pass1") covering:
    /// high-altitude anti-tiled ocean (2.2 km downward), low Sea of Thieves swells, alpine granite/heather/snow realism,
    /// coastal beach &amp; harbour, wide multi-zone biome transition (Alps -> Foothills -> Steppe -> Badlands -> Dunes),
    /// vertical 450 m Red Canyon slot, vertical 840 m Volcano Isle &amp; sea stacks, and live WeatherSystem presets
    /// (Clear Skies, Alpine Mist, Thunderstorm Day, and Thunderstorm Sunset with rain curtains and forked lightning).
    /// </summary>
    public static class IslandOverhaulShots
    {
        [MenuItem("OODA/Island Overhaul Shots")]
        public static void Capture()
        {
            string tag = Environment.GetEnvironmentVariable("OODA_SHOT_TAG");
            if (string.IsNullOrWhiteSpace(tag)) tag = "pass1";
            string dir = Path.GetFullPath(Path.Combine("Shots~", "overhaul", tag));
            Directory.CreateDirectory(dir);

            var scene = EditorSceneManager.OpenScene("Assets/OODA/Scenes/TurnBattle.unity");
            SkyTime.Current = SkyTime.Preset.Day;
            WeatherSystem.SetForShot(WeatherSystem.Mode.Fair, 1943);
            if (ToonSky.Enabled) ToonSky.Apply(scene);
            ToonLook.Apply();
            CityScape.Ensure();
            EastlandScape.Ensure();
            CastleScape.Ensure();
            SeaSurface.Apply(scene);
            TerrainLook.Apply();
            Shader.SetGlobalFloat("_ToonTime", 42f);

            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            var camGo = new GameObject("OverhaulShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.6f;
            cam.farClipPlane = 65000f;
            cam.fieldOfView = 52f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.targetTexture = rt;
            ToonLook.Dress(cam);

            Vector3 sunDir = Shader.GetGlobalVector("_ToonSunDir");
            if (sunDir.sqrMagnitude < 0.01f) sunDir = new Vector3(0.4f, 0.55f, 0.3f).normalized;
            Vector3 sunXZ = new Vector3(sunDir.x, 0f, sunDir.z).normalized;

            // 1. High bird's-eye full-island vista: Alps, Grand Emerald Gulf, curved Skyline City peninsula, Desert, Red Canyon & Volcano.
            Shot(cam, rt, dir, "01_island_birdseye",
                new Vector3(3200f, 11800f, -24500f),
                new Vector3(9200f, 350f, 900f));

            // 2. Skyline City curved harbour peninsula, waterfront parks, river strait, bridges & skyscraper canyon.
            Shot(cam, rt, dir, "02_skyline_harbour",
                new Vector3(11400f, 1380f, 9200f),
                new Vector3(16600f, 220f, 3400f));

            // 3. Grand Emerald Gulf, Pyramids & Nile Oasis valley (vibrant dunes, emerald oasis, sweeping turquoise gulf).
            Shot(cam, rt, dir, "03_gulf_pyramids_oasis",
                new Vector3(11200f, 1450f, -8900f),
                new Vector3(17200f, 140f, -3800f));

            // 4. Alps Chalet Lake, meadow & sun-drenched Dolomite limestone peaks (vibrant warm sunlit rock + cobalt shadows + micro-normals).
            Shot(cam, rt, dir, "04_alps_dolomite_peaks",
                new Vector3(-1650f, 1280f, -3650f),
                new Vector3(1200f, 1180f, 1800f));

            // 5. Harbour Fjord & crimson Harbour Bridge: waterfront piers, boats, turquoise cove & vibrant coastal cliffs.
            Shot(cam, rt, dir, "05_harbour_fjord_bridge",
                new Vector3(-10350f, 235f, -3150f),
                new Vector3(-8350f, 55f, -2350f));

            // 6. Red Canyon vertical dogfighting slot: blazing Zion/Navajo terracotta walls + warm canyon bounce!
            Shot(cam, rt, dir, "06_red_canyon_vertical",
                new Vector3(21400f, 155f, -2850f),
                new Vector3(23450f, 195f, -4200f));

            // 7. The volcano crowning the Alps: the 4,600 m cone from the south-east, its smoking crater and the lava down its face.
            Shot(cam, rt, dir, "07_volcano_vertical",
                new Vector3((float)Island.VolcanoX + 3600f, 3900f, (float)Island.VolcanoZ - 6600f),
                new Vector3((float)Island.VolcanoX, 2700f, (float)Island.VolcanoZ));

            // 8. Southern Emerald Lagoon, curved golden barrier Sand Spit, Gulf entrance lighthouse & eastern foothills.
            Shot(cam, rt, dir, "08_sand_spit_lagoon",
                new Vector3(8150f, 280f, -10650f),
                new Vector3(9870f, 38f, -8680f));

            // 9. High-altitude 2,200 m downward ocean view (verifies ZERO tiling pattern!).
            Shot(cam, rt, dir, "09_ocean_high_alt",
                new Vector3(-13600f, 2250f, -6800f),
                new Vector3(-9200f, 0f, -3400f));

            // 10. Low Sea of Thieves open-ocean swell skimming at 15 m toward the sun.
            Vector3 openOrigin = new Vector3(-13500f, 15f, -6500f);
            Shot(cam, rt, dir, "10_ocean_low_sot",
                openOrigin,
                openOrigin + sunXZ * 420f + new Vector3(0f, -6f, 0f));

            // 11. Weather Preset: Clear Skies.
            WeatherSystem.SetForShot(WeatherSystem.Mode.Clear, 1943);
            Shot(cam, rt, dir, "11_weather_clear",
                new Vector3(-9800f, 620f, -4600f),
                new Vector3(-4200f, 380f, -1200f));

            // 12. Weather Preset: Alpine Mist (drifting valley fog & low stratus decks).
            WeatherSystem.SetForShot(WeatherSystem.Mode.Mist, 2026);
            Shot(cam, rt, dir, "12_weather_mist",
                new Vector3(-1800f, 820f, -4400f),
                new Vector3(400f, 520f, 1200f));

            // 13. Weather Preset: Thunderstorm Day (dark storm anvils, rain curtains, forked lightning & storm swells).
            StormWeather.ForceStrikeForShot = true;
            WeatherSystem.SetForShot(WeatherSystem.Mode.Storm, 4099);
            foreach (var sw in UnityEngine.Object.FindObjectsByType<StormWeather>(FindObjectsSortMode.None))
                sw.SnapShowcaseStrikes();
            Shot(cam, rt, dir, "13_weather_storm_day",
                new Vector3(-11800f, 580f, -5600f),
                new Vector3(-4800f, 1450f, 800f));

            // 14. Weather Preset: Thunderstorm at Sunset (fiery crimson/purple storm anvils, lightning bolts & storm sea).
            SkyTime.Current = SkyTime.Preset.Sunset;
            foreach (var sw in UnityEngine.Object.FindObjectsByType<StormWeather>(FindObjectsSortMode.None))
                sw.SnapShowcaseStrikes();
            Shot(cam, rt, dir, "14_weather_storm_sunset",
                new Vector3(-11800f, 580f, -5600f),
                new Vector3(-4800f, 1450f, 800f));

            StormWeather.ForceStrikeForShot = false;
            SkyTime.Current = SkyTime.Preset.Day;
            WeatherSystem.SetForShot(WeatherSystem.Mode.Fair, 1943);

            // 15. Storybook Alps close-up: Chalet Lake pine islet, docks, sailboats, Vermilion blossom bridge & Glacier Falls.
            Shot(cam, rt, dir, "15_storybook_chalet_bridge",
                new Vector3(360f, 290f, -2180f),
                new Vector3(-80f, 145f, -1120f));

            // 16. Fairytale crimson-roofed Alpine Castle atop its peak crag & sunlit cel peaks.
            float castleY = Terrain.activeTerrain != null
                ? Terrain.activeTerrain.SampleHeight(new Vector3((float)Castle.X, 0f, (float)Castle.Z)) + Terrain.activeTerrain.transform.position.y
                : 900f;
            Shot(cam, rt, dir, "16_storybook_castle",
                new Vector3((float)Castle.X - 310f, castleY + 135f, (float)Castle.Z - 340f),
                new Vector3((float)Castle.X, castleY + 26f, (float)Castle.Z));

            // 02b. Skyline City under the Front Range: from over the east of the city, the towers on the plain and the
            // mountains rising straight off it behind, the Alps beyond (Denver and the Rockies).
            Shot(cam, rt, dir, "02b_city_front_range",
                new Vector3(City.CentreX + 1200f, 420f, City.CentreZ - 2400f),
                new Vector3(10600f, 1100f, City.CentreZ + 900f));

            // 06b. The run in up Red Canyon: low in the slot, looking up it to the enemy depot at its head.
            Shot(cam, rt, dir, "06b_canyon_run_in",
                new Vector3((float)Eastland.CanyonX[1] + 260f, 300f, (float)Eastland.CanyonZ[1] - 120f),
                new Vector3((float)Eastland.CanyonX[0], 20f, (float)Eastland.CanyonZ[0]));

            // 16b. The villain's keep under the volcano: from the north-east, the black castle on its crag with the smoking
            // cone and its lava towering behind it.
            Shot(cam, rt, dir, "16b_keep_under_volcano",
                new Vector3((float)Castle.X + 420f, castleY + 230f, (float)Castle.Z + 760f),
                Vector3.Lerp(new Vector3((float)Castle.X, castleY, (float)Castle.Z), new Vector3((float)Island.VolcanoX, (float)Island.VolcanoTopM, (float)Island.VolcanoZ), 0.11f));

            // 17. Monument Valley sandstone buttes, Ruined Desert Oasis Citadel, date palms & saguaro cacti.
            Shot(cam, rt, dir, "17_storybook_monument_desert",
                new Vector3(17680f, 185f, -4720f),
                new Vector3(20350f, 130f, -2100f));

            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log($"OODA overhaul shots: saved 17 benchmark frames to {dir}");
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
