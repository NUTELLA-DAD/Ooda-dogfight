// The toon light for the land (ToonTerrain, ToonLand): the planes' two tones (ToonLit) with a third, softer band in the
// lit side, so a hill reads as lit, turning and shaded like a painted one. The shade takes the same cool tint as the
// aircraft, so the planes sit in the world instead of on top of it. The sunlit side is warmed a little (the concept's
// peach rock and honey fields), and the cast shadows land in the shade tone, banded, not as soft grey.
// Include after the material's CBUFFER, which must declare _ShadeColor, _LitTint, _Ambient, _BandEdge, _BandSoft, _MidBand.
#ifndef OODA_TOON_LAND_INCLUDED
#define OODA_TOON_LAND_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

#include "LandNoise.hlsl"
#include "ToonAtmosphere.hlsl"

half3 ToonLandLight(half3 base, float3 positionWS, half3 N)
{
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
    sun.color = clamp(sun.color, 0, 16);     // a first frame can arrive before the lighting is set up
    half shadow = sun.shadowAttenuation * sun.distanceAttenuation;
    half ndl = dot(N, sun.direction);

    // lit or shade, with a painterly brush-soft terminator; a cast shadow is shade too
    half soft = _BandSoft * lerp(1.0, 1.35, _ToonGhibli);
    half lit = smoothstep(_BandEdge - soft, _BandEdge + soft, ndl) * smoothstep(0.32, 0.68, shadow);
    // inside the lit side, a step down where the slope turns away from the sun
    half full = smoothstep(_BandEdge + 0.36 - soft * 1.4, _BandEdge + 0.36 + soft * 1.4, ndl);
    half3 sky = clamp(SampleSH(N), 0, 8) * _Ambient;

    // Ghibli colour-temperature split: golden afternoon sunlit warmth vs deep painted cerulean-indigo shadows
    half3 warmLit = lerp(_LitTint.rgb, _LitTint.rgb * half3(1.04, 0.99, 0.89), _ToonGhibli);
    half3 coolShade = lerp(_ShadeColor.rgb, half3(0.43, 0.52, 0.78), _ToonGhibli);
    half3 litCol = (sun.color * warmLit + sky * 0.38) * lerp(1 - _MidBand, 1, full);

    // upward-facing surfaces in shadow catch luminous blue sky wash (keeps valley shadows painterly, never muddy)
    half skyWash = saturate(N.y * 0.5 + 0.5);
    half3 shadeCol = coolShade * (sun.color * 0.48 + sky * lerp(1.0, 1.28, _ToonGhibli * skyWash));
    // a painter's shadow keeps chromatic richness instead of turning dull grey
    half lum = dot(base, half3(0.2126, 0.7152, 0.0722));
    half3 richShadeBase = lerp(base, saturate(lerp(lum.xxx, base, 1.18)), _ToonGhibli);
    return lerp(richShadeBase * shadeCol, base * litCol, lit);
}

#endif
