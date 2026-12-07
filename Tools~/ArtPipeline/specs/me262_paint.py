# The Me 262 A-1a's four paint jobs for plane_paint.py: the late war's RLM 81 brown-violet and 82 light green over 76
# with a dense mottle down the sides; the earlier 74/75 greys over 76; a Defence of the Reich machine with blue and
# red bands round the rear fuselage and a white nose; and a dark night fighter's 76 with a grey wave pattern. Black
# and white crosses on the fuselage sides and the wings, the number ahead of the cross.
PREFIX = 'Me262'
B81, G82, B76 = C3(90, 84, 64), C3(104, 120, 76), C3(178, 192, 204)
G74, G75 = C3(78, 86, 82), C3(112, 112, 118)
WHITE, BLACK, RED, BLUE, YEL = C3(236, 236, 232), C3(24, 24, 26), C3(176, 36, 34), C3(40, 66, 140), C3(222, 182, 40)
SCHEMES = {
    'brown':   dict(t1=B81, t2=G82, under=B76, mott=G82, num='9', num_col=WHITE),
    'grey':    dict(t1=G74, t2=G75, under=B76, mott=G75, num='3', num_col=WHITE),
    'defence': dict(t1=B81, t2=G82, under=B76, mott=B81, num='5', num_col=BLACK, bands=(BLUE, RED), nose=WHITE),
    'night':   dict(t1=B76, t2=G75, under=B76, mott=G75, num='1', num_col=RED, waves=True, under_black=True),
}
def dem(y): return np.interp(y, [-5.3, -3.0, 0.0, 3.0, 5.4], [-0.30, -0.25, -0.15, -0.10, -0.05]).astype(np.float32)
def splinter(a_, b_, lines):
    k = np.zeros(a_.shape, np.int32)
    for (p, q, c) in lines: k += (p * a_ + q * b_ + c > 0).astype(np.int32)
    return k % 2
def cross(R, outline=False):
    def fn(d, W, H, res):
        cx, cy = W / 2, H / 2; r = R * res; a = r * 0.25; b = r * 0.12; o = r * 0.035
        def plus(arm, half, col):
            d.rectangle((cx - arm, cy - half, cx + arm, cy + half), fill=col); d.rectangle((cx - half, cy - arm, cx + half, cy + arm), fill=col)
        plus(r + o, a + b + o, rgba(BLACK)); plus(r, a + b, rgba(WHITE)); plus(r, a, rgba(BLACK))
    return decal(fn, 2.1 * R, 2.1 * R)

def paint(L):
    UND = L['under']
    img[:] = UND
    upper = np.clip(UPPER_W + FUS * aa(dem(Y) - Z, 0.04) + BOOM * aa(-1.22 - Z, 0.04), 0, 1)
    spl = splinter(AX, Y, [(1, 1.10, 2.6), (1, 1.10, 0.8), (1, 1.10, -1.0), (1, -1.0, -3.0)])
    lay(upper * (1 - spl), L['t1']); lay(upper * spl, L['t2'])
    lay((FIN | RUD) * 1.0, UND)
    nm = noise3(262, cell=0.035, sigma=2.0) + 0.3 * noise3(26, cell=0.035, sigma=0.9)
    side = (FUS | FIN | RUD | BOOM) * sstep(Z - dem(Y) + 0.8, 0.0, 0.8)
    lay(side * sstep(nm, 0.45, 0.75) * 0.85, L['mott'])
    if L.get('waves'):
        wv = (FUS | FIN | RUD | BOOM | WING | TAIL) * (np.sin(X * 6.0 + Y * 4.5 + 1.3 * noise3(5, cell=0.08, sigma=2.0)) > 0.55)
        lay(wv * 0.8, L['t2'])
    if L.get('under_black'): lay((WING | TAIL) * (1 - UPPER_W) * (AX > 3.3) * (X < 0), BLACK)
    lay(EXTRA * 1.0, L['t1'])
    if L.get('bands'):
        lay(FUS * band(Y, 3.30, 3.62), L['bands'][0]); lay(FUS * band(Y, 3.62, 3.94), L['bands'][1])
    if L.get('nose') is not None: lay(FUS * (Y < -4.40), L['nose'])
    lay(BOOM * (Y < -2.78) * (Y > -2.95), C3(170, 172, 176))                     # the intake's bare lip
    soot = BOOM * sstep(Y, 0.6, 1.3) * 0.5
    lay(soot, C3(52, 50, 46))
    # panel lines
    add_lines(FUS, Y, [-4.80, -4.40, -3.80, -3.10, -2.40, -1.80, 0.60, 1.30, 2.00, 2.70, 3.40, 4.10, 4.70], Vc)
    zc_ = np.interp(Y, [-5.3, -2.0, 0.0, 3.0, 5.4], [-0.30, -0.35, -0.35, -0.22, -0.05])
    ANG = np.degrees(np.arctan2(np.abs(X), Z - zc_))
    add_lines(FUS & (Y > -4.40), ANG * 0.0115, [55 * 0.0115, 125 * 0.0115], Y)
    add_lines(BOOM, Y, [-2.40, -1.40, -0.60, 0.40], Vc, rivets=False)
    add_lines(WING, AX, [1.15, 2.75, 3.90, 5.00], Y)
    add_lines(WING, WC, [0.14, 0.62], AX, scale=1.8)
    add_lines(WING & (AX > 0.8) & (AX < 3.85), WC, [0.76], AX, scale=1.8, rivets=False)
    add_lines(TAIL, AX, [0.80, 1.70], Y); add_lines(TAIL, TC, [0.30], AX)
    add_lines(FIN | RUD, Z, [0.45, 0.95], Y)
    # markings
    both_sides(FUS, cross(0.30), 2.35, -0.20)
    both_sides(FUS, text(L['num'], 0.42, L['num_col'], outline=BLACK if L['num_col'] is WHITE else WHITE, ow=0.05), 1.30, -0.22)
    on_wings(cross(0.44), 4.45, upper=True, lower=True)
    GLOSS[:] = BOOM * 0.25
    return {'sw_paint': L['t1'], 'sw_under': UND, 'sw_ink': C3(30, 32, 34), 'sw_frame': L['t1'], 'sw_steel': C3(70, 66, 64),
            'sw_glass': (200, 220, 230), 'sw_glassframe': L['t1'], 'sw_prop': BLACK}
