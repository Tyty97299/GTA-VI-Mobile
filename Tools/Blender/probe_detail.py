"""Detailed read-only probe of the 4 source FBXs (per-object bboxes, material usage, attributes)."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bl_common as C  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

ROOT = C.PROJECT


def obj_bbox(o):
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def dump(path, label):
    C.reset_scene()
    objs = C.import_fbx(path)
    meshes = [o for o in objs if o.type == "MESH"]
    print("=" * 70)
    print(label, "objects:", len(objs), "meshes:", len(meshes))
    for o in sorted(meshes, key=lambda x: x.name):
        lo, hi = obj_bbox(o)
        mat_tris = {}
        me = o.data
        for p in me.polygons:
            mn = o.material_slots[p.material_index].material.name if o.material_slots else "<none>"
            mat_tris[mn] = mat_tris.get(mn, 0) + max(1, len(p.vertices) - 2)
        attrs = [a.name + ":" + a.domain + "/" + a.data_type for a in me.attributes if not a.name.startswith(".")]
        print("  %-34s tris=%-6d  X[%.2f,%.2f] Y[%.2f,%.2f] Z[%.2f,%.2f]  mats=%s" % (
            o.name, C.tri_count(o), lo.x, hi.x, lo.y, hi.y, lo.z, hi.z, mat_tris))
        print("      uv=%s attrs=%s color=%s" % ([u.name for u in me.uv_layers], attrs, [c.name for c in me.color_attributes]))
    # modifiers / armatures
    print("  non-mesh:", [(o.name, o.type) for o in objs if o.type != "MESH"])


dump(ROOT + "/Assets/SportCar/Models/SportCar_3/Normal/SportCar_3.fbx", "SPORTCAR_3")
dump(ROOT + "/Assets/HYPER SPORT/V1 Race Cars/R1/R1 FBX/R1 .fbx", "R1")
dump(ROOT + "/Assets/PalmTreePack/Models/Palm1/Palm_1_1.fbx", "PALM_1_1")
dump(ROOT + "/Assets/SportCar/Models/Wheel/Wheel.fbx", "WHEEL")
