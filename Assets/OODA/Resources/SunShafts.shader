// The sun's light spilling round the mountains (SunShafts): a warm veil over the picture toward the sun, cut into shafts
// by whatever stands in front of it. Each pixel looks along the line to the sun on the screen and counts how much of it is
// open sky. Drawn as one full-screen triangle by Scripts/Fx/SunShafts.cs, after the clouds, only while the sun is near the
// picture.
Shader "Ooda/SunShafts"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off ZTest Always Cull Off
            Blend One OneMinusSrcColor      // (a screen: it lifts the darks and never burns out the sky)
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            static const int Taps = 14;
            static const float Reach = 0.85;        // how far of the way to the sun a pixel looks
            float4 _ToonSunDir;
            half4 _SunShaftColor;                   // rgb: the light, a: how strong (set by SunShafts.cs)

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; nointerpolation float2 sunUV : TEXCOORD0; };

            Varyings vert(Attributes a)
            {
                Varyings o;
                o.positionCS = float4(a.positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1);
                float4 cs = TransformWorldToHClip(GetCameraPositionWS() + normalize(_ToonSunDir.xyz) * 1000.0);
                float4 sp = ComputeScreenPos(cs);
                o.sunUV = sp.xy / max(sp.w, 1e-3);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.positionCS.xy / _ScaledScreenParams.xy;
                float2 toSun = i.sunUV - uv;
                float jitter = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                half open = 0, all = 0;
                [loop]
                for (int k = 0; k < Taps; k++)
                {
                    float t = (k + jitter) / Taps;
                    float2 at = uv + toSun * (t * Reach);
                    half w = 1.0 - 0.6 * t;
                    bool off = any(at < 0.0) || any(at > 1.0);
                    float raw = SampleSceneDepth(saturate(at));
                #if UNITY_REVERSED_Z
                    bool sky = raw <= 1e-6;
                #else
                    bool sky = raw >= 1.0 - 1e-6;
                #endif
                    open += w * ((off || sky) ? 1.0 : 0.0);
                    all += w;
                }
                open /= max(all, 1e-3);
                float2 d = toSun * float2(_ScaledScreenParams.x / _ScaledScreenParams.y, 1.0);
                half near = exp(-dot(d, d) * 1.5);
                half glow = open * open * near * _SunShaftColor.a;
                return half4(_SunShaftColor.rgb * glow, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
