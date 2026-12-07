# The Fw 190 A-8's four paint jobs for plane_paint.py: the day fighter's RLM 74/75 splinter over 76 with mottled
# sides and a yellow panel under the cowl; a Defence of the Reich machine with a red band round the rear fuselage and
# a black and white spiral on the spinner; a winter whitewash worn through to the grey; and the Mediterranean's sand
# and green over light blue. Black and white crosses on the fuselage sides and both wings, the aircraft's number ahead
# of the cross (no tail emblem).
PREFIX = 'Fw190'
G74, G75, B76 = C3(78, 86, 82), C3(112, 112, 118), C3(178, 192, 204)
SAND, OLIVEG, LBLUE = C3(176, 146, 96), C3(100, 104, 70), C3(150, 176, 198)
WHITE, BLACK, RED, YEL = C3(236, 236, 232), C3(24, 24, 26), C3(180, 36, 34), C3(228, 182, 38)
SCHEMES = {
    'grey':    dict(t1=G74, t2=G75, under=B76, mott=G75, num='9', num_col=WHITE, spin=BLACK, cowl=YEL),
    'defence': dict(t1=G74, t2=G75, under=B76, mott=G74, num='4', num_col=BLACK, spin=BLACK, cowl=YEL, band=RED, spiral=True),
    'winter':  dict(t1=G74, t2=G75, under=B76, mott=G75, num='7', num_col=BLACK, spin=WHITE, cowl=YEL, wash=True),
    'desert':  dict(t1=SAND, t2=OLIVEG, under=LBLUE, mott=OLIVEG, num='2', num_col=WHITE, spin=OLIVEG, cowl=WHITE, band=WHITE),
}
def dem(y): return np.interp(y, [-4.6, -3.2, -1.8, 0.6, 2.0, 3.96], [0.05, 0.10, 0.20, 0.10, -0.08, -0.12]).astype(np.float32)
COWL = FUS & (Y < -3.20)
def splinter(a_, b_, lines):
    k = np.zeros(a_.shape, np.int32)
    for (p, q, c) in lines: k += (p * a_ + q * b_ + c > 0).astype(np.int32)
    return k % 2
def cross(R):
    """The Balkenkreuz: a black cross on a white edge, edged in black."""
    def fn(d, W, H, res):
        cx, cy = W / 2, H / 2; r = R * res; a = r * 0.25; b = r * 0.12; o = r * 0.035
        def plus(arm, half, col):
            d.rectangle((cx - arm, cy - half, cx + arm, cy + half), fill=col); d.rectangle((cx - half, cy - arm, cx + half, cy + arm), fill=col)
        plus(r + o, a + b + o, rgba(BLACK)); plus(r, a + b, rgba(WHITE)); plus(r, a, rgba(BLACK))
    return decal(fn, 2.1 * R, 2.1 * R)

def paint(L):
    UND = L['under']
    img[:] = UND
    upper = np.clip(UPPER_W + FUS * aa(dem(Y) - Z, 0.05), 0, 1)
    spl = splinter(AX, Y, [(1, 0.85, -0.4), (1, 0.85, -1.8), (1, 0.85, -3.1), (1, -0.9, -3.0)])
    lay(upper * (1 - spl), L['t1']); lay(upper * spl, L['t2'])
    lay((FIN | RUD) * 1.0, UND)
    # the mottle: soft blots on the fuselage sides and the fin, thinning out downward
    nm = noise3(190, cell=0.035, sigma=2.0) + 0.3 * noise3(19, cell=0.035, sigma=0.9)
    side = (FUS | FIN | RUD) * sstep(Z - dem(Y) + 0.9, 0.0, 0.9)
    lay(side * sstep(nm, 0.75, 1.0) * 0.75, L['mott'])
    lay(EXTRA * 1.0, L['t1'])
    lay(COWL * band(Y, -4.70, -4.40), C3(56, 60, 58))
    lay(COWL * aa(Z + 0.45, 0.02) * (Y > -4.30), L['cowl'])
    face = FUS * (Y < -4.52) * (NY < -0.5)
    r = np.hypot(X, Z + 0.30); ang = np.arctan2(X, Z + 0.30)
    lay(face * 1.0, C3(34, 34, 36)); lay(face * band(r, 0.48, 0.60) * (np.cos(ang * 12) > 0.1), C3(86, 86, 90))
    if L.get('band') is not None: lay(FUS * band(Y, 2.30, 2.80), L['band'])
    if L.get('wash'):
        wn = noise3(77, cell=0.04, sigma=1.6) + 0.5 * noise3(78, cell=0.04, sigma=0.7)
        lay((upper + (FIN | RUD)) * np.clip(sstep(wn, -0.9, -0.2), 0, 1) * 0.92, C3(228, 230, 228))
    lay(SPIN * 1.0, L['spin'])
    if L.get('spiral'):
        th = np.arctan2(X, Z + 0.30); u = np.clip((-4.64 - Y) / 0.5, 0, 1)
        lay(SPIN * (np.sin(th + u * 7.0) > 0.0), WHITE)
    soot = FUS * sstep(-Y, -1.0, 3.1) * np.exp(-((Z + 0.62) / (0.10 + 0.06 * np.clip(Y + 3.1, 0, 3))) ** 2) * (Y > -3.25) * (np.abs(NX) > 0.3)
    lay(soot * 0.5, C3(46, 44, 42))
    lay(WING * (AX < 1.2) * (NZ > 0.4) * sstep(noise2(9, X, Y, 0.03, 1.2), 0.5, 1.3) * 0.25, C3(120, 118, 110))
    # panel lines
    add_lines(FUS, Y, [-4.50, -3.90, -3.20, -2.50, -1.80, 0.60, 1.20, 1.80, 2.30, 2.80, 3.30, 3.70], Vc)
    zc_ = np.interp(Y, [-4.6, -2.0, 0.0, 2.0, 3.96], [-0.30, -0.30, -0.28, -0.22, -0.10])
    ANG = np.degrees(np.arctan2(np.abs(X), Z - zc_))
    add_lines(FUS & (Y > -3.20), ANG * 0.0115, [50 * 0.0115, 118 * 0.0115], Y)
    add_lines(COWL, ANG * 0.0115, [35 * 0.0115, 80 * 0.0115, 130 * 0.0115], Y, rivets=False)
    add_lines(WING, AX, [1.05, 2.10, 3.05, 4.10, 4.95], Y)
    add_lines(WING, WC, [0.22, 0.64], AX, scale=1.8)
    add_lines(WING & (AX > 0.9) & (AX < 3.0), WC, [0.76], AX, scale=1.8, rivets=False)
    add_lines(TAIL, AX, [0.55, 1.20], Y); add_lines(TAIL, TC, [0.30], AX)
    add_lines(FIN | RUD, Z, [0.40, 0.85], Y)
    # markings
    both_sides(FUS, cross(0.30), 1.75, -0.22)
    both_sides(FUS, text(L['num'], 0.42, L['num_col'], outline=BLACK if L['num_col'] is WHITE else WHITE, ow=0.05), 0.95, -0.20)
    on_wings(cross(0.44), 3.95, upper=True, lower=True)
    GLOSS[:] = SPIN * 0.5
    return {'sw_paint': L['t1'], 'sw_under': UND, 'sw_ink': C3(30, 32, 34), 'sw_frame': L['t1'], 'sw_steel': C3(70, 66, 64),
            'sw_glass': (200, 220, 230), 'sw_glassframe': L['t1'], 'sw_prop': C3(52, 58, 48)}
