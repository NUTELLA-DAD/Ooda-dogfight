// The clouds' shadows on the land and the water (ToonCloudShadow): patches of cool shade that lie under the clouds you
// can see and drift with them. It reads the same baked cloud volume the sky draws (256 x 64 x 256 over the island, set by
// Scripts/Fx/CloudShadows.cs): from the point on the ground it goes up toward the sun to two heights inside the cloud
// layer and asks how much cloud is there. Two reads of a small texture, no marching. Valley mist casts nothing. The
// edge is broken up by noise, so it reads as a painted edge and not as the volume's 170 m cells.
// Include after LandNoise.hlsl.
#ifndef OODA_TOON_CLOUD_SHADOW_INCLUDED
#define OODA_TOON_CLOUD_SHADOW_INCLUDED

TEXTURE3D(_CloudShadowField); SAMPLER(sampler_CloudShadowField);
float4 _CloudShadowMin;      // xyz: the volume's lowest corner, world m
float4 _CloudShadowSize;     // xyz: its size, m
float4 _CloudShadowParams;   // x: how much of the sun a cloud takes (0 = off), y, z: the two heights read, m, w: the cover that casts a shadow
float _ToonTime;             // real seconds (ToonSky's clock)
float4 _ToonWind;            // xz: the wind's direction, w: a time scale

float CloudShadowCover(float3 ws, float3 toSun, float height, float3 drift)
{
    // (a low sun would throw the shadow tens of kilometres: held to about 10 degrees)
    float up = max(height, ws.y + 200.0) - ws.y;
    float3 p = ws + toSun * (up / max(toSun.y, 0.18));
    p.y = ws.y + up;
    float3 uvw = (p - drift - _CloudShadowMin.xyz) / max(_CloudShadowSize.xyz, 1.0);
    float2 edge = min(uvw.xz, 1.0 - uvw.xz);
    float inside = smoothstep(0.0, 0.04, min(edge.x, edge.y)) * step(uvw.y, 1.0);
    float4 f = SAMPLE_TEXTURE3D_LOD(_CloudShadowField, sampler_CloudShadowField, saturate(uvw), 0);
    float mist = smoothstep(0.30, 0.45, f.g) * (1.0 - smoothstep(0.62, 0.85, f.g));
    return f.r * inside * (1.0 - mist);
}

// How much of the sun reaches a point past the clouds: 1 in the clear, less under one.
half ToonCloudShadow(float3 ws, float3 toSun)
{
    if (_CloudShadowParams.x < 0.01) return 1.0;
    float3 drift = float3(_ToonWind.x, 0.0, _ToonWind.z) * (_ToonTime * _ToonWind.w * 10.0);   // as VolumetricClouds.shader drifts them
    float cover = max(CloudShadowCover(ws, toSun, _CloudShadowParams.y, drift), CloudShadowCover(ws, toSun, _CloudShadowParams.z, drift));
    float brush = (LandNoise2((ws.xz - drift.xz) / 420.0) - 0.5) * 0.34 * smoothstep(0.05, 0.25, cover);
    float shade = smoothstep(_CloudShadowParams.w - 0.09, _CloudShadowParams.w + 0.09, cover + brush);
    return 1.0 - shade * _CloudShadowParams.x;
}

#endif
