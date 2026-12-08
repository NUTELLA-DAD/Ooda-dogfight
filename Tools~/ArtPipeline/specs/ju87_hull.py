# The Ju 87 D Stuka for plane_hull.py, at the real aircraft's proportions (13.8 m span, 11.1 m long; the body a
# little plumper, as the cartoon aircraft are): the Jumo 211's nose with the big radiator under it, the long
# two-seat greenhouse (a raised glazed hood, painted, as the bomber has no crew in the game), the inverted gull
# wing with its dive brakes under the outer panels, the spatted legs at the knees (a siren on each), and the tall
# tail with a braced tailplane. The propeller is Ju87_Propeller. Nose is -y, up is +z, the pilot's left is +x.
SPEC = {
    'prefix': 'Ju87', 'ppu': 210,
    'bodies': [{
        'sections': [   # y, top, bottom, half width, centre fraction, squareness
            (-5.450, 0.080, -0.280, 0.190, 0.50, 2.00), (-5.380, 0.190, -0.410, 0.300, 0.52, 2.00), (-5.150, 0.320, -0.580, 0.400, 0.54, 2.10),
            (-4.600, 0.450, -0.720, 0.480, 0.55, 2.20), (-3.900, 0.550, -0.820, 0.540, 0.55, 2.25), (-3.000, 0.620, -0.880, 0.580, 0.55, 2.30),
            (-2.000, 0.660, -0.900, 0.600, 0.55, 2.30), (-1.000, 0.680, -0.900, 0.600, 0.55, 2.30), (0.000, 0.680, -0.880, 0.580, 0.55, 2.30),
            (1.000, 0.660, -0.840, 0.540, 0.55, 2.25), (2.000, 0.620, -0.740, 0.470, 0.55, 2.20), (3.000, 0.560, -0.600, 0.390, 0.55, 2.10),
            (4.000, 0.480, -0.440, 0.300, 0.55, 2.05), (4.800, 0.400, -0.300, 0.210, 0.55, 2.00), (5.400, 0.330, -0.180, 0.120, 0.55, 2.00),
            (5.700, 0.280, -0.100, 0.035, 0.55, 2.00)],
        'spinner': True,
    }],
    'wing': {'le': [(0, -2.65), (2.0, -2.62), (4.0, -2.48), (5.6, -2.35), (6.4, -2.18), (6.90, -1.90)],
             'te': [(0, 0.00), (2.0, -0.20), (4.0, -0.62), (5.6, -0.98), (6.4, -1.20), (6.90, -1.55)],
             'mid': [(0, -0.66), (0.8, -0.90), (1.6, -1.14), (2.1, -1.20), (2.6, -1.13), (4.5, -0.76), (6.90, -0.44)],
             'tc': [(0, 0.16), (2.0, 0.15), (6.90, 0.10)], 'camber': 0.012,
             'tip': 6.90, 'tip_r': 0.45, 'aileron': {'s': (4.30, 6.55), 'f': 0.74}},
    'tail': {'le': [(0, 4.00), (1.5, 4.10), (2.3, 4.30), (2.62, 4.62)],
             'te': [(0, 5.35), (1.5, 5.30), (2.3, 5.15), (2.62, 4.90)],
             'mid': [(0, 0.38), (2.62, 0.40)], 'tc': [(0, 0.10), (2.62, 0.08)],
             'tip': 2.62, 'tip_r': 0.30, 'elevator': {'s': (0.25, 2.35), 'y': 4.95}},
    'fins': [{'le': [(0.40, 3.90), (0.8, 4.30), (1.3, 4.62), (1.8, 4.85), (2.15, 5.05), (2.38, 5.30)],
              'te': [(0.40, 5.82), (1.0, 5.86), (1.6, 5.76), (2.1, 5.56), (2.38, 5.40)],
              'tc': [(0, 0.10), (2.38, 0.08)], 'h0': 0.40, 'h1': 2.38, 'tip_r': 0.40,
              'rudder': {'y': 5.32, 'h': (0.12, 2.22)}}],
    'props': [{'name': 'Ju87_Propeller', 'body': 0, 'blades': 3, 'radius': 1.70, 'pitch': 2.8, 'chord': 0.32,
               'spinner_len': 0.72, 'blade_y': 0.24, 'shape': 0.50}],
}

def extras(C):
    loft, tube, BODY, np, math = C['loft'], C['tube'], C['BODY'], C['np'], C['math']
    b = C['bodies'][0]
    le, te, mid, tc = C['WING']
    # the big radiator under the nose, and the oil cooler's scoop on top of the cowl
    loft(BODY, 'chin', [(-4.95, 0.28, -0.62, -0.85), (-4.80, 0.40, -0.62, -1.10), (-4.30, 0.44, -0.64, -1.20), (-3.70, 0.40, -0.70, -1.14), (-3.30, 0.24, -0.76, -0.95)], mouth=0.06, n=3.5)
    loft(BODY, 'oil', [(-5.05, 0.10, 0.44, 0.30), (-4.90, 0.14, 0.50, 0.32), (-4.50, 0.14, 0.52, 0.36), (-4.10, 0.08, 0.56, 0.45)], mouth=0.04)
    # the long greenhouse: pilot and gunner under one raised glazed hood (its glazing painted)
    loft(BODY, 'hood', [(-2.45, 0.28, 0.70, 0.58), (-2.15, 0.44, 1.12, 0.58), (-1.70, 0.48, 1.24, 0.58), (-0.20, 0.48, 1.26, 0.60),
                        (0.50, 0.44, 1.18, 0.60), (0.95, 0.30, 0.92, 0.62)], n=2.4, cap_front=True)
    tube((0.08, 0.90, 1.00), (0.08, 1.55, 1.12), 0.026, 0.020, 'sw_steel', nseg=8)
    tube((-0.08, 0.90, 1.00), (-0.08, 1.55, 1.12), 0.026, 0.020, 'sw_steel', nseg=8)
    # the spatted legs at the knees, each with its siren on the front
    for sgn in (-1, 1):
        x = sgn * 2.10; zl = float(mid(2.10)) - 0.12
        loft(BODY, 'leg' + ('L' if sgn > 0 else 'R'), [(-2.42, 0.04, zl, -1.95), (-2.32, 0.11, zl, -1.95), (-1.85, 0.12, zl, -1.90), (-1.55, 0.04, zl, -1.85)], x=x, cap_front=True)
        loft(BODY, 'spat' + ('L' if sgn > 0 else 'R'), [(-2.95, 0.05, -2.10, -2.20), (-2.80, 0.16, -1.95, -2.45), (-2.40, 0.22, -1.85, -2.62),
                                                         (-2.00, 0.21, -1.80, -2.60), (-1.60, 0.15, -1.75, -2.36), (-1.25, 0.06, -1.65, -2.10)], x=x, cap_front=True)
        tube((x, -2.40, -1.55), (x, -2.62, -1.55), 0.10, 0.10, 'sw_steel', nseg=12)
        # the dive brake slats under the outer wing
        for s0 in (3.15, 4.65):
            yb = float(le(s0)) + 0.30; zb = float(mid(s0)) - 0.24
            loft(BODY, 'brake' + ('L' if sgn > 0 else 'R') + str(int(s0)), [(yb - 0.03, 0.70, zb + 0.10, zb - 0.02), (yb + 0.03, 0.70, zb + 0.10, zb - 0.02), (yb + 0.10, 0.70, zb + 0.10, zb + 0.04)],
                 x=sgn * (s0 + 0.0), n=6.0, cap_front=True)
    # the tailplane's struts, the exhausts, the wing guns
    for sgn in (-1, 1):
        tube((sgn * 0.30, 4.40, -0.15), (sgn * 1.30, 4.55, 0.36), 0.030, 0.030, 'sw_paint', nseg=8)
        for k in range(6):
            y = -4.55 + k * 0.16; z = 0.12; hx = b.half_x(y, z)
            tube((sgn * (hx - 0.04), y, z), (sgn * (hx + 0.06), y + 0.08, z - 0.03), 0.045, 0.040, 'sw_steel', nseg=8, squash=0.7)
        s = 2.75; tube((sgn * s, le(s) + 0.20, mid(s) - 0.02), (sgn * s, le(s) - 0.20, mid(s) - 0.02), 0.026, 0.022, 'sw_steel', nseg=8)
    tube((0, 1.30, b.top(0, 1.30) - 0.03), (0, 1.40, b.top(0, 1.30) + 0.40), 0.028, 0.012, 'sw_paint', nseg=8, squash=0.45)
