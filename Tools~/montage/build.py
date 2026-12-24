"""Cut the montage from filmed fights.

python -I build.py <spec.json> <out.mp4>
spec: {"root": "C:/OODA/montage-shots", "endcard": {"src": path, "from": s, "len": s},
       "clips": [{"src": "jets1/fight1", "start": frame, "len": frames, "cap": "FOX TWO", "speed": 1.0}, ...]}
Each clip is cut from fightN.mp4/.wav, letterboxed like the director's cut, captioned; the clips are joined with
hard cuts, the end card follows, and the game sound is laid over a 120 BPM music bed (music.js).
"""
import json, os, subprocess, sys

spec = json.load(open(sys.argv[1], encoding="utf-8"))
out = sys.argv[2]
root = spec["root"]
work = os.path.join(os.path.dirname(os.path.abspath(out)), "work")
os.makedirs(work, exist_ok=True)
FPS = 30
FONT = "C\\:/Windows/Fonts/ariblk.ttf"
BAR = 92   # the letterbox, px of 1080 (the director's 8.5 %)

def run(args):
    r = subprocess.run(args, capture_output=True, text=True)
    if r.returncode != 0:
        print(" ".join(args)); print(r.stderr[-3000:]); sys.exit(1)

parts = []
slow = []
t = 0.0
for i, c in enumerate(spec["clips"]):
    src = os.path.join(root, c["src"])
    s, n = c["start"], c["len"]
    a0, a1 = s / FPS, (s + n) / FPS
    vf = [f"trim=start_frame={s}:end_frame={s + n}", "setpts=PTS-STARTPTS"]
    sp = c.get("speed", 1.0)
    if sp != 1.0:
        vf.append(f"setpts=PTS/{sp}")
    vf.append(f"drawbox=x=0:y=0:w=iw:h={BAR}:color=black:t=fill")
    vf.append(f"drawbox=x=0:y=ih-{BAR}:w=iw:h={BAR}:color=black:t=fill")
    cap = c.get("cap")
    if cap:
        alpha = "if(lt(t,0.12),t/0.12,if(lt(t,1.1),1,max(0,(1.45-t)/0.35)))"
        vf.append(f"drawtext=fontfile='{FONT}':text='{cap}':fontsize=72:fontcolor=white:borderw=4:bordercolor=black@0.85:"
                  f"x=(w-text_w)/2:y=h-{BAR}-text_h-48:alpha='{alpha}'")
    vf.append("format=yuv420p")
    af = [f"atrim=start={a0}:end={a1}", "asetpts=PTS-STARTPTS"]
    if sp != 1.0:
        af.append(f"atempo={sp}")
    part = os.path.join(work, f"part{i:02d}.mp4")
    run(["ffmpeg", "-y", "-loglevel", "error", "-i", src + ".mp4", "-i", src + ".wav", "-filter_complex",
         f"[0:v]{','.join(vf)}[v];[1:a]{','.join(af)},aresample=48000[a]", "-map", "[v]", "-map", "[a]",
         "-r", str(FPS), "-c:v", "libx264", "-preset", "slow", "-crf", "15", "-c:a", "pcm_s16le", part.replace(".mp4", ".mov")])
    parts.append(part.replace(".mp4", ".mov"))
    dur = n / FPS / sp
    if c.get("slow"):
        slow.append(f"{t:.2f}-{t + dur:.2f}")
    t += dur

ec = spec.get("endcard")
if ec:
    part = os.path.join(work, "endcard.mov")
    run(["ffmpeg", "-y", "-loglevel", "error", "-ss", str(ec["from"]), "-t", str(ec["len"]), "-i", ec["src"],
         "-f", "lavfi", "-t", str(ec["len"]), "-i", "anullsrc=r=48000:cl=stereo", "-filter_complex",
         f"[0:v]scale=1920:1080,fps={FPS},format=yuv420p[v]", "-map", "[v]", "-map", "1:a",
         "-c:v", "libx264", "-preset", "slow", "-crf", "15", "-c:a", "pcm_s16le", part])
    parts.append(part)
    t += ec["len"]

lst = os.path.join(work, "list.txt")
open(lst, "w").write("".join(f"file '{p}'\n" for p in parts))
joined = os.path.join(work, "joined.mov")
run(["ffmpeg", "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", lst, "-c", "copy", joined])

music = os.path.join(work, "music.wav")
run(["node", os.path.join(os.path.dirname(os.path.abspath(__file__)), "music.js"), music, f"{t:.3f}", ",".join(slow)])
gv, mv = spec.get("gameVolume", 1.0), spec.get("musicVolume", 0.5)
run(["ffmpeg", "-y", "-loglevel", "error", "-i", joined, "-i", music, "-filter_complex",
     f"[0:a]volume={gv}[g];[1:a]volume={mv}[m];[g][m]amix=inputs=2:duration=first:normalize=0,alimiter=limit=0.95[a]",
     "-map", "0:v", "-map", "[a]", "-c:v", "libx264", "-preset", "slow", "-crf", "17", "-pix_fmt", "yuv420p",
     "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", out])
print(f"montage: {t:.2f} s to {out}")
