// The volcano's smoke, drawn the way the sky's clouds are (VolumetricClouds.shader), only black: a soft volume marched
// through ray by ray, carved by the same two noise volumes, shaded by the sun marching through it. The plume's shape is
// a small volume of its own (_SmokeFieldTex, made by Scripts/Fx/VolcanoSmoke.cs), and the noise climbs along it, so the
// smoke billows up out of the crater.
// It is drawn on a box round the plume, just after the sky's clouds. A cloud standing between the camera and the smoke
// must still cover it, so the ray also reads the sky's own volume on its way to the plume and thins the smoke to match.
Shader "Ooda/VolcanoSmoke"
{
    Properties
    {
        _DensityScale ("Optical density (1/m)", Float) = 0.022
        _ShapeScale ("Large noise's tile (m)", Float) = 1550
        _DetailScale ("Fine noise's tile (m)", Float) = 290
        _DetailStrength ("How far the fine noise eats the edges", Range(0, 1)) = 0.42
        _SunAlbedo ("How much sunlight the soot gives back", Range(0, 1)) = 0.18
        _SkyAlbedo ("How much skylight the soot gives back", Range(0, 1)) = 0.075
        _FogAmount ("How much of the air's haze it takes", Range(0, 1)) = 0.42
        _GlowCol ("The lava's light on the smoke over the crater", Color) = (0.95, 0.34, 0.10, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-3" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        Pass
        {
            Name "VolcanoSmoke"
            Tags { "LightMode" = "UniversalForward" }
            // the box's far side, so it still draws with the camera inside the smoke
            Cull Front
            ZWrite Off
            ZTest Always
            // premultiplied: rgb = light given off, a = how much of what is behind is hidden
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../Fx/ToonAtmosphere.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _DensityScale;
                float _ShapeScale;
                float _DetailScale;
                float _DetailStrength;
                float _SunAlbedo;
                float _SkyAlbedo;
                float _FogAmount;
                half4 _GlowCol;
                float4 _SmokeMin;    // xyz: the box's lowest corner, world m
                float4 _SmokeSize;   // xyz: its size, m
                float4 _SmokeRise;   // xyz: how fast the smoke moves, m/s
            CBUFFER_END

            TEXTURE3D(_CloudShapeTex);  SAMPLER(sampler_CloudShapeTex);
            TEXTURE3D(_CloudDetailTex); SAMPLER(sampler_CloudDetailTex);
            TEXTURE3D(_SmokeFieldTex);  SAMPLER(sampler_SmokeFieldTex);   // r: how thick, g: how far along the plume, a: how high in the billow

            // the sky's own clouds (set by Scripts/Fx/CloudShadows.cs)
            TEXTURE3D(_CloudShadowField); SAMPLER(sampler_CloudShadowField);
            float4 _CloudShadowMin;
            float4 _CloudShadowSize;
            float4 _CloudShadowParams;   // x: above 0 while there are clouds

            float4 _ToonSunDir;
            float4 _ToonWind;
            float _ToonTime;
            half4 _CloudSunCol;
            half4 _CloudSkyTopCol;
            half4 _CloudSkyBotCol;
            float4 _CloudTimeParams;     // x: sunset (0 to 1), z: 1 once SkyTime has set the colours

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };

            Varyings vert(Attributes a)
            {
                Varyings o;
                float3 wp = _SmokeMin.xyz + a.positionOS.xyz * _SmokeSize.xyz;
                o.ray = wp - _WorldSpaceCameraPos;
                // flat maps and the cockpit's short-range gauge cameras go without, as they do the clouds
                if (unity_OrthoParams.w > 0.5 || _ProjectionParams.z < 500.0)
                {
                    o.positionCS = float4(0, 0, -2, 1);
                    return o;
                }
                o.positionCS = TransformWorldToHClip(wp);
                o.positionCS.z = 0.5 * o.positionCS.w;   // never cut by the far plane
                return o;
            }

            float Remap01(float v, float lo) { return saturate((v - lo) / max(1.0 - lo, 1e-5)); }

            float Ign(float2 px) { return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }

            float2 HitBox(float3 ro, float3 rd, float3 lo, float3 size)
            {
                float3 inv = 1.0 / (abs(rd) < 1e-5 ? (rd >= 0 ? 1e-5 : -1e-5) : rd);
                float3 t0 = (lo - ro) * inv, t1 = (lo + size - ro) * inv;
                float3 near3 = min(t0, t1), far3 = max(t0, t1);
                return float2(max(max(near3.x, near3.y), near3.z), min(min(far3.x, far3.y), far3.z));
            }

            // The large noise the clouds are carved from, and the billows it leaves in a volume this thick.
            float Carve(float3 p, float thick)
            {
                float4 n = SAMPLE_TEXTURE3D_LOD(_CloudShapeTex, sampler_CloudShapeTex, p / _ShapeScale, 0);
                float low = n.g * 0.625 + n.b * 0.25 + n.a * 0.125;
                float shape = Remap01(n.r, (1.0 - low) * 0.36);
                return Remap01(shape, 1.0 - thick) * saturate(thick * 1.45);
            }

            // The fine noise eating into the billows' edges.
            float Erode(float d, float3 p, float thick, float high)
            {
                float3 n = SAMPLE_TEXTURE3D_LOD(_CloudDetailTex, sampler_CloudDetailTex, p / _DetailScale - float3(0.0, high * 0.20, 0.0), 0).rgb;
                float w = n.r * 0.625 + n.g * 0.25 + n.b * 0.125;
                w = lerp(w, 1.0 - w, smoothstep(0.14, 0.60, high));
                return Remap01(d, w * _DetailStrength * (1.0 - thick * 0.30));
            }

            float4 Field(float3 p)
            {
                float3 uvw = (p - _SmokeMin.xyz) / _SmokeSize.xyz;
                if (any(uvw < 0.0) || any(uvw > 1.0)) return 0;
                return SAMPLE_TEXTURE3D_LOD(_SmokeFieldTex, sampler_SmokeFieldTex, uvw, 0);
            }

            float Density(float3 p, float4 f, bool fine)
            {
                if (f.r <= 0.004) return 0.0;
                float3 q = p - _SmokeRise.xyz * _ToonTime;
                float d = Carve(q, f.r);
                if (d <= 0.003) return 0.0;
                if (fine) d = Erode(d, q, f.r, f.a);
                return pow(saturate(d), 0.84) * _DensityScale;
            }

            // How much smoke the sunlight has come through to reach a point, and how much lies over it.
            float2 Shade(float3 p, float3 sun)
            {
                static const float At[5]  = { 45.0, 120.0, 260.0, 520.0, 1020.0 };
                static const float Len[5] = { 65.0, 105.0, 190.0, 350.0, 680.0 };
                float tau = 0.0;
                [unroll]
                for (int s = 0; s < 5; s++)
                {
                    float3 sp = p + sun * At[s];
                    tau += Density(sp, Field(sp), false) * Len[s] * 0.48;
                }
                float3 up = p + float3(0, 320, 0);
                return float2(tau, Density(up, Field(up), false) * 400.0 * 0.45);
            }

            float PhaseHG(float c, float g) { return (1.0 - g * g) / pow(max(1.0 + g * g - 2.0 * g * c, 1e-3), 1.5); }

            // The clouds' three rounds of scattering.
            float SunScatter(float tau, float c)
            {
                static const float A[3] = { 1.00, 0.40, 0.14 };
                static const float B[3] = { 0.46, 0.34, 0.20 };
                static const float C[3] = { 1.00, 0.48, 0.20 };
                float sum = 0.19 * exp(-tau * 0.032);
                [unroll]
                for (int k = 0; k < 3; k++)
                    sum += B[k] * min(lerp(PhaseHG(c, -0.22 * C[k]), PhaseHG(c, 0.58 * C[k]), 0.66), 1.95) * exp(-tau * A[k]);
                return sum * (0.82 + 0.24 * (1.0 - exp(-tau * 1.6)));
            }

            // How much of the smoke the sky's clouds in front of it let through (1 = none in the way).
            float ThroughClouds(float3 ro, float3 rd, float tSmoke, float jitter)
            {
                if (_CloudShadowParams.x < 0.01) return 1.0;
                float3 drift = float3(_ToonWind.x, 0.0, _ToonWind.z) * (_ToonTime * _ToonWind.w * 10.0);   // as VolumetricClouds.shader drifts them
                float2 hit = HitBox(ro - drift, rd, _CloudShadowMin.xyz, _CloudShadowSize.xyz);
                float t0 = max(hit.x, 0.0), t1 = min(hit.y, tSmoke);
                if (t1 <= t0) return 1.0;
                const int Steps = 88;   // (fewer show as dots along the edge of a cloud)
                float dt = (t1 - t0) / Steps, tau = 0.0;
                for (int k = 0; k < Steps && tau < 5.0; k++)
                {
                    float3 p = ro + rd * (t0 + (k + jitter) * dt);
                    float3 uvw = (p - drift - _CloudShadowMin.xyz) / _CloudShadowSize.xyz;
                    float4 f = SAMPLE_TEXTURE3D_LOD(_CloudShadowField, sampler_CloudShadowField, saturate(uvw), 0);
                    float2 edge = min(uvw.xz, 1.0 - uvw.xz);
                    f.r *= smoothstep(0.0, 0.04, min(edge.x, edge.y));
                    if (f.r <= 0.004) continue;
                    float mist = smoothstep(0.35, 0.56, f.g) * (1.0 - smoothstep(0.60, 0.88, f.g));
                    // (eaten by the fine noise too, as the clouds are: without it they hide more smoke than they cover, and leave a blue rim)
                    float3 q = p - drift * 1.15;
                    float d = Carve(q, f.r);
                    if (d <= 0.003) continue;
                    d = pow(Erode(d, q, f.r, f.a), 0.84);
                    tau += d * 0.022 * lerp(0.8, 0.2, mist) * dt;
                }
                return exp(-tau);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 ro = _WorldSpaceCameraPos, rd = normalize(i.ray);
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                #if UNITY_REVERSED_Z
                bool sky = raw <= 1e-6;
                #else
                bool sky = raw >= 1.0 - 1e-6;
                #endif
                float tScene = sky ? 1e6 : LinearEyeDepth(raw, _ZBufferParams) / max(dot(rd, -UNITY_MATRIX_V[2].xyz), 1e-4);

                float2 hit = HitBox(ro, rd, _SmokeMin.xyz, _SmokeSize.xyz);
                float tStart = max(hit.x, 0.0), tEnd = min(hit.y, tScene);
                if (tEnd <= tStart + 1.0) discard;

                float3 sun = normalize(_ToonSunDir.xyz + float3(0, 1e-4, 0));
                bool timed = _CloudTimeParams.z > 0.5;
                float sunset = timed ? saturate(_CloudTimeParams.x) : 0.0;
                half3 sunCol = (timed ? _CloudSunCol.rgb    : half3(1.03, 0.99, 0.93)) * _SunAlbedo * lerp(1.0, 1.25, sunset);
                half3 topCol = (timed ? _CloudSkyTopCol.rgb : half3(0.58, 0.75, 0.98)) * _SkyAlbedo;
                half3 botCol = (timed ? _CloudSkyBotCol.rgb : half3(0.42, 0.56, 0.78)) * _SkyAlbedo;
                // (soot is grey: it takes only some of the sky's blue)
                topCol = lerp(dot(topCol, half3(0.30, 0.59, 0.11)), topCol, 0.45);
                botCol = lerp(dot(botCol, half3(0.30, 0.59, 0.11)), botCol, 0.45);

                float c = dot(rd, sun), jitter = Ign(i.positionCS.xy);
                // about the clouds' own step, growing with distance, and never more than 140 of them
                float dt = max(clamp(38.0 + tStart * 0.0056, 38.0, 145.0), (tEnd - tStart) / 140.0);
                half3 light = 0;
                float through = 1.0, tSum = 0.0, wSum = 0.0;
                float t = tStart + jitter * dt;
                float2 tau = 0.0;
                bool fresh = true;   // the shading is worked out at every other slice: it changes slowly, and is most of the cost

                [loop]
                for (int k = 0; k < 142; k++)
                {
                    if (t >= tEnd || through < 0.015) break;
                    float3 p = ro + rd * t;
                    float4 f = Field(p);
                    // (clear air is crossed in longer steps; the smoke only starts well inside the shape, so its edge is not missed)
                    if (f.r <= 0.004) { t += dt * 1.8; fresh = true; continue; }
                    float d = Density(p, f, true);
                    if (d > 0.00008)
                    {
                        if (fresh) tau = Shade(p, sun);
                        fresh = !fresh;
                        float ao = lerp(0.50, 1.0, exp(-tau.y * 0.25)) * lerp(0.70, 1.0, smoothstep(0.0, 0.65, f.a));
                        half3 col = sunCol * SunScatter(tau.x, c) + lerp(botCol, topCol, smoothstep(0.06, 0.85, f.a)) * ao;
                        // the lava lights the smoke just over the crater from below; higher up it is black, also from close by
                        float glow = 1.0 - smoothstep(0.0, 0.09, f.g);
                        col += _GlowCol.rgb * (glow * glow * lerp(0.60, 0.10, f.a));

                        float stepT = exp(-d * dt), w = through * (1.0 - stepT);
                        light += col * w;
                        tSum += t * w;
                        wSum += w;
                        through *= stepT;
                    }
                    t += dt;
                }

                float alpha = 1.0 - through;
                if (alpha <= 0.003) discard;
                float tMean = tSum / max(wSum, 1e-4);
                half3 smoke = ToonAtmosphere(light / alpha, ro + rd * tMean, _FogAmount);
                float clear = ThroughClouds(ro, rd, tMean, jitter);
                return half4(smoke * alpha, alpha) * clear;
            }
            ENDHLSL
        }
    }
}
