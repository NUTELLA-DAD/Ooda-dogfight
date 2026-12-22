using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Ooda.Fx
{
    /// <summary>
    /// Time-of-day lighting and vibrant atmospheric colour system shared across the Island, Cloud Sea, and Title scenes.
    /// Drives the directional sun light, sky dome (ToonSky.shader), aerial perspective &amp; fog (ToonLook), low valley fog,
    /// rain shaft tinting, high cirrus, and 3D volumetric cloud multi-scattering palettes (VolumetricClouds.shader).
    /// Press F8 anywhere in-game (or use the Time of day row in Settings, or pass -time &lt;preset&gt; / OODA_TIME) to switch
    /// live between Day, Golden Hour, Sunset (vibrant oranges, coral-pinks, and royal purples), Twilight, and Dawn.
    /// </summary>
    public static class SkyTime
    {
        public enum Preset
        {
            Day = 0,
            Golden = 1,
            Sunset = 2,
            Twilight = 3,
            Dawn = 4,
        }

        public struct Palette
        {
            public string Label;
            // Directional light orientation (Unity Euler x = elevation pitch down, y = azimuth) & light tint/strength.
            public float SunPitchDeg, SunYawDeg, SunLightIntensity;
            public Color SunLightColor;
            // Skybox dome gradient (ToonSky.shader).
            public Color Zenith, High, Horizon, HorizonBand, Glow, Ground, SunDisc, SunRing;
            public float HorizonBandStrength;
            // Trilight scene ambient & ToonAtmosphere aerial perspective.
            public Color AmbientSky, AmbientHorizon, AmbientGround;
            public Color AtmoColor, AtmoSunColor;
            public float AtmoSunPower;
            // 3D volumetric cloud lighting (VolumetricClouds.shader).
            public Color CloudSun;        // Direct sunlight on bright cloud faces
            public Color CloudRim;        // Vibrant sunset/sunrise scatter on thin rims & mid-lit folds (orange/pink/magenta)
            public Color CloudMid;        // Mid-shadow scatter (vibrant coral-pink / rose-orchid at sunset, cool silver by day)
            public Color CloudSkyTop;     // Upper hemisphere ambient bounce on cloud tops
            public Color CloudSkyBot;     // Lower hemisphere ambient bounce on cloud undersides (purples/rose-violet at sunset)
            public Color CloudStormBot;   // Deep brooding storm core & wall-cloud shadow tone
            public Color CloudCirrus;     // High-altitude cirrus ice filament tint
            public Color CloudRain;       // Rain curtain ambient tint
            public Color LowFogColor;     // Valley & coastal volumetric low fog ambient colour
            public Color LowFogSunColor;  // Forward-scattered sun glow inside low valley fog
            public Color CloudInside;     // In-cloud cockpit whiteout colour (CloudScape)
            // Sea of Thieves-inspired ocean, lake & river palette (ToonWater.shader).
            public Color WaterShallow;    // Crystal aquamarine/turquoise coastal & lake shallows
            public Color WaterMid;        // Vivid cerulean-teal mid-depth body
            public Color WaterDeep;       // Deep velvety Prussian-sapphire / royal-indigo troughs
            public Color WaterSss;        // Backlit translucent emerald-jade / sunset-coral wave crest glow
            public Color WaterFoam;       // Sun-tinted lacy whitecap & coastal surf foam
            public float SunsetFactor;    // 0 = crisp daylight, 1 = full multi-hue sunset/dawn chromatic scattering
            public float LowFogDensity;   // Multiplier on volumetric valley/coastal low fog density
        }

        const string PrefKey = "ooda.gfx.timeOfDay";

        // ---- Centralized time-of-day lighting & vibrant cloud palettes (all tuning numbers in one place) ----
        static readonly Palette[] Palettes =
        {
            // 0. Day — crisp high-afternoon daylight matching Furball's sunlit Alps and realistic white-and-sky-blue clouds.
            new Palette
            {
                Label = "Day",
                SunPitchDeg = 36f, SunYawDeg = -35f, SunLightIntensity = 1.32f, SunLightColor = Hex("#ffefd2"),
                Zenith = Hex("#2459ad"), High = Hex("#4a94d8"), Horizon = Hex("#b9dff0"), HorizonBand = Hex("#e4f0ec"),
                Glow = Hex("#ffdfb5"), Ground = Hex("#6bb0d6"), SunDisc = Hex("#fffbe8"), SunRing = Hex("#fff2cf"),
                HorizonBandStrength = 0.28f,
                AmbientSky = Hex("#5288df"), AmbientHorizon = Hex("#7da9ce"), AmbientGround = Hex("#7a7844"),
                AtmoColor = Hex("#8cbfe4"), AtmoSunColor = Hex("#ffdba8"), AtmoSunPower = 4.2f,
                CloudSun = Hex("#fffef7"), CloudRim = Hex("#fff9ee"), CloudMid = Hex("#d6e4f5"),
                CloudSkyTop = Hex("#c7e0fc"), CloudSkyBot = Hex("#abc4e3"), CloudStormBot = Hex("#7d94b5"),
                CloudCirrus = Hex("#e0eaf5"), CloudRain = Hex("#93a8bf"),
                LowFogColor = Hex("#b4d6ee"), LowFogSunColor = Hex("#fff2d6"),
                CloudInside = new Color(0.90f, 0.91f, 0.96f),
                WaterShallow = Hex("#62d6cb"), WaterMid = Hex("#1b84a2"), WaterDeep = Hex("#0d3f70"),
                WaterSss = Hex("#0cf2c4"), WaterFoam = Hex("#f7fcff"),
                SunsetFactor = 0.0f, LowFogDensity = 0.15f,
            },

            // 1. Golden — rich late-afternoon honey-gold sunlight, fiery tangerine rims, and cool slate-violet shadows.
            new Palette
            {
                Label = "Golden Hour",
                SunPitchDeg = 16f, SunYawDeg = -50f, SunLightIntensity = 1.34f, SunLightColor = Hex("#ffcf8a"),
                Zenith = Hex("#17347a"), High = Hex("#4b73b8"), Horizon = Hex("#f2ba88"), HorizonBand = Hex("#ffaa6e"),
                Glow = Hex("#ffb45c"), Ground = Hex("#6a7aa6"), SunDisc = Hex("#fff2c2"), SunRing = Hex("#ffbe6b"),
                HorizonBandStrength = 0.48f,
                AmbientSky = Hex("#5d74ba"), AmbientHorizon = Hex("#b6928c"), AmbientGround = Hex("#78653f"),
                AtmoColor = Hex("#cfa79a"), AtmoSunColor = Hex("#ffba6b"), AtmoSunPower = 3.2f,
                CloudSun = Hex("#ffd57d"), CloudRim = Hex("#ff8538"), CloudMid = Hex("#e88c8c"),
                CloudSkyTop = Hex("#8496cf"), CloudSkyBot = Hex("#806b9e"), CloudStormBot = Hex("#524c78"),
                CloudCirrus = Hex("#ffd899"), CloudRain = Hex("#5b5575"),
                LowFogColor = Hex("#d9b9ad"), LowFogSunColor = Hex("#ffbe78"),
                CloudInside = new Color(0.88f, 0.78f, 0.75f),
                WaterShallow = Hex("#45d4be"), WaterMid = Hex("#0e6c88"), WaterDeep = Hex("#062147"),
                WaterSss = Hex("#2de8b0"), WaterFoam = Hex("#fff0d6"),
                SunsetFactor = 0.65f, LowFogDensity = 0.50f,
            },

            // 2. Sunset — fiery molten golden-orange rims, electric coral-pink mid-folds, and deep royal-purple shadows.
            new Palette
            {
                Label = "Sunset",
                SunPitchDeg = 6.5f, SunYawDeg = -62f, SunLightIntensity = 1.32f, SunLightColor = Hex("#ff9147"),
                Zenith = Hex("#141345"), High = Hex("#4f2f7c"), Horizon = Hex("#e86a62"), HorizonBand = Hex("#ff7a3d"),
                Glow = Hex("#ff8c33"), Ground = Hex("#482e5c"), SunDisc = Hex("#ffe4a6"), SunRing = Hex("#ff8633"),
                HorizonBandStrength = 0.80f,
                AmbientSky = Hex("#5e4091"), AmbientHorizon = Hex("#c26478"), AmbientGround = Hex("#57384a"),
                AtmoColor = Hex("#ad5c7c"), AtmoSunColor = Hex("#ff8a42"), AtmoSunPower = 2.6f,
                CloudSun = Hex("#ffb245"), CloudRim = Hex("#ff5c21"), CloudMid = Hex("#eb4b88"),
                CloudSkyTop = Hex("#754eb3"), CloudSkyBot = Hex("#7d408a"), CloudStormBot = Hex("#472d6e"),
                CloudCirrus = Hex("#ff8c9e"), CloudRain = Hex("#523969"),
                LowFogColor = Hex("#a36b9e"), LowFogSunColor = Hex("#ff9a5c"),
                CloudInside = new Color(0.72f, 0.48f, 0.62f),
                WaterShallow = Hex("#60a8b8"), WaterMid = Hex("#1f4b78"), WaterDeep = Hex("#0d1942"),
                WaterSss = Hex("#ff825c"), WaterFoam = Hex("#ffd6c2"),
                SunsetFactor = 1.0f, LowFogDensity = 0.60f,
            },

            // 3. Twilight — deep velvet indigo-violet dusk with burning rose-magenta & ember rims; storm lightning pops vividly.
            new Palette
            {
                Label = "Twilight",
                SunPitchDeg = 2.2f, SunYawDeg = -70f, SunLightIntensity = 0.88f, SunLightColor = Hex("#f06646"),
                Zenith = Hex("#090b26"), High = Hex("#281952"), Horizon = Hex("#a34362"), HorizonBand = Hex("#de5b3e"),
                Glow = Hex("#ed6c38"), Ground = Hex("#201838"), SunDisc = Hex("#ffbf78"), SunRing = Hex("#e66238"),
                HorizonBandStrength = 0.72f,
                AmbientSky = Hex("#352c6b"), AmbientHorizon = Hex("#7a4269"), AmbientGround = Hex("#2b213b"),
                AtmoColor = Hex("#58386e"), AtmoSunColor = Hex("#e0654e"), AtmoSunPower = 2.8f,
                CloudSun = Hex("#ff763d"), CloudRim = Hex("#ff3d75"), CloudMid = Hex("#ba418c"),
                CloudSkyTop = Hex("#4c3c82"), CloudSkyBot = Hex("#5c3173"), CloudStormBot = Hex("#302154"),
                CloudCirrus = Hex("#f0608e"), CloudRain = Hex("#3b2a54"),
                LowFogColor = Hex("#694a85"), LowFogSunColor = Hex("#e37356"),
                CloudInside = new Color(0.40f, 0.30f, 0.50f),
                WaterShallow = Hex("#3d638a"), WaterMid = Hex("#162d59"), WaterDeep = Hex("#070d29"),
                WaterSss = Hex("#5f88c2"), WaterFoam = Hex("#c2aed6"),
                SunsetFactor = 0.98f, LowFogDensity = 0.70f,
            },

            // 4. Dawn — champagne-apricot sunrise tops, delicate flamingo-rose midtones, and dreamy orchid-indigo shadows.
            new Palette
            {
                Label = "Dawn",
                SunPitchDeg = 9.0f, SunYawDeg = 64f, SunLightIntensity = 1.24f, SunLightColor = Hex("#ffb487"),
                Zenith = Hex("#1b2463"), High = Hex("#655aa8"), Horizon = Hex("#f5a392"), HorizonBand = Hex("#ffaa78"),
                Glow = Hex("#ffc875"), Ground = Hex("#52578a"), SunDisc = Hex("#fff2c7"), SunRing = Hex("#ffb27d"),
                HorizonBandStrength = 0.68f,
                AmbientSky = Hex("#6567b5"), AmbientHorizon = Hex("#c98a99"), AmbientGround = Hex("#5e5466"),
                AtmoColor = Hex("#b387a8"), AtmoSunColor = Hex("#ffba82"), AtmoSunPower = 2.9f,
                CloudSun = Hex("#ffc985"), CloudRim = Hex("#ff7c8f"), CloudMid = Hex("#eb7db8"),
                CloudSkyTop = Hex("#8376c4"), CloudSkyBot = Hex("#8c5e9e"), CloudStormBot = Hex("#53437d"),
                CloudCirrus = Hex("#ffadbf"), CloudRain = Hex("#5c527a"),
                LowFogColor = Hex("#c29ec4"), LowFogSunColor = Hex("#ffc794"),
                CloudInside = new Color(0.84f, 0.70f, 0.78f),
                WaterShallow = Hex("#66d1c8"), WaterMid = Hex("#1d7596"), WaterDeep = Hex("#0c2857"),
                WaterSss = Hex("#5ee8c5"), WaterFoam = Hex("#ffdfe6"),
                SunsetFactor = 0.92f, LowFogDensity = 0.80f,
            },
        };

        static Preset current = Preset.Day;
        static bool loaded;
        static bool cliOverride;

        public static Preset Current
        {
            get { EnsureLoaded(); return current; }
            set
            {
                EnsureLoaded();
                current = (Preset)(((int)value % Palettes.Length + Palettes.Length) % Palettes.Length);
                if (!cliOverride)
                {
                    PlayerPrefs.SetInt(PrefKey, (int)current);
                    PlayerPrefs.Save();
                }
                ApplyActiveScene();
            }
        }

        public static Palette Active => Palettes[(int)Current];
        public static string CurrentName => Active.Label;
        public static int Count => Palettes.Length;

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            loaded = false;
            cliOverride = false;
            current = Preset.Day;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            EnsureLoaded();
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            Apply(scene);
            EnsureController();
        }

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            current = (Preset)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, (int)Preset.Day), 0, Palettes.Length - 1);

            // Command-line switch (-time sunset) or environment variable (OODA_TIME=sunset) overrides PlayerPrefs for testing & shots.
            string overrideStr = Environment.GetEnvironmentVariable("OODA_TIME");
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-time", StringComparison.OrdinalIgnoreCase))
                    overrideStr = args[i + 1];
            }
            if (!string.IsNullOrEmpty(overrideStr) && TryParsePreset(overrideStr, out var parsed))
            {
                current = parsed;
                cliOverride = true;
            }
        }

        public static bool TryParsePreset(string name, out Preset preset)
        {
            preset = Preset.Day;
            if (string.IsNullOrWhiteSpace(name)) return false;
            switch (name.Trim().ToLowerInvariant())
            {
                case "day": case "noon": case "afternoon": preset = Preset.Day; return true;
                case "golden": case "goldenhour": case "gold": preset = Preset.Golden; return true;
                case "sunset": case "dusk": preset = Preset.Sunset; return true;
                case "twilight": case "bluehour": case "night": preset = Preset.Twilight; return true;
                case "dawn": case "sunrise": case "morning": preset = Preset.Dawn; return true;
                default: return false;
            }
        }

        /// <summary>Cycles to the next time-of-day preset and updates the active scene immediately.</summary>
        public static void StepNext()
        {
            Current = (Preset)(((int)Current + 1) % Palettes.Length);
        }

        /// <summary>Applies the active time-of-day palette to whichever scene is currently open.</summary>
        public static void ApplyActiveScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.IsValid()) Apply(scene);
        }

        /// <summary>Updates the directional sun light, skybox, ambient, aerial perspective, fog, and volumetric cloud uniforms.</summary>
        public static void Apply(Scene scene)
        {
            EnsureLoaded();
            Palette p = Active;
            var w = WeatherSystem.Active;
            float ov = w.Overcast;

            // Blend sky & ambient subtly toward brooding slate-indigo overcast in Squall/Thunderstorm while preserving Sunset/Dawn colour magic.
            Color stormSlateHi = Color.Lerp(Hex("#2b3c58"), Hex("#3c2d52"), p.SunsetFactor);
            Color stormSlateMid = Color.Lerp(Hex("#50647d"), Hex("#63496c"), p.SunsetFactor);
            Color stormSlateLow = Color.Lerp(Hex("#7c91a8"), Hex("#805d78"), p.SunsetFactor);
            Color zenith = Color.Lerp(p.Zenith, stormSlateHi, ov * 0.65f);
            Color high = Color.Lerp(p.High, stormSlateMid, ov * 0.65f);
            Color horizon = Color.Lerp(p.Horizon, stormSlateLow, ov * 0.55f);
            Color atmoCol = Color.Lerp(p.AtmoColor, stormSlateLow, ov * 0.55f);

            // 1. Directional sun light (drives terrain, water specular glints, mountains, and aircraft shading).
            Light sun = FindSun(scene);
            Quaternion sunRot = Quaternion.Euler(p.SunPitchDeg, p.SunYawDeg, 0f);
            if (sun != null)
            {
                sun.transform.rotation = sunRot;
                sun.color = Color.Lerp(p.SunLightColor, Color.Lerp(p.SunLightColor, Hex("#c8d6e8"), 0.45f), ov * 0.6f);
                sun.intensity = p.SunLightIntensity * w.SunIntensityMul;
            }
            Vector3 toSun = -(sunRot * Vector3.forward);
            if (toSun.sqrMagnitude < 0.001f) toSun = new Vector3(0.4f, 0.6f, 0.3f).normalized;
            toSun.Normalize();

            // 2. Skybox dome (ToonSky.shader).
            var sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_Zenith"))
            {
                sky.SetColor("_Zenith", zenith);
                sky.SetColor("_High", high);
                sky.SetColor("_Horizon", horizon);
                if (sky.HasProperty("_HorizonBand")) sky.SetColor("_HorizonBand", Color.Lerp(p.HorizonBand, stormSlateLow, ov * 0.45f));
                if (sky.HasProperty("_HorizonBandAmt")) sky.SetFloat("_HorizonBandAmt", p.HorizonBandStrength * (1f - ov * 0.45f));
                sky.SetColor("_Glow", Color.Lerp(p.Glow, stormSlateLow, ov * 0.55f));
                sky.SetColor("_Ground", Color.Lerp(p.Ground, stormSlateMid, ov * 0.5f));
                sky.SetColor("_Sun", p.SunDisc);
                sky.SetColor("_SunRing", p.SunRing);
            }

            // 3. Trilight ambient, fog, and ToonAtmosphere aerial perspective.
            if (ToonLook.Enabled)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = Color.Lerp(p.AmbientSky, stormSlateMid, ov * 0.55f);
                RenderSettings.ambientEquatorColor = Color.Lerp(p.AmbientHorizon, stormSlateLow, ov * 0.5f);
                RenderSettings.ambientGroundColor = Color.Lerp(p.AmbientGround, p.AmbientGround * 0.78f, ov);
                Shader.SetGlobalVector("_ToonAtmoSunDir", toSun);
                Shader.SetGlobalVector("_ToonAtmoParams", new Vector4(ToonLook.AirDensity * w.AirDensityMul, 1f / ToonLook.AirScaleHeight, ToonLook.AirMost, ToonLook.AirBaseHeight));
                Shader.SetGlobalColor("_ToonAtmoColor", atmoCol);
                Color warm = Color.Lerp(p.AtmoSunColor, stormSlateLow, ov * 0.55f);
                warm.a = p.AtmoSunPower;
                Shader.SetGlobalColor("_ToonAtmoSunColor", warm);
            }
            // (the far sea and hills fade to what the sky's edge really shows, which is its horizon with some of the pale belt over it)
            Color skyEdge = Color.Lerp(horizon, Color.Lerp(p.HorizonBand, stormSlateLow, ov * 0.45f), p.HorizonBandStrength * (1f - ov * 0.45f) * 0.6f);
            if (RenderSettings.fog) RenderSettings.fogColor = skyEdge;
            Shader.SetGlobalColor("_ToonSkyEdge", skyEdge);

            // 4. Global volumetric cloud, rain, cirrus, and low-fog shader palettes (Unity auto-converts SetGlobalColor to Linear).
            Shader.SetGlobalVector("_ToonSunDir", toSun);
            Shader.SetGlobalColor("_CloudSunCol", Color.Lerp(p.CloudSun, Color.Lerp(p.CloudSun, stormSlateLow, 0.35f), ov));
            Shader.SetGlobalColor("_CloudRimCol", p.CloudRim);
            Shader.SetGlobalColor("_CloudMidCol", Color.Lerp(p.CloudMid, stormSlateMid, ov * 0.45f));
            Shader.SetGlobalColor("_CloudSkyTopCol", Color.Lerp(p.CloudSkyTop, stormSlateMid, ov * 0.50f));
            Shader.SetGlobalColor("_CloudSkyBotCol", Color.Lerp(p.CloudSkyBot, stormSlateHi, ov * 0.55f));
            Shader.SetGlobalColor("_CloudStormBotCol", Color.Lerp(p.CloudStormBot, p.CloudStormBot * 0.72f, ov));
            Shader.SetGlobalColor("_CloudCirrusCol", p.CloudCirrus);
            // (by fair weather a far shower is a pale veil, over-bright here because the rain's own shading darkens it by half: at
            // the storm's slate it was a dirty smudge hanging in a blue sky)
            Color showers = Color.Lerp(p.CloudRain, new Color(1.02f, 1.16f, 1.32f), 0.85f * (1f - p.SunsetFactor));
            Shader.SetGlobalColor("_CloudRainCol", Color.Lerp(showers, p.CloudRain * 0.62f, Mathf.Clamp01(ov * 1.7f)));
            Shader.SetGlobalColor("_LowFogCol", Color.Lerp(p.LowFogColor, stormSlateLow, ov * 0.45f));
            Shader.SetGlobalColor("_LowFogSunCol", Color.Lerp(p.LowFogSunColor, stormSlateLow, ov * 0.45f));
            Shader.SetGlobalVector("_CloudTimeParams", new Vector4(p.SunsetFactor, p.LowFogDensity * w.LowFogMul, 1f, 0f));

            // 4b. Global Sea of Thieves water palette & live sky-dome reflection stops for ToonWater.shader.
            Shader.SetGlobalColor("_WaterShallowCol", Color.Lerp(p.WaterShallow, Color.Lerp(p.WaterShallow, stormSlateLow, 0.30f), ov));
            Shader.SetGlobalColor("_WaterMidCol", Color.Lerp(p.WaterMid, Color.Lerp(p.WaterMid, stormSlateHi, 0.35f), ov));
            Shader.SetGlobalColor("_WaterDeepCol", p.WaterDeep);
            Shader.SetGlobalColor("_WaterSssCol", Color.Lerp(p.WaterSss, p.WaterSss * 0.72f, ov));
            Shader.SetGlobalColor("_WaterFoamCol", Color.Lerp(p.WaterFoam, stormSlateLow, ov * 0.20f));
            Shader.SetGlobalColor("_WaterSkyZenith", zenith);
            Shader.SetGlobalColor("_WaterSkyHigh", high);
            Shader.SetGlobalColor("_WaterSkyHorizon", horizon);
            Shader.SetGlobalColor("_WaterSkyHorizonBand", Color.Lerp(p.HorizonBand, stormSlateLow, ov * 0.45f));
            Shader.SetGlobalColor("_WaterSunGlow", Color.Lerp(p.Glow, stormSlateLow, ov * 0.55f));
            Shader.SetGlobalVector("_WaterSkyParams", new Vector4(p.HorizonBandStrength * (1f - ov * 0.45f), p.SunsetFactor, 1f, 0f));
            WeatherSystem.PushWaterAndWindGlobals();

            // 5. Notify CloudScape so in-cloud whiteout and fog restore match the new time of day.
            var cs = CloudScape.Existing;
            if (cs != null) cs.RefreshSkyTime(p.CloudInside, horizon);
        }

        static Light FindSun(Scene scene)
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            Light best = null;
            if (scene.IsValid())
            {
                foreach (var go in scene.GetRootGameObjects())
                    foreach (var l in go.GetComponentsInChildren<Light>())
                        if (l.type == LightType.Directional && (best == null || l.intensity > best.intensity))
                            best = l;
            }
            return best;
        }

        static void EnsureController()
        {
            if (!Application.isPlaying || Controller.Instance != null) return;
            var go = new GameObject("SkyTime Controller") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Controller>();
        }

        /// <summary>Listens for F8 anywhere in play mode to step Time of Day live with a brief toast.</summary>
        sealed class Controller : MonoBehaviour
        {
            public static Controller Instance;
            float toastUntil;
            GUIStyle style;

            void Awake()
            {
                Instance = this;
                useGUILayout = false;
            }

            void OnDestroy()
            {
                if (Instance == this) Instance = null;
            }

            void Update()
            {
                var kb = Keyboard.current;
                if (kb != null && kb.f8Key.wasPressedThisFrame)
                {
                    StepNext();
                    toastUntil = Time.unscaledTime + 2.5f;
                }
            }

            void OnGUI()
            {
                if (Time.unscaledTime > toastUntil) return;
                style ??= new GUIStyle(GUI.skin.box) { fontSize = Mathf.Max(14, Screen.height / 45), alignment = TextAnchor.MiddleCenter };
                string text = $"Time of day: {CurrentName}  (F8)";
                var size = style.CalcSize(new GUIContent(text));
                GUI.Box(new Rect((Screen.width - size.x - 24) * 0.5f, Screen.height * 0.14f, size.x + 24, size.y + 12), text, style);
            }
        }
    }
}
