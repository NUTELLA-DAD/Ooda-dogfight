# The P-47D Thunderbolt (the bubbletop) for plane_hull.py, at the real aircraft's proportions (12.4 m span, 11.0 m
# long) round the cartoon fighters' roomy cockpit (the Zero's: its instrument panel at y -1.70, the seat and the eye
# point where they were). The R-2800's oval cowl (deeper than it is wide, the intercooler's intakes under the engine),
# the deep belly that held the turbo-supercharger's ducts, the bubble hood over a cut-down spine, the semi-elliptical
# wing with four .50s in each panel, and the big round fin. Nose is -y, up is +z, the pilot's left is +x.
SPEC = {
    'prefix': 'P47', 'ppu': 260,
    'bodies': [{
        'sections': [   # y, top, bottom, half width, centre fraction, squareness
            (-5.930, -0.050, -0.630, 0.270, 0.50, 2.00), (-5.905, 0.180, -0.960, 0.520, 0.52, 2.00), (-5.855, 0.265, -1.085, 0.600, 0.53, 2.00),
            (-5.760, 0.310, -1.150, 0.640, 0.53, 2.05), (-5.550, 0.330, -1.180, 0.660, 0.53, 2.05), (-5.000, 0.350, -1.205, 0.678, 0.53, 2.10),
            (-4.450, 0.370, -1.245, 0.690, 0.53, 2.15), (-3.800, 0.390, -1.300, 0.700, 0.54, 2.20), (-3.000, 0.410, -1.340, 0.702, 0.55, 2.25),
            (-2.300, 0.422, -1.360, 0.702, 0.55, 2.25), (-1.800, 0.432, -1.360, 0.702, 0.55, 2.25), (-1.300, 0.440, -1.350, 0.702, 0.55, 2.25),
            (-0.800, 0.445, -1.320, 0.696, 0.55, 2.25), (-0.300, 0.450, -1.270, 0.680, 0.55, 2.25), (0.200, 0.450, -1.200, 0.645, 0.55, 2.20),
            (0.700, 0.430, -1.100, 0.590, 0.54, 2.15), (1.300, 0.400, -0.980, 0.520, 0.53, 2.10), (1.900, 0.360, -0.850, 0.450, 0.52, 2.05),
            (2.500, 0.310, -0.720, 0.370, 0.52, 2.00), (3.100, 0.260, -0.580, 0.290, 0.52, 2.00), (3.600, 0.220, -0.460, 0.210, 0.52, 2.00),
            (4.100, 0.180, -0.350, 0.130, 0.52, 2.00), (4.450, 0.150, -0.270, 0.060, 0.52, 2.00), (4.600, 0.130, -0.220, 0.018, 0.52, 2.00)],
        'spinner': True,
    }],
    'cockpit': {'body': 0, 'y0': -1.80, 'y1': 0.55,
                'xs': [(-5.93, 0.24), (-1.80, 0.50), (-1.50, 0.60), (-0.80, 0.64), (0.00, 0.60), (0.40, 0.52), (0.55, 0.46), (1.50, 0.15), (4.60, 0.008)]},
    # the bubbletop: a framed windscreen, then one clear bubble
    'canopy': {'roof': [(-1.80, 0.56), (-1.42, 0.98), (-1.00, 1.13), (-0.40, 1.16), (0.10, 1.09), (0.40, 0.93), (0.55, 0.72)],
               'roof_w': [(-1.80, 0.34), (-1.42, 0.43), (-0.80, 0.50), (0.00, 0.47), (0.55, 0.28)],
               'round': 3, 'bulge': 0.035, 'screen': -1.42, 'bows': [], 'rails': []},
    'wing': {'le': [(0, -3.40), (1.5, -3.36), (3.0, -3.28), (4.2, -3.17), (5.0, -3.04), (5.6, -2.86), (6.0, -2.60), (6.21, -2.25)],
             'te': [(0, -0.60), (1.5, -0.72), (3.0, -0.90), (4.2, -1.10), (5.0, -1.30), (5.6, -1.52), (6.0, -1.78), (6.21, -2.05)],
             'mid': [(0, -0.98), (1.0, -0.92), (3.5, -0.68), (6.21, -0.42)],
             'tc': [(0, 0.16), (2.0, 0.15), (6.21, 0.10)], 'camber': 0.012,
             'tip': 6.21, 'tip_r': 0.60, 'aileron': {'s': (3.95, 5.80), 'f': 0.74, 'f1': 0.70}},
    'tail': {'le': [(0, 3.35), (0.9, 3.42), (1.5, 3.58), (1.85, 3.80), (2.02, 4.05)],
             'te': [(0, 4.55), (0.9, 4.52), (1.5, 4.44), (1.85, 4.32), (2.02, 4.15)],
             'mid': [(0, -0.05), (2.02, -0.04)], 'tc': [(0, 0.10), (2.02, 0.08)],
             'tip': 2.02, 'tip_r': 0.35, 'elevator': {'s': (0.20, 1.85), 'y': 4.10}},
    'fins': [{'le': [(0.10, 3.05), (0.4, 3.40), (0.8, 3.70), (1.15, 3.88), (1.40, 4.00), (1.62, 4.18)],
              'te': [(0.10, 4.68), (0.6, 4.70), (1.0, 4.64), (1.35, 4.52), (1.62, 4.32)],
              'tc': [(0, 0.10), (1.62, 0.08)], 'h0': 0.10, 'h1': 1.62, 'tip_r': 0.38,
              'rudder': {'y': 4.28, 'h': (0.08, 1.52)}}],
    'pit_squeeze': {'y': (-1.86, -1.68), 'z': (-0.35, 0.45)},
    'props': [{'name': 'P47_Propeller', 'body': 0, 'blades': 4, 'radius': 2.00, 'pitch': 3.2, 'chord': 0.40,
               'spinner_len': 0.34, 'blade_y': 0.14, 'shape': 0.50}],
}

def extras(C):
    loft, tube, BODY, np, math = C['loft'], C['tube'], C['BODY'], C['np'], C['math']
    b = C['bodies'][0]
    le, te, mid, tc = C['WING']
    # the intercooler's two intakes under the engine, in the cowl's lower lip
    for sgn in (-1, 1):
        loft(BODY, 'intake' + ('L' if sgn > 0 else 'R'), [(-5.86, 0.17, -0.84, -1.06), (-5.70, 0.20, -0.84, -1.12), (-5.30, 0.19, -0.86, -1.16), (-5.00, 0.12, -0.90, -1.14)],
             mouth=0.05, x=sgn * 0.24)
    # the waste gates' exhausts low on each side of the belly, behind the wing
    for sgn in (-1, 1):
        y = -0.30; z = -1.05; hx = b.half_x(y, z)
        tube((sgn * (hx - 0.05), y, z), (sgn * (hx + 0.06), y + 0.18, z - 0.03), 0.07, 0.065, 'sw_steel', nseg=10, squash=0.7)
    # eight .50s, four in each wing, staggered back along the span
    for sgn in (-1, 1):
        for k, s in enumerate((3.15, 3.38, 3.61, 3.84)):
            tube((sgn * s, le(s) + 0.20, mid(s) - 0.01), (sgn * s, le(s) - 0.28 + 0.05 * k, mid(s) - 0.01), 0.026, 0.022, 'sw_steel', nseg=8)
    # the pitot under the right wing
    s = 5.4; tube((-s, le(s) + 0.30, mid(s) - 0.12), (-s, le(s) - 0.22, mid(s) - 0.12), 0.014, 0.010, 'sw_steel', nseg=6)
