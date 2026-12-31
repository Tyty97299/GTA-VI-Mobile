"""v0.4.1 moored fishing trawler (procedural, Blender 5.3 headless).

Run:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --python Tools/Blender/build_v041_boat.py

Outputs:
  Assets/ViceCity/V041/Models/V041_FishingBoat.fbx  (one mesh object "Boat", multiple material slots)
  Tools/Blender/reports/v041_boat_*.png
  Tools/Blender/reports/v041_boat_report.txt

Coordinates (Blender): bow = -Y, up = +Z, origin at the waterline centre (z = 0 is the waterline).
"""
import os
import sys
import math
import bpy
import bmesh
from mathutils import Vector, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bl_common as C  # noqa: E402

PROJECT = C.PROJECT
OUT = os.path.join(PROJECT, "Assets", "ViceCity", "V041", "Models", "V041_FishingBoat.fbx").replace("\\", "/")
REP = C.REPORT_DIR
PI = math.pi

MAT_DEFS = {
    "Boat_Hull":   ((0.72, 0.74, 0.74), 0.0, 0.42),
    "Boat_Bottom": ((0.22, 0.035, 0.03), 0.0, 0.55),
    "Boat_Deck":   ((0.42, 0.30, 0.17), 0.0, 0.80),
    "Boat_Cabin":  ((0.74, 0.72, 0.64), 0.0, 0.45),
    "Boat_Trim":   ((0.025, 0.06, 0.16), 0.1, 0.40),
    "Boat_Window": ((0.015, 0.03, 0.045), 0.4, 0.05),
    "Boat_Plastic": ((0.028, 0.028, 0.032), 0.0, 0.80),
    "Boat_Rope":   ((0.50, 0.39, 0.21), 0.0, 0.85),
    "Boat_Crate":  ((0.06, 0.26, 0.52), 0.0, 0.50),
}
MAT_ORDER = ["Boat_Hull", "Boat_Bottom", "Boat_Deck", "Boat_Cabin", "Boat_Trim", "Boat_Window",
             "Boat_Plastic", "Boat_Rope", "Boat_Crate"]
MATS = {}


def build_materials():
    for name, (col, metal, rough) in MAT_DEFS.items():
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        b = m.node_tree.nodes.get("Principled BSDF")
        b.inputs["Base Color"].default_value = (*col, 1.0)
        b.inputs["Metallic"].default_value = metal
        b.inputs["Roughness"].default_value = rough
        m.diffuse_color = (*col, 1.0)
        MATS[name] = m


# ----------------------------------------------------------------------------- primitives
def new_obj(name, verts, faces, mat, smooth=True, recalc=False):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], [tuple(f) for f in faces])
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.append(MATS[mat])
    for p in me.polygons:
        p.use_smooth = smooth
    if recalc:
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.to_mesh(me)
        bm.free()
        me.update()
    return ob


def rot_pts(pts, rot, center=(0, 0, 0)):
    if rot is None:
        return pts
    m = Euler(rot, "XYZ").to_matrix()
    c = Vector(center)
    return [c + m @ (Vector(p) - c) for p in pts]


def box(name, center, size, mat, rot=None, smooth=False):
    sx, sy, sz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
    v = [(-sx, -sy, -sz), (sx, -sy, -sz), (sx, sy, -sz), (-sx, sy, -sz),
         (-sx, -sy, sz), (sx, -sy, sz), (sx, sy, sz), (-sx, sy, sz)]
    v = [Vector(p) + Vector(center) for p in v]
    v = rot_pts(v, rot, center)
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return new_obj(name, v, f, mat, smooth=smooth)


def cyl(name, center, radius, depth, axis, mat, seg=20, radius2=None, rot=None, smooth=True):
    r2 = radius if radius2 is None else radius2
    h = depth * 0.5
    v, f = [], []
    for side, r in ((-h, radius), (h, r2)):
        for j in range(seg):
            a = 2 * PI * j / seg
            v.append((side, r * math.cos(a), r * math.sin(a)))
    for j in range(seg):
        a, b = j, (j + 1) % seg
        f.append((a, b, seg + b, seg + a))
    v.append((-h, 0, 0)); v.append((h, 0, 0))
    c0, c1 = 2 * seg, 2 * seg + 1
    for j in range(seg):
        a, b = j, (j + 1) % seg
        f.append((c0, b, a)); f.append((c1, seg + a, seg + b))
    if axis == "Y":
        v = [(p[1], -p[0], p[2]) for p in v]
    elif axis == "Z":
        v = [(p[1], p[2], p[0]) for p in v]
    v = rot_pts([Vector(p) for p in v], rot, (0, 0, 0))
    v = [p + Vector(center) for p in v]
    return new_obj(name, v, f, mat, smooth=smooth, recalc=True)


def loft(name, rings, mat, cap_start=True, cap_end=True, smooth=True, closed=True):
    v, f = [], []
    n = len(rings[0])
    for ring in rings:
        for p in ring:
            v.append(Vector(p))
    for i in range(len(rings) - 1):
        for j in range(n if closed else n - 1):
            a = i * n + j
            b = i * n + (j + 1) % n
            c = (i + 1) * n + (j + 1) % n
            d = (i + 1) * n + j
            f.append((a, b, c, d))
    if cap_start:
        c = sum((Vector(p) for p in rings[0]), Vector((0, 0, 0))) / n
        ci = len(v); v.append(c)
        for j in range(n if closed else n - 1):
            f.append((ci, (j + 1) % n, j))
    if cap_end:
        c = sum((Vector(p) for p in rings[-1]), Vector((0, 0, 0))) / n
        ci = len(v); v.append(c)
        base = (len(rings) - 1) * n
        for j in range(n if closed else n - 1):
            f.append((ci, base + j, base + (j + 1) % n))
    return new_obj(name, v, f, mat, smooth=smooth, recalc=True)


def sheet(name, rows, mat, outward):
    ny, nu = len(rows), len(rows[0])
    v = [Vector(p) for row in rows for p in row]
    f = []
    for i in range(ny - 1):
        for j in range(nu - 1):
            a = i * nu + j
            b = i * nu + j + 1
            c = (i + 1) * nu + j + 1
            d = (i + 1) * nu + j
            f.append((a, b, c, d))
    ob = new_obj(name, v, f, mat, smooth=True)
    me = ob.data
    p0 = Vector(rows[0][0])
    out = outward(p0) if callable(outward) else Vector(outward)
    if me.polygons[0].normal.dot(out) < 0:
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
        bm.to_mesh(me)
        bm.free()
        me.update()
    return ob


def torus(name, center, major, minor, mat, rot=(0, 0, 0), seg=20, ring=10):
    v, f = [], []
    for i in range(seg):
        a = 2 * PI * i / seg
        for j in range(ring):
            b = 2 * PI * j / ring
            r = major + minor * math.cos(b)
            v.append((r * math.cos(a), r * math.sin(a), minor * math.sin(b)))
    for i in range(seg):
        for j in range(ring):
            a = i * ring + j
            b = i * ring + (j + 1) % ring
            c = ((i + 1) % seg) * ring + (j + 1) % ring
            d = ((i + 1) % seg) * ring + j
            f.append((a, b, c, d))
    v = rot_pts([Vector(p) for p in v], rot, (0, 0, 0))
    v = [p + Vector(center) for p in v]
    return new_obj(name, v, f, mat, smooth=True, recalc=True)


# ----------------------------------------------------------------------------- hull shape
# y, half beam, keel z, sheer z
ST = [(-6.00, 0.06, -0.50, 1.02), (-5.60, 0.42, -0.80, 0.95), (-4.90, 0.86, -1.05, 0.86),
      (-4.00, 1.24, -1.25, 0.76), (-2.80, 1.56, -1.36, 0.67), (-1.40, 1.74, -1.40, 0.61),
      (0.00, 1.80, -1.40, 0.58), (1.60, 1.80, -1.38, 0.56), (3.20, 1.76, -1.32, 0.55),
      (4.60, 1.68, -1.18, 0.57), (5.60, 1.58, -1.00, 0.63), (6.00, 1.52, -0.90, 0.67)]


def tab(table, y):
    if y <= table[0][0]:
        return table[0][1:]
    if y >= table[-1][0]:
        return table[-1][1:]
    for i in range(len(table) - 1):
        y0 = table[i][0]
        y1 = table[i + 1][0]
        if y0 <= y <= y1:
            t = (y - y0) / (y1 - y0)
            t = t * t * (3 - 2 * t)
            return tuple(a + (b - a) * t for a, b in zip(table[i][1:], table[i + 1][1:]))
    return table[-1][1:]


def hull_w(y):
    return tab(ST, y)[0]


def hull_z(y, t):
    w, zb, zs = tab(ST, y)
    return zb + (zs - zb) * (t ** 1.35)


def half_x(y, t):
    w, zb, zs = tab(ST, y)
    return w * (math.sin(t * PI * 0.5) ** 0.85)


def build_hull():
    ys = [-6.0 + 12.0 * i / 40 for i in range(41)]
    ts = [0.0, 0.07, 0.15, 0.25, 0.36, 0.48, 0.60, 0.72, 0.84, 1.0]
    rings = []
    for y in ys:
        ring = []
        # starboard side keel -> sheer
        for t in ts:
            ring.append((half_x(y, t), y, hull_z(y, t)))
        # deck edge back to port sheer -> keel (top is capped by deck sheet later; close it for a solid hull)
        for t in reversed(ts[1:-1]):
            ring.append((-half_x(y, t), y, hull_z(y, t)))
        rings.append(ring)
    hull = loft("HullTemp", rings, "Boat_Hull", cap_start=True, cap_end=True)
    # paint antifouling red below z = -0.12
    me = hull.data
    me.materials.append(MATS["Boat_Bottom"])
    for p in me.polygons:
        c = p.center
        if c.z < -0.12 and abs(c.x) > 0.01:
            p.material_index = 1
    me.update()
    return hull


def build_boat():
    parts = [build_hull()]

    # ---- deck (flat sheet just below the sheer line)
    rows = []
    for i in range(33):
        y = -5.92 + 11.92 * i / 32
        w, zb, zs = tab(ST, y)
        wd = max(0.02, w - 0.10)
        z = zs - 0.035
        rows.append([(-wd, y, z), (-wd * 0.5, y, z + 0.01), (0, y, z + 0.012), (wd * 0.5, y, z + 0.01), (wd, y, z)])
    parts.append(sheet("Deck", rows, "Boat_Deck", Vector((0, 0, 1))))

    # ---- gunwale / rub rail (navy) around the sheer
    for sx in (1, -1):
        rings = []
        for i in range(33):
            y = -5.98 + 11.98 * i / 32
            w, zb, zs = tab(ST, y)
            x0 = sx * (w - 0.09)
            x1 = sx * (w + 0.035)
            z0 = zs - 0.055
            z1 = zs + 0.085
            rings.append([(x0, y, z0), (x1, y, z0 + 0.01), (x1, y, z1 - 0.02), (x0, y, z1)])
        parts.append(loft("Gunwale", rings, "Boat_Trim", cap_start=True, cap_end=True))

    # ---- stern bulwark (transom top rail)
    parts.append(box("SternRail", (0, 5.96, 0.76), (2.94, 0.10, 0.20), "Boat_Trim", smooth=True))

    # ---- wheelhouse (cabin) with raked front, z from deck to roof
    y0, y1 = -2.55, -0.35
    zb = 0.60
    zt = 2.72
    hw_b, hw_t = 0.98, 0.88
    # front face raked: base at y0, top at y0 + 0.42
    rings = []
    # ring: (x, y, z) 8 corners -> build as loft of 3 z-levels
    levels = [(zb, y0, hw_b), (1.55, y0 + 0.26, hw_b - 0.02), (zt, y0 + 0.42, hw_t)]
    lv = []
    for (z, yf, hw) in levels:
        yr = y1 + (0.0 if z < zt else 0.06)
        lv.append([(-hw, yf, z), (hw, yf, z), (hw, yr, z), (-hw, yr, z)])
    cab = loft("CabinTemp", lv, "Boat_Cabin", cap_start=True, cap_end=True)
    parts.append(cab)
    # roof slab with overhang
    parts.append(box("Roof", (0, (y0 + 0.42 + y1 + 0.06) * 0.5, zt + 0.05), (hw_t * 2 + 0.24, (y1 + 0.06 - (y0 + 0.42)) + 0.30, 0.10), "Boat_Cabin", smooth=True))
    parts.append(box("RoofTrim", (0, (y0 + 0.42 + y1 + 0.06) * 0.5, zt + 0.005), (hw_t * 2 + 0.26, (y1 + 0.06 - (y0 + 0.42)) + 0.32, 0.05), "Boat_Trim", smooth=True))

    # windows: front (raked plane), sides, back
    # front window as a slightly proud quad angled like the front face
    def front_plane_pt(u, z):
        # u in -1..1 across, z height; plane passes through (y0, zb) and (y0+0.42, zt)
        yf = y0 + (z - zb) / (zt - zb) * 0.42
        hw = hw_b + (hw_t - hw_b) * (z - zb) / (zt - zb)
        return (u * hw * 0.80, yf - 0.012, z)

    rows = []
    for i in range(9):
        z = 1.78 + (2.50 - 1.78) * i / 8
        rows.append([front_plane_pt(-1 + 2 * j / 10, z) for j in range(11)])
    parts.append(sheet("Windshield", rows, "Boat_Window", Vector((0, -1, 0.3))))
    # front window mullions (trim)
    for u in (-0.34, 0.34):
        rows = []
        for i in range(3):
            z = 1.78 + (2.50 - 1.78) * i / 2
            p = front_plane_pt(u, z)
            rows.append([(p[0] - 0.035, p[1] - 0.018, z), (p[0] + 0.035, p[1] - 0.018, z)])
        parts.append(sheet("Mullion", rows, "Boat_Trim", Vector((0, -1, 0))))
    # side windows (left/right) — two panes each
    for sx in (1, -1):
        for (wy0, wy1) in ((-2.02, -1.18), (-1.02, -0.50)):
            rows = []
            for i in range(3):
                z = 1.82 + (2.42 - 1.82) * i / 2
                hw = (hw_b - 0.02) + (hw_t - (hw_b - 0.02)) * (z - 1.55) / (zt - 1.55)
                rows.append([(sx * (hw + 0.014), wy0, z), (sx * (hw + 0.014), wy1, z)])
            parts.append(sheet("SideWindow", rows, "Boat_Window", Vector((sx, 0, 0))))
        # cabin door outline + handle on the port side
        parts.append(box("CabDoor", (sx * (hw_b + 0.012), -0.80, 1.30), (0.02, 0.46, 1.25), "Boat_Cabin", smooth=False))
        parts.append(box("CabDoorWin", (sx * (hw_b + 0.024), -0.86, 1.72), (0.014, 0.26, 0.30), "Boat_Window"))
        parts.append(box("CabDoorHandle", (sx * (hw_b + 0.030), -0.62, 1.28), (0.03, 0.06, 0.04), "Boat_Trim"))
    # back wall window
    parts.append(box("BackWindow", (0, y1 + 0.072, 2.05), (0.90, 0.02, 0.44), "Boat_Window"))
    # life ring on the cabin side
    parts.append(torus("LifeRing", (hw_b + 0.09, -1.60, 1.85), 0.20, 0.075, "Boat_Rope", rot=(0, PI * 0.5, 0)))
    # cabin base plinth
    parts.append(box("CabPlinth", (0, (y0 + y1) * 0.5, 0.885), (2.04, y1 - y0 + 0.10, 0.55), "Boat_Cabin", smooth=True))

    # ---- mast, boom, radar, exhaust
    parts.append(cyl("Mast", (0, -1.05, 3.42), 0.055, 1.30, "Z", "Boat_Trim", seg=12))
    parts.append(cyl("MastBase", (0, -1.05, 2.82), 0.13, 0.14, "Z", "Boat_Trim", seg=12))
    parts.append(box("Yard", (0, -1.05, 3.86), (1.30, 0.045, 0.05), "Boat_Trim"))
    parts.append(cyl("Boom", (0, -0.15, 3.10), 0.045, 2.10, "Y", "Boat_Trim", seg=10, rot=(-0.38, 0, 0)))
    parts.append(box("Radar", (0, -1.05, 3.28), (0.62, 0.16, 0.09), "Boat_Cabin", smooth=True))
    parts.append(cyl("Exhaust", (0, 0.05, 3.00), 0.09, 0.72, "Z", "Boat_Trim", seg=14))
    parts.append(cyl("NavLight", (0, -1.05, 4.10), 0.045, 0.07, "Z", "Boat_Rope", seg=10))

    # ---- foredeck gear: hatch, winch, bow rail
    parts.append(box("ForeHatch", (0, -3.55, 0.78), (0.86, 0.80, 0.10), "Boat_Cabin", rot=(-0.14, 0, 0), smooth=True))
    parts.append(cyl("WinchDrum", (0, -4.30, 0.86), 0.14, 0.26, "X", "Boat_Trim", seg=16))
    parts.append(box("WinchBase", (0, -4.30, 0.72), (0.44, 0.34, 0.22), "Boat_Trim"))
    # bow rail (two side rails + front hoop)
    for sx in (1, -1):
        parts.append(cyl("BowRail", (sx * 0.68, -4.95, 1.02), 0.028, 2.0, "Y", "Boat_Trim", seg=8, rot=(-0.12, 0, 0)))
        for py in (-5.75, -4.10):
            w = hull_w(py)
            parts.append(cyl("Stanchion", (sx * (w - 0.14), py, 0.92 if py < -5.0 else 0.82), 0.022, 0.42, "Z", "Boat_Trim", seg=8))
    parts.append(cyl("BowPulpit", (0, -5.86, 1.06), 0.028, 0.62, "X", "Boat_Trim", seg=8))

    # ---- deck cargo: fish crates + boxes on the working deck aft of the cabin
    crates = [
        ((0.42, 1.30, 0.86), (0.78, 0.56, 0.42), 0.06, "Boat_Crate"),
        ((0.46, 1.32, 1.30), (0.74, 0.54, 0.40), -0.05, "Boat_Crate"),
        ((-0.30, 1.42, 0.86), (0.78, 0.56, 0.42), -0.10, "Boat_Cabin"),
        ((-0.28, 1.40, 1.30), (0.72, 0.52, 0.40), 0.04, "Boat_Crate"),
        ((0.78, 2.60, 0.84), (0.70, 0.86, 0.52), 0.02, "Boat_Deck"),
        ((-0.82, 2.90, 0.84), (0.72, 0.60, 0.44), 0.12, "Boat_Crate"),
        ((-0.84, 2.88, 1.28), (0.68, 0.58, 0.42), -0.06, "Boat_Cabin"),
        ((0.10, 4.20, 0.82), (1.70, 0.66, 0.50), 0.03, "Boat_Cabin"),
        ((0.10, 4.20, 1.34), (1.40, 0.56, 0.48), -0.04, "Boat_Deck"),
    ]
    for c, sz, rz, mat in crates:
        parts.append(box("Crate", c, sz, mat, rot=(0, 0, rz), smooth=True))
    # rope coils on deck
    parts.append(torus("RopeCoil", (0.20, 3.30, 0.70), 0.24, 0.065, "Boat_Rope"))
    parts.append(torus("RopeCoil2", (0.20, 3.30, 0.80), 0.19, 0.06, "Boat_Rope"))

    # ---- tyre fenders on both sides (hanging at the waterline)
    for sx in (1, -1):
        for fy in (-2.30, -0.50, 1.30, 3.10, 4.60):
            w = hull_w(fy)
            fz = 0.02
            x = sx * (w + 0.10)
            parts.append(torus("Fender", (x, fy, fz), 0.20, 0.105, "Boat_Plastic", rot=(0, PI * 0.5, 0)))
            parts.append(cyl("FenderRope", (sx * (w + 0.05), fy, fz + 0.46), 0.014, 0.52, "Z", "Boat_Rope", seg=6))

    # ---- name boards on the bow quarters
    for sx in (1, -1):
        parts.append(box("NameBoard", (sx * (hull_w(-3.9) + 0.03), -3.90, 0.66), (0.03, 1.05, 0.24), "Boat_Trim", smooth=True))
        parts.append(box("NameBoardIn", (sx * (hull_w(-3.9) + 0.045), -3.90, 0.66), (0.02, 0.95, 0.17), "Boat_Cabin"))
    return parts


def join_objects(parts, name, order):
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    ob.data.name = name
    me = ob.data
    slot_names = []
    for m in me.materials:
        base = m.name.split(".")[0]
        if base not in slot_names:
            slot_names.append(base)
    old_to_new = [order.index(nm) if nm in order else 0 for nm in slot_names]
    idx = [old_to_new[p.material_index] for p in me.polygons]
    me.materials.clear()
    for nm in order:
        me.materials.append(MATS[nm])
    for p, ii in zip(me.polygons, idx):
        p.material_index = ii
    me.update()
    return ob


def setup_preview():
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 28
    sc.cycles.use_denoising = True
    sc.render.resolution_x = 980
    sc.render.resolution_y = 620
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.exposure = 0.15
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.36, 0.50, 0.72, 1.0)
    bg.inputs[1].default_value = 0.8
    sc.world = world
    sd = bpy.data.lights.new("Sun", "SUN")
    sd.energy = 4.0
    sd.color = (1.0, 0.78, 0.55)
    sun = bpy.data.objects.new("Sun", sd)
    sc.collection.objects.link(sun)
    sun.rotation_euler = Euler((math.radians(62), 0, math.radians(35)), "XYZ")
    ad = bpy.data.lights.new("Fill", "AREA")
    ad.energy = 700
    ad.size = 9.0
    ad.color = (0.65, 0.78, 1.0)
    fill = bpy.data.objects.new("Fill", ad)
    sc.collection.objects.link(fill)
    fill.location = (-8, -7, 6)
    fill.rotation_euler = (Vector((0, 0, 1.0)) - Vector(fill.location)).to_track_quat("-Z", "Y").to_euler()
    # water plane at z = 0
    wm = bpy.data.materials.new("WaterMat")
    wm.use_nodes = True
    b = wm.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.04, 0.17, 0.22, 1.0)
    b.inputs["Roughness"].default_value = 0.12
    b.inputs["Metallic"].default_value = 0.3
    me = bpy.data.meshes.new("Water")
    me.from_pydata([(-60, -60, -0.02), (60, -60, -0.02), (60, 60, -0.02), (-60, 60, -0.02)], [], [(0, 1, 2, 3)])
    wo = bpy.data.objects.new("Water", me)
    sc.collection.objects.link(wo)
    me.materials.append(wm)


def render_views(views):
    sc = bpy.context.scene
    cd = bpy.data.cameras.new("Cam")
    cd.clip_start = 0.05
    cd.clip_end = 300
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    for name, loc, target, lens in views:
        cd.lens = lens
        cam.location = Vector(loc)
        cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(REP, name)
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath, flush=True)


def verify_roundtrip(fbx_path):
    lines = []
    C.reset_scene()
    objs = C.import_fbx(fbx_path)
    meshes = [o for o in objs if o.type == "MESH"]
    lines.append("FBX round-trip: " + C.rel(fbx_path))
    lines.append("objects: " + ", ".join(sorted(o.name for o in meshes)))
    for o in sorted(meshes, key=lambda x: x.name):
        me = o.data
        me.calc_loop_triangles()
        tris = len(me.loop_triangles)
        lo, hi = C.world_bbox([o], evaluated=False)
        mats = [m.name.split(".")[0] for m in me.materials]
        lines.append("  %-6s tris=%-6d verts=%-6d mats=%s" % (o.name, tris, len(me.vertices), ",".join(mats)))
        lines.append("         bbox=(%.3f, %.3f, %.3f)..(%.3f, %.3f, %.3f)  size=(%.2f, %.2f, %.2f)" % (
            lo.x, lo.y, lo.z, hi.x, hi.y, hi.z, hi.x - lo.x, hi.y - lo.y, hi.z - lo.z))
        cnt = {}
        for p in me.polygons:
            nm = me.materials[p.material_index].name.split(".")[0]
            cnt[nm] = cnt.get(nm, 0) + 1
        lines.append("         polys per material: " + ", ".join("%s=%d" % (k, cnt[k]) for k in MAT_ORDER if k in cnt))
    return lines


def main():
    C.reset_scene()
    build_materials()
    parts = build_boat()
    boat = join_objects(parts, "Boat", MAT_ORDER)
    bm = bmesh.new()
    bm.from_mesh(boat.data)
    ang = math.radians(40)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = (len(e.link_faces) != 2) or (e.calc_face_angle(0.0) < ang)
    bm.to_mesh(boat.data)
    bm.free()
    boat.data.update()
    C.add_weighted_normal(boat, mode="FACE_AREA", weight=50)

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    C.export_fbx(OUT, [boat])
    print("EXPORTED", OUT, flush=True)
    rt = verify_roundtrip(OUT)

    # previews
    C.reset_scene()
    build_materials()
    objs = [o for o in C.import_fbx(OUT) if o.type == "MESH"]
    for o in objs:
        for i, m in enumerate(list(o.data.materials)):
            base = m.name.split(".")[0]
            if base in MATS:
                o.data.materials[i] = MATS[base]
    setup_preview()
    render_views([
        ("v041_boat_side.png", (15.5, -2.0, 2.6), (0.0, 0.0, 0.9), 55),
        ("v041_boat_34.png", (9.5, -11.5, 4.6), (0.0, 0.0, 0.8), 50),
    ])
    rt = verify_roundtrip(OUT)

    report = ["v0.4.1 fishing boat (V041_FishingBoat) - Blender %s" % bpy.app.version_string,
              "convention: Blender bow=-Y, up=+Z, origin at waterline centre; Unity bow=+Z, up=+Y",
              "material slot order: " + ",".join(MAT_ORDER)]
    report.extend(rt)
    with open(os.path.join(REP, "v041_boat_report.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(report) + "\n")
    print("\n".join(report), flush=True)


if __name__ == "__main__":
    main()
