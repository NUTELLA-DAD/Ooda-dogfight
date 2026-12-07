# The Hurricane Mk IIc's four paint jobs for plane_paint.py: the day fighter scheme (Dark Green and Ocean Grey over
# Medium Sea Grey, Sky spinner and band, yellow leading edges); the Battle of Britain's Dark Green and Dark Earth over
# Sky with a black spinner; the desert's Dark Earth and Middle Stone over Azure; and the night intruder's overall
# black with dull red codes. Roundels, fin flash and codes where the RAF put them.
PREFIX = 'Hurri'
DKGREEN, OCEAN, MSG, SKY = C3(62, 72, 46), C3(98, 104, 112), C3(150, 156, 158), C3(196, 204, 170)
STONE, EARTH, AZURE = C3(184, 156, 106), C3(112, 88, 60), C3(108, 146, 186)
NIGHT, DULLRED = C3(28, 30, 34), C3(130, 44, 40)
RBLUE, RRED, RYEL, RWHITE = C3(38, 50, 98), C3(150, 38, 40), C3(222, 182, 40), C3(232, 232, 226)
BLACK, WHITE = C3(26, 26, 28), C3(236, 236, 232)
SCHEMES = {
    'dayfighter': dict(top=(DKGREEN, OCEAN), under=MSG, spin=SKY, band=SKY, codes=('ZY', 'V'), code_col=SKY, le_strip=True, serial='HL627'),
    'britain':    dict(top=(DKGREEN, EARTH), under=SKY, spin=BLACK, band=None, codes=('US', 'K'), code_col=SKY, le_strip=False, serial='P3878'),
    'desert':     dict(top=(STONE, EARTH), under=AZURE, spin=RRED, band=None, codes=('HV', 'Q'), code_col=RWHITE, le_strip=False, serial='BN205'),
    'night':      dict(top=(NIGHT, NIGHT), under=NIGHT, spin=NIGHT, band=None, codes=('LK', 'A'), code_col=DULLRED, le_strip=False, serial='BE500', night=True),
}
def dem(y): return np.interp(y, [-4.9, -4.0, -2.0, 0.0, 2.0, 3.5, 4.5], [-0.34, -0.42, -0.46, -0.38, -0.20, -0.06, 0.02]).astype(np.float32)

def paint(L):
    TOP1, TOP2 = L['top']; UND = L['under']
    img[:] = UND
    upper = np.clip(UPPER_W + FUS * aa(dem(Y) - Z, 0.006) + (FIN | RUD), 0, 1)
    n = noise3(1938, cell=0.10, sigma=3.6) + 0.30 * np.sin(X * 1.5 + 0.7)
    n -= np.median(n[upper > 0.5])
    lay(upper, TOP1); lay(upper * aa(-n, 0.012), TOP2)
    lay(EXTRA * 1.0, UND)
    if L['band'] is not None: lay(FUS * band(Y, 2.95, 3.35), L['band'])
    if L['le_strip']: lay(WING * (WC < 0.055) * band(np.abs(X), 2.80, 5.20) * (WC > -0.2), RYEL)
    lay(SPIN * 1.0, L['spin'])
    soot = FUS * sstep(-Y, 2.2, 4.4) * np.exp(-((Z - 0.04) / (0.06 + 0.06 * np.clip(Y + 3.4, 0, 2))) ** 2) * (Y > -4.35) * (np.abs(NX) > 0.3)
    lay(soot * (0.25 if L.get('night') else 0.55), C3(44, 42, 40) if not L.get('night') else C3(70, 66, 62))
    lay(WING * (AX < 1.1) * (NZ > 0.4) * sstep(noise2(7, X, Y, 0.03, 1.2), 0.6, 1.4) * 0.25, C3(70, 66, 60))
    # panel lines: metal skin ahead of the cockpit, the fabric's stringers behind it
    add_lines(FUS & (Y < 0.4), Y, [-4.30, -3.60, -2.90, -2.30, -1.80], Vc)
    add_lines(FUS & (Y < -1.80), Z, [0.30, -0.35], Y, rivets=False)
    zc_ = np.interp(Y, [-4.9, -2.5, 0.0, 2.0, 4.5], [-0.25, -0.30, -0.30, -0.10, 0.05])
    ANG = np.degrees(np.arctan2(np.abs(X), Z - zc_))
    add_lines(FUS & (Y > 0.6), ANG * 0.011, [i * 18 * 0.011 for i in range(1, 10)], Y, rivets=False, scale=1.6)
    add_lines(EXTRA, Y, [-0.80, -0.20], Vc, rivets=False)
    add_lines(WING, AX, [0.75, 1.45, 2.80, 3.90, 4.80], Y)
    add_lines(WING, WC, [0.22, 0.62], AX, scale=1.8)
    add_lines(WING & (AX > 0.75) & (AX < 3.80), WC, [0.80], AX, scale=1.8, rivets=False)
    add_lines(TAIL, AX, [0.50, 1.10], Y, rivets=False); add_lines(TAIL, TC, [0.30], AX, rivets=False)
    add_lines(FIN | RUD, Z, [0.70, 1.15], Y, rivets=False)
    # markings
    if L.get('night'):
        c1 = roundel(0.42, [(1.0, RBLUE), (0.40, DULLRED)])
    else:
        c1 = roundel(0.45, [(1.0, RYEL), (0.89, RBLUE), (0.444, RWHITE), (0.333, RRED)])
    both_sides(FUS, c1, 1.85, -0.08)
    both_sides(FUS, text(L['codes'][0], 0.44, L['code_col']), 0.95, -0.12)
    both_sides(FUS, text(L['codes'][1], 0.44, L['code_col']), 2.75, -0.04)
    both_sides(FUS, text(L['serial'], 0.11, DULLRED if L.get('night') else BLACK), 3.75, -0.08)
    flash = [DULLRED, RBLUE] if L.get('night') else [RRED, RWHITE, RBLUE]
    both_sides(FIN, stripes(0.50, 0.55, flash), 3.62, 0.72, nose_first=True)
    on_wings(roundel(0.62, [(1.0, RBLUE), (0.40, RRED)] if not L.get('night') else [(1.0, RBLUE), (0.40, DULLRED)]), 4.35, upper=True, lower=False)
    if not L.get('night'): on_wings(roundel(0.48, [(1.0, RBLUE), (0.50, RWHITE), (0.375, RRED)]), 4.35, upper=False, lower=True)
    GLOSS[:] = SPIN * 0.55
    return {'sw_paint': TOP1, 'sw_under': UND, 'sw_ink': C3(30, 32, 34), 'sw_frame': TOP1, 'sw_steel': C3(70, 66, 64),
            'sw_glass': (200, 220, 230), 'sw_glassframe': TOP1, 'sw_prop': BLACK}
