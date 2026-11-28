// The toon clouds (ToonSky.cs, CloudScape.cs), painted like the cumulus of a hand-painted animated sky: big billowing
// heaps with warm white tops, cool shaded undersides and no ink line. Each puff is a quad that the vertex shader turns to
// face the camera; the fragment cuts it into a round, bumpy-edged puff over a level, hand-wavy base and treats it as the
// front of a ball: it writes the ball's depth (so the puffs of a bank sink into one another like heaps of cotton, meeting
// in curved creases, never sliced by each other's flat cards) and is shaded by the way that ball faces, bent toward the
// way the whole bank bulges there (out from its heart). The light climbs with the height in the bank, so a bank reads as
// one lit mass, each billow lit on top and shaded under: soft cool tones in the shade, a crisper edge where the light
// turns, a warm glow on the tops, and a silver rim when the sun is behind the cloud. Far banks lose their contrast and
// take the horizon's blue, so the towers step back into the distance.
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
        _Billow ("How much each billow models the light", Range(0, 2)) = 0.8
        _Mass ("How much the whole bank's shape does", Range(0, 2)) = 1
        _Brush ("Brush wobble along the tones' edges", Range(0, 0.5)) = 0.07
        _Soft ("Softness of the light's edge", Range(0.001, 0.2)) = 0.06
        _Round ("How deep a puff is, in radii (its depth written as a ball's)", Range(0, 1.5)) = 0.9
        _Far ("Distance (m) at which a bank has stepped all the way back", Float) = 15000
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _FogAmount;
            float _Still;
            float _NearFill;
            float _Billow;
            float _Mass;
            float _Brush;
            float _Soft;
            float _Round;
            float _Far;
        CBUFFER_END

        float4 _ToonSunDir;
        #include "ToonAtmosphere.hlsl"
        float4 _ToonWind;       // xz: the wind's direction (unit); w: a time scale (1)
        float4 _KindLit[4], _KindShade[4], _KindBelly[4];
        float4 _KindDrift[4];   // per kind: speed (m/s), span (m), billow rate, billow size
        float4 _RainCol, _FlashCol;
        float _ToonTime;        // real seconds (ToonSky's clock: it runs while the battle's clock is stopped for planning)

        // the puff's centre in POSITION (all four corners the same);
        // uv0: corner (-1/+1, -1/+1), radius, seed (0-1); uv1: the base it is cut flat at, the bank's top, lobes, kind;
        // uv2: stretch across, the bank's phase (0-1), how far out from the bank's heart (0-1); uv3: the bank's heart
        struct Attributes { float4 positionOS : POSITION; float4 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; float4 uv2 : TEXCOORD2; float3 uv3 : TEXCOORD3; };
        struct Varyings
        {
            // (centroid, unperspected: the way the depth written as a ball's may only ever come nearer)
            noperspective centroid float4 positionCS : SV_POSITION;
            float4 c : TEXCOORD0;   // corner in radii (xy), the ball's depth (m, z), shape's turn (w)
            float4 w : TEXCOORD1;   // world position on the puff's face (xyz), fog (w)
            float4 d : TEXCOORD2;   // base y, top y, lobes, fade
            float4 e : TEXCOORD3;   // (unused xy), radius (z), lightning (w)
            float4 k : TEXCOORD4;   // kind, stretch, metres a pixel, phase
            float3 h : TEXCOORD5;   // the bank's heart (world)
        };

        float Hash(float x) { return frac(sin(x * 12.9898 + 4.1414) * 43758.5453); }

        Varyings Build(Attributes a)
        {
            Varyings o;
            float kind = a.uv1.w, stretch = a.uv2.x, phase = a.uv2.y, seed = a.uv0.w;
            bool rain = kind > 3.5;
            int ki = rain ? 1 : (int)min(kind, 3.0);   // (rain rides with its storm)
            float t = _ToonTime * _ToonWind.w;
            // the bank's drift across its span, and its life: forming, drifting, dissolving
            float4 drift = _KindDrift[ki];
            float u = _Still > 0.5 ? 0.5 : frac(t * drift.x / drift.y + phase);   // (0.5: in the middle of its span, fully grown)
            float life = smoothstep(0.0, 0.14, u) * (1.0 - smoothstep(0.86, 1.0, u));
            float3 cw = TransformObjectToWorld(a.positionOS.xyz);
            float R = a.uv0.z;
            float3 heartW = cw;
            if (!rain)
            {
                // a forming bank is the whole cloud small, grown about its heart (its puffs still overlapping), its outer
                // puffs swelling in last; dissolving, the same backwards
                float g = lerp(0.2, 1.0, smoothstep(0.0, 1.0, life));
                float3 heart = TransformObjectToWorld(a.uv3);
                cw = heart + (cw - heart) * g;
                heartW = heart;
                // (a late puff swells from nothing right beside the ones already there, never as a lone half-size ball)
                float lifeP = smoothstep(0.0, 1.0, saturate((life * 1.6 - a.uv2.z * 0.6) * 2.0));
                R *= g * lifeP * (1.0 + drift.w * sin(t * drift.z + seed * 40.0));
            }
            float3 blown = float3(_ToonWind.x, 0, _ToonWind.z) * ((u - 0.5) * drift.y);
            cw += blown;
            o.h = heartW + blown;
            float3 cv = TransformWorldToView(cw);
            float dist = max(-cv.z, 0.01);
            float mPerPx = dist / (abs(UNITY_MATRIX_P[1][1]) * 0.5 * _ScreenParams.y);
            float2 corner = a.uv0.xy;
            if (rain)
            {
                // a shaft stands upright, turned to the camera round the vertical
                float3 right = float3(UNITY_MATRIX_V[0].x, 0, UNITY_MATRIX_V[0].z);
                right /= max(length(right), 1e-4);
                o.w.xyz = cw + right * (corner.x * R * stretch) + float3(0, corner.y * R, 0);
                o.positionCS = TransformWorldToHClip(o.w.xyz);
            }
            else
            {
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                o.w.xyz = cw + (right * corner.x * stretch + up * corner.y) * R;
                o.positionCS = TransformWViewToHClip(cv + float3(corner.x * stretch * R, corner.y * R, 0));
            }
            o.w.w = ComputeFogFactor(o.positionCS.z);
            // (a stretched puff is a flattened ball: deeper than it is tall, not as deep as it is wide)
            // (each a little deeper or shallower than the next: two balls the same size side by side would meet in a
            // straight seam)
            o.c = float4(corner, R * lerp(1.0, stretch, 0.5) * _Round * lerp(0.7, 1.15, frac(seed * 7.13)), seed * 6.2832);
            // the flat base only reads from the side: looking up at a bank from under it, the cut would slice every puff at
            // a different place on screen, so it (and the belly band) sinks away and the puffs stay round
            float under = smoothstep(0.25, 0.5, normalize(cw - GetCameraPositionWS()).y);
            float baseY = a.uv1.x - under * 4.0 * R;
            // fly into a puff and it thins away (dithered) rather than filling the screen; a rain shaft fades with its storm
            // and a puff so close it would fill a third of the screen thins away too: one flat disc that size reads as a
            // ball stuck to the lens, not a cloud; rain only falls once its storm has grown
            float pxFrac = R / (mPerPx * _ScreenParams.y);
            float fade = rain ? smoothstep(0.55, 0.85, life) : saturate((length(cv) - R * 0.6) / (R * 0.9)) * saturate((_NearFill - pxFrac) / 0.25);
            o.d = float4(baseY, a.uv1.y, a.uv1.z, fade);
            // lightning: a storm flickers twice, every eight seconds or so, each storm to its own beat
            float fl = frac(t * 0.12 + phase * 5.3);
            float flash = (kind > 0.5 && kind < 1.5) || rain ? (fl < 0.008 || abs(fl - 0.016) < 0.003 ? 1.0 : 0.0) : 0.0;
            o.e = float4(0, 0, R, flash * step(0.3, life));
            o.k = float4(kind, stretch, mPerPx, phase);
            return o;
        }

        // the puff's edge at this point, in radii: round bumps with cusps between them (ToonFx's CloudShape)
        float Lobe(float2 uv, float turn, float lobes)
        {
            float a = atan2(uv.y, uv.x) - turn;
            // (big bumps, with smaller ones riding them out of step: a cumulus' cauliflower edge, not a cookie's)
            return 0.80 + 0.13 * pow(abs(sin(a * lobes * 0.5)), 0.55) + 0.07 * pow(abs(sin(a * (lobes * 1.5 + 1.0) + turn * 1.7)), 0.6);
        }

        void Dither(float4 positionCS, float fade)
        {
            if (fade >= 1) return;
            static const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            uint2 p = (uint2)positionCS.xy % 4;
            if (fade * 16 <= bayer[p.y * 4 + p.x] + 0.5) discard;
        }

        // (the air takes a far bank too, a little less than the land under it, so the banks step back into the distance)
        half3 Fogged(half3 c, float4 w) { c = ToonAtmosphere(c, w.xyz, _FogAmount); return lerp(c, MixFog(c, w.w), _FogAmount); }

        // a rain shaft: slanting dashes falling, ragged at its sides, thinning out toward the ground; and when the storm
        // flashes, a zigzag bolt down the middle
        half4 Rain(Varyings i)
        {
            float2 uv = i.c.xy;
            float R = i.e.z, W = R * i.k.y, wx = uv.x * W, wy = uv.y * R;
            float px = i.k.z;
            if (i.e.w > 0.5)
            {
                float y8 = (1 - uv.y) * 5.0, seg = floor(y8);
                float x0 = Hash(seg + i.k.w * 91.0) - 0.5, x1 = Hash(seg + 1 + i.k.w * 91.0) - 0.5;
                float xb = lerp(x0, x1, frac(y8)) * 0.7 * W;
                if (abs(wx - xb) < max(4.0, 2.2 * px) && uv.y > -0.4) return half4(Fogged(_FlashCol.rgb, i.w), 1);
            }
            float spacing = max(12.0, 5.0 * px), slant = wx + wy * 0.28;
            float col = floor(slant / spacing), f = frac(slant / spacing);
            float dash = frac((wy + _ToonTime * 60.0) / (spacing * 6.0) + Hash(col));
            if (f > 0.3 || dash > 0.72) discard;
            if (abs(uv.x) > 0.9 - 0.35 * Hash(col * 3.1)) discard;
            Dither(i.positionCS, i.d.w * saturate((uv.y + 1.0) / 0.9));
            return half4(Fogged(_RainCol.rgb, i.w), 1);
        }
        float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        // smooth value noise (0-1): the brush's wobble along the edge of the light
        float Noise(float2 p)
        {
            float2 c = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(Hash2(c), Hash2(c + float2(1, 0)), f.x), lerp(Hash2(c + float2(0, 1)), Hash2(c + float2(1, 1)), f.x), f.y);
        }
        ENDHLSL

        // the puff, painted: one mass lit from the sun, warm white tops over cool shaded undersides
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
            Varyings vert(Attributes a) { return Build(a); }
            half4 frag(Varyings i, out float depth : CLOUD_DEPTH) : SV_Target
            {
                depth = i.positionCS.z;
                if (i.k.x > 3.5) return Rain(i);
                float2 uv = i.c.xy;
                float edge = Lobe(uv, i.c.w, i.d.z);
                float rr = length(uv) / edge;
                if (rr > 1.0) discard;
                int k = (int)round(i.k.x);
                // the base: level, but drawn by hand (a slow wave along it that the puffs of one bank share)
                float H = max(i.d.y - i.d.x, 1.0);
                float wave = (sin(i.w.x * 7.0 / H + i.k.w * 40.0) + sin(i.w.z * 9.0 / H + i.k.w * 17.0)) * 0.025 * H;
                if (i.w.y < i.d.x + wave) discard;
                Dither(i.positionCS, i.d.w);

                // the puff as the front of a ball: its depth, and the way it faces
                float nz = sqrt(saturate(1.0 - rr * rr));
                float3 pv = TransformWorldToView(i.w.xyz);
                pv.z += i.c.z * nz;
                float4 hc = TransformWViewToHClip(pv);
                depth = hc.z / hc.w;
                float3 nv = float3(uv / edge, nz);
                float3 nw = UNITY_MATRIX_V[0].xyz * nv.x + UNITY_MATRIX_V[1].xyz * nv.y + UNITY_MATRIX_V[2].xyz * nv.z;
                // bent toward the way the whole bank bulges here, so the bank is shaded as one mass and its billows only
                // model its surface
                float3 out3 = i.w.xyz - i.h;
                out3.y *= 1.6;
                float3 bank = out3 / max(length(out3), 1e-3);
                float3 N = normalize(nw * 0.25 + bank + float3(0, 0.15, 0));
                float3 L = _ToonSunDir.xyz;
                float3 view = normalize(i.w.xyz - GetCameraPositionWS());
                // (each billow is lit as if the light came from a little higher and a little nearer the eye than the sun:
                // its dome lit, its underside in a curved crescent of shade, never a straight cut across the ball, which is
                // all a sun off to the side would give)
                // (and each billow's light swung a little its own way, so the creases of a tower don't line up in tiers)
                float sw = i.c.w * 1.7;
                float3 Lb = normalize(L + float3(0.3 * cos(sw), 0.3, 0.3 * sin(sw)) - view * 0.75);
                float h = saturate((i.w.y - i.d.x) / H);
                // (the wobble rides the billow, so it moves with it and is the same on each billow's neighbours)
                float brush = Noise(nv.xy * 1.7 + i.c.w * 3.0) * 0.6 + Noise(nv.xy * 4.3 + i.c.w * 7.0) * 0.4;
                // light: the sun on what faces it, more of it the higher up the bank, and a dark underside
                // (on the side of the bank away from the sun the billows only just show: a shaded flank is one soft cool
                // tone, not a stack of lit ledges)
                float massL = dot(N, L) * 0.5 + 0.5;
                float billowL = dot(nw, Lb) * 0.5 * lerp(0.35, 1.0, smoothstep(0.3, 0.7, massL)) + 0.5;
                float v = massL * 0.62 * _Mass + billowL * 0.36 * _Billow + h * 0.28 - 0.1;
                if (k != 2) v -= (1.0 - smoothstep(0.0, 0.22, h)) * 0.22;
                v += (brush - 0.5) * _Brush;

                half3 lit = _KindLit[k].rgb, shade = _KindShade[k].rgb, belly = _KindBelly[k].rgb;
                if (i.e.w > 0.5) { lit = _FlashCol.rgb; shade = lerp(shade, _FlashCol.rgb, 0.55); belly = lerp(belly, _FlashCol.rgb, 0.35); }
                half3 mid = lerp(shade, lit, 0.5);
                // the shade is soft (belly melting into shade), the light's edge crisper, and the tops warmest
                float s = _Soft;
                half3 col = lerp(belly, shade, smoothstep(0.05, 0.36, v));
                col = lerp(col, mid, smoothstep(0.46 - s, 0.46 + s, v));
                col = lerp(col, lit * 0.96 + mid * 0.04, smoothstep(0.62 - s, 0.62 + s, v));
                col = lerp(col, lit, smoothstep(0.7, 0.95, v));   // (and the light still rounds on over the tops)
                // (and in full sun each billow still turns: a pale cool crescent where it rounds away, so a sunlit top is
                // a heap of billows, not one flat white)
                float litMask = smoothstep(0.62 - s, 0.62 + s, v);
                col = lerp(col, lerp(lit, mid, 0.55), smoothstep(0.47, 0.3, billowL) * litMask);
                // a silver lining: with the sun behind a cloud its rim glows
                float rim = smoothstep(0.72, 1.0, rr) * smoothstep(0.35, 0.95, dot(view, L));
                col = lerp(col, lit, rim * 0.85);
                // far banks step back: their shade lifts and they take the horizon's blue
                float far = smoothstep(0.2, 1.0, length(i.w.xyz - GetCameraPositionWS()) / _Far);
                col = lerp(col, lerp(col, mid, 0.6), far * 0.5);
                col = lerp(col, unity_FogColor.rgb, far * 0.2);
                return half4(Fogged(col, i.w), 1);
            }
            ENDHLSL
        }
    }
}
