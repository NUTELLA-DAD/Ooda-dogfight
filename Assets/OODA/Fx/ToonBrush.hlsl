// The brush (ToonBrush): strokes of paint for the clouds, the water and the grass, the way a painted sky or a painted
// meadow is laid down in overlapping dabs of a loaded brush rather than in smooth gradients. Each stroke carries its own
// small random shift of tone and of hue; added to a surface's shading before it is cut into its flat tones, the edge
// between two tones runs along the ends and sides of the strokes instead of a clean curve, and each tone is laid in
// strokes a shade apart. Nothing is sampled from a texture, so nothing tiles and there is nothing to import: it is a few
// hashes per pixel, cheap enough for the Quest.
//
// The strokes live in a frame each caller chooses: x along the stroke, y across it, both measured in stroke widths. The
// clouds lay theirs across each puff's face in arcs bowed over its dome, the water along the wind or the river, the
// grass in curves over the land. Strokes fade out before they are under about six pixels wide, so far off a surface is painted
// as its flat tones alone and never shimmers. _ToonBrushOff = 1 (-nobrush on the command line, Scripts/Fx/ToonLook.cs)
// takes the strokes off everything, for comparing.
#ifndef OODA_TOON_BRUSH_INCLUDED
#define OODA_TOON_BRUSH_INCLUDED

float _ToonBrushOff;
half _ToonBrushOn() { return _ToonBrushOff > 0.5 ? 0.0 : 1.0; }

float2 BrushHash2(float2 c)
{
    return frac(sin(float2(dot(c, float2(127.1, 311.7)), dot(c, float2(269.5, 183.3)))) * 43758.5453);
}

// The two coats at one point. a, b: how far along their rows the point is, in strokes, for the first coat and the
// second; row, rowB: which row it is in for each; fy, fyB: where across that row (0 to 1); px: stroke widths a pixel
// covers; bristle: how strongly the bristle lines show. Returns as BrushStroke.
float3 BrushCoats(float a, float row, float fy, float b, float rowB, float fyB, float px, float bristle)
{
    // the first coat: strokes laid end to end along each row, each strongest along its middle and thinning to nothing
    // at its ends and sides (a dab of paint, not a tile), so no stroke ends in a hard cut
    float2 ha = BrushHash2(float2(floor(a), row));
    float fa = frac(a);
    float body = sqrt(saturate(sin(3.14159 * fa) * sin(3.14159 * fy)) );
    float tone = (ha.x * 2.0 - 1.0) * body, hue = lerp(0.5, ha.y, body);

    // the second coat: rounder strokes laid over the first, half a row up and half a stroke along, so they cover the
    // joins of the first; about two in three are painted. Each is an ellipse a little short of filling its cell, its
    // edge feathered over its outer quarter.
    float2 hb = BrushHash2(float2(floor(b), rowB) + 51.0);
    float2 fb = float2((frac(b) - 0.5) / lerp(0.36, 0.48, hb.y), (fyB - 0.5) / 0.46);
    float aa = px * 2.0 + 0.25;
    float inB = (1.0 - smoothstep(1.0 - aa, 1.0, length(fb))) * step(0.33, frac(hb.x * 3.7 + hb.y * 1.3));
    tone = lerp(tone, hb.x * 2.0 - 1.0, inB);
    hue = lerp(hue, frac(hb.y * 5.1), inB);

    // the bristles: faint lines running along each stroke, shown only close to (a fifth of a width apart)
    float lines = frac(sin((row * 5.0 + floor(fy * 5.0)) * 91.7 + floor(a) * 13.1) * 4375.85) - 0.5;
    tone += lines * bristle * (1.0 - smoothstep(0.04, 0.09, px));

    // (shown while a stroke is over about six pixels wide, gone by two)
    float show = 1.0 - smoothstep(0.16, 0.45, px);
    return float3(clamp(tone, -1.0, 1.0), hue, show);
}

// Straight strokes. q: the point in the strokes' frame, in stroke widths (x along, y across); len: a stroke's length in
// widths; px: how many widths one pixel covers (the caller's metres a pixel over its metres a width); bristle: how
// strongly faint lines along each stroke show close to (0 none, 0.5 plain to see).
// Returns x: the stroke's tone, -1 to +1 (its own shift lighter or darker); y: a second random number, 0 to 1, for its
// hue (warmer or cooler); z: how much the strokes show here, 1 while a stroke is a good few pixels wide, 0 once it would
// be under about two (multiply the others by it).
float3 BrushStroke(float2 q, float len, float px, float bristle)
{
    // (each row slid along by its own amount so the stroke ends never line up, and each end cut on a slant that wanders
    // row to row: a brush lifted off, not a ruled line)
    float row = floor(q.y), rowB = floor(q.y + 0.5);
    float2 rh = BrushHash2(float2(row, 7.0)), rb = BrushHash2(float2(rowB, 3.0));
    float a = q.x / len + rh.x * 7.0 + (frac(q.y) - 0.5) * (rh.y - 0.5) * 0.8;
    float b = q.x / len + 0.5 + rb.y * 7.0;
    return BrushCoats(a, row, frac(q.y), b, rowB, frac(q.y + 0.5), px, bristle);
}

#endif
