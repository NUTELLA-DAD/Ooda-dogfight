using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Ooda.Fx
{
    /// <summary>
    /// Dynamic &amp; random island weather system shared across every playable scene.
    /// In its default <see cref="Mode.Random"/> mode, every scene load and every new dogfight rolls a fresh island
    /// weather front (Clear Skies, Fair &amp; Towering, Alpine Mist, Squall Front, or Thunderstorm), a randomized spatial
    /// cloud/storm layout seed, and a live wind direction. Weather coordinates four systems together in real time:
    /// - Volumetric 3D cloud coverage, towering congestus, low stratus decks, and storm anvil count (<see cref="ToonSky"/>).
    /// - Sun intensity, overcast sky dimming, aerial haze density, and alpine valley low fog (<see cref="SkyTime"/>).
    /// - Ocean swell amplitude and storm whitecap chop (<c>_WeatherWaveScale</c>, <c>_WeatherStormChop</c> in ToonWater.shader).
    /// - Lightning strike cadence and rolling spatial thunder (<see cref="StormWeather"/>).
    /// Press F7 anywhere in-game, click Weather in Settings, or pass <c>-weather &lt;mode&gt;</c> / <c>OODA_WEATHER</c>.
    /// </summary>
    public static class WeatherSystem
    {
        public enum Mode
        {
            Random = 0,
            Clear = 1,
            Fair = 2,
            Mist = 3,
            Squall = 4,
            Storm = 5,
        }

        public enum Condition
        {
            Clear = 0,
            Fair = 1,
            Mist = 2,
            Squall = 3,
            Storm = 4,
        }

        public struct Config
        {
            public Condition Kind;
            public string Label;
            // Cloud field composition multipliers (read by ToonSky.RebuildClouds).
            public float CumulusKeep;      // Fraction of cumulus banks spawned (0..1)
            public float StormChance;      // Chance a tall bank becomes a full Cumulonimbus Incus storm anvil
            public int MinStorms;          // Minimum storm anvils guaranteed over the island (0 in Clear)
            public int MaxStorms;          // Cap on simultaneous storm anvils (<= 14)
            public float ValleyMistKeep;   // Fraction of low alpine valley mist banks spawned
            public int ExtraMistBanks;     // Extra drifting valley/coastal stratus blankets spawned in Mist/Storm
            public float CloudScaleMul;    // Scale multiplier on cumulus & storm dimensions
            // Atmospheric & lighting modulation (read by SkyTime.Apply).
            public float SunIntensityMul;  // Direct sun strength multiplier (dimmed under heavy storm fronts)
            public float Overcast;         // 0 = vivid clear sky, 1 = moody slate-grey overcast blend on sky & clouds
            public float AirDensityMul;    // Aerial perspective haze multiplier
            public float LowFogMul;        // Volumetric alpine/coastal low fog density multiplier
            // Ocean & wind dynamics (pushed to _WeatherWaveScale, _WeatherStormChop, _ToonWind).
            public float WaveScale;        // Gerstner ocean swell amplitude multiplier
            public float StormChop;        // Extra chop & lacy breaking whitecap energy (0..1)
            public float WindSpeedMul;     // Cloud & swell drift rate multiplier
            // Thunderstorm lightning cadence multiplier (lower = more frequent strikes).
            public float LightningIntervalMul;
        }

        const string PrefKey = "ooda.gfx.weather";

        // ---- Centralized weather presets (all tuning numbers in one table) ----
        static readonly Config[] Configs =
        {
            // 0. Clear Skies — sparkling cobalt visibility, delicate high cirrus & small scattered cumulus, calm emerald sea.
            new Config
            {
                Kind = Condition.Clear, Label = "Clear Skies",
                CumulusKeep = 0.34f, StormChance = 0.0f, MinStorms = 0, MaxStorms = 0,
                ValleyMistKeep = 0.20f, ExtraMistBanks = 0, CloudScaleMul = 0.78f,
                SunIntensityMul = 1.06f, Overcast = 0.0f, AirDensityMul = 0.74f, LowFogMul = 0.25f,
                WaveScale = 0.65f, StormChop = 0.0f, WindSpeedMul = 0.75f, LightningIntervalMul = 2.0f,
            },
            // 1. Fair & Towering — iconic Furball sky: tall sunlit cumulus cathedrals, a few distant thunderheads, lively rolling swells.
            new Config
            {
                Kind = Condition.Fair, Label = "Fair & Towering",
                CumulusKeep = 0.92f, StormChance = 0.30f, MinStorms = 2, MaxStorms = 4,
                ValleyMistKeep = 0.90f, ExtraMistBanks = 0, CloudScaleMul = 1.00f,
                SunIntensityMul = 1.00f, Overcast = 0.0f, AirDensityMul = 1.00f, LowFogMul = 1.00f,
                WaveScale = 1.00f, StormChop = 0.08f, WindSpeedMul = 1.00f, LightningIntervalMul = 1.15f,
            },
            // 2. Alpine Mist — thick drifting low valley fog & coastal stratus blankets pouring between peaks and harbours.
            new Config
            {
                Kind = Condition.Mist, Label = "Alpine Mist",
                CumulusKeep = 0.72f, StormChance = 0.14f, MinStorms = 1, MaxStorms = 2,
                ValleyMistKeep = 1.00f, ExtraMistBanks = 14, CloudScaleMul = 1.04f,
                SunIntensityMul = 0.86f, Overcast = 0.24f, AirDensityMul = 1.52f, LowFogMul = 2.40f,
                WaveScale = 0.82f, StormChop = 0.05f, WindSpeedMul = 0.68f, LightningIntervalMul = 1.50f,
            },
            // 3. Squall Front — fast-moving dark rain squalls sweeping across the island, choppy whitecapped seas, gusty wind.
            new Config
            {
                Kind = Condition.Squall, Label = "Squall Front",
                CumulusKeep = 1.00f, StormChance = 0.56f, MinStorms = 5, MaxStorms = 7,
                ValleyMistKeep = 0.85f, ExtraMistBanks = 4, CloudScaleMul = 1.12f,
                SunIntensityMul = 0.78f, Overcast = 0.38f, AirDensityMul = 1.15f, LowFogMul = 0.90f,
                WaveScale = 1.40f, StormChop = 0.65f, WindSpeedMul = 1.50f, LightningIntervalMul = 0.78f,
            },
            // 4. Thunderstorm — dramatic brooding supercell anvil thunderheads, heavy rain walls, frequent lightning & heaving seas.
            new Config
            {
                Kind = Condition.Storm, Label = "Thunderstorm",
                CumulusKeep = 1.00f, StormChance = 0.80f, MinStorms = 8, MaxStorms = 11,
                ValleyMistKeep = 0.75f, ExtraMistBanks = 4, CloudScaleMul = 1.18f,
                SunIntensityMul = 0.62f, Overcast = 0.62f, AirDensityMul = 1.22f, LowFogMul = 0.80f,
                WaveScale = 1.75f, StormChop = 1.00f, WindSpeedMul = 1.85f, LightningIntervalMul = 0.52f,
            },
        };

        // Weighted probabilities when Mode.Random picks a live condition over the island.
        static readonly float[] RandomWeights = { 0.16f, 0.30f, 0.18f, 0.20f, 0.16f };

        static Mode selectedMode = Mode.Random;
        static Condition resolved = Condition.Fair;
        static int activeSeed = 1943;
        static Vector3 windDir = new Vector3(0.8f, 0f, 0.6f).normalized;
        static bool loaded;
        static bool cliOverride;
        static bool seedPinned;
        static int rollCounter;

        public static Mode Selected
        {
            get { EnsureLoaded(); return selectedMode; }
            set
            {
                EnsureLoaded();
                selectedMode = (Mode)(((int)value % 6 + 6) % 6);
                if (!cliOverride)
                {
                    PlayerPrefs.SetInt(PrefKey, (int)selectedMode);
                    PlayerPrefs.Save();
                }
                ResolveCondition(rerollSeed: true);
                ApplyActiveScene(rebuildClouds: true);
            }
        }

        public static Condition Resolved { get { EnsureLoaded(); return resolved; } }
        public static Config Active => Configs[(int)Resolved];
        public static int Seed { get { EnsureLoaded(); return activeSeed; } }
        public static Vector3 WindDir { get { EnsureLoaded(); return windDir; } }

        public static string CurrentName
        {
            get
            {
                EnsureLoaded();
                return selectedMode == Mode.Random ? $"Random ({Active.Label})" : Active.Label;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            loaded = false;
            cliOverride = false;
            seedPinned = false;
            selectedMode = Mode.Random;
            resolved = Condition.Fair;
            activeSeed = 1943;
            windDir = new Vector3(0.8f, 0f, 0.6f).normalized;
            rollCounter = 0;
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
            EnsureLoaded();
            // On every fresh gameplay scene load in Random mode, roll fresh island weather & spatial storm layout.
            if (Application.isPlaying && selectedMode == Mode.Random && !seedPinned)
                ResolveCondition(rerollSeed: true);
            PushWaterAndWindGlobals();
            EnsureController();
        }

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            selectedMode = (Mode)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, (int)Mode.Random), 0, 5);

            // Command-line switch (-weather storm) or env var (OODA_WEATHER=storm) overrides PlayerPrefs for tests & shots.
            string overrideStr = Environment.GetEnvironmentVariable("OODA_WEATHER");
            string seedStr = Environment.GetEnvironmentVariable("OODA_WEATHER_SEED");
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-weather", StringComparison.OrdinalIgnoreCase))
                    overrideStr = args[i + 1];
                else if (string.Equals(args[i], "-weatherseed", StringComparison.OrdinalIgnoreCase))
                    seedStr = args[i + 1];
            }

            if (!string.IsNullOrEmpty(seedStr) && int.TryParse(seedStr, out int parsedSeed))
            {
                activeSeed = parsedSeed;
                seedPinned = true;
            }

            if (!string.IsNullOrEmpty(overrideStr) && TryParseMode(overrideStr, out var parsedMode))
            {
                selectedMode = parsedMode;
                cliOverride = true;
            }
            else if (!Application.isPlaying)
            {
                // Keep editor headless shots deterministic (Fair & Towering) unless explicitly overridden via OODA_WEATHER.
                selectedMode = Mode.Fair;
                seedPinned = true;
            }

            ResolveCondition(rerollSeed: !seedPinned);
            PushWaterAndWindGlobals();
        }

        public static bool TryParseMode(string name, out Mode mode)
        {
            mode = Mode.Random;
            if (string.IsNullOrWhiteSpace(name)) return false;
            switch (name.Trim().ToLowerInvariant())
            {
                case "random": case "rand": case "auto": mode = Mode.Random; return true;
                case "clear": case "sunny": case "blue": mode = Mode.Clear; return true;
                case "fair": case "normal": case "towering": case "default": mode = Mode.Fair; return true;
                case "mist": case "fog": case "overcast": case "alpinemist": mode = Mode.Mist; return true;
                case "squall": case "rain": case "showers": mode = Mode.Squall; return true;
                case "storm": case "thunder": case "thunderstorm": case "tempest": mode = Mode.Storm; return true;
                default: return false;
            }
        }

        /// <summary>Sets a deterministic weather condition + seed explicitly (used by editor shot suites).</summary>
        public static void SetForShot(Mode mode, int seed = 1943)
        {
            loaded = true;
            cliOverride = true;
            seedPinned = true;
            selectedMode = mode;
            activeSeed = seed;
            ResolveCondition(rerollSeed: false);
            ApplyActiveScene(rebuildClouds: true);
        }

        /// <summary>Cycles to the next weather mode and immediately rebuilds clouds, lighting, fog, and ocean swells.</summary>
        public static void StepNext()
        {
            Selected = (Mode)(((int)Selected + 1) % 6);
        }

        /// <summary>Called when starting a fresh dogfight/mission: if in Random mode, rolls new island weather &amp; storm positions.</summary>
        public static void RollForNewFight()
        {
            EnsureLoaded();
            if (selectedMode != Mode.Random || seedPinned) return;
            ResolveCondition(rerollSeed: true);
            ApplyActiveScene(rebuildClouds: true);
        }

        static void ResolveCondition(bool rerollSeed)
        {
            if (rerollSeed && !seedPinned)
            {
                rollCounter++;
                activeSeed = unchecked(Environment.TickCount ^ (Guid.NewGuid().GetHashCode() + rollCounter * 7919));
                if (activeSeed == 0) activeSeed = 1943;
            }

            if (selectedMode == Mode.Random)
            {
                float r = Hash01(activeSeed, 11);
                float acc = 0f;
                resolved = Condition.Fair;
                for (int i = 0; i < RandomWeights.Length; i++)
                {
                    acc += RandomWeights[i];
                    if (r <= acc) { resolved = (Condition)i; break; }
                }
            }
            else
            {
                resolved = (Condition)((int)selectedMode - 1);
            }

            // Pick wind direction: default classic NE breeze in deterministic Fair shots, randomized heading in live weather.
            if (seedPinned && activeSeed == 1943)
            {
                windDir = new Vector3(0.8f, 0f, 0.6f).normalized;
            }
            else
            {
                float ang = Hash01(activeSeed, 29) * Mathf.PI * 2f;
                windDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)).normalized;
            }
        }

        /// <summary>Pushes weather ocean swell scale, storm chop, and live wind globals into shaders.</summary>
        public static void PushWaterAndWindGlobals()
        {
            Config cfg = Active;
            Shader.SetGlobalFloat("_WeatherWaveScale", cfg.WaveScale);
            Shader.SetGlobalFloat("_WeatherStormChop", cfg.StormChop);
            Shader.SetGlobalVector("_ToonWind", new Vector4(windDir.x, 0f, windDir.z, cfg.WindSpeedMul));
        }

        /// <summary>Applies the active weather to the currently open scene (rebuilding volumetric clouds when requested).</summary>
        public static void ApplyActiveScene(bool rebuildClouds)
        {
            EnsureLoaded();
            PushWaterAndWindGlobals();
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return;
            if (rebuildClouds) ToonSky.RebuildClouds(scene);
            SkyTime.Apply(scene);
        }

        static void EnsureController()
        {
            if (!Application.isPlaying || Controller.Instance != null) return;
            var go = new GameObject("WeatherSystem Controller") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Controller>();
        }

        static float Hash01(int a, int b)
        {
            uint u = (uint)a * 73856093U ^ ((uint)b * 19349663U + 0x9e3779b9U);
            u ^= u >> 16; u *= 0x7feb352dU; u ^= u >> 15; u *= 0x846ca68bU; u ^= u >> 16;
            return (u & 0xffffffU) / 16777216f;
        }

        /// <summary>Listens for F7 anywhere in Play Mode to step weather live with a brief toast.</summary>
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
                if (kb != null && kb.f7Key.wasPressedThisFrame)
                {
                    StepNext();
                    toastUntil = Time.unscaledTime + 2.8f;
                }
            }

            void OnGUI()
            {
                if (Time.unscaledTime > toastUntil) return;
                style ??= new GUIStyle(GUI.skin.box) { fontSize = Mathf.Max(14, Screen.height / 45), alignment = TextAnchor.MiddleCenter };
                string text = $"Weather: {CurrentName}  (F7)";
                var size = style.CalcSize(new GUIContent(text));
                GUI.Box(new Rect((Screen.width - size.x - 24) * 0.5f, Screen.height * 0.20f, size.x + 24, size.y + 12), text, style);
            }
        }
    }
}
