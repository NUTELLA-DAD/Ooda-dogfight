// The ground in the toon look (ToonTerrain), in place of URP's Terrain Lit. All eight ground layers in one pass: the
// layers' weights come from the terrain's two splat maps (bound by the build as _Ctrl0 and _Ctrl1, so the terrain draws
// once, with no add pass), are nudged by a world-space noise and sharpened, so where meadow meets forest floor or rock
// the edge is a crisp, wobbly painted line instead of a 20 m blur; then the land's toon light (ToonLand.hlsl).
// It draws instanced (the terrain's drawInstanced): the patch's vertices are placed from the heightmap here.
Shader "Ooda/ToonTerrain"
{
    Properties
    {
        [NoScaleOffset] _Ctrl0 ("Splat 0-3", 2D) = "red" {}
        [NoScaleOffset] _Ctrl1 ("Splat 4-7", 2D) = "black" {}
        _Lay0 ("Layer 0", 2D) = "grey" {}
        _Lay1 ("Layer 1", 2D) = "grey" {}
        _Lay2 ("Layer 2", 2D) = "grey" {}
        _Lay3 ("Layer 3", 2D) = "grey" {}
        _Lay4 ("Layer 4", 2D) = "grey" {}
        _Lay5 ("Layer 5", 2D) = "grey" {}
        _Lay6 ("Layer 6", 2D) = "grey" {}
        _Lay7 ("Layer 7", 2D) = "grey" {}
        _Tile0123 ("Tile sizes, m (layers 0-3)", Vector) = (80, 80, 120, 120)
        _Tile4567 ("Tile sizes, m (layers 4-7)", Vector) = (480, 60, 480, 480)

        [Header(Edges between layers)]
        _Break ("Edge wobble", Range(0, 1)) = 0.35
        _BreakScale ("Wobble size, m", Range(5, 400)) = 60
        _Sharp ("Edge sharpness", Range(1, 16)) = 6
        _Macro ("Painted patch size, m", Range(50, 3000)) = 450

        [Header(Light)]
        _BandEdge ("Terminator (0 = at the horizon of the light)", Range(-1, 1)) = 0.05
        _BandSoft ("Terminator softness", Range(0.001, 0.5)) = 0.05
        _MidBand ("Turning-away step", Range(0, 0.5)) = 0.12
        _ShadeColor ("Shade tint", Color) = (0.56, 0.60, 0.78, 1)
        _LitTint ("Sunlit tint", Color) = (1.0, 0.97, 0.90, 1)
        _Ambient ("Sky light", Range(0, 1.5)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-100" "RenderPipeline" = "UniversalPipeline" "TerrainCompatible" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Lay0_ST, _Lay1_ST, _Lay2_ST, _Lay3_ST, _Lay4_ST, _Lay5_ST, _Lay6_ST, _Lay7_ST;
            float4 _Tile0123, _Tile4567;
            half4 _ShadeColor, _LitTint;
            half _Break, _BreakScale, _Sharp, _Macro, _BandEdge, _BandSoft, _MidBand, _Ambient;
        CBUFFER_END

        // what the terrain sets for an instanced patch (as URP's own terrain shader reads them)
        #ifdef UNITY_INSTANCING_ENABLED
            TEXTURE2D(_TerrainHeightmapTexture);
            TEXTURE2D(_TerrainNormalmapTexture);
            float4 _TerrainHeightmapRecipSize;   // (1/width, 1/height, 1/(width-1), 1/(height-1))
            float4 _TerrainHeightmapScale;       // (scale.x, scale.y / max height, scale.z, 0)
        #endif
        UNITY_INSTANCING_BUFFER_START(Terrain)
            UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)   // (xBase, yBase, skipScale, ~)
        UNITY_INSTANCING_BUFFER_END(Terrain)

        struct TerrainAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

        // an instanced patch's vertex: placed from the heightmap, its normal from the terrain's normal map
        void TerrainInstancing(inout float4 positionOS, inout float3 normal, inout float2 uv)
        {
        #ifdef UNITY_INSTANCING_ENABLED
            float2 patchVertex = positionOS.xy;
            float4 instanceData = UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData);
            float2 sampleCoords = (patchVertex.xy + instanceData.xy) * instanceData.z;
            float height = _TerrainHeightmapTexture.Load(int3(sampleCoords, 0)).r;
            positionOS.xz = sampleCoords * _TerrainHeightmapScale.xz;
            positionOS.y = height * _TerrainHeightmapScale.y;
            normal = _TerrainNormalmapTexture.Load(int3(sampleCoords, 0)).rgb * 2 - 1;
            uv = sampleCoords * _TerrainHeightmapRecipSize.zw;
        #endif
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
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #include "ToonLand.hlsl"
            #include "ToonAtmosphere.hlsl"
            #include "ToonPaint.hlsl"

            TEXTURE2D(_Ctrl0); TEXTURE2D(_Ctrl1); SAMPLER(sampler_Ctrl0);
            TEXTURE2D(_Lay0); TEXTURE2D(_Lay1); TEXTURE2D(_Lay2); TEXTURE2D(_Lay3);
            TEXTURE2D(_Lay4); TEXTURE2D(_Lay5); TEXTURE2D(_Lay6); TEXTURE2D(_Lay7);
            SAMPLER(sampler_Lay0);   // one repeating, anisotropic sampler for all eight

            struct Varyings
            {
                float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(TerrainAttributes a)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(a); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                TerrainInstancing(a.positionOS, a.normalOS, a.uv);
                o.positionWS = TransformObjectToWorld(a.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                o.uv = a.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c0 = SAMPLE_TEXTURE2D(_Ctrl0, sampler_Ctrl0, i.uv);
                half4 c1 = SAMPLE_TEXTURE2D(_Ctrl1, sampler_Ctrl0, i.uv);
                // each layer's weight nudged by world noise; realistic mode softens the edge sharpness for organic transitions
                float n = LandNoise2(i.positionWS.xz / _BreakScale);
                const float4 ph0 = float4(0.0, 0.618, 0.236, 0.854), ph1 = float4(0.472, 0.09, 0.708, 0.326);
                float4 w0 = saturate(c0 + _Break * lerp(0.5, 0.35, _ToonGhibli) * sin(6.2832 * (n + ph0)));
                float4 w1 = saturate(c1 + _Break * lerp(0.5, 0.35, _ToonGhibli) * sin(6.2832 * (n + ph1)));
                // keep only layers that are really there (a nudge must not grow a layer out of nothing)
                w0 *= step(0.004, c0); w1 *= step(0.004, c1);
                float sharp = lerp(_Sharp, 2.2, _ToonGhibli);
                w0 = pow(w0, sharp); w1 = pow(w1, sharp);
                float sum = dot(w0, 1) + dot(w1, 1);
                if (sum < 1e-6) { w0 = c0; w1 = c1; sum = max(dot(c0, 1) + dot(c1, 1), 1e-4); }
                w0 /= sum; w1 /= sum;

                float2 p = i.positionWS.xz;
                half3 Nw = normalize(i.normalWS);
                half3 absN = abs(Nw);
                half3 triW = pow(absN, 4.0);
                triW /= max(triW.x + triW.y + triW.z, 1e-4);

                half ash = saturate(w1.z);      // the volcano's own ground (layer 6): black rock, no snow, no moss

                // Triplanar rock texture sample so steep cliffs NEVER smear vertically
                float rt = _Tile0123.z;
                half3 rockTri = triW.y * SAMPLE_TEXTURE2D(_Lay2, sampler_Lay0, p / rt).rgb
                              + triW.x * SAMPLE_TEXTURE2D(_Lay2, sampler_Lay0, i.positionWS.zy / rt).rgb
                              + triW.z * SAMPLE_TEXTURE2D(_Lay2, sampler_Lay0, i.positionWS.xy / rt).rgb;

                half3 base = 0;
                base += w0.x * SAMPLE_TEXTURE2D(_Lay0, sampler_Lay0, p / _Tile0123.x).rgb;
                base += w0.y * SAMPLE_TEXTURE2D(_Lay1, sampler_Lay0, p / _Tile0123.y).rgb;
                base += w0.z * rockTri;
                base += w0.w * SAMPLE_TEXTURE2D(_Lay3, sampler_Lay0, p / _Tile0123.w).rgb;
                base += w1.x * SAMPLE_TEXTURE2D(_Lay4, sampler_Lay0, p / _Tile4567.x).rgb;
                base += w1.y * SAMPLE_TEXTURE2D(_Lay5, sampler_Lay0, p / _Tile4567.y).rgb;
                base += w1.z * SAMPLE_TEXTURE2D(_Lay6, sampler_Lay0, p / _Tile4567.z).rgb;
                base += w1.w * SAMPLE_TEXTURE2D(_Lay7, sampler_Lay0, p / _Tile4567.w).rgb;

                // Sample 2-scale GPU-baked triplanar ridged granite strata & micro-normals (185 m geological faces + 36 m ledges)
                half4 detMacro, detFine;
                float3 rockNMacro, softNMacro, rockNFine, softNFine;
                SampleTerrainTriplanar(i.positionWS, Nw, 185.0, detMacro, rockNMacro, softNMacro);
                SampleTerrainTriplanar(i.positionWS, Nw,  36.0, detFine,  rockNFine,  softNFine);
                float camDist = length(GetCameraPositionWS() - i.positionWS);
                float fineVis = 1.0 - smoothstep(550.0, 2800.0, camDist);
                float macroVis = 1.0 - smoothstep(5500.0, 18000.0, camDist);
                half4 det = lerp(detMacro, detMacro * 0.58 + detFine * 0.42, fineVis);

                // Per-pixel organic slope-driven cliff rock & talus scree aprons
                float sn = LandNoise2(p / 130.0);
                float zoneWarp = (LandNoise2(p / 340.0) - 0.5) * 220.0 + (sn - 0.5) * 90.0;
                float cliffWobble = (LandNoise2(p / 160.0) - 0.5) * 0.14 + (detMacro.r - 0.5) * 0.08;
                float altRockBias = smoothstep(680.0, 1800.0, i.positionWS.y + zoneWarp * 0.45) * 0.16;
                half slopeRock = smoothstep(0.77 + altRockBias, 0.57 + altRockBias, Nw.y + cliffWobble);
                half rockMask = saturate(max(w0.z * 0.85, slopeRock * (1.0 - w0.w * 0.65)));

                // Sub-alpine heather/tundra zone above treeline (860..1480 m) & weathered grey talus scree collecting at cliff bases
                half heatherZone = smoothstep(780.0, 1140.0, i.positionWS.y + zoneWarp) * (1.0 - smoothstep(1360.0, 1660.0, i.positionWS.y + zoneWarp));
                half screeSlope = smoothstep(0.84, 0.68, Nw.y + cliffWobble * 0.5) * (1.0 - rockMask * 0.65)
                                * smoothstep(480.0, 1020.0, i.positionWS.y + zoneWarp * 0.6);

                // Storybook cliffs: chiselled blocks, each a warm or cool grey (StoryRock), matching the mountain models
                float px = max(length(ddx(i.positionWS)), length(ddy(i.positionWS)));
                float rockMid = LandNoise2(float2(p.x * 0.52 - p.y * 0.85, i.positionWS.y * 1.15) / 145.0);
                half3 rockTurn;
                half rockTone;
                half3 cliffCol = StoryRock(i.positionWS, px, smoothstep(0.24, 0.76, det.r), rockTurn, rockTone);
                cliffCol = lerp(cliffCol, dot(cliffCol, 0.333) * half3(0.44, 0.38, 0.46), ash);
                half ledgeMoss = (1.0 - ash) * smoothstep(0.56, 0.76, Nw.y) * (1.0 - smoothstep(680.0, 1280.0, i.positionWS.y)) * smoothstep(0.30, 0.64, det.b);
                cliffCol = lerp(cliffCol, StoryMeadow(p), ledgeMoss * 0.78);

                if (_ToonGhibli > 0.5)
                {
                    half3 heatherCol = lerp(half3(0.22, 0.36, 0.06), half3(0.32, 0.30, 0.08), smoothstep(0.28, 0.74, det.b));
                    base = lerp(base, heatherCol, (1.0 - ash) * heatherZone * (1.0 - rockMask) * smoothstep(0.26, 0.72, detMacro.b) * 0.48 * _ToonPaintOn());
                    half3 screeCol = lerp(StoryRockCool * 1.1, StoryRockWarm, smoothstep(0.35, 0.65, det.g));
                    base = lerp(base, screeCol, (1.0 - ash * 0.9) * screeSlope * 0.62 * _ToonPaintOn());
                    base = lerp(base, cliffCol, rockMask * _ToonPaintOn());
                }
                else
                {
                    float strataBand = frac(i.positionWS.y / 85.0 + sn * 0.8 + LandNoise(p / 420.0) * 1.6);
                    half wall = w0.z * (1 - smoothstep(0.60, 0.88, Nw.y)) * _ToonPaintOn();
                    half3 origRock = strataBand > 0.55 ? half3(1.05, 1.05, 1.05) : half3(0.95, 0.95, 0.95);
                    base *= lerp(half3(1, 1, 1), origRock, wall);
                }

                // Crisp high-altitude snowfields crowning alpine ridges & gullies (pure white lit, cerulean shadow)
                float snowAlt = i.positionWS.y + (LandNoise2(p / 240.0) - 0.5) * 260.0 + (rockMid - 0.5) * 140.0;
                float snowHeightT = smoothstep(1380.0, 1960.0, snowAlt);
                half snowSlopeNeed = lerp(0.84, 0.34, snowHeightT);
                half hiSnow = smoothstep(snowSlopeNeed - 0.05, snowSlopeNeed + 0.05, Nw.y + cliffWobble * 0.65) * smoothstep(1340.0, 1560.0, snowAlt);
                half snowMask = (1.0 - ash) * saturate(max(w0.w * smoothstep(1360.0, 1620.0, snowAlt), hiSnow));
                half3 snowTone = lerp(half3(0.78, 0.86, 0.96), half3(0.92, 0.94, 0.97), smoothstep(0.35, 0.65, det.a));
                if (_ToonGhibli > 0.5)
                    base = lerp(base, snowTone, snowMask);

                // Sun-warmed storybook sandy shores: wet shoreline strip -> warm golden-ochre beach sand
                half beachAlt = (1.0 - smoothstep(2.6, 13.5 + (sn - 0.5) * 6.0, i.positionWS.y)) * smoothstep(-6.0, 0.4, i.positionWS.y);
                half beachMask = beachAlt * smoothstep(0.68, 0.86, Nw.y) * (1.0 - rockMask * 0.72) * _ToonGhibli * (1.0 - ash)
                               * (1.0 - saturate(w1.x + w1.y + w1.w));      // (low fields and pasture are green to the beach's edge)
                half wetShore = (1.0 - smoothstep(0.5, 2.7 + (sn - 0.5) * 1.1, i.positionWS.y)) * smoothstep(-2.0, 0.2, i.positionWS.y) * beachMask;
                half3 drySand = lerp(half3(0.68, 0.56, 0.36), half3(0.78, 0.66, 0.44), smoothstep(0.35, 0.65, det.a));
                half3 wetSand = drySand * half3(0.64, 0.58, 0.48);
                half3 sandCol = lerp(drySand, wetSand, wetShore);
                base = lerp(base, sandCol, beachMask * 0.94);

                // Broad natural moisture & sun-warmth variation across terrain
                float macro = LandNoise2(p / _Macro);
                half3 macroCool = lerp(half3(0.88, 0.91, 0.98), half3(0.88, 0.92, 0.98), _ToonGhibli);
                half3 macroWarm = lerp(half3(1.07, 1.05, 0.95), half3(1.05, 1.03, 0.94), _ToonGhibli);
                base *= lerp(macroCool, macroWarm, smoothstep(0.24, 0.76, macro));

                // Organic biome micro-variation & close-up foliage/field boundaries
                half crops = (w1.x + w1.w) * (1.0 - rockMask) * (1.0 - beachMask);
                half grassW = (w0.x + w1.y) * (1.0 - rockMask) * (1.0 - snowMask) * (1.0 - beachMask);
                half forestW = w0.y * (1.0 - rockMask) * (1.0 - snowMask) * (1.0 - beachMask);
                if (_ToonGhibli > 0.5)
                {
                    // the sweeps of the meadow, with a little of the layer's own colour kept; the woods' floor in the same greens, deeper
                    half3 meadow = StoryMeadow(p) * lerp(1.0, 0.86, heatherZone);
                    base = lerp(base, meadow, grassW * 0.85 * _ToonPaintOn());
                    base = lerp(base, meadow * half3(0.62, 0.78, 0.80), forestW * 0.70 * _ToonPaintOn());
                }
                base = PaintGround(base, i.positionWS, grassW, forestW, rockMask * (1.0 - _ToonGhibli), snowMask, crops);
                half hedge = max(PaintEdge(crops, i.positionWS, 2.6), 0.6 * max(PaintEdge(w1.x, i.positionWS, 1.3), PaintEdge(w1.w, i.positionWS, 1.3)));
                half3 hedgeCol = lerp(half3(0.13, 0.27, 0.17), half3(0.16, 0.32, 0.18), _ToonGhibli);
                base = lerp(base, hedgeCol, hedge * lerp(0.9, 0.55, _ToonGhibli) * (1 - _ToonPaintOff));

                // Perturb world normal with triplanar GPU micro-relief (sharp ridged granite crags, scree rubble, snow sastrugi, coastal ripples)
                half3 Nlit = Nw;
                half ao = 1.0;
                half specStrength = 0.0;
                half roughness = 0.85;
                if (_ToonGhibli > 0.5 && _TerrainDetailReady > 0.5)
                {
                    float rockStr = rockMask * 0.18 + screeSlope * 0.30;
                    float softStr = (snowMask * 0.24 + beachMask * 0.22 + (grassW + forestW) * 0.18);
                    float3 nOff = (rockNMacro * 0.72 * macroVis + rockNFine * 0.60 * fineVis) * rockStr
                                + (softNMacro * 0.52 * macroVis + softNFine * 0.50 * fineVis) * softStr
                                + rockTurn * (rockMask * (1.0 - snowMask * 0.6));
                    Nlit = normalize(Nw + nOff);
                    ao = lerp(1.0, saturate(0.64 + det.r * 0.44), rockMask * 0.35 + screeSlope * 0.35);
                    ao *= lerp(1.0, saturate(0.80 + det.g * 0.26), (grassW + forestW) * 0.40);
                    specStrength = max(wetShore * 0.40, max(snowMask * 0.18, rockMask * 0.05));
                    roughness = lerp(0.82, 0.26, saturate(wetShore * 1.15 + snowMask * 0.45));
                    base *= lerp(1.0, StoryPlane(Nlit, GetMainLight().direction), rockMask * (1.0 - snowMask));
                }

                half3 col = ToonLandLightEx(base, i.positionWS, Nlit, ao, specStrength, roughness);
                if (AnyIsNaN(col) || AnyIsInf(col)) col = base * 0.6;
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
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            float4 vert(TerrainAttributes a) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(a);
                TerrainInstancing(a.positionOS, a.normalOS, a.uv);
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
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            float4 vert(TerrainAttributes a) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(a);
                TerrainInstancing(a.positionOS, a.normalOS, a.uv);
                return TransformObjectToHClip(a.positionOS.xyz);
            }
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
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            Varyings vert(TerrainAttributes a)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(a);
                TerrainInstancing(a.positionOS, a.normalOS, a.uv);
                o.positionCS = TransformObjectToHClip(a.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
