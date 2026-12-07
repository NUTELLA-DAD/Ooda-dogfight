# The F4U Corsair's four paint jobs for plane_paint.py: the Navy's tri-colour (Sea Blue on top, Intermediate Blue on
# the sides, white beneath); the late war's glossy Sea Blue all over; a Marine squadron's tri-colour with a white
# cowl ring and a big number; and the Fleet Air Arm's Dark Slate Grey and Extra Dark Sea Grey over Sky with roundels.
# The star and bars on both sides of the fuselage, on the upper left wing and the lower right wing.
PREFIX = 'F4U'
SEABLUE, INTBLUE, NWHITE, GLOSSB = C3(52, 66, 92), C3(98, 118, 142), C3(226, 228, 224), C3(34, 46, 76)
SLATE, XDSG, SKY = C3(70, 80, 70), C3(66, 72, 80), C3(196, 204, 170)
IBLUE, WHITE, BLACK, YEL = C3(36, 46, 96), C3(236, 236, 232), C3(26, 26, 28), C3(222, 182, 40)
RBLUE, RRED, RWHITE = C3(38, 50, 98), C3(150, 38, 40), C3(232, 232, 226)
SCHEMES = {
    'navy':   dict(top=SEABLUE, side=INTBLUE, under=NWHITE, num='17', num_col=WHITE, star=True),
    'gloss':  dict(top=GLOSSB, side=GLOSSB, under=GLOSSB, num='167', num_col=WHITE, star=True, gloss=True),
    'marine': dict(top=SEABLUE, side=INTBLUE, under=NWHITE, num='86', num_col=WHITE, star=True, ring=WHITE),
    'fleet':  dict(top=SLATE, side=XDSG, under=SKY, num='7T', num_col=WHITE, star=False, disrupt=True),
}
def dem(y): return np.interp(y, [-6.3, -4.0, -1.0, 2.0, 3.9], [0.05, 0.10, 0.20, 0.06, 0.02]).astype(np.float32)
def dem2(y): return np.interp(y, [-6.3, -4.0, -1.0, 2.0, 3.9], [-0.70, -0.72, -0.70, -0.52, -0.30]).astype(np.float32)
COWL = FUS & (Y < -4.90)

def paint(L):
    TOP, SIDE, UND = L['top'], L['side'], L['under']
    img[:] = UND
    lay(FUS * aa(dem2(Y) - Z, 0.05) + (FIN | RUD), SIDE)
    upper = np.clip(UPPER_W + FUS * aa(dem(Y) - Z, 0.05), 0, 1)
    lay(upper, TOP)
    if L.get('disrupt'):
        n = noise3(1943, cell=0.10, sigma=3.6) + 0.3 * np.sin(X * 1.5); n -= np.median(n[upper > 0.5])
        lay(upper * aa(-n, 0.012), SIDE)
    lay(EXTRA * 1.0, TOP)
    face = FUS * (Y < -6.16) * (NY < -0.5)
    r = np.hypot(X, Z + 0.30); ang = np.arctan2(X, Z + 0.30)
    lay(face * 1.0, C3(34, 34, 36)); lay(face * band(r, 0.30, 0.60) * (np.cos(ang * 18) > 0.2), C3(84, 84, 88))
    if L.get('ring') is not None: lay(COWL * band(Y, -6.30, -5.95), L['ring'])
    lay(SPIN * 1.0, C3(60, 60, 64))
    soot = FUS * sstep(-Y, 0.0, 4.6) * np.exp(-((Z + 0.75) / (0.10 + 0.06 * np.clip(Y + 4.6, 0, 3))) ** 2) * (Y > -4.80) * (np.abs(NX) > 0.3)
    lay(soot * 0.5, C3(46, 44, 42))
    lay(WING * (AX < 1.2) * (NZ > 0.4) * sstep(noise2(9, X, Y, 0.03, 1.2), 0.5, 1.3) * 0.25, C3(120, 118, 110))
    # panel lines
    add_lines(FUS, Y, [-6.10, -5.50, -4.90, -4.20, -3.40, -2.60, -1.80, 0.60, 1.20, 1.80, 2.40, 3.00, 3.50], Vc)
    zc_ = np.interp(Y, [-6.3, -2.0, 0.0, 2.0, 3.9], [-0.30, -0.31, -0.28, -0.18, -0.06])
    ANG = np.degrees(np.arctan2(np.abs(X), Z - zc_))
    add_lines(FUS & (Y > -4.90), ANG * 0.0115, [48 * 0.0115, 120 * 0.0115], Y)
    add_lines(COWL, ANG * 0.0115, [40 * 0.0115, 95 * 0.0115, 140 * 0.0115], Y, rivets=False)
    add_lines(WING, AX, [0.95, 1.90, 2.90, 4.05, 5.10], Y)
    add_lines(WING, WC, [0.22, 0.64], AX, scale=1.8)
    add_lines(WING & (AX > 0.9) & (AX < 4.0), WC, [0.78], AX, scale=1.8, rivets=False)
    add_lines(WING & (AX > 2.95), WC, [0.30, 0.50], AX, scale=1.8, rivets=False)      # the outer panels' fabric ribs
    add_lines(TAIL, AX, [0.60, 1.40], Y); add_lines(TAIL, TC, [0.30], AX)
    add_lines(FIN | RUD, Z, [0.45, 0.95], Y)
    # markings
    if L['star']:
        ins = star(0.30, WHITE, disc=IBLUE, bars=(0.30, 0.15), outline=(IBLUE, 0.03))
        both_sides(FUS, ins, 1.70, -0.22)
        on_wings(star(0.55, WHITE, disc=IBLUE, bars=(0.55, 0.27), outline=(IBLUE, 0.05)), 4.55, upper=1, lower=-1)
    else:
        both_sides(FUS, roundel(0.36, [(1.0, RWHITE), (0.80, RBLUE), (0.40, RWHITE), (0.30, RRED)]), 1.70, -0.20)
        on_wings(roundel(0.55, [(1.0, RBLUE), (0.40, RRED)]), 4.55, upper=True, lower=True)
        both_sides(FIN, stripes(0.45, 0.50, [RRED, RWHITE, RBLUE]), 3.05, 0.55, nose_first=True)
    both_sides(FUS, text(L['num'], 0.42, L['num_col']), -3.20, -0.25)
    both_sides(FIN | RUD, text(L['num'], 0.22, L['num_col']), 3.45, 0.95)
    GLOSS[:] = SPIN * 0.5 + (COV0 * 0.62 if L.get('gloss') else 0)
    return {'sw_paint': TOP, 'sw_under': UND, 'sw_ink': C3(30, 32, 34), 'sw_frame': TOP, 'sw_steel': C3(70, 66, 64),
            'sw_glass': (200, 220, 230), 'sw_glassframe': TOP, 'sw_prop': BLACK}
