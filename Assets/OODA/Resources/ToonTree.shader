// The island's trees in the storybook look (ToonTree), drawn by Scripts/Fx/Forest.cs, which also makes their meshes.
// They were on URP's Lit, so they took neither the land's painted light nor its air, and stood dark and grey against a
// hazy hillside. Here they are lit by the same code as the ground (Fx/ToonLand.hlsl): warm where the sun strikes, cobalt
// in shade, under the clouds' shadows, and going blue with distance.
// The mesh carries the painting in its vertex colours: r how far up the tree (0 to 1), g how open to the sky (1 at a
// tier's tips, dark up under the tier above), b 1 on the trunk. Each tree is a shade of its own, by where it stands, and
// neighbours lean the same way, so a wood is a few big masses of colour and not an even speckle.
Shader "Ooda/ToonTree"
{
    Properties
    {
        _LeafLow ("Leaves, low and inside", Color) = (0.05, 0.21, 0.15, 1)
        _LeafHigh ("Leaves, tips and crown", Color) = (0.20, 0.47, 0.17, 1)
        _LeafAlt ("A second green some stands lean to", Color) = (0.10, 0.36, 0.22, 1)
        _Trunk ("Trunk", Color) = (0.34, 0.21, 0.13, 1)
        _Vary ("How much one tree differs from the next", Range(0, 0.5)) = 0.16

        [Header(Light)]
        _BandEdge ("Terminator", Range(-1, 1)) = 0.05
        _BandSoft ("Terminator softness", Range(0.001, 0.5)) = 0.05
        _MidBand ("Turning-away step", Range(0, 0.5)) = 0.12
        _ShadeColor ("Shade tint", Color) = (0.56, 0.60, 0.78, 1)
        _LitTint ("Sunlit tint", Color) = (1.0, 0.97, 0.90, 1)
        _Ambient ("Sky light", Range(0, 1.5)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _LeafLow, _LeafHigh, _LeafAlt, _Trunk, _ShadeColor, _LitTint;
            half _Vary, _BandEdge, _BandSoft, _MidBand, _Ambient;
        CBUFFER_END
        #include "../Fx/LandNoise.hlsl"
        // Old stands and young ones: a tree's size goes mostly by where it stands (so a wood's top rolls) and a little by
        // itself. Every pass must use this, or a tree and its shadow would not match.
        float3 TreeWS(float3 positionOS)
        {
            float3 foot = TransformObjectToWorld(float3(0, 0, 0));
            float size = lerp(0.70, 1.42, saturate(smoothstep(0.2, 0.8, LandNoise(foot.xz / 150.0)) * 0.6 + LandHash(floor(foot.xz) + 7.5) * 0.4));
            return foot + (TransformObjectToWorld(positionOS) - foot) * size;
        }
        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "../Fx/ToonLand.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half fog : TEXCOORD2;
                half3 leaf : TEXCOORD3; half open : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes a)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(a); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TreeWS(a.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                // the tree's own colour, worked out per vertex: where it stands picks its stand's green and its own shade
                float2 at = TransformObjectToWorld(float3(0, 0, 0)).xz;
                half stand = smoothstep(0.35, 0.65, LandNoise(at / 260.0));
                half own = LandHash(floor(at) + 0.5) - 0.5;
                half3 high = lerp(_LeafHigh.rgb, _LeafAlt.rgb, stand);
                half3 leaf = lerp(_LeafLow.rgb, high, saturate(a.color.r * 0.55 + a.color.g * 0.62));
                leaf *= 1.0 + own * 2.0 * _Vary;
                o.leaf = lerp(leaf, _Trunk.rgb, a.color.b);
                o.open = a.color.g;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half ao = saturate(0.48 + i.open * 0.58);
                half3 col = ToonLandLightEx(i.leaf, i.positionWS, normalize(i.normalWS), ao, 0.0, 0.85);
                // the sun behind a tree shines through its needles: a warm, bright edge on a wood seen against the light
                Light sun = GetMainLight();
                half3 look = normalize(i.positionWS - GetCameraPositionWS());
                half through = pow(saturate(dot(look, sun.direction) * 0.5 + 0.5), 5.0) * i.open;
                col += i.leaf * sun.color * half3(0.95, 0.90, 0.45) * (through * 0.42 * ToonCloudShadow(i.positionWS, sun.direction));
                if (AnyIsNaN(col) || AnyIsInf(col)) col = i.leaf * 0.6;
                return half4(MixFog(ToonAtmosphere(col, i.positionWS, 1), i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(Attributes a) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(a);
                float3 ws = TreeWS(a.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(a.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 toLight = normalize(_LightPosition - ws);
            #else
                float3 toLight = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, n, toLight));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(Attributes a) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(a); return TransformWorldToHClip(TreeWS(a.positionOS.xyz)); }
            half4 frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes a)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(a);
                o.positionCS = TransformWorldToHClip(TreeWS(a.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
