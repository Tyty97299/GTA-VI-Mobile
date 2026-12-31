"""v0.4.1 hero sports car (procedural, Blender 5.3 headless).

Run:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --python Tools/Blender/build_v041_car.py -- [--no-render]

Outputs:
  Assets/ViceCity/V041/Models/V041_SportCar.fbx   (Body + Wheel_FL/FR/RL/RR)
  Tools/Blender/reports/v041_car_*.png            (preview renders)
  Tools/Blender/reports/v041_car_report.txt       (round-trip facts)

Coordinates (Blender): front = -Y, up = +Z, car left = +X. Wheel hubs at x = +-0.82,
front y = -1.35, rear y = +1.35, z = 0.34 (wheel radius 0.34 m).
"""
import os
import sys
import math
import bpy
import bmesh
from mathutils import Vector, Euler, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bl_common as C  # noqa: E402

PROJECT = C.PROJECT
OUT = os.path.join(PROJECT, "Assets", "ViceCity", "V041", "Models", "V041_SportCar.fbx").replace("\\", "/")
REP = C.REPORT_DIR
PI = math.pi

# ----------------------------------------------------------------------------- materials
MAT_DEFS = {
    # name: (base rgb, metallic, roughness, emission rgb, emission strength)
    "Car_Body":   ((0.55, 0.018, 0.012), 0.55, 0.26, None, 0.0),
    "Plastic":    ((0.012, 0.012, 0.014), 0.0, 0.52, None, 0.0),
    "Chrome":     ((0.78, 0.80, 0.84), 1.0, 0.10, None, 0.0),
    "Glass":      ((0.012, 0.018, 0.024), 0.45, 0.035, None, 0.0),
    "Interior":   ((0.022, 0.022, 0.025), 0.0, 0.80, None, 0.0),
    "Under_Car":  ((0.010, 0.010, 0.011), 0.0, 0.88, None, 0.0),
    "Front_Light": ((0.90, 0.92, 1.0), 0.0, 0.08, (1.0, 0.94, 0.82), 3.0),
    "Rear_Light": ((0.55, 0.015, 0.012), 0.0, 0.10, (1.0, 0.030, 0.015), 2.2),
    "Plate":      ((0.86, 0.87, 0.90), 0.0, 0.35, (0.9, 0.92, 1.0), 0.25),
    "Tire":       ((0.011, 0.011, 0.012), 0.0, 0.86, None, 0.0),
    "Rim":        ((0.66, 0.68, 0.72), 0.95, 0.17, None, 0.0),
}
MAT_ORDER = ["Car_Body", "Plastic", "Chrome", "Glass", "Interior", "Under_Car",
             "Front_Light", "Rear_Light", "Plate", "Tire", "Rim"]
WHEEL_ORDER = ["Tire", "Rim"]
MATS = {}
FAST = [False]


def build_materials():
    for name, (col, metal, rough, emis, estr) in MAT_DEFS.items():
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (*col, 1.0)
        bsdf.inputs["Metallic"].default_value = metal
        bsdf.inputs["Roughness"].default_value = rough
        if "Coat Weight" in bsdf.inputs:
            bsdf.inputs["Coat Weight"].default_value = 0.6 if name == "Car_Body" else (0.3 if name == "Glass" else 0.0)
            bsdf.inputs["Coat Roughness"].default_value = 0.05
        if emis is not None:
            bsdf.inputs["Emission Color"].default_value = (*emis, 1.0)
            bsdf.inputs["Emission Strength"].default_value = estr
        m.diffuse_color = (*col, 1.0)
        MATS[name] = m


# ----------------------------------------------------------------------------- mesh helpers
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
    e = Euler(rot, "XYZ")
    m = e.to_matrix()
    c = Vector(center)
    return [c + m @ (Vector(p) - c) for p in pts]


def make_box(name, center, size, mat, rot=None, smooth=False):
    cx, cy, cz = center
    sx, sy, sz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
    v = [(-sx, -sy, -sz), (sx, -sy, -sz), (sx, sy, -sz), (-sx, sy, -sz),
         (-sx, -sy, sz), (sx, -sy, sz), (sx, sy, sz), (-sx, sy, sz)]
    v = [Vector(p) + Vector(center) for p in v]
    v = rot_pts(v, rot, center)
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return new_obj(name, v, f, mat, smooth=smooth)


def make_ellipsoid(name, center, radii, mat, seg=20, rings=12, rot=None, smooth=True):
    rx, ry, rz = radii
    v = []
    for i in range(rings + 1):
        t = PI * i / rings
        st, ct = math.sin(t), math.cos(t)
        for j in range(seg):
            a = 2 * PI * j / seg
            v.append(Vector((rx * st * math.cos(a), ry * st * math.sin(a), rz * ct)))
    v = rot_pts(v, rot, (0, 0, 0))
    v = [p + Vector(center) for p in v]
    f = []
    for i in range(rings):
        for j in range(seg):
            a = i * seg + j
            b = i * seg + (j + 1) % seg
            c = (i + 1) * seg + (j + 1) % seg
            d = (i + 1) * seg + j
            if i == 0:
                f.append((a, c, d))
            elif i == rings - 1:
                f.append((a, b, d))
            else:
                f.append((a, b, c, d))
    return new_obj(name, v, f, mat, smooth=smooth, recalc=False)


def make_cyl(name, center, radius, depth, axis, mat, seg=28, radius2=None, smooth=True, rot=None):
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
        f.append((c0, b, a))
        f.append((c1, seg + a, seg + b))
    if axis == "Y":
        v = [(p[1], -p[0], p[2]) for p in v]
    elif axis == "Z":
        v = [(p[1], p[2], p[0]) for p in v]
    v = [Vector(p) for p in v]
    v = rot_pts(v, rot, (0, 0, 0))
    v = [p + Vector(center) for p in v]
    return new_obj(name, v, f, mat, smooth=smooth, recalc=True)


def make_lathe_x(name, profile, mat, seg=40, smooth=True):
    """Revolve a (x, r) profile around the X axis. Profile runs from back to front of the tyre."""
    v, f = [], []
    n = len(profile)
    for (x, r) in profile:
        for j in range(seg):
            a = 2 * PI * j / seg
            v.append((x, r * math.cos(a), r * math.sin(a)))
    for i in range(n - 1):
        for j in range(seg):
            a = i * seg + j
            b = i * seg + (j + 1) % seg
            c = (i + 1) * seg + (j + 1) % seg
            d = (i + 1) * seg + j
            f.append((a, b, c, d))
    return new_obj(name, v, f, mat, smooth=smooth, recalc=True)


def make_loft(name, rings, mat, cap_start=True, cap_end=True, smooth=True, closed=True):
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
        c = Vector((0, 0, 0))
        for p in rings[0]:
            c += Vector(p)
        c /= n
        ci = len(v); v.append(c)
        for j in range(n if closed else n - 1):
            f.append((ci, (j + 1) % n, j))
    if cap_end:
        c = Vector((0, 0, 0))
        for p in rings[-1]:
            c += Vector(p)
        c /= n
        ci = len(v); v.append(c)
        base = (len(rings) - 1) * n
        for j in range(n if closed else n - 1):
            f.append((ci, base + j, base + (j + 1) % n))
    return new_obj(name, v, f, mat, smooth=smooth, recalc=True)


def make_sheet(name, rows, mat, outward):
    """Open quad sheet from rows of points; winding flipped so normals follow `outward` (Vector or fn)."""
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
    # decide winding from the first face
    p0 = Vector(rows[0][0])
    out = outward(p0) if callable(outward) else Vector(outward)
    nrm = me.polygons[0].normal
    if nrm.dot(out) < 0:
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
        bm.to_mesh(me)
        bm.free()
        me.update()
    return ob


# ----------------------------------------------------------------------------- hull shape
def tab(table, y):
    if y <= table[0][0]:
        return table[0][1]
    if y >= table[-1][0]:
        return table[-1][1]
    for i in range(len(table) - 1):
        y0, v0 = table[i]
        y1, v1 = table[i + 1]
        if y0 <= y <= y1:
            t = (y - y0) / (y1 - y0)
            t = t * t * (3 - 2 * t)
            return v0 + (v1 - v0) * t
    return table[-1][1]


W_TAB = [(-2.285, 0.50), (-2.25, 0.66), (-2.15, 0.80), (-1.95, 0.88), (-1.70, 0.915), (-1.35, 0.945),
         (-1.05, 0.935), (-0.75, 0.915), (-0.30, 0.895), (0.0, 0.885), (0.35, 0.895), (0.80, 0.93),
         (1.10, 0.95), (1.35, 0.975), (1.65, 0.965), (1.95, 0.935), (2.15, 0.89), (2.25, 0.84), (2.285, 0.70)]
ZB_TAB = [(-2.285, 0.42), (-2.25, 0.31), (-2.15, 0.215), (-1.90, 0.165), (-1.35, 0.155), (0.0, 0.155),
          (1.0, 0.165), (1.5, 0.18), (1.9, 0.22), (2.10, 0.29), (2.25, 0.40), (2.285, 0.48)]
ZT_TAB = [(-2.285, 0.50), (-2.25, 0.56), (-2.15, 0.615), (-1.95, 0.70), (-1.70, 0.765), (-1.35, 0.82),
          (-1.0, 0.845), (-0.6, 0.86), (0.0, 0.875), (0.5, 0.885), (0.95, 0.90), (1.35, 0.915),
          (1.7, 0.915), (2.0, 0.90), (2.15, 0.88), (2.25, 0.84), (2.285, 0.80)]
HULL_N = 4.2
WHEEL_R = 0.34
HUB_X = 0.82
AXLE_F = -1.35
AXLE_R = 1.35
ARCH_R = 0.405


def hull_params(y):
    return tab(W_TAB, y), tab(ZB_TAB, y), tab(ZT_TAB, y)


def hull_top(x, y, lift=0.0):
    W, zb, zt = hull_params(y)
    mid = (zb + zt) * 0.5
    h = (zt - zb) * 0.5
    f = min(1.0, abs(x) / max(W, 1e-4))
    return mid + h * (1.0 - f ** HULL_N) ** (1.0 / HULL_N) + lift


def hull_side(y, z, lift=0.0):
    W, zb, zt = hull_params(y)
    mid = (zb + zt) * 0.5
    h = (zt - zb) * 0.5
    f = min(1.0, abs(z - mid) / max(h, 1e-4))
    return W * (1.0 - f ** HULL_N) ** (1.0 / HULL_N) + lift


def build_hull():
    ys = []
    n = 64
    for i in range(n + 1):
        t = i / n
        # cosine spacing -> denser at the nose and tail
        ys.append(-2.285 + 4.57 * (0.5 - 0.5 * math.cos(PI * t)))
    M = 28
    rings = []
    for y in ys:
        W, zb, zt = hull_params(y)
        mid = (zb + zt) * 0.5
        h = (zt - zb) * 0.5
        ring = []
        for k in range(M):
            a = 2 * PI * k / M
            ca, sa = math.cos(a), math.sin(a)
            cx = math.copysign(abs(ca) ** (2.0 / HULL_N), ca)
            cz = math.copysign(abs(sa) ** (2.0 / HULL_N), sa)
            ring.append((W * cx, y, mid + h * cz))
        rings.append(ring)
    hull = make_loft("HullTemp", rings, "Car_Body", cap_start=True, cap_end=True)
    # wheel arch cutouts
    cutters = []
    for sx in (1, -1):
        for cy in (AXLE_F, AXLE_R):
            cutters.append(make_cyl("cut", (sx * 0.98, cy, WHEEL_R), ARCH_R, 0.76, "X", "Car_Body", seg=36))
    for cut in cutters:
        mod = hull.modifiers.new("bool", "BOOLEAN")
        mod.operation = "DIFFERENCE"
        mod.object = cut
        mod.solver = "EXACT"
    C.select_only([hull])
    for mod in list(hull.modifiers):
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for cut in cutters:
        bpy.data.objects.remove(cut, do_unlink=True)
    # smooth shading flags; sharp edges by angle
    me = hull.data
    bm = bmesh.new()
    bm.from_mesh(me)
    ang = math.radians(42)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = (len(e.link_faces) != 2) or (e.calc_face_angle(0.0) < ang)
    bm.to_mesh(me)
    bm.free()
    me.update()
    return hull


# ----------------------------------------------------------------------------- cabin / greenhouse
CAB_WB = [(-0.72, 0.76), (-0.30, 0.82), (0.10, 0.84), (0.60, 0.83), (1.00, 0.82), (1.42, 0.77)]
CAB_WR = [(-0.72, 0.60), (-0.30, 0.655), (0.05, 0.675), (0.50, 0.675), (0.90, 0.655), (1.42, 0.63)]
CAB_ZT = [(-0.72, 0.872), (-0.60, 0.912), (-0.36, 1.020), (-0.12, 1.115), (0.06, 1.158), (0.30, 1.172),
          (0.58, 1.168), (0.80, 1.132), (1.02, 1.052), (1.22, 0.965), (1.42, 0.895)]
CAB_N = 2.9


def cabin_zc_h(y):
    zt = tab(CAB_ZT, y)
    zb = tab(ZT_TAB, y) - 0.06
    return (zb + zt) * 0.5, (zt - zb) * 0.5


def cabin_w(y, z):
    zc, h = cabin_zc_h(y)
    s = min(1.0, max(0.0, (z - zc) / max(h, 1e-4) * 0.5 + 0.5))
    s = s * s * (3 - 2 * s)
    return tab(CAB_WB, y) + (tab(CAB_WR, y) - tab(CAB_WB, y)) * s


def cabin_side_x(y, z):
    zc, h = cabin_zc_h(y)
    f = min(0.999, abs((z - zc) / max(h, 1e-4)))
    return cabin_w(y, z) * (1.0 - f ** CAB_N) ** (1.0 / CAB_N)


def cabin_top_z(x, y, lift=0.0):
    """Exact top height of the cabin solid above (x, y), fixed-point solve of the superellipse."""
    zt = tab(CAB_ZT, y)
    zb = tab(ZT_TAB, y) - 0.06
    zc, h = (zb + zt) * 0.5, (zt - zb) * 0.5
    z = zt
    for _ in range(8):
        W = cabin_w(y, z)
        f = min(1.0, abs(x) / max(W, 1e-4))
        cz = (1.0 - f ** CAB_N) ** (1.0 / CAB_N)
        z = zc + h * cz
    return z + lift


def build_cabin():
    ys = [-0.72 + (1.42 + 0.72) * i / 26 for i in range(27)]
    M = 22
    rings = []
    for y in ys:
        zt = tab(CAB_ZT, y)
        zc, h = cabin_zc_h(y)
        ring = []
        for k in range(M):
            a = 2 * PI * k / M
            ca, sa = math.cos(a), math.sin(a)
            cz = math.copysign(abs(sa) ** (2.0 / CAB_N), sa)
            z = zc + h * cz
            W = cabin_w(y, z)
            cx = math.copysign(abs(ca) ** (2.0 / CAB_N), ca)
            ring.append((W * cx, y, z))
        rings.append(ring)
    cab = make_loft("CabinTemp", rings, "Car_Body", cap_start=True, cap_end=True)
    return cab


def top_sheet(y0, y1, ny, x0, x1, nx, lift, use_cabin=True):
    """Grid on the top surface. x0..x1 are absolute x at each row (can be callables of y)."""
    rows = []
    for i in range(ny + 1):
        y = y0 + (y1 - y0) * i / ny
        xa = x0(y) if callable(x0) else x0
        xb = x1(y) if callable(x1) else x1
        row = []
        for j in range(nx + 1):
            x = xa + (xb - xa) * j / nx
            if use_cabin:
                z = tab(CAB_ZT, y) + lift
                # crown drop near the edges
                wg = tab(CAB_WR, y)
                u = min(1.0, abs(x) / max(wg, 1e-4))
                z -= 0.085 * (u ** 2.4)
            else:
                z = hull_top(x, y, lift)
            row.append((x, y, z))
        rows.append(row)
    return rows


def build_glass_and_strips():
    parts = []
    # ---- windshield
    rows = []
    for i in range(13):
        y = -0.665 + (-0.045 + 0.665) * i / 12
        frac = 1.0 if i > 1 else 0.72
        wg = tab(CAB_WR, y) * 0.86 * frac
        row = []
        for j in range(15):
            u = -1 + 2 * j / 14
            x = wg * u
            row.append((x, y, cabin_top_z(x, y, 0.011)))
        rows.append(row)
    parts.append(make_sheet("Windshield", rows, "Glass", Vector((0, -0.4, 1))))

    # ---- panoramic roof glass (dark)
    rows = []
    for i in range(11):
        y = 0.070 + (0.620 - 0.070) * i / 10
        row = []
        for j in range(11):
            u = -1 + 2 * j / 10
            x = 0.405 * u
            row.append((x, y, cabin_top_z(x, y, 0.011)))
        rows.append(row)
    parts.append(make_sheet("RoofGlass", rows, "Glass", Vector((0, 0, 1))))

    # ---- rear glass
    rows = []
    for i in range(13):
        y = 0.675 + (1.36 - 0.675) * i / 12
        frac = 1.0 if i < 11 else 0.78
        wg = tab(CAB_WR, y) * 0.82 * frac
        row = []
        for j in range(15):
            u = -1 + 2 * j / 14
            x = wg * u
            row.append((x, y, cabin_top_z(x, y, 0.011)))
        rows.append(row)
    parts.append(make_sheet("RearGlass", rows, "Glass", Vector((0, 0.5, 1))))

    # ---- side windows (left and right), two panes with a B pillar gap
    def side_pane(name, win_y0, win_y1, sx):
        rows = []
        n = 16
        for i in range(n + 1):
            y = win_y0 + (win_y1 - win_y0) * i / n
            zb = tab(ZT_TAB, y) + 0.030
            zt = tab(CAB_ZT, y) - 0.070
            if zt - zb < 0.02:
                zt = zb + 0.02
            row = []
            for j in range(5):
                z = zb + (zt - zb) * j / 4
                x = cabin_side_x(y, z) + 0.009
                row.append((sx * x, y, z))
            rows.append(row)
        return make_sheet(name, rows, "Glass", Vector((sx, 0, 0.1)))

    for sx, tag in ((1, "L"), (-1, "R")):
        parts.append(side_pane("SideGlassF_" + tag, -0.47, 0.135, sx))
        parts.append(side_pane("SideGlassR_" + tag, 0.205, 0.98, sx))

    return parts


def top_strip_y(name, xc, y0, y1, width, mat="Plastic", lift=0.005, use_cabin=False, nx=2):
    rows = []
    n = max(2, int(abs(y1 - y0) / 0.10))
    ys = [y0 + (y1 - y0) * i / n for i in range(n + 1)]
    if use_cabin:
        for y in ys:
            row = []
            for j in range(nx + 1):
                x = xc - width * 0.5 + width * j / nx
                row.append((x, y, cabin_top_z(x, y, lift)))
            rows.append(row)
    else:
        for y in ys:
            row = []
            for j in range(nx + 1):
                x = (xc - width * 0.5 + width * j / nx) if callable(xc) else (xc - width * 0.5 + width * j / nx)
                row.append((x, y, hull_top(x, y, lift)))
            rows.append(row)
    return make_sheet(name, rows, mat, Vector((0, 0, 1)))


def top_strip_x(name, yc, x0, x1, width, mat="Plastic", lift=0.005, nx=24):
    rows = []
    for dy in (-width * 0.5, width * 0.5):
        y = yc + dy
        row = []
        for j in range(nx + 1):
            x = x0 + (x1 - x0) * j / nx
            row.append((x, y, hull_top(x, y, lift)))
        rows.append(row)
    return make_sheet(name, rows, mat, Vector((0, 0, 1)))


def side_strip_v(name, yc, z0, z1, width, sx, mat="Plastic", lift=0.005):
    rows = []
    n = 8
    for i in range(n + 1):
        z = z0 + (z1 - z0) * i / n
        row = []
        for dy in (-width * 0.5, width * 0.5):
            x = hull_side(yc + dy, z) + lift
            row.append((sx * x, yc + dy, z))
        rows.append(row)
    return make_sheet(name, rows, mat, Vector((sx, 0, 0)))


def side_strip_h(name, zc, y0, y1, width, sx, mat="Plastic", lift=0.005):
    rows = []
    n = max(2, int(abs(y1 - y0) / 0.12))
    for i in range(n + 1):
        y = y0 + (y1 - y0) * i / n
        row = []
        for dz in (-width * 0.5, width * 0.5):
            z = zc + dz
            if z > tab(ZT_TAB, y) + 0.002:
                z = tab(ZT_TAB, y) + 0.002
            x = hull_side(y, z) + lift
            row.append((sx * x, y, z))
        rows.append(row)
    return make_sheet(name, rows, mat, Vector((sx, 0, 0)))


def build_details():
    parts = []
    # ---- panel gaps: hood
    for sx in (1, -1):
        parts.append(top_strip_y("gap_hood_side", sx * 0.60, -2.06, -0.74, 0.014))
    parts.append(top_strip_x("gap_hood_front", -2.06, -0.60, 0.60, 0.014))
    parts.append(top_strip_x("gap_hood_rear", -0.74, -0.60, 0.60, 0.014))
    # cowl vent strip at windshield base
    parts.append(top_strip_x("cowl", -0.735, -0.62, 0.62, 0.045, "Plastic", 0.006))
    # ---- panel gaps: trunk lid (rear deck)
    for sx in (1, -1):
        parts.append(top_strip_y("gap_trunk_side", sx * 0.58, 1.44, 2.17, 0.014))
    parts.append(top_strip_x("gap_trunk_front", 1.44, -0.58, 0.58, 0.014))
    parts.append(top_strip_x("gap_trunk_rear", 2.17, -0.58, 0.58, 0.014))
    # ---- panel gaps: doors (side shut lines)
    for sx in (1, -1):
        parts.append(side_strip_v("gap_door_front", -0.59, 0.265, 0.865, 0.013, sx))
        parts.append(side_strip_v("gap_door_rear", 0.93, 0.265, 0.875, 0.013, sx))
        parts.append(side_strip_h("gap_door_sill", 0.265, -0.59, 0.93, 0.013, sx))
        parts.append(side_strip_h("gap_door_belt", 0.862, -0.59, 0.93, 0.013, sx, lift=0.004))
        # door handle
        parts.append(make_box("handle", (sx * (hull_side(0.70, 0.80) + 0.012), 0.70, 0.805), (0.022, 0.16, 0.032), "Chrome", smooth=True))
        # front fender vent (two dark slats behind the front arch)
        for k in range(2):
            parts.append(make_box("vent", (sx * (hull_side(-0.775, 0.70 - k * 0.05) + 0.004), -0.775, 0.70 - k * 0.05),
                                  (0.014, 0.20, 0.030), "Plastic", rot=(0, 0, sx * 0.06)))
        # fuel filler
        parts.append(make_cyl("fuel", (sx * (hull_side(1.62, 0.79) + 0.004), 1.62, 0.79), 0.055, 0.012, "X", "Chrome", seg=20))
        # hood vent
        parts.append(top_strip_y("hoodvent", sx * 0.34, -1.32, -1.02, 0.10, "Plastic", 0.006, nx=2))
    # ---- side skirts
    for sx in (1, -1):
        parts.append(make_box("skirt", (sx * 0.905, 0.0, 0.150), (0.070, 1.52, 0.075), "Plastic", smooth=False))
    # ---- ducktail spoiler lip (part of the body)
    rings = []
    for (y, ztop, zbot, wf) in ((2.00, 0.912, 0.86, 0.90), (2.10, 0.935, 0.86, 0.93), (2.19, 0.958, 0.845, 0.93),
                                (2.25, 0.968, 0.83, 0.90), (2.285, 0.955, 0.84, 0.82)):
        W = tab(W_TAB, min(y, 2.285)) * wf
        ring = [(-W, y, zbot), (-W * 0.96, y, (ztop + zbot) * 0.5 + 0.012), (-W * 0.86, y, ztop),
                (-W * 0.5, y, ztop + 0.012), (0, y, ztop + 0.014), (W * 0.5, y, ztop + 0.012),
                (W * 0.86, y, ztop), (W * 0.96, y, (ztop + zbot) * 0.5 + 0.012), (W, y, zbot)]
        rings.append(ring)
    parts.append(make_loft("Ducktail", rings, "Car_Body", cap_start=True, cap_end=True))
    # ---- rear diffuser + fins + exhausts
    parts.append(make_box("diffuser", (0, 2.215, 0.39), (1.40, 0.085, 0.15), "Plastic", rot=(-0.35, 0, 0)))
    for x in (-0.50, -0.25, 0.0, 0.25, 0.50):
        parts.append(make_box("fin", (x, 2.235, 0.335), (0.016, 0.17, 0.13), "Plastic", rot=(-0.32, 0, 0)))
    for sx in (1, -1):
        parts.append(make_cyl("exhaust", (sx * 0.40, 2.27, 0.315), 0.052, 0.20, "Y", "Chrome", seg=24, rot=(0.10, 0, 0)))
        parts.append(make_cyl("exhaust_in", (sx * 0.40, 2.345, 0.322), 0.040, 0.03, "Y", "Under_Car", seg=24))
    # ---- plate + recess
    parts.append(make_box("plate_recess", (0, 2.268, 0.565), (0.46, 0.03, 0.16), "Plastic"))
    parts.append(make_box("plate", (0, 2.286, 0.565), (0.36, 0.010, 0.105), "Plate"))
    # ---- tail light bar (wrap-around, with dark surround)
    parts.append(make_box("tail_surround_c", (0, 2.272, 0.745), (1.18, 0.035, 0.075), "Plastic"))
    parts.append(make_box("tail_bar_c", (0, 2.286, 0.745), (1.10, 0.020, 0.044), "Rear_Light"))
    for sx in (1, -1):
        parts.append(make_box("tail_surround_s", (sx * 0.695, 2.185, 0.748), (0.30, 0.035, 0.075), "Plastic", rot=(0, 0, sx * 0.72)))
        parts.append(make_box("tail_bar_s", (sx * 0.712, 2.195, 0.748), (0.27, 0.024, 0.044), "Rear_Light", rot=(0, 0, sx * 0.72)))
    # high-level brake light on the ducktail underside
    parts.append(make_box("chmsl", (0, 2.02, 0.905), (0.46, 0.02, 0.016), "Rear_Light"))
    # ---- rear bumper lower black valance
    parts.append(make_box("rear_valance", (0, 2.20, 0.50), (1.56, 0.16, 0.10), "Plastic", smooth=True))
    # ---- front: grille, intakes, headlights, splitter
    parts.append(make_box("grille", (0, -2.268, 0.375), (0.86, 0.06, 0.15), "Plastic", smooth=True))
    parts.append(make_box("grille_bar", (0, -2.295, 0.375), (0.80, 0.012, 0.018), "Chrome"))
    for sx in (1, -1):
        parts.append(make_box("front_intake", (sx * 0.62, -2.185, 0.345), (0.28, 0.10, 0.13), "Plastic", rot=(0, 0, sx * 0.55), smooth=True))
        parts.append(make_box("front_intake_blade", (sx * 0.635, -2.225, 0.345), (0.22, 0.02, 0.016), "Chrome", rot=(0, 0, sx * 0.55)))
        # headlight: dark housing + emissive lens
        parts.append(make_ellipsoid("hl_housing", (sx * 0.590, -2.150, 0.560), (0.190, 0.060, 0.040), "Plastic", seg=20, rings=10, rot=(0.30, 0.10 * sx, -0.38 * sx)))
        parts.append(make_ellipsoid("hl_lens", (sx * 0.598, -2.186, 0.562), (0.160, 0.036, 0.026), "Front_Light", seg=20, rings=10, rot=(0.30, 0.10 * sx, -0.38 * sx)))
        parts.append(make_ellipsoid("drl", (sx * 0.640, -2.155, 0.495), (0.105, 0.026, 0.010), "Front_Light", seg=16, rings=8, rot=(0.30, 0.0, -0.52 * sx)))
    parts.append(make_box("splitter", (0, -2.17, 0.140), (1.34, 0.20, 0.026), "Plastic", smooth=True))
    # ---- mirrors
    for sx in (1, -1):
        parts.append(make_box("mirror_stalk", (sx * 0.845, -0.50, 0.885), (0.10, 0.05, 0.030), "Plastic"))
        parts.append(make_box("mirror_cap", (sx * 0.915, -0.505, 0.925), (0.115, 0.085, 0.062), "Car_Body", rot=(0, sx * -0.22, sx * 0.30), smooth=True))
        parts.append(make_box("mirror_glass", (sx * 0.915, -0.455, 0.925), (0.090, 0.012, 0.044), "Glass", rot=(0, sx * -0.22, sx * 0.30)))
    # ---- wheel arch liners (dark, inside the cut tunnels)
    for sx in (1, -1):
        for cy in (AXLE_F, AXLE_R):
            rows = []
            for i in range(19):
                a = PI * i / 18
                row = []
                for x in (0.606, 0.63, 0.90, 0.97):
                    rad = ARCH_R - (0.0004 if x > 0.62 else 0.008)
                    row.append((sx * x, cy + rad * math.cos(a), WHEEL_R + rad * math.sin(a)))
                rows.append(row)
            # sheet runs along X; outward = towards the hub (down/in)
            parts.append(make_sheet("liner", rows, "Under_Car", Vector((0, 0, -1))))
            # inner wall disc
            parts.append(make_cyl("liner_wall", (sx * 0.628, cy, WHEEL_R), ARCH_R - 0.004, 0.014, "X", "Under_Car", seg=32))
    return parts


# ----------------------------------------------------------------------------- wheels
def build_wheel_template():
    parts = []
    # tyre profile (x, r), x is width across the wheel
    prof = [(-0.118, 0.235), (-0.132, 0.268), (-0.134, 0.300), (-0.122, 0.326), (-0.096, 0.339),
            (-0.070, 0.340), (-0.045, 0.338), (-0.020, 0.341), (0.005, 0.338), (0.028, 0.341),
            (0.052, 0.338), (0.078, 0.340), (0.100, 0.337), (0.122, 0.326), (0.134, 0.300),
            (0.132, 0.268), (0.118, 0.235)]
    parts.append(make_lathe_x("tyre", prof, "Tire", seg=44))
    # rim barrel + lip
    barrel = [(-0.112, 0.238), (-0.112, 0.228), (0.090, 0.228), (0.105, 0.236), (0.122, 0.244), (0.125, 0.258), (0.112, 0.262)]
    parts.append(make_lathe_x("barrel", barrel, "Rim", seg=40))
    # hub + centre cap
    parts.append(make_cyl("hub", (0.095, 0, 0), 0.062, 0.055, "X", "Rim", seg=24))
    parts.append(make_cyl("cap", (0.128, 0, 0), 0.030, 0.020, "X", "Rim", seg=20))
    # 10 spokes (5 twin pairs), slightly concave
    for k in range(5):
        for off in (-0.16, 0.16):
            a = 2 * PI * k / 5 + off
            # spoke as a thin box from r=0.06 to r=0.235 at x=0.085..0.112
            r0, r1 = 0.055, 0.236
            w = 0.024
            verts = []
            for x in (0.070, 0.108):
                for (r, ang) in ((r0, a - w / r0), (r0, a + w / r0), (r1, a + w / r1), (r1, a - w / r1)):
                    verts.append((x, r * math.cos(ang), r * math.sin(ang)))
            f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
            parts.append(new_obj("spoke", verts, f, "Rim", smooth=False, recalc=True))
    # brake disc + caliper visible through spokes
    parts.append(make_cyl("disc", (0.02, 0, 0), 0.195, 0.022, "X", "Tire", seg=32))
    parts.append(make_box("caliper", (0.045, 0.165, 0.055), (0.05, 0.07, 0.13), "Tire", smooth=True))
    for p in parts:
        p.select_set(False)
    return parts


def join_objects(parts, name, order, origin=None, apply_loc=False):
    for p in parts:
        p.hide_set(False)
        p.select_set(False)
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    ob.data.name = name
    # normalise material slots: rebuild the slot list in `order`
    me = ob.data
    slot_names = []
    for m in me.materials:
        base = m.name.split(".")[0]
        if base not in slot_names:
            slot_names.append(base)
    remap = {}
    for i, nm in enumerate(slot_names):
        remap[MATS[nm].name] = order.index(nm) if nm in order else 0
    # old slot index -> new index
    old_to_new = []
    for i, nm in enumerate(slot_names):
        old_to_new.append(order.index(nm) if nm in order else 0)
    idx = [old_to_new[p.material_index] if p.material_index < len(old_to_new) else 0 for p in me.polygons]
    me.materials.clear()
    for nm in order:
        me.materials.append(MATS[nm])
    for p, ii in zip(me.polygons, idx):
        p.material_index = ii
    me.update()
    if origin is not None:
        # move object origin to `origin` (world), mesh data re-centred
        d = Vector(origin) - ob.location
        me.transform(Matrix.Translation(-d))
        ob.location = Vector(origin)
    return ob


# ----------------------------------------------------------------------------- preview renders
def setup_preview():
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 20 if FAST[0] else 40
    sc.cycles.use_denoising = True
    try:
        sc.cycles.denoiser = "OPENIMAGEDENOISE"
    except Exception:
        pass
    sc.cycles.max_bounces = 4
    sc.render.resolution_x = 1000
    sc.render.resolution_y = 700
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Filmic" if "Filmic" in [v.name for v in sc.view_settings.bl_rna.properties["view_transform"].enum_items] else "AgX"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = 0.15

    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.36, 0.48, 0.68, 1.0)
    bg.inputs[1].default_value = 0.75
    sc.world = world

    # golden-hour sun (warm, low, from rear-left)
    sd = bpy.data.lights.new("Sun", "SUN")
    sd.energy = 4.2
    sd.color = (1.0, 0.72, 0.45)
    sd.angle = math.radians(3.0)
    sun = bpy.data.objects.new("Sun", sd)
    sc.collection.objects.link(sun)
    sun.rotation_euler = Euler((math.radians(64), 0, math.radians(40)), "XYZ")

    # cool sky fill area light
    ad = bpy.data.lights.new("Fill", "AREA")
    ad.energy = 420
    ad.size = 7.0
    ad.color = (0.62, 0.76, 1.0)
    fill = bpy.data.objects.new("Fill", ad)
    sc.collection.objects.link(fill)
    fill.location = (5.5, -5.0, 4.0)
    fill.rotation_euler = (Vector((0, 0, 0.6)) - Vector(fill.location)).to_track_quat("-Z", "Y").to_euler()

    # warm rim light
    rd = bpy.data.lights.new("Rim", "AREA")
    rd.energy = 500
    rd.size = 5.0
    rd.color = (1.0, 0.78, 0.55)
    rim = bpy.data.objects.new("Rim", rd)
    sc.collection.objects.link(rim)
    rim.location = (-4.5, 6.0, 2.2)
    rim.rotation_euler = (Vector((0, 0.8, 0.7)) - Vector(rim.location)).to_track_quat("-Z", "Y").to_euler()

    # ground
    gm = bpy.data.materials.new("GroundMat")
    gm.use_nodes = True
    b = gm.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.34, 0.33, 0.31, 1.0)
    b.inputs["Roughness"].default_value = 0.82
    me = bpy.data.meshes.new("Ground")
    me.from_pydata([(-40, -40, 0), (40, -40, 0), (40, 40, 0), (-40, 40, 0)], [], [(0, 1, 2, 3)])
    go = bpy.data.objects.new("Ground", me)
    sc.collection.objects.link(go)
    me.materials.append(gm)
    return go


def look_at(cam, target):
    d = Vector(target) - cam.location
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def render_views(views, scene_objs):
    sc = bpy.context.scene
    cd = bpy.data.cameras.new("Cam")
    cd.lens = 62
    cd.clip_start = 0.05
    cd.clip_end = 200
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    for name, loc, target, lens, res in views:
        cd.lens = lens
        cam.location = Vector(loc)
        look_at(cam, target)
        sc.render.resolution_x, sc.render.resolution_y = res
        sc.render.filepath = os.path.join(REP, name)
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath, flush=True)


# ----------------------------------------------------------------------------- verify / report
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
        loc = o.matrix_world.translation
        lines.append("  %-10s tris=%-6d loc=(%.3f, %.3f, %.3f) mats=%s bbox=(%.3f,%.3f,%.3f)..(%.3f,%.3f,%.3f)" % (
            o.name, tris, loc.x, loc.y, loc.z, ",".join(mats), lo.x, lo.y, lo.z, hi.x, hi.y, hi.z))
    all_lo, all_hi = C.world_bbox(meshes, evaluated=False)
    lines.append("overall bbox: (%.3f, %.3f, %.3f) .. (%.3f, %.3f, %.3f)" % (all_lo.x, all_lo.y, all_lo.z, all_hi.x, all_hi.y, all_hi.z))
    body = next((o for o in meshes if o.name == "Body"), None)
    if body is not None:
        body.data.calc_loop_triangles()
        lines.append("Body tris=%d verts=%d polys=%d" % (len(body.data.loop_triangles), len(body.data.vertices), len(body.data.polygons)))
        # material face counts
        cnt = {}
        for p in body.data.polygons:
            nm = body.data.materials[p.material_index].name.split(".")[0]
            cnt[nm] = cnt.get(nm, 0) + 1
        lines.append("Body polys per material: " + ", ".join("%s=%d" % (k, cnt[k]) for k in MAT_ORDER if k in cnt))
        # open edges (non-manifold loose ends)
        bm = bmesh.new()
        bm.from_mesh(body.data)
        boundary = sum(1 for e in bm.edges if len(e.link_faces) == 1)
        nonman = sum(1 for e in bm.edges if len(e.link_faces) > 2)
        bm.free()
        lines.append("Body boundary_edges=%d nonmanifold_edges(multi-face)=%d" % (boundary, nonman))
    for wn in ("Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR"):
        w = next((o for o in meshes if o.name == wn), None)
        if w is not None:
            lo, hi = C.world_bbox([w], evaluated=False)
            lines.append("  %s hub=(%.3f, %.3f, %.3f) bbox radius y=%.3f z=%.3f" % (wn, w.matrix_world.translation.x, w.matrix_world.translation.y, w.matrix_world.translation.z, (hi.y - lo.y) * 0.5, (hi.z - lo.z) * 0.5))
    return lines


# ----------------------------------------------------------------------------- main
def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    do_render = "--no-render" not in argv
    fast = "--fast" in argv
    FAST[0] = fast
    C.reset_scene()
    build_materials()

    hull = build_hull()
    cabin = build_cabin()
    parts = [hull, cabin]
    parts += build_glass_and_strips()
    parts += build_details()
    body = join_objects(parts, "Body", MAT_ORDER)

    wheel_parts = build_wheel_template()
    wheel = join_objects(wheel_parts, "WheelTemplate", WHEEL_ORDER)

    # wheels (separate objects, origin at hub)
    hubs = {"Wheel_FL": (HUB_X, AXLE_F, WHEEL_R), "Wheel_FR": (-HUB_X, AXLE_F, WHEEL_R),
            "Wheel_RL": (HUB_X, AXLE_R, WHEEL_R), "Wheel_RR": (-HUB_X, AXLE_R, WHEEL_R)}
    wheels = []
    for name, hub in hubs.items():
        w = C.duplicate_object(wheel, name)
        w.location = Vector(hub)
        wheels.append(w)
    bpy.data.objects.remove(wheel, do_unlink=True)

    # body smoothing: weighted normals on top of the per-part smooth/sharp flags
    C.add_weighted_normal(body, mode="FACE_AREA", weight=50)
    for w in wheels:
        C.add_weighted_normal(w, mode="FACE_AREA", weight=50)

    export = [body] + wheels
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    C.export_fbx(OUT, export)
    print("EXPORTED", OUT, flush=True)

    rt = verify_roundtrip(OUT)

    if do_render:
        # re-import the FBX so the previews show exactly what was exported
        C.reset_scene()
        build_materials()
        objs = [o for o in C.import_fbx(OUT) if o.type == "MESH"]
        for o in objs:
            for m in o.data.materials:
                base = m.name.split(".")[0]
                if base in MATS:
                    o.data.materials[list(o.data.materials).index(m)] = MATS[base]
        ground = setup_preview()
        views = [
            ("v041_car_rear34_golden.png", (4.4, 5.6, 2.05), (0.0, 0.25, 0.58), 62, (1000, 700)),
            ("v041_car_front34.png", (-4.3, -5.4, 1.75), (0.0, -0.15, 0.55), 62, (1000, 700)),
            ("v041_car_side.png", (7.5, 0.0, 1.15), (0.0, 0.0, 0.58), 70, (1000, 700)),
            ("v041_car_wheel_closeup.png", (2.9, -3.1, 0.55), (0.72, -1.30, 0.40), 85, (1000, 700)),
        ]
        if fast:
            views = [v for v in views if ("rear34" in v[0] or "front34" in v[0])]
            views = [(n, l, t, f, (760, 530)) for (n, l, t, f, r) in views]
        render_views(views, objs)
        # reports
        C.reset_scene()
        rt2 = verify_roundtrip(OUT)
        rt = rt2
        # chase-camera-like check render (higher, further back)
        C.reset_scene()
        build_materials()
        objs = [o for o in C.import_fbx(OUT) if o.type == "MESH"]
        for o in objs:
            for i, m in enumerate(list(o.data.materials)):
                base = m.name.split(".")[0]
                if base in MATS:
                    o.data.materials[i] = MATS[base]
        if not fast:
            setup_preview()
            render_views([("v041_car_chase.png", (0.6, 7.5, 2.7), (0.0, 0.5, 0.7), 50, (1000, 700))], objs)

    C.reset_scene()
    report = []
    report.append("v0.4.1 hero car (V041_SportCar) - Blender %s" % bpy.app.version_string)
    report.append("convention: Blender front=-Y, up=+Z, left=+X; Unity front=+Z, up=+Y, left=-X (export axis_forward=-Z, axis_up=Y)")
    report.append("hubs (Blender): FL=(%.3f,%.3f,%.3f) FR=(%.3f,%.3f,%.3f) RL=(%.3f,%.3f,%.3f) RR=(%.3f,%.3f,%.3f), wheel radius %.3f" % (
        HUB_X, AXLE_F, WHEEL_R, -HUB_X, AXLE_F, WHEEL_R, HUB_X, AXLE_R, WHEEL_R, -HUB_X, AXLE_R, WHEEL_R, WHEEL_R))
    report.append("material slot order: Body=%s ; wheels=%s" % (",".join(MAT_ORDER), ",".join(WHEEL_ORDER)))
    report.extend(rt)
    with open(os.path.join(REP, "v041_car_report.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(report) + "\n")
    print("\n".join(report), flush=True)


if __name__ == "__main__":
    main()
