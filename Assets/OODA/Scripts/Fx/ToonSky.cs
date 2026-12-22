using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Ooda.Fx
{
    /// <summary>
    /// Sets up the daylight sky dome, atmospheric sun/wind globals, and realistic 3D volumetric raymarched clouds on
    /// every scene as it loads (so the world builders and saved scenes stay untouched). The scene's placed banks under
    /// "Clouds" are hidden and baked at load time through <see cref="CloudVolume"/> into a 3D weather volume containing
    /// alpine valley mist, fair-weather cumulus, towering cumulus congestus, and flat-topped Cumulonimbus Incus anvil
    /// thunderheads with rain curtains, plus high-altitude filamentous cirrus ice clouds across the upper sky.
    /// </summary>
    public static class ToonSky
    {
        // ---- the palette (Cloud Paint / Ghibli sky: deep royal cobalt overhead, clear cerulean horizon so lit clouds pop)
        public static readonly Color Zenith = Hex("#1b4c9e"), High = Hex("#3c82cc"), Horizon = Hex("#9ed4f2"), Glow = Hex("#ffdfb5"),
            Ground = Hex("#6bb0d6"), Sun = Hex("#fffbe8"), SunRing = Hex("#fff2cf");

        /// <summary>The kinds of cloud, by height (see ToonCloud.shader).</summary>
        public enum Kind { Cumulus = 0, Storm = 1, Cirrus = 2, Low = 3, Rain = 4 }

        // per kind: lit (clean daylight pearl calibrated below ToonLook bloom threshold so internal folds stay sculpted),
        // shade (luminous sky-periwinkle), belly (airy cerulean-indigo, never heavy flat navy)
        static readonly Color[] KindLit = { Hex("#dde4ef"), Hex("#cfd8e6"), Hex("#fffcf6"), Hex("#e0e6f0") };
        static readonly Color[] KindShade = { Hex("#88b0de"), Hex("#6f8ab6"), Hex("#dce8f8"), Hex("#9bb9dc") };
        static readonly Color[] KindBelly = { Hex("#5a7eb6"), Hex("#415882"), Hex("#dce8f8"), Hex("#6f90be") };
        public static readonly Color RainCol = Hex("#7e96cc"), FlashCol = Hex("#fffbd2");
        /// <summary>The wind the banks ride (they all drift this way).</summary>
        public static readonly Vector3 Wind = new Vector3(0.8f, 0f, 0.6f);
        // per kind: drift speed (m/s), the span it drifts over while it forms and dissolves (m), billow rate, billow size
        // (gentle micro-breathing only: large puff pulsing reads as rubbery wobble when flying past)
        static readonly Vector4[] KindDrift = { new Vector4(8f, 3800f, 0.16f, 0.014f), new Vector4(5f, 2800f, 0.20f, 0.016f), new Vector4(22f, 9500f, 0.12f, 0.010f), new Vector4(3.5f, 1400f, 0.14f, 0.012f) };

        // heights (m) the kinds live at: AlpineWorld.MakeClouds puts low banks a few hundred metres over low ground,
        // and three bands at 2600-3300, 3500-4200 and 4600-5400; BankMesh shifts storm bases down and cirrus up to real strata
        const float LowBelow = 2200f, StormFrom = 3400f, CirrusFrom = 4400f, StormShare = 0.42f;

        /// <summary>Off: leave the scenes' own sky and cloud models alone (for comparing).</summary>
        public static bool Enabled = true;

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode) { if (Enabled) Apply(scene); }

        /// <summary>The toon sky and clouds on this scene (safe to call again: it does the clouds once).</summary>
        public static void Apply(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var sun = SunOf(roots);
            Vector3 toSun = sun != null ? -sun.transform.forward : new Vector3(0.4f, 0.6f, 0.3f).normalized;
            Shader.SetGlobalVector("_ToonSunDir", toSun);
            // (colour arrays go up as they are, so they go up in the colour space the shaders work in)
            bool lin = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Vector4[] V(Color[] cs) { var v = new Vector4[cs.Length]; for (int i = 0; i < cs.Length; i++) v[i] = lin ? cs[i].linear : cs[i]; return v; }
            Shader.SetGlobalVectorArray("_KindLit", V(KindLit));
            Shader.SetGlobalVectorArray("_KindShade", V(KindShade));
            Shader.SetGlobalVectorArray("_KindBelly", V(KindBelly));
            Shader.SetGlobalVectorArray("_KindDrift", KindDrift);
            Shader.SetGlobalColor("_RainCol", RainCol);
            Shader.SetGlobalColor("_FlashCol", FlashCol);
            WeatherSystem.PushWaterAndWindGlobals();

            var skySrc = Resources.Load<Material>("ToonSky");
            if (skySrc != null && (RenderSettings.skybox == null || RenderSettings.skybox.shader != skySrc.shader))
            {
                var sky = new Material(skySrc) { name = "ToonSky (scene)" };
                sky.SetColor("_Zenith", Zenith); sky.SetColor("_High", High); sky.SetColor("_Horizon", Horizon);
                sky.SetColor("_Glow", Glow); sky.SetColor("_Ground", Ground); sky.SetColor("_Sun", Sun); sky.SetColor("_SunRing", SunRing);
                RenderSettings.skybox = sky;
                if (RenderSettings.fog) RenderSettings.fogColor = Horizon;   // (far hills melt into the horizon's colour)
            }

            foreach (var go in roots)
                if (go.name == "Clouds") Clouds(go.transform, forceRebuild: false);
            SkyTime.Apply(scene);
            if (Application.isPlaying && Clock.Instance == null)
                Object.DontDestroyOnLoad(new GameObject("ToonSky clock", typeof(Clock)) { hideFlags = HideFlags.HideInHierarchy });
        }

        /// <summary>Rebuilds the active scene's volumetric island cloud field to match the current WeatherSystem state.</summary>
        public static void RebuildClouds(Scene scene)
        {
            if (!Enabled || !scene.IsValid()) return;
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Clouds") Clouds(go.transform, forceRebuild: true);
        }

        static Light SunOf(GameObject[] roots)
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            Light best = null;
            foreach (var go in roots)
                foreach (var l in go.GetComponentsInChildren<Light>())
                    if (l.type == LightType.Directional && (best == null || l.intensity > best.intensity)) best = l;
            return best;
        }

        // ---------------------------------------------------------------------------------------------------------
        // the clouds (GPU 3D volumetric raymarched skyscape via CloudVolume)

        static GameObject islandVolume;
        static RenderTexture islandField;
        static bool islandCloudsVisible = true;

        /// <summary>Hides the Island's volumetric cloud dome while fighting out over the Cloud Sea arena, and restores it back over the Island.</summary>
        public static void SetIslandCloudsVisible(bool on)
        {
            islandCloudsVisible = on;
            if (islandVolume != null) islandVolume.SetActive(on);
            CloudShadows.Show(on);
        }

        static void Clouds(Transform root, bool forceRebuild)
        {
            var existing = root.Find("Volumetric clouds");
            if (existing != null)
            {
                if (!forceRebuild) return;
                if (Application.isPlaying) Object.Destroy(existing.gameObject);
                else Object.DestroyImmediate(existing.gameObject);
                islandVolume = null;
                CloudShadows.Drop();
                if (islandField != null)
                {
                    islandField.Release();
                    if (Application.isPlaying) Object.Destroy(islandField);
                    else Object.DestroyImmediate(islandField);
                    islandField = null;
                }
                Shader.SetGlobalFloat("_GlobalLightningCount", 0f);
            }

            var holder = new GameObject("Volumetric clouds").transform;
            holder.SetParent(root, false);
            holder.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            holder.localScale = Vector3.one;
            if (holder.lossyScale != Vector3.one) { holder.SetParent(null, true); holder.localScale = Vector3.one; }

            var cfg = WeatherSystem.Active;
            int wSeed = WeatherSystem.Seed;
            bool defaultSeed = (wSeed == 1943);
            Vector3 windDir = WeatherSystem.WindDir;
            if (windDir.sqrMagnitude < 0.01f) windDir = Wind.normalized;

            var forms = new List<CloudVolume.CloudForm>(112);
            var rain = new List<Vector4>(16);
            var kinds = new int[4];
            var pieces = new List<Bounds>(8);
            var tallCandidates = new List<(Vector3 center, float horizR, int seed, float seed01)>(24);

            for (int b = 0; b < root.childCount; b++)
            {
                var bank = root.GetChild(b);
                if (bank == holder) continue;
                pieces.Clear();
                foreach (var r in bank.GetComponentsInChildren<Renderer>())
                {
                    if (r.name.StartsWith("Haze")) { r.enabled = false; continue; }
                    pieces.Add(r.bounds);
                    r.enabled = false;
                }
                if (pieces.Count == 0) continue;

                Bounds bb = pieces[0];
                for (int i = 1; i < pieces.Count; i++) bb.Encapsulate(pieces[i]);
                int seed = unchecked(b * 7919 + 17 + (defaultSeed ? 0 : wSeed * 31));
                float seed01 = R01(seed, 5);
                float y = bank.position.y;
                float horizR = Mathf.Max(bb.extents.x, bb.extents.z);
                bool tall = y >= StormFrom;

                // Subtle organic spatial shift on randomized weather fronts so clouds & storms sit in fresh zones each flight.
                Vector3 jitter = defaultSeed
                    ? Vector3.zero
                    : new Vector3((R01(seed, 71) - 0.5f) * 3200f, 0f, (R01(seed, 73) - 0.5f) * 3200f);
                Vector3 center = bb.center + jitter;

                if (y >= CirrusFrom)
                {
                    // High-altitude filamentous cirrus ice clouds are rendered analytically across the upper sky dome.
                    kinds[(int)Kind.Cirrus]++;
                    continue;
                }

                if (y < LowBelow)
                {
                    if (R01(seed, 83) > cfg.ValleyMistKeep) continue;
                    // Soft translucent alpine valley mist / stratus ribbon drifting gently through mountain passes.
                    float r = Mathf.Clamp(horizR * 2.15f * cfg.CloudScaleMul, 480f, 1450f);
                    float h = Mathf.Clamp(bb.size.y * 2.1f, 320f, 680f);
                    forms.Add(new CloudVolume.CloudForm
                    {
                        posR = new Vector4(center.x, bb.min.y + 40f, center.z, r),
                        shape = new Vector4(h, CloudVolume.KindValleyMist, seed01, 1.25f),
                        wind = new Vector4(windDir.x, 0f, windDir.z, 0.90f),
                    });
                    kinds[(int)Kind.Low]++;
                    continue;
                }

                if (tall && cfg.MaxStorms > 0 && kinds[(int)Kind.Storm] < cfg.MaxStorms && R01(seed, 99) < cfg.StormChance)
                {
                    AddStormAnvil(forms, rain, center, horizR * cfg.CloudScaleMul, seed, seed01, windDir);
                    kinds[(int)Kind.Storm]++;
                    continue;
                }

                if (tall) tallCandidates.Add((center, horizR, seed, seed01));

                if (R01(seed, 89) > cfg.CumulusKeep) continue;

                // Varied fair-weather cumulus stages (humilis, mediocris, and towering cumulus congestus cathedrals).
                int cumStyle = (int)(R01(seed, 19) * 3f) % 3;
                bool congestus = tall || cumStyle == 2;
                float shelfBase = congestus ? Rng(seed, 23, 2350f, 2850f)
                                : cumStyle == 0 ? Rng(seed, 23, 2280f, 2720f)
                                : Rng(seed, 23, 2500f, 3150f);
                float cr = (congestus ? Mathf.Clamp(horizR * 1.95f, 880f, 1580f)
                          : Mathf.Clamp(horizR * 2.05f, 780f, 1520f)) * cfg.CloudScaleMul;
                float ch = (congestus ? Rng(seed, 24, 1800f, 2750f)
                          : cumStyle == 0 ? Rng(seed, 24, 720f, 1150f)
                          : Rng(seed, 24, 1150f, 1680f)) * cfg.CloudScaleMul;
                float widthScale = congestus ? Rng(seed, 25, 1.05f, 1.32f) : (cumStyle == 0 ? 1.28f : 1.12f);
                Vector3 cpos = ClearOfVolcano(new Vector3(center.x, shelfBase, center.z), cr, windDir);
                if (Vector2.Distance(new Vector2(cpos.x, cpos.z), new Vector2(-2400f, -1400f)) < cr * 2.2f)
                    continue;
                forms.Add(new CloudVolume.CloudForm
                {
                    posR = new Vector4(cpos.x, cpos.y, cpos.z, cr),
                    shape = new Vector4(ch, congestus ? CloudVolume.KindCongestus : CloudVolume.KindCumulus, seed01, widthScale),
                    wind = new Vector4(windDir.x, 0f, windDir.z, 1.0f),
                });
                kinds[(int)Kind.Cumulus]++;
            }

            // Guarantee minimum storm anvils in Squall Front / Thunderstorm weather (promoting remaining tall cells or spawning island fronts).
            int idx = 0;
            while (kinds[(int)Kind.Storm] < cfg.MinStorms && kinds[(int)Kind.Storm] < cfg.MaxStorms && rain.Count < 16)
            {
                if (idx < tallCandidates.Count)
                {
                    var tc = tallCandidates[idx++];
                    AddStormAnvil(forms, rain, tc.center, tc.horizR * cfg.CloudScaleMul, tc.seed + 503, tc.seed01, windDir);
                }
                else
                {
                    int exSeed = unchecked(wSeed * 131 + idx * 4099 + 91);
                    idx++;
                    float ang = R01(exSeed, 13) * Mathf.PI * 2f;
                    float dist = Rng(exSeed, 17, 5200f, 15500f);
                    Vector3 sc = new Vector3(Mathf.Cos(ang) * dist, 2350f, Mathf.Sin(ang) * dist);
                    AddStormAnvil(forms, rain, sc, Rng(exSeed, 29, 780f, 1080f) * cfg.CloudScaleMul, exSeed, R01(exSeed, 31), windDir);
                }
                kinds[(int)Kind.Storm]++;
            }

            // Extra drifting alpine valley & coastal stratus blankets for Alpine Mist, Squall, and Thunderstorm weather.
            for (int m = 0; m < cfg.ExtraMistBanks; m++)
            {
                int mSeed = unchecked(wSeed * 97 + m * 3571 + 43);
                float mx = Rng(mSeed, 3, -13000f, 15000f);
                float mz = Rng(mSeed, 7, -11000f, 11000f);
                float my = Rng(mSeed, 11, 340f, 1120f);
                float mr = Rng(mSeed, 15, 760f, 1650f);
                float mh = Rng(mSeed, 19, 320f, 580f);
                forms.Add(new CloudVolume.CloudForm
                {
                    posR = new Vector4(mx, my, mz, mr),
                    shape = new Vector4(mh, CloudVolume.KindValleyMist, R01(mSeed, 23), 1.38f),
                    wind = new Vector4(windDir.x, 0f, windDir.z, 0.92f),
                });
                kinds[(int)Kind.Low]++;
            }

            Vector3 boxMin = new Vector3(-22000f, 250f, -22000f);
            Vector3 boxSize = new Vector3(44000f, 7250f, 44000f);
            islandField = CloudVolume.BakeField("IslandCloudField", forms.ToArray(), boxMin, boxSize, false, 0f, 0f, Vector2.zero, 0f, 7);
            islandVolume = CloudVolume.CreateRenderer("Island Volumetric Sky", holder, islandField, boxMin, boxSize, rain.ToArray(), false, true, out _);
            if (islandVolume != null) islandVolume.SetActive(islandCloudsVisible);
            CloudShadows.Bind(islandVolume != null ? islandField : null, boxMin, boxSize);
            CloudShadows.Show(islandCloudsVisible);
            Debug.Log($"OODA: volumetric island clouds ({WeatherSystem.CurrentName}, seed {wSeed}): {forms.Count} 3D formations ({kinds[0]} cumulus, {kinds[1]} anvil storms, {kinds[3]} valley mist) + high cirrus.");
        }

        /// <summary>The room (m) kept round the volcano's crater for its own black smoke (VolcanoSmoke), and how far (m) the
        /// clouds drift in the ten minutes or so a flight lasts.</summary>
        const float VolcanoRoom = 900f, DriftAhead = 6000f;

        /// <summary>Where to put a cloud so that it doesn't sit on the volcano's crater, or drift over it, and hide the smoke:
        /// moved sideways to the wind until its path passes clear, always to the north, so it doesn't stand between
        /// the volcano and the lagoon and canyon, where the fights are.</summary>
        static Vector3 ClearOfVolcano(Vector3 pos, float r, Vector3 windDir)
        {
            var wind = new Vector2(windDir.x, windDir.z).normalized;
            var side = new Vector2(-wind.y, wind.x);
            if (side.y < 0f) side = -side;
            var from = new Vector2(pos.x - (float)Ooda.Turn.Core.Island.VolcanoX, pos.z - (float)Ooda.Turn.Core.Island.VolcanoZ);
            var closest = from + wind * Mathf.Clamp(-Vector2.Dot(from, wind), 0f, DriftAhead);
            float room = r * 1.3f + VolcanoRoom;
            if (closest.magnitude >= room) return pos;
            return pos + new Vector3(side.x, 0f, side.y) * (room - Vector2.Dot(from, side));
        }

        static void AddStormAnvil(List<CloudVolume.CloudForm> forms, List<Vector4> rain, Vector3 center, float horizR, int seed, float seed01, Vector3 windDir)
        {
            float baseY = Rng(seed, 21, 2150f, 2600f);
            float r = Mathf.Clamp(horizR * 1.45f, 760f, 1220f);
            float h = Rng(seed, 22, 3300f, 4150f);
            Vector3 pos = new Vector3(center.x, baseY, center.z);
            // Keep the central sun-viewing origin clear (including downwind anvil spread) so storms frame cleanly from outside.
            Vector2 camXZ = new Vector2(-2400f, -1400f);
            Vector2 posXZ = new Vector2(pos.x, pos.z);
            Vector2 anvilXZ = posXZ + new Vector2(windDir.x, windDir.z) * (r * 2.2f);
            if (Vector2.Distance(posXZ, camXZ) < r * 2.8f || Vector2.Distance(anvilXZ, camXZ) < r * 2.4f)
                pos += new Vector3(-windDir.z, 0f, windDir.x) * (r * 3.2f);
            pos = ClearOfVolcano(pos, r * 1.6f, windDir);
            forms.Add(new CloudVolume.CloudForm
            {
                posR = new Vector4(pos.x, pos.y, pos.z, r),
                shape = new Vector4(h, CloudVolume.KindStormAnvil, seed01, 1.0f),
                wind = new Vector4(windDir.x, 0f, windDir.z, 1.02f),
            });
            if (rain.Count < 16) rain.Add(new Vector4(pos.x, baseY, pos.z, r * 1.35f));
        }

        /// <summary>
        /// The clouds' clock, in real time: the battle stops the game's clock while you plan, and the sky should not.
        /// </summary>
        sealed class Clock : MonoBehaviour
        {
            public static Clock Instance;
            void Awake() => Instance = this;
            void OnDestroy() { if (Instance == this) Instance = null; }
            void Update() => Shader.SetGlobalFloat("_ToonTime", Time.unscaledTime);
        }

        // stable hashes, so the clouds are the same every run
        static uint H(uint x) { x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16; return x; }
        static float R01(int a, int b) => (H((uint)a * 73856093U ^ H((uint)b * 19349663U + 0x9e3779b9U)) & 0xffffff) / 16777216f;
        static float Rng(int a, int b, float lo, float hi) => lo + (hi - lo) * R01(a, b);
    }
}
