# The B-25J Mitchell for plane_hull.py, at the real aircraft's proportions (20.6 m span, 16.1 m long; the body a
# little plumper, as the cartoon aircraft are): the glazed bombardier's nose, the stepped flight deck, the gull of
# the inner wing (dihedral out to the engines, the outer wing flat), the two R-2600s in long nacelles, the twin fins
# on the tailplane's tips, the top turret and the tail gunner's step. The glazing is painted on (the bomber has no
# crew in the game). The propellers are B25_Prop0 (left) and B25_Prop1 (right). Nose is -y, up is +z, the pilot's
# left is +x.
XN, ZN, YN = 3.55, 0.25, -4.85        # the nacelles' line, thrust line and propeller plane

def nacelle(x, y0, zc):
    """A radial's nacelle from the hub back past the wing's trailing edge."""
    s = [(0.00, 0.26, 0.26, 0.26), (0.03, 0.46, 0.46, 0.46), (0.08, 0.60, 0.60, 0.60), (0.17, 0.68, 0.68, 0.68), (0.45, 0.71, 0.72, 0.71),
         (1.10, 0.71, 0.76, 0.70), (1.90, 0.66, 0.80, 0.66), (2.90, 0.56, 0.80, 0.60), (4.20, 0.46, 0.68, 0.50), (5.40, 0.32, 0.48, 0.36),
         (6.40, 0.16, 0.24, 0.18), (6.90, 0.02, 0.04, 0.03)]
    return {'sections': [(y0 + dy, zc + t, zc - b, w, 0.5, 2.0) for (dy, t, b, w) in s], 'x': x, 'spinner': True,
            'chart': 'boom' + ('L' if x > 0 else 'R'), 'n': 70}

FIN = {'le': [(0.42, 6.60), (1.0, 6.70), (1.6, 6.86), (2.05, 7.08), (2.35, 7.38)],
       'te': [(0.42, 7.98), (1.0, 7.99), (1.6, 7.94), (2.05, 7.82), (2.35, 7.60)],
       'tc': [(0, 0.10), (2.35, 0.09)], 'h0': 0.42, 'h1': 2.35, 'tip_r': 0.34,
       'rudder': {'y': 7.50, 'h': (0.50, 2.20)},
       'below': {'le': [(-0.55, 7.05), (-0.30, 6.85), (0.00, 6.75), (0.42, 6.66)], 'te': [(-0.55, 7.75), (-0.20, 7.92), (0.42, 7.98)], 'h0': -0.55, 'h1': 0.42}}
SPEC = {
    'prefix': 'B25', 'ppu': 140,
    'bodies': [
        {'sections': [   # y, top, bottom, half width, centre fraction, squareness
            (-7.950, 0.000, -0.420, 0.060, 0.50, 2.0), (-7.850, 0.210, -0.630, 0.360, 0.50, 2.0), (-7.550, 0.410, -0.830, 0.590, 0.50, 2.0),
            (-7.000, 0.530, -0.930, 0.700, 0.50, 2.1), (-6.200, 0.590, -0.970, 0.750, 0.50, 2.2), (-5.600, 0.640, -0.990, 0.765, 0.50, 2.2),
            (-5.100, 0.900, -1.000, 0.775, 0.48, 2.3), (-4.400, 1.020, -1.000, 0.780, 0.48, 2.3), (-3.000, 1.030, -1.000, 0.780, 0.48, 2.3),
            (-1.000, 1.000, -0.980, 0.775, 0.48, 2.3), (1.000, 0.930, -0.930, 0.745, 0.48, 2.3), (3.000, 0.820, -0.790, 0.670, 0.48, 2.25),
            (5.000, 0.690, -0.590, 0.550, 0.50, 2.2), (6.500, 0.580, -0.410, 0.450, 0.50, 2.1), (7.500, 0.510, -0.270, 0.370, 0.50, 2.05),
            (8.100, 0.450, -0.170, 0.290, 0.50, 2.0), (8.300, 0.330, -0.060, 0.120, 0.50, 2.0), (8.350, 0.200, 0.020, 0.020, 0.50, 2.0)],
         'nose_chart': 'sw_paint'},
        nacelle(XN, YN, ZN), nacelle(-XN, YN, ZN),
    ],
    'wing': {'le': [(0, -2.80), (2.0, -2.74), (4.0, -2.64), (6.0, -2.46), (8.0, -2.26), (9.6, -2.08), (10.05, -1.95), (10.32, -1.70)],
             'te': [(0, 0.80), (2.0, 0.60), (4.0, 0.36), (6.0, 0.02), (8.0, -0.36), (9.6, -0.66), (10.05, -0.80), (10.32, -1.00)],
             'mid': [(0, -0.12), (1.5, 0.05), (3.0, 0.22), (4.2, 0.30), (5.5, 0.32), (10.32, 0.34)],
             'tc': [(0, 0.17), (4.0, 0.15), (10.32, 0.10)], 'camber': 0.012,
             'tip': 10.32, 'tip_r': 0.55, 'aileron': {'s': (6.40, 9.70), 'f': 0.74}},
    'tail': {'le': [(0, 6.45), (2.0, 6.55), (3.0, 6.68), (3.45, 6.82)],
             'te': [(0, 7.98), (2.0, 7.90), (3.0, 7.78), (3.45, 7.66)],
             'mid': [(0, 0.42), (3.45, 0.42)], 'tc': [(0, 0.10), (3.45, 0.09)],
             'tip': 3.45, 'tip_r': 0.15, 'elevator': {'s': (0.35, 3.00), 'y': 7.40}},
    'fins': [dict(FIN, x=3.38, suffix='L'), dict(FIN, x=-3.38, suffix='R')],
    'props': [{'name': 'B25_Prop0', 'body': 1, 'blades': 3, 'radius': 1.90, 'pitch': 3.4, 'chord': 0.30,
               'spinner_len': 0.40, 'blade_y': 0.16, 'shape': 0.55},
              {'name': 'B25_Prop1', 'body': 2, 'blades': 3, 'radius': 1.90, 'pitch': 3.4, 'chord': 0.30,
               'spinner_len': 0.40, 'blade_y': 0.16, 'shape': 0.55, 'phase': 40}],
}

def extras(C):
    loft, tube, BODY, np, math = C['loft'], C['tube'], C['BODY'], C['np'], C['math']
    b = C['bodies'][0]
    # the top turret behind the flight deck, the tail gunner's bulged position
    loft(BODY, 'topT', [(-3.40, 0.10, 1.05, 0.95), (-3.30, 0.40, 1.15, 0.95), (-3.00, 0.50, 1.42, 0.95), (-2.60, 0.50, 1.48, 0.95), (-2.30, 0.40, 1.32, 0.95), (-2.20, 0.10, 1.08, 0.97)], cap_front=True)
    loft(BODY, 'tailT', [(7.60, 0.20, 0.60, 0.00), (7.80, 0.34, 0.75, -0.12), (8.20, 0.34, 0.75, -0.12), (8.55, 0.26, 0.62, 0.00), (8.70, 0.10, 0.45, 0.15)], cap_front=True)
    # the guns: the nose's flexible gun, the turret pair, the tail pair, the four package guns on the nose's sides
    tube((0, -7.80, -0.25), (0, -8.40, -0.27), 0.028, 0.022, 'sw_steel', nseg=8)
    for sx in (-1, 1):
        tube((sx * 0.10, -2.80, 1.38), (sx * 0.10, -3.80, 1.45), 0.028, 0.022, 'sw_steel', nseg=8)
        tube((sx * 0.10, 8.50, 0.40), (sx * 0.10, 9.20, 0.40), 0.028, 0.022, 'sw_steel', nseg=8)
        for k in range(2):
            z = -0.25 - k * 0.20
            loft(BODY, 'pack' + ('L' if sx > 0 else 'R') + str(k), [(-5.6, 0.07, z + 0.06, z - 0.06), (-5.0, 0.09, z + 0.08, z - 0.08), (-4.4, 0.07, z + 0.06, z - 0.06)],
                 x=sx * 0.82, cap_front=True)
            tube((sx * 0.82, -5.5, z), (sx * 0.82, -5.95, z), 0.024, 0.020, 'sw_steel', nseg=8)
    # the exhaust collectors on each nacelle's outer side, the mast
    for x in (XN, -XN):
        sgn = 1 if x > 0 else -1
        tube((x + sgn * 0.62, -3.90, ZN - 0.25), (x + sgn * 0.66, -3.10, ZN - 0.30), 0.07, 0.065, 'sw_steel', nseg=10, squash=0.7)
    tube((0, -1.50, b.top(0, -1.50) - 0.04), (0, -1.30, b.top(0, -1.50) + 0.55), 0.034, 0.014, 'sw_paint', nseg=8, squash=0.45)
