// The planning ghosts (TurnBattle.MakeHolo): a crisp tactical glass hologram where the plan puts each aircraft.
// Three passes:
//  1. GhostDepth writes only the nearest surface's depth so internal geometry never double-blends into blotches.
//  2. GhostOutline draws a crisp, deep-tinted silhouette ink edge so the ghost stays razor sharp against bright clouds,
//     snow peaks, sky and dark valleys alike.
//  3. GhostGlow shades the aircraft as sculpted tinted glass with directional 3D form (bright upper wings, deeper belly
//     so bank and pitch read at a glance), anti-aliased blueprint contour ribs, a luminous Fresnel rim and a nose-to-tail
//     tactical energy pulse.
Shader "Ooda/Hologram"
{
    Properties
    {
        _BaseColor ("Colour (alpha: strength)", Color) = (0.20, 0.86, 1, 0.42)
        _Fill ("Fill", Range(0, 1)) = 0.50
        _GlowPower ("Glow falloff", Range(0.5, 8)) = 2.2
        _RimEdge ("Rim line at", Range(0.3, 0.98)) = 0.74
        _SweepSpeed ("Sweep speed", Float) = 0.42
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        // 1. Nearest-surface depth prepass (URP draws SRPDefaultUnlit before UniversalForward).
        Pass
        {
            Name "GhostDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            float4 vert(Attributes a) : SV_POSITION { return TransformObjectToHClip(a.positionOS.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        // 2. Crisp dark-tinted tactical silhouette outline: keeps ghosts unmistakable over bright clouds and pale sky.
        Pass
        {
            Name "GhostOutline"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Fill, _GlowPower, _RimEdge;
                float _SweepSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float depth : TEXCOORD0; };

            Varyings vert(Attributes a)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(a.positionOS.xyz);
                float3 away = ws - GetCameraPositionWS();
                float dist = length(away);
                // push slightly behind the surface so the line sits cleanly on the outer silhouette
                ws += away / max(dist, 1e-4) * min(0.08, dist * 0.003);
                o.positionCS = TransformWorldToHClip(ws);
                float3 nCS = TransformWorldToHClipDir(TransformObjectToWorldNormal(a.normalOS));
                float2 dir = nCS.xy;
                float len = length(dir);
                dir = len > 1e-5 ? dir / len : float2(0, 0);
                float px = 1.9 * clamp(55.0 / max(o.positionCS.w, 0.01), 0.45, 1.0);
                o.positionCS.xy += dir * px * 2.0 / _ScreenParams.xy * o.positionCS.w;
                o.depth = o.positionCS.w;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(i.depth - 1.2);
                half vis = saturate(_BaseColor.a * 2.6);
                // deep saturated version of the ghost's hue (deep sapphire for cyan, rich crimson for red)
                half3 ink = _BaseColor.rgb * 0.24 + half3(0.02, 0.03, 0.06);
                return half4(ink, vis * 0.82);
            }
            ENDHLSL
        }

        // 3. Sculpted tinted hologram glass: 3D form shading, blueprint contour ribs, Fresnel glow, and nose-to-tail scan wave.
        Pass
        {
            Name "GhostGlow"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Fill, _GlowPower, _RimEdge;
                float _SweepSpeed;
            CBUFFER_END

            float4 _ToonSunDir;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float along : TEXCOORD2;    // metres along the aircraft, nose to tail
                float across : TEXCOORD3;   // metres across the wingspan
            };

            Varyings vert(Attributes a)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(a.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                float3 fwd = normalize(UNITY_MATRIX_M._m02_m12_m22);
                float3 right = normalize(UNITY_MATRIX_M._m00_m10_m20);
                o.along = dot(o.positionWS, fwd);
                o.across = dot(o.positionWS, right);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                float3 sunDir = dot(_ToonSunDir.xyz, _ToonSunDir.xyz) > 0.01 ? normalize(_ToonSunDir.xyz) : normalize(float3(0.4, 0.7, 0.3));
                half facing = saturate(abs(dot(n, v)));
                half rim = 1.0 - facing;

                // 3D form readability: clear bright upper wing/spine vs deeper shaded underside so bank & pitch read immediately
                half upLight = saturate(n.y * 0.55 + 0.5);
                half sunLight = saturate(dot(n, sunDir) * 0.5 + 0.5);
                half form = smoothstep(0.28, 0.74, lerp(upLight, sunLight, 0.45));

                // crisp Fresnel silhouette glow and anti-aliased bright inner rim
                half glow = pow(rim, max(_GlowPower, 1.5));
                half wRim = max(fwidth(rim), 0.02);
                half rimLine = smoothstep(_RimEdge - wRim, _RimEdge + wRim, rim) * saturate(1.4 - fwidth(rim) * 5.0);

                // fine aerodynamic blueprint station ribs (fade smoothly when smaller than a couple pixels so nothing shimmers)
                float ribCoord = i.along * 0.58;
                float ribFw = max(fwidth(ribCoord), 1e-4);
                float ribDist = abs(frac(ribCoord) - 0.5);
                half rib = (1.0 - smoothstep(0.035 - ribFw, 0.055 + ribFw, ribDist)) * (1.0 - smoothstep(0.14, 0.34, ribFw));

                // subtle spanwise wing spar rib (fainter than fuselage stations)
                float sparCoord = i.across * 0.45;
                float sparFw = max(fwidth(sparCoord), 1e-4);
                float sparDist = abs(frac(sparCoord) - 0.5);
                half spar = (1.0 - smoothstep(0.03 - sparFw, 0.05 + sparFw, sparDist)) * (1.0 - smoothstep(0.14, 0.34, sparFw)) * 0.45;

                // smooth holographic scan pulse sweeping nose to tail with a crisp front edge
                float pulsePhase = frac(i.along * 0.055 - _Time.y * _SweepSpeed);
                half sweep = exp(-pow((pulsePhase - 0.5) * 11.0, 2.0)) * 0.55;

                // glass colour: saturated deep-core hue on underside, rich luminous crystal on sunlit top, vivid rim
                half3 deepCol = _BaseColor.rgb * 0.44 + half3(0.015, 0.02, 0.04);
                half3 topCol = _BaseColor.rgb * 1.10 + half3(0.03, 0.04, 0.05);
                half3 col = lerp(deepCol, topCol, form);
                half3 hiCol = lerp(_BaseColor.rgb * 1.42 + half3(0.14, 0.14, 0.16), half3(1.0, 0.99, 0.97), 0.20);
                col = lerp(col, hiCol, saturate(glow * 0.68 + rimLine * 0.85 + sweep * 0.55 + (rib + spar) * 0.42));

                // crisp glass alpha: airy through the core so the world breathes through, strong and crisp at the edges
                half vis = saturate(_BaseColor.a * 2.5);
                half coreAlpha = lerp(0.26, 0.42, _Fill) * lerp(0.84, 1.04, form);
                half alpha = saturate((coreAlpha + glow * 0.48 + rimLine * 0.44 + (rib + spar) * 0.24 + sweep * 0.22) * vis);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
