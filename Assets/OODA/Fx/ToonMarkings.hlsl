// The player's paint on their own plane (ToonMarkings): a wartime scheme over the whole plane, and the markings on top
// of it (a coloured nose, unit stripes, invasion stripes, national insignia, nose art), all drawn in the pixel shader
// from where the pixel sits on the aircraft, so they need no texture and fit every type without anyone painting them.
//
// Everything is laid out in the aircraft's own frame (metres, x to the right wing, y up, z to the nose), from a few
// measurements of the airframe that Ooda.Flight.PaintLayout takes from its meshes:
//   _PaintBody = (tail z, nose z, half span, fuselage half width)
//   _PaintWing = (wing chord centre z at the roundel, chord there, wing height y, fuselage centre height y)
// and the picks from the hangar (Ooda.Turn.Core.PaintScheme), which Ooda.Flight.PaintJob turns into:
//   _PaintCamo   = (pattern: 0 solid 1 blotches 2 splinter 3 mottle 4 tricolour, patch size m, metallic, gloss)
//   _PaintStyle  = (nose, stripes, invasion stripes, insignia), each the PaintScheme enum's number
//   _PaintStyle2 = (nose art, kill marks to paint, 1 when the whole-plane scheme is on, 0)
//   _PaintCamoA, _PaintCamoB, _PaintCamoUnder, _PaintNoseCol, _PaintStripeCol, _PaintArtCol: the colours (linear)
// The base texture's fine detail (panel lines, rivets, weathering) shows through the new paint: the texture's brightness
// against a blurred copy of itself (detail), so the old paint's colours go and its lines stay.
//
// Kept plain (float types, no swizzles but .x .y .z .w and the colours' .xyz, no texture reads) so the same file also
// compiles as C++, which is how its pictures were checked without Unity.
#ifndef OODA_TOON_MARKINGS_INCLUDED
#define OODA_TOON_MARKINGS_INCLUDED

struct PaintOut { float3 albedo; float metal; float smooth; };

// ---------- the layout's fractions of the airframe (fitted by eye on the P-51, the Spitfire and the Bf 109 previews) ----------

static const float PaintNoseLen = 0.13;        // the painted nose: the front 13% of the length (cowling and spinner)
static const float PaintSpinnerLen = 0.055;    // the spinner (or a jet's nose cone): the front 5.5%
static const float PaintPropDisc = 0.965;      // ahead of 96.5% of the length and off the fuselage: the propeller blades, left alone
static const float PaintBandAt = 0.31, PaintBandW = 0.05;        // the fuselage band: centred 31% from the tail, 5% of the length wide
static const float PaintTailTo = 0.16;         // the coloured tail: the back 16% (fin, rudder and tailplanes)
static const float PaintTipFrom = 0.86;        // coloured wing tips: outboard of 86% of the half span
static const float PaintInvW = 0.042;          // each invasion stripe: 4.2% of the length (18 inches on a P-51)
static const float PaintInvFuseAt = 0.22, PaintInvWingAt = 0.38;   // their centres: 22% from the tail, 38% out along the wing (inboard of the insignia)
static const float PaintRoundelSpan = 0.70;    // the wing insignia 70% out along each wing
static const float PaintFuseInsigniaAt = 0.40; // the fuselage insignia 40% from the tail
static const float PaintCockpitAt = 0.55;      // the cockpit, for the kill marks under it

// ---------- small helpers ----------

float PaintHash31(float3 c)
{
    return frac(sin(dot(c, float3(127.1, 311.7, 74.7))) * 43758.5453);
}

// Smooth value noise in 3D, 0 to 1.
float PaintNoise3(float3 p)
{
    float3 i = float3(floor(p.x), floor(p.y), floor(p.z));
    float3 f = float3(p.x - i.x, p.y - i.y, p.z - i.z);
    float3 u = float3(f.x * f.x * (3 - 2 * f.x), f.y * f.y * (3 - 2 * f.y), f.z * f.z * (3 - 2 * f.z));
    float a = PaintHash31(i), b = PaintHash31(i + float3(1, 0, 0)), c = PaintHash31(i + float3(0, 1, 0)), d = PaintHash31(i + float3(1, 1, 0));
    float e = PaintHash31(i + float3(0, 0, 1)), g = PaintHash31(i + float3(1, 0, 1)), h = PaintHash31(i + float3(0, 1, 1)), k = PaintHash31(i + float3(1, 1, 1));
    float lo = lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
    float hi = lerp(lerp(e, g, u.x), lerp(h, k, u.x), u.y);
    return lerp(lo, hi, u.z);
}

// 1 inside (d < 0), 0 outside, with an edge a pixel wide (aa in the same units as d).
float PaintFill(float d, float aa) { return 1 - smoothstep(-aa, aa, d); }

float PaintLen2(float x, float y) { return sqrt(x * x + y * y); }

// Signed distance (negative inside) to a five-pointed star of outer radius 1, a point straight up (+y).
float PaintStar(float x, float y)
{
    const float k = 1.2566371;              // 2 pi / 5
    float r = PaintLen2(x, y);
    float a = atan2(x, y);
    a = a - k * floor(a / k + 0.5);
    a = abs(a);                              // 0 at a point, pi/5 at the notch between two
    float px = r * sin(a), py = r * cos(a);
    // the edge from the point (0, 1) to the notch (0.382 at pi/5)
    float ix = 0.382 * 0.5877853, iy = 0.382 * 0.8090170;
    float ex = ix, ey = iy - 1;
    float el = PaintLen2(ex, ey);
    return (ex * (py - 1) - ey * px) / el;
}

// ---------- the parts of the plane a pixel is on ----------

struct PaintWhere
{
    float u;      // along the length: 0 at the tail, 1 at the nose
    float ax;     // out from the centre line (m)
    float fuse;   // 1 on the fuselage
    float wing;   // 1 on the main wing
    float side;   // 1 where the fuselage faces sideways (for the side markings)
};

PaintWhere PaintLocate(float3 p, float3 n)
{
    PaintWhere w;
    float len = max(_PaintBody.y - _PaintBody.x, 0.1);
    float fw = max(_PaintBody.w, 0.05);
    w.u = (p.z - _PaintBody.x) / len;
    w.ax = abs(p.x);
    w.fuse = 1 - smoothstep(fw * 1.05, fw * 1.35, w.ax);
    w.wing = (1 - w.fuse) * (1 - smoothstep(_PaintWing.y * 0.75, _PaintWing.y * 1.1, abs(p.z - _PaintWing.x))) * step(0.3, w.u);
    w.side = w.fuse * smoothstep(0.15, 0.45, abs(n.x));
    return w;
}

// ---------- the whole-plane scheme ----------

float3 PaintCamoColour(float3 p, float3 n, PaintWhere w)
{
    float patch = max(_PaintCamo.y, 0.2);
    float fw = max(_PaintBody.w, 0.05);
    // the underside: below the fuselage's middle on the fuselage, the downward faces on the wings and tail
    float underFuse = smoothstep(0.1, -0.1, (p.y - _PaintWing.w) / fw + 0.15);
    float underWing = smoothstep(0.08, -0.08, n.y);
    float under = lerp(underWing, underFuse, w.fuse);
    float pattern = _PaintCamo.x;
    float second = 0;
    if (pattern > 0.5 && pattern < 1.5)          // blotches: soft, wandering patches
    {
        float3 q = p / patch;
        float3 warp = float3(PaintNoise3(q * 1.7 + float3(3.1, 0, 0)), PaintNoise3(q * 1.7 + float3(0, 7.3, 0)), PaintNoise3(q * 1.7 + float3(0, 0, 5.9)));
        float v = PaintNoise3(q + (warp - 0.5) * 0.8) * 0.75 + PaintNoise3(q * 2.3) * 0.25;
        second = smoothstep(0.47, 0.53, v);
    }
    else if (pattern > 1.5 && pattern < 2.5)     // splinter: hard straight edges, three sets of slanted lines
    {
        float a = floor(dot(p, float3(0.82, 0.21, 0.53)) / patch);
        float b = floor(dot(p, float3(-0.47, 0.35, 0.81)) / (patch * 1.3));
        float c = floor(dot(p, float3(0.30, -0.90, 0.31)) / (patch * 1.7));
        second = step(0.5, frac((a + b + c) * 0.5));
    }
    else if (pattern > 2.5 && pattern < 3.5)     // mottle: small spots of the second colour
    {
        float v = PaintNoise3(p / (patch * 0.45)) * 0.7 + PaintNoise3(p / (patch * 0.2)) * 0.3;
        second = smoothstep(0.58, 0.64, v);
    }
    float3 top = lerp(_PaintCamoA.xyz, _PaintCamoB.xyz, second);
    if (pattern > 3.5)                           // tricolour: by how the surface faces
    {
        float upFace = smoothstep(0.3, 0.5, n.y);
        top = lerp(_PaintCamoB.xyz, _PaintCamoA.xyz, upFace);
        under = lerp(smoothstep(-0.25, -0.45, n.y), underFuse * smoothstep(0.1, -0.2, n.y), w.fuse);
    }
    return lerp(top, _PaintCamoUnder.xyz, under);
}

// ---------- national insignia ----------

// The insignia of the given style at q (in units of its radius, +y up on the fuselage, toward the nose on the wings).
// Returns the colour in xyz and how much of the pixel it covers in w.
float4 PaintInsignia(float style, float x, float y, float aa)
{
    float r = PaintLen2(x, y);
    float3 col = float3(0, 0, 0);
    float cover = 0;
    if (style > 0.5 && style < 1.5)              // the US star and bar: a white star on a blue disc, white bars edged blue
    {
        float3 blue = float3(0.012, 0.035, 0.16), white = float3(0.85, 0.85, 0.82);
        float barOut = max(abs(y) - 0.36, abs(x) - 2.0);
        float barIn = max(abs(y) - 0.26, abs(x) - 1.9);
        cover = max(PaintFill(r - 1, aa), PaintFill(barOut, aa));
        float inner = max(PaintFill(PaintStar(x / 0.97, y / 0.97), aa), PaintFill(barIn, aa) * step(0.75, abs(x)));
        col = lerp(blue, white, inner);
    }
    else if (style > 1.5 && style < 2.5)         // the RAF roundel: yellow, blue, white, red
    {
        cover = PaintFill(r - 1, aa);
        col = float3(0.80, 0.56, 0.02);
        col = lerp(col, float3(0.012, 0.03, 0.17), PaintFill(r - 0.86, aa));
        col = lerp(col, float3(0.85, 0.85, 0.82), PaintFill(r - 0.58, aa));
        col = lerp(col, float3(0.50, 0.01, 0.01), PaintFill(r - 0.34, aa));
    }
    else if (style > 2.5 && style < 3.5)         // the Luftwaffe's cross: black, edged white
    {
        float outer = min(max(abs(x) - 1.0, abs(y) - 0.42), max(abs(x) - 0.42, abs(y) - 1.0));
        float inner = min(max(abs(x) - 0.86, abs(y) - 0.22), max(abs(x) - 0.22, abs(y) - 0.86));
        cover = PaintFill(outer, aa);
        col = lerp(float3(0.85, 0.85, 0.82), float3(0.01, 0.01, 0.01), PaintFill(inner, aa));
    }
    else if (style > 3.5 && style < 4.5)         // the Soviet red star, edged white and red
    {
        float d = PaintStar(x, y);
        cover = PaintFill(d, aa);
        col = float3(0.50, 0.01, 0.01);
        col = lerp(col, float3(0.85, 0.85, 0.82), PaintFill(PaintStar(x / 0.9, y / 0.9), aa));
        col = lerp(col, float3(0.55, 0.01, 0.01), PaintFill(PaintStar(x / 0.78, y / 0.78), aa));
    }
    else if (style > 4.5 && style < 5.5)         // the hinomaru: a red disc, a thin white ring round it
    {
        cover = PaintFill(r - 1, aa);
        col = lerp(float3(0.85, 0.85, 0.82), float3(0.52, 0.02, 0.02), PaintFill(r - 0.88, aa));
    }
    else if (style > 5.5)                        // the French roundel: blue, white, red from the middle out
    {
        cover = PaintFill(r - 1, aa);
        col = float3(0.55, 0.02, 0.02);
        col = lerp(col, float3(0.85, 0.85, 0.82), PaintFill(r - 0.66, aa));
        col = lerp(col, float3(0.01, 0.05, 0.25), PaintFill(r - 0.33, aa));
    }
    return float4(col.x, col.y, col.z, cover);
}

// ---------- nose art (on the fuselage sides, s back from the nose and t up from the centre line, in fuselage half widths) ----------

float PaintTri(float v) { return abs(frac(v) * 2 - 1); }   // a triangle wave, 1 at the whole numbers, 0 halfway

float4 PaintNoseArt(float style, float s, float t, float aa, float kills, float3 artCol)
{
    float3 col = artCol;
    float cover = 0;
    float3 white = float3(0.85, 0.85, 0.82), black = float3(0.01, 0.01, 0.012), red = float3(0.55, 0.02, 0.02);
    if (style > 0.5 && style < 1.5)              // the shark's mouth, under the spinner, and its eye
    {
        s = s / 1.35; t = t / 1.15; aa = aa / 1.2;   // (drawn on a smaller grid, then stretched to fill the cowling)
        float x = saturate((s - 0.85) / 2.4);    // 0 at the front of the mouth, 1 at its corner
        float inMouth = step(0.85, s) * step(s, 3.25);
        float upper = -0.12 + 0.42 * pow(1 - x, 1.6);
        float lower = -0.12 - 0.95 * pow(1 - x, 0.7);
        float dUp = t - upper, dLo = lower - t;  // negative inside
        float mouth = PaintFill(max(dUp, dLo), aa) * inMouth;
        float edge = PaintFill(max(dUp - 0.07, dLo - 0.07), aa) * step(0.78, s) * step(s, 3.33);
        float toothUp = PaintFill(-dUp - 0.24 * (1 - PaintTri(s / 0.3 + 0.5)) * (1 - x * 0.5), aa);
        float toothLo = PaintFill(-dLo - 0.22 * (1 - PaintTri(s / 0.3)) * (1 - x * 0.5), aa);
        col = lerp(black, red, mouth);
        col = lerp(col, white, mouth * max(toothUp, toothLo));
        // the eye, above and ahead of the corner
        float er = PaintLen2((s - 2.75) / 1.3, t - 0.28);
        float eye = PaintFill(er - 0.16, aa);
        col = lerp(col, white, eye);
        col = lerp(col, black, PaintFill(PaintLen2(s - 2.68, t - 0.28) - 0.08, aa));
        cover = max(edge, max(eye, PaintFill(er - 0.2, aa)));
        col = lerp(black, col, max(mouth, eye));
    }
    else if (style > 1.5 && style < 2.5)         // flames streaming back from the exhausts
    {
        float body = 0, core = 0;
        for (int i = 0; i < 4; i++)
        {
            float fi = (float)i;
            float flen = 3.2 + 1.0 * frac(fi * 0.618 + 0.3);
            float along = (s - 1.3) / flen;   // 0 at the root, 1 at the tip
            float centre = 0.15 + (fi - 1.5) * 0.3 + 0.12 * sin(s * 2.4 + fi * 1.7) + 0.3 * along * along;
            float width = 0.28 * saturate(1 - along) * (1 + 0.25 * sin(s * 5 + fi));
            float d = abs(t - centre) - width;
            float on = step(0.0, along) * step(along, 1.0);
            body = max(body, PaintFill(d, aa) * on);
            core = max(core, PaintFill(d + width * 0.55, aa) * on);
        }
        body = max(body, PaintFill(PaintLen2((s - 1.6) / 0.6, (t - 0.15) / 0.8) - 1, aa) * step(1.3, s));
        float3 hot = artCol.x + artCol.y > 1.6 ? white : float3(0.92, 0.65, 0.03);
        col = lerp(artCol, hot, core);
        cover = body;
    }
    else if (style > 2.5 && style < 3.5)         // a lightning bolt down the fuselage side
    {
        float endS = 8.5;
        float along = saturate((s - 2.2) / (endS - 2.2));
        float centre = 0.1 + 0.7 * (PaintTri(s / 2.1 + 0.25) - 0.5);
        float width = 0.24 * (1 - along * 0.9);
        float on = step(2.2, s) * step(s, endS);
        float d = (abs(t - centre) - width) * 0.8;   // (measured across the slanted stroke, roughly)
        float bolt = PaintFill(d, aa) * on;
        float rim = PaintFill(d - 0.05, aa) * step(2.12, s) * step(s, endS + 0.1);
        col = lerp(black, artCol, bolt);
        cover = rim;
    }
    else if (style > 3.5)                        // kill marks: a star for each fight won, in rows under the cockpit
    {
        float len = max(_PaintBody.y - _PaintBody.x, 0.1), fw = max(_PaintBody.w, 0.05);
        float cockpitS = len * (1 - PaintCockpitAt) / fw;
        float cell = 0.34;
        float cs = (s - (cockpitS - 1.9)) / cell, ct = (t - 0.62) / -cell;   // columns back from ahead of the cockpit, rows down
        float ci = floor(cs), ri = floor(ct);
        float index = ri * 10 + ci;
        float inGrid = step(0.0, ci) * step(ci, 9.0) * step(0.0, ri) * step(ri, 1.0) * step(index + 0.5, kills);
        float d = PaintStar(((cs - ci) - 0.5) * cell / 0.15, ((ct - ri) - 0.5) * -cell / 0.15);
        cover = PaintFill(d, aa / 0.15) * inGrid;
        col = artCol;
    }
    return float4(col.x, col.y, col.z, cover);
}

// ---------- all of it ----------

// p, n: the pixel's position and normal in the aircraft's frame; aa: the size of a pixel there (m); detail: the base
// texture's fine detail (1 where flat); base, metal, smooth: the paint the model comes with.
PaintOut ToonMarkings(float3 p, float3 n, float aa, float detail, float3 base, float metal, float smooth)
{
    PaintOut o;
    o.albedo = base; o.metal = metal; o.smooth = smooth;
    PaintWhere w = PaintLocate(p, n);
    float len = max(_PaintBody.y - _PaintBody.x, 0.1);
    float fw = max(_PaintBody.w, 0.05);
    float hs = max(_PaintBody.z, 0.5);
    float prop = step(PaintPropDisc, w.u) * (1 - w.fuse);   // the propeller's blades: left as they are
    float keep = 1 - prop;
    float3 col = base;
    float paintM = metal, paintS = smooth;
    float painted = 0;   // how much of the pixel has new paint on it (it loses the old paint's metal)

    // the whole-plane scheme
    if (_PaintStyle2.z > 0.5)
    {
        col = lerp(base, PaintCamoColour(p, n, w) * detail, keep);
        paintM = lerp(metal, _PaintCamo.z, keep);
        paintS = lerp(smooth, _PaintCamo.w, keep);
    }
    float3 flatPaint = float3(0, 0, 0);
    float m = 0;

    // unit stripes: the fuselage band, the tail, the wing tips
    float stripes = _PaintStyle.y;
    float band = (stripes > 0.5 && stripes < 1.5) || (stripes > 2.5 && stripes < 3.5) ? 1 : 0;
    float tail = stripes > 1.5 && stripes < 3.5 ? 1 : 0;
    float tips = stripes > 3.5 ? 1 : 0;
    m = band * w.fuse * PaintFill(abs(w.u - PaintBandAt) * len - PaintBandW * len * 0.5, aa);
    m = max(m, tail * PaintFill((w.u - PaintTailTo) * len, aa) * max(w.fuse * step(_PaintWing.w + fw * 0.35, p.y), 1 - w.fuse));
    m = max(m, tips * w.wing * PaintFill((PaintTipFrom * hs - w.ax), aa));
    col = lerp(col, _PaintStripeCol.xyz * detail, m * keep);
    painted = max(painted, m);

    // invasion stripes: white, black, white, black, white
    float inv = _PaintStyle.z;
    if (inv > 0.5)
    {
        float sw = PaintInvW * len;
        float kf = (p.z - (_PaintBody.x + PaintInvFuseAt * len)) / sw + 2.5;
        float kw = (w.ax - PaintInvWingAt * hs) / sw + 2.5;
        float onF = w.fuse * PaintFill(abs(kf - 2.5) * sw - 2.5 * sw, aa);
        float onW = (inv < 1.5 ? 1 : 0) * w.wing * PaintFill(abs(kw - 2.5) * sw - 2.5 * sw, aa);
        float k = onF > onW ? kf : kw;
        float black = step(0.5, frac(floor(k) * 0.5));
        float3 stripe = lerp(float3(0.85, 0.85, 0.82), float3(0.012, 0.012, 0.015), black);
        float on = max(onF, onW);
        col = lerp(col, stripe * detail, on * keep);
        painted = max(painted, on);
    }

    // the national insignia: on both wings (top and bottom) and both sides of the fuselage
    float ins = _PaintStyle.w;
    if (ins > 0.5)
    {
        float chord = max(_PaintWing.y, 0.3);
        float rw = min(chord * 0.32, hs * 0.13);
        float4 iw = PaintInsignia(ins, (w.ax - PaintRoundelSpan * hs) / rw, (p.z - _PaintWing.x) / rw, aa / rw);
        iw.w *= w.wing;
        float rf = fw * 0.78;
        float4 iff = PaintInsignia(ins, (p.z - (_PaintBody.x + PaintFuseInsigniaAt * len)) / rf, (p.y - _PaintWing.w) / rf, aa / rf);
        iff.w *= w.side;
        float4 i4 = iw.w > iff.w ? iw : iff;
        col = lerp(col, float3(i4.x, i4.y, i4.z) * detail, i4.w * keep);
        painted = max(painted, i4.w);
    }

    // the nose: a solid colour, a checkerboard ring behind the spinner, or the spinner alone
    float nose = _PaintStyle.x;
    if (nose > 0.5)
    {
        float inNose = w.fuse * step(1 - PaintNoseLen, w.u);
        float spinner = w.fuse * step(1 - PaintSpinnerLen, w.u);
        float3 nc = _PaintNoseCol.xyz;
        float3 other = nc.x + nc.y + nc.z < 0.15 ? float3(0.85, 0.85, 0.82) : float3(0.012, 0.012, 0.015);
        float3 noseCol = nc;
        float on = spinner;
        if (nose < 1.5) on = inNose;
        else if (nose < 2.5)
        {
            float cell = fw * 0.42;
            float ang = atan2(p.y - _PaintWing.w, p.x) * fw;
            float checks = step(0.5, frac((floor(ang / cell) + floor(p.z / cell)) * 0.5));
            noseCol = lerp(nc, other, checks * (1 - spinner));
            on = inNose;
        }
        col = lerp(col, noseCol * detail, on);
        painted = max(painted, on);
    }

    // nose art
    float art = _PaintStyle2.x;
    if (art > 0.5)
    {
        float s = (_PaintBody.y - p.z) / fw, t = (p.y - _PaintWing.w) / fw;
        float4 a4 = PaintNoseArt(art, s, t, aa / fw, _PaintStyle2.y, _PaintArtCol.xyz);
        float where = art < 1.5 ? w.fuse * step(n.y, 0.6) : w.side;   // the shark's jaw wraps under the chin
        a4.w *= where;
        col = lerp(col, float3(a4.x, a4.y, a4.z) * detail, a4.w * keep);
        painted = max(painted, a4.w);
    }

    o.albedo = col;
    o.metal = lerp(paintM, 0.0, painted * keep);
    o.smooth = lerp(paintS, 0.45, painted * keep);
    return o;
}

#endif
