# The Ju 87 D's four paint jobs for plane_paint.py: the RLM 70 and 71 greens in splinter over 65 light blue; the
# Eastern Front's same greens with a yellow band round the rear fuselage and yellow wingtips beneath; the desert's
# 79 sand over 78 blue with a white band; and a winter whitewash. Black and white crosses on the fuselage and both
# wings, the unit's code either side of the fuselage cross, the greenhouse's glazing painted on.
PREFIX = 'Ju87'
G70, G71, B65 = C3(54, 62, 44), C3(84, 92, 64), C3(150, 176, 196)
SAND, B78 = C3(176, 146, 96), C3(108, 150, 186)
WHITE, BLACK, YEL = C3(236, 236, 232), C3(24, 24, 26), C3(222, 182, 40)
GLASS, GLASS_HI = C3(46, 60, 74), C3(120, 146, 166)
SCHEMES = {
    'splinter': dict(t1=G70, t2=G71, under=B65, codes=('S2', 'AC'), spin=G70),
    'east':     dict(t1=G70, t2=G71, under=B65, codes=('T6', 'BH'), spin=YEL, band=YEL, tips=YEL),
    'desert':   dict(t1=SAND, t2=SAND, under=B78, codes=('S7', 'EK'), spin=WHITE, band=WHITE),
    'winter':   dict(t1=G70, t2=G71, under=B65, codes=('J9', 'CL'), spin=YEL, band=YEL, wash=True),
}
SX = np.abs(X)
HOOD = famp('hood'); GEAR = famp('leg') | famp('spat')
def splinter(a_, b_, lines):
    k = np.zeros(a_.shape, np.int32)
    for (p, q, c) in lines: k += (p * a_ + q * b_ + c > 0).astype(np.int32)
    return k % 2
def cross(R):
    def fn(d, W, H, res):
        cx, cy = W / 2, H / 2; r = R * res; a = r * 0.25; b = r * 0.12; o = r * 0.035
        def plus(arm, half, col):
            d.rectangle((cx - arm, cy - half, cx + arm, cy + half), fill=col); d.rectangle((cx - half, cy - arm, cx + half, cy + arm), fill=col)
        plus(r + o, a + b + o, rgba(BLACK)); plus(r, a + b, rgba(WHITE)); plus(r, a, rgba(BLACK))
    return decal(fn, 2.1 * R, 2.1 * R)

def paint(L):
    UND = L['under']
    img[:] = UND
    upper = np.clip(UPPER_W + FUS * aa(-0.15 - Z, 0.04) + (FIN | RUD) + HOOD + famp('oil') + GEAR * (NZ > 0.3), 0, 1)
    spl = splinter(SX, Y, [(1, 0.85, 0.6), (1, 0.85, -1.4), (1, 0.85, -3.4), (1, 0.85, -5.4), (1, -0.9, -4.0)])
    lay(upper * (1 - spl), L['t1']); lay(upper * spl, L['t2'])
    lay(GEAR * (NX * np.sign(X) > 0.2), L['t1'])
    if L.get('wash'):
        wn = noise3(77, cell=0.05, sigma=1.6) + 0.5 * noise3(78, cell=0.05, sigma=0.7)
        lay(upper * np.clip(sstep(wn, -0.9, -0.2), 0, 1) * 0.92, C3(228, 230, 228))
    if L.get('band') is not None: lay(FUS * band(Y, 2.85, 3.35), L['band'])
    if L.get('tips') is not None: lay(WING * (1 - UPPER_W) * aa(5.70 - SX), L['tips'])
    lay(SPIN * 1.0, L['spin'])
    soot = FUS * sstep(-Y, 2.6, 4.6) * np.exp(-((Z - 0.08) / (0.07 + 0.06 * np.clip(Y + 3.7, 0, 2))) ** 2) * (Y > -4.6) * (np.abs(NX) > 0.3)
    lay(soot * 0.55, C3(44, 42, 40))
    # the greenhouse's glazing and frames
    m = HOOD * (Z > 0.74)
    lay(m, GLASS); lay(m * np.clip(NZ, 0, 1) * 0.20, GLASS_HI)
    for y_ in (-2.15, -1.70, -1.25, -0.75, -0.25, 0.25, 0.65): lay(m * band(Y, y_ - 0.025, y_ + 0.025), L['t1'])
    lay(m * band(Z, 1.00, 1.04) * (NZ < 0.8), L['t1'])
    # panel lines
    add_lines(FUS, Y, [-4.95, -4.30, -3.70, -3.00, -2.45, 1.00, 1.80, 2.60, 3.40, 4.20, 4.90], Vc)
    add_lines(FUS & (Y < -2.45), Z, [0.30, -0.30], Y, rivets=False)
    zc_ = np.interp(Y, [-5.4, -2.0, 0.0, 3.0, 5.7], [-0.10, -0.12, -0.10, -0.02, 0.09])
    ANG = np.degrees(np.arctan2(np.abs(X), Z - zc_))
    add_lines(FUS & (Y > -2.45), ANG * 0.0115, [50 * 0.0115, 120 * 0.0115], Y)
    add_lines(WING, SX, [0.90, 2.10, 3.10, 4.30, 5.50], Y)
    add_lines(WING, WC, [0.22, 0.62], SX, scale=1.8)
    add_lines(WING & (SX < 4.25), WC, [0.76], SX, scale=1.8, rivets=False)
    add_lines(TAIL, SX, [0.80, 1.60], Y); add_lines(TAIL, TC, [0.30], SX)
    add_lines(FIN | RUD, Z, [0.90, 1.55], Y)
    # markings
    both_sides(FUS, cross(0.36), 2.15, 0.04)
    both_sides(FUS, text(L['codes'][0], 0.40, BLACK), 1.20, 0.04)
    both_sides(FUS, text(L['codes'][1], 0.40, BLACK), 3.10 if L.get('band') is None else 3.95, 0.02)
    on_wings(cross(0.55), 5.0, upper=True, lower=True)
    GLOSS[:] = SPIN * 0.5
    return {'sw_paint': L['t1'], 'sw_under': UND, 'sw_ink': C3(30, 32, 34), 'sw_steel': C3(70, 66, 64), 'sw_prop': C3(52, 58, 48)}
