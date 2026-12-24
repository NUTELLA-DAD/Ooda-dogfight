"""List each filmed shot with how long its aircraft stays centred and close enough to see.

python -I analyze.py <shots root> -> prints candidates and writes thumbs/<fight>_<shot>.jpg (middle of the best run)
"""
import csv, glob, os, subprocess, sys

root = sys.argv[1]
thumbs = os.path.join(root, "thumbs")
os.makedirs(thumbs, exist_ok=True)
SUBJECT_B = {"MissileCam", "Guns", "Impact", "Evade", "Kill"}
MAXDEPTH = {"Impact": 200, "Evade": 200, "Kill": 200, "Guns": 450, "MissileCam": 600, "Launch": 120, "Chase": 150, "Flyby": 250, "TwoShot": 500}

def num(x):
    try: return float(x)
    except ValueError: return None

out = []
for path in sorted(glob.glob(os.path.join(root, "*", "fight*.csv"))):
    name = os.path.basename(os.path.dirname(path)) + "_" + os.path.splitext(os.path.basename(path))[0]
    rows = list(csv.DictReader(open(path, encoding="utf-8")))
    shots = {}
    for r in rows:
        shots.setdefault(int(r["shot"]), []).append(r)
    for sid, rs in shots.items():
        kind = rs[0]["kind"]
        cap = rs[0]["caption"]
        good = []
        for r in rs:
            if kind in SUBJECT_B and r["bx"]:
                x, y, z = num(r["bx"]), num(r["by"]), num(r["bz"])
            elif kind == "TwoShot" and r["bx"] and r["ax"]:
                x, y, z = (num(r["ax"]) + num(r["bx"])) / 2, (num(r["ay"]) + num(r["by"])) / 2, max(num(r["az"]), num(r["bz"]))
            else:
                x, y, z = num(r["ax"]), num(r["ay"]), num(r["az"])
            ok = x is not None and 0 < z < MAXDEPTH.get(kind, 300) and 0.2 < x < 0.8 and 0.18 < y < 0.82
            good.append(ok)
        # the longest run of good frames
        best, cur, bs = 0, 0, 0
        for i, g in enumerate(good):
            cur = cur + 1 if g else 0
            if cur > best: best, bs = cur, i - cur + 1
        f0 = int(rs[0]["frame"])
        flares = max(int(r["flares"]) for r in rs)
        fire = sum(int(r["firingA"]) for r in rs)
        out.append((name, sid, kind, cap, f0, len(rs), f0 + bs, best, flares, fire))

for o in out:
    name, sid, kind, cap, f0, n, gs, gl, flares, fire = o
    flag = "*" if gl >= 20 else " "
    print(f"{flag} {name:22s} shot {sid:3d} {kind:10s} {cap:10s} frames {f0:5d}+{n:4d}  centred {gs:5d}+{gl:4d}  flares {flares:2d} firing {fire:3d}")
    if gl >= 20:
        fight_dir = name.rsplit("_", 1)
        mp4 = os.path.join(root, fight_dir[0], fight_dir[1] + ".mp4")
        jpg = os.path.join(thumbs, f"{name}_{sid:03d}.jpg")
        if not os.path.exists(jpg):
            subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", mp4, "-vf", f"select=eq(n\\,{gs + gl // 2}),scale=480:-1", "-frames:v", "1", jpg])
