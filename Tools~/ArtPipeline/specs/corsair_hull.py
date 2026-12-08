# The F4U-1D Corsair for plane_hull.py, at the real aircraft's proportions (12.5 m span, 10.2 m long) round the
# cartoon fighters' roomy cockpit (the Zero's: its instrument panel at y -1.70, the seat and the eye point where they
# were). The long nose with the cockpit set far back, the R-2800's big round cowl with a small hub in front of the
# engine's face, the inverted gull wing (down to the knee, then up), the intakes in the wing roots, the raised bubble
# hood and the tall fin. Nose is -y, up is +z, the pilot's left is +x.
SPEC = {
    'prefix': 'F4U', 'ppu': 270,
    'bodies': [{
        'sections': [   # y, top, bottom, half width, centre fraction, squareness
            (-6.260, -0.020, -0.560, 0.270, 0.50, 2.00), (-6.235, 0.200, -0.800, 0.500, 0.50, 2.00), (-6.190, 0.290, -0.890, 0.590, 0.50, 2.00),
            (-6.100, 0.335, -0.935, 0.635, 0.50, 2.00), (-5.900, 0.355, -0.955, 0.655, 0.50, 2.00), (-5.500, 0.362, -0.968, 0.665, 0.50, 2.02),
            (-5.000, 0.372, -0.985, 0.672, 0.51, 2.05), (-4.400, 0.385, -1.005, 0.680, 0.51, 2.10), (-3.600, 0.400, -1.025, 0.690, 0.52, 2.15),
            (-2.800, 0.415, -1.040, 0.696, 0.52, 2.20), (-2.200, 0.425, -1.045, 0.700, 0.52, 2.20), (-1.800, 0.432, -1.050, 0.702, 0.52, 2.20),
            (-1.300, 0.440, -1.050, 0.702, 0.52, 2.20), (-0.800, 0.445, -1.040, 0.696, 0.52, 2.20), (-0.300, 0.450, -1.020, 0.680, 0.52, 2.20),
            (0.200, 0.450, -0.980, 0.645, 0.52, 2.20), (0.700, 0.430, -0.920, 0.590, 0.50, 2.10), (1.200, 0.400, -0.850, 0.520, 0.50, 2.05),
            (1.700, 0.360, -0.770, 0.450, 0.50, 2.05), (2.200, 0.320, -0.680, 0.370, 0.50, 2.00), (2.700, 0.270, -0.580, 0.290, 0.50, 2.00),
            (3.200, 0.220, -0.470, 0.210, 0.50, 2.00), (3.550, 0.180, -0.380, 0.140, 0.50, 2.00), (3.800, 0.150, -0.300, 0.070, 0.50, 2.00),
            (3.900, 0.130, -0.260, 0.020, 0.50, 2.00)],
        'spinner': True,
    }],
    'cockpit': {'body': 0, 'y0': -1.80, 'y1': 0.55,
                'xs': [(-6.26, 0.24), (-1.80, 0.50), (-1.50, 0.60), (-0.80, 0.64), (0.00, 0.60), (0.40, 0.52), (0.55, 0.46), (1.50, 0.15), (3.90, 0.008)]},
    # the -1D's raised hood: a framed windscreen, then a clear bubble with one frame at its tail
    'canopy': {'roof': [(-1.80, 0.56), (-1.42, 0.98), (-1.00, 1.12), (-0.40, 1.15), (0.10, 1.08), (0.40, 0.92), (0.55, 0.72)],
               'roof_w': [(-1.80, 0.34), (-1.42, 0.42), (-0.80, 0.48), (0.00, 0.45), (0.55, 0.28)],
               'round': 3, 'bulge': 0.03, 'screen': -1.42, 'bows': [0.30], 'rails': []},
    # the inverted gull: the inner wing runs down to the knee, the outer wing up from it
    'wing': {'le': [(0, -4.25), (1.0, -4.23), (2.0, -4.18), (3.0, -4.10), (4.0, -4.00), (5.0, -3.88), (5.6, -3.78), (6.0, -3.62), (6.27, -3.35)],
             'te': [(0, -1.55), (1.0, -1.70), (2.0, -1.90), (3.0, -2.12), (4.0, -2.35), (5.0, -2.58), (5.6, -2.72), (6.0, -2.86), (6.27, -3.05)],
             'mid': [(0, -0.60), (0.7, -0.82), (1.3, -1.08), (1.85, -1.22), (2.3, -1.18), (4.0, -0.86), (6.27, -0.46)],
             'tc': [(0, 0.16), (2.0, 0.15), (6.27, 0.10)], 'camber': 0.012,
             'tip': 6.27, 'tip_r': 0.55, 'aileron': {'s': (4.05, 5.90), 'f': 0.75}},
    'tail': {'le': [(0, 2.55), (0.8, 2.65), (1.5, 2.85), (1.95, 3.05), (2.22, 3.30)],
             'te': [(0, 3.80), (0.8, 3.78), (1.5, 3.72), (1.95, 3.62), (2.22, 3.45)],
             'mid': [(0, -0.10), (2.22, -0.09)], 'tc': [(0, 0.10), (2.22, 0.08)],
             'tip': 2.22, 'tip_r': 0.30, 'elevator': {'s': (0.20, 2.00), 'y': 3.30}},
    'fins': [{'le': [(0.10, 2.40), (0.4, 2.72), (0.8, 3.02), (1.15, 3.26), (1.40, 3.42), (1.62, 3.64)],
              'te': [(0.10, 4.00), (0.6, 4.02), (1.0, 3.98), (1.3, 3.90), (1.62, 3.76)],
              'tc': [(0, 0.09), (1.62, 0.08)], 'h0': 0.10, 'h1': 1.62, 'tip_r': 0.32,
              'rudder': {'y': 3.52, 'h': (0.10, 1.50)}}],
    'pit_squeeze': {'y': (-1.86, -1.68), 'z': (-0.35, 0.45)},
    'props': [{'name': 'F4U_Propeller', 'body': 0, 'blades': 3, 'radius': 2.03, 'pitch': 3.2, 'chord': 0.32,
               'spinner_len': 0.30, 'blade_y': 0.12, 'shape': 0.45}],
}

def extras(C):
    loft, tube, BODY, np, math = C['loft'], C['tube'], C['BODY'], C['np'], C['math']
    b = C['bodies'][0]
    le, te, mid, tc = C['WING']
    # the intakes in the inner wings' leading edges (oil coolers and the supercharger's air)
    for sgn in (-1, 1):
        xs_ = 1.35; y0 = float(le(xs_)); zc = float(mid(xs_))
        loft(BODY, 'inlet' + ('L' if sgn > 0 else 'R'), [(y0 - 0.02, 0.50, zc + 0.07, zc - 0.07), (y0 + 0.10, 0.52, zc + 0.11, zc - 0.11), (y0 + 0.30, 0.50, zc + 0.10, zc - 0.10)],
             mouth=0.06, x=sgn * xs_, n=4.0)
    # the exhaust stacks low on each side behind the cowl
    for sgn in (-1, 1):
        for k in range(3):
            y = -4.75 + k * 0.13; z = -0.70
            hx = b.half_x(y, z)
            tube((sgn * (hx - 0.04), y, z), (sgn * (hx + 0.06), y + 0.12, z - 0.05), 0.045, 0.040, 'sw_steel', nseg=8, squash=0.7)
    # six .50s, three in each outer wing, just poking out of the leading edge
    for sgn in (-1, 1):
        for s in (3.25, 3.50, 3.75):
            tube((sgn * s, le(s) + 0.20, mid(s) - 0.01), (sgn * s, le(s) - 0.16, mid(s) - 0.01), 0.026, 0.022, 'sw_steel', nseg=8)
    # the mast behind the hood, the pitot on the right wingtip
    tube((0, 0.75, b.top(0, 0.75) - 0.03), (0, 0.85, b.top(0, 0.75) + 0.40), 0.028, 0.012, 'sw_paint', nseg=8, squash=0.45)
    s = 5.6; tube((-s, le(s) + 0.30, mid(s) - 0.06), (-s, le(s) - 0.22, mid(s) - 0.06), 0.014, 0.010, 'sw_steel', nseg=6)
