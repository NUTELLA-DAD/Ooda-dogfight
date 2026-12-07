# The Yak-3 for plane_hull.py, at the real aircraft's proportions (9.2 m span, 8.5 m long) round the cartoon
# fighters' roomy cockpit (the Zero's: its instrument panel at y -1.70, the seat and the eye point where they were).
# The small, clean Klimov nose with its pointed spinner (the cannon fired through it) and the two cowl guns' troughs,
# the bubble-like hood over a cut-down spine, the radiator's bath under the centre section, the short wing and the
# small round fin. Nose is -y, up is +z, the pilot's left is +x.
SPEC = {
    'prefix': 'Yak3', 'ppu': 310,
    'bodies': [{
        'sections': [   # y, top, bottom, half width, centre fraction, squareness
            (-4.200, -0.050, -0.450, 0.200, 0.50, 2.00), (-4.140, 0.035, -0.545, 0.290, 0.52, 2.00), (-3.950, 0.135, -0.665, 0.380, 0.54, 2.10),
            (-3.500, 0.235, -0.800, 0.460, 0.55, 2.20), (-3.000, 0.305, -0.900, 0.530, 0.55, 2.25), (-2.400, 0.370, -0.980, 0.605, 0.54, 2.25),
            (-1.800, 0.428, -1.030, 0.665, 0.53, 2.25), (-1.300, 0.440, -1.040, 0.700, 0.52, 2.25), (-0.800, 0.445, -1.030, 0.700, 0.52, 2.25),
            (-0.300, 0.450, -1.000, 0.684, 0.52, 2.20), (0.200, 0.450, -0.950, 0.645, 0.52, 2.20), (0.700, 0.420, -0.880, 0.585, 0.52, 2.15),
            (1.200, 0.375, -0.790, 0.505, 0.52, 2.10), (1.700, 0.325, -0.690, 0.420, 0.52, 2.05), (2.200, 0.275, -0.580, 0.335, 0.52, 2.00),
            (2.700, 0.225, -0.470, 0.250, 0.52, 2.00), (3.150, 0.180, -0.370, 0.172, 0.52, 2.00), (3.550, 0.145, -0.280, 0.100, 0.52, 2.00),
            (3.850, 0.120, -0.215, 0.045, 0.52, 2.00), (3.960, 0.110, -0.190, 0.014, 0.52, 2.00)],
        'spinner': True,
    }],
    'cockpit': {'body': 0, 'y0': -1.80, 'y1': 0.55,
                'xs': [(-4.20, 0.15), (-1.80, 0.50), (-1.50, 0.60), (-0.80, 0.64), (0.00, 0.60), (0.40, 0.52), (0.55, 0.46), (1.50, 0.14), (3.96, 0.008)]},
    'canopy': {'roof': [(-1.80, 0.56), (-1.42, 0.96), (-1.00, 1.08), (-0.40, 1.11), (0.10, 1.04), (0.40, 0.88), (0.55, 0.70)],
               'roof_w': [(-1.80, 0.33), (-1.42, 0.42), (-0.80, 0.48), (0.00, 0.45), (0.55, 0.28)],
               'round': 3, 'bulge': 0.03, 'screen': -1.42, 'bows': [0.22], 'rails': []},
    'wing': {'le': [(0, -2.90), (1.5, -2.84), (3.0, -2.75), (4.0, -2.66), (4.4, -2.56), (4.62, -2.36)],
             'te': [(0, -0.80), (1.5, -1.05), (3.0, -1.33), (4.0, -1.55), (4.4, -1.68), (4.62, -1.90)],
             'mid': [(0, -0.82), (4.62, -0.38)],
             'tc': [(0, 0.14), (2.0, 0.13), (4.62, 0.10)], 'camber': 0.012,
             'tip': 4.62, 'tip_r': 0.36, 'aileron': {'s': (2.60, 4.30), 'f': 0.74}},
    'tail': {'le': [(0, 3.00), (0.7, 3.06), (1.2, 3.18), (1.45, 3.36), (1.56, 3.56)],
             'te': [(0, 3.92), (0.7, 3.90), (1.2, 3.82), (1.45, 3.72), (1.56, 3.62)],
             'mid': [(0, 0.00), (1.56, 0.01)], 'tc': [(0, 0.10), (1.56, 0.08)],
             'tip': 1.56, 'tip_r': 0.26, 'elevator': {'s': (0.18, 1.42), 'y': 3.55}},
    'fins': [{'le': [(0.05, 2.85), (0.35, 3.10), (0.7, 3.32), (1.0, 3.45), (1.20, 3.56), (1.32, 3.72)],
              'te': [(0.05, 4.06), (0.5, 4.06), (0.9, 4.00), (1.15, 3.92), (1.32, 3.82)],
              'tc': [(0, 0.09), (1.32, 0.08)], 'h0': 0.05, 'h1': 1.32, 'tip_r': 0.30,
              'rudder': {'y': 3.68, 'h': (0.02, 1.22)}}],
    'pit_squeeze': {'y': (-1.86, -1.68), 'z': (-0.35, 0.45)},
    'props': [{'name': 'Yak3_Propeller', 'body': 0, 'blades': 3, 'radius': 1.50, 'pitch': 2.6, 'chord': 0.27,
               'spinner_len': 0.70, 'blade_y': 0.24, 'shape': 0.48}],
}

def extras(C):
    loft, tube, BODY, np, math = C['loft'], C['tube'], C['BODY'], C['np'], C['math']
    b = C['bodies'][0]
    le, te, mid, tc = C['WING']
    # the radiator's bath under the centre section, and the oil coolers' slots in the wing roots
    loft(BODY, 'rad', [(-0.85, 0.18, -0.92, -1.00), (-0.70, 0.25, -0.92, -1.20), (-0.20, 0.27, -0.92, -1.27), (0.40, 0.25, -0.90, -1.22), (0.90, 0.14, -0.86, -1.00)], mouth=0.05)
    for sgn in (-1, 1):
        xs_ = 0.95; y0 = float(le(xs_)); zc = float(mid(xs_))
        loft(BODY, 'inlet' + ('L' if sgn > 0 else 'R'), [(y0 - 0.02, 0.24, zc + 0.05, zc - 0.05), (y0 + 0.10, 0.25, zc + 0.08, zc - 0.08), (y0 + 0.28, 0.24, zc + 0.07, zc - 0.07)],
             mouth=0.05, x=sgn * xs_, n=4.0)
    # six exhaust stubs each side
    for sgn in (-1, 1):
        for k in range(6):
            y = -3.75 + k * 0.16; z = 0.04
            hx = b.half_x(y, z)
            tube((sgn * (hx - 0.04), y, z), (sgn * (hx + 0.06), y + 0.08, z - 0.03), 0.045, 0.040, 'sw_steel', nseg=8, squash=0.7)
    # the two UBS guns in the cowl's top
    for sgn in (-1, 1):
        tube((sgn * 0.13, -2.60, b.top(sgn * 0.13, -2.60) - 0.02), (sgn * 0.13, -3.30, b.top(sgn * 0.13, -3.30) + 0.01), 0.026, 0.022, 'sw_steel', nseg=8)
    # the mast, the pitot on the left wingtip
    tube((0, 0.70, b.top(0, 0.70) - 0.03), (0, 0.80, b.top(0, 0.70) + 0.38), 0.026, 0.012, 'sw_paint', nseg=8, squash=0.45)
    s = 4.1; tube((s, le(s) + 0.30, mid(s) - 0.05), (s, le(s) - 0.20, mid(s) - 0.05), 0.014, 0.010, 'sw_steel', nseg=6)
