"""Read-only probe: ray-cast side silhouette of SportCar_3 Body1 (to locate the wheel arches)."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bl_common as C  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

ROOT = C.PROJECT
C.reset_scene()
objs = C.import_fbx(ROOT + "/Assets/SportCar/Models/SportCar_3/Normal/SportCar_3.fbx")
b1 = bpy.data.objects["Body1"]
mw = b1.matrix_world
inv = mw.inverted()
deps = bpy.context.evaluated_depsgraph_get()
bv = b1.evaluated_get(deps)

z_top, z_bot, dz = 0.40, -1.25, 0.075
y0, y1, dy = -4.4, 4.4, 0.1
print("      " + "".join(("|" if i % 5 == 0 else " ") for i in range(int((y1 - y0) / dy))))
print("      Y from %.1f to %.1f step %.2f; rows Z" % (y0, y1, dy))
z = z_top
while z > z_bot:
    row = []
    y = y0
    while y < y1:
        origin_w = Vector((3.0, y + dy * 0.5, z))
        o_l = inv @ origin_w
        d_l = (inv.to_3x3() @ Vector((-1.0, 0.0, 0.0))).normalized()
        hit, loc, nrm, idx = bv.ray_cast(o_l, d_l)
        if hit:
            wx = (mw @ loc).x
            row.append("#" if wx > 1.55 else ("+" if wx > 1.2 else "o"))
        else:
            row.append(".")
        y += dy
    print("%+.3f " % z + "".join(row))
    z -= dz
