using System.Collections.Generic;
using Ooda.Turn.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ooda.Fx
{
    /// <summary>
    /// Draws the Cloud Sea arena (Turn/Core/Skyscape.cs) as real-time 3D volumetric raymarched clouds through
    /// <see cref="CloudVolume"/> (Resources/CloudNoise.compute + Resources/VolumetricClouds.shader): every tower,
    /// cumulus heap, anvil thunderhead (with rain shafts), and the exact rolling Cloud Sea floor deck is baked once
    /// into a 3D weather volume with _Still enabled so the rendered clouds stay locked to Skyscape.Density.
    ///
    /// Flying in: Skyscape.Density at the camera turns the fog down to a few hundred metres and the sky and the fog to the
    /// cloud's own white, eased in and out over a fraction of a second, so punching through a tower whites the screen out
    /// and your foe vanishes into it, then the sky snaps back as you come out the other side. Shown only while the fight is
    /// over the cloud sea (Show): everywhere else the scene's fog and sky are left as they were.
    /// </summary>
    public class CloudScape : MonoBehaviour
    {
        public const float ChunkM = 3000f;
        /// <summary>How far you see, deep in cloud (m): the fog's far end there, the fog starting at 80% of it, so your own
        /// plane (the chase camera sits 160 to 180 m behind it) shows through the white while anything past the veil is gone.</summary>
        public const float WhiteoutM = 250f;
        /// <summary>How fast the white comes and goes (1/s).</summary>
        public const float EaseRate = 7f;
        /// <summary>The colour of the inside of a cloud: between the cumulus' lit and shade tones (ToonSky).</summary>
        /// <summary>How much of the screen's height a puff may fill before it thins away (ToonCloud's _NearFill; 0.6 on the
        /// island's clouds): generous so foreground towers loom close up without checkerboard dithering.</summary>
        public const float NearFill = 1.85f;
        /// <summary>How far out the veil is drawn (m): past it, deep in cloud, nothing shows.</summary>
        public const float VeilM = 260f;
        const int VeilQueue = 2998;   // Over VolumetricClouds (2996), behind Turn planning lines (3000).
        public static readonly Color Inside = new Color(0.90f, 0.91f, 0.96f);
        Color insideColor = Inside;

        static CloudScape made;
        Material mat;
        GameObject volumeGo;
        // the veil: a sphere of the cloud's white round the camera, VeilM out, drawn over everything past it (the sky, the
        // sea, far planes, the far clouds) and nothing nearer (your own plane), thicker the deeper in you are
        GameObject veil;
        Material veilMat;
        Camera viewer;
        float FogAmount = 0.85f;
        bool shown;

        // the scene's own fog and sky, kept while the white is on so they can be put back exactly
        float inCloud;
        bool kept;
        float keepStart, keepEnd;
        Color keepFog;
        FogMode keepMode;
        bool keepFogOn;
        Material keepSky, whiteSky;
        static readonly string[] SkyColours = { "_Zenith", "_High", "_Horizon", "_HorizonBand", "_Glow", "_Ground", "_Sun", "_SunRing" };

        /// <summary>The cloud sea in this scene, if it has been made.</summary>
        public static CloudScape Existing => made != null ? made : (made = FindFirstObjectByType<CloudScape>());

        /// <summary>The cloud sea in this scene, made if it isn't there yet (hidden until Show).</summary>
        public static CloudScape Ensure()
        {
            if (Existing != null) return made;
            var go = new GameObject("Cloud Sea");
            made = go.AddComponent<CloudScape>();
            made.Build(Skyscape.Sky);
            made.SetVisible(false);
            return made;
        }

        /// <summary>Show the clouds (and let them white the screen out) while a fight is over the cloud sea, or hide them.
        /// cam is the camera whose place decides the white (the main camera if null).</summary>
        public void Show(bool on, Camera cam)
        {
            viewer = cam;
            if (on == shown) return;
            shown = on;
            SetVisible(on);
            ToonSky.SetIslandCloudsVisible(!on);
            if (!on) { inCloud = 0f; Restore(); }
        }

        void SetVisible(bool on)
        {
            if (volumeGo != null) volumeGo.SetActive(on);
            if (!on && veil != null) veil.SetActive(false);
        }

        void OnDisable() => Restore();

        void OnDestroy()
        {
            Restore();
            ToonSky.SetIslandCloudsVisible(true);
            if (made == this) made = null;
            if (whiteSky != null) DestroyImmediate(whiteSky);
            if (veilMat != null) DestroyImmediate(veilMat);
        }

        // ---------- building ----------

        void Build(Skyscape s)
        {
            var forms = new List<CloudVolume.CloudForm>(s.towers + s.heaps + 8);
            var rain = new List<Vector4>(16);
            Vector3 windDir = ToonSky.Wind.normalized;

            for (int b = 0; b < s.banks.Length; b++)
            {
                var bk = s.banks[b];
                if (bk.kind == Skyscape.Cirrus) continue;
                // The rolling cloud deck is baked directly via exact Skyscape noise inside BakeField (hasDeck = true).
                bool isDeck = bk.baseY < Skyscape.DeckTopM - 300f && bk.topY <= Skyscape.DeckTopM + 1f;
                if (isDeck) continue;

                // Estimate horizontal scale R from the bank's non-anvil core puffs so the 3D volume matches Skyscape.Density.
                float maxDist = 250f;
                for (int k = bk.first; k < bk.first + bk.count; k++)
                {
                    var p = s.puffs[k];
                    if (p.kind == Skyscape.Rain) continue;
                    if (bk.kind == Skyscape.Storm && p.stretch > 1.45f) continue;
                    float dx = p.x - bk.x, dz = p.z - bk.z;
                    float edge = Mathf.Sqrt(dx * dx + dz * dz) + p.r * p.stretch * 0.65f;
                    if (edge > maxDist) maxDist = edge;
                }

                float height = Mathf.Max(320f, bk.topY - bk.baseY);
                float seed01 = R01(b, 7);

                if (bk.kind == Skyscape.Storm)
                {
                    // Monumental Cumulonimbus Incus anvil thunderhead aligned to Skyscape's storm bank.
                    float stormR = Mathf.Clamp(maxDist * 0.62f, 780f, 1140f);
                    forms.Add(new CloudVolume.CloudForm
                    {
                        posR = new Vector4(bk.x, bk.baseY, bk.z, stormR),
                        shape = new Vector4(height, CloudVolume.KindStormAnvil, seed01, 1.0f),
                        wind = new Vector4(windDir.x, 0f, windDir.z, 1.04f),
                    });
                    if (rain.Count < 16) rain.Add(new Vector4(bk.x, bk.baseY, bk.z, stormR * 1.45f));
                }
                else if (height > 1100f)
                {
                    // Broad pyramidal towering cumulus congestus cathedral with varied natural mountain aspect ratios.
                    float towerR = Mathf.Clamp(maxDist * 0.66f, 520f, 1240f);
                    float widthScale = Mathf.Lerp(1.12f, 1.48f, R01(b, 13));
                    forms.Add(new CloudVolume.CloudForm
                    {
                        posR = new Vector4(bk.x, bk.baseY, bk.z, towerR),
                        shape = new Vector4(height, CloudVolume.KindCongestus, seed01, widthScale),
                        wind = new Vector4(windDir.x, 0f, windDir.z, 1.0f),
                    });
                }
                else
                {
                    // Airy fair-weather cumulus humilis / mediocris bank drifting softly at its Skyscape altitude layer.
                    float heapR = Mathf.Clamp(maxDist * 0.72f, 280f, 760f);
                    forms.Add(new CloudVolume.CloudForm
                    {
                        posR = new Vector4(bk.x, bk.baseY, bk.z, heapR),
                        shape = new Vector4(height, CloudVolume.KindCumulus, seed01, Mathf.Lerp(1.15f, 1.42f, R01(b, 17))),
                        wind = new Vector4(windDir.x, 0f, windDir.z, 0.86f),
                    });
                }
            }

            Vector3 boxMin = new Vector3(Skyscape.CentreX - 15500f, 250f, Skyscape.CentreZ - 15500f);
            Vector3 boxSize = new Vector3(31000f, 7250f, 31000f);
            var field = CloudVolume.BakeField(
                "CloudSeaField",
                forms.ToArray(),
                boxMin,
                boxSize,
                true,
                Skyscape.DeckBaseM,
                Skyscape.DeckTopM,
                new Vector2(Skyscape.CentreX, Skyscape.CentreZ),
                Skyscape.RadiusM,
                1944);
            volumeGo = CloudVolume.CreateRenderer("Cloud Sea Volumetric", transform, field, boxMin, boxSize, rain.ToArray(), true, false, out mat);
            if (mat != null) FogAmount = mat.HasProperty("_FogAmount") ? mat.GetFloat("_FogAmount") : 0.85f;
            Debug.Log($"OODA: volumetric cloud sea: {forms.Count} 3D banks ({s.towers} towers, {s.storms} anvil storms; {s.heaps} heaps) + rolling deck.");
        }

        static uint Hash(uint x) { x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16; return x; }
        static float R01(int a, int b) => (Hash((uint)a * 73856093U ^ Hash((uint)b * 19349663U + 0x9e3779b9U)) & 0xffffff) / 16777216f;

        // ---------- in the cloud ----------

        void LateUpdate() => Follow(false);

        /// <summary>Straight to the white the camera is in now, without easing (for still pictures).</summary>
        public void Settle() => Follow(true);

        void Follow(bool snap)
        {
            if (!shown) return;
            var cam = viewer != null && viewer.isActiveAndEnabled ? viewer : Camera.main;
            float target = 0f;
            if (cam != null)
            {
                var p = cam.transform.position;
                target = Skyscape.Sky.Density(p.x, p.y, p.z);
            }
            // (real time: the battle stops its clock while you plan, and the view still moves)
            inCloud = snap ? target : inCloud + (target - inCloud) * (1f - Mathf.Exp(-EaseRate * Time.unscaledDeltaTime));
            if (inCloud < 0.002f && target <= 0f) { inCloud = 0f; Restore(); return; }
            Apply(inCloud);
            Veil(cam, inCloud);
        }

        void Keep()
        {
            if (kept) return;
            kept = true;
            keepFogOn = RenderSettings.fog; keepMode = RenderSettings.fogMode;
            keepStart = RenderSettings.fogStartDistance; keepEnd = RenderSettings.fogEndDistance; keepFog = RenderSettings.fogColor;
            // (the white goes on a copy of the sky, so the scene's own sky material, maybe an asset, is never touched)
            keepSky = RenderSettings.skybox;
            if (keepSky != null)
            {
                if (whiteSky == null || whiteSky.shader != keepSky.shader) { if (whiteSky != null) DestroyImmediate(whiteSky); whiteSky = new Material(keepSky) { name = "Sky (in cloud)" }; }
                else whiteSky.CopyPropertiesFromMaterial(keepSky);
                RenderSettings.skybox = whiteSky;
            }
        }

        /// <summary>Updates the in-cloud interior tint and saved horizon fog when the player switches time of day (F8).</summary>
        public void RefreshSkyTime(Color cloudInside, Color horizonFog)
        {
            insideColor = cloudInside;
            if (kept)
            {
                keepFog = horizonFog;
                if (keepSky != null)
                {
                    var p = SkyTime.Active;
                    if (keepSky.HasProperty("_Zenith")) keepSky.SetColor("_Zenith", p.Zenith);
                    if (keepSky.HasProperty("_High")) keepSky.SetColor("_High", p.High);
                    if (keepSky.HasProperty("_Horizon")) keepSky.SetColor("_Horizon", p.Horizon);
                    if (keepSky.HasProperty("_HorizonBand")) keepSky.SetColor("_HorizonBand", p.HorizonBand);
                    if (keepSky.HasProperty("_HorizonBandAmt")) keepSky.SetFloat("_HorizonBandAmt", p.HorizonBandStrength);
                    if (keepSky.HasProperty("_Glow")) keepSky.SetColor("_Glow", p.Glow);
                    if (keepSky.HasProperty("_Ground")) keepSky.SetColor("_Ground", p.Ground);
                    if (keepSky.HasProperty("_Sun")) keepSky.SetColor("_Sun", p.SunDisc);
                    if (keepSky.HasProperty("_SunRing")) keepSky.SetColor("_SunRing", p.SunRing);
                }
                if (inCloud > 0.002f) Apply(inCloud);
            }
        }

        /// <summary>The white, k deep (0 clear, 1 deep in): the fog closes in (its far end from the scene's own down to
        /// WhiteoutM, evenly on a log scale, so it tightens fast as you go in) and takes the cloud's colour, and the sky
        /// whites over too (it isn't fogged).</summary>
        void Apply(float k)
        {
            Keep();
            insideColor = SkyTime.Active.CloudInside;
            bool linear = keepFogOn && keepMode == FogMode.Linear;
            float end0 = linear ? keepEnd : 24000f, start0 = linear ? keepStart : 2000f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            float kk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.8f));   // (all the way in by 0.8: well inside, it is white)
            RenderSettings.fogEndDistance = end0 * Mathf.Pow(WhiteoutM / end0, kk);
            // (inside a cloud the volumetric fog blends smoothly into whiteout)
            if (mat != null) mat.SetFloat("_FogAmount", Mathf.Lerp(FogAmount, 1f, kk));
            RenderSettings.fogStartDistance = Mathf.Min(Mathf.Lerp(start0, RenderSettings.fogEndDistance * 0.8f, kk), RenderSettings.fogEndDistance * 0.8f);
            RenderSettings.fogColor = Color.Lerp(keepFog, insideColor, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.6f)));
            if (whiteSky != null && keepSky != null)
            {
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.3f));
                foreach (var name in SkyColours)
                    if (keepSky.HasProperty(name)) whiteSky.SetColor(name, Color.Lerp(keepSky.GetColor(name), insideColor, w));
            }
        }

        /// <summary>The veil round the camera, k deep: none at the edge of a cloud, solid white past VeilM well inside.</summary>
        void Veil(Camera cam, float k)
        {
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.8f, k));
            if (cam == null || a <= 0.001f) { if (veil != null) veil.SetActive(false); SeaUnderVeil(false); return; }
            if (veil == null)
            {
                veil = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                veil.name = "Cloud veil";
                DestroyImmediate(veil.GetComponent<Collider>());
                veil.transform.SetParent(transform, false);
                var sh = Shader.Find("Sprites/Default");
                veilMat = new Material(sh) { name = "Cloud veil", renderQueue = VeilQueue };   // (after the water and clouds, before the lines, smoke and tracers)
                var r = veil.GetComponent<MeshRenderer>();
                r.sharedMaterial = veilMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            veil.SetActive(true);
            SeaUnderVeil(true);
            veil.transform.position = cam.transform.position;
            veil.transform.localScale = Vector3.one * (2f * VeilM);   // (the sphere primitive is 1 across)
            veilMat.color = new Color(insideColor.r, insideColor.g, insideColor.b, a);
        }

        // Keep the sea at or below CloudVolume.SeaQueueCap (2990) so volumetric clouds (2996) and veil (2998) draw over it.
        void SeaUnderVeil(bool on)
        {
            CloudVolume.EnsureSeaOrder();
        }

        void Restore()
        {
            if (veil != null) veil.SetActive(false);
            SeaUnderVeil(false);
            if (mat != null) mat.SetFloat("_FogAmount", FogAmount);
            if (!kept) return;
            kept = false;
            RenderSettings.fog = keepFogOn; RenderSettings.fogMode = keepMode;
            RenderSettings.fogStartDistance = keepStart; RenderSettings.fogEndDistance = keepEnd; RenderSettings.fogColor = keepFog;
            if (RenderSettings.skybox == whiteSky) RenderSettings.skybox = keepSky;
            keepSky = null;
        }
    }
}
