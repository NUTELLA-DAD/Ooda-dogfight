// Realistic physically-inspired terrain lighting & shared triplanar GPU micro-detail (ToonTerrain, ToonLandModel).
// When _ToonGhibli > 0.5 (default), slopes receive smooth continuous sunlit diffuse, real cast shadows, deep crevice AO,
// rich sky/ground hemisphere bounce, and subtle specular sheen on wet coastal sand, alpine snow crystals, and glazed rock.
// When -nolook (_ToonGhibli <= 0.5), the original two-tone banded cel lighting is preserved intact for A/B comparisons.
// Include after the material's CBUFFER, which must declare _ShadeColor, _LitTint, _Ambient, _BandEdge, _BandSoft, _MidBand.
#ifndef OODA_TOON_LAND_INCLUDED
#define OODA_TOON_LAND_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

#include "LandNoise.hlsl"
#include "ToonAtmosphere.hlsl"
#include "ToonCloudShadow.hlsl"

TEXTURE2D(_TerrainDetailTex); SAMPLER(sampler_TerrainDetailTex);
TEXTURE2D(_TerrainNormTex);   SAMPLER(sampler_TerrainNormTex);
float _TerrainDetailReady;

// Samples GPU-baked triplanar micro-detail & tangent-space normal offsets at a given world metre scale.
// Outputs detail RGBA (R: rock fissures, G: scree/soil grain, B: meadow mottling, A: wind-rippled sand/sastrugi),
// plus world-space normal perturbation vectors rockOff (craggy cliffs/strata) and softOff (sand/snow/soil).
void SampleTerrainTriplanar(float3 p, float3 N, float scaleM, out half4 detail, out float3 rockOff, out float3 softOff)
{
    if (_TerrainDetailReady < 0.5)
    {
        detail = half4(0.5, 0.5, 0.5, 0.5);
        rockOff = float3(0, 0, 0);
        softOff = float3(0, 0, 0);
        return;
    }

    float3 w = pow(abs(N), 4.0);
    w /= max(w.x + w.y + w.z, 1e-4);

    float inv = 1.0 / max(scaleM, 1.0);
    float2 uvY = p.xz * inv;
    float2 uvX = float2(p.z * inv + 0.17, p.y * inv * 1.18);
    float2 uvZ = float2(p.x * inv + 0.43, p.y * inv * 1.18);

    half4 dY = SAMPLE_TEXTURE2D(_TerrainDetailTex, sampler_TerrainDetailTex, uvY);
    half4 dX = SAMPLE_TEXTURE2D(_TerrainDetailTex, sampler_TerrainDetailTex, uvX);
    half4 dZ = SAMPLE_TEXTURE2D(_TerrainDetailTex, sampler_TerrainDetailTex, uvZ);
    detail = dY * w.y + dX * w.x + dZ * w.z;

    half4 nY = SAMPLE_TEXTURE2D(_TerrainNormTex, sampler_TerrainNormTex, uvY) * 2.0 - 1.0;
    half4 nX = SAMPLE_TEXTURE2D(_TerrainNormTex, sampler_TerrainNormTex, uvX) * 2.0 - 1.0;
    half4 nZ = SAMPLE_TEXTURE2D(_TerrainNormTex, sampler_TerrainNormTex, uvZ) * 2.0 - 1.0;

    // Project each plane's local XY normal slopes into world space (signed by face direction to prevent inverted slopes).
    float sy = N.y >= 0.0 ? 1.0 : -1.0;
    float sx = N.x >= 0.0 ? 1.0 : -1.0;
    float sz = N.z >= 0.0 ? 1.0 : -1.0;

    rockOff = float3(nY.x * sy, 0.0, nY.y * sy) * w.y
            + float3(0.0, nX.y * sx, nX.x * sx) * w.x
            + float3(nZ.x * sz, nZ.y * sz, 0.0) * w.z;

    softOff = float3(nY.z * sy, 0.0, nY.w * sy) * w.y
            + float3(0.0, nX.w * sx, nX.z * sx) * w.x
            + float3(nZ.z * sz, nZ.w * sz, 0.0) * w.z;
}

half3 ToonLandLightEx(half3 base, float3 positionWS, half3 N, half ao, half specStrength, half roughness)
{
    // the shadow is looked up a little way out from the surface, further out the more the light grazes it and the coarser
    // the far shadow maps get: a wall the sun only skims was covered in dark scratches
    float graze = 1.0 - saturate(dot(N, GetMainLight().direction));
    float lift = _ToonGhibli * (0.35 + 0.65 * graze) * clamp(length(GetCameraPositionWS() - positionWS) * 0.012, 1.5, 9.0);
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS + N * lift));
    sun.color = clamp(sun.color, 0, 16);     // a first frame can arrive before the lighting is set up
    half shadow = sun.shadowAttenuation * sun.distanceAttenuation;
    half ndl = dot(N, sun.direction);

    if (_ToonGhibli <= 0.5)
    {
        // Legacy -nolook banded cel shading (preserved for A/B comparison)
        half lit = smoothstep(_BandEdge - _BandSoft, _BandEdge + _BandSoft, ndl) * smoothstep(0.32, 0.68, shadow);
        half full = smoothstep(_BandEdge + 0.36 - _BandSoft * 1.4, _BandEdge + 0.36 + _BandSoft * 1.4, ndl);
        half3 sky = clamp(SampleSH(N), 0, 8) * _Ambient;
        half3 litCol = (sun.color * _LitTint.rgb + sky * 0.38) * lerp(1 - _MidBand, 1, full);
        half3 shadeCol = _ShadeColor.rgb * (sun.color * 0.48 + sky);
        return lerp(base * shadeCol, base * litCol, lit);
    }

    // ---- Crisp 3-band storybook toon cel-shading (warm sunlit planes snapping cleanly into luminous cobalt-periwinkle shadows) ----
    // Step 1: crisp cel shadow terminator with real cast-shadow cutoff
    // (a cloud takes most of the sun but not all of it, so land under one is cooler and quieter, not in the dark)
    half castShad = smoothstep(0.30, 0.68, shadow) * ToonCloudShadow(positionWS, sun.direction);
    half litBand  = smoothstep(-0.02, 0.24, ndl) * castShad;     // (soft enough that a hill rolls into its shade)
    // Step 2: bright sun-facing crown highlight band for chiseled peaks, ridges, and rolling hilltops
    half crownBand = smoothstep(0.42, 0.84, ndl) * castShad;
    // Slight smooth micro-modulation inside each cel band so faceted rock relief still reads crisply
    half bandDetail = lerp(0.93, 1.05, saturate(ndl * 0.65 + 0.35)) * lerp(0.84, 1.04, ao);

    // Rich luminous cobalt-periwinkle / lavender atmospheric sky bounce in shadow (never black or muddy grey!)
    half3 sh = clamp(SampleSH(N), 0, 8);
    half skyUp = saturate(N.y * 0.5 + 0.5);
    half sunLuma = saturate(dot(sun.color, half3(0.30, 0.55, 0.15)));
    half3 skyRef = max(sh, half3(0.40, 0.51, 0.72) * max(sunLuma, 0.35)) * max(_Ambient, 0.72);
    half3 shadeTint = lerp(half3(0.60, 0.67, 0.86), half3(0.74, 0.83, 0.97), skyUp * 0.58);
    // (light enough that a shaded cliff is a soft blue-grey, as in the concept art, and not navy)
    half3 minCobalt = half3(0.655, 0.695, 0.775) * max(sunLuma, 0.16);
    half3 shadowLight = max(skyRef * shadeTint, minCobalt) * lerp(0.76, 1.0, ao);

    // Balanced warm storybook sunlight (preserves saturated apricot desert sand and lush spring-emerald meadows without neon clipping)
    half3 warmSun = sun.color * lerp(half3(0.96, 0.93, 0.87), _LitTint.rgb * half3(0.98, 0.95, 0.89), 0.55);
    half3 litLight = (warmSun * lerp(0.74, 0.90, crownBand) + skyRef * 0.22) * bandDetail;

    half3 shaded = base * lerp(shadowLight, litLight, litBand);

    // Subtle crisp sunlit rim highlight on grazing peaks, mesas, and cliff edges
    float3 V = normalize(GetCameraPositionWS() - positionWS);
    half ndv = saturate(dot(N, V));
    // (a soft bloom of light toward the edge: with a crisp one every ridge had a pale line drawn along it)
    half rim = pow(1.0 - ndv, 3.0) * saturate(ndl + 0.20) * castShad;
    shaded += base * sun.color * half3(0.22, 0.20, 0.15) * (rim * 0.26);

    // Subtle crisp cel specular accent (wet coastal sand, snow sparkle, glazed stone)
    if (specStrength > 0.005 && castShad > 0.1)
    {
        float3 H = normalize(sun.direction + V);
        half ndh = saturate(dot(N, H));
        half specPow = lerp(72.0, 16.0, saturate(roughness));
        half spec = smoothstep(0.35, 0.65, pow(ndh, specPow)) * castShad * specStrength * 0.55;
        shaded += sun.color * spec;
    }

    return shaded;
}

half3 ToonLandLight(half3 base, float3 positionWS, half3 N)
{
    return ToonLandLightEx(base, positionWS, N, 1.0, 0.0, 0.85);
}

#endif

