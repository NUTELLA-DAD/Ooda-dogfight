// The toon clouds (ToonSky.cs, CloudScape.cs), painted like the cumulus of a hand-painted animated sky: big soft heaps
// with warm white tops, cool blue-grey undersides and no ink line, each bank one flowing form. Each puff is a quad that the
// vertex shader turns to face the camera; the fragment cuts it into a round, softly bumped puff over a level, hand-wavy
// base and treats it as the front of a ball: it writes the ball's depth, so the puffs of a bank sink into one another,
// and it is shaded by the bank's shape and height (CloudTone, ToonCloudCore.hlsl) with only a trace of the puff's own
// roundness, so the puffs flow together with no seam or crease between them. Far banks melt into the air, and
// ToonCloudHaze.shader draws every puff again as a soft glow round the bank (a second material on the same mesh).
//
// Kinds of cloud (uv1.w), each with its own palette (globals set by ToonSky.cs) and its own life:
//   0 cumulus: the fair-weather heaps of the middle heights;
//   1 storm: dark towers with an anvil, lightning flashing in them now and then;
//   2 cirrus: high, thin, pink-shaded streaks, racing in the high wind;
//   3 low cloud: flat grey-lavender banks hugging the valleys;
//   4 rain: a shaft of slanting toon streaks under a storm (and the lightning bolt when it flashes).
// Every bank rides the wind across a stretch of sky: it swells out of nothing at one end, drifts, and dissolves at the
// other, its puffs coming and going a little out of step; every puff billows slowly as it goes.
// With _Still on (the cloud sea's own material, CloudScape.cs) the banks stay put, fully grown: they billow but neither
// drift nor come and go, so a cloud you steer for is still there when you reach it. _NearFill is how much of the screen's
// height a puff may fill before it thins away (0.6; the cloud sea lets its towers loom bigger, so you can fly right up to
// one before you are in it).
// Opaque (cut out, depth written), so it sorts against the world and the smoke on its own.
Shader "Ooda/ToonCloud"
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
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        HLSLINCLUDE
        #include "ToonCloudCore.hlsl"
        ENDHLSL

        // the puff, painted as part of its bank: one mass lit from the sun, warm white tops over cool shaded undersides
        Pass
        {
            Name "CloudFill"
            Tags { "LightMode" = "UniversalForward" }
            // (marks itself in the stencil, so the full-screen ink on the land (Ink.shader) leaves it alone)
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 4.5
            // (the ball's front is only ever nearer than the card: the depth test can still throw pixels out early)
            #if UNITY_REVERSED_Z
                #define CLOUD_DEPTH SV_DepthGreaterEqual
            #else
                #define CLOUD_DEPTH SV_DepthLessEqual
            #endif
            Varyings vert(Attributes a) { return Build(a, 1.0, 0.0); }
            half4 frag(Varyings i, out float depth : CLOUD_DEPTH) : SV_Target
            {
                depth = i.positionCS.z;
                if (i.k.x > 3.5) return Rain(i);
                float2 uv = i.c.xy;
                float edge = Lobe(uv, i.c.w, i.d.z);
                float rr = length(uv) / edge;
                int k = (int)round(i.k.x);
                // (a cirrus streak is all haze: soft wisps, not a stack of plates)
                if (rr > 1.0 || k == 2) discard;
                // the base: level, but drawn by hand (a slow wave along it that the puffs of one bank share)
                float H = max(i.d.y - i.d.x, 1.0);
                float wave = (sin(i.w.x * 7.0 / H + i.k.w * 40.0) + sin(i.w.z * 9.0 / H + i.k.w * 17.0)) * 0.025 * H;
                if (i.w.y < i.d.x + wave) discard;
                Dither(i.positionCS, i.d.w);

                // the puff as the front of a ball: its depth (so the puffs sink into one another), and the point on it
                float nz = sqrt(saturate(1.0 - rr * rr));
                float3 pv = TransformWorldToView(i.w.xyz);
                pv.z += i.c.z * nz;
                float4 hc = TransformWViewToHClip(pv);
                depth = hc.z / hc.w;
                float3 nv = float3(uv / edge, nz);
                float3 nw = UNITY_MATRIX_V[0].xyz * nv.x + UNITY_MATRIX_V[1].xyz * nv.y + UNITY_MATRIX_V[2].xyz * nv.z;
                float3 p = mul(UNITY_MATRIX_I_V, float4(pv, 1.0)).xyz;
                return half4(Fogged(CloudTone(i, p, nw, k), i.w), 1);
            }
            ENDHLSL
        }
    }
}
