// The painter's hand on the ground (ToonPaint): what turns a flat sheet of one green into a painted meadow, with no
// texture to author or repeat. All of it is drawn in the pixel shader from the world position, so it never tiles:
// - dabs: flat patches a tone lighter and warmer or a tone darker and cooler, with brushy, wobbling edges, at three
//   sizes (a field's width, a garden's, a few steps), like blocked-in colour under a painting;
// - tufts: scattered three-blade brush ticks, dark or sun-bleached, at two sizes, each shown only while it is a few
//   pixels to a few dozen pixels big;
// - flowers: dots of white, yellow and pink in the meadows, close to;
// - rock: angular facets a tone apart with an inked crack between them;
// - cliffs (StoryRock): big leaning blocks like chiselled stone, each its own warm or cool grey and turned its own way
//   to the sun, so a cliff breaks into clean lit and shaded planes;
// - meadows (StoryMeadow): broad sweeps of sunlit yellow-green and deeper green, as if the ground rolled;
// - snow: blue drift shadows;
// - hedges: a dark green line along every field's edge, and a track between two crops.
// Everything fades out before it gets smaller than a pixel, so nothing shimmers. _ToonPaintOff = 1 turns it off.
// Include after LandNoise.hlsl.
#ifndef OODA_TOON_PAINT_INCLUDED
#define OODA_TOON_PAINT_INCLUDED

float _ToonPaintOff;
half _ToonPaintOn() { return _ToonPaintOff > 0.5 ? 0.0 : 1.0; }

float2 PaintHash2(float2 c)
{
    return frac(sin(float2(dot(c, float2(127.1, 311.7)), dot(c, float2(269.5, 183.3)))) * 43758.5453);
}

// Flat dabs with brushy edges: +1 in a light dab, -1 in a dark one, 0 between.
float PaintDabs(float2 p, float size, float px)
{
    float2 q = p / size;
    q += (float2(LandNoise(q * 2.3 + 7.1), LandNoise(q * 2.3 + 31.7)) - 0.5) * 0.9;   // (warped: a brush's edge, not a blob's)
    float n = LandNoise(q) * 0.7 + LandNoise(q * 2.7 + 11.0) * 0.3;
    float aa = px / size * 1.5 + 0.008;
    return smoothstep(0.60 - aa, 0.60 + aa, n) - (1.0 - smoothstep(0.38 - aa, 0.38 + aa, n));
}

float PaintSegment(float2 d, float2 b)
{
    float h = saturate(dot(d, b) / dot(b, b));
    return length(d - b * h);
}

// Scattered tufts, one to a cell (in rather more than half the cells): three blades fanning from a foot.
// Returns how much of the pixel a blade covers; rnd is the tuft's own random number.
float PaintTufts(float2 p, float cell, float px, out float rnd)
{
    float2 g = p / cell;
    float w = px / cell;                              // cells per pixel
    float2 id = floor(g), f = frac(g) - 0.5;
    float2 h = PaintHash2(id);
    rnd = frac(h.x * 7.13 + h.y * 3.71);
    float2 d = (f - (h - 0.5) * 0.45) / lerp(0.55, 1.0, frac(h.x * 13.7));   // (no two the same size)
    float a = (rnd - 0.5) * 1.1 + 0.5;                // all lean roughly one way, as grass in a wind
    float s = sin(a), c = cos(a);
    d = float2(c * d.x + s * d.y, -s * d.x + c * d.y);
    float dist = min(PaintSegment(d, float2(0.0, 0.26)), min(PaintSegment(d, float2(-0.05 - 0.10 * h.x, 0.20)), PaintSegment(d, float2(0.05 + 0.10 * h.y, 0.17))));
    float thick = 0.03 * (1.0 - saturate(d.y / 0.27)) + 0.006;   // a blade tapers to its tip
    float cover = 1.0 - smoothstep(thick - w, thick + w, dist);
    // shown while a tuft is from a few pixels to a few dozen across
    float shown = (1.0 - smoothstep(0.03, 0.09, w)) * step(0.4, h.y);
    return cover * shown;
}

// The same, but never drawn close up (the big tufts would be the size of a house there).
float PaintTuftsFar(float2 p, float cell, float px, out float rnd)
{
    float w = px / cell;
    return PaintTufts(p, cell, px, rnd) * smoothstep(0.004, 0.012, w);
}

// Rock: facets a tone apart, a crack between. Returns the tone (x: -1..1) and the crack (y: 0..1).
float2 PaintFacets(float2 p, float cell, float px)
{
    float2 g = p / cell;
    float w = px / cell;
    float2 id = floor(g), f = frac(g);
    float f1 = 8.0, f2 = 8.0, tone = 0.0;
    for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            float2 o = float2(x, y);
            float2 h = PaintHash2(id + o);
            float2 r = o + h - f;
            float d = abs(r.x) + abs(r.y) * 0.8;      // (a diamond's distance: angular chips, not round cells)
            if (d < f1) { f2 = f1; f1 = d; tone = h.x * 2.0 - 1.0; }
            else if (d < f2) f2 = d;
        }
    float crack = 1.0 - smoothstep(0.03 - w, 0.05 + w, f2 - f1);
    // (the tones go before a chip is smaller than a couple of pixels: far off they were grey speckle on a cliff)
    return float2(tone * (1.0 - smoothstep(0.18, 0.55, w)), crack * (1.0 - smoothstep(0.05, 0.15, w)));
}

// ---- the storybook cliffs and meadows (colours are linear, not sRGB) ----
static const half3 StoryRockCool = half3(0.46, 0.47, 0.53);      // blue-grey granite
static const half3 StoryRockMid  = half3(0.57, 0.545, 0.525);     // the grey most of a cliff is
static const half3 StoryRockWarm = half3(0.69, 0.625, 0.55);      // sun-bleached buff
static const float3 StoryBlock = float3(105.0, 440.0, 105.0);    // a big block, m (much taller than wide: buttresses)
static const float3 StoryChip  = float3(38.0, 105.0, 38.0);      // a chip off one, m
static const half StoryBlockTurn = 0.44;                         // how far a big block's face turns from the hill's own
static const half StoryChipTurn = 0.15;                          // the same for a chip
static const half3 StoryMeadowDeep = half3(0.275, 0.405, 0.185); // grass in the hollows
static const half3 StoryMeadowSun  = half3(0.545, 0.610, 0.310); // grass on the sunny swells

float3 PaintHash3(float3 c)
{
    return frac(sin(float3(dot(c, float3(127.1, 311.7, 74.7)), dot(c, float3(269.5, 183.3, 246.1)), dot(c, float3(113.5, 271.9, 124.6)))) * 43758.5453);
}

// Solid blocks, a random number set (0..1) to each. Where two meet inside one pixel their numbers are mixed, so the
// edges don't crawl. crease: 1 in the narrow gap between two blocks. All of it goes before a block is a few pixels big.
// (Only the eight nearest cells are looked in: the centres stay near the middles of their cells, so that is enough.)
void StoryBlocks(float3 ws, float3 size, float px, out half3 rnd, out half crease)
{
    float3 q = ws / size;
    q.x += q.y * 0.31; q.z -= q.y * 0.22;             // (the blocks lean, as beds of rock do)
    float w = px / size.x;
    float3 b = floor(q - 0.5);
    float f1 = 8.0, f2 = 8.0;
    float3 r1 = 0.5, r2 = 0.5;
    for (int k = 0; k < 8; k++)
    {
        float3 c = b + float3(k & 1, (k >> 1) & 1, (k >> 2) & 1);
        float3 h = PaintHash3(c);
        float d = length(c + 0.5 + (h - 0.5) * 0.6 - q);
        if (d < f1) { f2 = f1; r2 = r1; f1 = d; r1 = h.zxy; }
        else if (d < f2) { f2 = d; r2 = h.zxy; }
    }
    float gap = f2 - f1;
    half shown = 1.0 - smoothstep(0.12, 0.45, w);
    rnd = lerp(0.5, lerp(r2, r1, 0.5 + 0.5 * saturate(gap / max(w * 1.5, 0.004))), shown);
    crease = (1.0 - smoothstep(0.02, 0.06 + w, gap)) * (1.0 - smoothstep(0.02, 0.10, w));
}

// A cliff's colour, and which way to turn its normal (add to the normal, by how much of the pixel is rock).
// px: metres a pixel covers. grain: the fine rock texture, 0..1.
half3 StoryRock(float3 ws, float px, half grain, out half3 turn, out half tone)
{
    half3 big, small;
    half bigGap, smallGap;
    StoryBlocks(ws, StoryBlock, px, big, bigGap);
    StoryBlocks(ws + 37.0, StoryChip, px, small, smallGap);
    // whole faces lean warm or cool together, then block by block
    half broad = LandNoise(float2(ws.x * 0.7 + ws.z * 0.7, ws.y * 0.8) / 620.0);
    tone = saturate(0.5 + (broad - 0.5) * 0.9 + (big.x - 0.5) * 0.36 + (small.x - 0.5) * 0.14);
    half3 col = lerp(StoryRockCool, StoryRockMid, smoothstep(0.12, 0.48, tone));
    col = lerp(col, StoryRockWarm, smoothstep(0.52, 0.90, tone));
    col *= lerp(0.94, 1.05, grain);
    col *= lerp(half3(1, 1, 1), half3(0.66, 0.68, 0.78), bigGap * 0.22);
    turn = (big - 0.5) * half3(1, 0.7, 1) * (2.0 * StoryBlockTurn) + (small - 0.5) * half3(1, 0.7, 1) * (2.0 * StoryChipTurn);
    return col;
}

// Inside the sunlit band the toon light is one flat tone, which would hide the blocks; this gives each turned face its
// own tone, by how squarely it meets the sun. N: the turned normal. Multiply the rock's colour by it.
half StoryPlane(half3 N, half3 toSun) { return lerp(0.80, 1.12, smoothstep(0.05, 0.90, dot(N, toSun))); }

// Meadow grass: sweeps a few hundred metres across with soft edges, and smaller ones inside them.
half3 StoryMeadow(float2 p)
{
    float2 q = p + (float2(LandNoise(p / 310.0 + 5.3), LandNoise(p / 310.0 + 41.9)) - 0.5) * 260.0;
    half t = LandNoise(q / 520.0) * 0.62 + LandNoise(q / 170.0 + 8.7) * 0.38;
    return lerp(StoryMeadowDeep, StoryMeadowSun, smoothstep(0.28, 0.66, t));
}

// Long grass seen from the air. Three things, each gone before it is smaller than a pixel: clumps and strokes combed the
// way the wind blows; gusts that run across the meadow as pale, slightly silver bands (the undersides of the blades);
// and a paler, warmer look at a low angle, where the eye meets the tips and not the soil.
static const float2 GrassWind = float2(0.8, 0.6);        // the way the gusts run (x, z)
static const float GrassGustSpeed = 17.0;                // m/s
static const float2 GrassGustSize = float2(95.0, 310.0); // a gust's depth and width, m
half3 GrassField(half3 base, float3 ws, float px, half amount)
{
    float2 q = float2(dot(ws.xz, GrassWind), dot(ws.xz, float2(-GrassWind.y, GrassWind.x)));
    // (tussocks with an edge to them, lit on one side: smooth noise stretched downwind looked like a smeared photograph)
    float2 c = q + (LandNoise(q / 11.0) - 0.5) * 7.0;
    float here = LandNoise(c / float2(6.4, 4.6)), upSun = LandNoise((c + float2(1.6, 1.2)) / float2(6.4, 4.6));
    float tuss = smoothstep(0.42, 0.62, here) - 0.5 + clamp((here - upSun) * 2.2, -0.6, 0.6);
    float stroke = LandNoise(q / float2(2.6, 0.7) + 17.0) - 0.5;
    base *= 1.0 + amount * (tuss * 0.15 * (1.0 - smoothstep(1.3, 3.6, px)) + stroke * 0.30 * (1.0 - smoothstep(0.25, 0.8, px)));

    float2 g = q;
    g.x += (LandNoise(q / 260.0) - 0.5) * 190.0;          // (the front of a gust is ragged, not a ruled line)
    g.x -= _Time.y * GrassGustSpeed;
    float gust = smoothstep(0.56, 0.86, LandNoise(g / GrassGustSize) * 0.72 + LandNoise(g / (GrassGustSize * 0.37) + 5.0) * 0.28);
    base = lerp(base, base * half3(1.12, 1.12, 1.22) + 0.035, gust * amount * 0.75 * (1.0 - smoothstep(14.0, 40.0, px)));

    float3 V = normalize(GetCameraPositionWS() - ws);
    half low = 1.0 - saturate(abs(V.y) * 2.2);
    return lerp(base, base * half3(1.08, 1.07, 1.03), low * amount * 0.7);
}

// A line along where a layer's weight crosses a half: halfWidth in metres.
float PaintEdge(float wgt, float3 ws, float halfWidth)
{
    float2 grad = float2(ddx(wgt), ddy(wgt));
    float px = max(length(ddx(ws)), length(ddy(ws)));             // metres per pixel
    float perM = length(grad) / max(px, 1e-4);
    if (perM < 1e-4) return 0.0;
    float distM = abs(wgt - 0.5) / perM;
    return (1.0 - smoothstep(halfWidth - px, halfWidth + px, distM)) * (1.0 - smoothstep(halfWidth * 0.6, halfWidth * 2.5, px));
}

// The ground's colour, painted. grass, forest, rock, snow, crops: how much of each the pixel is (0..1).
half3 PaintGround(half3 base, float3 ws, half grass, half forest, half rock, half snow, half crops)
{
    // (metres a pixel covers, taken once here: no gradients inside the branches below)
    float px = max(length(ddx(ws)), length(ddy(ws)));
    if (_ToonPaintOff > 0.5) return base;
    float2 p = ws.xz;
    half green = saturate(grass + forest * 0.7);

    if (_ToonGhibli > 0.5)
    {
        // ---- Storybook illustrated gouache dabs, faceted rock slabs, and vivid wildflowers (Images 1-8) ----
        float dabBig = PaintDabs(p, 165.0, px);
        float dabMid = PaintDabs(p + 73.1, 34.0, px) * (1.0 - smoothstep(4.5, 14.0, px));
        float dabFine = PaintDabs(p + 29.4, 8.0, px) * (1.0 - smoothstep(1.0, 3.6, px));
        float dabTone = clamp(dabBig * 0.58 + dabMid * 0.48 + dabFine * 0.30, -1.0, 1.0);

        // Sun-drenched lush storybook spring Alpine meadows (Images 2, 3, 6, 7, 8): rich emerald-meadow greens & sunlit sage sweeps
        if (grass > 0.02)
        {
            half3 sunMeadow = base * half3(1.08, 1.06, 0.97);
            half3 coolMeadow = base * half3(0.74, 0.86, 0.82);
            base = lerp(base, dabTone > 0.0 ? sunMeadow : coolMeadow, abs(dabTone) * grass * 0.36);
            base = GrassField(base, ws, px, grass);
        }
        // Deep lush emerald-pine woodland floor under conifer forests
        if (forest > 0.02)
        {
            half3 pineFloor = base * half3(0.60, 0.84, 0.74);
            base = lerp(base, pineFloor, forest * 0.64);
            base *= lerp(0.84, 1.10, saturate(0.5 + dabTone * 0.55)) * forest + (1.0 - forest);
        }
        // Warm toasted golden-apricot wheatfields & desert sand ripples (never blown-out neon yellow!)
        if (crops > 0.02)
        {
            base = lerp(base, base * half3(0.92, 0.84, 0.66), crops * 0.45);
            base *= lerp(0.92, 1.06, saturate(0.5 + dabTone * 0.45)) * crops + (1.0 - crops);
        }
        // Angular illustrated rock facets & subtle slate crease lines on cliffs (Images 6, 7, 8)
        if (rock > 0.02)
        {
            float2 fc = PaintFacets(float2(ws.x * 0.76 + ws.z * 0.65, ws.y * 1.15), 26.0, px);
            half3 fWarm = base * half3(1.14, 1.08, 0.98);
            half3 fCool = base * half3(0.80, 0.85, 0.98);
            base = lerp(base, fc.x > 0.0 ? fWarm : fCool, abs(fc.x) * rock * 0.55);
            base = lerp(base, base * half3(0.62, 0.68, 0.84), fc.y * rock * 0.42);
        }
        // Crisp illustrated snow-white peaks with clean sky-cerulean drift shadows
        if (snow > 0.02)
        {
            half3 sTint = dabTone > 0.0 ? half3(1.03, 1.02, 0.99) : half3(0.76, 0.88, 1.06);
            base = lerp(base, base * sTint, abs(dabTone) * snow * 0.65);
        }
        // Close-range painted grass blades & vibrant red-poppy / white-daisy / golden-buttercup wildflower bursts
        if (grass > 0.08 && px < 1.1)
        {
            float r1;
            float t = PaintTufts(p, 1.8, px, r1);
            half3 blade = r1 < 0.56 ? base * half3(0.66, 0.86, 0.78) : base * half3(1.24, 1.18, 0.74);
            base = lerp(base, blade, t * grass * 0.58);

            float2 g = p / 2.8;
            float w = px / 2.8;
            if (w < 0.14)
            {
                float2 h = PaintHash2(floor(g) + 3.0);
                float d = length(frac(g) - 0.5 - (h - 0.5) * 0.58);
                float dot0 = (1.0 - smoothstep(0.085 - w, 0.085 + w, d)) * step(0.74, frac(h.x * 5.3 + h.y)) * (1.0 - smoothstep(0.05, 0.14, w));
                // Red poppies, white daisies & golden buttercups straight out of Images 2, 3, 6 & 7!
                half3 petal = h.x < 0.36 ? half3(0.96, 0.22, 0.14) : h.x < 0.70 ? half3(1.00, 0.98, 0.90) : half3(1.00, 0.84, 0.16);
                base = lerp(base, petal, dot0 * grass * 0.92);
            }
        }
        return base;
    }

    // ---- Legacy -nolook painted gouache dabs & tufts ----
    float big = PaintDabs(p, 150.0, px), small = PaintDabs(p + 91.3, 24.0, px);
    small *= 1.0 - smoothstep(4.0, 12.0, px);
    float tiny = PaintDabs(p + 37.9, 5.0, px) * (1.0 - smoothstep(0.8, 2.5, px));
    float tone = clamp(big * 0.75 + small * 0.6 + tiny * 0.45, -1.0, 1.0);

    base *= lerp(half3(1, 1, 1), half3(0.90, 0.95, 0.84), grass);

    half amount = saturate(green + rock * 0.7 + snow * 0.8 + crops * 0.35);
    half3 light = lerp(half3(1.06, 1.05, 1.02), half3(1.13, 1.09, 0.84), green);
    half3 dark = lerp(half3(0.84, 0.86, 0.94), half3(0.76, 0.90, 0.88), green);
    dark = lerp(dark, half3(0.82, 0.89, 1.02), snow);
    light = lerp(light, half3(1.03, 1.02, 0.98), snow);
    base *= lerp(half3(1, 1, 1), tone > 0 ? light : dark, abs(tone) * amount);

    if (grass > 0.05)
    {
        float r1, r2;
        float t = PaintTufts(p, 1.7, px, r1);
        float t2 = PaintTuftsFar(p + 13.7, 6.5, px, r2);
        float r = t > t2 ? r1 : r2;
        float cover = max(t, t2 * 0.7) * grass;
        half3 blade = r < 0.62 ? base * half3(0.66, 0.82, 0.86) : base * half3(1.18, 1.12, 0.80);
        base = lerp(base, blade, cover * 0.7);

        float2 g = p / 3.1;
        float w = px / 3.1;
        if (w < 0.12)
        {
            float2 h = PaintHash2(floor(g) + 3.0);
            float d = length(frac(g) - 0.5 - (h - 0.5) * 0.6);
            float dot0 = (1.0 - smoothstep(0.07 - w, 0.07 + w, d)) * step(0.8, frac(h.x * 5.3 + h.y)) * saturate(big + 0.6) * (1.0 - smoothstep(0.04, 0.12, w));
            half3 petal = h.x < 0.4 ? half3(0.98, 0.97, 0.90) : h.x < 0.75 ? half3(0.98, 0.84, 0.30) : half3(0.95, 0.60, 0.72);
            base = lerp(base, petal, dot0 * grass);
        }
    }

    if (rock > 0.05)
    {
        float2 f = PaintFacets(p, 13.0, px);
        base *= lerp(1.0, 1.0 + f.x * 0.09, rock);
        base = lerp(base, base * half3(0.55, 0.55, 0.70), f.y * rock * 0.8);
    }
    return base;
}

#endif
