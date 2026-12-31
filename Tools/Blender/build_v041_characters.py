"""v0.4.1 character art builder (Blender 5.3, headless).

Run:
  blender.exe --background --python Tools/Blender/build_v041_characters.py

Builds human-looking, material-slot characters for Unity (the v0.4.0 game only had
dark mannequin robots):

  Assets/ViceCity/V041/Models/Characters/V041_Hero.fbx
      Skinned humanoid male hero in T-pose (~1.80 m). Single skinned mesh
      `V041_Hero_Body` on armature `Armature` (Unity humanoid bone names).
      Slot order: Skin, Hair, Shirt, Shirt2, Pants, Shoes, Eyes, Iris, Lips

  Assets/ViceCity/V041/Models/Characters/V041_Ped.fbx
      Modular unskinned pedestrian body (~1.74 m), 6 mesh objects with pivots at the
      joints: Torso, Head, ArmL, ArmR, LegL, LegR.
      Slots: Torso [Shirt, Pants], Head [Skin, Hair, Eyes, Iris, Lips],
             ArmL/ArmR [Shirt, Skin], LegL/LegR [Pants, Shoes]

Axis convention (same as the vehicle / kit pipeline): character faces Blender -Y,
up is +Z. After FBX export (axis_forward='-Z', axis_up='Y') the character faces
Unity +Z. Character LEFT = Blender +X (which lands on Unity -X, as Unity humanoid
expects for a +Z-facing character). Left bones / ArmL / LegL are on Blender +X.

Reports: Tools/Blender/reports/v041_char_report.txt
Previews: Tools/Blender/reports/v041_char_*.png
"""
import os
import sys
import math

import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, "..", "..")).replace("\\", "/")
OUT_DIR = os.path.join(PROJECT, "Assets", "ViceCity", "V041", "Models", "Characters").replace("\\", "/")
REPORT_DIR = os.path.join(PROJECT, "Tools", "Blender", "reports").replace("\\", "/")
REPORT_PATH = os.path.join(REPORT_DIR, "v041_char_report.txt").replace("\\", "/")

REPORT = []


def log(msg):
    REPORT.append(str(msg))
    print(msg)


# ============================================================================ scene / materials

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


MATS = {}


def make_materials(kind):
    """kind: 'hero' or 'ped'. Same slot names, preview-friendly colours."""
    global MATS
    MATS = {}
    if kind == "hero":
        table = {
            "Skin": ((0.72, 0.47, 0.34), 0.52, 0.0),
            "Hair": ((0.07, 0.045, 0.03), 0.65, 0.0),
            "Shirt": ((0.045, 0.40, 0.43), 0.62, 0.0),      # teal bomber jacket
            "Shirt2": ((0.90, 0.90, 0.87), 0.72, 0.0),      # white tee
            "Pants": ((0.10, 0.14, 0.27), 0.78, 0.0),       # denim jeans
            "Shoes": ((0.88, 0.88, 0.90), 0.50, 0.0),       # white sneakers
            "Eyes": ((0.92, 0.92, 0.90), 0.22, 0.0),
            "Iris": ((0.13, 0.07, 0.035), 0.25, 0.0),
            "Lips": ((0.58, 0.31, 0.29), 0.48, 0.0),
        }
    else:
        table = {
            "Skin": ((0.62, 0.40, 0.29), 0.55, 0.0),
            "Hair": ((0.10, 0.06, 0.035), 0.68, 0.0),
            "Shirt": ((0.82, 0.27, 0.30), 0.66, 0.0),       # coral shirt
            "Shirt2": ((0.90, 0.90, 0.87), 0.72, 0.0),
            "Pants": ((0.24, 0.25, 0.28), 0.80, 0.0),       # grey trousers
            "Shoes": ((0.13, 0.10, 0.08), 0.45, 0.0),
            "Eyes": ((0.92, 0.92, 0.90), 0.22, 0.0),
            "Iris": ((0.10, 0.06, 0.03), 0.25, 0.0),
            "Lips": ((0.52, 0.27, 0.26), 0.48, 0.0),
        }
    for name, (col, rough, metal) in table.items():
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        bsdf = None
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                bsdf = n
                break
        if bsdf is not None:
            bsdf.inputs["Base Color"].default_value = (col[0], col[1], col[2], 1.0)
            bsdf.inputs["Roughness"].default_value = rough
            bsdf.inputs["Metallic"].default_value = metal
        m.diffuse_color = (col[0], col[1], col[2], 1.0)
        MATS[name] = m


# ============================================================================ mesh helpers

def _apply_mod(ob, modname):
    with bpy.context.temp_override(object=ob, active_object=ob,
                                   selected_editable_objects=[ob], selected_objects=[ob]):
        bpy.ops.object.modifier_apply(modifier=modname)


def make_obj(name, bm, material, thickness=0.0, smooth=True):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    me.materials.append(material)
    for p in me.polygons:
        p.use_smooth = smooth
    if thickness > 0.0:
        m = ob.modifiers.new("Solid", "SOLIDIFY")
        m.thickness = thickness
        m.offset = -1.0
        m.use_rim = True
        m.use_even_offset = True
        _apply_mod(ob, m.name)
    return ob


def ellipsoid(name, material, center, radii, segs=18, rings=10, euler=None, direction=None,
              cut=None, thickness=0.0):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    R = Matrix.Identity(3)
    if direction is not None:
        R = Vector((0, 0, 1)).rotation_difference(Vector(direction).normalized()).to_matrix()
    elif euler is not None:
        R = Euler(euler, "XYZ").to_matrix()
    rx, ry, rz = radii
    M = Matrix.Translation(Vector(center)) @ R.to_4x4() @ Matrix.Diagonal((rx, ry, rz, 1.0))
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts)
    if cut is not None:
        dead = [f for f in bm.faces if not cut(f.calc_center_median())]
        if dead:
            bmesh.ops.delete(bm, geom=dead, context="FACES")
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context="VERTS")
    if bm.faces:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return make_obj(name, bm, material, thickness=thickness)


def _grid_shell(bm, nrows, ncols, closed_cols, pos_fn):
    """Create a quad grid shell. pos_fn(i, j) -> (x, y, z)."""
    grid = []
    for i in range(nrows):
        grid.append([bm.verts.new(pos_fn(i, j)) for j in range(ncols)])
    for i in range(nrows - 1):
        for j in range(ncols if closed_cols else ncols - 1):
            j2 = (j + 1) % ncols
            a, b, c, d = grid[i][j], grid[i][j2], grid[i + 1][j2], grid[i + 1][j]
            try:
                bm.faces.new((a, b, c, d))
            except ValueError:
                pass
    return grid


def _finish_shell(bm, material, name, thickness=0.0, weld=0.003):
    if weld > 0.0:
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=weld)
    bm.normal_update()
    if bm.faces:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return make_obj(name, bm, material, thickness=thickness)


def lathe(name, material, profile, segs=24, sy=1.0, sx=1.0, cx=0.0, cy=0.0, gap_half=0.0,
          thickness=0.0, weld=0.003):
    """Surface of revolution around Z. Angle 0 = front (-Y). gap_half (radians) opens the front."""
    bm = bmesh.new()
    nrows = len(profile)
    closed = gap_half <= 0.0
    ncols = segs if closed else segs + 1

    def pos(i, j):
        z, r = profile[i]
        if closed:
            a = 2.0 * math.pi * j / segs
        else:
            a = gap_half + (2.0 * math.pi - 2.0 * gap_half) * j / segs
        return (cx + r * math.sin(a) * sx, cy - r * math.cos(a) * sy, z)

    _grid_shell(bm, nrows, ncols, closed, pos)
    return _finish_shell(bm, material, name, thickness=thickness, weld=weld)


def capsule(name, material, p0, p1, r0, r1, sy=1.0, segs=18, bulge=0.0, rings=4, thickness=0.0):
    """Rounded limb between p0 and p1 with radii r0 -> r1."""
    p0 = Vector(p0)
    p1 = Vector(p1)
    d = p1 - p0
    L = d.length
    prof = [
        (-L / 2 - r0 * 1.00, 0.0012), (-L / 2 - r0 * 0.82, r0 * 0.55),
        (-L / 2 - r0 * 0.48, r0 * 0.86), (-L / 2 - r0 * 0.12, r0 * 0.99),
        (-L / 2, r0),
    ]
    for i in range(1, rings + 1):
        t = i / (rings + 1.0)
        prof.append((-L / 2 + t * L, r0 + (r1 - r0) * t + bulge * math.sin(math.pi * t)))
    prof += [
        (L / 2, r1), (L / 2 + r1 * 0.12, r1 * 0.99),
        (L / 2 + r1 * 0.48, r1 * 0.86), (L / 2 + r1 * 0.82, r1 * 0.55),
        (L / 2 + r1 * 1.00, 0.0012),
    ]
    bm = bmesh.new()

    def pos(i, j):
        z, r = prof[i]
        a = 2.0 * math.pi * j / segs
        return (r * math.cos(a), r * math.sin(a) * sy, z)

    _grid_shell(bm, len(prof), segs, True, pos)
    R = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix()
    M = Matrix.Translation((p0 + p1) * 0.5) @ R.to_4x4()
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts)
    return _finish_shell(bm, material, name, thickness=thickness, weld=0.003)


# ============================================================================ head builder

def build_head(top_z, hs=1.0, face_y=0.0, detail=1.0):
    """Returns the list of head objects (skull, face, features, hair). top_z = crown height."""
    z0 = top_z - 1.80 * hs
    objs = []

    def P(x, y, z):
        return (x * hs, y * hs + face_y, z0 + z * hs)

    def R3(r):
        return (r[0] * hs, r[1] * hs, r[2] * hs)

    def S(segs, rings):
        return max(10, int(round(segs * detail))), max(6, int(round(rings * detail)))

    def E(name, matn, c, r, **kw):
        if "segs" in kw:
            kw["segs"], kw["rings"] = S(kw["segs"], kw.get("rings", 10))
        else:
            kw["segs"], kw["rings"] = S(18, 10)
        ob = ellipsoid(name, MATS[matn], P(*c), R3(r), **kw)
        objs.append(ob)
        return ob

    # ---- skull & face masses
    E("Skull", "Skin", (0.0, 0.006, 1.697), (0.080, 0.098, 0.094), segs=32, rings=18)
    E("Face", "Skin", (0.0, -0.022, 1.638), (0.064, 0.076, 0.066), segs=28, rings=16)
    E("Jaw", "Skin", (0.0, -0.022, 1.604), (0.054, 0.064, 0.046))
    E("Chin", "Skin", (0.0, -0.054, 1.584), (0.030, 0.020, 0.019))
    E("BrowRidge", "Skin", (0.0, -0.078, 1.707), (0.056, 0.012, 0.011))
    E("BrowL", "Skin", (0.034, -0.074, 1.699), (0.022, 0.014, 0.013))
    E("BrowR", "Skin", (-0.034, -0.074, 1.699), (0.022, 0.014, 0.013))

    # ---- nose
    E("NoseBridge", "Skin", (0.0, -0.088, 1.674), (0.0100, 0.015, 0.027), euler=(math.radians(-8), 0, 0))
    E("NoseTip", "Skin", (0.0, -0.105, 1.643), (0.0165, 0.016, 0.014))
    E("NostrilL", "Skin", (0.0140, -0.095, 1.6355), (0.0105, 0.011, 0.0085))
    E("NostrilR", "Skin", (-0.0140, -0.095, 1.6355), (0.0105, 0.011, 0.0085))

    # ---- ears
    E("EarL", "Skin", (0.080, 0.006, 1.676), (0.010, 0.019, 0.028), euler=(0, 0, math.radians(-10)))
    E("EarR", "Skin", (-0.080, 0.006, 1.676), (0.010, 0.019, 0.028), euler=(0, 0, math.radians(10)))

    # ---- eyes (sclera, iris, pupil, lids)
    for sx, tag in ((1.0, "L"), (-1.0, "R")):
        E("Eye" + tag, "Eyes", (0.030 * sx, -0.0775, 1.6820), (0.0128, 0.0120, 0.0112), segs=20, rings=12)
        E("Iris" + tag, "Iris", (0.030 * sx, -0.0878, 1.6823), (0.0063, 0.0034, 0.0063), segs=14, rings=8)
        E("Pupil" + tag, "Iris", (0.030 * sx, -0.0898, 1.6823), (0.0030, 0.0020, 0.0030), segs=10, rings=6)
        E("LidUp" + tag, "Skin", (0.030 * sx, -0.0800, 1.6915), (0.0160, 0.0105, 0.0052),
          euler=(0, 0, math.radians(-6 * sx)))
        E("LidLow" + tag, "Skin", (0.030 * sx, -0.0775, 1.6730), (0.0145, 0.0080, 0.0034))
        E("Eyebrow" + tag, "Hair", (0.032 * sx, -0.0858, 1.7050), (0.0205, 0.0058, 0.0040),
          euler=(0, math.radians(-9 * sx), 0))

    # ---- mouth
    E("LipUp", "Lips", (0.0, -0.0895, 1.6135), (0.0220, 0.0090, 0.0050))
    E("LipLow", "Lips", (0.0, -0.0875, 1.6060), (0.0180, 0.0100, 0.0060))

    # ---- hair: smooth shell over top / back / sides with a front hairline cut
    def hair_keep(c):
        yr = (c.y - face_y) / hs
        zr = (c.z - z0) / hs
        if yr < -0.030:
            return zr > 1.729
        return zr > 1.655

    E("HairShell", "Hair", (0.0, 0.008, 1.706), (0.088, 0.103, 0.097), segs=32, rings=18,
      cut=hair_keep, thickness=0.011)
    # swept fringe (short textured crop): a few flat locks, kept close to the skull
    E("Fringe1", "Hair", (0.010, -0.072, 1.753), (0.052, 0.024, 0.016), euler=(math.radians(24), 0, math.radians(-8)))
    E("Fringe2", "Hair", (0.046, -0.062, 1.742), (0.024, 0.022, 0.015), euler=(math.radians(18), 0, math.radians(-34)))
    E("Fringe3", "Hair", (-0.036, -0.068, 1.748), (0.034, 0.022, 0.015), euler=(math.radians(20), 0, math.radians(14)))
    E("Fringe4", "Hair", (0.066, -0.042, 1.728), (0.016, 0.030, 0.026), euler=(0, 0, math.radians(-28)))
    E("Fringe5", "Hair", (-0.066, -0.042, 1.728), (0.016, 0.030, 0.026), euler=(0, 0, math.radians(28)))
    # sideburns
    E("SideburnL", "Hair", (0.077, -0.016, 1.672), (0.006, 0.014, 0.026))
    E("SideburnR", "Hair", (-0.077, -0.016, 1.672), (0.006, 0.014, 0.026))
    return objs


# ============================================================================ weights

def clamp01(x):
    return 0.0 if x < 0.0 else (1.0 if x > 1.0 else x)


def torso_w(p):
    z = p.z
    if z <= 1.03:
        return {"Hips": 1.0}
    if z < 1.15:
        t = (z - 1.03) / 0.12
        return {"Hips": 1.0 - t, "Spine": t}
    if z <= 1.22:
        return {"Spine": 1.0}
    if z < 1.32:
        t = (z - 1.22) / 0.10
        return {"Spine": 1.0 - t, "Chest": t}
    return {"Chest": 1.0}


def neck_w(p):
    z = p.z
    if z <= 1.48:
        return {"Chest": 1.0}
    if z < 1.555:
        t = (z - 1.48) / 0.075
        return {"Chest": 1.0 - t, "Neck": t}
    if z < 1.60:
        t = (z - 1.555) / 0.045
        return {"Neck": 1.0 - t, "Head": t}
    return {"Head": 1.0}


def pelvis_w(p):
    if p.z >= 0.93:
        return {"Hips": 1.0}
    t = clamp01((0.93 - p.z) / 0.09)
    side = "LeftUpperLeg" if p.x > 0 else "RightUpperLeg"
    b = 0.45 * t * clamp01(abs(p.x) / 0.09)
    return {"Hips": 1.0 - b, side: b}


def arm_w(side):
    S = side

    def fn(p):
        ax = abs(p.x)
        if ax < 0.225:
            return {S + "Shoulder": 0.5, S + "UpperArm": 0.5}
        if ax < 0.43:
            return {S + "UpperArm": 1.0}
        if ax < 0.54:
            t = (ax - 0.43) / 0.11
            return {S + "UpperArm": 1.0 - t, S + "LowerArm": t}
        if ax < 0.68:
            return {S + "LowerArm": 1.0}
        if ax < 0.76:
            t = (ax - 0.68) / 0.08
            return {S + "LowerArm": 1.0 - t, S + "Hand": t}
        return {S + "Hand": 1.0}
    return fn


def leg_w(side, toe=False):
    S = side

    def fn(p):
        if toe:
            t = clamp01((-p.y - 0.10) / 0.06)
            return {S + "Foot": 1.0 - t, S + "Toes": t}
        z = p.z
        if z >= 0.945:
            return {"Hips": 0.25, S + "UpperLeg": 0.75}
        if z > 0.56:
            return {S + "UpperLeg": 1.0}
        if z > 0.45:
            t = (0.56 - z) / 0.11
            return {S + "UpperLeg": 1.0 - t, S + "LowerLeg": t}
        if z > 0.15:
            return {S + "LowerLeg": 1.0}
        if z > 0.075:
            t = (0.15 - z) / 0.075
            return {S + "LowerLeg": 1.0 - t, S + "Foot": t}
        return {S + "Foot": 1.0}
    return fn


def head_only(_p):
    return {"Head": 1.0}


def chest_only(_p):
    return {"Chest": 1.0}


def assign_weights(ob, fn):
    for v in ob.data.vertices:
        w = fn(v.co)
        tot = sum(w.values())
        if tot <= 0.0:
            w = {"Hips": 1.0}
            tot = 1.0
        for g, ww in w.items():
            if ww <= 0.0:
                continue
            vg = ob.vertex_groups.get(g)
            if vg is None:
                vg = ob.vertex_groups.new(name=g)
            vg.add([v.index], ww / tot, "REPLACE")


# ============================================================================ object utilities

def join_objs(parts, name):
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    ob.data.name = name
    return ob


def reorder_slots(ob, order):
    me = ob.data
    old = list(me.materials)
    used = {}
    idx_map = {}
    new_mats = []
    for nm in order:
        for i, m in enumerate(old):
            base = (m.name if m else "").split(".")[0]
            if base == nm and i not in used:
                used[i] = True
                idx_map[i] = len(new_mats)
                new_mats.append(m)
                break
    for i, m in enumerate(old):
        if i not in used and m is not None:
            idx_map[i] = len(new_mats)
            new_mats.append(m)
    new_idx = [idx_map.get(p.material_index, 0) for p in me.polygons]
    me.materials.clear()
    for m in new_mats:
        me.materials.append(m)
    for p, ni in zip(me.polygons, new_idx):
        p.material_index = ni
    return [m.name for m in me.materials]


def tri_count(ob):
    me = ob.data
    me.calc_loop_triangles()
    return len(me.loop_triangles)


def apply_decimate(ob, max_tris):
    tris = tri_count(ob)
    if tris <= max_tris:
        return tris
    m = ob.modifiers.new("Dec", "DECIMATE")
    m.ratio = max_tris / float(tris)
    m.use_collapse_triangulate = True
    _apply_mod(ob, m.name)
    return tri_count(ob)


def uv_unwrap(ob):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.01)
    bpy.ops.object.mode_set(mode="OBJECT")


# ============================================================================ HERO

HERO_SLOTS = ["Skin", "Hair", "Shirt", "Shirt2", "Pants", "Shoes", "Eyes", "Iris", "Lips"]

HERO_BONES = [
    # name, parent, head, tail
    ("Hips", None, (0.0, 0.0, 0.98), (0.0, 0.0, 1.10)),
    ("Spine", "Hips", (0.0, 0.0, 1.10), (0.0, 0.0, 1.24)),
    ("Chest", "Spine", (0.0, 0.0, 1.24), (0.0, 0.0, 1.46)),
    ("Neck", "Chest", (0.0, 0.0, 1.47), (0.0, 0.0, 1.575)),
    ("Head", "Neck", (0.0, 0.0, 1.575), (0.0, 0.0, 1.80)),
    ("LeftShoulder", "Chest", (0.03, 0.0, 1.43), (0.19, 0.0, 1.428)),
    ("LeftUpperArm", "LeftShoulder", (0.19, 0.0, 1.425), (0.49, 0.0, 1.425)),
    ("LeftLowerArm", "LeftUpperArm", (0.49, 0.0, 1.425), (0.745, 0.0, 1.425)),
    ("LeftHand", "LeftLowerArm", (0.745, 0.0, 1.425), (0.90, 0.0, 1.42)),
    ("RightShoulder", "Chest", (-0.03, 0.0, 1.43), (-0.19, 0.0, 1.428)),
    ("RightUpperArm", "RightShoulder", (-0.19, 0.0, 1.425), (-0.49, 0.0, 1.425)),
    ("RightLowerArm", "RightUpperArm", (-0.49, 0.0, 1.425), (-0.745, 0.0, 1.425)),
    ("RightHand", "RightLowerArm", (-0.745, 0.0, 1.425), (-0.90, 0.0, 1.42)),
    ("LeftUpperLeg", "Hips", (0.095, 0.0, 0.93), (0.095, -0.004, 0.51)),
    ("LeftLowerLeg", "LeftUpperLeg", (0.095, -0.004, 0.51), (0.093, 0.004, 0.095)),
    ("LeftFoot", "LeftLowerLeg", (0.093, 0.004, 0.095), (0.095, -0.115, 0.032)),
    ("LeftToes", "LeftFoot", (0.095, -0.115, 0.032), (0.095, -0.19, 0.022)),
    ("RightUpperLeg", "Hips", (-0.095, 0.0, 0.93), (-0.095, -0.004, 0.51)),
    ("RightLowerLeg", "RightUpperLeg", (-0.095, -0.004, 0.51), (-0.093, 0.004, 0.095)),
    ("RightFoot", "RightLowerLeg", (-0.093, 0.004, 0.095), (-0.095, -0.115, 0.032)),
    ("RightToes", "RightFoot", (-0.095, -0.115, 0.032), (-0.095, -0.19, 0.022)),
]


def build_armature():
    arm = bpy.data.armatures.new("Armature")
    ob = bpy.data.objects.new("Armature", arm)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    ebs = {}
    for name, parent, head, tail in HERO_BONES:
        eb = arm.edit_bones.new(name)
        eb.head = Vector(head)
        eb.tail = Vector(tail)
        eb.roll = 0.0
        if parent:
            eb.parent = ebs[parent]
            eb.use_connect = (eb.head - ebs[parent].tail).length < 1e-4
        ebs[name] = eb
    bpy.ops.object.mode_set(mode="OBJECT")
    return ob


def build_hero():
    reset_scene()
    make_materials("hero")
    parts = []

    def add(ob, wfn):
        assign_weights(ob, wfn)
        parts.append(ob)
        return ob

    # ---------------- head + neck
    for ob in build_head(1.80, 1.0):
        add(ob, head_only)
    add(lathe("Neck", MATS["Skin"],
              [(1.48, 0.0015), (1.485, 0.050), (1.50, 0.052), (1.545, 0.050), (1.575, 0.054),
               (1.595, 0.060), (1.605, 0.0015)], segs=20, sy=0.95, cy=0.008), neck_w)

    # ---------------- torso: tee (full) under an open jacket
    tee_prof = [(0.972, 0.0015), (0.98, 0.134), (0.995, 0.146), (1.03, 0.150), (1.09, 0.155),
                (1.16, 0.170), (1.24, 0.187), (1.32, 0.200), (1.38, 0.205), (1.43, 0.198),
                (1.46, 0.170), (1.485, 0.112), (1.50, 0.068), (1.512, 0.0015)]
    add(lathe("Tee", MATS["Shirt2"], tee_prof, segs=28, sy=0.66), torso_w)

    # jacket radius = tee + 0.028
    jak_prof = [(z, r + 0.028) for (z, r) in tee_prof]
    jak_prof[0] = (0.962, 0.0015)
    jak_prof[-1] = (1.500, 0.0015)
    add(lathe("Jacket", MATS["Shirt"], jak_prof, segs=32, sy=0.68,
              gap_half=math.radians(17.0), thickness=0.013), torso_w)

    # collar / lapels (Chest)
    for sx in (1.0, -1.0):
        d = Vector((-0.040 * sx, -0.060, -0.115))
        c = Vector((0.050 * sx, -0.120, 1.442))
        add(ellipsoid("Lapel", MATS["Shirt"], c, (0.027, 0.013, 0.072), segs=18, rings=10, direction=d), chest_only)
    # raised collar around the neck (open at the front)
    add(lathe("Collar", MATS["Shirt"],
              [(1.462, 0.112), (1.485, 0.100), (1.512, 0.088), (1.532, 0.082)], segs=28,
              sy=0.78, gap_half=math.radians(30.0), thickness=0.014, weld=0.0), chest_only)

    # ---------------- pelvis, belt
    pelv_prof = [(0.855, 0.0015), (0.865, 0.122), (0.885, 0.148), (0.92, 0.162), (0.965, 0.160),
                 (1.00, 0.152), (1.022, 0.144), (1.03, 0.0015)]
    add(lathe("Pelvis", MATS["Pants"], pelv_prof, segs=28, sy=0.70), pelvis_w)
    add(lathe("Belt", MATS["Hair"],
              [(0.995, 0.160), (1.002, 0.164), (1.020, 0.164), (1.028, 0.158)], segs=28,
              sy=0.705, thickness=0.006), torso_w)
    add(ellipsoid("Buckle", MATS["Shoes"], (0.0, -0.115, 1.013), (0.020, 0.007, 0.015), segs=12, rings=6), torso_w)

    # ---------------- arms (T-pose along X); +X = character LEFT
    for sx, side in ((1.0, "Left"), (-1.0, "Right")):
        w = arm_w(side)
        add(ellipsoid("ShoulderCap", MATS["Shirt"], (0.208 * sx, 0.0, 1.425), (0.076, 0.072, 0.072),
                      segs=22, rings=12), w)
        add(capsule("SleeveUpper", MATS["Shirt"], (0.21 * sx, 0.0, 1.425), (0.49 * sx, 0.0, 1.425),
                    0.070, 0.060, segs=20), w)
        add(capsule("SleeveLower", MATS["Shirt"], (0.49 * sx, 0.0, 1.425), (0.715 * sx, 0.0, 1.425),
                    0.060, 0.049, segs=20), w)
        add(ellipsoid("Cuff", MATS["Shirt"], (0.712 * sx, 0.0, 1.425), (0.020, 0.050, 0.050),
                      segs=18, rings=10), w)
        add(capsule("Wrist", MATS["Skin"], (0.72 * sx, 0.0, 1.423), (0.775 * sx, 0.0, 1.421),
                    0.034, 0.031, segs=16), w)
        # palm (flat in Z), fingers, thumb
        add(ellipsoid("Palm", MATS["Skin"], (0.803 * sx, 0.0, 1.420), (0.052, 0.045, 0.017),
                      segs=20, rings=10), w)
        for fy, flen in ((-0.030, 0.060), (-0.010, 0.070), (0.010, 0.066), (0.030, 0.052)):
            add(capsule("Finger", MATS["Skin"], (0.845 * sx, fy, 1.420),
                        ((0.845 + flen) * sx, fy, 1.414), 0.0095, 0.0082, segs=12, rings=2), w)
        add(capsule("Thumb", MATS["Skin"], (0.778 * sx, -0.036, 1.418), (0.820 * sx, -0.080, 1.410),
                    0.0135, 0.0105, segs=12, rings=2), w)

    # ---------------- legs (+X = character LEFT)
    for sx, side in ((1.0, "Left"), (-1.0, "Right")):
        w = leg_w(side)
        add(capsule("Thigh", MATS["Pants"], (0.095 * sx, 0.0, 0.94), (0.096 * sx, -0.006, 0.51),
                    0.091, 0.069, segs=22), w)
        add(capsule("Shin", MATS["Pants"], (0.096 * sx, -0.006, 0.51), (0.093 * sx, 0.004, 0.115),
                    0.069, 0.055, segs=22), w)
        add(ellipsoid("Hem", MATS["Pants"], (0.093 * sx, 0.004, 0.118), (0.059, 0.057, 0.030),
                      segs=18, rings=10), w)
        wf = leg_w(side)
        wt = leg_w(side, toe=True)
        add(ellipsoid("ShoeBody", MATS["Shoes"], (0.095 * sx, -0.035, 0.064), (0.052, 0.126, 0.050),
                      segs=22, rings=12), wf)
        add(ellipsoid("ShoeHeel", MATS["Shoes"], (0.095 * sx, 0.072, 0.068), (0.047, 0.040, 0.048),
                      segs=18, rings=10), wf)
        add(ellipsoid("Sole", MATS["Shoes"],
                      (0.095 * sx, -0.038, 0.021), (0.056, 0.150, 0.021), segs=24, rings=10), wf)
        add(ellipsoid("ToeCap", MATS["Shoes"], (0.095 * sx, -0.126, 0.050), (0.049, 0.060, 0.041),
                      segs=20, rings=12), wt)

    body = join_objs(parts, "V041_Hero_Body")
    slots = reorder_slots(body, HERO_SLOTS)
    tris = tri_count(body)
    log("[hero] before decimate tris=" + str(tris) + " verts=" + str(len(body.data.vertices)))
    tris = apply_decimate(body, 20000)
    log("[hero] after decimate tris=" + str(tris) + " verts=" + str(len(body.data.vertices)) + " slots=" + str(slots))
    uv_unwrap(body)

    # normalize / check weights
    zero = 0
    for v in body.data.vertices:
        tot = sum(g.weight for g in v.groups)
        if tot <= 1e-5:
            zero += 1
    log("[hero] unweighted verts=" + str(zero))

    arm_ob = build_armature()
    body.parent = arm_ob
    mod = body.modifiers.new("Armature", "ARMATURE")
    mod.object = arm_ob
    body.matrix_parent_inverse = Matrix.Identity(4)
    return arm_ob, body, tris


# ============================================================================ PED

PED_SLOTS = {
    "Torso": ["Shirt", "Pants"],
    "Head": ["Skin", "Hair", "Eyes", "Iris", "Lips"],
    "ArmL": ["Shirt", "Skin"],
    "ArmR": ["Shirt", "Skin"],
    "LegL": ["Pants", "Shoes"],
    "LegR": ["Pants", "Shoes"],
}

PED_PIVOTS = {
    "Torso": (0.0, 0.0, 0.86),
    "Head": (0.0, 0.0, 1.50),
    "ArmL": (0.205, 0.0, 1.425),      # character LEFT = Blender +X
    "ArmR": (-0.205, 0.0, 1.425),
    "LegL": (0.095, 0.0, 0.86),
    "LegR": (-0.095, 0.0, 0.86),
}


def build_ped():
    reset_scene()
    make_materials("ped")
    groups = {k: [] for k in ("Torso", "Head", "ArmL", "ArmR", "LegL", "LegR")}

    def add(group, ob):
        groups[group].append(ob)
        return ob

    # ---------------- Torso (world coords, pivot later at z=0.86)
    add("Torso", lathe("HipsPants", MATS["Pants"],
                       [(0.82, 0.0015), (0.835, 0.128), (0.86, 0.148), (0.90, 0.153),
                        (0.93, 0.150), (0.935, 0.0015)], segs=26, sy=0.69))
    shirt_prof = [(0.865, 0.0015), (0.875, 0.128), (0.895, 0.146), (0.96, 0.150), (1.04, 0.148),
                  (1.12, 0.157), (1.22, 0.171), (1.31, 0.181), (1.39, 0.185), (1.435, 0.172),
                  (1.47, 0.124), (1.49, 0.072), (1.50, 0.0015)]
    add("Torso", lathe("ShirtBody", MATS["Shirt"], shirt_prof, segs=28, sy=0.66))
    add("Torso", lathe("Collar", MATS["Shirt"],
                       [(1.455, 0.104), (1.475, 0.092), (1.497, 0.076)], segs=24, sy=0.78,
                       thickness=0.012, weld=0.0))
    for sx in (1.0, -1.0):
        add("Torso", ellipsoid("Shoulder", MATS["Shirt"], (0.188 * sx, 0.0, 1.412),
                               (0.064, 0.062, 0.050), segs=20, rings=10))
    # collar / placket detail on the shirt front
    add("Torso", ellipsoid("Placket", MATS["Shirt"], (0.0, -0.112, 1.28), (0.020, 0.010, 0.150),
                           segs=14, rings=8))

    # ---------------- Head (pivot z=1.50), top at 1.74
    add("Head", lathe("Neck", MATS["Skin"],
                      [(1.42, 0.0015), (1.43, 0.050), (1.47, 0.049), (1.52, 0.050), (1.55, 0.055),
                       (1.575, 0.060), (1.585, 0.0015)], segs=18, sy=0.95, cy=0.006))
    for ob in build_head(1.74, 0.95, detail=0.62):
        add("Head", ob)

    # ---------------- Arms (hanging; character LEFT = +X)
    for sx, tag in ((1.0, "ArmL"), (-1.0, "ArmR")):
        # shoulder ball at the pivot
        add(tag, ellipsoid("ShoulderBall", MATS["Shirt"], (0.205 * sx, 0.0, 1.420),
                           (0.056, 0.059, 0.059), segs=18, rings=10))
        # sleeve: shoulder -> elbow -> cuff (slight elbow bend backward, hand slightly forward)
        add(tag, capsule("SleeveUpper", MATS["Shirt"], (0.205 * sx, 0.0, 1.425),
                         (0.226 * sx, 0.018, 1.225), 0.062, 0.052, segs=18))
        add(tag, capsule("SleeveLower", MATS["Shirt"], (0.226 * sx, 0.018, 1.225),
                         (0.232 * sx, -0.020, 1.095), 0.052, 0.046, segs=18))
        add(tag, ellipsoid("Cuff", MATS["Shirt"], (0.232 * sx, -0.020, 1.092),
                           (0.047, 0.047, 0.020), segs=16, rings=8, euler=(math.radians(12), 0, 0)))
        add(tag, capsule("Forearm", MATS["Skin"], (0.231 * sx, -0.016, 1.10),
                         (0.234 * sx, -0.052, 0.985), 0.040, 0.031, segs=16))
        add(tag, ellipsoid("Palm", MATS["Skin"], (0.235 * sx, -0.058, 0.942),
                           (0.028, 0.044, 0.062), segs=18, rings=10, euler=(math.radians(10), 0, 0)))
        add(tag, ellipsoid("Fingers", MATS["Skin"], (0.235 * sx, -0.068, 0.884),
                           (0.026, 0.040, 0.048), segs=18, rings=10, euler=(math.radians(14), 0, 0)))
        add(tag, ellipsoid("Thumb", MATS["Skin"], (0.207 * sx, -0.090, 0.935),
                           (0.014, 0.019, 0.036), segs=14, rings=8, euler=(math.radians(16), 0, math.radians(-14 * sx))))

    # ---------------- Legs (pivot at hip z=0.86)
    for sx, tag in ((1.0, "LegL"), (-1.0, "LegR")):
        add(tag, capsule("Thigh", MATS["Pants"], (0.095 * sx, 0.0, 0.90), (0.098 * sx, -0.006, 0.50),
                         0.089, 0.066, segs=20))
        add(tag, capsule("Shin", MATS["Pants"], (0.098 * sx, -0.006, 0.50), (0.098 * sx, 0.004, 0.115),
                         0.066, 0.053, segs=20))
        add(tag, ellipsoid("Hem", MATS["Pants"], (0.098 * sx, 0.004, 0.118), (0.057, 0.055, 0.028),
                           segs=18, rings=10))
        add(tag, ellipsoid("ShoeBody", MATS["Shoes"], (0.098 * sx, -0.035, 0.062),
                           (0.050, 0.122, 0.047), segs=20, rings=10))
        add(tag, ellipsoid("ShoeToe", MATS["Shoes"], (0.098 * sx, -0.120, 0.046),
                           (0.047, 0.060, 0.040), segs=18, rings=10))
        add(tag, ellipsoid("Sole", MATS["Shoes"], (0.098 * sx, -0.038, 0.019),
                           (0.054, 0.142, 0.019), segs=22, rings=10))

    caps = {"Torso": 1900, "Head": 5200, "ArmL": 1800, "ArmR": 1800, "LegL": 1700, "LegR": 1700}
    out_objs = []
    for gname, pivot in PED_PIVOTS.items():
        ob = join_objs(groups[gname], gname)
        tris = tri_count(ob)
        tris = apply_decimate(ob, caps[gname])
        slots = reorder_slots(ob, PED_SLOTS[gname])
        log("[ped] " + gname + " tris=" + str(tris) + " slots=" + str(slots))
        pv = Vector(pivot)
        uv_unwrap(ob)
        for v in ob.data.vertices:
            v.co -= pv
        ob.data.update()
        ob.location = pv
        out_objs.append(ob)

    total = sum(tri_count(o) for o in out_objs)
    log("[ped] total tris=" + str(total))
    return out_objs, total


# ============================================================================ export / verify / render

def export_fbx(filepath, objs, skinned=False):
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    kw = dict(
        use_selection=True,
        axis_forward="-Z",
        axis_up="Y",
        global_scale=1.0,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=False,
        object_types={"ARMATURE", "MESH"} if skinned else {"MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        use_custom_props=False,
        path_mode="AUTO",
        embed_textures=False,
        use_armature_deform_only=False,
        armature_nodetype="NULL",
    )
    bpy.ops.export_scene.fbx(filepath=filepath, **kw)
    return filepath


def roundtrip(path, label):
    reset_scene()
    bpy.ops.import_scene.fbx(filepath=path)
    log("---- roundtrip " + label + " (" + str(os.path.getsize(path)) + " bytes)")
    for o in bpy.data.objects:
        l = o.location
        line = "  obj=" + o.name + " type=" + o.type + " loc=(" + ("%.3f,%.3f,%.3f" % (l.x, l.y, l.z)) + ")"
        if o.type == "MESH":
            me = o.data
            tris = sum(len(p.vertices) - 2 for p in me.polygons)
            dims = o.dimensions
            slots = [m.name if m else "None" for m in me.materials]
            hist = {}
            for p in me.polygons:
                nm = slots[p.material_index] if p.material_index < len(slots) else "?"
                hist[nm] = hist.get(nm, 0) + 1
            line += " tris=" + str(tris) + " verts=" + str(len(me.vertices)) + " mats=" + str(slots) + \
                    " dims=(" + ("%.3f,%.3f,%.3f" % (dims.x, dims.y, dims.z)) + ")" + \
                    " vgroups=" + str(len(o.vertex_groups)) + " uvs=" + str(len(me.uv_layers)) + \
                    " polysPerSlot=" + str(hist)
            log(line)
            # world bbox
            lo = Vector((1e9, 1e9, 1e9))
            hi = Vector((-1e9, -1e9, -1e9))
            for v in me.vertices:
                w = o.matrix_world @ v.co
                lo = Vector((min(lo.x, w.x), min(lo.y, w.y), min(lo.z, w.z)))
                hi = Vector((max(hi.x, w.x), max(hi.y, w.y), max(hi.z, w.z)))
            log("    bbox=(" + ("%.3f,%.3f,%.3f" % (lo.x, lo.y, lo.z)) + ")..(" + ("%.3f,%.3f,%.3f" % (hi.x, hi.y, hi.z)) + ")")
        elif o.type == "ARMATURE":
            bones = o.data.bones
            log("  armature bones=" + str(len(bones)))
            for b in sorted(bones, key=lambda x: x.name):
                log("    bone=" + b.name + " parent=" + (b.parent.name if b.parent else "-") +
                    " head=(%.3f,%.3f,%.3f)" % (b.head_local.x, b.head_local.y, b.head_local.z))


# ---------------------------------------------------------------- preview rendering

def setup_render():
    sc = bpy.context.scene
    engine = None
    for cand in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "BLENDER_WORKBENCH"):
        try:
            sc.render.engine = cand
            engine = cand
            break
        except Exception:
            continue
    log("[render] engine=" + str(engine))
    sc.render.resolution_x = 800
    sc.render.resolution_y = 800
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = "PNG"
    try:
        sc.view_settings.view_transform = "Standard"
    except Exception:
        pass
    # world
    w = bpy.data.worlds.new("PreviewWorld")
    sc.world = w
    w.use_nodes = True
    bg = None
    for n in w.node_tree.nodes:
        if n.type == "BACKGROUND":
            bg = n
    if bg is not None:
        bg.inputs[0].default_value = (0.30, 0.34, 0.40, 1.0)
        bg.inputs[1].default_value = 1.0
    # lights
    def sun(name, dir_from, energy, col=(1, 1, 1)):
        ld = bpy.data.lights.new(name, "SUN")
        ld.energy = energy
        ld.color = col
        lo = bpy.data.objects.new(name, ld)
        bpy.context.collection.objects.link(lo)
        d = (-Vector(dir_from)).normalized()
        lo.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
        return lo

    sun("Key", (-2.5, -3.5, 4.0), 3.2, (1.0, 0.96, 0.90))
    sun("Fill", (3.0, -2.0, 2.0), 1.2, (0.82, 0.90, 1.0))
    sun("Rim", (0.5, 4.0, 3.0), 1.6, (1.0, 0.95, 0.95))
    # camera
    cd = bpy.data.cameras.new("PreviewCam")
    cam = bpy.data.objects.new("PreviewCam", cd)
    bpy.context.collection.objects.link(cam)
    sc.camera = cam
    return cam


def shoot(cam, name, pos, look, lens=50.0, ortho=None):
    cam.location = Vector(pos)
    d = (Vector(look) - Vector(pos)).normalized()
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens
    if ortho is not None:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    else:
        cam.data.type = "PERSP"
    path = os.path.join(REPORT_DIR, name + ".png").replace("\\", "/")
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    log("[render] " + name + " exists=" + str(os.path.exists(path)) + " bytes=" + str(os.path.getsize(path) if os.path.exists(path) else 0))
    return path


def render_hero_previews(cam):
    shoot(cam, "v041_char_hero_front", (0.0, -4.3, 1.0), (0.0, 0.0, 0.94), 50.0)
    shoot(cam, "v041_char_hero_side", (4.3, 0.0, 1.0), (0.0, 0.0, 0.94), 50.0)
    shoot(cam, "v041_char_hero_back", (1.9, 3.7, 1.75), (0.0, 0.0, 0.95), 50.0)
    shoot(cam, "v041_char_hero_face", (0.28, -1.05, 1.70), (0.0, -0.03, 1.665), 62.0)
    shoot(cam, "v041_char_hero_face_front", (0.0, -1.10, 1.672), (0.0, 0.0, 1.664), 62.0)
    # closer 2 m gameplay-like shot (camera 2.2 m away at eye height)
    shoot(cam, "v041_char_hero_2m", (0.5, -2.6, 1.45), (0.0, 0.0, 1.15), 40.0)


def render_ped_previews(cam):
    shoot(cam, "v041_char_ped_front", (0.0, -4.2, 0.96), (0.0, 0.0, 0.88), 50.0)
    shoot(cam, "v041_char_ped_side", (4.2, 0.0, 0.96), (0.0, 0.0, 0.88), 50.0)
    shoot(cam, "v041_char_ped_face", (0.24, -1.02, 1.60), (0.0, -0.03, 1.60), 62.0)
    shoot(cam, "v041_char_ped_back34", (-1.8, 3.5, 1.65), (0.0, 0.0, 0.92), 50.0)


# ============================================================================ main

def main():
    os.makedirs(REPORT_DIR, exist_ok=True)
    os.makedirs(OUT_DIR, exist_ok=True)
    hero_fbx = OUT_DIR + "/V041_Hero.fbx"
    ped_fbx = OUT_DIR + "/V041_Ped.fbx"

    # ---------------- hero
    arm_ob, body, tris = build_hero()
    cam = setup_render()
    render_hero_previews(cam)
    # pose test
    bpy.context.view_layer.objects.active = arm_ob
    arm_ob.select_set(True)
    bpy.ops.object.mode_set(mode="POSE")
    pb = arm_ob.pose.bones
    for bn, eul in (("LeftUpperArm", (0, 0, math.radians(-55))), ("LeftLowerArm", (0, 0, math.radians(-35))),
                    ("RightUpperArm", (0, 0, math.radians(40))), ("LeftUpperLeg", (math.radians(38), 0, 0)),
                    ("LeftLowerLeg", (math.radians(-30), 0, 0)), ("Spine", (0, math.radians(12), 0)),
                    ("Head", (0, 0, math.radians(-20)))):
        pb[bn].rotation_mode = "XYZ"
        pb[bn].rotation_euler = eul
    bpy.context.view_layer.update()
    shoot(cam, "v041_char_hero_pose", (1.6, -3.9, 1.25), (0.0, 0.0, 0.98), 46.0)
    for b in arm_ob.pose.bones:
        b.rotation_mode = "XYZ"
        b.rotation_euler = (0, 0, 0)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()

    export_fbx(hero_fbx, [arm_ob, body], skinned=True)
    log("[hero] exported " + hero_fbx + " bytes=" + str(os.path.getsize(hero_fbx)))
    bpy.data.objects.remove(cam, do_unlink=True)
    roundtrip(hero_fbx, "HERO")

    # ---------------- ped
    ped_objs, ped_tris = build_ped()
    cam = setup_render()
    render_ped_previews(cam)
    export_fbx(ped_fbx, ped_objs, skinned=False)
    log("[ped] exported " + ped_fbx + " bytes=" + str(os.path.getsize(ped_fbx)))
    roundtrip(ped_fbx, "PED")

    with open(REPORT_PATH, "w", encoding="utf-8") as f:
        f.write("\n".join(REPORT) + "\n")
    print("REPORT WRITTEN", REPORT_PATH)


if __name__ == "__main__":
    main()
