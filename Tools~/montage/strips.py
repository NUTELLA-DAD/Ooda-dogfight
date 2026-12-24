"""One strip of 6 frames per interesting shot, labelled with the source frame: python -I strips.py <root> <fight dir/fightN> ..."""
import csv, os, subprocess, sys
root = sys.argv[1]
KEEP = {"Launch", "MissileCam", "Impact", "Evade", "Guns", "Kill", "Flyby", "TwoShot"}
for src in sys.argv[2:]:
    rows = list(csv.DictReader(open(os.path.join(root, src + ".csv"), encoding="utf-8")))
    shots = {}
    for r in rows: shots.setdefault(int(r["shot"]), []).append(int(r["frame"]))
    kinds = {int(r["shot"]): (r["kind"], r["caption"]) for r in rows}
    picks, labels = [], []
    for sid in sorted(shots):
        k, cap = kinds[sid]
        fr = shots[sid]
        if k not in KEEP or len(fr) < 25: continue
        sel = [fr[int(i * (len(fr) - 1) / 5)] for i in range(6)]
        picks.append((sid, k, cap, sel))
    expr = "+".join(f"eq(n\\,{f})" for _, _, _, sel in picks for f in sel)
    name = src.replace("/", "_")
    out = os.path.join(root, f"strips_{name}.jpg")
    rowsN = len(picks)
    vf = (f"select='{expr}',scale=320:-1,drawtext=fontfile='C\\:/Windows/Fonts/arial.ttf':text='%{{frame_num}}':fontsize=1:fontcolor=black@0,"
          f"tile=6x{rowsN}:padding=2")
    # label with the source frame: drawtext before select so n is the source frame
    vf = (f"drawtext=fontfile='C\\:/Windows/Fonts/arialbd.ttf':text='%{{n}}':fontsize=64:fontcolor=yellow:borderw=3:x=12:y=12,"
          f"select='{expr}',scale=320:-1,tile=6x{rowsN}:padding=2")
    subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", os.path.join(root, src + ".mp4"), "-vf", vf, "-frames:v", "1", "-vsync", "0", out])
    print(out)
    for sid, k, cap, sel in picks: print(f"  row: shot {sid} {k} {cap} {sel[0]}-{sel[-1]}")
