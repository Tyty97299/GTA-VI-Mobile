"""Read-only probe: print structure, sizes, materials and triangle counts of source FBXs.

Run: blender.exe --background --python Tools/Blender/probe_sources.py -- <fbx> [<fbx> ...]
"""
import os
import sys
import json

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bl_common as C  # noqa: E402
import bpy  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

for path in args:
    C.reset_scene()
    objs = C.import_fbx(path)
    lo, hi = C.world_bbox([o for o in objs if o.type == "MESH"])
    size = hi - lo
    print("=" * 78)
    print("FILE:", path)
    print("  objects:", len(objs), " meshes:", sum(1 for o in objs if o.type == "MESH"))
    print("  bbox min (x,y,z): %.3f %.3f %.3f" % (lo.x, lo.y, lo.z))
    print("  bbox max (x,y,z): %.3f %.3f %.3f" % (hi.x, hi.y, hi.z))
    print("  size (x,y,z): %.3f %.3f %.3f" % (size.x, size.y, size.z))
    for o in objs:
        if o.type != "MESH":
            print("  [%s] %s  parent=%s" % (o.type, o.name, o.parent.name if o.parent else None))
            continue
        mats = [s.material.name if s.material else "<none>" for s in o.material_slots]
        loc, rot, scl = o.matrix_world.decompose()
        eul = rot.to_euler()
        print("  [MESH] %-38s parent=%-22s tris=%-6d verts=%-6d mats=%s" % (
            o.name, o.parent.name if o.parent else "-", C.tri_count(o), len(o.data.vertices), mats))
        print("         loc=(%.3f, %.3f, %.3f) rot=(%.1f, %.1f, %.1f) scale=(%.3f, %.3f, %.3f) mods=%s uvlayers=%d" % (
            loc.x, loc.y, loc.z, *[a * 57.2958 for a in eul], scl.x, scl.y, scl.z,
            [m.type for m in o.modifiers], len(o.data.uv_layers)))
    print("  materials:", sorted({m.name for m in bpy.data.materials}))
    print("  images:", sorted({i.name for i in bpy.data.images}))
