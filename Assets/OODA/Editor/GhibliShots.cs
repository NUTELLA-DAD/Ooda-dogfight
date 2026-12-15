using System;
using System.IO;
using System.Reflection;
using Ooda.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ooda.EditorTools
{
    /// <summary>
    /// OODA > Ghibli Shots (or -executeMethod Ooda.EditorTools.GhibliShots.Capture):
    /// renders six benchmark angles covering the whole look — coast and sea, alpine valley,
    /// towering clouds toward the sun, hero fighters over mountains and sea, and the title formation —
    /// into Shots~/gauntlet/&lt;tag&gt;/ (set via OODA_SHOT_TAG, default "current") for side-by-side passes.
    /// </summary>
    public static class GhibliShots
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [MenuItem("OODA/Ghibli Shots")]
        public static void Capture()
        {
            string tag = Environment.GetEnvironmentVariable("OODA_SHOT_TAG");
            if (string.IsNullOrWhiteSpace(tag)) tag = "current";
            string dir = Path.GetFullPath(Path.Combine("Shots~", "gauntlet", tag));
            Directory.CreateDirectory(dir);

            CaptureWorldAndPlanes(dir);
            CaptureTitle(dir);
            Debug.Log($"OODA ghibli shots: saved 6 benchmark frames to {dir}");
        }

        static void CaptureWorldAndPlanes(string dir)
        {
            var scene = EditorSceneManager.OpenScene("Assets/OODA/Scenes/TurnBattle.unity");
            if (Ooda.Fx.ToonSky.Enabled) Ooda.Fx.ToonSky.Apply(scene);
            Ooda.Fx.ToonLook.Apply();
            Ooda.Fx.CityScape.Ensure();
            Ooda.Fx.EastlandScape.Ensure();
            Shader.SetGlobalFloat("_ToonTime", 42f);

            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            var camGo = new GameObject("GhibliShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 60000f;
            cam.fieldOfView = 52f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.targetTexture = rt;
            Ooda.Fx.ToonLook.Dress(cam);

            // 1. Harbour coast, sea, cliffs, town & sky (Porco Rosso signature benchmark)
            Shot(cam, rt, dir, "01_harbour_coast",
                new Vector3(-10600, 680, -2700),
                new Vector3(-7600, 120, -2400));

            // 2. Alpine dogfight valley, meadows, forests, peaks & atmospheric depth
            var fight = AlpineWorld.FightCentre;
            float alt = AlpineWorld.FightAltFt * 0.3048f;
            Shot(cam, rt, dir, "02_valley_alps",
                new Vector3(fight.x - 180, alt + 180, fight.z - 2200),
                new Vector3(fight.x + 120, alt - 220, fight.z + 2500));

            // 3. Towering cumulus & storm clouds looking across the sky toward the sun
            Vector3 sunDir = Shader.GetGlobalVector("_ToonSunDir");
            if (sunDir.sqrMagnitude < 0.01f) sunDir = new Vector3(0.4f, 0.55f, 0.3f).normalized;
            Vector3 cloudOrigin = new Vector3(-2400, 3100, -1400);
            Vector3 cloudLook = cloudOrigin + new Vector3(sunDir.x, 0.10f, sunDir.z).normalized * 6000f;
            Shot(cam, rt, dir, "03_clouds_sun", cloudOrigin, cloudLook);

            // 4. Hero fighter (P-51) close 3/4 over alpine valley and clouds
            var p51Asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/OODA/Prefabs/P51.prefab");
            if (p51Asset != null)
            {
                var p51 = (GameObject)PrefabUtility.InstantiatePrefab(p51Asset);
                p51.transform.position = new Vector3(fight.x, alt + 120, fight.z - 600);
                p51.transform.rotation = Quaternion.Euler(-8f, 38f, -24f);
                cam.nearClipPlane = 0.25f;
                cam.fieldOfView = 38f;
                Vector3 pos = p51.transform.position;
                Shot(cam, rt, dir, "04_hero_p51_alps",
                    pos + new Vector3(-11.5f, 3.8f, 13.5f),
                    pos + new Vector3(0.6f, 0.2f, 0f));
                UnityEngine.Object.DestroyImmediate(p51);
            }

            // 5. Hero fighter (Spitfire) banking over the sunlit Adriatic-style harbour coast
            var spitAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/OODA/Prefabs/Spitfire.prefab");
            if (spitAsset != null)
            {
                var spit = (GameObject)PrefabUtility.InstantiatePrefab(spitAsset);
                spit.transform.position = new Vector3(-9850, 420, -2550);
                spit.transform.rotation = Quaternion.Euler(4f, 75f, 32f);
                cam.nearClipPlane = 0.25f;
                cam.fieldOfView = 42f;
                Vector3 pos = spit.transform.position;
                Shot(cam, rt, dir, "05_hero_spitfire_sea",
                    pos + new Vector3(-13.5f, 4.2f, -7.5f),
                    pos + new Vector3(4.0f, -1.2f, 1.5f));
                UnityEngine.Object.DestroyImmediate(spit);
            }

            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        static void CaptureTitle(string dir)
        {
            var scene = EditorSceneManager.OpenScene("Assets/OODA/Scenes/Title.unity");
            if (Ooda.Fx.ToonSky.Enabled) Ooda.Fx.ToonSky.Apply(scene);
            Ooda.Fx.ToonLook.Apply();
            Shader.SetGlobalFloat("_ToonTime", 42f);

            var ts = UnityEngine.Object.FindFirstObjectByType<TitleScreen>();
            if (ts == null) return;
            typeof(TitleScreen).GetMethod("Start", Any)?.Invoke(ts, null);
            foreach (var b in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (b != ts) b.GetType().GetMethod("Start", Any, null, Type.EmptyTypes, null)?.Invoke(b, null);

            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            ts.cam.targetTexture = rt;
            Ooda.Fx.ToonLook.Dress(ts.cam);
            typeof(TitleScreen).GetField("distance", Any)?.SetValue(ts, 3500f);
            ts.StartShot(0);
            typeof(TitleScreen).GetField("clock", Any)?.SetValue(ts, ts.shotSec * 0.5f);
            typeof(TitleScreen).GetMethod("Update", Any)?.Invoke(ts, null);
            RenderToPng(ts.cam, rt, Path.Combine(dir, "06_title_squadron.png"));
            ts.cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        static void Shot(Camera cam, RenderTexture rt, string dir, string name, Vector3 from, Vector3 at)
        {
            cam.transform.position = from;
            cam.transform.LookAt(at);
            RenderToPng(cam, rt, Path.Combine(dir, name + ".png"));
        }

        static void RenderToPng(Camera cam, RenderTexture rt, string path)
        {
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        [MenuItem("OODA/Ghost Visual Benchmark")]
        public static void CaptureGhosts()
        {
            string tag = Environment.GetEnvironmentVariable("OODA_SHOT_TAG");
            if (string.IsNullOrWhiteSpace(tag)) tag = "ghost_current";
            string dir = Path.GetFullPath(Path.Combine("Shots~", "gauntlet", tag));
            Directory.CreateDirectory(dir);

            var scene = EditorSceneManager.OpenScene("Assets/OODA/Scenes/TurnBattle.unity");
            if (Ooda.Fx.ToonSky.Enabled) Ooda.Fx.ToonSky.Apply(scene);
            Ooda.Fx.ToonLook.Apply();
            Shader.SetGlobalFloat("_ToonTime", 42f);

            // instantiate a real P-51, its cyan hologram ghost on a banked climbing curve, and a Bf 109 red ghost
            var p51Asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/OODA/Prefabs/P51.prefab");
            var bfAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/OODA/Prefabs/Bf109.prefab");
            var holoSrc = Resources.Load<Material>("Hologram") ?? new Material(Shader.Find("Ooda/Hologram"));
            var fight = AlpineWorld.FightCentre;
            float alt = AlpineWorld.FightAltFt * 0.3048f + 160f;
            Vector3 origin = new Vector3(fight.x, alt, fight.z - 800f);

            var liveP51 = (GameObject)PrefabUtility.InstantiatePrefab(p51Asset);
            liveP51.transform.SetPositionAndRotation(origin, Quaternion.Euler(-4f, 12f, -15f));

            var ghostMine = (GameObject)PrefabUtility.InstantiatePrefab(p51Asset);
            ghostMine.transform.SetPositionAndRotation(origin + new Vector3(58f, 22f, 165f), Quaternion.Euler(-16f, 44f, -46f));
            var mineMat = new Material(holoSrc);
            mineMat.SetColor("_BaseColor", new Color(0.25f, 0.85f, 1f, 0.38f));
            ApplyHoloMat(ghostMine, mineMat);

            var ghostEnemy = (GameObject)PrefabUtility.InstantiatePrefab(bfAsset);
            ghostEnemy.transform.SetPositionAndRotation(origin + new Vector3(115f, 30f, 245f), Quaternion.Euler(8f, 215f, 38f));
            var enemyMat = new Material(holoSrc);
            enemyMat.SetColor("_BaseColor", new Color(1f, 0.30f, 0.25f, 0.36f));
            ApplyHoloMat(ghostEnemy, enemyMat);

            // build a sample curved flight corridor matching TurnBattle.DrawRibbon (veil + wingtip rails + spine + chevrons)
            var linesRoot = new GameObject("GhostBenchLines");
            var pool = new Ooda.Turn.LinePool(linesRoot.transform, "Lines");
            pool.sizeAt = p => Mathf.Max(0.45f, Vector3.Distance(origin + new Vector3(-28f, 20f, -52f), p) * 0.0045f);
            pool.Begin();
            var pts = new System.Collections.Generic.List<Vector3>();
            var sides = new System.Collections.Generic.List<Vector3>();
            var fwds = new System.Collections.Generic.List<Vector3>();
            for (int k = 0; k <= 30; k++)
            {
                float u = k / 30f;
                Vector3 p = origin + new Vector3(58f * u * u, 22f * Mathf.Pow(u, 1.3f), 165f * u);
                Vector3 fwd = new Vector3(116f * u, 28.6f * Mathf.Pow(Mathf.Max(u, 0.01f), 0.3f), 165f).normalized;
                float bank = Mathf.Lerp(-15f, -46f, u);
                Vector3 right = Quaternion.AngleAxis(bank, fwd) * Vector3.Cross(Vector3.up, fwd).normalized;
                pts.Add(p);
                sides.Add(right);
                fwds.Add(fwd);
            }
            var gc = new Color(0.2f, 0.9f, 1f, 0.9f);
            float spanHalf = 4.6f;
            pool.Ribbon(pts, sides, spanHalf, spanHalf, new Color(gc.r, gc.g, gc.b, gc.a * 0.04f), new Color(gc.r, gc.g, gc.b, gc.a * 0.20f));
            var leftRail = new System.Collections.Generic.List<Vector3>(pts.Count);
            var rightRail = new System.Collections.Generic.List<Vector3>(pts.Count);
            for (int k = 0; k < pts.Count; k++)
            {
                float hw = Mathf.Max(spanHalf, spanHalf * pool.sizeAt(pts[k]));
                leftRail.Add(pts[k] - sides[k] * hw);
                rightRail.Add(pts[k] + sides[k] * hw);
            }
            Color railBright = Color.Lerp(gc, Color.white, 0.28f);
            pool.Strip(leftRail, 0.58f, new Color(railBright.r, railBright.g, railBright.b, gc.a * 0.24f), false, new Color(railBright.r, railBright.g, railBright.b, gc.a * 0.92f));
            pool.Strip(rightRail, 0.58f, new Color(railBright.r, railBright.g, railBright.b, gc.a * 0.24f), false, new Color(railBright.r, railBright.g, railBright.b, gc.a * 0.92f));
            pool.Strip(pts, 0.40f, new Color(gc.r, gc.g, gc.b, gc.a * 0.14f), false, new Color(railBright.r, railBright.g, railBright.b, gc.a * 0.65f));
            for (int t = 1; t < 3; t++)
            {
                int idx = Mathf.RoundToInt((pts.Count - 1) * (t / 3f));
                float hw = Mathf.Max(spanHalf, spanHalf * pool.sizeAt(pts[idx])) * 0.72f;
                Vector3 p = pts[idx], r = sides[idx] * hw, f = fwds[idx] * (hw * 0.78f);
                Color chevCol = new Color(railBright.r, railBright.g, railBright.b, gc.a * 0.78f);
                pool.Line(p - r - f * 0.35f, p + f * 0.65f, 0.50f, chevCol);
                pool.Line(p + r - f * 0.35f, p + f * 0.65f, 0.50f, chevCol);
            }
            pool.End();

            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            var camGo = new GameObject("GhostShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 60000f;
            cam.fieldOfView = 48f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.targetTexture = rt;
            Ooda.Fx.ToonLook.Dress(cam);

            // 1. Tactical planning view from behind your P-51 looking along ribbon to ghost & enemy ghost
            Shot(cam, rt, dir, "01_ghost_planning", origin + new Vector3(-28f, 20f, -52f), ghostMine.transform.position + new Vector3(12f, 2f, 18f));
            // 2. Close-up of player cyan ghost against bright sky & clouds
            cam.fieldOfView = 36f;
            Vector3 gp = ghostMine.transform.position;
            Shot(cam, rt, dir, "02_ghost_mine_sky", gp + new Vector3(-13f, -2.5f, -11f), gp + new Vector3(0.5f, 0.5f, 0f));
            // 3. Close-up of enemy red ghost against valley & peaks
            Vector3 ep = ghostEnemy.transform.position;
            Shot(cam, rt, dir, "03_ghost_enemy_close", ep + new Vector3(-12f, 4.5f, -11f), ep);

            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(linesRoot);
            UnityEngine.Object.DestroyImmediate(liveP51);
            UnityEngine.Object.DestroyImmediate(ghostMine);
            UnityEngine.Object.DestroyImmediate(ghostEnemy);
            UnityEngine.Object.DestroyImmediate(mineMat);
            UnityEngine.Object.DestroyImmediate(enemyMat);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log($"OODA ghost benchmark: saved 3 frames to {dir}");
        }

        [MenuItem("OODA/World Overhaul Benchmark")]
        public static void CaptureWorldOverhaul()
        {
            string tag = Environment.GetEnvironmentVariable("OODA_SHOT_TAG");
            if (string.IsNullOrWhiteSpace(tag)) tag = "world_current";
            string dir = Path.GetFullPath(Path.Combine("Shots~", "gauntlet", tag));
            Directory.CreateDirectory(dir);

            var scene = EditorSceneManager.OpenScene("Assets/OODA/Scenes/TurnBattle.unity");
            if (Ooda.Fx.ToonSky.Enabled) Ooda.Fx.ToonSky.Apply(scene);
            Ooda.Fx.ToonLook.Apply();
            Ooda.Fx.CityScape.Ensure();
            Ooda.Fx.EastlandScape.Ensure();
            Shader.SetGlobalFloat("_ToonTime", 42f);

            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            var camGo = new GameObject("WorldOverhaulCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 60000f;
            cam.fieldOfView = 52f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.targetTexture = rt;
            Ooda.Fx.ToonLook.Dress(cam);

            // 1. Harbour Coast (west bay, coastal cliffs, bridge, town & alpine skyline)
            Shot(cam, rt, dir, "01_harbour_coast",
                new Vector3(-10600, 680, -2700),
                new Vector3(-7600, 120, -2400));

            // 2. Chalet Lake dogfight corridor (looking north over lake, village, viaduct & peaks)
            var lake = Ooda.Turn.Core.Arenas.All[2];
            Shot(cam, rt, dir, "02_chalet_lake",
                new Vector3((float)lake.x - 180, (float)lake.altFt * 0.3048f + 160, (float)lake.z - 2200),
                new Vector3((float)lake.x + 120, (float)lake.altFt * 0.3048f - 240, (float)lake.z + 2500));

            // 3. Peak Maze high-altitude amphitheater & canyons
            var maze = Ooda.Turn.Core.Arenas.All[0];
            Shot(cam, rt, dir, "03_peak_maze",
                new Vector3((float)maze.x - 1200, (float)maze.altFt * 0.3048f + 220, (float)maze.z - 1900),
                new Vector3((float)maze.x + 600, (float)maze.altFt * 0.3048f - 380, (float)maze.z + 1400));

            // 4. High Pass saddle & flanking ridges
            var pass = Ooda.Turn.Core.Arenas.All[1];
            Shot(cam, rt, dir, "04_high_pass",
                new Vector3((float)pass.x - 750, (float)pass.altFt * 0.3048f + 120, (float)pass.z - 2400),
                new Vector3((float)pass.x + 550, (float)pass.altFt * 0.3048f - 320, (float)pass.z + 2100));

            // 5. Town & Farmland looking north toward the foothills and Alps
            var farm = Ooda.Turn.Core.Arenas.All[3];
            Shot(cam, rt, dir, "05_farmland_town",
                new Vector3((float)farm.x - 900, (float)farm.altFt * 0.3048f + 120, (float)farm.z - 1800),
                new Vector3((float)farm.x + 1200, (float)farm.altFt * 0.3048f - 280, (float)farm.z + 2600));

            // 6. Volcano Isle & sea stacks off the north-west coast
            var volc = Ooda.Turn.Core.Arenas.All[8];
            Shot(cam, rt, dir, "06_volcano_isle",
                new Vector3((float)volc.x - 1600, (float)volc.altFt * 0.3048f + 160, (float)volc.z - 2400),
                new Vector3((float)volc.x + 150, (float)volc.altFt * 0.3048f - 480, (float)volc.z + 200));

            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log($"OODA world overhaul benchmark: saved 6 frames to {dir}");
        }

        /// <summary>Rebuilds TestWorld, TurnBattle and Title scenes, then captures the 6-arena benchmark in one batch run.</summary>
        public static void RebuildAndCaptureWorld()
        {
            TestWorldBuilder.Build();
            TurnBattleBuilder.Build();
            TitleBuilder.Build();
            CaptureWorldOverhaul();
        }

        /// <summary>Reimports aircraft with readable meshes and renders LeftWing snap + MultiBreak verification frames.</summary>
        public static void RebuildPlanesAndTestBreakup()
        {
            TurnBattleBuilder.Build();
            JetTestBuilder.Build();

            string dir = Path.GetFullPath(Path.Combine("Shots~", "gauntlet", "breakup_test"));
            Directory.CreateDirectory(dir);
            var scene = EditorSceneManager.OpenScene("Assets/OODA/Scenes/TurnBattle.unity");
            if (Ooda.Fx.ToonSky.Enabled) Ooda.Fx.ToonSky.Apply(scene);
            Ooda.Fx.ToonLook.Apply();
            Shader.SetGlobalFloat("_ToonTime", 42f);

            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            var camGo = new GameObject("BreakupTestCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.25f; cam.farClipPlane = 60000f; cam.fieldOfView = 42f;
            cam.clearFlags = CameraClearFlags.Skybox; cam.targetTexture = rt;
            Ooda.Fx.ToonLook.Dress(cam);

            Vector3 origin = new Vector3(0f, 1100f, -1500f);

            // Shot 1: Bf 109 Left Wing Snap (hit on left wing root)
            var bfAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/OODA/Prefabs/Bf109.prefab");
            if (bfAsset != null)
            {
                var bf = (GameObject)PrefabUtility.InstantiatePrefab(bfAsset);
                bf.transform.position = origin;
                bf.transform.rotation = Quaternion.Euler(12f, 30f, -35f);
                var bk = bf.AddComponent<Ooda.Turn.AircraftBreakup>();
                // Trigger a deterministic LeftWing breakup and advance debris ~0.35s so the severed wing clearly separates
                var hit = new Ooda.Turn.Core.HitEvent { time = 1.5, shooter = 0, target = 1, damage = 2.4, downed = true, local = new Ooda.Flight.Core.Vec3d(-2.5, 0, 0) };
                bk.Trigger(hit, bf.transform.forward * 80f, 7);
                foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                    if (go.name.Contains("_Debris_")) { go.transform.position += bf.transform.TransformDirection(new Vector3(-5.5f, 2.2f, -2.8f)); go.transform.Rotate(35f, 55f, 45f, Space.Self); }
                Shot(cam, rt, dir, "01_bf109_wing_snap", origin + new Vector3(-16f, 6.5f, -12f), origin + new Vector3(-1.5f, 0.5f, 0f));
                bk.Restore();
                UnityEngine.Object.DestroyImmediate(bf);
            }

            // Shot 2: Spitfire Multi-Break (wing + tail shear on heavy cannon kill)
            var spAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/OODA/Prefabs/Spitfire.prefab");
            if (spAsset != null)
            {
                var sp = (GameObject)PrefabUtility.InstantiatePrefab(spAsset);
                sp.transform.position = origin;
                sp.transform.rotation = Quaternion.Euler(-8f, 140f, 28f);
                var bk = sp.AddComponent<Ooda.Turn.AircraftBreakup>();
                var hit = new Ooda.Turn.Core.HitEvent { time = 2.1, shooter = 1, target = 0, damage = 4.8, downed = true, local = new Ooda.Flight.Core.Vec3d(2.0, 0, -1.0) };
                // Find a seed that hits MultiBreak
                for (int s = 0; s < 50; s++)
                    if (Ooda.Turn.AircraftBreakup.PickKind(hit, s) == Ooda.Turn.AircraftBreakup.BreakKind.MultiBreak) { bk.Trigger(hit, sp.transform.forward * 75f, s); break; }
                int dIdx = 0;
                foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                    if (go.name.Contains("_Debris_"))
                    {
                        go.transform.position += sp.transform.TransformDirection(dIdx == 0 ? new Vector3(-5.2f, 2.0f, -2.0f) : new Vector3(1.5f, 2.8f, -6.0f));
                        go.transform.Rotate(40f + 25f * dIdx, -50f, 65f, Space.Self);
                        dIdx++;
                    }
                Shot(cam, rt, dir, "02_spitfire_multi_break", origin + new Vector3(16f, 6.5f, 12f), origin);
                bk.Restore();
                UnityEngine.Object.DestroyImmediate(sp);
            }

            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log($"OODA breakup test: saved frames to {dir}");
        }

        /// <summary>
        /// Renders six aerial verification angles across the redesigned interconnected alpine island:
        /// Western Harbour &amp; Cascade Gorge, Chalet Lake Crossroads, Peak Maze Amphitheatre &amp; canyons,
        /// High Pass Two-Tier Valley &amp; NW Glacier Fjord, Eastern Terraced Basin &amp; Sunlit Ridge Fin,
        /// and North Divide Horn with Adlerhorst Castle.
        /// </summary>
        [MenuItem("OODA/Island Tour Shots")]
        public static void CaptureIslandTour()
        {
            string tag = Environment.GetEnvironmentVariable("OODA_SHOT_TAG");
            if (string.IsNullOrWhiteSpace(tag)) tag = "island_tour";
            string dir = Path.GetFullPath(Path.Combine("Shots~", "gauntlet", tag));
            Directory.CreateDirectory(dir);

            var scene = EditorSceneManager.OpenScene("Assets/OODA/Scenes/TurnBattle.unity");
            if (Ooda.Fx.ToonSky.Enabled) Ooda.Fx.ToonSky.Apply(scene);
            Ooda.Fx.ToonLook.Apply();
            Ooda.Fx.CityScape.Ensure();
            Ooda.Fx.EastlandScape.Ensure();
            Shader.SetGlobalFloat("_ToonTime", 42f);

            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            var camGo = new GameObject("IslandTourCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 2f;
            cam.farClipPlane = 65000f;
            cam.fieldOfView = 54f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.targetTexture = rt;
            Ooda.Fx.ToonLook.Dress(cam);

            // 1. Western Harbour Bay -> Emerald Steppe & Western Cascade Gorge
            Shot(cam, rt, dir, "01_west_cascade_harbour",
                new Vector3(-9200, 950, -2950),
                new Vector3(-5600, 380, -350));

            // 2. Chalet Lake Grand Crossroads -> Twin Buttresses, Railway Viaduct & Main Pass
            Shot(cam, rt, dir, "02_chalet_crossroads",
                new Vector3(-450, 980, -4550),
                new Vector3(120, 420, 1400));

            // 3. Peak Maze Glacial Amphitheatre -> Adler Gorge & East Portal Fjord
            Shot(cam, rt, dir, "03_peak_maze_amphitheatre",
                new Vector3(2450, 2150, 2950),
                new Vector3(5400, 1280, 6200));

            // 4. High Pass Two-Tier Glacial Valley -> Crown Divide Saddle & NW Glacier Fjord
            Shot(cam, rt, dir, "04_high_pass_fjord",
                new Vector3(-5450, 1950, 950),
                new Vector3(-4200, 1020, 5600));

            // 5. Eastern Terraced Basin & Dragon's Staircase -> Sunlit Ridge Fin
            Shot(cam, rt, dir, "05_eastern_terraces",
                new Vector3(4100, 1450, -3850),
                new Vector3(4450, 760, 2450));

            // 6. North Divide Horn & Adlerhorst Eagle's-Nest Crag panorama
            Shot(cam, rt, dir, "06_north_divide_horn",
                new Vector3(-1150, 2950, 850),
                new Vector3(450, 1750, 5200));

            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            Debug.Log($"OODA island tour shots: saved 6 frames to {dir}");
        }

        static void ApplyHoloMat(GameObject go, Material mat)
        {
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) if (a != null) UnityEngine.Object.DestroyImmediate(a.gameObject);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) if (ps != null) UnityEngine.Object.DestroyImmediate(ps.gameObject);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }
    }
}
