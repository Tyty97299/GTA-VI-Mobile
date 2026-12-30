"""Read-only probe: fit circles to the SportCar_3 wheel-well geometry (Mud1) to find axle centres."""
import os
import sys
import math

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bl_common as C  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

ROOT = C.PROJECT
C.reset_scene()
objs = C.import_fbx(ROOT + "/Assets/SportCar/Models/SportCar_3/Normal/SportCar_3.fbx")
for ob in objs:
    if ob.type != "MESH":
        continue
    pts = [ob.matrix_world @ v.co for v in ob.data.vertices]
    print(ob.name, "bbox X[%.2f %.2f] Y[%.2f %.2f] Z[%.2f %.2f]" % (
        min(p.x for p in pts), max(p.x for p in pts), min(p.y for p in pts), max(p.y for p in pts), min(p.z for p in pts), max(p.z for p in pts)))

mud = bpy.data.objects["Mud1"]
pts = [mud.matrix_world @ v.co for v in mud.data.vertices]
for label, ylo, yhi in (("front", -4.2, -1.6), ("rear", 1.8, 4.2)):
    side = [p for p in pts if ylo <= p.y <= yhi and abs(p.x) > 0.9]
    print(label, "candidate verts:", len(side))
    if not side:
        continue
    # keep only verts that are above the skirt line (dome region)
    dome = [p for p in side if p.z > -0.95]
    print("  dome verts:", len(dome), " Z[%.2f..%.2f] Y[%.2f..%.2f]" % (
        min(p.z for p in dome), max(p.z for p in dome), min(p.y for p in dome), max(p.y for p in dome)))
    # least-squares circle fit in (y, z)
    n = len(dome)
    sy = sum(p.y for p in dome); sz = sum(p.z for p in dome)
    my, mz = sy / n, sz / n
    suu = suv = svv = suuu = svvv = suvv = svuu = 0.0
    for p in dome:
        u, v = p.y - my, p.z - mz
        suu += u * u; suv += u * v; svv += v * v
        suuu += u * u * u; svvv += v * v * v; suvv += u * v * v; svuu += v * u * u
    # solve [suu suv; suv svv] [uc vc]^T = 0.5 [suuu+suvv; svvv+svuu]
    a, b, c = suu, suv, svv
    d, e = 0.5 * (suuu + suvv), 0.5 * (svvv + svuu)
    det = a * c - b * b
    uc = (d * c - b * e) / det
    vc = (a * e - b * d) / det
    r = math.sqrt(uc * uc + vc * vc + (suu + svv) / n)
    print("  fit circle: center Y=%.3f Z=%.3f radius=%.3f" % (my + uc, mz + vc, r))
    # also print Z histogram of dome verts per 0.2 Y bin
    for yi in range(int(ylo * 10), int(yhi * 10), 2):
        y0, y1 = yi / 10.0, (yi + 2) / 10.0
        zs = [p.z for p in dome if y0 <= p.y < y1]
        if zs:
            print("    Y[%+.1f..%+.1f] n=%3d Zmin=%.2f Zmax=%.2f" % (y0, y1, len(zs), min(zs), max(zs)))

# body side outer X near the arches
b1 = bpy.data.objects["Body1"]
bp = [b1.matrix_world @ v.co for v in b1.data.vertices]
for label, ylo, yhi in (("front arch", -3.5, -2.1), ("rear arch", 2.0, 3.4), ("mid door", -1.5, 1.5)):
    xs = [abs(p.x) for p in bp if ylo <= p.y <= yhi and abs(p.x) > 1.5 and p.z < 0.2]
    print(label, "outer |x| percentiles:", sorted(xs)[len(xs) // 2] if xs else None, max(xs) if xs else None)
