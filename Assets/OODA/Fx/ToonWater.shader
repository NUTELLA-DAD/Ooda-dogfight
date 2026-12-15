// The water in the toon look (ToonWater): the lakes, the river and the sea. It reads the depth of the ground under it
// (the camera's depth texture), so the shore is drawn where the water really meets the ground: clear shallows that show
// the bed, a turquoise middle and a deep blue in flat bands, a white foam line along the shore that wobbles and laps, and
// a second line that comes and goes a little way out. The river runs: streaks of light and white flecks travel along its
// flow (the mesh's second UV: direction times speed), turning to white water where it drops fast. The still water
// glints in the sun from moving ripples. Shadows fall on it in the shade tint, like the land.
Shader "Ooda/ToonWater"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.50, 0.90, 0.84, 1)
        _Mid ("Middle", Color) = (0.20, 0.75, 0.78, 1)
        _Deep ("Deep", Color) = (0.12, 0.54, 0.66, 1)
        _DeepDepth ("Deep from, m", Float) = 14
        _ShallowAlpha ("Clearness of the shallows", Range(0, 1)) = 0.35
        _Foam ("Foam", Color) = (0.97, 1.0, 1.0, 1)
        _FoamWidth ("Shore foam width, m of depth", Float) = 1.8
        _Ripple ("Ripple size, m", Float) = 14
        _FlowSpeed ("Flow speed, m/s at speed 1", Float) = 2.5
        [Toggle] _FlowOn ("Flows (off for the sea, whose mesh's UVs are not a flow)", Float) = 1
        _Streak ("Streak strength", Range(0, 1)) = 0.6
        _GlintStrength ("Sun glint", Range(0, 3)) = 1.2
        _ShadeColor ("Shade tint", Color) = (0.56, 0.60, 0.78, 1)

        // (so code that sets a Lit material's colour or texture finds somewhere to put it)
        [HideInInspector] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _BaseMap ("Base Map", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "LandNoise.hlsl"
            #include "ToonAtmosphere.hlsl"
            #include "ToonPaint.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Shallow, _Mid, _Deep, _Foam, _ShadeColor, _BaseColor;
                float _DeepDepth, _ShallowAlpha, _FoamWidth, _Ripple, _FlowSpeed, _Streak, _GlintStrength, _FlowOn;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 flow : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 flow : TEXCOORD1; float eye : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings vert(Attributes a)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(a.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.eye = -TransformWorldToView(o.positionWS).z;
                o.flow = a.flow * _FlowOn;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // a ripple's height field, and the slope of it, for the glints
            float Ripples(float2 p, float t) { return LandNoise(p + float2(t * 0.11, t * 0.07)) + LandNoise(p * 1.9 - float2(t * 0.09, -t * 0.13)) * 0.5; }

            // The open sea's wave marks: one short curved stroke to a cell (in under half of them), lying across the wind,
            // that swells, drifts downwind and fades, then comes up somewhere else. Shown while a stroke is a few pixels long.
            float SeaMarks(float2 p, float cell, float px, float t)
            {
                float2 wind = float2(0.8, 0.6);
                float2 g = float2(dot(p, float2(-wind.y, wind.x)), dot(p, wind) - t * cell * 0.05) / cell;
                float w = px / cell;
                float2 id = floor(g), f = frac(g) - 0.5;
                float2 h0 = PaintHash2(id);
                float life = t * (0.10 + 0.06 * h0.x) + h0.y * 7.0;
                float2 h = PaintHash2(id + floor(life) * 13.0);                       // (a new place each time it comes up)
                float age = frac(life);
                float len = lerp(0.30, 0.62, h.x) * sin(age * 3.14159);
                float2 d = f - (h - 0.5) * 0.3;
                d.y += d.x * d.x * 1.6 - 0.04;                                         // (bowed: a crest's arc)
                float dist = PaintSegment(d + float2(len * 0.5, 0), float2(max(len, 1e-3), 0));
                float thick = 0.034 * saturate(1.0 - abs(d.x) / max(len * 0.5, 1e-3)) + 0.004;
                float cover = 1.0 - smoothstep(thick - w, thick + w, dist);
                return cover * step(0.56, frac(h.x * 5.7 + h.y * 3.1)) * (1.0 - smoothstep(0.05, 0.14, w)) * smoothstep(0.0, 0.2, len);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float t = _Time.y;
                float3 V = normalize(GetWorldSpaceViewDir(p));

                // how deep the water is here: the ground behind it along the view, made vertical
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float ground = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float depth = max(ground - i.eye, 0) * max(abs(V.y), 0.08);

                // the flow: direction and speed (0 still, 1 a calm river, 3 rapids)
                float speed = length(i.flow);
                float2 dir = speed > 1e-3 ? i.flow / speed : float2(0.6, 0.8);
                float2 q = float2(dot(p.xz, dir), dot(p.xz, float2(-dir.y, dir.x)));   // along and across the flow
                float run = q.x - t * _FlowSpeed * max(speed, 0.15);

                // depth bands, their edges wobbling with the water's surface
                float wob = (LandNoise(p.xz / 9 + float2(run * 0.02, 0)) - 0.5) * 0.14;
                float d = depth / _DeepDepth + wob;
                // Porco Rosso Adriatic / Alpine lake palette: luminous aquamarine shallows, vivid cerulean mid, rich sapphire-teal deep
                bool isSea = _FlowOn < 0.5;
                half3 shallowCol = lerp(_Shallow.rgb, isSea ? half3(0.42, 0.89, 0.86) : half3(0.48, 0.90, 0.84), _ToonGhibli);
                half3 midCol     = lerp(_Mid.rgb,     isSea ? half3(0.13, 0.66, 0.78) : half3(0.16, 0.71, 0.80), _ToonGhibli);
                half3 deepCol    = lerp(_Deep.rgb,    isSea ? half3(0.08, 0.36, 0.64) : half3(0.11, 0.51, 0.70), _ToonGhibli);
                half3 col = shallowCol;
                col = lerp(col, midCol, smoothstep(0.14, 0.24, d));
                col = lerp(col, deepCol, smoothstep(0.50, 0.68, d));
                half alpha = lerp(_ShallowAlpha, 1, smoothstep(0.0, 0.3, d));

                // the open sea & alpine lakes: painterly drifting light/dark swells (soft brushed ribbons instead of repetitive boomerangs)
                float pxm = max(length(ddx(p.xz)), length(ddy(p.xz)));   // metres a pixel covers
                half sea = (1 - step(0.5, _FlowOn)) * smoothstep(0.58, 1.05, depth / _DeepDepth) * _ToonPaintOn();
                half lake = step(0.5, _FlowOn) * (1 - smoothstep(0.05, 0.35, speed)) * smoothstep(0.25, 0.75, depth / _DeepDepth) * _ToonPaintOn();
                half crest = 0;
                {
                    float2 drift = float2(0.8, 0.6) * t;
                    float big = PaintDabs(p.xz + drift * 3.0, 1200.0, pxm);
                    float mid = PaintDabs(p.xz + 311.0 + drift * 5.0, 260.0, pxm) * (1.0 - smoothstep(18.0, 55.0, pxm));
                    float tone = clamp(big * 0.7 + mid * 0.55, -1.0, 1.0);
                    half3 swellHi = lerp(half3(1.10, 1.13, 1.06), half3(1.15, 1.21, 1.11), _ToonGhibli);
                    half3 swellLo = lerp(half3(0.87, 0.90, 0.97), half3(0.81, 0.87, 0.98), _ToonGhibli);
                    col *= lerp(half3(1, 1, 1), tone > 0 ? swellHi : swellLo, abs(tone) * saturate(sea + lake * 0.85));
                    // replace chunky isolated crescent blobs in the Ghibli pass with delicate wind-brushed surface ribbons
                    half swell = SeaMarks(p.xz + 71.0, 230.0, pxm, t * 0.55) * lerp(1.0, 0.18, _ToonGhibli);
                    col = lerp(col, lerp(col, midCol, 0.62), swell * sea);
                    crest = SeaMarks(p.xz, 68.0, pxm, t) * sea * lerp(1.0, 0.28, _ToonGhibli);

                    if (_ToonGhibli > 0.5)
                    {
                        // gentle organic domain-warped wind currents gliding across alpine lakes and open Adriatic sea
                        float2 curWarp = (float2(LandNoise(p.xz / 130.0 + 1.7), LandNoise(p.xz / 130.0 + 8.3)) - 0.5) * 1.4;
                        float2 breezeUV = float2(dot(p.xz, float2(0.8, 0.6)) / 180.0 - t * 0.035, dot(p.xz, float2(-0.6, 0.8)) / 42.0) + curWarp;
                        float breeze = LandNoise(breezeUV) * 0.62 + LandNoise(breezeUV * 2.2 + 6.2) * 0.38;
                        half band = smoothstep(0.58, 0.80, breeze) * (1.0 - smoothstep(14.0, 48.0, pxm)) * saturate(sea + lake);
                        col = lerp(col, lerp(col, shallowCol, 0.36), band * 0.24);
                    }
                }

                // the river's streaks: long thin lights drawn along the flow, and white flecks where it runs fast
                half streak = 0;
                float px = fwidth(q.y);   // metres across the flow in a pixel (outside the branch: derivatives need every pixel)
                if (speed > 1e-3)
                {
                    float s1 = LandNoise(float2(run / 22, q.y / 2.2));
                    float s2 = LandNoise(float2((run * 1.3 + 50) / 9, q.y / 1.4 + 7));
                    streak = smoothstep(0.70, 0.73, s1) * _Streak;
                    half white = saturate((speed - 1.2) / 1.5);
                    streak = max(streak, smoothstep(0.62 - 0.22 * white, 0.66 - 0.22 * white, s2) * white);
                    // far off, the fine streaks break up into white noise: fade them to a soft even sheen
                    streak = lerp(streak, 0.08 * _Streak + 0.3 * white, smoothstep(0.3, 1.0, px));
                }

                // the shore: a foam line where the water gets thin, wobbling and lapping in and out, and a second line
                // that swells and fades a little way out
                float lap = 0.5 + 0.5 * sin(t * 0.9 + LandNoise(p.xz / 25) * 6.2832);
                float edge = _FoamWidth * (0.6 + 0.5 * LandNoise(p.xz / 6 + float2(run * 0.05, t * 0.15)) + 0.25 * lap);
                half foam = 1 - smoothstep(edge * 0.85, edge, depth);
                float ring = _FoamWidth * (2.2 + 1.2 * lap);
                foam = max(foam, (1 - smoothstep(0.12, 0.2, abs(depth - ring) / _FoamWidth)) * (1 - lap) * 0.8
                                  * step(0.45, LandNoise(p.xz / 4 + t * 0.1)));

                // light: cool painterly indigo shadows, sky Fresnel sheen, and Miyazaki golden sun-path sparkles
                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                half lit = smoothstep(0.35, 0.65, sun.shadowAttenuation * sun.distanceAttenuation);
                half3 waterShade = lerp(_ShadeColor.rgb * 0.8, half3(0.38, 0.48, 0.74), _ToonGhibli);
                half3 light = lerp(waterShade, half3(1, 1, 1), lit) * saturate(dot(sun.color, half3(0.3, 0.59, 0.11)) / 1.3 + 0.15);
                float2 rp = p.xz / _Ripple + float2(run / _Ripple * 0.5, 0) * step(1e-3, speed);
                float h0 = Ripples(rp, t), hx = Ripples(rp + float2(0.05, 0), t), hz = Ripples(rp + float2(0, 0.05), t);
                half3 N = normalize(half3((h0 - hx) * 2.5, 1, (h0 - hz) * 2.5));
                half3 H = normalize(sun.direction + V);
                half ndh = saturate(dot(N, H));
                half glint = smoothstep(0.985, 0.99, ndh) * lit * _GlintStrength;

                col = col * light;

                if (_ToonGhibli > 0.5)
                {
                    // luminous Fresnel sky reflection across lakes and open sea so water feels glassy and alive
                    half fres = pow(1.0 - saturate(dot(N, V)), 3.2);
                    half3 skyRefl = lerp(half3(0.48, 0.82, 0.98), half3(0.84, 0.96, 1.0), fres);
                    col = lerp(col, skyRefl, fres * (0.26 + 0.24 * lit));

                    // painterly sunlit shimmer ribbon dancing across ripples toward the sun
                    float2 sunDirXZ = normalize(sun.direction.xz + float2(1e-4, 0));
                    float2 sunSide = float2(-sunDirXZ.y, sunDirXZ.x);
                    float2 shimmerCoord = float2(dot(p.xz, sunSide) / 26.0, dot(p.xz, sunDirXZ) / 9.0 - t * 0.65);
                    float shimmerBreak = LandNoise(shimmerCoord) * 0.65 + LandNoise(shimmerCoord * 2.7 + 4.1) * 0.35;
                    half sunPath = smoothstep(0.935, 0.985, ndh) * smoothstep(0.56, 0.72, shimmerBreak) * lit;
                    half3 warmGold = half3(1.18, 1.08, 0.88);
                    col += warmGold * sunPath * 0.55;
                }

                col = lerp(col, _Foam.rgb * light, saturate(max(streak, crest * 0.85)));
                // toward the horizon the sea takes the sky's light: it pales into the air instead of meeting the sky as a dark bar
                half graze = pow(1 - saturate(V.y), 5) * sea * step(1e-6, _ToonAtmoParams.z);
                col = lerp(col, lerp(col, _ToonAtmoColor.rgb * 1.08, 0.55), graze);
                col = lerp(col, _Foam.rgb * lerp(0.88, 1.02, lit), foam);
                col += glint * sun.color * lerp(0.6, 0.85, _ToonGhibli);
                alpha = saturate(max(alpha, max(foam, max(streak, crest))) + glint);

                if (AnyIsNaN(col) || AnyIsInf(col)) col = midCol;
                return half4(MixFog(ToonAtmosphere(col, i.positionWS, 1), i.fog), alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
