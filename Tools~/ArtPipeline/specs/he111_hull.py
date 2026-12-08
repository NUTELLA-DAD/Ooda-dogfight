# The He 111 H-6 for plane_hull.py, at the real aircraft's proportions (22.6 m span, 16.4 m long; the body a little
# plumper, as the cartoon aircraft are): the fully glazed bullet nose with no step for the pilot, the two Jumo 211s
# in round nacelles (their annular radiators round the front), the big elliptical wing, the ventral gondola, and the
# round fin and tailplane. The glazing is painted on (the bomber has no crew in the game). The propellers are
# He111_Prop0 (left) and He111_Prop1 (right). Nose is -y, up is +z, the pilot's left is +x.
XN, ZN, YN = 3.05, -0.25, -4.90

def nacelle(x, y0, zc):
    """A Jumo's round nacelle: the annular radiator round the front, then back over the wing."""
    s = [(0.00, 0.26, 0.26, 0.26), (0.03, 0.46, 0.46, 0.46), (0.08, 0.58, 0.58, 0.58), (0.20, 0.64, 0.64, 0.64), (0.60, 0.66, 0.68, 0.66),
         (1.40, 0.64, 0.72, 0.64), (2.40, 0.58, 0.72, 0.60), (3.60, 0.48, 0.64, 0.52), (4.80, 0.34, 0.48, 0.38), (5.90, 0.18, 0.26, 0.20),
         (6.50, 0.02, 0.04, 0.03)]
    return {'sections': [(y0 + dy, zc + t, zc - b, w, 0.5, 2.0) for (dy, t, b, w) in s], 'x': x, 'spinner': True,
            'chart': 'boom' + ('L' if x > 0 else 'R'), 'n': 70}

SPEC = {
    'prefix': 'He111', 'ppu': 125,
    'bodies': [
        {'sections': [   # y, top, bottom, half width, centre fraction, squareness
            (-8.050, 0.080, -0.260, 0.060, 0.50, 2.0), (-7.950, 0.330, -0.560, 0.390, 0.50, 2.0), (-7.600, 0.560, -0.810, 0.630, 0.50, 2.0),
            (-7.000, 0.730, -0.960, 0.790, 0.50, 2.0), (-6.200, 0.830, -1.030, 0.860, 0.50, 2.05), (-5.000, 0.890, -1.060, 0.885, 0.50, 2.1),
            (-3.000, 0.910, -1.060, 0.885, 0.50, 2.1), (-1.000, 0.890, -1.030, 0.865, 0.50, 2.1), (1.000, 0.830, -0.960, 0.805, 0.50, 2.1),
            (3.000, 0.730, -0.830, 0.705, 0.50, 2.05), (5.000, 0.590, -0.630, 0.565, 0.50, 2.0), (6.500, 0.470, -0.450, 0.425, 0.50, 2.0),
            (7.600, 0.370, -0.290, 0.305, 0.50, 2.0), (8.200, 0.290, -0.170, 0.185, 0.50, 2.0), (8.450, 0.210, -0.090, 0.045, 0.50, 2.0)],
         'nose_chart': 'sw_paint'},
        nacelle(XN, YN, ZN), nacelle(-XN, YN, ZN),
    ],
    'wing': {'le': [(0, -3.50), (2.0, -3.40), (4.0, -3.12), (6.0, -2.76), (8.0, -2.36), (9.8, -1.96), (10.8, -1.56), (11.32, -1.00)],
             'te': [(0, 1.50), (2.0, 1.30), (4.0, 0.95), (6.0, 0.56), (8.0, 0.16), (9.8, -0.24), (10.8, -0.56), (11.32, -0.86)],
             'mid': [(0, -0.55), (11.32, 0.25)],
             'tc': [(0, 0.18), (4.0, 0.16), (11.32, 0.10)], 'camber': 0.012,
             'tip': 11.32, 'tip_r': 1.10, 'aileron': {'s': (6.80, 10.40), 'f': 0.74}},
    'tail': {'le': [(0, 6.00), (2.0, 6.10), (3.2, 6.35), (3.9, 6.75), (4.10, 7.10)],
             'te': [(0, 7.95), (2.0, 7.92), (3.2, 7.80), (3.9, 7.55), (4.10, 7.25)],
             'mid': [(0, 0.15), (4.10, 0.16)], 'tc': [(0, 0.10), (4.10, 0.08)],
             'tip': 4.10, 'tip_r': 0.75, 'elevator': {'s': (0.40, 3.70), 'y': 7.30}},
    'fins': [{'le': [(0.30, 5.60), (0.8, 6.30), (1.4, 6.85), (2.0, 7.20), (2.4, 7.42), (2.75, 7.75)],
              'te': [(0.30, 8.50), (1.0, 8.56), (1.8, 8.46), (2.4, 8.26), (2.75, 7.95)],
              'tc': [(0, 0.10), (2.75, 0.08)], 'h0': 0.30, 'h1': 2.75, 'tip_r': 0.60,
              'rudder': {'y': 7.78, 'h': (0.10, 2.50)}}],
    'props': [{'name': 'He111_Prop0', 'body': 1, 'blades': 3, 'radius': 1.75, 'pitch': 3.2, 'chord': 0.30,
               'spinner_len': 0.80, 'blade_y': 0.22, 'shape': 0.50},
              {'name': 'He111_Prop1', 'body': 2, 'blades': 3, 'radius': 1.75, 'pitch': 3.2, 'chord': 0.30,
               'spinner_len': 0.80, 'blade_y': 0.22, 'shape': 0.50, 'phase': 40}],
}

def extras(C):
    loft, tube, BODY, np, math = C['loft'], C['tube'], C['BODY'], C['np'], C['math']
    b = C['bodies'][0]
    # the ventral gondola (the Bola) under the fuselage, its gun out of the back
    loft(BODY, 'gondola', [(-2.70, 0.20, -0.95, -1.10), (-2.40, 0.42, -0.95, -1.42), (-1.60, 0.48, -0.95, -1.60), (0.20, 0.46, -0.95, -1.56),
                           (0.90, 0.38, -0.92, -1.34), (1.20, 0.18, -0.90, -1.05)], cap_front=True)
    tube((0, 1.05, -1.22), (0, 1.75, -1.22), 0.028, 0.022, 'sw_steel', nseg=8)
    # the nose gun in its offset ball, the dorsal gunner's MG, the beam guns
    tube((0.18, -7.85, -0.05), (0.18, -8.45, -0.06), 0.028, 0.022, 'sw_steel', nseg=8)
    tube((0, 1.35, b.top(0, 1.35) - 0.02), (0, 2.05, b.top(0, 1.35) + 0.12), 0.028, 0.022, 'sw_steel', nseg=8)
    for sx in (-1, 1):
        tube((sx * 0.75, 3.20, 0.10), (sx * 1.30, 3.10, 0.10), 0.026, 0.020, 'sw_steel', nseg=8)
    # the exhaust stubs along each nacelle's sides, the mast
    for x in (XN, -XN):
        for sgn in (-1, 1):
            for k in range(3):
                y = YN + 0.75 + k * 0.30
                tube((x + sgn * 0.60, y, ZN + 0.05), (x + sgn * 0.72, y + 0.10, ZN + 0.02), 0.045, 0.040, 'sw_steel', nseg=8, squash=0.7)
    tube((0, -1.80, b.top(0, -1.80) - 0.04), (0, -1.55, b.top(0, -1.80) + 0.55), 0.034, 0.014, 'sw_paint', nseg=8, squash=0.45)
