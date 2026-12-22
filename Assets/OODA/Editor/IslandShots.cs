using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ooda.EditorTools
{
    /// <summary>
    /// OODA > Island Shots (or -executeMethod Ooda.EditorTools.IslandShots.Capture): the whole island from free cameras,
    /// with the land drawn at run time (the east lands, islets, towns, roads and airfields) made the way the game makes it,
    /// rendered to 1920x1080 JPGs in IslandShots at the repo root.
    /// </summary>
    public static class IslandShots
    {
        [MenuItem("OODA/Island Shots")]
        public static void Capture()
        {
            var scene = EditorSceneManager.OpenScene("Assets/OODA/Scenes/TurnBattle.unity");
            if (Ooda.Fx.ToonSky.Enabled) Ooda.Fx.ToonSky.Apply(scene);
            Ooda.Fx.ToonLook.Apply();
            Ooda.Fx.CityScape.Ensure();
            Ooda.Fx.EastlandScape.Ensure();
            Ooda.Fx.CastleScape.Ensure();

            string dir = Path.GetFullPath("IslandShots");
            Directory.CreateDirectory(dir);
            var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 };
            var camGo = new GameObject("IslandShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 1f; cam.fieldOfView = 55f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.targetTexture = rt;
            Ooda.Fx.ToonLook.Dress(cam);

            // the whole island: from that far the haze and the clouds would hide it, so both are put away for it
            var clouds = GameObject.Find("Toon clouds");
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            if (clouds != null) clouds.SetActive(false);
            cam.farClipPlane = 160000f;
            Shot(cam, rt, dir, "a_whole_island", new Vector3(8000, 26000, -32000), new Vector3(8000, 0, 0));
            Shot(cam, rt, dir, "a2_whole_island_low", new Vector3(8000, 9000, -24000), new Vector3(8000, 0, 0));
            Shot(cam, rt, dir, "b_volcano", new Vector3(4500, 1500, -2500), new Vector3(8000, 1500, 8000));
            Shot(cam, rt, dir, "b2_crater", new Vector3(9600, 4300, 5600), new Vector3(8000, 3200, 8000));
            Shot(cam, rt, dir, "b3_lava_mouth", new Vector3(7400, 260, 700), new Vector3(8600, 500, 4200));
            Shot(cam, rt, dir, "c_canyon_run", new Vector3(20560, 190, -2500), new Vector3(19950, 170, -900));
            Shot(cam, rt, dir, "c2_canyon_mouth", new Vector3(12500, 420, -7600), new Vector3(17500, 150, -6300));
            Shot(cam, rt, dir, "c3_canyon_to_castle", new Vector3(18300, 1500, 4300), new Vector3(11600, 1650, 6600));
            Shot(cam, rt, dir, "d_castle", new Vector3(12080, 1900, 6240), new Vector3(11600, 1780, 6600));
            Shot(cam, rt, dir, "d2_castle_and_volcano", new Vector3(13800, 2300, 4300), new Vector3(10200, 2000, 7000));
            Shot(cam, rt, dir, "d3_castle_from_the_canyon", new Vector3(14100, 800, 6260), new Vector3(11600, 1650, 6600));
            Shot(cam, rt, dir, "e_city_from_the_lagoon", new Vector3(5600, 900, -3600), new Vector3(-2500, 500, -500));
            Shot(cam, rt, dir, "e2_city_under_the_peaks", new Vector3(900, 1100, -6900), new Vector3(-3800, 700, 600));
            Shot(cam, rt, dir, "e3_city_edge", new Vector3(-3300, 900, -3900), new Vector3(-5200, 700, -1200));
            Shot(cam, rt, dir, "f_lake_and_village", new Vector3(-1350, 420, 2500), new Vector3(-1700, 180, 5400));
            Shot(cam, rt, dir, "f2_village", new Vector3(-1200, 230, 4700), new Vector3(-1750, 90, 5500));
            Shot(cam, rt, dir, "f3_high_valley", new Vector3(-1700, 1500, 3000), new Vector3(0, 1300, 8000));
            Shot(cam, rt, dir, "g_harbour_town", new Vector3(3400, 420, -5300), new Vector3(1200, 10, -6500));
            Shot(cam, rt, dir, "g2_viaduct", new Vector3(3500, 130, -4200), new Vector3(1900, 40, -900));
            Shot(cam, rt, dir, "g3_high_viaduct", new Vector3(-1400, 330, 4900), new Vector3(-1900, 190, 6100));
            Shot(cam, rt, dir, "h_farmland_town", new Vector3(1200, 900, -10900), new Vector3(-2600, 20, -8600));
            Shot(cam, rt, dir, "h2_airport", new Vector3(-6200, 420, -8000), new Vector3(-4200, 22, -6600));
            Shot(cam, rt, dir, "i_mesas", new Vector3(16200, 1500, -2600), new Vector3(20500, 450, 1500));
            Shot(cam, rt, dir, "i2_pyramids", new Vector3(23600, 620, -9300), new Vector3(20800, 150, -6600));
            Shot(cam, rt, dir, "i3_oasis_desert_strip", new Vector3(23600, 600, -10600), new Vector3(19800, 30, -8800));
            Shot(cam, rt, dir, "j_cinder_cove", new Vector3(12000, 420, 1700), new Vector3(13800, 40, 3700));
            Shot(cam, rt, dir, "k_west_coast", new Vector3(-13500, 1900, -4500), new Vector3(-6000, 700, 1500));
            Shot(cam, rt, dir, "k2_north_coast", new Vector3(3000, 2600, 17000), new Vector3(6500, 1500, 8000));
            Shot(cam, rt, dir, "l_seam_volcano_east", new Vector3(10000, 2600, 1500), new Vector3(10000, 700, 7500));
            Shot(cam, rt, dir, "m_scrub", new Vector3(18500, 1300, 10500), new Vector3(16500, 500, 5500));
            Shot(cam, rt, dir, "p_harbour_bridge", new Vector3(2300, 160, -6500), new Vector3(700, 60, -7200));
            Shot(cam, rt, dir, "q_rock_arch", new Vector3(-12650, 60, 700), new Vector3(-12650, 55, 1650));
            Shot(cam, rt, dir, "r_fleet", new Vector3(7300, 260, -2300), new Vector3(8900, 10, -700));
            Shot(cam, rt, dir, "s_city_balloons", new Vector3(-1700, 620, 2900), new Vector3(-1700, 330, -1200));

            Shot(cam, rt, dir, "t_low_meadow", new Vector3(-5600, 62, -8900), new Vector3(-4300, 60, -6500));
            Shot(cam, rt, dir, "t2_valley_into_the_sun", new Vector3(-1800, 430, 6700), new Vector3(-1350, 130, 2500));
            Shot(cam, rt, dir, "t3_ridges_far", new Vector3(-7200, 1500, 6800), new Vector3(6000, 1100, 7600));

            cam.targetTexture = null;
            Object.DestroyImmediate(camGo);
            Debug.Log($"OODA island shots: saved to {dir}");
        }

        static void Shot(Camera cam, RenderTexture rt, string dir, string name, Vector3 from, Vector3 at)
        {
            // OODA_SHOTS=f,h2,t (an environment variable) takes only the shots whose name starts with one of these and a "_"
            string only = System.Environment.GetEnvironmentVariable("OODA_SHOTS");
            if (!string.IsNullOrEmpty(only) && System.Array.IndexOf(only.Split(','), name.Split('_')[0]) < 0) return;
            cam.transform.position = from;
            cam.transform.LookAt(at);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, name + ".jpg"), tex.EncodeToJPG(90));
            Object.DestroyImmediate(tex);
        }
    }
}
