// The toon effects (ToonFx): flat shapes in vertex colour, drawn back to front in one mesh. See-through where the
// vertex alpha says so; seen from both sides; tested against the scene's depth, never writing it.
// Fire, flashes, sparks, chunks and tracers stay what they always were: flat, unlit and hard-edged (uv0.z = 0).
// Smoke (uv0.z = 1) is lit the way the sky's volumetric clouds are (VolumetricClouds.shader, VolcanoSmoke.shader), so it
// sits in the same sky as them:
// - each puff is a soft ball of smoke, thickest in its middle, its edge eaten into billows by a few sizes of noise, so
//   neighbouring puffs melt into one soft mass with no outline;
// - the sunlight is followed through the ball (and a little through the mass it belongs to) toward the sun, and scattered
//   with the clouds' own three-round sum, in the clouds' own sun and sky colours (SkyTime.cs): gold or orange on the
//   side facing the sun, a dark charcoal core, a cooler skylit underside;
// - the air takes it as it takes the clouds, and as a puff dies it thins out and pales into the haze.
// Fire (uv0.z = 2) is the same soft billows glowing on their own: a white-yellow heart, the puff's own colour, deeper red
// at the thin edges, bright enough at its heart for the bloom to catch.
// Vertex layout for smoke: uv0 = position in the puff (x along the camera's right, y up; 1 at the drawn shape's rim),
// kind, seed (0-1); uv1 = the centre of the mass it belongs to (world); uv2.x = how alive it still is (1 fresh, 0 gone).
Shader "Ooda/ToonFx"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _FogAmount ("How much the air takes the smoke (the volcano's smoke uses 0.42)", Range(0, 1)) = 0.5
        _Opacity ("How solid a puff's middle is", Range(0.5, 12)) = 7
        _SunGain ("How much sunlight the smoke gives back", Range(0, 6)) = 1.8
        _SkyGain ("How much skylight the smoke gives back", Range(0, 3)) = 0.35
        _FireGlow ("How bright fire's hot heart is (past 1 it blooms)", Range(1, 3)) = 1.3
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _FogAmount;
                float _Opacity;
                float _SunGain;
                float _SkyGain;
                float _FireGlow;
            CBUFFER_END

            float4 _ToonSunDir;          // toward the sun, world (ToonSky.cs, SkyTime.cs)
            half4 _CloudSunCol;          // the volumetric clouds' sun and sky colours (SkyTime.cs)
            half4 _CloudSkyTopCol;
            half4 _CloudSkyBotCol;
            float4 _CloudTimeParams;     // x: sunset (0 to 1), z: 1 once SkyTime has set the colours
            #include "ToonAtmosphere.hlsl"

            // Art choices for smoke. Lengths are fractions of a puff's drawn radius.
            static const float BallRadius = 0.9;        // the ball inside the drawn shape (its billows reach a little past it)
            static const float Billows = 2.8;           // billows across a puff
            static const float Erosion = 0.62;          // how deep the noise eats into the ball's edge
            static const float BallTau = 4.2;           // how much the sunlight is dimmed crossing a whole puff
            static const float MassTau = 1.4;           // and crossing the rest of its mass when the mass lies toward the sun
            static const float DieThin = 0.85;          // how far a dying puff thins out
            static const float DieHaze = 0.35;
            static const float FireOpacity = 5.0;       // how solid a fire billow's middle is (its edge stays soft)
            static const half3 FireEdge = half3(0.82, 0.42, 0.3);     // a fire billow's thin edge: deeper and redder
            static const half3 FireHeart = half3(1.0, 0.96, 0.78);    // its thick middle: toward white-yellow          // how far a dying puff pales into the air's colour

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float4 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; float4 uv2 : TEXCOORD2; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 a : TEXCOORD0;   // uv0
                float4 b : TEXCOORD1;   // uv1
                float4 w : TEXCOORD2;   // world position (xyz), how alive (w)
                float fog : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.w.xyz = TransformObjectToWorld(v.positionOS.xyz);
                o.w.w = v.uv2.x;
                o.positionCS = TransformWorldToHClip(o.w.xyz);
                o.color = v.color * _BaseColor;
                o.a = v.uv0;
                o.b = v.uv1;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(c), Hash2(c + float2(1, 0)), f.x), lerp(Hash2(c + float2(0, 1)), Hash2(c + float2(1, 1)), f.x), f.y);
            }
            // billows at four sizes, the big ones counting most (0-1), as the clouds' noise is summed
            float Fbm(float2 p)
            {
                return Noise(p) * 0.533 + Noise(p * 2.03 + 17.1) * 0.267 + Noise(p * 4.01 + 41.7) * 0.133 + Noise(p * 8.07 + 9.3) * 0.067;
            }

            float PhaseHG(float c, float g) { return (1.0 - g * g) / pow(max(1.0 + g * g - 2.0 * g * c, 1e-3), 1.5); }
            // the clouds' three rounds of scattering (as VolcanoSmoke.shader)
            float SunScatter(float tau, float c)
            {
                static const float A[3] = { 1.00, 0.40, 0.14 };
                static const float B[3] = { 0.46, 0.34, 0.20 };
                static const float C[3] = { 1.00, 0.48, 0.20 };
                float sum = 0.19 * exp(-tau * 0.032);
                [unroll]
                for (int k = 0; k < 3; k++)
                    sum += B[k] * min(lerp(PhaseHG(c, -0.22 * C[k]), PhaseHG(c, 0.58 * C[k]), 0.66), 1.95) * exp(-tau * A[k]);
                return sum * (0.82 + 0.24 * (1.0 - exp(-tau * 1.6)));
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (i.a.z < 0.5) return i.color;   // fire, flashes, sparks, chunks, tracers: as they always were

                float2 uv = i.a.xy / BallRadius;
                float seed = i.a.w * 61.7, alive = saturate(i.w.w);
                // the smoke this pixel looks through: the ball's thickness here, its edge eaten into billows
                float r2 = dot(uv, uv);
                float thick = sqrt(saturate(1.0 - r2));
                float n = Fbm(uv * Billows + seed);
                float dens = saturate(thick * 1.25 - (1.0 - n) * Erosion - (1.0 - alive) * DieThin * (1.0 - n * 0.5));
                half a = (1.0 - exp(-_Opacity * dens * dens)) * i.color.a;
                if (a < 0.004) discard;

                if (i.a.z > 1.5)
                {
                    // fire: the same soft billows, glowing on their own (no sunlight): hottest in the thick middle of each
                    // billow, from the puff's own colour up toward white-yellow, cooling to a deeper red at the thin edges
                    float heat = saturate(thick * (0.3 + 0.8 * n));
                    half3 base = i.color.rgb;
                    half3 edge = base * FireEdge;
                    half3 hot = lerp(base, FireHeart, 0.5) * _FireGlow;
                    half3 fire = lerp(edge, base * lerp(1.0, _FireGlow, 0.25), smoothstep(0.04, 0.3, heat));
                    fire = lerp(fire, hot, smoothstep(0.6, 0.92, heat));
                    fire = ToonAtmosphere(fire, i.w.xyz, _FogAmount * 0.5);   // (light through the air: it hazes less than smoke)
                    half fa = saturate((1.0 - exp(-FireOpacity * dens * dens)) * i.color.a);
                    return half4(fire, fa);
                }

                // the sunlight's way through the ball to here (from the ball's middle plane, out toward the sun), and through
                // the rest of the mass when the mass lies toward the sun
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 sun = normalize(_ToonSunDir.xyz + float3(0, 1e-4, 0));
                float3 p = right * uv.x + up * uv.y;
                float pb = dot(p, sun), pc = saturate(r2) - 1.0;
                float out1 = -pb + sqrt(max(pb * pb - pc, 0.0));   // (0 to 2 radii)
                float3 toMass = i.b.xyz - i.w.xyz;
                float massSide = dot(toMass, toMass) > 1e-4 ? saturate(dot(normalize(toMass), sun)) : 0.0;
                float tau = (out1 * 0.5 * BallTau + massSide * MassTau) * (0.2 + 1.1 * n * n);   // (thin billows let the light through, thick ones shade: their shapes show)
                float3 view = normalize(i.w.xyz - GetCameraPositionWS());
                float c = dot(view, sun);

                bool timed = _CloudTimeParams.z > 0.5;
                float sunset = timed ? saturate(_CloudTimeParams.x) : 0.0;
                half3 sunCol = (timed ? _CloudSunCol.rgb : half3(1.03, 0.99, 0.93)) * lerp(1.0, 1.25, sunset);
                half3 topCol = timed ? _CloudSkyTopCol.rgb : half3(0.58, 0.75, 0.98);
                half3 botCol = timed ? _CloudSkyBotCol.rgb : half3(0.42, 0.56, 0.78);
                // (soot is grey: it takes only some of the sky's blue)
                topCol = lerp(dot(topCol, half3(0.30, 0.59, 0.11)), topCol, 0.45);
                botCol = lerp(dot(botCol, half3(0.30, 0.59, 0.11)), botCol, 0.45);
                float high = saturate(uv.y * 0.5 + 0.5);
                half3 sky = lerp(botCol, topCol, high) * lerp(0.6, 1.0, high);
                half3 albedo = i.color.rgb;
                half3 col = albedo * (sunCol * (SunScatter(tau, c) * _SunGain) + sky * _SkyGain);

                // as it dies it pales into the air
                half3 haze = dot(_ToonAtmoColor.rgb, 1) > 0.01 ? ToonAtmoHaze(i.w.xyz) : unity_FogColor.rgb;
                col = lerp(col, haze, (1.0 - alive) * DieHaze);
                // and the air takes it as it takes the clouds
                col = ToonAtmosphere(col, i.w.xyz, _FogAmount);
                col = lerp(col, MixFog(col, i.fog), _FogAmount);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
