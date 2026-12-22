using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ooda.Fx
{
    /// <summary>
    /// Drives synchronized thunderstorm lightning for a volumetric cloud volume (Island or Cloud Sea):
    /// - Generates jagged, fractal-branched 3D cloud-to-ground and intra-cloud lightning bolts descending from storm bases
    ///   (rendered through Resources/StormBolt.shader with incandescent blue-white cores and lavender-violet corona halos).
    /// - Syncs each active strike's 3D epicentre and live return-stroke flicker intensity into _StormLightning[16] on the
    ///   paired VolumetricClouds material so the billowing thunderhead core and rain shafts illuminate from within.
    /// </summary>
    public sealed class StormWeather : MonoBehaviour
    {
        public const int MaxStorms = 16;
        public const int BoltQueue = 2997;   // Over VolumetricClouds (2996), under CloudScape Veil (2998) and planning lines (3000).

        // ---- Centralized thunderstorm lightning tuning ----
        const float MinIntervalSec = 2.2f;     // Shortest quiet gap between strikes on a single thunderhead
        const float MaxIntervalSec = 6.2f;     // Longest quiet gap between strikes on a single thunderhead
        const float StrikeDurationSec = 0.42f; // Total multi-stroke flicker duration (leader + main + restrike + afterglow)
        const float MainHalfWidthM = 11f;       // Half-width of main bolt halo ribbon (m; razor core is ~2m inside)
        const float BranchHalfWidthM = 5.5f;    // Half-width of primary forked branches (m)
        const float SubBranchHalfWidthM = 3.2f; // Half-width of delicate secondary sub-forks (m)

        /// <summary>When true (or when OODA_STORM_STRIKE=1), snaps active lightning strikes immediately for deterministic renders.</summary>
        public static bool ForceStrikeForShot;

        struct StormCell
        {
            public Vector3 baseCenter;
            public float rainRadius;
            public float nextStrikeTime;
            public float strikeStartTime;
            public int strikeSeed;
            public Vector3 strikeOffset;   // Local horizontal offset from storm centre
            public bool isCloudToGround;
            public float peakIntensity;
        }

        StormCell[] cells;
        Material cloudMat;
        Material boltMat;
        Mesh boltMesh;
        bool still;

        readonly Vector4[] lightningUniform = new Vector4[MaxStorms];
        readonly List<Vector3> verts = new List<Vector3>(2048);
        readonly List<Vector3> norms = new List<Vector3>(2048);
        readonly List<Vector4> uvs = new List<Vector4>(2048);
        readonly List<int> tris = new List<int>(3072);

        struct PendingThunder { public float playAt; public Vector3 pos; public float level; public float pitch; }
        readonly List<PendingThunder> pendingThunder = new List<PendingThunder>(8);

        static Shader boltShader;

        /// <summary>Attaches a synchronized StormWeather lightning driver to a volumetric cloud volume.</summary>
        public static StormWeather Attach(GameObject host, Material volumetricMat, Vector4[] stormRain, bool still)
        {
            if (host == null || stormRain == null || stormRain.Length == 0) return null;
            var sw = host.AddComponent<StormWeather>();
            sw.Setup(volumetricMat, stormRain, still);
            return sw;
        }

        void Setup(Material volumetricMat, Vector4[] stormRain, bool isStill)
        {
            cloudMat = volumetricMat;
            still = isStill;

            int count = Mathf.Min(MaxStorms, stormRain.Length);
            cells = new StormCell[count];
            float now = Time.unscaledTime;
            float cadence = Mathf.Clamp(WeatherSystem.Active.LightningIntervalMul, 0.35f, 2.5f);
            for (int i = 0; i < count; i++)
            {
                float r01 = Hash01(i * 193 + 17);
                cells[i] = new StormCell
                {
                    baseCenter = new Vector3(stormRain[i].x, stormRain[i].y, stormRain[i].z),
                    rainRadius = stormRain[i].w,
                    // Stagger initial strike schedule across storms so distant thunderheads crackle naturally right away.
                    nextStrikeTime = now + Mathf.Lerp(0.4f, MaxIntervalSec * cadence, r01),
                    strikeStartTime = -100f,
                    strikeSeed = i * 997 + 41,
                    isCloudToGround = true,
                    peakIntensity = 1.0f,
                };
            }

            if (boltShader == null) boltShader = Resources.Load<Shader>("StormBolt");
            if (boltShader != null)
            {
                boltMat = new Material(boltShader)
                {
                    name = "StormBolt (runtime)",
                    renderQueue = BoltQueue,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                boltMesh = new Mesh { name = "StormLightningBolts", hideFlags = HideFlags.HideAndDontSave };
                boltMesh.MarkDynamic();
                boltMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 250000f);

                var boltGo = new GameObject("Storm Lightning Bolts");
                boltGo.transform.SetParent(transform, false);
                boltGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                boltGo.transform.localScale = Vector3.one;
                boltGo.AddComponent<MeshFilter>().sharedMesh = boltMesh;
                var mr = boltGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = boltMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            bool envStrike = string.Equals(Environment.GetEnvironmentVariable("OODA_STORM_STRIKE"), "1", StringComparison.Ordinal);
            if (ForceStrikeForShot || envStrike)
                SnapShowcaseStrikes();
            else
                PushUniforms(0f);
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat("_GlobalLightningCount", 0f);
            if (boltMesh != null) { DestroyImmediate(boltMesh); boltMesh = null; }
            if (boltMat != null) { DestroyImmediate(boltMat); boltMat = null; }
        }

        void OnWillRenderObject()
        {
            if (Application.isPlaying || cells == null || cells.Length == 0) return;
            if (ForceStrikeForShot || string.Equals(Environment.GetEnvironmentVariable("OODA_STORM_STRIKE"), "1", StringComparison.Ordinal))
                SnapShowcaseStrikes();
        }

        /// <summary>Triggers crisp, deterministic active lightning strikes across storms (for headless showcase captures).</summary>
        public void SnapShowcaseStrikes()
        {
            if (cells == null || cells.Length == 0) return;
            float t = Time.unscaledTime;
            for (int i = 0; i < cells.Length; i++)
            {
                ref var c = ref cells[i];
                // Light up ~1/3 of storms so brooding dark rain-only storms and vivid striking lightning storms sit side by side.
                bool active = (i % 3 == 0);
                if (active)
                {
                    float phase = (i % 2 == 0) ? 0.09f : 0.21f; // Peak main stroke or vivid restrike
                    c.strikeStartTime = t - phase;
                    c.nextStrikeTime = t + 3.0f;
                    c.strikeSeed = 701 + i * 131;
                    float ang = Hash01(c.strikeSeed + 3) * Mathf.PI * 2f;
                    float rad = c.rainRadius * Mathf.Lerp(0.08f, 0.34f, Hash01(c.strikeSeed + 7));
                    c.strikeOffset = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                    c.isCloudToGround = true;
                    c.peakIntensity = Mathf.Lerp(0.88f, 1.12f, Hash01(c.strikeSeed + 11));
                }
                else
                {
                    c.strikeStartTime = -100f;
                }
            }
            UpdateStrikes(t, false);
        }

        void Update()
        {
            if (cells == null || cells.Length == 0) return;
            UpdateStrikes(Time.unscaledTime, true);
        }

        void UpdateStrikes(float now, bool advanceSchedule)
        {
            // Trigger any speed-of-sound delayed thunder booms whose sound wave just reached the camera.
            if (Application.isPlaying && pendingThunder.Count > 0)
            {
                for (int k = pendingThunder.Count - 1; k >= 0; k--)
                {
                    if (now >= pendingThunder[k].playAt)
                    {
                        var th = pendingThunder[k];
                        pendingThunder.RemoveAt(k);
                        Ooda.Audio.GameAudio.PlayAt(Ooda.Audio.Sfx.Thunder, th.pos, th.level, th.pitch);
                    }
                }
            }

            Vector3 windDrift = Vector3.zero;
            if (!still)
            {
                Vector4 w = Shader.GetGlobalVector("_ToonWind");
                float driftT = Shader.GetGlobalFloat("_ToonTime") * w.w;
                windDrift = new Vector3(w.x, 0f, w.z) * (driftT * 10f);
            }
            Vector3 liveWind = WeatherSystem.WindDir;
            Vector2 windXZ = liveWind.sqrMagnitude > 1e-4f
                ? new Vector2(liveWind.x, liveWind.z)
                : new Vector2(0.8f, 0.6f);
            float cadence = Mathf.Clamp(WeatherSystem.Active.LightningIntervalMul, 0.35f, 2.5f);

            verts.Clear();
            norms.Clear();
            uvs.Clear();
            tris.Clear();

            for (int i = 0; i < MaxStorms; i++) lightningUniform[i] = Vector4.zero;

            for (int i = 0; i < cells.Length; i++)
            {
                ref var c = ref cells[i];
                if (advanceSchedule && now >= c.nextStrikeTime)
                {
                    c.strikeStartTime = now;
                    c.strikeSeed = unchecked(c.strikeSeed * 1664525 + 1013904223);
                    float rNext = Hash01(c.strikeSeed ^ 0x51a3);
                    c.nextStrikeTime = now + Mathf.Lerp(MinIntervalSec, MaxIntervalSec, rNext) * cadence;

                    float ang = Hash01(c.strikeSeed + 13) * Mathf.PI * 2f;
                    float rad = c.rainRadius * Mathf.Lerp(0.06f, 0.42f, Hash01(c.strikeSeed + 29));
                    c.strikeOffset = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                    c.isCloudToGround = Hash01(c.strikeSeed + 47) < 0.72f;
                    c.peakIntensity = Mathf.Lerp(0.75f, 1.18f, Hash01(c.strikeSeed + 61));

                    // Schedule physically delayed rolling thunder rumble for strikes within 16 km of the player camera.
                    if (Application.isPlaying && pendingThunder.Count < 8)
                    {
                        var cam = Camera.main;
                        if (cam != null)
                        {
                            Vector3 boltPos = c.baseCenter + windDrift + c.strikeOffset;
                            float distM = Vector3.Distance(cam.transform.position, boltPos);
                            if (distM < 16000f)
                            {
                                float delay = Mathf.Clamp(distM / 343f * 0.35f, 0.18f, 3.8f);
                                float lvl = Mathf.Lerp(0.78f, 0.22f, Mathf.Clamp01(distM / 15000f)) * c.peakIntensity;
                                float pitch = Mathf.Lerp(0.76f, 1.12f, Hash01(c.strikeSeed + 107));
                                pendingThunder.Add(new PendingThunder { playAt = now + delay, pos = boltPos, level = lvl, pitch = pitch });
                            }
                        }
                    }
                }

                float age = now - c.strikeStartTime;
                if (age < 0f || age > StrikeDurationSec) continue;

                // Authentic multi-stroke lightning flicker envelope: stepped leader -> bright main return stroke -> brief dip -> restrike -> glowing decay.
                float env = StrokeEnvelope(age / StrikeDurationSec) * c.peakIntensity;
                if (env <= 0.01f) continue;

                Vector3 topWorld = c.baseCenter + windDrift + c.strikeOffset + new Vector3(0f, 360f, 0f);
                // Flash epicentre sits slightly higher inside the storm updraft belly so the whole cauliflower body & anvil throat glow internally!
                Vector3 flashCenter = c.baseCenter + windDrift + c.strikeOffset * 0.65f + new Vector3(0f, c.isCloudToGround ? 650f : 1350f, 0f);
                lightningUniform[i] = new Vector4(flashCenter.x, flashCenter.y, flashCenter.z, env);

                if (boltMesh != null)
                {
                    if (c.isCloudToGround)
                    {
                        float drop = Mathf.Max(topWorld.y, 400f);
                        Vector3 botWorld = new Vector3(
                            topWorld.x + windXZ.x * (drop * 0.11f) + (Hash01(c.strikeSeed + 71) - 0.5f) * 320f,
                            0f,
                            topWorld.z + windXZ.y * (drop * 0.11f) + (Hash01(c.strikeSeed + 83) - 0.5f) * 320f);
                        EmitBoltChannel(topWorld, botWorld, MainHalfWidthM, env, c.strikeSeed, 0, 0f, 1f);
                    }
                    else
                    {
                        // Intra-cloud anvil crawler arcing horizontally/diagonally across the lower thunderhead face.
                        float span = Mathf.Max(c.rainRadius * 0.95f, 950f);
                        float dirAng = Hash01(c.strikeSeed + 97) * Mathf.PI * 2f;
                        Vector3 startP = flashCenter + new Vector3(Mathf.Cos(dirAng) * span * 0.45f, 220f, Mathf.Sin(dirAng) * span * 0.45f);
                        Vector3 endP = flashCenter - new Vector3(Mathf.Cos(dirAng) * span * 0.55f, 380f, Mathf.Sin(dirAng) * span * 0.55f);
                        EmitBoltChannel(startP, endP, MainHalfWidthM * 0.78f, env * 0.85f, c.strikeSeed, 0, 0.12f, 0.95f);
                    }
                }
            }

            PushUniforms(cells.Length);

            if (boltMesh != null)
            {
                boltMesh.Clear();
                if (verts.Count > 0)
                {
                    boltMesh.SetVertices(verts);
                    boltMesh.SetNormals(norms);
                    boltMesh.SetUVs(0, uvs);
                    boltMesh.SetTriangles(tris, 0, false);
                    boltMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 250000f);
                }
            }
        }

        void PushUniforms(float count)
        {
            if (cloudMat != null)
            {
                cloudMat.SetVectorArray("_StormLightning", lightningUniform);
                cloudMat.SetFloat("_LightningCount", count);
            }
            // Share active storm lightning globally so the ocean surface shimmers underneath striking thunderheads.
            Shader.SetGlobalVectorArray("_GlobalStormLightning", lightningUniform);
            Shader.SetGlobalFloat("_GlobalLightningCount", count);
        }

        /// <summary>Multi-stroke lightning return-stroke envelope for normalized age u in [0, 1].</summary>
        static float StrokeEnvelope(float u)
        {
            if (u < 0.08f) return Mathf.Lerp(0.18f, 0.55f, u / 0.08f);                        // Stepped leader
            if (u < 0.24f) return 1.0f;                                                        // Main return stroke
            if (u < 0.36f) return Mathf.Lerp(1.0f, 0.22f, (u - 0.24f) / 0.12f);                // Inter-stroke dark dip
            if (u < 0.52f) return Mathf.Lerp(0.22f, 0.88f, Mathf.Sin(((u - 0.36f) / 0.16f) * Mathf.PI)); // Restrike flash
            return 0.26f * Mathf.Pow(1f - Mathf.Clamp01((u - 0.52f) / 0.48f), 1.8f);           // Glowing ion trail decay
        }

        /// <summary>Builds a jagged 22-segment fractal lightning channel plus tapering primary forks and delicate secondary sub-twigs.</summary>
        void EmitBoltChannel(Vector3 start, Vector3 end, float halfWidth, float intensity, int seed, int depth, float alongStart, float alongEnd)
        {
            int segments = depth == 0 ? 22 : (depth == 1 ? 11 : 6);
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 18f) return;

            Vector3 fwd = delta / len;
            Vector3 upRef = Mathf.Abs(fwd.y) < 0.9f ? Vector3.up : Vector3.right;
            Vector3 right = Vector3.Cross(fwd, upRef).normalized;
            Vector3 perp = Vector3.Cross(right, fwd).normalized;

            Vector3[] pts = new Vector3[segments + 1];
            pts[0] = start;
            pts[segments] = end;

            // Multi-frequency jagged lateral displacement (macro meander + crisp random zigzag kinks) like real ionized lightning channels.
            float macroAmp = len * (depth == 0 ? 0.105f : 0.085f);
            float kinkAmp  = len * (depth == 0 ? 0.044f : 0.056f);
            float phaseA = Hash01(seed + 5) * 6.28f;
            float phaseB = Hash01(seed + 9) * 6.28f;
            float walkX = 0f, walkZ = 0f;
            for (int k = 1; k < segments; k++)
            {
                float t = k / (float)segments;
                float env = Mathf.Sin(t * Mathf.PI);
                float a1 = (Hash01(seed + k * 37 + 1) - 0.5f) * 2f;
                float b1 = (Hash01(seed + k * 37 + 2) - 0.5f) * 2f;
                // Correlated random walk + sharp per-node kink produces crisp electrical angles instead of sine waves.
                walkX = walkX * 0.48f + a1 * 0.88f;
                walkZ = walkZ * 0.48f + b1 * 0.88f;
                float macroX = Mathf.Sin(t * 5.0f + phaseA) * macroAmp * env;
                float macroZ = Mathf.Cos(t * 4.3f + phaseB) * macroAmp * env;
                pts[k] = Vector3.Lerp(start, end, t)
                       + right * (macroX + walkX * kinkAmp * env)
                       + perp  * (macroZ + walkZ * kinkAmp * env);
            }

            AppendPolylineRibbon(pts, halfWidth, intensity, alongStart, alongEnd);

            if (depth >= 2) return;

            int branchCount = depth == 0 ? (4 + (Math.Abs(seed) % 3)) : (1 + (Math.Abs(seed) % 2));
            float nextW = depth == 0 ? BranchHalfWidthM : SubBranchHalfWidthM;
            for (int b = 0; b < branchCount; b++)
            {
                int minNode = depth == 0 ? 3 : 2;
                int spanNodes = Mathf.Max(1, segments - minNode - 3);
                int node = minNode + ((b * 3 + Math.Abs(seed + b * 17)) % spanNodes);
                Vector3 origin = pts[node];
                float branchFrac = depth == 0
                    ? Mathf.Lerp(0.24f, 0.46f, Hash01(seed + b * 89 + 3))
                    : Mathf.Lerp(0.32f, 0.55f, Hash01(seed + b * 89 + 3));
                float bAng = Hash01(seed + b * 89 + 7) * Mathf.PI * 2f;
                Vector3 sideDir = right * Mathf.Cos(bAng) + perp * Mathf.Sin(bAng);
                Vector3 bEnd = origin + (fwd * 0.68f + sideDir * 0.73f).normalized * (len * branchFrac);
                if (bEnd.y < 12f) bEnd.y = 12f;

                float bAlong0 = Mathf.Lerp(alongStart, alongEnd, node / (float)segments);
                float bInt = intensity * (depth == 0 ? Mathf.Lerp(0.46f, 0.72f, Hash01(seed + b * 89 + 11)) : 0.56f);
                EmitBoltChannel(origin, bEnd, nextW, bInt, seed + b * 409 + 99 + depth * 911, depth + 1, bAlong0, 1f);
            }
        }

        void AppendPolylineRibbon(Vector3[] pts, float baseHalfWidth, float intensity, float alongStart, float alongEnd)
        {
            int n = pts.Length;
            int baseIdx = verts.Count;
            for (int k = 0; k < n; k++)
            {
                float t = k / (float)(n - 1);
                Vector3 segDir;
                if (k == 0) segDir = (pts[1] - pts[0]).normalized;
                else if (k == n - 1) segDir = (pts[n - 1] - pts[n - 2]).normalized;
                else segDir = (pts[k + 1] - pts[k - 1]).normalized;

                // Slight taper toward branch tip / ground strike point.
                float hw = baseHalfWidth * Mathf.Lerp(1.05f, 0.68f, t);
                float br = intensity * Mathf.Lerp(1.0f, 0.72f, t * t);
                float along = Mathf.Lerp(alongStart, alongEnd, t);

                verts.Add(pts[k]); norms.Add(segDir); uvs.Add(new Vector4(-1f, hw, br, along));
                verts.Add(pts[k]); norms.Add(segDir); uvs.Add(new Vector4( 1f, hw, br, along));
            }
            for (int k = 0; k < n - 1; k++)
            {
                int i0 = baseIdx + k * 2;
                tris.Add(i0);     tris.Add(i0 + 1); tris.Add(i0 + 2);
                tris.Add(i0 + 1); tris.Add(i0 + 3); tris.Add(i0 + 2);
            }
        }

        static float Hash01(int x)
        {
            uint u = (uint)x;
            u ^= u >> 16; u *= 0x7feb352dU; u ^= u >> 15; u *= 0x846ca68bU; u ^= u >> 16;
            return (u & 0xffffffU) / 16777216f;
        }
    }
}
