"""Read-only probe: palm material/normal/vertex-colour layout + SportCar wheel-arch scan."""
import os
import sys
import math

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bl_common as C  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

ROOT = C.PROJECT

# ---------------------------------------------------------------- palm
C.reset_scene()
objs = C.import_fbx(ROOT + "/Assets/PalmTreePack/Models/Palm1/Palm_1_1.fbx")
o = [x for x in objs if x.type == "MESH"][0]
me = o.data
mw = o.matrix_world
nmat = mw.to_3x3().inverted().transposed()
stats = {}
col = me.color_attributes.get("VertexColors")
print("PALM color attribute:", col.name if col else None, col.domain if col else None, col.data_type if col else None)
if col is not None:
    vals = [tuple(d.color) for d in col.data]
    print("  sample colors:", vals[:3], " min/max RGBA:", [min(v[i] for v in vals) for i in range(4)], [max(v[i] for v in vals) for i in range(4)])
for p in me.polygons:
    mn = o.material_slots[p.material_index].material.name
    s = stats.setdefault(mn, {"tris": 0, "area": 0.0, "nz": 0.0, "zmin": 9e9, "zmax": -9e9, "zsum": 0.0, "up": 0, "down": 0, "side": 0, "flip": 0, "n": 0})
    n = (nmat @ p.normal).normalized()
    s["tris"] += len(p.vertices) - 2
    s["area"] += p.area
    s["nz"] += n.z
    s["n"] += 1
    if n.z > 0.35:
        s["up"] += 1
    elif n.z < -0.35:
        s["down"] += 1
    else:
        s["side"] += 1
    c = mw @ p.center
    s["zmin"] = min(s["zmin"], c.z)
    s["zmax"] = max(s["zmax"], c.z)
    s["zsum"] += c.z
for k, s in stats.items():
    print("  %-12s tris=%-5d area=%7.1f mean_nz=%+.2f up=%d down=%d side=%d  centerZ[min=%.2f max=%.2f avg=%.2f]" % (
        k, s["tris"], s["area"], s["nz"] / s["n"], s["up"], s["down"], s["side"], s["zmin"], s["zmax"], s["zsum"] / s["n"]))
# vertex z range per material + lowest/highest vertex
allz = [mw @ v.co for v in me.vertices]
print("  z range: %.2f .. %.2f" % (min(p.z for p in allz), max(p.z for p in allz)))
# trunk-only radius profile
for zlo in range(0, 15, 2):
    pts = [(mw @ v.co) for v in me.vertices if zlo <= (mw @ v.co).z < zlo + 2]
    if pts:
        print("  z[%2d..%2d] verts=%4d radius_max=%.2f" % (zlo, zlo + 2, len(pts), max(math.hypot(p.x, p.y) for p in pts)))

# ---------------------------------------------------------------- sportcar wheel-arch scan
C.reset_scene()
objs = C.import_fbx(ROOT + "/Assets/SportCar/Models/SportCar_3/Normal/SportCar_3.fbx")
body = [x for x in objs if x.type == "MESH"]
lo, hi = C.world_bbox(body)
s = 4.80 / (hi.y - lo.y)
print("SPORTCAR bbox lo=%s hi=%s  -> scale to 4.80m length: %.4f" % (tuple(round(v, 3) for v in lo), tuple(round(v, 3) for v in hi), s))
# For side slices along Y, print the minimum |X| of body faces near the side (to find wheel arches / side skirt line)
# Instead: for each Y slice, list the lowest Z of Body1 vertices within |x| > 1.4 (outer fender region)
b1 = bpy.data.objects.get("Body1")
print("  side profile (unscaled coords): Y, lowest Z for |x|>1.3 outer body, x-extent")
for yi in range(-44, 45, 4):
    y0, y1 = yi / 10.0, (yi + 4) / 10.0
    zs, xs = [], []
    for v in b1.data.vertices:
        p = b1.matrix_world @ v.co
        if y0 <= p.y < y1 and abs(p.x) > 1.2:
            zs.append(p.z)
            xs.append(abs(p.x))
    if zs:
        print("   Y[%+.1f..%+.1f] lowZ=%+.2f highZ=%+.2f maxAbsX=%.2f" % (y0, y1, min(zs), max(zs), max(xs)))
# underbody bottom profile (all verts)
print("  lowest Z per Y slice (all meshes, |x|<0.6 center line):")
for yi in range(-44, 45, 8):
    y0, y1 = yi / 10.0, (yi + 8) / 10.0
    zs = []
    for ob in body:
        for v in ob.data.vertices:
            p = ob.matrix_world @ v.co
            if y0 <= p.y < y1 and abs(p.x) < 0.6:
                zs.append(p.z)
    if zs:
        print("   Y[%+.1f..%+.1f] lowZ=%+.2f" % (y0, y1, min(zs)))
