# The Yak-3's four paint jobs for plane_paint.py: the standard two greys (AMT-11 blue-grey and AMT-12 dark grey) over
# AMT-7 light blue; the Normandie-Niemen's greys with the French tricolour spinner; a winter whitewash; and the green
# and black of the earlier war over light blue. Red stars edged in white on the fuselage, the fin and the wings, the
# aircraft's number on the fin.
PREFIX = 'Yak3'
AMT11, AMT12, AMT7 = C3(118, 126, 134), C3(72, 76, 84), C3(150, 178, 198)
AMT4, BLACKG = C3(84, 98, 62), C3(42, 44, 40)
RED, WHITE, BLACK, FBLUE = C3(184, 34, 34), C3(236, 236, 232), C3(26, 26, 28), C3(30, 56, 140)
SCHEMES = {
    'grey':     dict(t1=AMT11, t2=AMT12, under=AMT7, spin=RED, num='12', num_col=WHITE),
    'normandie': dict(t1=AMT11, t2=AMT12, under=AMT7, spin=None, num='6', num_col=WHITE, tricolour=True),
    'winter':   dict(t1=AMT11, t2=AMT12, under=AMT7, spin=RED, num='31', num_col=RED, wash=True),
    'green':    dict(t1=AMT4, t2=BLACKG, under=AMT7, spin=AMT4, num='7', num_col=WHITE),
}
def dem(y): return np.interp(y, [-4.2, -3.0, -1.0, 2.0, 3.96], [-0.40, -0.45, -0.42, -0.25, -0.06]).astype(np.float32)
def redstar(r):
    """A red five-pointed star edged in white, and thin red outside the white."""
    def fn(d, W, H, res):
        cx, cy = W / 2, H / 2
        for R, col in ((r * 1.18, RED), (r * 1.10, WHITE), (r, RED)):
            pts = []
            for k in range(10):
                a = -math.pi / 2 + k * math.pi / 5; rr = R * res if k % 2 == 0 else R * res * 0.40
                pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
            d.polygon(pts, fill=rgba(col))
    return decal(fn, 2.5 * r, 2.5 * r)

def paint(L):
    UND = L['under']
    img[:] = UND
    upper = np.clip(UPPER_W + FUS * aa(dem(Y) - Z, 0.01) + (FIN | RUD), 0, 1)
    n = noise3(1944, cell=0.10, sigma=3.4) + 0.3 * np.sin(X * 1.8 + 0.3); n -= np.median(n[upper > 0.5])
    lay(upper, L['t1']); lay(upper * sstep(n, -0.05, 0.05), L['t2'])
    lay(EXTRA * 1.0, UND)
    if L.get('wash'):
        wn = noise3(77, cell=0.04, sigma=1.6) + 0.5 * noise3(78, cell=0.04, sigma=0.7)
        lay(upper * np.clip(sstep(wn, -0.9, -0.2), 0, 1) * 0.92, C3(228, 230, 228))
    if L.get('tricolour'):
        u = np.clip((-4.20 - Y) / 0.70, 0, 1)
        lay(SPIN * 1.0, FBLUE); lay(SPIN * (u > 0.33), WHITE); lay(SPIN * (u > 0.66), RED)
    else:
        lay(SPIN * 1.0, L['spin'])
    soot = FUS * sstep(-Y, 1.9, 3.8) * np.exp(-((Z - 0.02) / (0.06 + 0.06 * np.clip(Y + 2.9, 0, 2))) ** 2) * (Y > -3.80) * (np.abs(NX) > 0.3)
    lay(soot * 0.55, C3(44, 42, 40))
    lay(WING * (AX < 1.0) * (NZ > 0.4) * sstep(noise2(7, X, Y, 0.03, 1.2), 0.6, 1.4) * 0.25, C3(70, 66, 60))
    # panel lines
    add_lines(FUS, Y, [-3.85, -3.30, -2.75, -2.20, -1.80, 0.60, 1.20, 1.80, 2.40, 3.00, 3.50], Vc)
    add_lines(FUS & (Y < -1.80), Z, [0.28, -0.32], Y, rivets=False)
    zc_ = np.interp(Y, [-4.2, -2.5, 0.0, 2.0, 3.96], [-0.25, -0.30, -0.28, -0.15, -0.04])
    ANG = np.degrees(np.arctan2(np.abs(X), Z - zc_))
    add_lines(FUS & (Y > -1.80), ANG * 0.0105, [45 * 0.0105, 115 * 0.0105], Y)
    add_lines(WING, AX, [0.95, 1.80, 2.60, 3.50], Y)
    add_lines(WING, WC, [0.22, 0.62], AX, scale=1.8)
    add_lines(WING & (AX > 0.8) & (AX < 2.55), WC, [0.78], AX, scale=1.8, rivets=False)
    add_lines(TAIL, AX, [0.55, 1.10], Y); add_lines(TAIL, TC, [0.30], AX)
    add_lines(FIN | RUD, Z, [0.45, 0.90], Y)
    # markings
    both_sides(FUS, redstar(0.30), 1.70, -0.18)
    both_sides(FIN | RUD, redstar(0.26), 3.45, 0.62)
    on_wings(redstar(0.45), 3.40, upper=True, lower=True)
    both_sides(FUS, text(L['num'], 0.36, L['num_col']), 0.85, -0.16)
    GLOSS[:] = SPIN * 0.55
    return {'sw_paint': L['t1'], 'sw_under': UND, 'sw_ink': C3(30, 32, 34), 'sw_frame': L['t1'], 'sw_steel': C3(70, 66, 64),
            'sw_glass': (200, 220, 230), 'sw_glassframe': L['t1'], 'sw_prop': BLACK}
