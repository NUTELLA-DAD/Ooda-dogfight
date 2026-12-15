// The toon sky (ToonSky.cs): a saturated gradient from a deep blue overhead through a bright azure to a pale cyan
// horizon, a warm glow on the horizon under the sun, and the sun itself as a flat disc in two flat rings, like the
// cel-shaded smoke and clouds. The colours and the sun's direction are set by ToonSky.cs.
Shader "Ooda/ToonSky"
{
    Properties
    {
        _Zenith ("Overhead", Color) = (0.106, 0.31, 0.85, 1)
        _High ("Upper sky", Color) = (0.18, 0.56, 0.95, 1)
        _Horizon ("Horizon", Color) = (0.62, 0.91, 1, 1)
        _Glow ("Horizon glow under the sun", Color) = (1, 0.84, 0.65, 1)
        _Ground ("Below the horizon", Color) = (0.45, 0.72, 0.86, 1)
        _Sun ("Sun", Color) = (1, 0.98, 0.9, 1)
        _SunRing ("Sun's rings", Color) = (1, 0.94, 0.69, 1)
        _SunSize ("Sun's radius (radians)", Float) = 0.035
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _High, _Horizon, _Glow, _Ground, _Sun, _SunRing;
                float _SunSize;
            CBUFFER_END
            float4 _ToonSunDir;
            float _ToonGhibli;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes a)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(a.positionOS.xyz);
                o.dir = a.positionOS.xyz;
                return o;
            }

            // 1 inside edge, 0 outside, a pixel's blend between
            float Inside(float x, float edge) { float aa = max(fwidth(x), 1e-5); return saturate((edge - x) / aa + 0.5); }

            // The far cloud line: a row of flat cumulus heads standing on the horizon, in banks with clear gaps between,
            // the way a painted sky closes its distance. All from the direction, nothing to tile: two rows of round heads
            // (the second half a step along, so they overlap), their heights from a hash that wraps once round the compass.
            float SkyHash(float i, float n) { i = fmod(i + n, n); return frac(sin(i * 127.1 + n * 3.7) * 43758.5453); }
            float SkyWave(float az, float n)   // smooth, 0..1, wrapping
            {
                float x = az * n, i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(SkyHash(i, n), SkyHash(i + 1, n), f);
            }
            float SkyHash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float SkyNoise2(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(SkyHash2(c), SkyHash2(c + float2(1, 0)), f.x),
                            lerp(SkyHash2(c + float2(0, 1)), SkyHash2(c + float2(1, 1)), f.x), f.y);
            }
            float SkyHeads(float az, float n, float shift)
            {
                float x = az * n + shift, i = floor(x), f = frac(x) * 2 - 1;
                return sqrt(saturate(1 - f * f)) * lerp(0.35, 1.0, SkyHash(i, n + shift * 2));
            }
            // x: how much of the pixel is far cloud, y: 1 on its sunlit heads, 0 in its flat shaded base
            float2 FarClouds(float3 d)
            {
                float az = atan2(d.z, d.x) / 6.2831853 + 0.5;
                float bank = smoothstep(0.46, 0.72, SkyWave(az, 7) * 0.68 + SkyWave(az, 17) * 0.32);
                float heads = max(SkyHeads(az, 96, 0), SkyHeads(az, 64, 0.5) * 0.82);
                heads = max(heads, SkyHeads(az, 150, 0.25) * 0.58);
                // (a bank tapers to nothing at its ends: no step, so no cut edge)
                float top = (0.004 + 0.028 * heads) * bank;
                float aa = max(fwidth(d.y), 1e-5);
                float inside = saturate((top - d.y) / aa + 0.5) * smoothstep(0.0, 0.004, top);
                float lit = saturate((d.y - top * 0.36) / aa + 0.5);
                return float2(inside, lit);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sun = normalize(_ToonSunDir.xyz + float3(0, 1e-4, 0));
                float h = d.y;
                float upness = saturate(h);
                // (two overlapping, smooth ramps: no seam where one hands over to the other)
                half3 c = lerp(_Horizon.rgb, _High.rgb, 1 - exp(-upness * 6.5));
                c = lerp(c, _Zenith.rgb, smoothstep(0.06, 0.92, upness));
                // (below the horizon it stays the horizon's colour, which is the fog's: the fogged sea out at the far clip
                // meets it with no seam)
                // the warm sunlit air along the horizon on the sun's side: lifted cleanly toward golden cream instead of
                // desaturating through grey where orange meets deep blue
                float2 dx = d.xz / max(length(d.xz), 1e-4), sx = sun.xz / max(length(sun.xz), 1e-4);
                float toward = saturate(dot(dx, sx) * 0.5 + 0.5);
                float glow = toward * toward * toward * smoothstep(0.0, 0.10, h) * (1 - smoothstep(0.10, 0.42, h));
                half3 warmSky = max(c, _Glow.rgb * lerp(0.92, 1.05, _ToonGhibli));
                c = lerp(c, lerp(_Glow.rgb, warmSky, 0.65 * _ToonGhibli), glow * lerp(0.75, 0.62, _ToonGhibli));

                // delicate painted high-altitude cirrus wisps brushed organically across the upper dome
                if (_ToonGhibli > 0.5 && h > 0.08)
                {
                    float2 skyUV = d.xz / (h + 0.30);
                    float2 wUV = float2(skyUV.x * 0.80 + skyUV.y * 0.60, -skyUV.x * 0.60 + skyUV.y * 0.80);
                    // domain-warped clusters so wisps drift naturally in feathery patches rather than straight lines
                    float2 warp = float2(SkyNoise2(wUV * 1.15 + 2.3), SkyNoise2(wUV * 1.15 + 9.7)) - 0.5;
                    float2 pUV = wUV + warp * 1.35;
                    float patchMask = smoothstep(0.46, 0.76, SkyNoise2(pUV * 0.72 + 4.1));
                    float wisp = SkyNoise2(float2(pUV.x * 1.1, pUV.y * 3.1 + warp.x * 1.6)) * 0.65
                               + SkyNoise2(float2(pUV.x * 2.7, pUV.y * 6.4 - warp.y * 1.4)) * 0.35;
                    float veil = smoothstep(0.58, 0.84, wisp) * patchMask;
                    veil *= smoothstep(0.08, 0.28, h) * (1.0 - smoothstep(0.52, 0.88, h));
                    half3 cirrusCol = lerp(half3(0.95, 0.98, 1.0), half3(1.0, 0.97, 0.90), pow(toward, 2.0));
                    c = lerp(c, cirrusCol, veil * 0.17);
                }

                // the far cloud line, pale in the distance's air with warm sunlit crowns
                float2 fc = FarClouds(d);
                half3 farShade = lerp(half3(0.74, 0.80, 1.0), half3(0.70, 0.82, 0.98), _ToonGhibli);
                half3 farLit = lerp(half3(1.0, 0.99, 0.97), half3(1.0, 0.98, 0.92), _ToonGhibli);
                half3 farCol = lerp(farShade, farLit, fc.y);
                farCol = lerp(farCol, _Glow.rgb, glow * 0.42 + toward * toward * 0.16);
                farCol = lerp(farCol, _Horizon.rgb, lerp(0.38, 1.0, 1 - smoothstep(-0.035, 0.0, h)));
                c = lerp(c, farCol, fc.x);

                // the sun: a luminous atmospheric bloom, two soft golden rings, and a bright warm disc
                float cosA = dot(d, sun), ang = acos(clamp(cosA, -1, 1));
                c += _Glow.rgb * pow(saturate(cosA), 7.0) * (0.14 * _ToonGhibli);
                c += _SunRing.rgb * pow(saturate(cosA), 48.0) * lerp(0.22, 0.34, _ToonGhibli);
                c = lerp(c, _SunRing.rgb, 0.24 * Inside(ang, _SunSize * 2.9));
                c = lerp(c, _SunRing.rgb, 0.46 * Inside(ang, _SunSize * 1.75));
                c = lerp(c, _Sun.rgb, Inside(ang, _SunSize));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
