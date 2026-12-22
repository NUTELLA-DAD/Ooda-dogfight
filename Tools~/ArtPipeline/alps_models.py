"""The Alps' mountains: chiselled horns, ranges, cliff walls and crags, made by code (no Blender).

Each is a height field first: a profile (a horn, a ridge of peaks, a wall with a flat top, a stepped crag), ribs and gullies
running straight down it with sharp crests, and cliff bands: steep risers between ledges. Then the mesh is thinned until only
the big planes are left, and every face is flat shaded. That is the way the concept art draws rock: broad facets and hard
edges, for a few thousand triangles, where the scanned mountain it replaces needed 60,000 and looked like a cone.

    pip install numpy scipy fast-simplification
    python3 alps_models.py <repo>/Assets/OODA/Art/Alps

Writes <name>_Near.obj and <name>_Far.obj (and a .meta beside each new one). The frame is 1000 m across, base at 0;
AlpineMountains.cs scales the copies. Unity's OBJ import mirrors x, which only turns these round, so nothing is undone here.
"""
import math, os, sys, uuid
import numpy as np
from scipy.ndimage import map_coordinates
import fast_simplification

# name: (profile, seed, near triangles, far triangles)
MODELS = {
    "HornA":  ("horn", 3, 5200, 900),
    "HornB":  ("horn", 12, 5200, 900),
    "RangeA": ("range", 5, 6000, 1000),
    "RangeB": ("range", 23, 6000, 1000),
    "WallA":  ("wall", 7, 5200, 900),
    "WallB":  ("wall", 31, 5200, 900),
    "CragA":  ("crag", 13, 4200, 700),
    "CragB":  ("crag", 41, 4200, 700),
}
GRID = {"Near": 300, "Far": 130}      # samples across the 1000 m frame


class Noise:
    """Value noise with straight (linear) ramps between its samples: creases, not swells."""
    def __init__(self, seed):
        self.t = np.random.default_rng(seed).random((64, 64))

    def __call__(self, x, y):
        return map_coordinates(self.t, [np.mod(y, 64), np.mod(x, 64)], order=1, mode="grid-wrap")

    def ridge(self, x, y):
        return 1 - np.abs(2 * self(x, y) - 1)


def pyramid(rnd, x, z, cx, cz, h, slope):
    """A summit cut by a few flat faces, no two as steep, over a broader and gentler one cut the same way: a Matterhorn."""
    def cut(n, top, k):
        a0 = rnd.uniform(0, 6.28)
        out = np.full_like(x, 1e9)
        for j in range(n):
            a = a0 + (j + rnd.uniform(-0.28, 0.28)) * 2 * math.pi / n
            out = np.minimum(out, top - k * rnd.uniform(0.72, 1.35) * ((x - cx) * math.cos(a) + (z - cz) * math.sin(a)))
        return out
    return np.maximum(cut(int(rnd.integers(4, 6)), h, slope), cut(int(rnd.integers(5, 7)), h * 0.62, slope * 0.52))


def cliffs(h, step, wobble, sharp):
    """Ledges and risers every `step` m; wobble (m) moves them up and down so no ledge runs all the way round."""
    q = (h + wobble) / step
    f = q - np.floor(q)
    riser = np.clip((f - 0.5) / (1 - sharp) + 0.5, 0, 1)        # flat, steep, flat
    return (np.floor(q) + 0.35 * f + 0.65 * riser) * step - wobble


def shape(kind, seed, grid):
    n = Noise(seed)
    g = np.linspace(-500, 500, grid)
    x, z = np.meshgrid(g, g)
    wx = x + 46 * (n(x / 130 + 3, z / 130 + 5) - 0.5) + 16 * (n(x / 42, z / 42 + 11) - 0.5)
    wz = z + 46 * (n(x / 130 + 31, z / 130 + 17) - 0.5) + 16 * (n(x / 42 + 9, z / 42 + 27) - 0.5)
    rnd = np.random.default_rng(seed)
    s = rnd.uniform(0, 6.28)
    wob = 150 * (n(x / 210 + 7, z / 210 + 50) - 0.5)
    # crags and gullies on the flanks: folds with straight sides
    folds = 105 * (n.ridge(x / 150 + 4, z / 150 + 9) - 0.6) + 46 * (n.ridge(x / 62 + 21, z / 62 + 2) - 0.6)
    if kind in ("horn", "range"):
        h = np.full_like(x, -1e9)
        if kind == "horn":
            summits = [(0, 0, 900, 2.5), (200 * math.cos(s), 200 * math.sin(s), 500, 1.9), (225 * math.cos(s + 2.3), 225 * math.sin(s + 2.3), 390, 1.7)]
        else:
            summits = [(cx, rnd.uniform(-65, 65), tall * rnd.uniform(0.9, 1.12), rnd.uniform(1.9, 2.4)) for cx, tall in zip((-275, -100, 85, 265), (450, 690, 600, 400))]
        for cx, cz, tall, slope in summits:
            h = np.maximum(h, pyramid(rnd, wx, wz, cx, cz, tall, slope))
        top = h.max()
        h = h + folds * np.clip((top - h) / 260, 0, 1)
        c = cliffs(h, 190, wob * 1.8, 0.5)
        h = h + (c - h) * 0.55
        # down to nothing inside the frame, along a ragged line
        out = np.hypot(x / 500, z / (500 if kind == "horn" else 330)) + 0.16 * (n(x / 170 + 13, z / 170 + 41) - 0.5)
        return x, z, np.minimum(h, 900 * np.clip(1 - out, 0, 1) / 0.42 * (0.45 + 1.1 * n.ridge(x / 90 + 6, z / 90 + 33)) - 25)
    # the wall and the crag: how far in from a jagged edge, then a cliff there
    crease = 60 * (n.ridge(x / 95 + 2, z / 95 + 7) - 0.5) + 34 * (n.ridge(x / 38 + 12, z / 38 + 3) - 0.5)
    if kind == "wall":
        a = np.arctan2(z / 0.45, x)
        edge = 1 - np.hypot(x / 455, z / 205) / (1 + 0.09 * np.cos(3 * a + s) + 0.06 * np.cos(7 * a + 2 * s))
        inside = edge * 205 + crease
        top = 400 + 60 * n(x / 240 + 5, z / 240) + 0.28 * z + 0.10 * x
        h = np.interp(inside, [-62, 0, 24, 48, 66, 105], [-25, 95, 285, 300, 385, 420]) / 420 * top
        return x, z, h
    r = np.hypot(x, z)
    a = np.arctan2(z, x)
    inside = 400 * (1 + 0.17 * np.cos(2 * a + s) + 0.11 * np.cos(5 * a + 1.3 * s)) - r + crease
    lean = 1 + 0.00055 * x + 0.0004 * z
    h = np.interp(inside, [-60, 0, 20, 95, 116, 210, 232, 300, 400], [-25, 60, 175, 215, 345, 385, 500, 540, 600]) * lean
    return x, z, h


def mesh(x, z, h):
    h = np.maximum(h, -20)
    v = np.stack([x.ravel(), h.ravel(), z.ravel()], 1).astype(np.float32)
    i = np.arange(h.size).reshape(h.shape)
    a, b, c, d = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, :-1].ravel(), i[1:, 1:].ravel()
    f = np.concatenate([np.stack([a, c, b], 1), np.stack([b, c, d], 1)])
    keep = h.ravel()[f].max(1) > -19              # nothing of the flat ground round it
    used, f = np.unique(f[keep], return_inverse=True)
    return v[used], f.reshape(-1, 3).astype(np.int32)


def write(path, name, v, f):
    tris = v[f].astype(float)
    n = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    ln = np.linalg.norm(n, axis=1)
    ok = ln > 1e-3
    f, n = f[ok], n[ok] / ln[ok][:, None]
    with open(path, "w", newline="\n") as o:
        o.write(f"# OODA: {name}, metres, made by Tools~/ArtPipeline/alps_models.py\no {name}\n")
        for p in v:
            o.write("v %.1f %.1f %.1f\n" % tuple(p))
        for m in n:
            o.write("vn %.3f %.3f %.3f\n" % tuple(m))
        for k, t in enumerate(f + 1):
            o.write("f %d//%d %d//%d %d//%d\n" % (t[0], k + 1, t[1], k + 1, t[2], k + 1))
    return len(f)


def meta(path, like):
    """A .meta with a fresh id for a new file, its settings copied from an OBJ that is already in the project."""
    if os.path.exists(path + ".meta"):
        return
    lines = open(like).read().split("\n")
    lines = ["guid: " + uuid.uuid4().hex if l.startswith("guid:") else l for l in lines]
    open(path + ".meta", "w", newline="\n").write("\n".join(lines))


if __name__ == "__main__":
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    art = os.path.dirname(os.path.abspath(out))
    meta(os.path.abspath(out), os.path.join(art, "Mountain.meta"))
    for name, (kind, seed, near, far) in MODELS.items():
        for lod, want in (("Near", near), ("Far", far)):
            v, f = mesh(*shape(kind, seed, GRID[lod]))
            sv, sf = fast_simplification.simplify(v, f, target_count=want, agg=7)
            p = os.path.join(out, f"{name}_{lod}.obj")
            count = write(p, name, sv, sf)
            meta(p, os.path.join(art, "Mountain", "Mountain_Near.obj.meta"))
            print(f"{name} {lod}: {count} triangles, {sv[:, 1].max():.0f} m tall, {np.ptp(sv[:, 0]):.0f} x {np.ptp(sv[:, 2]):.0f} m")
