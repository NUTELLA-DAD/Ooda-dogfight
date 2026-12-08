# The Me 262 A-1a for plane_hull.py, at the real aircraft's proportions (12.65 m span, 10.6 m long) round the
# cartoon fighters' roomy cockpit (the Zero's: its instrument panel at y -1.70, the seat and the eye point where they
# were). The shark's body (its widest low down, a flat-ish belly), the four MK 108s in the nose, the swept wing with
# the two Jumo 004s slung under it (each a body of its own: its intake dark, its exhaust cone dark), the framed hood,
# and the tailplane set on the fin's foot. No propellers. Nose is -y, up is +z, the pilot's left is +x.
XE = 2.15                     # the engines' lines
def jumo(x, zc):
    s = [(-2.95, 0.30), (-2.90, 0.38), (-2.78, 0.43), (-2.45, 0.46), (-1.70, 0.47), (-0.80, 0.46), (0.00, 0.43), (0.55, 0.37), (1.00, 0.30), (1.28, 0.24)]
    return {'sections': [(y, zc + r, zc - r, r, 0.5, 2.0) for (y, r) in s], 'x': x, 'chart': 'boom' + ('L' if x > 0 else 'R'),
            'nose_chart': 'sw_ink', 'tail_chart': 'sw_ink', 'n': 60}
SPEC = {
    'prefix': 'Me262', 'ppu': 260,
    'bodies': [{
        'sections': [   # y, top, bottom, half width, centre fraction, squareness
            (-5.250, -0.180, -0.320, 0.040, 0.45, 2.00), (-5.150, -0.040, -0.460, 0.200, 0.42, 2.00), (-4.900, 0.075, -0.610, 0.340, 0.40, 2.05),
            (-4.400, 0.200, -0.765, 0.480, 0.40, 2.10), (-3.800, 0.300, -0.865, 0.580, 0.40, 2.15), (-3.100, 0.370, -0.930, 0.650, 0.40, 2.20),
            (-2.400, 0.410, -0.970, 0.690, 0.40, 2.20), (-1.800, 0.432, -0.990, 0.702, 0.40, 2.20), (-1.300, 0.440, -1.000, 0.702, 0.40, 2.20),
            (-0.800, 0.445, -1.000, 0.700, 0.40, 2.20), (-0.300, 0.450, -0.990, 0.690, 0.40, 2.20), (0.200, 0.450, -0.970, 0.662, 0.40, 2.20),
            (0.700, 0.430, -0.930, 0.620, 0.40, 2.15), (1.300, 0.390, -0.860, 0.560, 0.40, 2.10), (2.000, 0.340, -0.770, 0.480, 0.40, 2.05),
            (2.700, 0.280, -0.660, 0.400, 0.40, 2.00), (3.400, 0.220, -0.540, 0.310, 0.42, 2.00), (4.000, 0.170, -0.430, 0.230, 0.45, 2.00),
            (4.600, 0.120, -0.320, 0.150, 0.48, 2.00), (5.000, 0.090, -0.240, 0.090, 0.50, 2.00), (5.300, 0.060, -0.180, 0.030, 0.50, 2.00),
            (5.380, 0.050, -0.160, 0.010, 0.50, 2.00)]},
        jumo(XE, -1.22), jumo(-XE, -1.22),
    ],
    'cockpit': {'body': 0, 'y0': -1.80, 'y1': 0.55,
                'xs': [(-5.25, 0.03), (-1.80, 0.50), (-1.50, 0.60), (-0.80, 0.64), (0.00, 0.60), (0.40, 0.52), (0.55, 0.46), (1.50, 0.16), (5.38, 0.008)]},
    'canopy': {'roof': [(-1.80, 0.56), (-1.42, 0.96), (-1.00, 1.06), (-0.40, 1.08), (0.10, 1.03), (0.40, 0.92), (0.55, 0.78)],
               'roof_w': [(-1.80, 0.32), (-1.42, 0.40), (-0.80, 0.45), (0.00, 0.43), (0.55, 0.32)],
               'round': 2, 'screen': -1.42, 'bows': [-0.75, 0.05], 'rails': []},
    # the swept wing (18.5 degrees on the leading edge), the slats' line painted on
    'wing': {'le': [(0, -1.95), (1.0, -1.80), (2.5, -1.38), (4.0, -0.92), (5.0, -0.62), (5.8, -0.37), (6.15, -0.22), (6.33, -0.02)],
             'te': [(0, 0.85), (1.0, 0.75), (2.5, 0.50), (4.0, 0.30), (5.0, 0.20), (5.8, 0.12), (6.15, 0.08), (6.33, 0.04)],
             'mid': [(0, -0.82), (6.33, -0.52)],
             'tc': [(0, 0.11), (2.0, 0.105), (6.33, 0.09)], 'camber': 0.010,
             'tip': 6.33, 'tip_r': 0.40, 'aileron': {'s': (3.90, 5.95), 'f': 0.72}},
    'tail': {'le': [(0, 3.65), (1.0, 3.88), (2.0, 4.15), (2.45, 4.35), (2.60, 4.55)],
             'te': [(0, 4.95), (1.0, 4.95), (2.0, 4.88), (2.45, 4.78), (2.60, 4.65)],
             'mid': [(0, 0.10), (2.60, 0.11)], 'tc': [(0, 0.09), (2.60, 0.08)],
             'tip': 2.60, 'tip_r': 0.22, 'elevator': {'s': (0.25, 2.32), 'y': 4.55}},
    'fins': [{'le': [(0.05, 3.55), (0.4, 3.95), (0.8, 4.30), (1.1, 4.55), (1.30, 4.72), (1.42, 4.90)],
              'te': [(0.05, 5.42), (0.5, 5.40), (0.9, 5.32), (1.2, 5.20), (1.42, 5.04)],
              'tc': [(0, 0.09), (1.42, 0.08)], 'h0': 0.05, 'h1': 1.42, 'tip_r': 0.22,
              'rudder': {'y': 5.00, 'h': (0.15, 1.30)}}],
    'pit_squeeze': {'y': (-1.86, -1.68), 'z': (-0.35, 0.45)},
    'props': [],
}

def extras(C):
    loft, tube, BODY, np, math = C['loft'], C['tube'], C['BODY'], C['np'], C['math']
    b = C['bodies'][0]
    le, te, mid, tc = C['WING']
    # the engines' pylons: a short fairing from each nacelle's top up into the wing
    for sgn in (-1, 1):
        x = sgn * XE; secs = []
        for (y, w) in ((-1.75, 0.04), (-1.60, 0.13), (-1.00, 0.16), (0.00, 0.15), (0.40, 0.06)):
            secs.append((y, w, float(mid(XE)) - 0.02, -1.22 + 0.36))
        loft(BODY, 'pylon' + ('L' if sgn > 0 else 'R'), secs, x=x, cap_front=True)
        # the starter's cone in the intake
        tube((x, -2.70, -1.22), (x, -2.98, -1.22), 0.16, 0.05, 'sw_steel', nseg=12)
    # the four MK 108s' muzzles in the nose, the ejector slots under it
    for sx, sz in ((-0.12, 0.02), (0.12, 0.02), (-0.18, -0.16), (0.18, -0.16)):
        tube((sx, -4.55, sz), (sx, -5.02, sz - 0.02), 0.040, 0.032, 'sw_steel', nseg=8)
    # the mast on the spine, the pitot on the right wing
    tube((0, 1.30, b.top(0, 1.30) - 0.03), (0, 1.40, b.top(0, 1.30) + 0.30), 0.026, 0.012, 'sw_paint', nseg=8, squash=0.45)
    s = 5.6; tube((-s, le(s) + 0.30, mid(s) - 0.05), (-s, le(s) - 0.22, mid(s) - 0.05), 0.014, 0.010, 'sw_steel', nseg=6)
