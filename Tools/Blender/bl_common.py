"""Shared helpers for the v0.4.0 Blender asset pipeline (Blender 5.3, headless).

All scripts in this folder import this module. Unity-safe FBX export settings live in
EXPORT_KW so every exported asset in Assets/ViceCity/V040/Models uses the same settings.
"""
import os
import sys
import math
import json

import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

# ---------------------------------------------------------------------------- paths

def project_root():
    """Unity project root (the folder that holds Assets/). Tools/Blender/ is 2 levels below it."""
    here = os.path.dirname(os.path.abspath(__file__))
    return os.path.abspath(os.path.join(here, "..", "..")).replace("\\", "/")


PROJECT = project_root()
OUT_DIR = os.path.join(PROJECT, "Assets", "ViceCity", "V040", "Models").replace("\\", "/")
REPORT_DIR = os.path.join(PROJECT, "Tools", "Blender", "reports").replace("\\", "/")

# Unity-safe FBX export settings (shared by every script).
EXPORT_KW = dict(
    axis_forward="-Z",
    axis_up="Y",
    global_scale=1.0,
    apply_scale_options="FBX_SCALE_ALL",
    bake_space_transform=True,
    object_types={"MESH"},
    use_mesh_modifiers=True,
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
    bake_anim=False,
    use_custom_props=False,
    path_mode="AUTO",
    embed_textures=False,
)

# ---------------------------------------------------------------------------- scene helpers

def reset_scene():
    """Remove every object and orphan datablock so each run starts clean."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.armatures):
        for block in list(coll):
            if block.users == 0:
                coll.remove(block)


def import_fbx(path):
    """Import an FBX and return the list of new objects."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def select_only(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.hide_set(False)
        o.hide_viewport = False
        o.select_set(True)
    if objs:
        bpy.context.view_layer.objects.active = objs[0]


def export_fbx(filepath, objs, **overrides):
    """Export exactly `objs` (meshes) with the shared Unity-safe settings."""
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    kw = dict(EXPORT_KW)
    kw.update(overrides)
    select_only(objs)
    bpy.ops.export_scene.fbx(filepath=filepath, use_selection=True, **kw)
    return filepath


def apply_transforms(obj):
    """Apply location / rotation / scale so the object data is in world space."""
    select_only([obj])
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def bake_world(objs):
    """Unparent `objs` and bake their full world matrix into the mesh data (identity objects)."""
    for o in objs:
        if o.type != "MESH":
            continue
        if o.data.users > 1:
            o.data = o.data.copy()
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = Matrix.Identity(4)
        o.data.transform(mw)
        o.data.update()


def world_bbox(objs, evaluated=True):
    """World-space bounding box (min, max) over the meshes of `objs`."""
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for o in objs:
        if o.type != "MESH":
            continue
        if evaluated:
            eo = o.evaluated_get(deps)
            me = eo.to_mesh()
            mw = eo.matrix_world
        else:
            me = o.data
            mw = o.matrix_world
        for v in me.vertices:
            p = mw @ v.co
            lo.x, lo.y, lo.z = min(lo.x, p.x), min(lo.y, p.y), min(lo.z, p.z)
            hi.x, hi.y, hi.z = max(hi.x, p.x), max(hi.y, p.y), max(hi.z, p.z)
        if evaluated:
            eo.to_mesh_clear()
    return lo, hi


def tri_count(obj, evaluated=False):
    """Triangle count of a mesh object (optionally with modifiers evaluated)."""
    if obj.type != "MESH":
        return 0
    if evaluated:
        bpy.context.view_layer.update()      # modifiers may have changed since the last evaluation
        deps = bpy.context.evaluated_depsgraph_get()
        eo = obj.evaluated_get(deps)
        me = eo.to_mesh()
        me.calc_loop_triangles()
        n = len(me.loop_triangles)
        eo.to_mesh_clear()
        return n
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def material_slots(objs):
    """Ordered, unique material slot names used by `objs`."""
    names = []
    for o in objs:
        if o.type != "MESH":
            continue
        for slot in o.material_slots:
            n = slot.material.name if slot.material else "<none>"
            if n not in names:
                names.append(n)
    return names


def log(*args):
    print("[v040]", *args, flush=True)


def write_report(name, lines):
    """Write a plain-text report under Tools/Blender/reports/."""
    os.makedirs(REPORT_DIR, exist_ok=True)
    path = os.path.join(REPORT_DIR, name)
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    return path


def save_records(filename, records):
    """Merge `records` (list of dicts keyed by 'asset') into Tools/Blender/reports/<filename>."""
    os.makedirs(REPORT_DIR, exist_ok=True)
    path = os.path.join(REPORT_DIR, filename)
    data = []
    if os.path.exists(path):
        try:
            with open(path, "r", encoding="utf-8") as f:
                data = json.load(f)
        except Exception:
            data = []
    by_name = {r["asset"]: r for r in data}
    for r in records:
        by_name[r["asset"]] = r
    ordered = [by_name[k] for k in sorted(by_name.keys())]
    with open(path, "w", encoding="utf-8") as f:
        json.dump(ordered, f, indent=1)
    return path


def rel(path):
    """Path relative to the Unity project root, forward slashes."""
    return os.path.relpath(path, PROJECT).replace("\\", "/")


# ---------------------------------------------------------------------------- mesh cleanup

def clean_mesh(obj, merge_dist=0.0002, sharp_angle_deg=40.0, weighted=True, weighted_mode="FACE_AREA", weight=50):
    """Merge duplicate vertices, delete loose geometry, recalc outward normals, smooth shading
    with sharp edges by angle, and add a non-destructive Weighted Normal modifier."""
    select_only([obj])
    apply_transforms(obj)
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=merge_dist)
    loose_v = [v for v in bm.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    loose_e = [e for e in bm.edges if not e.link_faces]
    if loose_e:
        bmesh.ops.delete(bm, geom=loose_e, context="EDGES")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ang = math.radians(sharp_angle_deg)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) == 2:
            e.smooth = e.calc_face_angle(0.0) < ang
        else:
            e.smooth = True
    bm.to_mesh(me)
    bm.free()
    me.update()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.update()
    if weighted:
        add_weighted_normal(obj, mode=weighted_mode, weight=weight)
    return obj


def add_weighted_normal(obj, mode="FACE_AREA", weight=50):
    m = obj.modifiers.get("WeightedNormal")
    if m is None:
        m = obj.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
    m.keep_sharp = True
    m.weight = weight
    try:
        m.mode = mode
    except Exception:
        pass
    return m


def duplicate_object(src, name):
    """Copy object + mesh data (modifiers are copied too) and link it to the scene."""
    dup = src.copy()
    dup.data = src.data.copy()
    dup.name = name
    dup.data.name = name
    bpy.context.scene.collection.objects.link(dup)
    return dup


def add_decimate(obj, ratio):
    """Add a non-destructive Decimate (collapse) modifier to `obj` (first in the stack, so the
    Weighted Normal modifier evaluates on the decimated mesh) and return it."""
    m = obj.modifiers.new("Decimate", "DECIMATE")
    m.decimate_type = "COLLAPSE"
    m.ratio = max(0.001, min(1.0, ratio))
    m.use_collapse_triangulate = True
    if len(obj.modifiers) > 1:
        obj.modifiers.move(len(obj.modifiers) - 1, 0)
    return m


def make_decimated_lod(src, name, target_ratio, sharp_angle_deg=40.0, tune=True):
    """Duplicate `src` into a LOD object with a non-destructive Decimate modifier set so the
    evaluated triangle count is as close as possible to `target_ratio` x `src` evaluated tris."""
    dup = duplicate_object(src, name)
    for m in list(dup.modifiers):
        if m.type == "DECIMATE":
            dup.modifiers.remove(m)
    base_tris = max(1, tri_count(src, evaluated=True))
    target = max(1, round(base_tris * target_ratio))
    mod = add_decimate(dup, target_ratio)
    if tune:
        for _ in range(6):
            got = tri_count(dup, evaluated=True)
            if got == 0 or abs(got - target) <= max(2, target * 0.015):
                break
            mod.ratio = max(0.001, min(1.0, mod.ratio * target / got))
    return dup


def remap_materials(objs, mapping):
    """Reassign material slots through `mapping` {old_name: new_name}. Every old material that
    maps to the same new name shares one clean material datablock, so joins collapse the slots."""
    created = {}
    for o in objs:
        if o.type != "MESH":
            continue
        for slot in o.material_slots:
            src = slot.material
            if src is None:
                continue
            new_name = mapping.get(src.name)
            if new_name is None:
                continue
            nm = created.get(new_name)
            if nm is None:
                stale = bpy.data.materials.get(new_name)
                if stale is not None and stale not in created.values():
                    bpy.data.materials.remove(stale)
                nm = bpy.data.materials.new(new_name)
                created[new_name] = nm
            slot.material = nm
    for m in list(bpy.data.materials):
        if m.users == 0:
            bpy.data.materials.remove(m)
    return created


def join_objects(objs, name, drop_unused_slots=True):
    """Join `objs` into one mesh object. Modifiers on the active object are kept; modifiers on
    the other objects must be applied beforehand (join drops them)."""
    select_only(objs)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = name
    joined.data.name = name
    if drop_unused_slots:
        select_only([joined])
        bpy.ops.object.material_slot_remove_unused()
    return joined


# ---------------------------------------------------------------------------- verification

def verify_export(fbx_path, name_prefix, expect_lods=(0, 1, 2), ground_tol=0.003):
    """Re-import an exported FBX in a fresh scene and check what Unity will receive.
    Returns dict(lods={lod: tris}, objects, bbox_min, bbox_max, materials, ok)."""
    reset_scene()
    objs = import_fbx(fbx_path)
    meshes = [o for o in objs if o.type == "MESH"]
    lods = {}
    for o in meshes:
        for k in expect_lods:
            if ("_LOD%d" % k) in o.name:
                lods[k] = lods.get(k, 0) + tri_count(o, evaluated=True)
    lo, hi = world_bbox(meshes)
    mats = material_slots(meshes)
    ok = True
    problems = []
    for k in expect_lods:
        if k == 0 or len(expect_lods) > 1:
            if lods.get(k, 0) == 0:
                ok = False
                problems.append("no _LOD%d meshes" % k)
    if abs(lo.z) > ground_tol:
        problems.append("lowest point z=%.4f (expected 0)" % lo.z)
        ok = False
    info = dict(lods=lods, objects=[o.name for o in meshes], bbox_min=[round(v, 4) for v in lo],
                bbox_max=[round(v, 4) for v in hi], materials=mats, ok=ok, problems=problems)
    log("VERIFY", rel(fbx_path), "objects=%d" % len(meshes), "lods=%s" % lods,
        "bbox=[%.3f..%.3f, %.3f..%.3f, %.3f..%.3f]" % (lo.x, hi.x, lo.y, hi.y, lo.z, hi.z),
        "mats=%s" % mats, "OK" if ok else ("PROBLEM: " + "; ".join(problems)))
    return info
