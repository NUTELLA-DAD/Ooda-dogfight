// Sea of Thieves-inspired ocean, lake, and river water shader (Ooda/ToonWater).
// Paired with Scripts/Fx/SeaSurface.cs (concentric radial LOD ocean mesh + world bathymetry shoaling map +
// mipmapped 512x512 GPU cellular foam lace, Voronoi seabed caustics, and isotropic liquid wave normals from
// Resources/WaterNoise.compute) and SkyTime.cs (live Day / Golden Hour / Sunset / Twilight / Dawn water & sky palettes).
// Features:
// - 6-component sculptural trochoidal Gerstner ocean swells (real 3D geometry displacement + analytical crest normals)
//   with wide directional spread and bathymetry shoaling near beaches, Harbour Bay, Skyline City's river, and lakes.
// - True URP underwater refraction (_CameraOpaqueTexture) with foreground edge-bleed guard, Beer-Lambert depth absorption,
//   and world-projected shimmering Voronoi seabed caustics.
// - Smooth sculptural backlit emerald-turquoise / sunset-coral wave crest subsurface scattering over deep velvet troughs.
// - Irrationally rotated multi-scale isotropic liquid normals (zero grid/waffle pattern, zero zebra banding).
// - Patchy gust-modulated cellular sea-foam whitecaps, multi-wave rolling coastal surf, carrier/pier hull contact foam,
//   delicate alpine lake laps, and seamless dual-phase flow-advected river rapids (zero quad chevron seams).
// - Live SkyTime analytical sky-dome Schlick Fresnel reflection, anti-aliased dual-lobe GGX sun glitter path, and
//   synchronized storm lightning reflections shimmering underneath striking thunderheads.
Shader "Ooda/ToonWater"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.22, 0.89, 0.81, 1)
        _Mid ("Middle", Color) = (0.04, 0.47, 0.59, 1)
        _Deep ("Deep", Color) = (0.015, 0.15, 0.32, 1)
        _DeepDepth ("Deep from, m", Float) = 32
        _ShallowAlpha ("Clearness of the shallows", Range(0, 1)) = 0.25
        _Foam ("Foam", Color) = (0.97, 0.99, 1.0, 1)
        _FoamWidth ("Shore foam width, m of depth", Float) = 2.0
        _Ripple ("Ripple size, m", Float) = 18
        _FlowSpeed ("Flow speed, m/s at speed 1", Float) = 2.8
        [Toggle] _FlowOn ("Flows (off for the sea, whose mesh's UVs are not a flow)", Float) = 1
        _Streak ("Streak strength", Range(0, 1)) = 0.65
        _GlintStrength ("Sun glint", Range(0, 3)) = 1.35
        _ShadeColor ("Shade tint", Color) = (0.42, 0.52, 0.76, 1)
        _SeaRadial ("Use camera-anchored concentric ocean LOD mesh (set at runtime)", Float) = 0
        _WaveScale ("3D ocean wave height multiplier", Range(0, 2)) = 1.0

        // (so code that sets a Lit material's colour or texture finds somewhere to put it)
        [HideInInspector] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _BaseMap ("Base Map", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "LandNoise.hlsl"
            #include "ToonAtmosphere.hlsl"
            #include "ToonCloudShadow.hlsl"   // (also declares _ToonTime and _ToonWind)

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Shallow, _Mid, _Deep, _Foam, _ShadeColor, _BaseColor;
                float _DeepDepth, _ShallowAlpha, _FoamWidth, _Ripple, _FlowSpeed, _Streak, _GlintStrength, _FlowOn;
                float _SeaRadial, _WaveScale;
            CBUFFER_END

            // Global textures & parameters pushed by SeaSurface.cs, SkyTime.cs, ToonSky.cs, and StormWeather.cs.
            TEXTURE2D(_WaterFoamTex);   SAMPLER(sampler_WaterFoamTex);
            TEXTURE2D(_WaterNormalTex); SAMPLER(sampler_WaterNormalTex);
            TEXTURE2D(_WaterShoreTex);  SAMPLER(sampler_WaterShoreTex);

            float4 _WaterShoreBounds; // xy = minXZ, zw = 1 / sizeXZ
            float _WaterTexturesReady;
            float _WaterOpaqueOn;
            float4 _ToonSunDir;

            half4 _WaterShallowCol, _WaterMidCol, _WaterDeepCol, _WaterSssCol, _WaterFoamCol;
            half4 _WaterSkyZenith, _WaterSkyHigh, _WaterSkyHorizon, _WaterSkyHorizonBand, _WaterSunGlow;
            float4 _WaterSkyParams; // x = horizonBandAmt, y = sunsetFactor, z = initialized (1)

            float _GlobalLightningCount;
            float4 _GlobalStormLightning[16];
            float _WeatherWaveScale; // Live storm wave height multiplier set by WeatherSystem.cs (default 1.0 when <= 0.01)
            float _WeatherStormChop; // Extra whitecap & chop energy in squalls / thunderstorms (0..1)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 flow       : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 flow       : TEXCOORD1;
                float  eye        : TEXCOORD2;
                half   fog        : TEXCOORD3;
                float4 waveData   : TEXCOORD4; // x = waveHeightNorm (-1..1), y = crestSharpness (0..1), z = openOceanMask (0..1), w = shoreDepth01 (0..1)
            };

            // ---------- World bathymetry / wave shoaling lookup ----------

            // Returns float2(shoreDepth01, openWaveMask): 0 = land/beach, 1 = deep open sea (>= 26 m).
            float2 SampleShoreMask(float2 xz)
            {
                if (_WaterShoreBounds.z <= 1e-8) return float2(1.0, 1.0);
                float2 uv = (xz - _WaterShoreBounds.xy) * _WaterShoreBounds.zw;
                if (uv.x <= 0.002 || uv.x >= 0.998 || uv.y <= 0.002 || uv.y >= 0.998)
                    return float2(1.0, 1.0);
                return SAMPLE_TEXTURE2D_LOD(_WaterShoreTex, sampler_WaterShoreTex, uv, 0).rg;
            }

            // ---------- 6-component sculptural Sea of Thieves trochoidal Gerstner swells ----------

            struct WaveResult
            {
                float3 disp;        // World-space Gerstner displacement (x, y, z)
                float3 normal;      // Analytical smooth wave surface normal
                float  crestNorm;   // Normalized elevation (-1..+1)
                float  crestSharp;  // Wave steepness / Jacobian crest folding (0..1)
            };

            void AccumGerstner(
                float2 xz, float t, float2 dir, float wavelength, float amp, float qHoriz, float speedMul, float scale,
                inout float3 disp, inout float2 slopeXZ, inout float foldSum)
            {
                float a = amp * scale;
                if (a < 0.001) return;
                float k = 6.2831853 / wavelength;
                float spd = sqrt(9.81 * k) * speedMul;
                float ph = k * dot(dir, xz) - spd * t;
                float s, c;
                sincos(ph, s, c);

                float horiz = a * qHoriz;
                disp.x += dir.x * horiz * c;
                disp.z += dir.y * horiz * c;
                disp.y += a * s;

                float ka = k * a;
                slopeXZ += dir * (ka * c);
                foldSum += max(0.0, s) * (k * horiz);
            }

            WaveResult EvalOceanSwell(float2 xz, float t, float ampScale)
            {
                WaveResult r;
                r.disp = 0;
                float2 slopeXZ = 0;
                float foldSum = 0;

                // Six wide-spread sculptural Sea of Thieves swells (~3.2 m rolling hills in open deep water) with
                // broad directional diversity so wave crests form organic domes & valleys rather than parallel stripes.
                AccumGerstner(xz, t, float2( 0.866,  0.500), 168.0, 1.12, 2.35, 0.88, ampScale, r.disp, slopeXZ, foldSum);
                AccumGerstner(xz, t, float2( 0.423,  0.906), 112.0, 0.76, 2.25, 0.92, ampScale, r.disp, slopeXZ, foldSum);
                AccumGerstner(xz, t, float2( 0.966, -0.259),  73.0, 0.50, 2.15, 0.98, ampScale, r.disp, slopeXZ, foldSum);
                AccumGerstner(xz, t, float2(-0.174,  0.985),  47.0, 0.32, 2.00, 1.04, ampScale, r.disp, slopeXZ, foldSum);
                AccumGerstner(xz, t, float2( 0.707,  0.707),  29.0, 0.17, 1.85, 1.10, ampScale, r.disp, slopeXZ, foldSum);
                AccumGerstner(xz, t, float2( 0.985,  0.174),  17.5, 0.09, 1.65, 1.15, ampScale, r.disp, slopeXZ, foldSum);

                r.normal = normalize(float3(-slopeXZ.x, 1.0, -slopeXZ.y));
                float denom = max(2.15 * max(ampScale, 0.15), 0.42);
                r.crestNorm = clamp(r.disp.y / denom, -1.0, 1.0);
                r.crestSharp = saturate((foldSum - 0.14) * 1.85);
                return r;
            }

            // ---------- Vertex Shader ----------

            Varyings vert(Attributes a)
            {
                Varyings o;
                float t = _ToonTime > 0.001 ? _ToonTime : _Time.y;
                float3 wp;
                float4 wData = float4(0, 0, 0, 1);

                if (_SeaRadial > 0.5)
                {
                    float camH = abs(_WorldSpaceCameraPos.y);
                    float radScale = clamp(camH / 85.0, 1.0, 22.0);
                    float snap = max(4.0, radScale * 4.0);
                    float2 camXZ = floor(_WorldSpaceCameraPos.xz / snap) * snap;

                    float3 baseWS = float3(camXZ.x + a.positionOS.x * radScale, 0.0, camXZ.y + a.positionOS.z * radScale);
                    float2 shore = SampleShoreMask(baseWS.xz);
                    float shoreDepth01 = shore.x;
                    float openMask = shore.y;

                    float distCam = length(baseWS.xz - _WorldSpaceCameraPos.xz);
                    float geomFade = 1.0 - smoothstep(2800.0 * radScale, 15000.0 * radScale, distCam);

                    // Gently shoal deep ocean swells approaching beaches/harbours and flatten cleanly at dry shore.
                    float wScale = (_WeatherWaveScale > 0.01 ? _WeatherWaveScale : 1.0) * _WaveScale;
                    float ampScale = smoothstep(0.02, 0.24, shoreDepth01) * lerp(0.14, 1.0, smoothstep(0.04, 0.72, openMask)) * geomFade * wScale;
                    WaveResult w = EvalOceanSwell(baseWS.xz, t, ampScale);

                    wp = baseWS + w.disp;
                    wData = float4(w.crestNorm, w.crestSharp, openMask, shoreDepth01);
                }
                else
                {
                    wp = TransformObjectToWorld(a.positionOS.xyz);
                    wData = float4(0.0, 0.0, 0.0, 0.0);
                }

                o.positionWS = wp;
                o.positionCS = TransformWorldToHClip(wp);
                o.eye = -TransformWorldToView(wp).z;
                o.flow = a.flow * _FlowOn;
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.waveData = wData;
                return o;
            }

            // ---------- Fragment helpers: Sky reflection, GGX specular, rotated normal unpacking ----------

            float2 Rot2D(float2 p, float c, float s)
            {
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            // Rotated tangent-space normal unpacking so multi-scale layers can spin at irrational angles with zero grid alignment.
            float3 UnpackRotatedNormal(float2 rg, float strength, float c, float s)
            {
                float2 xy = (rg * 2.0 - 1.0) * strength;
                // Rotate normal back from layer UV space into world XZ space.
                float2 wxy = float2(xy.x * c + xy.y * s, -xy.x * s + xy.y * c);
                return normalize(float3(wxy.x, 1.0, wxy.y));
            }

            float3 BlendRNM(float3 n1, float3 n2)
            {
                return normalize(float3(n1.xz + n2.xz, n1.y * n2.y)).xzy;
            }

            half3 EvalAnalyticalSkyReflection(float3 R, float3 sunDir, half3 zenith, half3 highCol, half3 horizon, half3 horizonBand, half3 sunGlow, float bandAmt)
            {
                // Silky continuous sky reflection gradient (avoids harsh zebra flipping on ripples at Sunset/Twilight).
                float y = saturate(R.y);
                half3 sky = lerp(horizon, highCol, smoothstep(0.0, 0.36, y));
                sky = lerp(sky, zenith, smoothstep(0.28, 0.88, y));

                if (bandAmt > 0.01)
                {
                    float belt = exp(-y * 5.2);
                    sky = lerp(sky, horizonBand, saturate(belt * bandAmt * 0.92));
                }

                float cosS = saturate(dot(R, sunDir));
                float sunHalo = pow(cosS, 4.5) * 0.38 + pow(cosS, 24.0) * 0.48;
                sky += sunGlow * (sunHalo * (0.50 + 0.50 * exp(-y * 3.5)));
                return sky;
            }

            float GGXSpecular(float NdotH, float roughness)
            {
                float a = roughness * roughness;
                float a2 = a * a;
                float d = (NdotH * NdotH) * (a2 - 1.0) + 1.0;
                return a2 / max(3.14159265 * d * d, 1e-5);
            }

            float FallbackRipples(float2 p, float t)
            {
                return LandNoise(p + float2(t * 0.11, t * 0.07)) + LandNoise(p * 1.9 - float2(t * 0.09, -t * 0.13)) * 0.5;
            }

            // ---------- Main Fragment Shader ----------

            half4 _ToonSkyEdge;     // the sky where it meets the sea (Scripts/Fx/SkyTime.cs)

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float t = _ToonTime > 0.001 ? _ToonTime : _Time.y;
                float3 camPos = GetCameraPositionWS();
                float3 toCam = camPos - p;
                float viewDist = max(length(toCam), 0.1);
                float3 V = toCam / viewDist;
                float3 rayDir = -V;
                float3 camFwd = -UNITY_MATRIX_V[2].xyz;
                float viewCos = max(dot(rayDir, camFwd), 1e-3);

                bool isSea = _FlowOn < 0.5;
                float pxm = max(length(ddx(p.xz)), length(ddy(p.xz)));

                // ---- 1. True scene depth behind the water surface ----
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(suv);
                bool isSkyBehind =
                #if UNITY_REVERSED_Z
                    (rawDepth <= 1e-6);
                #else
                    (rawDepth >= 1.0 - 1e-6);
                #endif
                float groundEye = isSkyBehind ? 20000.0 : LinearEyeDepth(rawDepth, _ZBufferParams);
                float eyeDiff = max(groundEye - i.eye, 0.0);
                float depth = isSkyBehind ? 180.0 : eyeDiff * max(abs(V.y), 0.10);

                // ---- 2. Resolve live SkyTime water & sky palettes ----
                bool hasSkyTime = (_WaterSkyParams.z > 0.5);
                float sunset = hasSkyTime ? saturate(_WaterSkyParams.y) : 0.0;
                float bandAmt = hasSkyTime ? _WaterSkyParams.x : 0.08;

                half3 shallowCol = hasSkyTime ? _WaterShallowCol.rgb : half3(0.04, 0.76, 0.62);
                half3 midCol     = hasSkyTime ? _WaterMidCol.rgb     : half3(0.006, 0.19, 0.30);
                half3 deepCol    = hasSkyTime ? _WaterDeepCol.rgb    : half3(0.003, 0.020, 0.085);
                half3 sssCol     = hasSkyTime ? _WaterSssCol.rgb     : half3(0.01, 0.88, 0.55);
                half3 foamTint   = hasSkyTime ? _WaterFoamCol.rgb    : _Foam.rgb;

                half3 skyZenith  = hasSkyTime ? _WaterSkyZenith.rgb      : half3(0.015, 0.075, 0.34);
                half3 skyHigh    = hasSkyTime ? _WaterSkyHigh.rgb        : half3(0.045, 0.22, 0.60);
                half3 skyHorizon = hasSkyTime ? _WaterSkyHorizon.rgb     : half3(0.34, 0.66, 0.89);
                half3 skyBand    = hasSkyTime ? _WaterSkyHorizonBand.rgb : half3(0.58, 0.80, 0.94);
                half3 skySunGlow = hasSkyTime ? _WaterSunGlow.rgb        : half3(1.0, 0.74, 0.46);

                if (!isSea)
                {
                    shallowCol = lerp(shallowCol, shallowCol * half3(1.06, 1.12, 1.04), 0.65);
                    deepCol    = lerp(deepCol, midCol, 0.35);
                }

                // ---- 3. Flow & Wind Basis ----
                float speed = length(i.flow);
                float2 windDir = normalize(_ToonWind.xz + float2(0.8, 0.6) * 0.001);
                float2 dir = speed > 1e-3 ? (i.flow / speed) : windDir;

                // ---- 4. Sculptural Sea of Thieves Wave Normals (Irrationally Rotated, Zero Waffle!) ----
                float openMask = isSea ? i.waveData.z : 0.0;
                float shoreDepth01 = isSea ? i.waveData.w : saturate(depth / 12.0);
                if (isSea && _SeaRadial < 0.5)
                {
                    float2 sm = SampleShoreMask(p.xz);
                    shoreDepth01 = sm.x;
                    openMask = sm.y;
                }

                float wScale = (_WeatherWaveScale > 0.01 ? _WeatherWaveScale : 1.0) * _WaveScale;
                float stormChop = saturate(_WeatherStormChop);
                // Smoothly fade repeating 17-168 m swells out at high fighter altitude so no periodic grid ever appears from above,
                // seamlessly cross-fading into domain-warped multi-kilometer ocean currents & weather swells.
                float lowSwellVis = 1.0 - smoothstep(320.0, 1450.0, viewDist);
                float highView    = smoothstep(340.0, 1650.0, viewDist);
                float2 warpNoise  = float2(
                    LandNoise2(p.xz / 2600.0 + float2(3.7, 1.9)) - 0.5,
                    LandNoise2(p.xz / 2600.0 + float2(11.3, 7.4)) - 0.5);
                float2 pWarp = p.xz + warpNoise * 680.0;

                float macroCrestNorm = 0.0;
                float macroCrestSharp = 0.0;
                float3 N_macro = float3(0, 1, 0);
                if (isSea)
                {
                    float fragAmp = lerp(0.18, 1.0, smoothstep(0.05, 0.72, openMask)) * wScale * lerp(0.06, 1.0, lowSwellVis);
                    WaveResult wf = EvalOceanSwell(p.xz, t, fragAmp);
                    N_macro = wf.normal;
                    macroCrestNorm = wf.crestNorm;
                    macroCrestSharp = wf.crestSharp;
                }

                float3 N = N_macro;
                float chopPeak = 0.5;
                float foamLace = 0.5;
                float foamMacro = 0.5;
                float gustPatch = 0.5;
                float2 windDrift1 = windDir * (t * 0.022);
                float2 windDrift2 = float2(windDir.x * 0.6 - windDir.y * 0.8, windDir.x * 0.8 + windDir.y * 0.6) * (t * 0.036);

                // Irrational rotation cosines/sines: Layer A = 0 deg, Layer B = +37 deg, Layer C = -61 deg, Layer D = -53 deg.
                const float cB =  0.7986355, sB =  0.6018150;
                const float cC =  0.4848096, sC = -0.8746197;
                const float cD =  0.6018150, sD = -0.7986355;

                if (_WaterTexturesReady > 0.5)
                {
                    if (isSea)
                    {
                        float2 uvBig  = p.xz / 145.0 - windDrift1 * 0.42;
                        float2 uvMid  = Rot2D(p.xz, cB, sB) / 42.0 - windDrift1 * 1.05;
                        float2 uvFine = Rot2D(p.xz, cC, sC) / 14.5 - windDrift2 * 1.35;

                        half4 nBigS  = SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, uvBig);
                        half4 nMidS  = SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, uvMid);
                        half4 nFineS = SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, uvFine);

                        float calmBay = lerp(0.38, 1.0, openMask);
                        float bigVis  = (1.0 - smoothstep(420.0, 1750.0, viewDist));
                        float midVis  = (1.0 - smoothstep(14.0,  95.0, pxm));
                        float fineVis = (1.0 - smoothstep(2.0,   18.0, pxm));
                        float chopMul = 1.0 + stormChop * 0.30;

                        // Near/mid sculptural Sea of Thieves normal balance (rolling liquid hills + crisp tactile sparkle, ZERO zebra!).
                        float3 nBig  = UnpackRotatedNormal(nBigS.rg,  0.44 * calmBay * bigVis * chopMul, 1.0, 0.0);
                        float3 nMid  = UnpackRotatedNormal(nMidS.rg,  0.34 * calmBay * midVis * chopMul, cB, sB);
                        float3 nFine = UnpackRotatedNormal(nFineS.ba, 0.23 * calmBay * fineVis * chopMul, cC, sC);

                        N = BlendRNM(N_macro, nBig);
                        N = BlendRNM(N, nMid);
                        N = BlendRNM(N, nFine);

                        // Anti-tiled domain-warped multi-kilometer swells & wind-current facets for high-altitude flight.
                        float farFade = highView * (1.0 - smoothstep(18000.0, 42000.0, viewDist)) * calmBay;
                        if (farFade > 0.005)
                        {
                            half4 nFarAS = SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, pWarp / 940.0 - windDrift1 * 0.12);
                            half4 nFarBS = SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, Rot2D(pWarp, cD, sD) / 2350.0 - windDrift2 * 0.06);
                            float3 nFarA = UnpackRotatedNormal(nFarAS.rg, (0.19 + 0.08 * stormChop) * farFade, 1.0, 0.0);
                            float3 nFarB = UnpackRotatedNormal(nFarBS.rg, (0.13 + 0.06 * stormChop) * farFade, cD, sD);
                            N = BlendRNM(N, nFarA);
                            N = BlendRNM(N, nFarB);
                        }

                        // Multi-scale cellular foam webbing + domain-warped wind-gust patchiness (ZERO periodic striping at any altitude!).
                        half4 fcMid  = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, Rot2D(p.xz, cB, sB) / 24.0 - windDrift1 * 1.15);
                        half4 fcFine = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, Rot2D(p.xz, cC, sC) /  8.5 - windDrift2 * 0.95);
                        half4 fcBig  = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, p.xz / 105.0 - windDrift1 * 0.45);
                        half4 fcGust = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, pWarp / 520.0 - windDrift1 * 0.14);

                        foamLace  = saturate(fcMid.r * 0.58 + fcFine.r * 0.56);
                        foamMacro = fcBig.b;
                        chopPeak  = saturate(fcBig.b * 0.62 + fcMid.b * 0.38);
                        gustPatch = smoothstep(0.28, 0.78, fcGust.b * 0.65 + fcBig.b * 0.35);
                    }
                    else if (speed > 0.08)
                    {
                        // Alpine River: seamless dual-phase world-space flow-map advection (ZERO quad chevron seams on bends!).
                        float fPeriod = 3.2;
                        float ph0 = frac(t / fPeriod);
                        float ph1 = frac(t / fPeriod + 0.5);
                        float fBlend = abs(2.0 * ph0 - 1.0);
                        float2 fVel = i.flow * _FlowSpeed;
                        float2 pFlow0 = p.xz - fVel * (ph0 * fPeriod);
                        float2 pFlow1 = p.xz - fVel * (ph1 * fPeriod);

                        float fineVis = 1.0 - smoothstep(1.8, 16.0, pxm);
                        float rStrength = lerp(0.22, 0.44, saturate(speed * 0.45));

                        half4 nA0 = SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, pFlow0 / 16.0);
                        half4 nA1 = SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, pFlow1 / 16.0);
                        half4 nB0 = SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, Rot2D(pFlow0, cB, sB) / 6.5);
                        half4 nB1 = SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, Rot2D(pFlow1, cB, sB) / 6.5);

                        float2 nA = lerp(nA0.rg, nA1.rg, fBlend);
                        float2 nB = lerp(nB0.ba, nB1.ba, fBlend);
                        N = BlendRNM(UnpackRotatedNormal(nA, rStrength, 1.0, 0.0), UnpackRotatedNormal(nB, rStrength * 0.55 * fineVis, cB, sB));

                        half4 fc0 = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, pFlow0 / 11.0);
                        half4 fc1 = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, pFlow1 / 11.0);
                        half4 fcFine0 = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, Rot2D(pFlow0, cC, sC) / 5.2);
                        half4 fcFine1 = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, Rot2D(pFlow1, cC, sC) / 5.2);
                        half4 fc = lerp(fc0, fc1, fBlend);
                        half4 fcF = lerp(fcFine0, fcFine1, fBlend);

                        foamLace  = saturate(fc.r * 0.58 + fcF.r * 0.55);
                        foamMacro = fc.b;
                        chopPeak  = fcF.b;
                    }
                    else
                    {
                        // Alpine Lakes (Chalet Lake / Maze Tarn): silky glassy mirror ripples with rotated isotropic layers.
                        float2 uvA = p.xz / 44.0 - windDrift1 * 0.55;
                        float2 uvB = Rot2D(p.xz, cB, sB) / 14.0 - windDrift2 * 0.72;

                        half4 nA = SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, uvA);
                        half4 nB = SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, uvB);
                        float fineVis = 1.0 - smoothstep(1.8, 16.0, pxm);

                        N = BlendRNM(
                            UnpackRotatedNormal(nA.rg, 0.16, 1.0, 0.0),
                            UnpackRotatedNormal(nB.ba, 0.10 * fineVis, cB, sB));

                        half4 fcA = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, uvA * 1.45);
                        half4 fcB = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, uvB * 1.15);
                        foamLace  = saturate(fcA.r * 0.55 + fcB.r * 0.58);
                        foamMacro = fcA.b;
                        chopPeak  = fcB.b;
                    }
                }
                else
                {
                    float2 rp = p.xz / _Ripple;
                    float h0 = FallbackRipples(rp, t), hx = FallbackRipples(rp + float2(0.05, 0), t), hz = FallbackRipples(rp + float2(0, 0.05), t);
                    N = normalize(float3((h0 - hx) * 2.0, 1, (h0 - hz) * 2.0));
                }

                // ---- 5. Main Sunlight & Shadow ----
                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                float3 sunDir = normalize(length(sun.direction) > 0.01 ? sun.direction : _ToonSunDir.xyz);
                half lit = smoothstep(0.30, 0.68, sun.shadowAttenuation * sun.distanceAttenuation) * ToonCloudShadow(p, sunDir);
                half sunLuma = saturate(dot(sun.color, half3(0.2126, 0.7152, 0.0722)));
                half3 waterShade = lerp(_ShadeColor.rgb * 0.72, lerp(half3(0.36, 0.46, 0.72), skyHigh * 1.15 + 0.12, sunset), _ToonGhibli);
                half3 directLight = lerp(waterShade, half3(1, 1, 1), lit) * lerp(0.55, 1.08, sunLuma);

                // ---- 6. Underwater Refraction + World-Space Voronoi Caustics + Beer-Lambert Depth Absorption ----
                float refrDepth = depth;
                half3 waterBody;
                half alpha = 1.0;

                float deepSpan = isSea ? max(_DeepDepth, 24.0) : max(_DeepDepth, 6.0);
                float d01 = saturate(depth / deepSpan);
                half3 volumeCol = lerp(shallowCol, midCol, smoothstep(0.04, 0.34, d01));
                volumeCol = lerp(volumeCol, deepCol, smoothstep(0.28, 0.92, d01));
                if (!isSea && _ToonGhibli > 0.5)
                {
                    // Luminous storybook Alpine glacier-turquoise for Chalet Lake, rivers, and reservoirs (Images 6, 7, 8)
                    half3 glacierTurq = lerp(half3(0.30, 0.70, 0.76), half3(0.09, 0.43, 0.61), smoothstep(0.15, 0.85, d01));
                    volumeCol = lerp(volumeCol, glacierTurq, 0.80 * (1.0 - sunset * 0.65));
                }

                // Velvety deep ocean troughs vs brighter sunlit upper wave swells up close, cross-fading smoothly
                // into broad domain-warped multi-kilometer ocean current bands at high fighter altitude (ZERO tiling!).
                if (isSea)
                {
                    float troughLow = lerp(0.54, 1.18, smoothstep(-0.80, 0.72, macroCrestNorm + (chopPeak - 0.5) * 0.32));
                    float currentBand = LandNoise2(pWarp / 3800.0) * 0.62 + LandNoise2(pWarp / 1450.0 + float2(4.2, -2.7)) * 0.38;
                    float troughHigh = lerp(0.78, 1.14, smoothstep(0.24, 0.78, currentBand));
                    volumeCol *= lerp(1.0, lerp(troughLow, troughHigh, highView), openMask);
                    half3 currentTint = lerp(half3(0.92, 0.96, 1.06), half3(1.03, 1.06, 0.98), smoothstep(0.28, 0.74, currentBand));
                    volumeCol *= lerp(half3(1, 1, 1), currentTint, highView * openMask * 0.62);
                }

                if (_WaterOpaqueOn > 0.5 && !isSkyBehind && depth < 42.0)
                {
                    float refrAmt = 0.022 * saturate(depth / 4.5) * saturate(260.0 / max(viewDist, 1.0));
                    float2 refrUV = saturate(suv + N.xz * refrAmt);
                    float refrRawD = SampleSceneDepth(refrUV);
                    float refrGroundEye = LinearEyeDepth(refrRawD, _ZBufferParams);

                    // Foreground edge-bleed guard: never smear aircraft, bridges, carrier hull, or cliffs into water!
                    if (refrGroundEye < i.eye + 0.06)
                    {
                        refrUV = suv;
                        refrGroundEye = groundEye;
                    }
                    refrDepth = max(refrGroundEye - i.eye, 0.0) * max(abs(V.y), 0.10);

                    half3 bedCol = SampleSceneColor(refrUV);

                    // World-space Voronoi underwater caustics shimmering across sunlit sand, harbour floor, and lakebed.
                    if (_WaterTexturesReady > 0.5 && refrDepth > 0.04 && refrDepth < 22.0)
                    {
                        float3 bedWS = camPos + rayDir * (refrGroundEye / viewCos);
                        float2 cShift = speed > 0.08 ? (dir * (t * _FlowSpeed * speed * 0.08)) : (windDir * (t * 0.055));
                        float2 cUV1 = bedWS.xz / 13.5 - cShift + N.xz * 0.16;
                        float2 cUV2 = Rot2D(bedWS.xz, cB, sB) / 9.2 + float2(cShift.y, -cShift.x) * 0.85 - N.xz * 0.12;
                        float c1 = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, cUV1).g;
                        float c2 = SAMPLE_TEXTURE2D(_WaterFoamTex, sampler_WaterFoamTex, cUV2).g;
                        float caust = pow(saturate(c1 * 0.72 + c2 * 0.55), 1.45);
                        float caustMask = smoothstep(0.05, 0.75, refrDepth) * (1.0 - smoothstep(4.0, 20.0, refrDepth)) * lit;
                        half3 caustTint = lerp(sun.color * half3(0.85, 1.05, 0.98), shallowCol * 1.45, 0.35);
                        bedCol += caustTint * (caust * caustMask * 0.74);
                    }

                    // Physical Beer-Lambert absorption: crystal clear sand -> glowing turquoise shallows -> deep ocean sapphire.
                    half3 absorbRate = isSea ? half3(0.24, 0.075, 0.038) : half3(0.44, 0.22, 0.13);
                    half3 trans = exp(-refrDepth * absorbRate);
                    half3 deepScatter = volumeCol * directLight;
                    waterBody = bedCol * trans + deepScatter * (1.0 - trans);
                    // Smooth wet bank feathering (slightly wider on coarse riverbanks so triangles melt softly into grass).
                    alpha = smoothstep(0.0, (speed > 0.08 ? 0.65 : 0.35), depth);
                }
                else
                {
                    waterBody = volumeCol * directLight;
                    alpha = isSkyBehind ? 1.0 : lerp(_ShallowAlpha, 1.0, smoothstep(0.0, 0.32, d01));
                }

                // ---- 7. Signature Sea of Thieves Sculptural Translucent Backlit Wave-Crest SSS ----
                if (isSea)
                {
                    // Physically strongest when looking across/through rising wave crests (low/mid grazing views);
                    // softens smoothly when looking steeply down from high fighter altitude so no polka-dot spots appear.
                    float grazingView = lerp(0.14, 1.0, pow(1.0 - saturate(V.y), 1.65)) * lerp(0.15, 1.0, lowSwellVis);
                    float crestHeight01 = saturate(macroCrestNorm * 0.72 + (chopPeak - 0.48) * 0.45 + 0.24);
                    float backScatter = pow(saturate(dot(V, -sunDir + N_macro * 0.52)), 2.8);
                    float crownGlow = pow(saturate(dot(N_macro, sunDir) * 0.5 + 0.5), 1.5) * smoothstep(0.20, 0.92, crestHeight01);
                    float thinCrest = smoothstep(0.08, 0.86, crestHeight01) * (0.45 + 0.90 * macroCrestSharp);
                    float sssMask = (backScatter * 1.25 + crownGlow * 0.58) * thinCrest * grazingView * lit * lerp(0.28, 1.0, openMask);

                    waterBody += sssCol * (sssMask * lerp(1.05, 0.65, sunset));
                }

                // ---- 8. Live SkyTime Schlick Fresnel Reflection + Anti-Aliased Liquid Sun Glitter + Storm Lightning ----
                float NdotV = saturate(dot(N, V));
                // Keep Day ocean jewel-rich from steeper angles while still gleaming mirror-like at low grazing & Sunset angles!
                float fresnel = 0.02 + 0.98 * pow(1.0 - NdotV, lerp(4.8, 3.6, sunset));

                float3 R = reflect(-V, N);
                R.y = max(R.y, 0.012);
                half3 skyRefl = EvalAnalyticalSkyReflection(R, sunDir, skyZenith, skyHigh, skyHorizon, skyBand, skySunGlow, bandAmt);

                float reflCap = isSea ? lerp(0.74, 0.86, sunset) : lerp(0.76, 0.90, sunset);
                float reflStrength = saturate(fresnel * reflCap) * smoothstep(0.0, 0.65, depth);
                half3 col = lerp(waterBody, skyRefl, reflStrength);

                // Anti-aliased dual-lobe GGX liquid sun path (crisp sparkling sunlit diamonds + silky molten glow).
                float3 H = normalize(sunDir + V);
                float NdotH = saturate(dot(N, H));
                float NdotL = saturate(dot(N, sunDir));
                float specAA = saturate(pxm * 0.008);

                float roughSharp = clamp(0.044 + specAA * 0.35, 0.044, 0.30);
                float roughBroad = clamp(0.22  + specAA * 0.55, 0.22,  0.52);
                float specSharp = min(GGXSpecular(NdotH, roughSharp), 26.0) * 0.078;
                float specBroad = min(GGXSpecular(NdotH, roughBroad),  3.8) * 0.140;

                half3 sunSpecCol = lerp(sun.color * half3(1.12, 1.05, 0.92), skySunGlow * 1.40, sunset * 0.65);
                half3 sunSpec = sunSpecCol * ((specSharp + specBroad * lerp(0.75, 1.28, sunset)) * lit * _GlintStrength * (0.28 + 0.72 * NdotL) * (0.28 + 0.72 * fresnel));
                col += sunSpec;

                // Synchronized thunderstorm lightning reflections shimmering on choppy waves beneath striking storms!
                int lgCount = (int)round(_GlobalLightningCount);
                if (isSea && lgCount > 0)
                {
                    half3 lgRefl = 0;
                    for (int k = 0; k < lgCount && k < 16; k++)
                    {
                        float4 lg = _GlobalStormLightning[k];
                        if (lg.w <= 0.02) continue;
                        float3 toBolt = lg.xyz - p;
                        float d2 = dot(toBolt, toBolt);
                        if (d2 > 22000000.0) continue;
                        float3 Lbolt = toBolt * rsqrt(max(d2, 1.0));
                        float3 Hbolt = normalize(Lbolt + V);
                        float specB = pow(saturate(dot(N, Hbolt)), 18.0) * 0.85 + pow(saturate(dot(N, Hbolt)), 5.0) * 0.18;
                        float atten = 1.0 / (1.0 + d2 / (1800.0 * 1800.0));
                        lgRefl += half3(0.46, 0.56, 1.25) * (lg.w * atten * specB);
                    }
                    col += lgRefl;
                }

                // ---- 9. Organic Cellular Sea-Foam Lace (Patchy Whitecaps, Rolling Surf, Carrier Hull Wash, River Rapids) ----
                half foamAmt = 0;
                if (isSea)
                {
                    // (a) Patchy, gust-modulated breaking whitecaps on steep wave crests:
                    // multiply by cellular foamLace so bubble openings stay lacy & organic (never solid white cotton blobs!).
                    float altTight = smoothstep(0.9, 9.0, pxm);
                    float highCapFade = 1.0 - smoothstep(650.0, 2100.0, viewDist);
                    float crestRaw = macroCrestSharp * 0.85 + max(0.0, macroCrestNorm) * 0.40 + (chopPeak - 0.52) * 0.44 + stormChop * 0.14;
                    float capTrigger = smoothstep(lerp(0.48, 0.64, altTight) - stormChop * 0.12, 0.96, crestRaw)
                                     * smoothstep(0.20, 0.76, openMask) * lerp(0.28, 1.12, gustPatch);
                    float distCapFade = (1.0 - smoothstep(1.8, 12.0, pxm) * 0.62) * lerp(highCapFade, 0.42, stormChop * 0.55);
                    float lacyWeb = smoothstep(0.26, 0.76, foamLace);
                    float lipCore = smoothstep(0.76, 0.98, capTrigger) * smoothstep(0.18, 0.56, foamLace);
                    float whitecap = saturate(lacyWeb * capTrigger * (1.12 + stormChop * 0.42) + lipCore * (0.65 + stormChop * 0.30)) * distCapFade;

                    // (b) Multi-wave rolling coastal surf breaking toward beaches + surging lacy inner beach wash.
                    float lapWave = 0.5 + 0.5 * sin(t * 1.15 + foamMacro * 6.2831853);
                    float innerWidth = _FoamWidth * (0.48 + 0.45 * foamLace + 0.22 * lapWave);
                    float innerWash = (1.0 - smoothstep(innerWidth * 0.45, innerWidth, depth)) * smoothstep(0.18, 0.56, foamLace + 0.24);

                    float surfPhase = depth * 1.05 - t * 1.45 + (foamMacro - 0.5) * 2.6;
                    float surfCrest = pow(saturate(sin(surfPhase)), 4.5);
                    float surfZone = smoothstep(9.0, 1.8, depth) * smoothstep(0.25, 1.45, depth);
                    float surfRollers = smoothstep(0.24, 0.68, surfCrest * surfZone * (0.55 + 0.95 * foamLace)) * 0.85;

                    // Crisp frothy waterline collar hugging the carrier steel hull, harbour bridge footings, and sea stacks!
                    float hullContact = (1.0 - smoothstep(0.10, 2.8, depth)) * smoothstep(0.20, 0.62, foamLace + 0.28) * 0.92;

                    foamAmt = saturate(max(whitecap * 0.88, max(max(innerWash, surfRollers), hullContact)));
                }
                else
                {
                    // Alpine Lakes: delicate lacy shore lapping (no cartoon white ring).
                    float lapWave = 0.5 + 0.5 * sin(t * 0.95 + foamMacro * 6.2831853);
                    float shoreW = _FoamWidth * (0.40 + 0.35 * foamLace + 0.16 * lapWave);
                    float lakeLap = (1.0 - smoothstep(shoreW * 0.35, shoreW, depth)) * smoothstep(0.30, 0.72, foamLace + 0.10) * 0.40;

                    // Alpine River: seamless flow-advected frothy rapids & gentle bank foam (zero chevron seams!).
                    half rapids = 0;
                    if (speed > 0.08)
                    {
                        float fast = saturate((speed - 1.05) / 1.45);
                        float frothy = smoothstep(0.46 - 0.12 * fast, 0.78 - 0.12 * fast, foamLace * 0.82 + chopPeak * 0.28);
                        // white water comes in patches with turquoise between, and thins from far off, where the lace
                        // blurs to one tone: without this a steep reach was a solid white strip
                        frothy *= smoothstep(0.34, 0.64, LandNoise2(p.xz / 24.0)) * lerp(1.0, 0.75, smoothstep(1.5, 9.0, pxm));
                        float bankFoam = (1.0 - smoothstep(0.15, 0.85, depth)) * smoothstep(0.32, 0.70, foamLace) * 0.55;
                        rapids = max(frothy * saturate(_Streak * 0.28 + fast * 0.72), bankFoam);
                    }

                    foamAmt = saturate(max(lakeLap, rapids));
                }

                // Realistic sea-foam lighting: bright sunlit white/warm-gold, cool sky-indigo / dusk-violet in shadow.
                half3 foamLitCol = foamTint * lerp(waterShade * 0.95 + skyHorizon * 0.22, lerp(half3(1.02, 1.02, 1.02), sun.color * 1.08, 0.45), lit);
                col = lerp(col, foamLitCol, foamAmt);
                alpha = saturate(max(alpha, foamAmt * 0.90) + saturate(dot(sunSpec, half3(0.3, 0.5, 0.2)) * 0.32));

                // ---- 10. Seamless Horizon Atmospheric Merge ----
                if (isSea)
                {
                    half graze = pow(1.0 - saturate(V.y), 4.5) * step(1e-6, _ToonAtmoParams.z);
                    half3 horzMerge = lerp(_ToonAtmoColor.rgb, skyHorizon, 0.55);
                    col = lerp(col, horzMerge, graze * 0.62);
                }

                if (AnyIsNaN(col) || AnyIsInf(col)) col = midCol;
                col = ToonAtmosphere(col, p, 1.0);
                // out at the edge of the world the sea is the sky's own colour, so there is no ruled line where it ends
                if (isSea && _ToonGhibli > 0.5) col = lerp(col, _ToonSkyEdge.rgb, smoothstep(9000.0, 38000.0, viewDist) * (1.0 - smoothstep(0.12, 0.45, V.y)) * 0.92);   // (looking down from very high, it stays blue)
                return half4(MixFog(col, i.fog), alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
