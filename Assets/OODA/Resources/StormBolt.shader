// Additive glowing 3D lightning bolt shader for StormWeather.cs.
// Extrudes camera-facing ribbons along jagged fractal bolt segments with a razor-bright incandescent blue-white core
// and a soft electric lavender-violet plasma corona, depth-tested against terrain/mountains/aircraft and fogged gently.
Shader "Ooda/StormBolt"
{
    Properties
    {
        _Intensity ("Bolt brightness multiplier", Float) = 1.0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-3" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        Pass
        {
            Name "StormBolt"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Fx/ToonAtmosphere.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;   // World-space point along bolt spine
                float3 tangent    : NORMAL;     // Unit segment direction along bolt
                float4 uv0        : TEXCOORD0;  // x = side (-1/+1), y = halfWidth (m), z = brightness (0..1), w = along01 (0..1)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv         : TEXCOORD0;  // x = side (-1..1), y = brightness, z = along01, w = distM
                float3 worldPos   : TEXCOORD1;
            };

            Varyings vert(Attributes a)
            {
                Varyings o;
                float3 camPos = GetCameraPositionWS();
                float3 toCam = camPos - a.positionOS;
                float dist = max(length(toCam), 1.0);
                float3 viewDir = toCam / dist;

                // Extrude perpendicular to segment direction & view vector so the bolt always faces the camera.
                float3 sideDir = cross(a.tangent, viewDir);
                float sLen = length(sideDir);
                sideDir = sLen > 1e-4 ? (sideDir / sLen) : float3(1, 0, 0);

                // Keep every main trunk & sub-fork wider than ~1.5 screen pixels at distance (no sub-pixel dotted gaps),
                // while keeping the hot core razor-thin inside a soft electric corona halo.
                float minAngHalfW = dist * 0.00175;
                float halfW = max(a.uv0.y, minAngHalfW);
                float3 wp = a.positionOS + sideDir * (a.uv0.x * halfW);

                o.positionCS = TransformWorldToHClip(wp);
                o.worldPos = wp;
                o.uv = float4(a.uv0.x, a.uv0.z, a.uv0.w, dist);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float d = abs(i.uv.x);
                float bright = i.uv.y * _Intensity;
                if (bright <= 0.002) discard;

                // Soft taper where bolt emerges from storm base (top) so it feels embedded inside the thunderhead belly.
                float topFade = smoothstep(0.0, 0.07, i.uv.z);

                // Anti-aliased razor-thin incandescent core + crisp electric violet-blue plasma halo.
                float core = exp(-d * d * 28.0);
                float midHalo = exp(-d * d * 6.5);
                float wideAura = pow(saturate(1.0 - d), 2.6) * 0.26;

                half3 coreCol = half3(1.50, 1.68, 2.30);
                half3 haloCol = half3(0.38, 0.40, 1.10);
                half3 col = coreCol * core + haloCol * (midHalo * 0.72 + wideAura);

                // Gentle distance atmospheric attenuation so distant storms still flash vividly across the horizon.
                float distAtten = exp(-i.uv.w * 0.000032);
                col *= bright * topFade * distAtten;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
