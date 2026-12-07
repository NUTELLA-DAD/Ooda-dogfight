# Rename a donor aircraft blend's parts to a new prefix: python -I prep_donor.py -- <in.blend> <old prefix> <new prefix> <out.blend> [nopit]
import bpy, sys
a = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.open_mainfile(filepath=a[0]); old, new = a[1], a[2]
nopit = len(a) > 4 and a[4] == 'nopit'
for o in list(bpy.data.objects):
    if nopit and not o.name.startswith(old + '_'):
        bpy.data.objects.remove(o, do_unlink=True); continue
    if o.name.startswith(old + '_'):
        o.name = new + o.name[len(old):]
        if o.type == 'MESH': o.data.name = o.name
for m in bpy.data.materials:
    if m.name.startswith(old): m.name = new + m.name[len(old):]
bpy.ops.wm.save_as_mainfile(filepath=a[3])
