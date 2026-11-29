// The haze round the toon clouds (ToonCloud.shader): every puff drawn again, bigger (_HazeGrow) and see-through, a soft
// glow of the bank's own light that feathers its outline into the sky, hangs as a mist under its base and between
// neighbouring towers, and melts far banks into the air. Drawn after everything solid (and the sea), tested against the
// clouds' depth but writing none, so it shows round a bank and in its gaps, never over a nearer one. A cirrus streak is
// only this: a long soft wisp. Same vertex layout and properties as ToonCloud (ToonCloudCore.hlsl).
Shader "Ooda/ToonCloudHaze"
{
    Properties
    {
        _FogAmount ("How much the fog takes it", Range(0, 1)) = 0.7
        _Still ("Stand still (no drift, always grown)", Float) = 0
        _NearFill ("A puff thins away past this much of the screen's height", Float) = 0.6
        _Billow ("How much each puff's own roundness shows (little: the bank is one form)", Range(0, 2)) = 0.08
        _Mass ("How much the bank's shape does", Range(0, 2)) = 1
        _Brush ("A broad brush wobble across the bank", Range(0, 0.5)) = 0.08
        _Soft ("Softness of the tones' edges", Range(0.001, 0.3)) = 0.12
        _Round ("How deep a puff is, in radii (its depth written as a ball's)", Range(0, 1.5)) = 0.9
        _Far ("Distance (m) at which a bank has stepped all the way back", Float) = 15000
        _Haze ("The haze's strength round each puff (ToonCloudHaze)", Range(0, 1)) = 0.3
        _HazeGrow ("How far out the haze reaches, in radii", Range(1, 3)) = 1.8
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
                if (i.k.x > 3.5) discard;
                int k = (int)round(i.k.x);
                float rr = length(i.c.xy);
                // thickest just inside the puff's edge, feathering away to nothing at the haze's reach
                float a = 1.0 - smoothstep(0.6, _HazeGrow, rr);
                a *= a;
                // under the base it hangs on as a thinner mist, fading out a puff's radius down
                float R = max(i.e.z, 1.0);
                a *= lerp(0.6, 1.0, smoothstep(i.d.x - R * 0.9, i.d.x + R * 0.3, i.w.y));
                a *= _Haze * (k == 2 ? 3.0 : 1.0) * saturate(i.d.w * 1.5);
                if (a < 0.004) discard;
                half3 col = CloudTone(i, i.w.xyz, float3(0, 0, 0), k);
                // (the haze is the bank's light scattered in the air: paler, a little toward the sky's horizon)
                col = lerp(col, _KindLit[k].rgb, 0.25);
                col = lerp(col, unity_FogColor.rgb, 0.15);
                return half4(Fogged(col, i.w), saturate(a));
            }
            ENDHLSL
        }
    }
}
