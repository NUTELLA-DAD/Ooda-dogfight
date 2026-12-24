# The weasel's tail leaves his seat and sweeps out to his left, 45 cm off his middle, where it would push through the
# side of any cockpit. This swings it round behind him instead, like the fox's: every tail vertex turns about a
# vertical axis at the tail's root, by the full angle out along the tail and by less near the root, so the join to the
# trousers stays where it was. Run after hi3d_scale.py (the 1 m frame, facing -Y, his left +X) and before rig.py.
# Run: python -I weasel_tail.py -- <scaled work.blend>
import bpy, sys, math, numpy as np
a = sys.argv[sys.argv.index('--') + 1:]
TURN = math.radians(65)      # how far the tail swings, from out to his left toward straight back
ROOT = (0.0, 0.02, 0.40)     # where the tail leaves the seat of his trousers (m)
RAMP = (0.02, 0.10)          # distance from the root (m) over which the swing grows from none to all of it
TOP = 0.43                   # the tail lies below this height, and behind y 0.01 (the back of his legs is at about 0)
bpy.ops.wm.open_mainfile(filepath=a[0])
m = [o for o in bpy.data.objects if o.type == 'MESH'][0]
co = np.array([v.co[:] for v in m.data.vertices])
sel = (co[:, 1] > 0.01) & (co[:, 2] < TOP)
d = np.linalg.norm(co[sel] - np.array(ROOT), axis=1)
f = np.clip((d - RAMP[0]) / (RAMP[1] - RAMP[0]), 0, 1); f = f * f * (3 - 2 * f)
ang = TURN * f
x, y = co[sel, 0] - ROOT[0], co[sel, 1] - ROOT[1]
co[sel, 0] = ROOT[0] + x * np.cos(ang) - y * np.sin(ang)
co[sel, 1] = ROOT[1] + x * np.sin(ang) + y * np.cos(ang)
m.data.vertices.foreach_set('co', co.ravel()); m.data.update()
print('tail verts', int(sel.sum()), 'now x', co[sel, 0].min().round(3), co[sel, 0].max().round(3), 'y', co[sel, 1].max().round(3))
bpy.ops.wm.save_mainfile()
