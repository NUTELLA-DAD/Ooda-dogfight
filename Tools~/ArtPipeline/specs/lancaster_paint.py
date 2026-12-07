# The Lancaster B.I's four paint jobs for plane_paint.py: Bomber Command's Dark Green and Dark Earth over night black;
# a G-H leader with two yellow bars across each fin; the Tiger Force's white over black for the Pacific; and a
# Pathfinder with red spinners. Roundels on the fuselage sides and the upper wings, fin flashes on the fins' outer
# faces, the squadron's codes either side of the roundel, the glazing (the canopy, the turrets, the bomb aimer's
# blister) painted on, as the bomber flies with no crew in the game.
PREFIX = 'Lanc'
DKGREEN, EARTH, NIGHT = C3(62, 72, 46), C3(112, 88, 60), C3(28, 28, 32)
WHITE, BLACK, YEL, DULLRED = C3(236, 236, 232), C3(24, 24, 26), C3(222, 182, 40), C3(150, 48, 44)
RBLUE, RRED, RYEL, RWHITE = C3(38, 50, 98), C3(150, 38, 40), C3(222, 182, 40), C3(232, 232, 226)
GLASS, GLASS_HI = C3(46, 60, 74), C3(120, 146, 166)
SCHEMES = {
    'bomber':     dict(top=(DKGREEN, EARTH), under=NIGHT, codes=('PO', 'S'), code_col=DULLRED, spin=NIGHT),
    'ghleader':   dict(top=(DKGREEN, EARTH), under=NIGHT, codes=('JI', 'B'), code_col=DULLRED, spin=NIGHT, bars=YEL),
    'tigerforce': dict(top=(WHITE, WHITE), under=NIGHT, codes=('KM', 'Y'), code_col=NIGHT, spin=NIGHT, white=True),
    'pathfinder': dict(top=(DKGREEN, EARTH), under=NIGHT, codes=('OF', 'J'), code_col=C3(160, 160, 160), spin=RRED),
}
NAC = BOOM; SX = np.abs(X)
HOOD, NOSET, BLIS, MIDT, TAILT = famp('hood'), famp('noseT'), famp('blister'), famp('midT'), famp('tailT')
FINL, FINR = fam('finL', 'rudL'), fam('finR', 'rudR')
def glass(mask, frames_y=(), frames_z=()):
    m = np.clip(mask, 0, 1)
    lay(m, GLASS); lay(m * np.clip(NZ, 0, 1) * 0.20, GLASS_HI)
    for y_ in frames_y: lay(m * band(Y, y_ - 0.03, y_ + 0.03), C3(60, 62, 64))
    for z_ in frames_z: lay(m * band(Z, z_ - 0.03, z_ + 0.03), C3(60, 62, 64))

def paint(L):
    (T1, T2), UND = L['top'], L['under']
    img[:] = UND
    upper = np.clip(UPPER_W + FUS * aa(0.15 - Z, 0.05) + NAC * aa(np.where(SX < 5, -0.45, -0.22) + 0.20 - Z, 0.05) + MIDT, 0, 1)
    lay(upper, T1)
    if not L.get('white'):
        n = noise3(1943, cell=0.25, sigma=3.0, lo=(-17, -12, -3), hi=(17, 13, 3.5)) + 0.3 * np.sin(X * 0.6); n -= np.median(n[upper > 0.5])
        lay(upper * aa(-n, 0.03), T2)
    lay((FIN | RUD) * 1.0, UND)
    lay(SPIN * 1.0, L['spin'])
    soot = (NAC | WING) * np.exp(-(((SX - np.where(SX < 5, 3.55, 7.45)) / 0.65) ** 2)) * sstep(Y, -4.5, -3.8) * sstep(-Y, -1.5, 1.5) * (NZ > 0.0)
    lay(soot * 0.35, C3(56, 52, 46))
    if L.get('bars') is not None:
        for bx, m in ((4.95, FINL), (-4.95, FINR)):
            for (a_, b_) in ((0.90, 1.20), (1.55, 1.85)): lay(m * band(Z, a_, b_), L['bars'])
    # the glazing
    glass(HOOD * (Z > 1.10), frames_y=(-6.90, -6.30, -5.60, -5.00), frames_z=(1.55,))
    glass(NOSET * 1.0, frames_y=(-10.30,)); glass(BLIS * (Z < -0.62), frames_y=(-9.50,))
    glass(MIDT * (Z > 1.20)); glass(TAILT * (Y > 10.55) * (Z > 0.0), frames_y=(10.95,))
    # panel lines
    add_lines(FUS, Y, [-9.80, -8.40, -7.40, -5.20, -3.00, -0.80, 1.40, 3.60, 5.80, 7.80, 9.60], Vc)
    add_lines(FUS & (Y > -8.4) & (Y < 9.6), Z, [0.70, -0.85], Y)
    add_lines(NAC, Y, [-5.70, -5.00, -4.20, -3.20, -1.60], Vc)
    add_lines(WING, SX, [1.20, 4.70, 6.40, 8.60, 10.00, 12.40, 14.60], Y)
    add_lines(WING, WC, [0.22, 0.62], SX, scale=1.6)
    add_lines(WING & (SX < 9.9), WC, [0.76], SX, scale=1.6, rivets=False)
    add_lines(TAIL, SX, [1.6, 3.2], Y); add_lines(TAIL, TC, [0.30], SX)
    add_lines(FIN | RUD, Z, [0.0, 1.30], Y)
    # markings
    c1 = roundel(0.70, [(1.0, RYEL), (0.89, RBLUE), (0.444, RWHITE), (0.333, RRED)])
    both_sides(FUS, c1, 4.70, -0.05)
    both_sides(FUS, text(L['codes'][0], 0.95, L['code_col']), 2.20, -0.10)
    both_sides(FUS, text(L['codes'][1], 0.95, L['code_col']), 6.70, -0.12)
    on_wings(roundel(1.25, [(1.0, RBLUE), (0.40, RRED)]), 11.0, upper=True, lower=False)
    for bx, m, sx in ((4.95, FINL, 1), (-4.95, FINR, -1)):
        both_sides(m & (X * sx > 4.95), stripes(0.80, 0.85, [RRED, RWHITE, RBLUE]), 8.70, 0.20, nose_first=True, x0=bx)
    GLOSS[:] = SPIN * 0.5
    return {'sw_paint': T1, 'sw_under': UND, 'sw_ink': C3(30, 32, 34), 'sw_steel': C3(70, 66, 64), 'sw_prop': BLACK}
