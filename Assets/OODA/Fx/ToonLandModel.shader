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
                float camDist = length(GetCameraPositionWS() - p);
                float fineVis = 1.0 - smoothstep(550.0, 2800.0, camDist);
                float macroVis = 1.0 - smoothstep(5500.0, 18000.0, camDist);

                half4 detMacro, detFine;
                float3 rockNMacro, softNMacro, rockNFine, softNFine;
                SampleTerrainTriplanar(p, N, 185.0, detMacro, rockNMacro, softNMacro);
                SampleTerrainTriplanar(p, N,  36.0, detFine,  rockNFine,  softNFine);
                half4 det = lerp(detMacro, detMacro * 0.58 + detFine * 0.42, fineVis);

                if (_VertexColour > 0.5)
                {
                    // Eastland, Red Canyon, Desert, Foothills, Volcano Isle, monuments, and roads
                    half3 vc = i.color.rgb * (1 + lerp((step(0.5, n) - 0.5) * 0.07, (n - 0.5) * 0.09, _ToonGhibli) * saturate((p.x - _PatchFrom) / 1200));
                    half ground = saturate(1 - abs(i.color.a - 0.392) * 5);
                    half stone = smoothstep(0.55, 0.85, i.color.a);
                    half hi = max(vc.r, max(vc.g, vc.b)), lo = min(vc.r, min(vc.g, vc.b));
                    half green = saturate((vc.g - max(vc.r, vc.b)) * 7);
                    half red = saturate((vc.r - vc.g - 0.12) * 6);                       // Red Canyon sandstone & volcano rim
                    half lavaMask = saturate((vc.r - 0.82) * 5.0) * saturate((vc.g - 0.25) * 3.0) * (1.0 - saturate(vc.b * 3.0)) * ground;
                    half steep = 1 - smoothstep(0.76, 0.93, N.y);
                    half grey = 1 - saturate((hi - lo) * 9);                             // ash, volcanic basalt, sea stacks
                    half rock = saturate(max(steep, grey) * (1 - green));
                    // the volcano's basalt (the only ground that is dark and bluer than it is green): painted exactly as
                    // ToonTerrain paints its ash layer, because the volcano is half on each and the join must not show
                    half basalt = ground * (1 - lavaMask) * saturate((i.color.b - i.color.g - 0.02) * 34) * (1 - smoothstep(0.36, 0.46, hi));
                    half sand = (1 - green) * (1 - rock) * (1 - lavaMask) * (1 - basalt);
                    half basaltCliff = 0;
                    half3 basaltTurn = 0;
                    float metresPx = max(length(ddx(p)), length(ddy(p)));     // (taken here: no gradients inside a branch)

                    if (_ToonGhibli > 0.5)
                    {
                        // Stylized Monument Valley / Zion cel-banded sandstone strata (Images 4 & 5: vermilion, amber-gold, cream & plum shadow!)
                        float strataWarp = (LandNoise2(p.xz / 480.0) - 0.5) * 34.0 + (detMacro.r - 0.5) * 10.0;
                        float sy = p.y + (p.x * 0.028 - p.z * 0.020) + strataWarp;
                        float bandBroad = LandNoise2(float2(sy / 92.0, 1.7));
                        float bandMid   = sin(sy * 0.095 + bandBroad * 2.8) * 0.5 + 0.5;
                        float bandThin  = pow(saturate(sin(sy * 0.25 + bandBroad * 4.4) * 0.5 + 0.5), 2.2);
                        half3 strataDark = half3(0.50, 0.24, 0.20);
                        half3 strataRed  = half3(0.77, 0.38, 0.23);
                        half3 strataGold = half3(0.87, 0.57, 0.34);
                        half3 strataBuff = half3(0.92, 0.77, 0.56);
                        // Crisp cel step transitions between mesa bands
                        half3 navajo = lerp(strataDark, strataRed, smoothstep(0.32, 0.44, bandBroad));
                        navajo = lerp(navajo, strataGold, smoothstep(0.54, 0.66, bandMid) * 0.72);
                        navajo = lerp(navajo, strataBuff, smoothstep(0.72, 0.84, bandThin) * 0.55);
                        navajo *= lerp(0.86, 1.10, smoothstep(0.28, 0.72, det.r));
                        half redCliff = red * saturate(steep * 1.15 + stone * 0.75) * max(ground, stone) * (1.0 - lavaMask);
                        vc = lerp(vc, navajo, redCliff * 0.92);
                        // the mesas' tops and the canyon's floor: dusty rose and buff in drifts, with sage scrub in patches
                        half redFloor = red * ground * (1.0 - steep) * (1.0 - lavaMask);
                        if (redFloor > 0.01)
                        {
                        float drift = LandNoise2(p.xz / 330.0) * 0.6 + LandNoise2(p.xz / 74.0 + 4.0) * 0.4;
                        half3 dust = lerp(half3(0.70, 0.42, 0.29), half3(0.86, 0.66, 0.47), smoothstep(0.34, 0.66, drift));
                        float scrub = smoothstep(0.60, 0.70, LandNoise(p.xz / 9.0)) * smoothstep(0.46, 0.66, LandNoise2(p.xz / 210.0 + 9.0));
                        dust = lerp(dust, half3(0.46, 0.48, 0.30), scrub * 0.75 * (1.0 - smoothstep(3.0, 9.0, metresPx)));
                        vc = lerp(vc, dust, redFloor * 0.82);
                        }
                    }
                    else
                    {
                        float strata = frac(p.y / 26.0 + n * 0.9 + LandNoise(p.xz / 340) * 1.6);
                        half band = strata < 0.34 ? 0.89 : strata < 0.62 ? 1.0 : 1.09;
                        vc *= lerp(1, band, red * steep * max(ground, stone));
                    }

                    // the same grass and the same woods' floor as the Alps' terrain (ToonTerrain), so the green runs on across the join
                    if (_ToonGhibli > 0.5)
                    {
                        half woodsFloor = 1 - smoothstep(0.42, 0.52, i.color.g);
                        vc = lerp(vc, StoryMeadow(p.xz) * lerp(half3(1, 1, 1), half3(0.62, 0.78, 0.80), woodsFloor), green * ground * 0.8);
                    }

                    // Organic meadow, scrub, rock, and desert ground variation
                    half3 painted = PaintGround(vc, p, green * ground, 0, rock * ground, 0, sand * ground * (1 - 0.8 * red * _ToonGhibli));
                    if (_ToonGhibli > 0.5)
                    {
                        vc = lerp(vc, painted, saturate(ground * 0.88));
                        // Faceted basalt & warm limestone ledges on Volcano Isle, sea stacks & foothills
                        float cliffVar = LandNoise2(float2(p.x * 0.68 + p.z * 0.73, p.y * 0.95) / 220.0) * 0.58 + det.r * 0.42;
                        half3 rockMod = lerp(half3(0.74, 0.74, 0.86), half3(1.16, 1.06, 0.94), smoothstep(0.32, 0.68, cliffVar));
                        vc = lerp(vc, vc * rockMod, rock * (1 - red) * ground * 0.84);

                        // Storybook golden-apricot desert dunes (Images 4 & 5) with warm ochre wind ripples & wet tidal coast
                        half wetCoast = (1.0 - smoothstep(0.4, 2.4, p.y)) * smoothstep(-1.5, 0.1, p.y) * ground * (1.0 - steep);
                        vc = lerp(vc, vc * half3(0.66, 0.58, 0.48), wetCoast * 0.80);
                        vc = lerp(vc, vc * half3(0.92, 0.84, 0.70), sand * (1 - red) * ground * 0.58);
                        vc *= lerp(1.0, lerp(0.92, 1.07, smoothstep(0.35, 0.65, det.a)), sand * ground * 0.60);

                        // Clean masonry courses on pyramids, obelisks, castles and dam
                        float course = frac(p.y / _Course);
                        vc *= lerp(1.0, lerp(0.88, 1.05, smoothstep(0.35, 0.65, det.g)), stone * 0.50);
                        vc *= lerp(1.0, 0.86, stone * (1.0 - red) * step(course, 0.09));
                    }
                    else
                    {
                        half3 calm = vc * lerp(half3(1, 1, 1), half3(0.90, 0.95, 0.84), green * ground * _ToonPaintOn());
                        vc = lerp(painted, calm, 0.55 * green);
                        float pxm = max(length(ddx(p)), length(ddy(p)));
                        float across = dot(p.xz, float2(0.8, 0.6)) + (LandNoise(p.xz / 55) - 0.5) * 34;
                        float rip = abs(frac(across / 11) - 0.5) * 11;
                        float line0 = (1 - smoothstep(0.6 - pxm, 0.6 + pxm, rip)) * step(0.42, LandNoise(p.xz / 38 + 9.3)) * (1 - smoothstep(1.5, 4.0, pxm));
                        vc *= lerp(1, half3(0.90, 0.87, 0.84), line0 * sand * (1 - red) * ground * _ToonPaintOn());
                        float course = frac(p.y / _Course);
                        vc *= lerp(1, 0.86, stone * step(course, 0.1));
                    }

                    if (basalt > 0.01 && _ToonGhibli > 0.5)
                    {
                        float wobble = (LandNoise2(p.xz / 160.0) - 0.5) * 0.14 + (detMacro.r - 0.5) * 0.08;
                        float zone = (LandNoise2(p.xz / 340.0) - 0.5) * 220.0 + (LandNoise2(p.xz / 130.0) - 0.5) * 90.0;
                        float bias = smoothstep(680.0, 1800.0, p.y + zone * 0.45) * 0.16;
                        basaltCliff = smoothstep(0.77 + bias, 0.57 + bias, N.y + wobble);
                        half basaltTone;
                        half3 block = StoryRock(p, metresPx, smoothstep(0.24, 0.76, det.r), basaltTurn, basaltTone);
                        half3 black = lerp(half3(0.265, 0.242, 0.282), dot(block, 0.333) * half3(0.44, 0.38, 0.46), basaltCliff);
                        vc = lerp(vc, black, basalt);
                    }

                    // Stylized faceted normal perturbation (softer than photoreal noise so cel shadows stay graphic & crisp!)
                    half3 Nlit = N;
                    half ao = 1.0;
                    half specStrength = 0.0;
                    half roughness = 0.85;
                    if (_ToonGhibli > 0.5 && _TerrainDetailReady > 0.5)
                    {
                        float rockStr = saturate(rock * 0.55 + red * steep * 0.48 + stone * 0.22) * max(ground, stone) * (1 - basalt * 0.7);
                        float sandStr = sand * ground * 0.28;
                        float grassStr = green * ground * 0.12;
                        float3 nOff = (rockNMacro * 0.58 * macroVis + rockNFine * 0.36 * fineVis) * rockStr
                                    + (softNMacro * 0.45 * macroVis + softNFine * 0.38 * fineVis) * (sandStr + grassStr)
                                    + basaltTurn * (basalt * basaltCliff);
                        Nlit = normalize(N + nOff);
                        vc *= lerp(1.0, StoryPlane(Nlit, GetMainLight().direction), basalt * basaltCliff);
                        ao = lerp(1.0, saturate(0.72 + det.r * 0.36), rockStr * 0.72);
                        half wetCoast = (1.0 - smoothstep(0.4, 2.4, p.y)) * smoothstep(-1.5, 0.1, p.y) * ground * (1.0 - steep);
                        specStrength = max(wetCoast * 0.40, max(sand * ground * 0.06, grey * ground * 0.06));
                        roughness = lerp(0.82, 0.26, saturate(wetCoast * 1.15));
                    }

                    // the reds held back to a dry, sun-faded sandstone (they built up through all the steps above to a pure orange)
                    half redLum = dot(vc, half3(0.35, 0.50, 0.15));
                    vc = lerp(vc, lerp(vc, redLum * half3(1.32, 0.95, 0.77), 0.68), red * _ToonGhibli * (1 - lavaMask) * max(ground, stone));

                    // and the dry hills' mustard and the dunes' orange held to straw and pale gold
                    half dryLum = dot(vc, half3(0.35, 0.50, 0.15));
                    vc = lerp(vc, dryLum * half3(1.17, 1.00, 0.68), 0.45 * sand * ground * (1 - red) * _ToonGhibli);

                    half3 vlit = ToonLandLightEx(vc, p, Nlit, ao, specStrength, roughness);
                    // Luminous warm Monument Valley / Zion red-rock canyon radiosity bounce on shaded slot-canyon walls!
                    if (_ToonGhibli > 0.5 && red > 0.05)
                    {
                        // (shade is a face turned from the sun or one that something else shadows: leaving the second out took the
                        // glow from the few stones on a shadowed wall that face the sun, and they were black scratches)
                        Light sunC = GetMainLight(TransformWorldToShadowCoord(p + N * clamp(camDist * 0.012, 1.5, 9.0)));
                        half inShade = 1.0 - smoothstep(0.02, 0.22, dot(Nlit, sunC.direction)) * smoothstep(0.30, 0.68, sunC.shadowAttenuation);
                        half3 canyonBounce = vc * half3(0.42, 0.25, 0.20) * (red * inShade * (0.45 + 0.55 * steep) * saturate(dot(sunC.color, 0.36)));
                        vlit += canyonBounce;
                    }
                    // Glowing molten lava inside Volcano Isle's caldera stays vividly emissive even in shadow/twilight!
                    if (lavaMask > 0.02)
                    {
                        float pulse = 0.88 + 0.20 * sin(_Time.y * 1.3 + det.r * 6.2832);
                        // brightest along the middle of the stream (its vertices are yellower there), with plates of dark
                        // crust floating on it, glowing cracks between them, more of them toward the edges
                        half mid = saturate((i.color.g - 0.52) * 5.6);
                        float2 lp = p.xz + (float2(LandNoise2(p.xz / 60.0), LandNoise2(p.xz / 60.0 + 7.3)) - 0.5) * 50.0;
                        float plates = LandNoise2(lp / 42.0) * 0.65 + LandNoise2(lp / 17.0 + 3.1) * 0.35;
                        half3 magma = lerp(half3(1.15, 0.24, 0.03), half3(1.95, 0.98, 0.20), smoothstep(0.30, 0.62, plates * 0.6 + mid * 0.4)) * pulse;
                        half crust = smoothstep(0.60, 0.66, plates + (1 - mid) * 0.05);
                        magma = lerp(magma, half3(0.16, 0.05, 0.04), crust * 0.85);
                        vlit = lerp(vlit, magma, lavaMask * 0.92);
                    }
                    if (AnyIsNaN(vlit) || AnyIsInf(vlit)) vlit = vc * 0.6;
                    return half4(MixFog(ToonAtmosphere(vlit, p, 1), i.fog), 1);
                }

                // ---- Alpine mountain models: storybook cliffs in chiselled blocks (StoryRock), spring meadows & crisp snow (Images 6-8) ----
                float up = N.y + (n - 0.5) * 0.18 + (detMacro.r - 0.5) * 0.06 * _ToonGhibli;

                float strata = frac(p.y / _Strata + n * 1.7 + LandNoise(p.xz / (_Patch * 4)) * 2.3);
                float rockMid = LandNoise2(float2(p.x * 0.52 - p.z * 0.85, p.y * 1.15) / 145.0);
                half3 col = lerp(_RockA.rgb, _RockB.rgb, step(0.55, strata));
                half3 rockTurn = 0;
                half rockTone = 0.5;
                if (_ToonGhibli > 0.5)
                {
                    float px = max(length(ddx(p)), length(ddy(p)));
                    col = StoryRock(p, px, smoothstep(0.24, 0.76, det.r), rockTurn, rockTone);
                    up += (rockTone - 0.5) * 0.10;       // (grass and snow end along the blocks' edges)
                }

                // Storybook lush spring Alpine meadow ledges in true linear space matching ToonTerrain (Images 6, 7, 8)
                half grass = smoothstep(_GrassSlope - 0.14, _GrassSlope + 0.08, up) * (1 - smoothstep(_GrassHigh - 140, _GrassHigh + 140, p.y + (n - 0.5) * 200));
                half3 meadowCol = lerp(_GrassA.rgb, _GrassB.rgb, smoothstep(0.32, 0.68, n));
                if (_ToonGhibli > 0.5)
                {
                    meadowCol = StoryMeadow(p.xz);
                    half heather = smoothstep(820.0, 1340.0, p.y + (n - 0.5) * 200.0);
                    meadowCol = lerp(meadowCol, half3(0.22, 0.27, 0.08), heather * 0.45);
                }
                col = lerp(col, meadowCol, grass);

                // Crisp snowfields crowning alpine ridges & peaks: matches ToonTerrain's exact elevation curve
                float snowAlt = p.y + (LandNoise2(p.xz / 240.0) - 0.5) * 260.0 + (rockMid - 0.5) * 140.0;
                float high = saturate((snowAlt - _SnowLow) / max(_SnowHigh - _SnowLow, 1));
                float need = lerp(0.84, 0.34, high);
                half snow = smoothstep(need - 0.04, need + 0.04, up) * smoothstep(_SnowLow - 120.0, _SnowLow + 120.0, snowAlt);
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float texSnowGate = smoothstep(_SnowLow - 120.0, _SnowLow + 200.0, snowAlt);
                snow = max(snow, _TexSnow * texSnowGate * smoothstep(0.58, 0.70, min(tex.r, min(tex.g, tex.b))));
                half3 snowCol = lerp(_Snow.rgb, lerp(half3(0.78, 0.86, 0.96), half3(0.92, 0.94, 0.97), smoothstep(0.35, 0.65, det.a)), _ToonGhibli);
                col = lerp(col, snowCol, snow);
                col = PaintGround(col, p, grass * (1 - snow), 0, 0, snow, 0);

                half3 Nlit = N;
                half ao = 1.0;
                half specStrength = 0.0;
                half roughness = 0.84;
                if (_ToonGhibli > 0.5 && _TerrainDetailReady > 0.5)
                {
                    half rockW = (1.0 - grass) * (1.0 - snow);
                    float3 nOff = rockTurn * (rockW + snow * 0.40) + (rockNMacro * 0.10 * macroVis + rockNFine * 0.14 * fineVis) * rockW
                                + (softNMacro * 0.36 * macroVis + softNFine * 0.28 * fineVis) * (snow * 0.18 + grass * 0.12);
                    Nlit = normalize(N + nOff);
                    ao = lerp(1.0, saturate(0.72 + det.r * 0.36), rockW * 0.35);
                    specStrength = max(snow * 0.18, rockW * 0.05);
                    roughness = lerp(0.82, 0.40, snow);
                    col *= lerp(1.0, StoryPlane(Nlit, GetMainLight().direction), rockW);
                }

                half3 lit = ToonLandLightEx(col, p, Nlit, ao, specStrength, roughness);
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
