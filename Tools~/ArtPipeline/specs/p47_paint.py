# The P-47D's four paint jobs for plane_paint.py: Olive Drab over Neutral Gray with the ETO's white cowl front and
# white bands across the tail; natural metal with a red cowl front and an olive anti-glare panel; Olive Drab with black
# and white invasion stripes round the belly and the wings; and the Pacific's natural metal with a black tail and a
# white cowl. The star and bars on both sides of the fuselage, the upper left wing and the lower right wing; the
# squadron's codes either side of the fuselage star, the serial on the fin.
PREFIX = 'P47'
OD, NG, METALC = C3(84, 80, 58), C3(132, 134, 132), C3(176, 180, 184)
IBLUE, WHITE, BLACK, RED, YEL = C3(36, 46, 96), C3(236, 236, 232), C3(26, 26, 28), C3(176, 36, 34), C3(222, 182, 40)
SCHEMES = {
    'olive':    dict(top=OD, under=NG, metal=False, nose=WHITE, codes=('HV', 'Z'), code_col=WHITE, serial='226418', ser_col=YEL, tail_bands=True),
    'silver':   dict(top=METALC, under=METALC, metal=True, nose=RED, codes=('LM', 'Q'), code_col=BLACK, serial='428473', ser_col=BLACK),
    'invasion': dict(top=OD, under=NG, metal=False, nose=YEL, codes=('2Z', 'J'), code_col=WHITE, serial='276141', ser_col=YEL, stripes=True),
    'pacific':  dict(top=METALC, under=METALC, metal=True, nose=WHITE, codes=('', '41'), code_col=BLACK, serial='227903', ser_col=WHITE, black_tail=True),
}
def dem(y): return np.interp(y, [-5.9, -4.0, -1.0, 2.0, 4.6], [-0.40, -0.45, -0.45, -0.30, -0.10]).astype(np.float32)
COWL = FUS & (Y < -4.40)

def paint(L):
    TOP, UND = L['top'], L['under']
    img[:] = UND
    upper = np.clip(UPPER_W + FUS * aa(dem(Y) - Z, 0.03) + (FIN | RUD), 0, 1)
    lay(upper, TOP)
    lay(EXTRA * 1.0, UND)
    if L['metal']:
        METAL[:] = COV0 * 0.75; GLOSS[:] = COV0 * 0.62
        rng_ = noise2(5, X, Y, 0.30, 1.0, lo=(-9, -8), hi=(9, 8))
        lay(COV0 * (rng_ > 0.4) * 0.25, C3(196, 200, 204)); lay(COV0 * (rng_ < -0.6) * 0.25, C3(150, 154, 160))
        lay(FUS * (Y > -4.40) * (Y < -1.80) * (Z > 0.25) * aa(np.abs(X) - 0.30, 0.01), OD)
    lay(COWL * band(Y, -6.00, -5.45), L['nose'])
    face = FUS * (Y < -5.83) * (NY < -0.5)
    r = np.hypot(X, Z + 0.40); ang = np.arctan2(X, Z + 0.40)
    lay(face * 1.0, C3(34, 34, 36)); lay(face * band(r, 0.30, 0.58) * (np.cos(ang * 18) > 0.2), C3(84, 84, 88))
    if L.get('tail_bands'):
        for (a_, b_) in ((0.55, 0.85), (1.15, 1.45)):
            lay((FIN | RUD) * band(Z, a_, b_), WHITE)
        lay(TAIL * band(Y, 3.75, 4.05), WHITE)
    if L.get('black_tail'): lay((FIN | RUD | TAIL) * 1.0, BLACK)
    if L.get('stripes'):
        k = np.floor((Y - 1.00) / 0.28); fs = FUS * band(Y, 1.00, 1.00 + 5 * 0.28) * aa(Z + 0.05, 0.02)
        lay(fs * (k % 2 == 0), WHITE); lay(fs * (k % 2 == 1), BLACK)
        s = np.abs(X); k = np.floor((s - 2.30) / 0.32); ws = WING * band(s, 2.30, 2.30 + 5 * 0.32)
        lay(ws * (k % 2 == 0), WHITE); lay(ws * (k % 2 == 1), BLACK)
    lay(SPIN * 1.0, C3(60, 60, 64))
    soot = FUS * sstep(Y, -0.4, 0.2) * sstep(-Y, -1.8, 0.0) * np.exp(-((Z + 1.05) / 0.16) ** 2) * (np.abs(NX) > 0.3)
    lay(soot * 0.5, C3(46, 44, 42))
    lay(WING * (AX < 1.2) * (NZ > 0.4) * sstep(noise2(9, X, Y, 0.03, 1.2), 0.5, 1.3) * 0.25, C3(120, 118, 110))
    # panel lines
    add_lines(FUS, Y, [-5.75, -5.10, -4.40, -3.70, -3.00, -2.30, -1.80, 0.60, 1.20, 1.80, 2.40, 3.00, 3.60, 4.10], Vc)
    zc_ = np.interp(Y, [-5.9, -2.0, 0.0, 2.0, 4.6], [-0.40, -0.45, -0.40, -0.25, -0.05])
    ANG = np.degrees(np.arctan2(np.abs(X), Z - zc_))
    add_lines(FUS & (Y > -4.40), ANG * 0.0115, [50 * 0.0115, 122 * 0.0115], Y)
    add_lines(COWL, ANG * 0.0115, [45 * 0.0115, 100 * 0.0115], Y, rivets=False)
    add_lines(WING, AX, [1.00, 2.00, 3.00, 3.95, 4.95], Y)
    add_lines(WING, WC, [0.22, 0.62], AX, scale=1.8)
    add_lines(WING & (AX > 0.9) & (AX < 3.9), WC, [0.78], AX, scale=1.8, rivets=False)
    add_lines(TAIL, AX, [0.60, 1.40], Y); add_lines(TAIL, TC, [0.30], AX)
    add_lines(FIN | RUD, Z, [0.45, 1.00], Y)
    # markings
    ins = star(0.32, WHITE, disc=IBLUE, bars=(0.32, 0.16), outline=(IBLUE, 0.03))
    both_sides(FUS, ins, 1.40, -0.32)
    on_wings(star(0.58, WHITE, disc=IBLUE, bars=(0.58, 0.29), outline=(IBLUE, 0.05)), 4.70, upper=1, lower=-1)
    if L['codes'][0]: both_sides(FUS, text(L['codes'][0], 0.42, L['code_col']), 0.40, -0.30)
    both_sides(FUS, text(L['codes'][1], 0.42, L['code_col']), 2.55, -0.26)
    both_sides(FIN | RUD, text(L['serial'], 0.16, L['ser_col']), 4.05, 0.95 if not L.get('tail_bands') else 1.02)
    GLOSS[:] = np.maximum(GLOSS, SPIN * 0.5)
    return {'sw_paint': TOP, 'sw_under': UND, 'sw_ink': C3(30, 32, 34), 'sw_frame': TOP, 'sw_steel': C3(70, 66, 64),
            'sw_glass': (200, 220, 230), 'sw_glassframe': TOP, 'sw_prop': BLACK}
