// Shared by ToonCloud.shader (the puffs) and ToonCloudHaze.shader (the wisps and cirrus): the vertex layout, the
// billboard (Build), the puff's outline (Lobe), the rain, the fog, and the bank's tone (CloudTone).
// Include after Core.hlsl.
#ifndef OODA_TOON_CLOUD_CORE_INCLUDED
#define OODA_TOON_CLOUD_CORE_INCLUDED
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
    float _Haze;
    float _HazeGrow;
    float _Strokes;
    float _StrokeSize;
    float _StrokeTint;
    float _StrokeTone;
CBUFFER_END

float4 _ToonSunDir;
#include "ToonAtmosphere.hlsl"
#include "ToonBrush.hlsl"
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
    float4 e : TEXCOORD3;   // the base as it really is (x: d.x sinks from below), billow (y: 1 a billow riding a puff, 0 a puff), radius (z), lightning (w)
    float4 k : TEXCOORD4;   // kind, stretch, metres a pixel, phase
    float3 h : TEXCOORD5;   // the bank's heart (world)
};

float Hash(float x) { return frac(sin(x * 12.9898 + 4.1414) * 43758.5453); }

// grow: the quad drawn this many times the puff's size (1 for the puff; more for the haze round it); push: how far back
// along the view ray it is drawn, in radii, at the same size on screen (the haze sits behind its bank, so it shows round
// the bank's outline and in its gaps, never as lighter discs over the bank's own puffs)
Varyings Build(Attributes a, float grow, float push)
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
        // a billow riding a puff (uv2.w) shrinks away once it is only a few pixels across: far off, a heap of tiny
        // billows only frays the bank's outline into pixel noise, and the puff under it already carries the shape
        if (a.uv2.w > 0.5)
        {
            float dR = max(-TransformWorldToView(cw).z, 0.01);
            R *= smoothstep(2.0, 6.0, R * abs(UNITY_MATRIX_P[1][1]) * 0.5 * _ScreenParams.y / dR);
        }
    }
    float3 blown = float3(_ToonWind.x, 0, _ToonWind.z) * ((u - 0.5) * drift.y);
    cw += blown;
    o.h = heartW + blown;
    float3 cv = TransformWorldToView(cw);
    float dist = max(-cv.z, 0.01);
    float mPerPx = dist / (abs(UNITY_MATRIX_P[1][1]) * 0.5 * _ScreenParams.y);
    float2 corner = a.uv0.xy * grow;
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
        float3 pq = cv + float3(corner.x * stretch * R, corner.y * R, 0);
        pq *= (dist + push * R) / dist;
        o.positionCS = TransformWViewToHClip(pq);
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
    o.e = float4(a.uv1.x, a.uv2.w, R, flash * step(0.3, life));
    o.k = float4(kind, stretch, mPerPx, phase);
    return o;
}

// the puff's edge at this point, in radii: round bumps with cusps between them (ToonFx's CloudShape)
float Lobe(float2 uv, float turn, float lobes)
{
    float a = atan2(uv.y, uv.x) - turn;
    // (big bumps, with smaller ones riding them out of step: a cumulus' cauliflower edge, not a cookie's)
    // (gentle: the bank's outline comes from its puffs and billows heaped together, each only softly bumped)
    // (the small bumps rounder and shallower than the big ones: sharp little cusps between them read as a torn, rough
    // edge from any distance, not as a billow)
    return 0.84 + 0.11 * pow(abs(sin(a * lobes * 0.5)), 0.6) + 0.03 * pow(abs(sin(a * (lobes * 1.5 + 1.0) + turn * 1.7)), 0.9);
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

// how much a puff's own roundness shows: all of it while it is a good few pixels across, fading out as it shrinks toward
// a pixel (far banks are painted as their mass alone, not as noise)
float BillowShow(Varyings i) { return smoothstep(4.0, 14.0, i.e.z / max(i.k.z, 1e-3)); }

// The bank's tone at p, painted in three crisp tones with a little brush wobble on their edges: warm cream where a
// billow's top catches the sun, a light blue half tone, and a blue-grey shadow in the creases, under the billows and on
// the bank's shaded side and base. Which side of the bank is lit and which in shade comes from the bank's own shape (an
// upright body round its heart, domed on top, tucked under at its base) and height; each billow (bn, the way its ball
// faces; the small billows riding the puffs most, the big puffs of the body only a little) carves that up into a lit dome
// with a pocket of shade tucked under it, so the whole tower still reads as one mass. Far banks fade into the horizon's
// haze.
half3 CloudTone(Varyings i, float3 p, float3 bn, int k)
{
    float H = max(i.d.y - i.e.x, 1.0);
    float h = saturate((p.y - i.e.x) / H);
    float3 radial = float3(p.x - i.h.x, 0, p.z - i.h.z);
    radial = dot(radial, radial) > 1e-2 ? normalize(radial) : float3(0, 0, 0);
    float ny = clamp((h - 0.42) * 2.2, -0.95, 1.0);
    float3 bank = radial * sqrt(1.0 - ny * ny) + float3(0, ny, 0);
    float3 L = _ToonSunDir.xyz;
    float massL = dot(normalize(bank + float3(0, 0.12, 0)), L) * 0.5 + 0.5;
    float3 nb = dot(bn, bn) > 0.01 ? bn : bank;
    // (each billow lit as if from a little above the sun and toward the eye: a bright dome with a curved pocket of shade
    // tucked under it, never a straight cut across it)
    float3 view = normalize(p - GetCameraPositionWS());
    float bilL = dot(nb, normalize(L + float3(0, 0.9, 0) - view * 0.6)) * 0.5 + 0.5;
    float bw = _Billow * lerp(0.15, 1.0, i.e.y) * (dot(bn, bn) > 0.01 ? BillowShow(i) : 0.0);
    // (and a pocket of shade where a billow's underside turns away, tucked in against the one below: blue crescents
    // between the cream domes, in sun too)
    float pocket = saturate(1.0 - dot(nb, -view) * 1.6) * saturate(0.35 - nb.y);
    float v = massL * 0.56 * _Mass + (bilL - 0.5) * 0.6 * bw - pocket * 0.5 * bw + 0.17 + h * 0.24 - 0.08;
    if (k != 2) v -= (1.0 - smoothstep(0.0, 0.25, h)) * 0.2;
    if (k == 1) v -= (1.0 - smoothstep(0.35, 0.85, h)) * 0.22;
    float2 bp = float2(p.x + p.y * 0.6, p.z - p.y * 0.4) / max(clamp(H * 0.13, 90.0, 400.0) * 0.6, 30.0);
    v += (Noise(bp) - 0.5) * _Brush;

    // the brush (ToonBrush.hlsl): each puff painted in broad strokes laid across its face in arcs bowed over its dome,
    // each stroke a shade lighter or darker than the next, so the edges between the tones run along the strokes instead
    // of a clean curve; and a lit rim where a billow's outline turns toward the sun (the bright edge a painter runs round
    // a billow standing in front of another). Only on the puffs themselves (bn given), not the haze.
    float3 st = float3(0, 0.5, 0);
    if (dot(bn, bn) > 0.01 && _Strokes > 0.001 && _ToonBrushOff < 0.5)
    {
        float W = max(_StrokeSize * i.e.z, 0.5);              // a stroke's width, metres
        float2 m = float2(i.c.x * i.k.y, i.c.y);              // across and up the puff's face, in its radii
        // (each puff's strokes tilted its own way, up to 20 degrees either side of level, and bowed down at their ends over the dome)
        float tilt = (frac(i.c.w * 2.71) - 0.5) * 0.7, cs = cos(tilt), sn = sin(tilt);
        m = float2(cs * m.x - sn * m.y, sn * m.x + cs * m.y);
        m.y += m.x * m.x * 0.45;
        st = BrushStroke(m * (i.e.z / W) + i.c.w * 3.0, 3.2, i.k.z / W, 0.3);
        st.z *= _Strokes;
        v += st.x * st.z * _StrokeTone;
        float rim = (1.0 - smoothstep(0.18, 0.42, dot(nb, -view))) * smoothstep(0.05, 0.45, dot(nb, L));
        v += rim * 0.2 * _Strokes * BillowShow(i);
    }

    half3 lit = _KindLit[k].rgb, shade = _KindShade[k].rgb, belly = _KindBelly[k].rgb;
    if (i.e.w > 0.5) { lit = _FlashCol.rgb; shade = lerp(shade, _FlashCol.rgb, 0.55); belly = lerp(belly, _FlashCol.rgb, 0.35); }
    float s = _Soft;
    half3 col = lerp(belly, shade, smoothstep(0.33 - s, 0.33 + s, v));
    col = lerp(col, lit, smoothstep(0.53 - s, 0.53 + s, v));
    // (and each stroke a touch warmer or cooler: broken colour, as a painter mixes on the canvas, not in the palette)
    col *= 1.0 + (st.y - 0.5) * 2.0 * st.z * _StrokeTint * half3(1.0, 0.25, -1.0);
    // far banks fade into the horizon's haze: their shade lifts and they take its blue
    float far = smoothstep(0.15, 1.0, length(p - GetCameraPositionWS()) / _Far);
    col = lerp(col, lerp(col, lerp(shade, lit, 0.5), 0.6), far * 0.5);
    col = lerp(col, unity_FogColor.rgb, far * 0.25);
    return col;
}

#endif
