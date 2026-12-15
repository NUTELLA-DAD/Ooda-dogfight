// The mountain and grass hill models in the toon look (ToonLandModel). Their Hi3D textures have light and shadow painted
// in, which doubled up with the game's own light and smeared into grey streaks where a copy is stretched taller, so the
// colour here comes from the shape instead: snow on the faces that look up, more of them the higher they are (one snow
// line for every copy); grass on the gentle faces below the tree line; rock everywhere else, in warped horizontal strata
// like a painted cliff. Then the land's toon light (ToonLand.hlsl), so the models and the ground under them match.
// With _VertexColour on (the east lands' ground and monuments, Fx/EastlandScape) the colour is the mesh's own, painted
// per vertex, in two tones by patch; where its alpha is 1 (dressed stone) horizontal courses are cut every _Course metres.
Shader "Ooda/ToonLandModel"
{
    Properties
    {
        [Header(Colours)]
        _GrassA ("Grass", Color) = (0.42, 0.59, 0.25, 1)
        _GrassB ("Grass, second tone", Color) = (0.48, 0.65, 0.29, 1)
        _RockA ("Rock", Color) = (0.56, 0.52, 0.57, 1)
        _RockB ("Rock, second tone", Color) = (0.64, 0.58, 0.56, 1)
        _Snow ("Snow", Color) = (0.84, 0.87, 0.93, 1)
        _TexSnow ("Snow where the model's own texture is white", Range(0, 1)) = 1

        [Header(Where)]
        _SnowLow ("Snow starts, m", Float) = 1500
        _SnowHigh ("Snow on every upward face from, m", Float) = 2700
        _GrassSlope ("Grass on faces flatter than (normal y)", Range(0, 1)) = 0.78
        _GrassHigh ("Grass up to, m", Float) = 1800
        _Strata ("Rock strata thickness, m", Float) = 38
        _Patch ("Patch size, m", Float) = 90

        [Header(Painted per vertex)]
        [ToggleUI] _VertexColour ("Colour from the vertices", Float) = 0
        _Course ("Stone course height, m", Float) = 4
        _PatchFrom ("Two-tone patches from x, m (fading in over 1.2 km)", Float) = -1000000
        _FarLift ("Lift by distance (roads: m up per m away, so the ground's coarser far mesh never cuts through)", Float) = 0

        [Header(Light)]
        _BandEdge ("Terminator (0 = at the horizon of the light)", Range(-1, 1)) = 0.05
        _BandSoft ("Terminator softness", Range(0.001, 0.5)) = 0.04
        _MidBand ("Turning-away step", Range(0, 0.5)) = 0.12
        _ShadeColor ("Shade tint", Color) = (0.56, 0.60, 0.78, 1)
        _LitTint ("Sunlit tint", Color) = (1.0, 0.95, 0.86, 1)
        _Ambient ("Sky light", Range(0, 1.5)) = 0.55

        // (so code that sets a Lit material's texture finds somewhere to put it)
        _BaseMap ("The model's texture (only its white is read, as snow)", 2D) = "black" {}
        [HideInInspector] _MainTex ("Base Map", 2D) = "white" {}
        [HideInInspector] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _GrassA, _GrassB, _RockA, _RockB, _Snow, _ShadeColor, _LitTint;
            float _SnowLow, _SnowHigh, _GrassSlope, _GrassHigh, _Strata, _Patch, _VertexColour, _Course, _PatchFrom, _FarLift;
            half _BandEdge, _BandSoft, _MidBand, _Ambient, _TexSnow;
        CBUFFER_END
        // A ribbon laid on the ground (a road) is raised a little for every metre it is from the eye: never more than a
        // few pixels on the screen, which is all the terrain's far mesh is allowed to be out by.
        float3 LiftFar(float3 ws)
        {
            return ws + float3(0, _FarLift * distance(ws, _WorldSpaceCameraPos), 0);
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
            #include "ToonLand.hlsl"
            #include "ToonAtmosphere.hlsl"
            #include "ToonPaint.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half fog : TEXCOORD2;
                float2 uv : TEXCOORD3; half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes a)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(a); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(a.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(LiftFar(o.positionWS));
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                o.color = a.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 N = normalize(i.normalWS);
                float3 p = i.positionWS;
                float n = LandNoise2(p.xz / _Patch);
                if (_VertexColour > 0.5)
                {
                    // the east lands: the painted colour, a shade lighter or darker by patch (none at the Alps' edge, fading in
                    // past _PatchFrom); dressed stone in courses
                    half3 vc = i.color.rgb * (1 + (step(0.5, n) - 0.5) * 0.07 * saturate((p.x - _PatchFrom) / 1200));
                    // the ground itself (alpha 0.39, Fx/EastlandScape; not the monuments, houses and roads drawn in this
                    // material) is painted like the Alps' (ToonPaint.hlsl): what it is, read from its colour and its slope
                    half ground = saturate(1 - abs(i.color.a - 0.392) * 5);
                    half stone = smoothstep(0.55, 0.85, i.color.a);
                    half hi = max(vc.r, max(vc.g, vc.b)), lo = min(vc.r, min(vc.g, vc.b));
                    half green = saturate((vc.g - max(vc.r, vc.b)) * 7);
                    half red = saturate((vc.r - vc.g - 0.12) * 6);                       // Red Canyon's sandstone
                    half steep = 1 - smoothstep(0.80, 0.93, N.y);
                    half grey = 1 - saturate((hi - lo) * 9);                             // ash, basalt, sea rock
                    half rock = saturate(max(steep, grey) * (1 - green));
                    half sand = (1 - green) * (1 - rock);
                    // red rock: broad warped strata a tone apart down the cliffs, like the Alps' painted rock
                    float strata = frac((p.y + (p.x * 0.16 - p.z * 0.12) * _ToonGhibli) / lerp(26.0, 52.0, _ToonGhibli) + n * 0.9 + LandNoise(p.xz / 340) * 1.6);
                    half band = strata < 0.34 ? 0.89 : strata < 0.62 ? 1.0 : 1.09;
                    vc *= lerp(1, band, red * steep * max(ground, stone));
                    // (no branch on ground: the derivatives below need every pixel)
                    // (the meadow at 0.45 of the Alps' strength: this ground already has its two tones by patch, and the full
                    // dabs on top of them read as camouflage from the air)
                    half3 painted = PaintGround(vc, p, green * ground, 0, rock * ground, 0, sand * ground);
                    half3 calmTint = lerp(half3(0.90, 0.95, 0.84), half3(0.66, 0.79, 0.88), _ToonGhibli);
                    half3 calm = vc * lerp(half3(1, 1, 1), calmTint, green * ground * _ToonPaintOn());
                    if (_ToonGhibli > 0.5)
                    {
                        // deep Kazuo Oga coastal viridian-emerald meadow shift on harbour and eastland hillsides
                        half lime = saturate((calm.g - calm.b) * 1.45);
                        half3 viridian = half3(calm.r * 0.80, calm.g * 0.89, calm.b * 1.28 + calm.g * 0.11);
                        calm = lerp(calm, viridian, green * ground * lime * 0.68);
                    }
                    vc = lerp(painted, calm, 0.55 * green);
                    // broad painterly rock planes on Eastland & Volcano Isle basalt/limestone slopes (no periodic zebra lines)
                    if (_ToonGhibli > 0.5)
                    {
                        float cliffVar = LandNoise2(float2(p.x * 0.68 + p.z * 0.73, p.y * 0.95) / 280.0) * 0.62
                                       + LandNoise2(float2(p.x * 0.52 - p.z * 0.85, p.y * 1.25) / 105.0) * 0.38;
                        half3 cliffCol = vc * lerp(half3(0.80, 0.86, 1.02), half3(1.10, 1.06, 0.99), smoothstep(0.28, 0.72, cliffVar));
                        vc = lerp(vc, cliffCol, rock * (1 - red) * ground * 0.90);
                    }
                    // sand: the wind's ripples, long thin wavering lines across the wind, shown close to
                    float pxm = max(length(ddx(p)), length(ddy(p)));
                    float across = dot(p.xz, float2(0.8, 0.6)) + (LandNoise(p.xz / 55) - 0.5) * 34;
                    float rip = abs(frac(across / 11) - 0.5) * 11;                    // metres from a ripple's line
                    float line0 = (1 - smoothstep(0.6 - pxm, 0.6 + pxm, rip)) * step(0.42, LandNoise(p.xz / 38 + 9.3)) * (1 - smoothstep(1.5, 4.0, pxm));
                    vc *= lerp(1, half3(0.90, 0.87, 0.84), line0 * sand * (1 - red) * ground * _ToonPaintOn());
                    float course = frac(p.y / _Course);
                    vc *= lerp(1, 0.86, stone * step(course, 0.1));
                    half3 vlit = ToonLandLight(vc, p, N);
                    if (AnyIsNaN(vlit) || AnyIsInf(vlit)) vlit = vc * 0.6;
                    return half4(MixFog(ToonAtmosphere(vlit, p, 1), i.fog), 1);
                }
                float up = N.y + (n - 0.5) * 0.18;

                // rock: matched to ToonTerrain's exact painterly slate-granite & warm pearl-limestone planes (zero zebra stripes)
                float strata = frac(p.y / _Strata + n * 1.7 + LandNoise(p.xz / (_Patch * 4)) * 2.3);
                float rockBroad = LandNoise2(float2(p.x * 0.68 + p.z * 0.73, p.y * 0.95) / 360.0);
                float rockMid   = LandNoise2(float2(p.x * 0.52 - p.z * 0.85, p.y * 1.15) / 145.0);
                float rockFine  = LandNoise2(float2(p.x * 0.82 - p.z * 0.57, p.y * 1.35) / 58.0);
                float rockTone  = rockBroad * 0.55 + rockMid * 0.30 + rockFine * 0.15;
                half3 rockA = lerp(_RockA.rgb, half3(0.41, 0.45, 0.56), _ToonGhibli);
                half3 rockMidCol = half3(0.55, 0.56, 0.60);
                half3 rockB = lerp(_RockB.rgb, half3(0.66, 0.64, 0.61), _ToonGhibli);
                half3 col = lerp(rockA, rockB, step(0.55, strata));
                if (_ToonGhibli > 0.5)
                {
                    col = lerp(rockA, rockMidCol, smoothstep(0.28, 0.56, rockTone));
                    col = lerp(col, rockB, smoothstep(0.56, 0.80, rockTone));
                }

                // grass on the gentle faces low down, in two calm viridian tones matching the valley meadows
                half grass = smoothstep(_GrassSlope - 0.04, _GrassSlope + 0.04, up) * (1 - smoothstep(_GrassHigh - 100, _GrassHigh + 100, p.y + (n - 0.5) * 180));
                half3 grassA = lerp(_GrassA.rgb, half3(0.26, 0.47, 0.31), _ToonGhibli);
                half3 grassB = lerp(_GrassB.rgb, half3(0.33, 0.55, 0.34), _ToonGhibli);
                col = lerp(col, lerp(grassA, grassB, step(0.5, n)), grass);

                // snow strictly above the alpine snow line: matches ToonTerrain's exact elevation curve
                float snowAlt = p.y + (LandNoise2(p.xz / 240.0) - 0.5) * 280.0 + (rockMid - 0.5) * 140.0;
                float high = saturate((snowAlt - _SnowLow) / max(_SnowHigh - _SnowLow, 1));
                float need = lerp(0.86, 0.34, high);
                half snow = smoothstep(need - 0.05, need + 0.05, up) * smoothstep(_SnowLow - 120.0, _SnowLow + 140.0, snowAlt);
                // gate the model's baked snow texture by world altitude so snowfields only appear above the real snowline
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float texSnowGate = smoothstep(_SnowLow - 120.0, _SnowLow + 220.0, snowAlt);
                snow = max(snow, _TexSnow * texSnowGate * smoothstep(0.58, 0.70, min(tex.r, min(tex.g, tex.b))));
                // keep sunlit snow gently below white clip so mountain ridges retain sculpted facets in direct sun
                half3 snowCol = lerp(_Snow.rgb, half3(0.82, 0.86, 0.93), _ToonGhibli);
                col = lerp(col, snowCol, snow);
                // painted gouache dabs and rock planes (ToonPaint.hlsl), so peaks and ridges read like one painted backdrop
                col = PaintGround(col, p, grass * (1 - snow), 0, (1 - grass) * (1 - snow) * _ToonGhibli, snow, 0);

                half3 lit = ToonLandLight(col, p, N);
                if (AnyIsNaN(lit) || AnyIsInf(lit)) lit = col * 0.6;
                return half4(MixFog(ToonAtmosphere(lit, p, 1), i.fog), 1);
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
                float3 ws = TransformObjectToWorld(a.positionOS.xyz);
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
            float4 vert(Attributes a) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(a); return TransformWorldToHClip(LiftFar(TransformObjectToWorld(a.positionOS.xyz))); }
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
                o.positionCS = TransformWorldToHClip(LiftFar(TransformObjectToWorld(a.positionOS.xyz)));
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
