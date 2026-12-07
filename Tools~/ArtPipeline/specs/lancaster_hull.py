# The Avro Lancaster B.I for plane_hull.py, at the real aircraft's proportions (31.1 m span, 21.1 m long; the body a
# little plumper, as the cartoon aircraft are): the deep slab-sided fuselage with the nose turret and the bomb
# aimer's blister, the big glazed canopy high on top, the mid-upper and tail turrets, four Merlins in slim nacelles
# (each with its radiator under the spinner), the wing's constant-chord centre section and tapered outer panels, and
# the twin oval fins on the tailplane's tips. The glazing is painted on (the bomber has no crew in the game). The
# propellers are Lanc_Prop0 and Lanc_Prop1 outboard, Lanc_Prop2 and Lanc_Prop3 inboard, the even ones on the left,
# as the B-17's. Nose is -y, up is +z, the pilot's left is +x.
XI, XO = 3.55, 7.45          # the nacelles' lines
ZI, ZO = -0.45, -0.22        # their thrust lines
YI, YO = -6.55, -6.05        # their propellers' planes

def nacelle(x, y0, zc, rear):
    """A Merlin's slim nacelle: the spinner's ring, the cowl, then back over the wing."""
    s = [(0.00, 0.30, 0.30, 0.30), (0.05, 0.42, 0.44, 0.42), (0.25, 0.52, 0.58, 0.50), (0.80, 0.58, 0.72, 0.56), (1.80, 0.60, 0.80, 0.58),
         (2.80, 0.60, 0.82, 0.58)]
    s += [(y - y0, t, b, w) for (y, t, b, w) in rear]
    return {'sections': [(y0 + dy, zc + t, zc - b, w, 0.45, 2.1) for (dy, t, b, w) in s], 'x': x, 'spinner': True,
            'chart': 'boom' + ('L' if x > 0 else 'R') + ('I' if abs(x) < 5 else 'O'), 'n': 70}

FIN = {'le': [(0.55, 8.05), (1.2, 7.88), (1.8, 7.95), (2.30, 8.22), (2.62, 8.65)],
       'te': [(0.55, 10.25), (1.2, 10.42), (1.8, 10.34), (2.30, 10.02), (2.62, 9.55)],
       'tc': [(0, 0.10), (2.62, 0.09)], 'h0': 0.55, 'h1': 2.62, 'tip_r': 0.70,
       'rudder': {'y': 9.55, 'h': (0.62, 2.40)},
       'below': {'le': [(-1.15, 8.62), (-0.80, 8.18), (-0.30, 7.98), (0.55, 8.05)], 'te': [(-1.15, 9.45), (-0.80, 10.00), (-0.30, 10.25), (0.55, 10.25)], 'h0': -1.15, 'h1': 0.55}}
SPEC = {
    'prefix': 'Lanc', 'ppu': 100,
    'bodies': [
        {'sections': [   # y, top, bottom, half width, centre fraction, squareness
            (-10.250, 0.250, -0.400, 0.100, 0.50, 2.0), (-10.150, 0.500, -0.750, 0.500, 0.50, 2.1), (-9.850, 0.700, -1.000, 0.750, 0.48, 2.2),
            (-9.300, 0.850, -1.180, 0.900, 0.46, 2.4), (-8.500, 0.980, -1.300, 0.980, 0.45, 2.5), (-7.500, 1.080, -1.360, 1.020, 0.45, 2.6),
            (-6.000, 1.150, -1.400, 1.020, 0.45, 2.6), (-3.000, 1.180, -1.420, 1.020, 0.45, 2.6), (0.000, 1.150, -1.400, 1.000, 0.45, 2.6),
            (3.000, 1.080, -1.320, 0.940, 0.45, 2.6), (6.000, 0.950, -1.100, 0.820, 0.46, 2.5), (8.000, 0.850, -0.850, 0.700, 0.48, 2.4),
            (9.500, 0.780, -0.600, 0.580, 0.50, 2.3), (10.300, 0.720, -0.400, 0.450, 0.50, 2.2), (10.650, 0.620, -0.200, 0.200, 0.50, 2.0),
            (10.750, 0.500, -0.050, 0.040, 0.50, 2.0)],
         'nose_chart': 'sw_paint'},
        nacelle(XO, YO, ZO, [(-2.4, 0.46, 0.62, 0.46), (-0.8, 0.30, 0.42, 0.32), (0.4, 0.12, 0.18, 0.14), (0.9, 0.02, 0.04, 0.03)]),
        nacelle(-XO, YO, ZO, [(-2.4, 0.46, 0.62, 0.46), (-0.8, 0.30, 0.42, 0.32), (0.4, 0.12, 0.18, 0.14), (0.9, 0.02, 0.04, 0.03)]),
        nacelle(XI, YI, ZI, [(-2.6, 0.50, 0.76, 0.50), (-0.4, 0.38, 0.62, 0.40), (1.6, 0.18, 0.30, 0.20), (2.3, 0.02, 0.05, 0.03)]),
        nacelle(-XI, YI, ZI, [(-2.6, 0.50, 0.76, 0.50), (-0.4, 0.38, 0.62, 0.40), (1.6, 0.18, 0.30, 0.20), (2.3, 0.02, 0.05, 0.03)]),
    ],
    'wing': {'le': [(0, -4.20), (4.5, -4.15), (8.0, -3.85), (12.0, -3.35), (14.6, -3.00), (15.3, -2.75), (15.55, -2.45)],
             'te': [(0, 1.10), (4.5, 1.10), (8.0, 0.70), (12.0, 0.00), (14.6, -0.55), (15.3, -0.80), (15.55, -1.15)],
             'mid': [(0, -0.55), (4.5, -0.50), (15.55, 0.55)],
             'tc': [(0, 0.20), (4.5, 0.18), (15.55, 0.11)], 'camber': 0.012,
             'tip': 15.55, 'tip_r': 0.90, 'aileron': {'s': (10.0, 14.6), 'f': 0.74}},
    'tail': {'le': [(0, 8.00), (3.0, 8.05), (4.5, 8.15), (5.05, 8.30)],
             'te': [(0, 9.95), (3.0, 9.85), (4.5, 9.75), (5.05, 9.62)],
             'mid': [(0, 0.55), (5.05, 0.55)], 'tc': [(0, 0.10), (5.05, 0.09)],
             'tip': 5.05, 'tip_r': 0.12, 'elevator': {'s': (0.50, 4.50), 'y': 9.45}},
    'fins': [dict(FIN, x=4.95, suffix='L'), dict(FIN, x=-4.95, suffix='R')],
    'props': [{'name': 'Lanc_Prop0', 'body': 1, 'blades': 3, 'radius': 1.95, 'pitch': 3.4, 'chord': 0.30,
               'spinner_len': 0.70, 'blade_y': 0.22, 'shape': 0.50},
              {'name': 'Lanc_Prop1', 'body': 2, 'blades': 3, 'radius': 1.95, 'pitch': 3.4, 'chord': 0.30,
               'spinner_len': 0.70, 'blade_y': 0.22, 'shape': 0.50, 'phase': 25},
              {'name': 'Lanc_Prop2', 'body': 3, 'blades': 3, 'radius': 1.95, 'pitch': 3.4, 'chord': 0.30,
               'spinner_len': 0.70, 'blade_y': 0.22, 'shape': 0.50, 'phase': 50},
              {'name': 'Lanc_Prop3', 'body': 4, 'blades': 3, 'radius': 1.95, 'pitch': 3.4, 'chord': 0.30,
               'spinner_len': 0.70, 'blade_y': 0.22, 'shape': 0.50, 'phase': 75}],
}

def extras(C):
    loft, tube, BODY, np, math = C['loft'], C['tube'], C['BODY'], C['np'], C['math']
    b = C['bodies'][0]
    # the big canopy over the flight deck, the nose turret, the bomb aimer's blister, the mid-upper and tail turrets
    loft(BODY, 'hood', [(-7.40, 0.40, 1.12, 1.00), (-7.10, 0.70, 1.70, 1.00), (-6.60, 0.80, 1.92, 1.00), (-5.60, 0.80, 1.95, 1.00), (-4.90, 0.70, 1.80, 1.00), (-4.40, 0.40, 1.30, 1.05)], cap_front=True)
    loft(BODY, 'noseT', [(-10.40, 0.20, 0.55, 0.05), (-10.55, 0.36, 0.70, -0.10)][::-1] + [(-10.10, 0.40, 0.75, -0.15), (-9.80, 0.38, 0.72, -0.10)], cap_front=True)
    loft(BODY, 'blister', [(-10.20, 0.15, -0.55, -0.70), (-10.05, 0.40, -0.55, -1.05), (-9.50, 0.45, -0.60, -1.20), (-8.90, 0.40, -0.70, -1.25), (-8.50, 0.20, -0.85, -1.20)], cap_front=True)
    loft(BODY, 'midT', [(2.70, 0.15, 1.08, 0.98), (2.80, 0.45, 1.18, 0.98), (3.10, 0.55, 1.52, 0.98), (3.50, 0.55, 1.56, 0.98), (3.80, 0.45, 1.38, 0.98), (3.90, 0.15, 1.12, 1.00)], cap_front=True)
    loft(BODY, 'tailT', [(10.40, 0.30, 0.85, -0.10), (10.60, 0.48, 0.98, -0.22), (11.10, 0.48, 0.98, -0.22), (11.45, 0.36, 0.86, -0.08), (11.60, 0.12, 0.62, 0.10)], cap_front=True)
    # the guns: the nose pair, the mid-upper pair, the tail's four
    for sx in (-1, 1):
        tube((sx * 0.14, -10.30, 0.35), (sx * 0.14, -11.05, 0.36), 0.030, 0.024, 'sw_steel', nseg=8)
        tube((sx * 0.12, 3.10, 1.40), (sx * 0.12, 2.20, 1.48), 0.030, 0.024, 'sw_steel', nseg=8)
        for z in (0.30, 0.55):
            tube((sx * 0.16, 11.40, z), (sx * 0.16, 12.15, z), 0.028, 0.022, 'sw_steel', nseg=8)
    # each Merlin's radiator under its spinner, and its flame-damped exhausts along its sides
    for (x, y0, zc) in ((XO, YO, ZO), (-XO, YO, ZO), (XI, YI, ZI), (-XI, YI, ZI)):
        loft(BODY, 'rad' + ('L' if x > 0 else 'R') + ('I' if abs(x) < 5 else 'O'),
             [(y0 + 0.35, 0.30, zc - 0.45, zc - 0.75), (y0 + 0.50, 0.38, zc - 0.45, zc - 1.05), (y0 + 1.20, 0.40, zc - 0.50, zc - 1.10), (y0 + 2.00, 0.30, zc - 0.60, zc - 0.95)],
             mouth=0.06, x=x)
        for sgn in (-1, 1):
            tube((x + sgn * 0.55, y0 + 0.60, zc + 0.20), (x + sgn * 0.60, y0 + 2.10, zc + 0.18), 0.07, 0.065, 'sw_steel', nseg=10, squash=0.6)
    tube((0, -4.20, b.top(0, -4.20) - 0.04), (0, -3.90, b.top(0, -4.20) + 0.60), 0.040, 0.016, 'sw_paint', nseg=8, squash=0.45)
