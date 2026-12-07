# The F6F Hellcat's four paint jobs for plane_paint.py: the late war's glossy Sea Blue all over with white numbers;
# the Navy's tri-colour (Sea Blue, Intermediate Blue sides, white beneath); the 1942 scheme of Blue Gray over Light
# Gray; and the Fleet Air Arm's Dark Slate Grey and Extra Dark Sea Grey over Sky with roundels. The star and bars on
# both sides of the fuselage, on the upper left wing and the lower right wing.
PREFIX = 'F6F'
SEABLUE, INTBLUE, NWHITE, GLOSSB = C3(52, 66, 92), C3(98, 118, 142), C3(226, 228, 224), C3(34, 46, 76)
BLUEGRAY, LGRAY = C3(96, 110, 124), C3(186, 190, 190)
SLATE, XDSG, SKY = C3(70, 80, 70), C3(66, 72, 80), C3(196, 204, 170)
IBLUE, WHITE, BLACK = C3(36, 46, 96), C3(236, 236, 232), C3(26, 26, 28)
RBLUE, RRED, RWHITE = C3(38, 50, 98), C3(150, 38, 40), C3(232, 232, 226)
SCHEMES = {
    'gloss':    dict(top=GLOSSB, side=GLOSSB, under=GLOSSB, num='30', num_col=WHITE, star=True, gloss=True),
    'tricolor': dict(top=SEABLUE, side=INTBLUE, under=NWHITE, num='9', num_col=WHITE, star=True),
    'bluegray': dict(top=BLUEGRAY, side=BLUEGRAY, under=LGRAY, num='22', num_col=WHITE, star=True),
    'fleet':    dict(top=SLATE, side=XDSG, under=SKY, num='K', num_col=WHITE, star=False, disrupt=True),
}
def dem(y): return np.interp(y, [-5.4, -4.0, -1.0, 1.0, 4.6], [0.05, 0.10, 0.20, 0.25, 0.05]).astype(np.float32)
def dem2(y): return np.interp(y, [-5.4, -4.0, -1.0, 2.0, 4.6], [-0.75, -0.78, -0.78, -0.58, -0.25]).astype(np.float32)
COWL = FUS & (Y < -4.15)

def paint(L):
    TOP, SIDE, UND = L['top'], L['side'], L['under']
    img[:] = UND
    lay(FUS * aa(dem2(Y) - Z, 0.05) + (FIN | RUD), SIDE)
    upper = np.clip(UPPER_W + FUS * aa(dem(Y) - Z, 0.05), 0, 1)
    lay(upper, TOP)
    if L.get('disrupt'):
        n = noise3(1944, cell=0.10, sigma=3.6) + 0.3 * np.sin(X * 1.5); n -= np.median(n[upper > 0.5])
        lay(upper * aa(-n, 0.012), SIDE)
    lay(EXTRA * 1.0, SIDE)
    face = FUS * (Y < -5.26) * (NY < -0.5)
    r = np.hypot(X, Z + 0.40); ang = np.arctan2(X, Z + 0.40)
    lay(face * 1.0, C3(34, 34, 36)); lay(face * band(r, 0.30, 0.58) * (np.cos(ang * 18) > 0.2), C3(84, 84, 88))
    lay(SPIN * 1.0, C3(60, 60, 64))
    soot = FUS * sstep(-Y, 0.0, 3.9) * np.exp(-((Z + 0.82) / (0.10 + 0.06 * np.clip(Y + 3.9, 0, 3))) ** 2) * (Y > -4.10) * (np.abs(NX) > 0.3)
    lay(soot * 0.5, C3(46, 44, 42))
    lay(WING * (AX < 1.2) * (NZ > 0.4) * sstep(noise2(9, X, Y, 0.03, 1.2), 0.5, 1.3) * 0.25, C3(120, 118, 110))
    # panel lines
    add_lines(FUS, Y, [-5.20, -4.70, -4.15, -3.40, -2.60, -1.80, 0.60, 1.20, 1.80, 2.40, 3.00, 3.60, 4.10], Vc)
    zc_ = np.interp(Y, [-5.4, -2.0, 0.0, 2.0, 4.6], [-0.40, -0.45, -0.38, -0.18, -0.01])
    ANG = np.degrees(np.arctan2(np.abs(X), Z - zc_))
    add_lines(FUS & (Y > -4.15), ANG * 0.0115, [52 * 0.0115, 122 * 0.0115], Y)
    add_lines(COWL, ANG * 0.0115, [45 * 0.0115, 100 * 0.0115], Y, rivets=False)
    add_lines(WING, AX, [1.05, 2.10, 3.10, 4.30, 5.30], Y)
    add_lines(WING, WC, [0.22, 0.64], AX, scale=1.8)
    add_lines(WING & (AX > 0.9) & (AX < 4.25), WC, [0.78], AX, scale=1.8, rivets=False)
    add_lines(TAIL, AX, [0.70, 1.50], Y); add_lines(TAIL, TC, [0.30], AX)
    add_lines(FIN | RUD, Z, [0.50, 1.05], Y)
    # markings
    if L['star']:
        ins = star(0.32, WHITE, disc=IBLUE, bars=(0.32, 0.16), outline=(IBLUE, 0.03))
        both_sides(FUS, ins, 1.95, -0.20)
        on_wings(star(0.58, WHITE, disc=IBLUE, bars=(0.58, 0.29), outline=(IBLUE, 0.05)), 4.90, upper=1, lower=-1)
    else:
        both_sides(FUS, roundel(0.38, [(1.0, RWHITE), (0.80, RBLUE), (0.40, RWHITE), (0.30, RRED)]), 1.95, -0.18)
        on_wings(roundel(0.58, [(1.0, RBLUE), (0.40, RRED)]), 4.90, upper=True, lower=True)
        both_sides(FIN, stripes(0.45, 0.50, [RRED, RWHITE, RBLUE]), 3.55, 0.62, nose_first=True)
    both_sides(FUS, text(L['num'], 0.46, L['num_col']), -2.80, -0.35)
    both_sides(FIN | RUD, text(L['num'], 0.26, L['num_col']), 4.15, 1.05)
    GLOSS[:] = SPIN * 0.5 + (COV0 * 0.62 if L.get('gloss') else 0)
    return {'sw_paint': TOP, 'sw_under': UND, 'sw_ink': C3(30, 32, 34), 'sw_frame': TOP, 'sw_steel': C3(70, 66, 64),
            'sw_glass': (200, 220, 230), 'sw_glassframe': TOP, 'sw_prop': BLACK}
