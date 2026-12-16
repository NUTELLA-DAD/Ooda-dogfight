// The see-through part of the toon clouds (ToonCloud.shader): every puff drawn again, bigger (_HazeGrow), pushed back
// behind its bank and alpha-blended after everything solid (and the sea), tested against the clouds' depth but writing
// none, so it shows only past a bank's outline: soft edges, thin horizontal shreds trailing under a bank's base,
// and the cirrus, which is only this, thin tapered streaks with a few flecks off them. Dropped for a puff that has thinned
// away up close and while you are deep in cloud. Same vertex layout and properties as ToonCloud (ToonCloudCore.hlsl).
Shader "Ooda/ToonCloudHaze"
{
    Properties
    {
        _FogAmount ("How much the fog takes it", Range(0, 1)) = 0.7
        _Still ("Stand still (no drift, always grown)", Float) = 0
        _NearFill ("A puff thins away past this much of the screen's height", Float) = 0.6
        _Billow ("How much each billow models the light", Range(0, 2)) = 1
        _Mass ("How much the bank's shape does", Range(0, 2)) = 1
        _Brush ("Brush wobble on the tones' edges", Range(0, 0.5)) = 0.1
        _Soft ("Softness of the tones' edges", Range(0.001, 0.3)) = 0.045
        _Round ("How deep a puff is, in radii (its depth written as a ball's)", Range(0, 1.5)) = 0.9
        _Far ("Distance (m) at which a bank has stepped all the way back", Float) = 15000
        _Haze ("The haze's strength round each puff (ToonCloudHaze)", Range(0, 1)) = 0.45
        _HazeGrow ("How far out the haze reaches, in radii", Range(1, 3)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+1" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        HLSLINCLUDE
        #include "ToonCloudCore.hlsl"
        ENDHLSL

        Pass
        {
            Name "CloudHaze"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            Varyings vert(Attributes a)
            {
                Varyings o = Build(a, _HazeGrow, 1.2);
                // (no haze for a puff that has thinned away up close, nor any while you are deep in cloud: those quads
                // would fill the screen for nothing, so they are dropped before they are drawn)
                if (o.d.w < 0.02 || _Haze < 0.001 || a.uv1.w > 3.5) o.positionCS = float4(0, 0, -2, 1);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                int k = (int)round(i.k.x);
                float rr = length(i.c.xy);
                float3 p = i.w.xyz;
                half3 lit = _KindLit[k].rgb, shade = _KindShade[k].rgb;
                float a;
                if (k == 2)
                {
                    // cirrus: a thin streak, tapered at both ends and gently bent, with a few flecks off it
                    float2 uv = i.c.xy / _HazeGrow;
                    float mid = 0.2 * sin(uv.x * 2.3 + i.c.w * 5.0);
                    float thick = 0.24 * saturate(1.0 - uv.x * uv.x);
                    a = 1.0 - smoothstep(thick * 0.5, thick, abs(uv.y - mid));
                    float fl = Noise(float2(uv.x * 9.0 + i.c.w * 13.0, uv.y * 4.0));
                    a = max(a, step(0.78, fl) * (1.0 - smoothstep(0.05, 0.3, abs(uv.y - mid - 0.22))) * 0.85);
                    a *= 0.6 * step(0.62, frac(i.c.w * 1.37));   // (not every puff of a streak draws one)
                    return half4(Fogged(lerp(lit, shade, 0.15), i.w), saturate(a * saturate(i.d.w * 1.5)));
                }
                // torn wisps: ragged horizontal shreds trailing off a bank's base, at its sides and under its
                // base (drawn behind it, so they show only past its outline)
                float H = max(i.d.y - i.e.x, 1.0);
                float h = (p.y - i.e.x) / H;
                float low = 1.0 - smoothstep(-0.04, 0.1, h);
                float S = clamp(H * 0.13, 90.0, 400.0);
                float2 sp = float2((p.x * 0.8 + p.z * 0.6) / (S * 4.5), p.y / (S * 0.22));
                float n = Noise(sp) * 0.6 + Noise(sp * 2.1 + 5.0) * 0.4;
                a = smoothstep(0.64, 0.78, n) * low * (1.0 - smoothstep(1.15, _HazeGrow, rr)) * _Haze * saturate(i.d.w * 1.5);
                // (a shred only a few pixels tall reads as a scanline smeared across the towers, not a wisp: they fade
                // out as they shrink, so the far banks keep clean bases)
                a *= smoothstep(6.0, 16.0, S * 0.22 / max(i.k.z, 1e-3));
                // A translucent fringe softens the cutout even without MSAA. Keep it
                // above the bank floor and let the existing wisps trail below that.
                if (rr < CloudRadius + EdgeVariation * 0.5 + FeatherWidth && p.y > i.d.x)
                {
                    float gap = rr - CloudEdge(i);
                    float veil = 1.0 - smoothstep(0.0, FeatherWidth, gap);
                    veil *= smoothstep(0.0, FeatherWidth * i.e.z + 0.01, p.y - i.d.x);
                    a = max(a, veil * BillowShow(i) * FeatherOpacity * _Haze * i.d.w);
                }
                if (a < 0.01) discard;
                half3 col = lerp(CloudTone(i, p, float3(0, 0, 0), k), shade, 0.35);
                return half4(Fogged(col, i.w), saturate(a));
            }
            ENDHLSL
        }
    }
}
