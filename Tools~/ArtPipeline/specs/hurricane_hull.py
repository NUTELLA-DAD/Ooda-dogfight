# The Hawker Hurricane Mk IIc for plane_hull.py, at the real aircraft's proportions (12.2 m span, 9.8 m long) round
# the cartoon fighters' roomy cockpit (the Zero's: its instrument panel at y -1.70, the seat and the eye point where
# they were). The Merlin's long nose and pointed Rotol spinner, the deep body with its humped spine behind the hood,
# the radiator under the wing's centre section, the thick wing with its four long 20 mm cannon, and the tall round
# fin and rudder. Nose is -y, up is +z, the pilot's left is +x.
SPEC = {
    'prefix': 'Hurri', 'ppu': 280,
    'bodies': [{
        'sections': [   # y, top, bottom, half width, centre fraction, squareness
            (-4.900, -0.040, -0.460, 0.210, 0.50, 2.00), (-4.840, 0.040, -0.560, 0.300, 0.52, 2.00), (-4.650, 0.140, -0.690, 0.390, 0.55, 2.10),
            (-4.200, 0.235, -0.810, 0.465, 0.56, 2.20), (-3.600, 0.300, -0.910, 0.520, 0.56, 2.30), (-3.000, 0.355, -0.975, 0.565, 0.55, 2.30),
            (-2.400, 0.400, -1.020, 0.610, 0.54, 2.30), (-1.800, 0.432, -1.050, 0.660, 0.53, 2.30), (-1.300, 0.445, -1.065, 0.700, 0.52, 2.30),
            (-0.800, 0.452, -1.070, 0.702, 0.52, 2.30), (-0.300, 0.462, -1.060, 0.692, 0.52, 2.30), (0.200, 0.500, -1.025, 0.665, 0.52, 2.30),
            (0.550, 0.600, -0.985, 0.630, 0.52, 2.25), (0.900, 0.660, -0.940, 0.590, 0.52, 2.20), (1.500, 0.630, -0.850, 0.520, 0.52, 2.20),
            (2.100, 0.570, -0.740, 0.445, 0.52, 2.15), (2.700, 0.500, -0.620, 0.365, 0.52, 2.10), (3.300, 0.430, -0.500, 0.285, 0.52, 2.05),
            (3.800, 0.365, -0.385, 0.210, 0.52, 2.00), (4.200, 0.305, -0.270, 0.130, 0.52, 2.00), (4.420, 0.265, -0.190, 0.060, 0.52, 2.00),
            (4.500, 0.245, -0.150, 0.015, 0.52, 2.00)],
        'spinner': True,
    }],
    'cockpit': {'body': 0, 'y0': -1.80, 'y1': 0.55,
                'xs': [(-4.90, 0.15), (-1.80, 0.50), (-1.50, 0.60), (-0.80, 0.64), (0.00, 0.60), (0.40, 0.52), (0.55, 0.46), (1.50, 0.18), (4.50, 0.008)]},
    # the framed sliding hood: a flat windscreen, then the hood's bows, its tail meeting the hump
    'canopy': {'roof': [(-1.80, 0.56), (-1.42, 0.98), (-1.00, 1.07), (-0.40, 1.09), (0.10, 1.04), (0.40, 0.94), (0.55, 0.82)],
               'roof_w': [(-1.80, 0.32), (-1.42, 0.40), (-0.80, 0.44), (0.00, 0.42), (0.55, 0.32)],
               'round': 2, 'screen': -1.42, 'bows': [-0.95, -0.45, 0.05], 'rails': [7, 15]},
    'wing': {'le': [(0, -2.75), (1.0, -2.73), (2.0, -2.70), (3.0, -2.67), (4.0, -2.63), (5.0, -2.57), (5.5, -2.51), (5.85, -2.40), (6.08, -2.20)],
             'te': [(0, -0.25), (1.0, -0.38), (2.0, -0.58), (3.0, -0.78), (4.0, -0.98), (5.0, -1.18), (5.5, -1.28), (5.85, -1.42), (6.08, -1.68)],
             'mid': [(0, -0.84), (1.0, -0.84), (1.4, -0.82), (3.5, -0.68), (6.1, -0.52)],
             'tc': [(0, 0.19), (1.2, 0.185), (6.1, 0.12)], 'camber': 0.014,
             'tip': 6.08, 'tip_r': 0.55, 'aileron': {'s': (3.95, 5.70), 'f': 0.74}},
    'tail': {'le': [(0, 3.40), (0.8, 3.48), (1.3, 3.62), (1.6, 3.80), (1.78, 4.02)],
             'te': [(0, 4.42), (0.8, 4.38), (1.3, 4.30), (1.6, 4.20), (1.78, 4.08)],
             'mid': [(0, 0.18), (1.78, 0.19)], 'tc': [(0, 0.10), (1.78, 0.08)],
             'tip': 1.78, 'tip_r': 0.32, 'elevator': {'s': (0.18, 1.62), 'y': 3.98}},
    'fins': [{'le': [(0.20, 3.05), (0.5, 3.32), (0.8, 3.55), (1.1, 3.73), (1.35, 3.87), (1.55, 4.00), (1.70, 4.20)],
              'te': [(0.20, 4.60), (0.7, 4.66), (1.1, 4.63), (1.4, 4.52), (1.70, 4.30)],
              'tc': [(0, 0.10), (1.70, 0.08)], 'h0': 0.20, 'h1': 1.70, 'tip_r': 0.34,
              'rudder': {'y': 4.14, 'h': (0.02, 1.58)}}],
    'pit_squeeze': {'y': (-1.86, -1.68), 'z': (-0.35, 0.45)},
    'props': [{'name': 'Hurri_Propeller', 'body': 0, 'blades': 3, 'radius': 1.72, 'pitch': 2.7, 'chord': 0.30,
               'spinner_len': 0.72, 'blade_y': 0.26, 'shape': 0.50}],
}

def extras(C):
    loft, tube, BODY, np, math = C['loft'], C['tube'], C['BODY'], C['np'], C['math']
    b = C['bodies'][0]
    # the radiator under the centre section, and the carburettor's intake under the nose
    loft(BODY, 'rad', [(-1.35, 0.20, -0.92, -1.00), (-1.20, 0.30, -0.92, -1.22), (-0.80, 0.35, -0.92, -1.33), (-0.20, 0.34, -0.92, -1.31),
                       (0.25, 0.29, -0.92, -1.20), (0.50, 0.18, -0.92, -1.04)], mouth=0.05)
    loft(BODY, 'chin', [(-3.95, 0.09, -0.72, -0.80), (-3.85, 0.12, -0.74, -0.90), (-3.55, 0.13, -0.80, -0.96), (-3.25, 0.11, -0.86, -0.97), (-3.05, 0.05, -0.90, -0.96)], mouth=0.04)
    # six exhaust stubs each side, along the cowl
    for sgn in (-1, 1):
        for k in range(6):
            y = -4.30 + k * 0.18; z = 0.06
            hx = b.half_x(y, z)
            tube((sgn * (hx - 0.04), y, z), (sgn * (hx + 0.07), y + 0.08, z - 0.03), 0.050, 0.044, 'sw_steel', nseg=8, squash=0.7)
    # the four 20 mm Hispanos, long barrels out of the leading edge in pairs
    le = C['WING'][0]; mid = C['WING'][2]
    for sgn in (-1, 1):
        for s in (2.05, 2.50):
            tube((sgn * s, le(s) + 0.25, mid(s) - 0.02), (sgn * s, le(s) - 0.78, mid(s) - 0.02), 0.048, 0.034, 'sw_steel', nseg=10)
    # the mast behind the hood, the pitot under the left wing
    tube((0, 0.95, b.top(0, 0.95) - 0.03), (0, 1.05, b.top(0, 0.95) + 0.48), 0.030, 0.013, 'sw_paint', nseg=8, squash=0.45)
    s = 4.9; tube((s, le(s) + 0.30, mid(s) - 0.12), (s, le(s) - 0.20, mid(s) - 0.12), 0.014, 0.010, 'sw_steel', nseg=6)
