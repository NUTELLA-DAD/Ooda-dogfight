# The He 111 H's four paint jobs for plane_paint.py: the bomber's RLM 70 and 71 greens in splinter over 65 light
# blue; a night bomber with the undersides and the sides in RLM 22 black; the Mediterranean's 79 sand over 78 blue;
# and a winter whitewash worn through. Black and white crosses on the fuselage sides and both wings, the unit's code
# either side of the fuselage cross, the glazed nose and the gunners' windows painted on.
PREFIX = 'He111'
G70, G71, B65 = C3(54, 62, 44), C3(84, 92, 64), C3(150, 176, 196)
SAND, B78, NIGHT = C3(176, 146, 96), C3(108, 150, 186), C3(30, 30, 34)
WHITE, BLACK, YEL = C3(236, 236, 232), C3(24, 24, 26), C3(222, 182, 40)
GLASS, GLASS_HI = C3(46, 60, 74), C3(120, 146, 166)
SCHEMES = {
    'splinter': dict(t1=G70, t2=G71, under=B65, codes=('1H', 'AK')),
    'night':    dict(t1=G70, t2=G71, under=NIGHT, codes=('5J', 'DM'), night=True),
    'desert':   dict(t1=SAND, t2=SAND, under=B78, codes=('A1', 'BH'), band=WHITE),
    'winter':   dict(t1=G70, t2=G71, under=B65, codes=('G1', 'FR'), wash=True, band=YEL),
}
NAC = BOOM; SX = np.abs(X)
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
def glass(mask, frames_y=(), frames_z=(), frames_x=()):
    m = np.clip(mask, 0, 1)
    lay(m, GLASS); lay(m * np.clip(NZ, 0, 1) * 0.20, GLASS_HI)
    for y_ in frames_y: lay(m * band(Y, y_ - 0.025, y_ + 0.025), C3(70, 72, 74))
    for z_ in frames_z: lay(m * band(Z, z_ - 0.025, z_ + 0.025), C3(70, 72, 74))
    for x_ in frames_x: lay(m * band(np.abs(X), x_ - 0.025, x_ + 0.025), C3(70, 72, 74))

def paint(L):
    UND = L['under']
    img[:] = UND
    upper = np.clip(UPPER_W + FUS * aa(-0.10 - Z, 0.05) + NAC * aa(-0.20 - Z, 0.05) + (FIN | RUD), 0, 1)
    if L.get('night'): upper = np.clip(UPPER_W + FUS * aa(0.55 - Z, 0.05) + NAC * aa(0.15 - Z, 0.05), 0, 1)
    spl = splinter(SX, Y, [(1, 0.9, 1.0), (1, 0.9, -2.5), (1, 0.9, -6.0), (1, 0.9, -9.5), (1, -0.9, -7.0)])
    lay(upper * (1 - spl), L['t1']); lay(upper * spl, L['t2'])
    if L.get('wash'):
        wn = noise3(77, cell=0.08, sigma=1.6, lo=(-12, -9, -2.5), hi=(12, 10, 3.0)) + 0.5 * noise3(78, cell=0.08, sigma=0.7, lo=(-12, -9, -2.5), hi=(12, 10, 3.0))
        lay(upper * np.clip(sstep(wn, -0.9, -0.2), 0, 1) * 0.92, C3(228, 230, 228))
    lay(famp('gondola') * 1.0, UND)
    if L.get('band') is not None: lay(FUS * band(Y, 5.30, 5.85), L['band'])
    lay(SPIN * 1.0, L['band'] if L.get('band') is not None else L['t1'])
    lay(NAC * (Y < -4.75) * (Y > -4.90), C3(64, 64, 66))                       # the radiator's ring
    soot = (NAC | WING) * np.exp(-(((SX - 3.05) / 0.55) ** 2)) * sstep(Y, -4.0, -3.4) * sstep(-Y, -1.0, 1.5) * (Z > -0.3)
    lay(soot * 0.40, C3(56, 52, 46))
    # the glazing: the whole nose, the dorsal gunner's hood, the gondola's windows, the beam windows
    nose = FUS * (Y < -5.40)
    glass(nose * (Z > -0.35) * aa(-6.0 - Y + 0.4 * np.maximum(Z, 0), 0.02) + FUS * (Y < -7.2), frames_y=(-7.55, -7.00, -6.40, -5.90), frames_z=(0.0, 0.40, 0.72), frames_x=(0.35,))
    glass(FUS * band(Y, 1.10, 2.10) * (Z > 0.72) * aa(np.abs(X) - 0.35, 0.02), frames_y=(1.60,))
    glass(famp('gondola') * band(Y, -2.35, -1.20) * band(Z, -1.45, -1.05), frames_y=(-1.80,))
    glass(FUS * band(Y, 2.90, 3.50) * band(Z, -0.05, 0.30) * (np.abs(X) > 0.4))
    # panel lines
    add_lines(FUS, Y, [-5.40, -3.80, -2.20, -0.60, 1.00, 2.60, 4.20, 5.80, 7.20], Vc)
    add_lines(FUS & (Y > -5.4) & (Y < 7.2), Z, [0.50, -0.60], Y)
    add_lines(NAC, Y, [-4.40, -3.60, -2.60, -1.40, 0.0], Vc)
    add_lines(WING, SX, [1.20, 2.40, 4.40, 6.80, 8.60, 10.40], Y)
    add_lines(WING, WC, [0.22, 0.62], SX, scale=1.6)
    add_lines(WING & (SX < 6.7), WC, [0.76], SX, scale=1.6, rivets=False)
    add_lines(TAIL, SX, [1.4, 2.8], Y); add_lines(TAIL, TC, [0.30], SX)
    add_lines(FIN | RUD, Z, [1.00, 1.80], Y)
    # markings
    both_sides(FUS, cross(0.48), 3.75, -0.05)
    both_sides(FUS, text(L['codes'][0], 0.52, BLACK if not L.get('night') else C3(150, 150, 150)), 2.35, -0.05)
    both_sides(FUS, text(L['codes'][1], 0.52, BLACK if not L.get('night') else C3(150, 150, 150)), 5.35 if L.get('band') is None else 6.55, -0.05)
    on_wings(cross(0.80), 8.0, upper=True, lower=True)
    GLOSS[:] = SPIN * 0.5
    return {'sw_paint': L['t1'], 'sw_under': UND, 'sw_ink': C3(30, 32, 34), 'sw_steel': C3(70, 66, 64), 'sw_prop': C3(52, 58, 48)}
