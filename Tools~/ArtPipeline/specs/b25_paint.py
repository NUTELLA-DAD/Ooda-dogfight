# The B-25J Mitchell's four paint jobs for plane_paint.py: Olive Drab over Neutral Gray; natural metal with an olive
# anti-glare panel; the Pacific's Olive Drab with a shark's mouth on the nose; and the RAF's Dark Green and Dark Earth
# over black with roundels. The glazing (the bombardier's nose, the flight deck, the turret's dome, the waist and the
# tail gunner's) is painted on, as the bomber flies with no crew in the game.
PREFIX = 'B25'
OD, NG, METALC = C3(86, 82, 58), C3(134, 136, 134), C3(178, 182, 186)
DKGREEN, EARTH = C3(62, 72, 46), C3(112, 88, 60)
WHITE, BLACK, RED, YEL, IBLUE = C3(236, 236, 232), C3(24, 24, 26), C3(176, 34, 36), C3(226, 180, 40), C3(36, 46, 96)
RBLUE, RRED, RYEL, RWHITE = C3(38, 50, 98), C3(150, 38, 40), C3(222, 182, 40), C3(232, 232, 226)
GLASS, GLASS_HI = C3(46, 60, 74), C3(120, 146, 166)
SCHEMES = {
    'olive':  dict(top=OD, under=NG, metal=False, num='23', num_col=WHITE, serial='4328222', ser_col=YEL),
    'silver': dict(top=METALC, under=METALC, metal=True, num='7', num_col=BLACK, serial='4430328', ser_col=BLACK),
    'shark':  dict(top=OD, under=NG, metal=False, num='41', num_col=WHITE, serial='4327638', ser_col=YEL, shark=True),
    'raf':    dict(top=(DKGREEN, EARTH), under=BLACK, metal=False, num='NO', num_col=C3(150, 150, 150), serial='FW130', ser_col=RRED, raf=True),
}
NAC = BOOM
SX = np.abs(X)
TOPT, TAILT = famp('topT'), famp('tailT')
NXL = np.where(X > 0, 3.55, -3.55).astype(np.float32)

def glass(mask, frames_y=(), frames_z=()):
    m = np.clip(mask, 0, 1)
    lay(m, GLASS); lay(m * np.clip(NZ, 0, 1) * 0.20, GLASS_HI)
    for y_ in frames_y: lay(m * band(Y, y_ - 0.02, y_ + 0.02), C3(70, 72, 74))
    for z_ in frames_z: lay(m * band(Z, z_ - 0.02, z_ + 0.02), C3(70, 72, 74))

def paint(L):
    TOP, UND = L['top'], L['under']
    T1 = TOP[0] if isinstance(TOP, tuple) else TOP
    img[:] = UND
    upper = np.clip(UPPER_W + FUS * aa(-0.05 - Z, 0.05) + NAC * aa(0.10 - Z, 0.05) + (FIN | RUD) + TOPT + TAILT, 0, 1)
    lay(upper, T1)
    if isinstance(TOP, tuple):
        n = noise3(1942, cell=0.20, sigma=3.0, lo=(-11, -9, -2.5), hi=(11, 10, 3.0)) + 0.3 * np.sin(X * 0.8); n -= np.median(n[upper > 0.5])
        lay(upper * aa(-n, 0.02), TOP[1])
    if L['metal']:
        METAL[:] = COV0 * 0.75; GLOSS[:] = COV0 * 0.58
        rng_ = noise2(5, X, Y, 0.45, 1.0, lo=(-11, -9), hi=(11, 10))
        lay(COV0 * (rng_ > 0.4) * 0.22, C3(198, 202, 206)); lay(COV0 * (rng_ < -0.6) * 0.22, C3(150, 154, 160))
        lay(FUS * band(Y, -6.20, -4.70) * (Z > 0.45) * aa(np.abs(X) - 0.70, 0.02), OD)
        lay(NAC * (Z > 0.6) * (Y < -3.0) * aa(np.abs(X - NXL) - 0.30, 0.02), OD)
    lay(SPIN * 1.0, C3(60, 60, 64))
    soot = (NAC | WING) * np.exp(-(((np.abs(X) - 4.2) / 0.32) ** 2)) * sstep(Y, -3.9, -3.0) * sstep(-Y, -2.0, 1.0)
    lay(soot * 0.45, C3(56, 52, 46))
    if L.get('shark'):
        # a grinning shark's mouth on the nose, with an eye above it
        def mouth(d, W, H, res):
            pts = [(0, H * 0.45)] + [(W * t, H * (0.45 - 0.35 * math.sin(math.pi * t) ** 0.7 * (1 - t) ** 0.3)) for t in np.linspace(0.05, 1, 12)] + \
                  [(W * t, H * (0.45 + 0.45 * math.sin(math.pi * t) ** 0.7 * (1 - t) ** 0.3)) for t in np.linspace(1, 0.05, 12)]
            d.polygon(pts, fill=rgba(RED))
            for k in range(11):
                t = 0.08 + k * 0.08; x0 = W * t; top = H * (0.45 - 0.35 * math.sin(math.pi * t) ** 0.7 * (1 - t) ** 0.3); bot = H * (0.45 + 0.45 * math.sin(math.pi * t) ** 0.7 * (1 - t) ** 0.3)
                d.polygon([(x0 - W * 0.03, top), (x0 + W * 0.03, top), (x0, top + (bot - top) * 0.38)], fill=rgba(WHITE))
                d.polygon([(x0 - W * 0.03, bot), (x0 + W * 0.03, bot), (x0, bot - (bot - top) * 0.38)], fill=rgba(WHITE))
            d.line([(0, H * 0.45)] + [(W * t, H * (0.45 - 0.35 * math.sin(math.pi * t) ** 0.7 * (1 - t) ** 0.3)) for t in np.linspace(0.05, 1, 12)], fill=rgba(BLACK), width=max(2, int(H * 0.03)))
        both_sides(FUS, decal(mouth, 2.2, 0.9), -6.35, -0.55, nose_first=True)
        def eye(d, W, H, res):
            d.ellipse((0, 0, W, H), fill=rgba(WHITE)); d.ellipse((W * 0.15, H * 0.2, W * 0.75, H * 0.9), fill=rgba(BLACK))
        both_sides(FUS, decal(eye, 0.32, 0.24), -6.80, 0.05, nose_first=True)
    # the glazing
    glass(FUS * (Y < -6.60) * aa(-0.75 - Z, 0.02), frames_y=(-7.30, -6.95), frames_z=(-0.10, 0.30))
    glass(FUS * band(Y, -5.35, -4.55) * (Z > 0.72) * aa(np.abs(X) - 0.72, 0.02), frames_y=(-4.95,))
    lay(FUS * band(Y, -5.35, -4.55) * (Z > 0.72) * band(X, -0.03, 0.03), C3(70, 72, 74))
    glass(FUS * band(Y, -4.50, -3.60) * band(Z, 0.62, 0.92) * (np.abs(X) > 0.6), frames_y=(-4.05,))
    glass(TOPT * (Z > 1.18), frames_y=(-2.80,))
    glass(FUS * band(Y, 3.60, 4.40) * band(Z, 0.00, 0.50) * (np.abs(X) > 0.4), frames_y=(4.00,))
    glass(TAILT * (Y > 7.85) * (Z > 0.10), frames_y=(8.25,))
    # panel lines
    add_lines(FUS, Y, [-6.60, -5.40, -3.80, -2.20, -0.60, 1.00, 2.60, 4.20, 5.80, 7.20], Vc)
    add_lines(FUS & (Y > -5.4) & (Y < 7.2), Z, [0.55, -0.55], Y)
    add_lines(NAC, Y, [-4.30, -3.70, -2.90, -1.80, -0.40, 0.80], Vc)
    add_lines(WING, SX, [1.20, 2.60, 4.60, 6.40, 8.10, 9.70], Y)
    add_lines(WING, WC, [0.22, 0.62], SX, scale=1.6)
    add_lines(WING & (SX < 6.3), WC, [0.76], SX, scale=1.6, rivets=False)
    add_lines(TAIL, SX, [1.1, 2.3], Y); add_lines(TAIL, TC, [0.30], SX)
    add_lines(FIN | RUD, Z, [0.95, 1.50], Y)
    # markings
    FINL, FINR = fam('finL', 'rudL'), fam('finR', 'rudR')
    if L.get('raf'):
        both_sides(FUS, roundel(0.55, [(1.0, RYEL), (0.89, RBLUE), (0.444, RWHITE), (0.333, RRED)]), 2.40, 0.05)
        on_wings(roundel(0.95, [(1.0, RBLUE), (0.40, RRED)]), 7.6, upper=True, lower=False)
        for bx, m in ((3.38, FINL), (-3.38, FINR)): both_sides(m, stripes(0.55, 0.62, [RRED, RWHITE, RBLUE]), 6.95, 1.05, nose_first=True, x0=bx)
        both_sides(FUS, text('NO', 0.70, L['num_col']), 0.70, 0.10); both_sides(FUS, text('D', 0.70, L['num_col']), 4.10, 0.05)
    else:
        ins = star(0.45, WHITE, disc=IBLUE, bars=(0.45, 0.22), outline=(IBLUE, 0.04))
        both_sides(FUS, ins, 2.40, 0.05)
        on_wings(star(0.85, WHITE, disc=IBLUE, bars=(0.85, 0.42), outline=(IBLUE, 0.08)), 7.6, upper=1, lower=-1)
        both_sides(FUS, text(L['num'], 0.55, L['num_col']), 5.40, 0.00)
    for bx, m in ((3.38, FINL), (-3.38, FINR)): both_sides(m, text(L['serial'], 0.20, L['ser_col']), 7.15, 1.55, x0=bx)
    GLOSS[:] = np.maximum(GLOSS, SPIN * 0.6)
    return {'sw_paint': T1, 'sw_under': UND, 'sw_ink': C3(30, 32, 34), 'sw_steel': C3(70, 66, 64), 'sw_prop': BLACK}
