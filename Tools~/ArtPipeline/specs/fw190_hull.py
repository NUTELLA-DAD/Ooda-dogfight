# The Fw 190 A-8 for plane_hull.py, at the real aircraft's proportions (10.5 m span, 9.0 m long) round the cartoon
# fighters' roomy cockpit (the Zero's: its instrument panel at y -1.70, the seat and the eye point where they were).
# The BMW 801's tight round cowl, open at the front behind the big spinner (the cooling fan painted on the engine's
# face), the two cowl-gun humps ahead of the windscreen, the clear bubble hood that fairs into the spine, the straight
# tapered wing with its root and outer cannon, and the tall fin. Nose is -y, up is +z, the pilot's left is +x.
SPEC = {
    'prefix': 'Fw190', 'ppu': 300,
    'bodies': [{
        'sections': [   # y, top, bottom, half width, centre fraction, squareness
            (-4.640, 0.180, -0.780, 0.480, 0.50, 2.00), (-4.625, 0.250, -0.850, 0.550, 0.50, 2.00), (-4.585, 0.300, -0.900, 0.600, 0.50, 2.00),
            (-4.500, 0.325, -0.925, 0.625, 0.50, 2.00), (-4.350, 0.345, -0.945, 0.645, 0.50, 2.00), (-4.000, 0.355, -0.955, 0.655, 0.50, 2.02),
            (-3.600, 0.365, -0.970, 0.662, 0.51, 2.05), (-3.200, 0.375, -0.985, 0.668, 0.51, 2.10), (-2.800, 0.395, -1.000, 0.680, 0.52, 2.15),
            (-2.300, 0.415, -1.015, 0.692, 0.52, 2.20), (-1.800, 0.430, -1.025, 0.700, 0.52, 2.20), (-1.300, 0.440, -1.025, 0.702, 0.52, 2.20),
            (-0.800, 0.440, -1.010, 0.695, 0.52, 2.20), (-0.300, 0.430, -0.985, 0.675, 0.52, 2.20), (0.200, 0.410, -0.945, 0.640, 0.52, 2.20),
            (0.700, 0.370, -0.885, 0.580, 0.50, 2.10), (1.200, 0.315, -0.810, 0.510, 0.50, 2.05), (1.700, 0.260, -0.725, 0.435, 0.50, 2.05),
            (2.200, 0.205, -0.630, 0.355, 0.50, 2.00), (2.700, 0.150, -0.530, 0.275, 0.50, 2.00), (3.200, 0.105, -0.425, 0.195, 0.50, 2.00),
            (3.600, 0.070, -0.335, 0.128, 0.50, 2.00), (3.850, 0.045, -0.270, 0.070, 0.50, 2.00), (3.960, 0.025, -0.225, 0.018, 0.50, 2.00)],
        'spinner': True,
    }],
    'cockpit': {'body': 0, 'y0': -1.80, 'y1': 0.55,
                'xs': [(-4.60, 0.24), (-1.80, 0.50), (-1.50, 0.60), (-0.80, 0.64), (0.00, 0.60), (0.40, 0.52), (0.55, 0.46), (1.50, 0.15), (3.96, 0.008)]},
    # the 190's hood: a short armoured windscreen, then one clear bubble that runs back and fairs down into the spine
    'canopy': {'roof': [(-1.80, 0.56), (-1.45, 0.98), (-1.05, 1.12), (-0.50, 1.15), (0.05, 1.07), (0.35, 0.92), (0.55, 0.70)],
               'roof_w': [(-1.80, 0.36), (-1.45, 0.44), (-0.80, 0.50), (0.00, 0.46), (0.55, 0.28)],
               'round': 3, 'bulge': 0.03, 'screen': -1.45, 'bows': [], 'rails': [], 'posts': (6, 16)},
    'wing': {'le': [(0, -3.15), (1.0, -3.09), (2.0, -3.02), (3.0, -2.95), (4.0, -2.88), (4.6, -2.83), (5.0, -2.77), (5.2, -2.66)],
             'te': [(0, -0.85), (1.0, -1.05), (2.0, -1.25), (3.0, -1.45), (4.0, -1.65), (4.6, -1.77), (5.0, -1.86), (5.2, -1.98)],
             'mid': [(0, -0.80), (1.0, -0.70), (3.0, -0.49), (5.25, -0.25)],
             'tc': [(0, 0.15), (2.0, 0.14), (5.25, 0.10)], 'camber': 0.012,
             'tip': 5.25, 'tip_r': 0.34, 'aileron': {'s': (3.05, 4.95), 'f': 0.74}},
    'tail': {'le': [(0, 2.85), (0.6, 2.92), (1.1, 3.02), (1.5, 3.15), (1.75, 3.32), (1.86, 3.50)],
             'te': [(0, 3.90), (0.6, 3.88), (1.1, 3.84), (1.5, 3.77), (1.75, 3.68), (1.86, 3.56)],
             'mid': [(0, -0.06), (1.86, -0.05)], 'tc': [(0, 0.10), (1.86, 0.08)],
             'tip': 1.86, 'tip_r': 0.26, 'elevator': {'s': (0.22, 1.72), 'y': 3.42}},
    'fins': [{'le': [(0.0, 2.65), (0.3, 2.90), (0.6, 3.10), (0.9, 3.26), (1.2, 3.38), (1.38, 3.48), (1.52, 3.66)],
              'te': [(0.0, 4.00), (0.5, 3.99), (0.9, 3.97), (1.2, 3.92), (1.52, 3.78)],
              'tc': [(0, 0.09), (1.52, 0.08)], 'h0': 0.0, 'h1': 1.52, 'tip_r': 0.32,
              'rudder': {'y': 3.60, 'h': (0.02, 1.40)}}],
    'pit_squeeze': {'y': (-1.86, -1.68), 'z': (-0.35, 0.45)},
    'props': [{'name': 'Fw190_Propeller', 'body': 0, 'blades': 3, 'radius': 1.65, 'pitch': 2.8, 'chord': 0.36,
               'spinner_len': 0.70, 'blade_y': 0.26, 'shape': 0.60}],
}

def extras(C):
    loft, tube, BODY, np, math = C['loft'], C['tube'], C['BODY'], C['np'], C['math']
    b = C['bodies'][0]
    # the two MG 131 humps on top of the cowl, ahead of the windscreen
    for sgn in (-1, 1):
        x = sgn * 0.21; secs = []
        for (y, w, h) in ((-3.05, 0.03, 0.02), (-2.95, 0.085, 0.06), (-2.60, 0.10, 0.085), (-2.10, 0.10, 0.09), (-1.85, 0.085, 0.07), (-1.75, 0.03, 0.03)):
            zt = b.top(x, y); secs.append((y, w, zt + h, zt - 0.06))
        loft(BODY, 'hump' + ('L' if sgn > 0 else 'R'), secs, x=x, cap_back=True, cap_front=True)
        tube((x, -2.95, b.top(x, -2.95) + 0.02), (x, -3.40, b.top(x, -3.40) + 0.02), 0.026, 0.022, 'sw_steel', nseg=8)
    # the exhaust stacks: a row each side behind the cowl, low, and the louvred gills above them
    for sgn in (-1, 1):
        for k in range(4):
            y = -3.25 + k * 0.11; z = -0.62
            hx = b.half_x(y, z)
            tube((sgn * (hx - 0.04), y, z), (sgn * (hx + 0.06), y + 0.10, z - 0.04), 0.045, 0.040, 'sw_steel', nseg=8, squash=0.7)
    # the MG 151 cannon: the inner pair out of the wing roots, the outer pair out of the leading edge
    le = C['WING'][0]; mid = C['WING'][2]
    for sgn in (-1, 1):
        for s, L_ in ((1.05, 0.30), (2.45, 0.42)):
            tube((sgn * s, le(s) + 0.25, mid(s) - 0.01), (sgn * s, le(s) - L_, mid(s) - 0.01), 0.038, 0.030, 'sw_steel', nseg=10)
    # the aerial mast on the hood's tail, the pitot on the right wingtip
    tube((0, 0.62, b.top(0, 0.62) - 0.03), (0, 0.72, b.top(0, 0.62) + 0.34), 0.026, 0.012, 'sw_paint', nseg=8, squash=0.45)
    s = 4.75; tube((-s, le(s) + 0.30, mid(s) - 0.06), (-s, le(s) - 0.22, mid(s) - 0.06), 0.014, 0.010, 'sw_steel', nseg=6)
