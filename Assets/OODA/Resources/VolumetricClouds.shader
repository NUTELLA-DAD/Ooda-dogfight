// Physically-based 3D volumetric raymarched clouds, storm rain curtains, intra-cloud lightning, and low valley fog
// shared by the Island sky and Cloud Sea. Raymarches a world-space 3D macro weather/bank volume (_CloudFieldTex)
// carved by tileable 3D Perlin-Worley (_CloudShapeTex) and high-frequency 3D Worley detail (_CloudDetailTex), with
// 6-step 3D sun self-shadowing, 3-octave multi-scattering + dual-lobe Henyey-Greenstein silver/sunset linings,
// vibrant time-of-day palettes (Day / Golden Hour / Sunset / Twilight / Dawn via SkyTime.cs), synchronized 3D
// intra-cloud lightning illumination + multi-layered slanted storm rain shafts, drifting 3D volumetric low valley
// and coastal fog, and silky high-altitude 3D-textured cirrus ice filaments.
// Rendered in world space (zero billboard rotation or wobble) at Transparent-4 (over Sea, behind bolts/Veil/lines,
// pixel-accurately depth-clipped against terrain, mountains, bridge, and aircraft via _CameraDepthTexture).
Shader "Ooda/VolumetricClouds"
{
    Properties
    {
        _Still ("Stand still (no drift)", Float) = 0
        _FogAmount ("Aerial perspective blend", Range(0, 1)) = 0.85
        _FarField ("Enable procedural far-horizon cloud field beyond hero box", Float) = 1
        _DensityScale ("Cloud optical density multiplier (1/m)", Float) = 0.022
        _ShapeScale ("3D Perlin-Worley tile size (m)", Float) = 1550
        _DetailScale ("3D high-freq Worley tile size (m)", Float) = 290
        _DetailStrength ("Detail erosion strength", Range(0, 1)) = 0.42
        _SunIntensity ("Direct sunlight intensity", Float) = 0.94
        _AmbientIntensity ("Sky hemisphere ambient intensity", Float) = 0.72
        _CirrusAmount ("High-altitude cirrus opacity", Range(0, 1)) = 0.24
        // x = base density (1/m), y = fog ceiling height (m), z = exponential height scale (m), w = near clear distance (m)
        _LowFogParams ("Low valley/coastal fog params", Vector) = (0.00024, 680, 175, 420)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-4" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        Pass
        {
            Name "VolumetricClouds"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            ZTest Always
            // Premultiplied alpha: rgb = scattered light, a = 1 - transmittance
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../Fx/ToonAtmosphere.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Still;
                float _FogAmount;
                float _FarField;
                float _DensityScale;
                float _ShapeScale;
                float _DetailScale;
                float _DetailStrength;
                float _SunIntensity;
                float _AmbientIntensity;
                float _CirrusAmount;
                float4 _LowFogParams;
                float4 _BoxMin;
                float4 _BoxSize;
                float _StormCount;
                float4 _StormRain[16];      // xyz = storm base centre, w = rain radius (m)
                float _LightningCount;
                float4 _StormLightning[16]; // xyz = active 3D flash epicentre inside storm, w = flash intensity (0..1+)
            CBUFFER_END

            TEXTURE3D(_CloudShapeTex);  SAMPLER(sampler_CloudShapeTex);
            TEXTURE3D(_CloudDetailTex); SAMPLER(sampler_CloudDetailTex);
            TEXTURE3D(_CloudFieldTex);  SAMPLER(sampler_CloudFieldTex);

            float4 _ToonSunDir;
            float4 _ToonWind;
            float _ToonTime;

            // Global vibrant time-of-day palettes set by SkyTime.cs (Linear colour space).
            half4 _CloudSunCol;
            half4 _CloudRimCol;
            half4 _CloudMidCol;
            half4 _CloudSkyTopCol;
            half4 _CloudSkyBotCol;
            half4 _CloudStormBotCol;
            half4 _CloudCirrusCol;
            half4 _CloudRainCol;
            half4 _LowFogCol;
            half4 _LowFogSunCol;
            float4 _CloudTimeParams; // x = sunsetFactor (0..1), y = lowFogDensityScale, z = initialized (1)

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 rayDir     : TEXCOORD0;
            };

            Varyings vert(Attributes a)
            {
                Varyings o;
                // Skip orthographic cameras and short-range cockpit gauge cameras.
                if (unity_OrthoParams.w > 0.5 || _ProjectionParams.z < 500.0)
                {
                    o.positionCS = float4(0, 0, -2, 1);
                    o.rayDir = float3(0, 1, 0);
                    return o;
                }
                // Keep the inverted proxy cube centered on the active camera at 100m so it never clips near or far planes.
                float3 wp = _WorldSpaceCameraPos + a.positionOS.xyz * 100.0;
                o.positionCS = TransformWorldToHClip(wp);
                o.rayDir = a.positionOS.xyz;
                return o;
            }

            // ---------- math & atmospheric helpers ----------

            float CloudRemap(float v, float lo, float hi, float newLo, float newHi)
            {
                return newLo + saturate((v - lo) / max(hi - lo, 1e-5)) * (newHi - newLo);
            }

            // Interleaved Gradient Noise (Jimenez 2014): gentle sub-step phase offset removes slice rings smoothly.
            float Ign(float2 px)
            {
                return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715))));
            }

            // Henyey-Greenstein scattering phase function (normalized to ~1 average).
            float PhaseHG(float cosTheta, float g)
            {
                float g2 = g * g;
                float denom = max(1.0 + g2 - 2.0 * g * cosTheta, 1e-3);
                return (1.0 - g2) / pow(denom, 1.5);
            }

            float DualPhase(float cosTheta, float gFwd, float gBack, float blend)
            {
                return lerp(PhaseHG(cosTheta, gBack), PhaseHG(cosTheta, gFwd), blend);
            }

            float2 IntersectSlab(float roY, float rdY, float yLo, float yHi)
            {
                if (abs(rdY) < 1e-5)
                {
                    return (roY >= yLo && roY <= yHi) ? float2(0.0, 1e6) : float2(1e6, -1.0);
                }
                float t0 = (yLo - roY) / rdY;
                float t1 = (yHi - roY) / rdY;
                return float2(min(t0, t1), max(t0, t1));
            }

            float2 IntersectBox(float3 ro, float3 invRd, float3 bMin, float3 bMax)
            {
                float3 t0 = (bMin - ro) * invRd;
                float3 t1 = (bMax - ro) * invRd;
                float3 tLo = min(t0, t1);
                float3 tHi = max(t0, t1);
                float tEnter = max(max(tLo.x, tLo.y), tLo.z);
                float tExit  = min(min(tHi.x, tHi.y), tHi.z);
                return float2(tEnter, tExit);
            }

            // Smooth 2D value noise for cirrus & distant horizon weather variation.
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x), u.y);
            }

            // ---------- 3D volumetric density evaluation ----------

            // Returns float4(macroDensity, fiberType, storminess, localHeight) from the baked 3D volume
            // (plus a gentle procedural far-horizon layer beyond the Island box so the sky extends to 56km).
            float4 SampleMacroField(float3 wp, float3 windDrift)
            {
                float3 pDrifted = wp - windDrift;
                float3 uvw = (pDrifted - _BoxMin.xyz) / max(_BoxSize.xyz, 1.0);
                float3 edge = min(uvw, 1.0 - uvw);
                float insideMask = smoothstep(0.0, 0.04, min(edge.x, edge.z)) * step(0.0, uvw.y) * step(uvw.y, 1.0);

                float4 field = 0;
                if (insideMask > 0.001)
                {
                    field = SAMPLE_TEXTURE3D_LOD(_CloudFieldTex, sampler_CloudFieldTex, saturate(uvw), 0);
                    field.r *= insideMask;
                }

                // Seamless distant fair-weather cumulus beyond the Island hero volume out toward the horizon.
                if (_FarField > 0.5 && insideMask < 0.99 && wp.y > 2200.0 && wp.y < 4600.0)
                {
                    float distXZ = length(wp.xz - (_BoxMin.xz + _BoxSize.xz * 0.5));
                    float farFade = smoothstep(14000.0, 20000.0, distXZ) * (1.0 - smoothstep(42000.0, 56000.0, distXZ));
                    if (farFade > 0.002)
                    {
                        float2 wuv = pDrifted.xz / 9500.0;
                        float cov = Noise2D(wuv) * 0.65 + Noise2D(wuv * 2.3 + 7.1) * 0.35;
                        cov = smoothstep(0.46, 0.78, cov) * farFade;
                        if (cov > 0.002)
                        {
                            float h = saturate((wp.y - 2350.0) / 1850.0);
                            float vProf = smoothstep(0.0, 0.14, h) * pow(saturate(1.0 - h), 0.65);
                            float farD = cov * vProf * 0.76 * (1.0 - insideMask);
                            if (farD > field.r)
                            {
                                field = float4(farD, 0.0, 0.0, h);
                            }
                        }
                    }
                }
                return field;
            }

            // Carves a pre-fetched macro field voxel with 3D Perlin-Worley + high-frequency 3D Worley detail.
            float EvalDensityFromField(float3 wp, float3 windDrift, float4 field, bool detailed)
            {
                float macroD = field.r;
                if (macroD <= 0.004) return 0.0;

                float fiber = field.g;   // 0: cumulus cauliflower, 0.52: valley mist, 1.0: glaciated wind-sheared anvil
                float localH = field.a;
                float3 pSample = wp - windDrift * 1.15;

                // 1. Primary 3D Perlin-Worley shape erosion at UNIFORM scale (zero coordinate-scale Jacobian distortion!).
                float4 shapeIso = SAMPLE_TEXTURE3D_LOD(_CloudShapeTex, sampler_CloudShapeTex, pSample / _ShapeScale, 0);
                float lowW = shapeIso.g * 0.625 + shapeIso.b * 0.25 + shapeIso.a * 0.125;
                float baseShape = CloudRemap(shapeIso.r, (1.0 - lowW) * 0.36, 1.0, 0.0, 1.0);

                // Smooth scalar cross-fade to a CONSTANT wind-sheared coordinate sample on glaciated outer anvil wings & mist.
                // Because both coordinates have constant scale, there is zero stretching/comb-teeth artifact at fiber transitions.
                if (fiber > 0.02)
                {
                    float2 windXZ = normalize(_ToonWind.xz + float2(1e-5, 0));
                    float2 crossXZ = float2(-windXZ.y, windXZ.x);
                    float3 pAnvil = float3(dot(pSample.xz, windXZ) * 0.44, pSample.y * 1.18, dot(pSample.xz, crossXZ) * 0.96);
                    float4 shapeFib = SAMPLE_TEXTURE3D_LOD(_CloudShapeTex, sampler_CloudShapeTex, pAnvil / _ShapeScale, 0);
                    float lowWF = shapeFib.g * 0.625 + shapeFib.b * 0.25 + shapeFib.a * 0.125;
                    float fibShape = CloudRemap(shapeFib.r, (1.0 - lowWF) * 0.22, 1.0, 0.0, 1.0);
                    baseShape = lerp(baseShape, fibShape, fiber * 0.88);
                }

                // Coverage remap: firm billowing cores with soft wispy fringes dissolving organically into air.
                float baseCloud = CloudRemap(baseShape, 1.0 - macroD, 1.0, 0.0, 1.0);
                baseCloud *= saturate(macroD * 1.45);
                if (baseCloud <= 0.003) return 0.0;

                // 2. High-frequency 3D Worley cauliflower micro-detail erosion (32^3 tileable volume, uniform scale).
                float d = baseCloud;
                if (detailed)
                {
                    float3 detPos = pSample / _DetailScale + float3(0.0, -localH * 0.20, 0.0);
                    float3 detTex = SAMPLE_TEXTURE3D_LOD(_CloudDetailTex, sampler_CloudDetailTex, detPos, 0).rgb;
                    float detFbm = detTex.r * 0.625 + detTex.g * 0.25 + detTex.b * 0.125;
                    float detMod = lerp(detFbm, 1.0 - detFbm, smoothstep(0.14, 0.60, localH) * (1.0 - fiber * 0.65));
                    float erodeAmt = _DetailStrength * lerp(1.0, 0.30, fiber) * (1.0 - macroD * 0.30);
                    d = CloudRemap(baseCloud, detMod * erodeAmt, 1.0, 0.0, 1.0);
                }

                // Firm up cumulus bodies slightly while preserving soft feathery vapor edges.
                d = pow(saturate(d), 0.84);

                float mistBand = smoothstep(0.35, 0.56, fiber) * (1.0 - smoothstep(0.60, 0.88, fiber));
                float kindDensity = lerp(1.0, 0.24, mistBand);
                kindDensity *= lerp(1.0, 0.82, smoothstep(0.68, 1.0, fiber));
                return d * _DensityScale * kindDensity;
            }

            float SampleCloudDensity(float3 wp, float3 windDrift, bool detailed, out float4 fieldOut)
            {
                fieldOut = SampleMacroField(wp, windDrift);
                return EvalDensityFromField(wp, windDrift, fieldOut, detailed);
            }

            // ---------- physically-based multi-scattering lighting ----------

            // 6-step 3D sun shadow raymarch + overhead sky occlusion.
            // Uses lower effective sun extinction (0.48x view extinction) to capture deep water-droplet multiple scattering
            // so clouds stay firm & opaque to the eye while glowing luminously white-silver instead of dark grey smoke.
            float2 MarchSunOpticalDepth(float3 wp, float3 sunDir, float3 windDrift)
            {
                static const float SunSteps[6] = { 45.0, 120.0, 260.0, 520.0, 1020.0, 1950.0 };
                static const float StepLen[6]  = { 65.0, 105.0, 190.0, 350.0, 680.0, 1250.0 };
                float tauSun = 0.0;
                float4 tmpField;
                [unroll]
                for (int s = 0; s < 6; s++)
                {
                    float3 sp = wp + sunDir * SunSteps[s];
                    float sd = SampleCloudDensity(sp, windDrift, s < 2, tmpField);
                    tauSun += sd * StepLen[s] * 0.48;
                }
                float dUp  = SampleCloudDensity(wp + float3(0, 320.0, 0), windDrift, false, tmpField);
                float dUp2 = SampleCloudDensity(wp + float3(0, 950.0, 0), windDrift, false, tmpField);
                float tauUp = (dUp * 340.0 + dUp2 * 760.0) * 0.45;
                return float2(tauSun, tauUp);
            }

            // Normalized 3-octave water-droplet multi-scattering + deep isotropic diffusion floor + soft Beer-Powder relief.
            float MultiScatterSun(float tau, float cosTheta, float fiber)
            {
                static const float OctA[3] = { 1.00, 0.40, 0.14 };
                static const float OctB[3] = { 0.46, 0.34, 0.20 };
                static const float OctC[3] = { 1.00, 0.48, 0.20 };

                float scatter = 0.0;
                [unroll]
                for (int oct = 0; oct < 3; oct++)
                {
                    // Gentle forward phase cap keeps backlit silver linings glowing without washing out sunlit cloud modeling.
                    float phase = min(DualPhase(cosTheta, 0.58 * OctC[oct], -0.22 * OctC[oct], 0.66), 1.95);
                    scatter += OctB[oct] * phase * exp(-tau * OctA[oct]);
                }
                float deepDiff = 0.19 * exp(-tau * 0.032);
                float powder = lerp(1.0, 0.82 + 0.24 * (1.0 - exp(-tau * 1.6)), (1.0 - fiber * 0.70));
                return (scatter + deepDiff) * powder;
            }

            // Evaluates and integrates one volumetric cloud slice at world position p with thickness dt.
            void IntegrateCloudSlice(
                float3 p,
                float tSample,
                float dt,
                float4 field,
                float3 sunDir,
                float3 windDrift,
                float cosTheta,
                float sunset,
                half3 sunCol,
                half3 rimCol,
                half3 midCol,
                half3 skyTopAmb,
                half3 skyBotAmb,
                half3 stormBotAmb,
                int lightningCount,
                inout half3 accumLight,
                inout float transmittance,
                inout float tWeightedSum,
                inout float weightSum)
            {
                float dens = EvalDensityFromField(p, windDrift, field, true);
                if (dens <= 0.00008) return;

                float2 opt = MarchSunOpticalDepth(p, sunDir, windDrift);
                float tauSun = opt.x;
                float tauUp = opt.y;

                float ms = MultiScatterSun(tauSun, cosTheta, field.g);
                float localH = field.a;
                float storm = field.b;

                // Atmospheric sky hemisphere bounce (cool cerulean-silver by day, deep royal purple & indigo-plum at sunset/dawn).
                float skyAO = lerp(lerp(0.56, 0.46, sunset), 1.0, exp(-tauUp * lerp(0.18, 0.22, sunset)))
                            * lerp(lerp(0.76, 0.68, sunset), 1.0, smoothstep(0.0, 0.65, localH));
                half3 botAmb = lerp(skyBotAmb, stormBotAmb, storm * 0.85);
                half3 ambCol = lerp(botAmb, skyTopAmb, smoothstep(0.06, 0.85, localH)) * skyAO;

                // Vibrant multi-hue sunset/dawn chromatic scattering:
                // - Sunlit ridges, crests & forward-lit linings blaze golden-orange / molten tangerine (sunCol -> rimCol)
                // - Intermediate optical-depth billows & grazed low-sun undersides blush vivid coral-pink / magenta (midCol)
                // - Deep shadowed folds drop cleanly into rich royal purple / indigo (ambCol) for strong 3D chiaroscuro.
                half3 litCol = sunCol;
                if (sunset > 0.01)
                {
                    float edgeLit = exp(-tauSun * 0.72);
                    // Pink/magenta scatter peaks strictly in the mid-penetration band between fiery sunlit rims and deep purple shadow.
                    float midBand = smoothstep(0.14, 0.78, tauSun) * exp(-tauSun * 0.28);
                    float grazedUnder = smoothstep(0.38, 0.0, localH) * exp(-tauSun * 0.45) * (1.0 - storm * 0.65);
                    float towardSun = saturate(cosTheta * 0.5 + 0.5);

                    half3 fireEdge = lerp(sunCol * 1.15, rimCol, saturate(sunset * (0.30 + 0.70 * edgeLit * (0.45 + 0.55 * towardSun))));
                    float pinkWeight = saturate(sunset * (midBand * 0.68 + grazedUnder * 0.24));
                    half3 multiHue = lerp(fireEdge, midCol, pinkWeight);
                    // Keep sunlit cumulus/anvil crowns catching warm golden-orange rays against the deep violet upper sky.
                    litCol = lerp(multiHue, sunCol * 1.20, saturate(smoothstep(0.52, 0.92, localH) * edgeLit * sunset * 0.68));
                }

                // True 3D volumetric intra-cloud storm lightning synced to StormWeather.cs (zero planar slice bands).
                // Sculpted by optical-depth relief so cauliflower storm folds stay modeled inside an electric lavender internal glow.
                half3 flash = 0;
                if (lightningCount > 0)
                {
                    float relief = 0.42 + 0.58 * exp(-tauSun * 0.25) * lerp(0.75, 1.15, localH);
                    for (int k = 0; k < lightningCount && k < 16; k++)
                    {
                        float4 lg = _StormLightning[k];
                        if (lg.w <= 0.01) continue;
                        float3 dpL = p - lg.xyz;
                        float d2 = dot(dpL, dpL);
                        if (d2 > 8000000.0) continue; // > 2.83 km cull
                        float dist = sqrt(d2);
                        float atten = 1.0 / (1.0 + d2 / (720.0 * 720.0));
                        float envL = atten * exp(-dist * 0.00078);
                        // Electric blue-violet internal glow radiates through brooding storm folds without blowing out flat white.
                        flash += half3(0.42, 0.48, 0.96) * (lg.w * envL * (0.38 + 0.58 * storm) * relief);
                    }
                }

                half3 direct = litCol * (ms * lerp(1.0, 0.70, storm * (1.0 - localH)));
                half3 scatterCol = direct + ambCol + flash;

                float stepT = exp(-dens * dt);
                half3 stepScatter = scatterCol * (1.0 - stepT);

                float wDepth = transmittance * (1.0 - stepT);
                tWeightedSum += tSample * wDepth;
                weightSum += wDepth;

                accumLight += transmittance * stepScatter;
                transmittance *= stepT;
            }

            // ---------- analytical high-altitude cirrus ice layer, multi-layered storm rain curtains & volumetric low fog ----------

            half4 EvalHighCirrus(float3 ro, float3 rd, float tScene, float3 sunDir, float3 windDrift, half3 cirrusBase, half3 rimCol, float sunset)
            {
                if (_CirrusAmount <= 0.005 || rd.y <= 0.03) return 0;
                const float CirrusY = 8200.0;
                float t = (CirrusY - ro.y) / rd.y;
                if (t <= 0.0 || t >= tScene || t > 85000.0) return 0;

                float3 hp = ro + rd * t - windDrift * 2.4;
                float2 windXZ = normalize(_ToonWind.xz + float2(1e-5, 0));
                float2 crossXZ = float2(-windXZ.y, windXZ.x);
                float along = dot(hp.xz, windXZ);
                float crossD = dot(hp.xz, crossXZ);

                // Silky high-altitude ice filaments sampled directly from the smooth GPU 3D Perlin-Worley volume (zero grid seams or arcs).
                float3 uvwMacro = float3(along / 38000.0, 0.37, crossD / 19000.0);
                float3 uvwFine  = float3(along / 18000.0, 0.61, crossD / 6800.0);
                float macroPatch = SAMPLE_TEXTURE3D_LOD(_CloudShapeTex, sampler_CloudShapeTex, uvwMacro, 0).r;
                float fineWisp   = SAMPLE_TEXTURE3D_LOD(_CloudShapeTex, sampler_CloudShapeTex, uvwFine, 0).r;
                float detailSilk = SAMPLE_TEXTURE3D_LOD(_CloudDetailTex, sampler_CloudDetailTex, float3(along / 8500.0, 0.23, crossD / 3200.0), 0).r;

                float d = smoothstep(0.54, 0.87, macroPatch)
                        * smoothstep(0.45, 0.85, fineWisp * 0.72 + detailSilk * 0.28);
                float horzFade = smoothstep(0.03, 0.22, rd.y) * (1.0 - smoothstep(42000.0, 80000.0, t));
                // High cirrus catches glowing sunset/dawn rays more vividly against darkening twilight skies.
                float alpha = d * horzFade * _CirrusAmount * lerp(1.0, 1.38, sunset);
                if (alpha <= 0.002) return 0;

                float cosT = dot(rd, sunDir);
                float sunHalo = pow(saturate(cosT), 4.0) * 0.36 + pow(saturate(cosT), 18.0) * 0.32;
                half3 cCol = lerp(cirrusBase, rimCol * 1.12, saturate(0.20 + sunHalo + sunset * 0.28));
                cCol = ToonAtmosphere(cCol, ro + rd * min(t, 45000.0), _FogAmount * lerp(0.72, 0.42, sunset));
                return half4(cCol * alpha, alpha);
            }

            // Multi-layered volumetric storm rain curtains (dark brooding wind-slanted downpour core + backlit misty virga fringe
            // + subtle synchronized lightning sheen + low sea/ground splash mist).
            void EvalRainShafts(
                float3 ro,
                float3 rd,
                float tMax,
                float3 windDrift,
                float3 sunDir,
                half3 rainBaseCol,
                half3 sunCol,
                float sunset,
                int lightningCount,
                inout half3 accumLight,
                inout float transmittance)
            {
                int count = (int)round(_StormCount);
                if (count <= 0 || transmittance < 0.03) return;
                float2 windXZ = normalize(_ToonWind.xz + float2(1e-5, 0));
                float2 crossXZ = float2(-windXZ.y, windXZ.x);
                float cosT = dot(rd, sunDir);
                float fwdScatter = pow(saturate(cosT), 4.0) * 0.50 + pow(saturate(cosT * 0.5 + 0.5), 2.0) * 0.18;

                for (int s = 0; s < count && s < 16; s++)
                {
                    float4 st = _StormRain[s];
                    float3 baseC = st.xyz + windDrift;
                    float rad = st.w * 1.15;
                    if (rad <= 1.0) continue;

                    // Ray-cylinder intersection in XZ around the storm's precipitation column.
                    float2 dRo = ro.xz - baseC.xz;
                    float a = dot(rd.xz, rd.xz);
                    if (a < 1e-6) continue;
                    float b = dot(dRo, rd.xz);
                    float c = dot(dRo, dRo) - rad * rad * 1.38; // generous wind-slant envelope
                    float disc = b * b - a * c;
                    if (disc <= 0.0) continue;
                    float sqrtD = sqrt(disc);
                    float t0 = max(35.0, (-b - sqrtD) / a);
                    float t1 = min(tMax, (-b + sqrtD) / a);
                    if (t1 <= t0 + 10.0) continue;

                    float4 lg = (s < lightningCount) ? _StormLightning[s] : float4(0, 0, 0, 0);
                    float chord = t1 - t0;

                    // 4 volumetric parallax slices across the descending rain curtain for silky depth & dark wind-slanted sheets.
                    [unroll]
                    for (int sl = 0; sl < 4; sl++)
                    {
                        if (transmittance < 0.03) break;
                        float fracT = (sl + 0.5) / 4.0;
                        float tS = lerp(t0, t1, fracT);
                        float3 p = ro + rd * tS;
                        if (p.y > baseC.y + 260.0 || p.y < -20.0) continue;

                        float drop = max(baseC.y - p.y, 0.0);
                        float2 rainCenter = baseC.xz + windXZ * (drop * 0.15);
                        float distR = length(p.xz - rainCenter);
                        if (distR > rad) continue;

                        float rNorm = distR / rad;
                        float outerVeil = 1.0 - smoothstep(0.18, 1.0, rNorm);
                        float heavyCore = 1.0 - smoothstep(0.06, 0.66, rNorm);

                        // Connect seamlessly right up into the dark storm belly and softly flare into mist near sea/valley level.
                        float yMask = smoothstep(-20.0, 110.0, p.y) * (1.0 - smoothstep(baseC.y - 260.0, baseC.y + 240.0, p.y));
                        float splashMist = (1.0 - smoothstep(0.0, 260.0, p.y)) * heavyCore * 0.45;

                        // Crisp wind-slanted falling rain streaks at two scales (broad downpour sheets + fine vertical rain lines).
                        float across = dot(p.xz - rainCenter, crossXZ) + sl * 95.0;
                        float alongR = dot(p.xz - rainCenter, windXZ);
                        float slantCoord = across - drop * 0.055;
                        float fallA = p.y / 840.0 + _ToonTime * 0.95;
                        float fallB = p.y / 360.0 + _ToonTime * 1.85;
                        float broadSheet = Noise2D(float2(slantCoord / 185.0 + alongR / 500.0, fallA * 0.42));
                        float fineStreak = Noise2D(float2(slantCoord / 40.0 + alongR / 180.0, fallB));
                        float streaks = lerp(0.36, 1.44, broadSheet * 0.52 + fineStreak * 0.48);

                        float sliceLen = chord / 4.0;
                        float density = (outerVeil * 0.00028 + heavyCore * 0.00068 * streaks + splashMist * 0.00026) * yMask;
                        float sliceAlpha = saturate((1.0 - exp(-density * sliceLen)) * 0.78);
                        if (sliceAlpha < 0.004) continue;

                        // Dark brooding storm-slate core; backlit silver/sunset sheen appears mainly on the thin outer fringe.
                        float fringeRim = outerVeil * (1.0 - heavyCore * 0.68);
                        half3 darkCore = rainBaseCol * lerp(0.38, 0.56, streaks * 0.45);
                        half3 litFringe = rainBaseCol * 0.88 + sunCol * (0.16 + sunset * 0.24);
                        half3 col = lerp(darkCore, litFringe, saturate(0.12 + fwdScatter * (0.38 + 0.62 * fringeRim)));
                        // Subtle light scatter near ground/sea splash zone.
                        col = lerp(col, col * 1.12 + rainBaseCol * 0.08, splashMist);
                        if (lg.w > 0.01)
                        {
                            float dL = length(p - lg.xyz);
                            float rainFlash = lg.w / (1.0 + (dL * dL) / (1250.0 * 1250.0));
                            // Subtle eerie electric sheen reveals falling rain streaks without turning the shaft into a glowing cylinder.
                            col += half3(0.30, 0.38, 0.76) * (rainFlash * 0.20 * (0.35 + heavyCore * streaks * 0.65));
                        }

                        col = ToonAtmosphere(col, p, _FogAmount * 0.68);
                        accumLight += transmittance * col * sliceAlpha;
                        transmittance *= (1.0 - sliceAlpha);
                    }
                }
            }

            // Drifting 3D volumetric low alpine valley & coastal fog pooling below _LowFogParams.y,
            // pixel-accurately depth-clipped behind mountain peaks, bridges, trees, and aircraft via tMax.
            void EvalLowFog(
                float3 ro,
                float3 rd,
                float tMax,
                float3 windDrift,
                float cosTheta,
                float jitter,
                half3 fogBaseCol,
                half3 fogSunCol,
                float fogDensityMul,
                float sunset,
                inout half3 accumLight,
                inout float transmittance)
            {
                float baseDens = _LowFogParams.x * fogDensityMul;
                float fogTopY = _LowFogParams.y;
                float scaleH = max(_LowFogParams.z, 20.0);
                float nearClear = _LowFogParams.w;
                if (baseDens <= 1e-6 || fogTopY <= 1.0 || transmittance < 0.02) return;

                float2 tSlab = IntersectSlab(ro.y, rd.y, 0.0, fogTopY);
                float t0 = max(0.0, tSlab.x);
                float t1 = min(min(tMax, 28000.0), tSlab.y);
                if (t1 <= t0 + 10.0) return;

                // 20 jittered volumetric slices wrap drifting mist cleanly around alpine ridges, lakes, and harbour bays.
                const int FogSteps = 20;
                float segLen = t1 - t0;
                float dt = segLen / FogSteps;
                float sunGlow = pow(saturate(cosTheta), 3.0) * 0.58 + pow(saturate(cosTheta), 14.0) * 0.42;
                half3 baseFogTint = lerp(fogBaseCol, fogSunCol, saturate(sunGlow * lerp(0.48, 0.90, sunset)));

                [unroll]
                for (int k = 0; k < FogSteps; k++)
                {
                    if (transmittance < 0.02) break;
                    float tS = t0 + (k + jitter) * dt;
                    float3 p = ro + rd * tS;

                    // Keep immediate foreground (player fighter, close bridge, nearby trees) crisp while valleys fill with drifting mist.
                    float nearFade = smoothstep(nearClear * 0.42, nearClear * 3.4, tS);
                    if (nearFade <= 0.002) continue;

                    // Two-layer vertical pooling: coastal ground mist (0..380m) + alpine valley stratus pockets (150..1180m).
                    float hCoastal = exp(-max(p.y - 16.0, 0.0) / (scaleH * 0.52));
                    float hValley  = exp(-max(p.y - 180.0, 0.0) / scaleH) * smoothstep(fogTopY, fogTopY * 0.34, p.y);
                    float hProfile = max(hCoastal * 0.82, hValley);
                    if (hProfile <= 0.004) continue;

                    // 3D drifting mist tendrils & curling valley pockets from the smooth GPU Perlin-Worley volume.
                    float3 pMist = p - windDrift * 0.35;
                    float mMacro = SAMPLE_TEXTURE3D_LOD(_CloudShapeTex, sampler_CloudShapeTex, float3(pMist.x / 2100.0, pMist.y / 520.0, pMist.z / 2100.0), 0).r;
                    float mWisp  = SAMPLE_TEXTURE3D_LOD(_CloudShapeTex, sampler_CloudShapeTex, float3((pMist.x + 410.0) / 780.0, pMist.y / 260.0, (pMist.z - 290.0) / 780.0), 0).r;
                    float mistBank = lerp(0.18, 1.48, smoothstep(0.24, 0.76, mMacro * 0.65 + mWisp * 0.35));

                    float dens = baseDens * hProfile * mistBank * nearFade;
                    float stepT = exp(-dens * dt);
                    float stepA = 1.0 - stepT;
                    if (stepA <= 0.0005) continue;

                    // Luminous sunlit upper mist crests with slightly cooler misty depths tucked down on valley floors.
                    half3 sliceCol = baseFogTint * lerp(0.86, 1.12, saturate(p.y / fogTopY));
                    sliceCol = ToonAtmosphere(sliceCol, p, _FogAmount * 0.42);
                    accumLight += transmittance * sliceCol * stepA;
                    transmittance *= stepT;
                }
            }

            // ---------- main fragment raymarch ----------

            half4 frag(Varyings i) : SV_Target
            {
                float3 ro = _WorldSpaceCameraPos;
                float3 rd = normalize(i.rayDir);
                float3 sunDir = normalize(_ToonSunDir.xyz + float3(0, 1e-4, 0));

                // Exact world-space scene depth from URP's _CameraDepthTexture so mountains, trees, bridge & planes occlude clouds & fog cleanly.
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float eyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                bool isSky =
                #if UNITY_REVERSED_Z
                    (rawDepth <= 1e-6);
                #else
                    (rawDepth >= 1.0 - 1e-6);
                #endif
                float3 camFwd = -UNITY_MATRIX_V[2].xyz;
                float viewCos = max(dot(rd, camFwd), 1e-4);
                float tScene = isSky ? 1e6 : (eyeDepth / viewCos);

                // Clouds and low fog float above sea level (y = 0); clamp downward rays at the water surface.
                float tMax = min(tScene, 56000.0);
                if (rd.y < -1e-4 && ro.y > 0.0)
                {
                    tMax = min(tMax, -ro.y / rd.y);
                }
                if (tMax <= 1.0) discard;

                // Wind drift (zero on Cloud Sea where _Still = 1 so clouds stay locked to Skyscape.Density).
                float driftT = _Still > 0.5 ? 0.0 : _ToonTime * _ToonWind.w;
                float3 windDrift = float3(_ToonWind.x, 0.0, _ToonWind.z) * (driftT * 10.0);

                // Resolve active vibrant time-of-day palette from SkyTime.cs (graceful Day fallback if not yet applied).
                bool hasTime = (_CloudTimeParams.z > 0.5);
                float sunset = hasTime ? saturate(_CloudTimeParams.x) : 0.0;
                float lowFogMul = hasTime ? max(_CloudTimeParams.y, 0.0) : 1.0;

                half3 sunCol      = (hasTime ? _CloudSunCol.rgb      : half3(1.03, 0.99, 0.93)) * _SunIntensity * lerp(1.0, 1.32, sunset);
                half3 rimCol      = (hasTime ? _CloudRimCol.rgb      : half3(1.03, 0.99, 0.93)) * _SunIntensity * lerp(1.0, 1.48, sunset);
                half3 midCol      = (hasTime ? _CloudMidCol.rgb      : half3(0.75, 0.84, 0.95)) * _SunIntensity * lerp(1.0, 1.24, sunset);
                half3 skyTopAmb   = (hasTime ? _CloudSkyTopCol.rgb   : half3(0.58, 0.75, 0.98)) * _AmbientIntensity;
                half3 skyBotAmb   = (hasTime ? _CloudSkyBotCol.rgb   : half3(0.42, 0.56, 0.78)) * _AmbientIntensity;
                half3 stormBotAmb = (hasTime ? _CloudStormBotCol.rgb : half3(0.24, 0.34, 0.52)) * _AmbientIntensity;
                half3 cirrusCol   = (hasTime ? _CloudCirrusCol.rgb   : half3(0.76, 0.83, 0.92));
                half3 rainCol     = (hasTime ? _CloudRainCol.rgb     : half3(0.40, 0.48, 0.60));
                half3 lowFogCol   = (hasTime ? _LowFogCol.rgb        : half3(0.56, 0.74, 0.90));
                half3 lowFogSun   = (hasTime ? _LowFogSunCol.rgb     : half3(1.00, 0.93, 0.78));

                float cosTheta = dot(rd, sunDir);
                float jitter = Ign(i.positionCS.xy);
                int lightningCount = (int)round(_LightningCount);

                // Intersect the cloud altitude slab (or hero bounding box when _FarField == 0 on Cloud Sea).
                float yLo = _BoxMin.y;
                float yHi = _BoxMin.y + _BoxSize.y;
                float2 tSlab = IntersectSlab(ro.y, rd.y, yLo, yHi);
                float tStart = max(0.0, tSlab.x);
                float tEnd = min(tMax, tSlab.y);

                if (_FarField < 0.5)
                {
                    float3 invRd = 1.0 / (abs(rd) < 1e-5 ? (rd >= 0 ? 1e-5 : -1e-5) : rd);
                    float2 tBox = IntersectBox(ro - windDrift, invRd, _BoxMin.xyz, _BoxMin.xyz + _BoxSize.xyz);
                    tStart = max(tStart, tBox.x);
                    tEnd = min(tEnd, tBox.y);
                }

                half3 accumLight = 0;
                float transmittance = 1.0;

                // Physically ordered low valley/coastal fog: if camera is inside/below the fog layer, fog sits in front of distant clouds.
                bool lowCamera = (ro.y < _LowFogParams.y);
                if (lowCamera)
                {
                    EvalLowFog(ro, rd, tMax, windDrift, cosTheta, jitter, lowFogCol, lowFogSun, lowFogMul, sunset, accumLight, transmittance);
                }

                // Strictly monotonic forward cloud raymarch (ZERO backtracking -> impossible to stall or Venetian-blind!)
                // with full-step IGN entry jitter and 2-slice front-to-back entry refinement.
                if (tEnd > tStart + 1.0 && transmittance > 0.015)
                {
                    half3 cloudLight = 0;
                    float cloudTrans = 1.0;

                    float step0 = clamp(44.0 + tStart * 0.0052, 44.0, 145.0);
                    float t = tStart + jitter * step0;
                    float tWeightedSum = 0.0;
                    float weightSum = 0.0;
                    bool wasEmpty = true;
                    float prevFine = step0;

                    [loop]
                    for (int stepIdx = 0; stepIdx < 240; stepIdx++)
                    {
                        if (t >= tEnd || cloudTrans < 0.015) break;

                        float fineStep = clamp(30.0 + t * 0.0052, 30.0, 145.0);
                        float skipStep = fineStep * 2.5;

                        float3 pProbe = ro + rd * (t + fineStep * 0.5);
                        float4 field = SampleMacroField(pProbe, windDrift);

                        if (field.r <= 0.002)
                        {
                            wasEmpty = true;
                            prevFine = fineStep;
                            t += skipStep;
                            continue;
                        }

                        // Front-to-back 2-slice entry refinement when entering a cloud after a 2.5x empty skip:
                        // guarantees full fineStep precision from the very first vapor voxel without ever backtracking t.
                        if (wasEmpty)
                        {
                            float tPre1 = t - prevFine * 1.5;
                            if (tPre1 >= tStart)
                            {
                                float3 pPre1 = ro + rd * tPre1;
                                float4 fPre1 = SampleMacroField(pPre1, windDrift);
                                if (fPre1.r > 0.002)
                                {
                                    IntegrateCloudSlice(pPre1, tPre1, prevFine, fPre1, sunDir, windDrift, cosTheta, sunset,
                                        sunCol, rimCol, midCol, skyTopAmb, skyBotAmb, stormBotAmb, lightningCount,
                                        cloudLight, cloudTrans, tWeightedSum, weightSum);
                                }
                            }
                            float tPre2 = t - prevFine * 0.5;
                            if (cloudTrans >= 0.015 && tPre2 >= tStart)
                            {
                                float3 pPre2 = ro + rd * tPre2;
                                float4 fPre2 = SampleMacroField(pPre2, windDrift);
                                if (fPre2.r > 0.002)
                                {
                                    IntegrateCloudSlice(pPre2, tPre2, prevFine, fPre2, sunDir, windDrift, cosTheta, sunset,
                                        sunCol, rimCol, midCol, skyTopAmb, skyBotAmb, stormBotAmb, lightningCount,
                                        cloudLight, cloudTrans, tWeightedSum, weightSum);
                                }
                            }
                        }
                        wasEmpty = false;

                        if (cloudTrans < 0.015) break;

                        float dt = min(fineStep, tEnd - t);
                        float tCur = t + dt * 0.5;
                        float3 p = ro + rd * tCur;
                        IntegrateCloudSlice(p, tCur, dt, field, sunDir, windDrift, cosTheta, sunset,
                            sunCol, rimCol, midCol, skyTopAmb, skyBotAmb, stormBotAmb, lightningCount,
                            cloudLight, cloudTrans, tWeightedSum, weightSum);

                        t += dt;
                    }

                    // Apply calibrated highlight shoulder + physical aerial perspective at the ray's mean cloud distance.
                    if (weightSum > 0.001)
                    {
                        float tMean = tWeightedSum / weightSum;
                        float3 pMean = ro + rd * tMean;
                        float cloudAlpha = 1.0 - cloudTrans;
                        half3 unpremul = cloudLight / max(cloudAlpha, 1e-4);

                        // Luminance-preserving highlight shoulder keeps sunlit cauliflower folds sculpted without desaturating vibrant sunset hues.
                        float lum = dot(unpremul, half3(0.2126, 0.7152, 0.0722));
                        float knee = lerp(0.68, 0.78, sunset);
                        if (lum > knee)
                        {
                            float excess = lum - knee;
                            float newLum = knee + excess / (1.0 + excess * lerp(3.10, 2.35, sunset));
                            unpremul *= newLum / max(lum, 1e-4);
                        }

                        unpremul = ToonAtmosphere(unpremul, pMean, _FogAmount * lerp(0.85, 0.62, sunset));
                        float fogFactor = ComputeFogFactor(TransformWorldToHClip(pMean).z);
                        unpremul = lerp(unpremul, MixFog(unpremul, fogFactor), _FogAmount * lerp(0.55, 0.38, sunset));

                        accumLight += transmittance * unpremul * cloudAlpha;
                        transmittance *= cloudTrans;
                    }
                }

                // Multi-layered volumetric rain curtains falling beneath thunderstorms (occluded cleanly by closer clouds & mountains).
                EvalRainShafts(ro, rd, tMax, windDrift, sunDir, rainCol, sunCol, sunset, lightningCount, accumLight, transmittance);

                // If camera is above the low-fog ceiling, composite low valley/coastal fog behind higher clouds & rain, in front of ground/sea.
                if (!lowCamera)
                {
                    EvalLowFog(ro, rd, tMax, windDrift, cosTheta, jitter, lowFogCol, lowFogSun, lowFogMul, sunset, accumLight, transmittance);
                }

                // Composite analytical high-altitude filamentous cirrus ice clouds behind lower volumetric clouds.
                if (transmittance > 0.02)
                {
                    half4 cirrus = EvalHighCirrus(ro, rd, tScene, sunDir, windDrift, cirrusCol, rimCol, sunset);
                    accumLight += transmittance * cirrus.rgb;
                    transmittance *= (1.0 - cirrus.a);
                }

                float finalAlpha = saturate(1.0 - transmittance);
                if (finalAlpha <= 0.002) discard;
                return half4(accumLight, finalAlpha);
            }
            ENDHLSL
        }
    }
}
