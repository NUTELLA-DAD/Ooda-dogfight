// The toon effects (ToonFx): flat shapes in vertex colour, drawn back to front in one mesh. See-through where the
// vertex alpha says so; seen from both sides; tested against the scene's depth, never writing it.
// Fire, flashes, sparks, chunks and tracers stay what they always were: flat, unlit and hard-edged (uv0.z = 0).
// Smoke (uv0.z = 1 for a puff's body, 2 for the dark fringe round it) is painted by the clouds' rules instead
// (ToonCloud.shader), so it sits in the same sky as them:
// - lit by the sun: each puff is a ball, partly bent toward its whole mass, with a cool shade side and a lit side that
//   catches the sun's colour (gold by day, orange at sunset), the tones' edges wobbled by a brush;
// - a brushed outline: the edge is broken up by noise at two sizes and feathered, and the old ink line is only a soft
//   darker fringe;
// - the air takes it like the clouds, and as a puff dies its edge tatters inward while it pales into the haze.
// Vertex layout for smoke: uv0 = position in the puff (x along the camera's right, y up; 1 at the drawn shape's rim),
// kind, seed (0-1); uv1 = the centre of the mass it belongs to (world), the fringe's width in puff radii;
// uv2.x = how alive it still is (1 fresh, 0 gone).
Shader "Ooda/ToonFx"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _FogAmount ("How much the air takes the smoke (the clouds use 0.7)", Range(0, 1)) = 0.6
        _SunCatch ("How strongly the smoke's lit side takes the sun's colour", Range(0, 1)) = 0.32
        _Brush ("Brush wobble on the light's edge", Range(0, 0.5)) = 0.1
        _Feather ("Softness of a puff's outline, in puff radii", Range(0.005, 0.3)) = 0.04
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _FogAmount;
                float _SunCatch;
                float _Brush;
                float _Feather;
            CBUFFER_END

            float4 _ToonSunDir;   // toward the sun, world (ToonSky.cs, SkyTime.cs)
            #include "ToonAtmosphere.hlsl"

            // Art choices for smoke. Lengths are fractions of a puff's drawn radius.
            static const float SmokeRadius = 0.86;      // where the outline sits on average (the shape is drawn a little big to allow for it)
            static const float EdgeVariation = 0.16;    // how far the brush pushes the outline in and out (the clouds' own figure)
            static const float EdgeScale = 2.2;         // broad notches across a puff
            static const float FineScale = 3.6;         // fine notches per broad one (as the clouds)
            static const float TatterScale = 3.1;       // the size of the holes a dying puff tears into
            static const float MassShare = 0.35;        // how much of the light follows the whole mass rather than each puff
            static const float UpBias = 0.12;           // tops a little brighter than bellies, as a cloud's
            static const float ToneSoft = 0.05;         // softness of the step between the tones
            static const float DieHaze = 0.55;          // how far a dying puff pales into the air's colour
            static const half3 ShadeTint = half3(0.78, 0.8, 0.94);   // the shade side: darker and cooler (the clouds' shade is blue)
            static const half3 NoSun = half3(1.0, 0.86, 0.66);       // the sun's colour when nothing has set it

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float4 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; float4 uv2 : TEXCOORD2; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 a : TEXCOORD0;   // uv0
                float4 b : TEXCOORD1;   // uv1
                float4 w : TEXCOORD2;   // world position (xyz), how alive (w)
                float fog : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.w.xyz = TransformObjectToWorld(v.positionOS.xyz);
                o.w.w = v.uv2.x;
                o.positionCS = TransformWorldToHClip(o.w.xyz);
                o.color = v.color * _BaseColor;
                o.a = v.uv0;
                o.b = v.uv1;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            // smooth value noise (0-1), the same brush as the clouds' (ToonCloudCore.hlsl)
            float Noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(c), Hash2(c + float2(1, 0)), f.x), lerp(Hash2(c + float2(0, 1)), Hash2(c + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float kind = i.a.z, seed = i.a.w * 61.7, fringe = i.b.w, alive = saturate(i.w.w);
                // (measured in the body's radii, so the fringe's outline follows the body's at a fixed width outside it)
                float2 q = i.a.xy * (1.0 + fringe);
                float rho = length(q);
                float aa = 1.5 * fwidth(rho);   // (before any branch: a pixel's width, for the outline's least softness)
                if (kind < 0.5) return i.color;   // fire, flashes, sparks, chunks, tracers: as they always were

                float broad = Noise(q * EdgeScale + seed) - 0.5;
                float fine = Noise(q * EdgeScale * FineScale + seed * 1.7) - 0.5;
                float edge = SmokeRadius + EdgeVariation * (broad * 0.7 + fine * 0.3) + fringe;
                // a dying puff tears from its edge inward, in ragged holes, rather than shrinking as a neat disc
                edge -= (1.0 - alive) * (0.3 + 0.8 * Noise(q * TatterScale + seed * 2.3));
                float feather = max(_Feather, aa);
                if (kind > 1.5) feather += fringe;   // (the fringe fades out across its whole width: a soft dark edge, not a line)
                half a = (1.0 - smoothstep(edge - feather, edge, rho)) * i.color.a;
                if (a < 0.004) discard;

                half3 col = i.color.rgb;
                if (kind < 1.5)
                {
                    // the light: the puff as a ball, bent partly toward the whole mass it is part of
                    float2 uv = i.a.xy;
                    float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz, back = UNITY_MATRIX_V[2].xyz;
                    float3 np = right * uv.x + up * uv.y + back * sqrt(1.0 - saturate(dot(uv, uv)));
                    float3 nm = i.w.xyz - i.b.xyz;
                    nm = dot(nm, nm) > 1e-4 ? normalize(nm) : np;
                    float3 n = normalize(lerp(np, nm, MassShare) + float3(0, UpBias, 0));
                    float v = dot(n, _ToonSunDir.xyz) * 0.5 + 0.5;
                    v += _Brush * (Noise(uv * 2.6 + seed * 3.1) - 0.5 + 0.35 * (Noise(uv * 9.4 + seed * 5.3) - 0.5));
                    half3 sun = dot(_ToonAtmoSunColor.rgb, 1) > 0.01 ? _ToonAtmoSunColor.rgb : NoSun;
                    half3 shade = col * ShadeTint;
                    half3 lit = col + sun * (_SunCatch * (0.55 + 0.45 * dot(col, half3(0.3, 0.59, 0.11))));
                    col = lerp(shade, col, smoothstep(0.4 - ToneSoft, 0.4 + ToneSoft, v));
                    col = lerp(col, lit, smoothstep(0.64 - ToneSoft, 0.64 + ToneSoft, v));
                }
                // as it dies it pales into the air
                half3 haze = dot(_ToonAtmoColor.rgb, 1) > 0.01 ? ToonAtmoHaze(i.w.xyz) : unity_FogColor.rgb;
                col = lerp(col, haze, (1.0 - alive) * DieHaze);
                // and the air takes it as it takes the clouds
                col = ToonAtmosphere(col, i.w.xyz, _FogAmount);
                col = lerp(col, MixFog(col, i.fog), _FogAmount);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
