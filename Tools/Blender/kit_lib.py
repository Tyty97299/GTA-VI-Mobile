"""Shared geometry helpers for build_vice_city_kit.py (v0.4.0 architecture kit, Blender 5.3).

Coordinates: metres, Z up, building fronts face -Y (Blender) -> Unity +Z forward after the
axis_forward='-Z', axis_up='Y' export. Every face gets meter-scale box UVs projected from its
dominant normal axis (wall faces: U = horizontal metres, V = height metres; top faces: X, Y
metres), so the CC0 PBR textures tile crisply in Unity with tiling = 1 / tile_size_m.
"""
import os
import sys
import math

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bl_common as C  # noqa: E402
import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Vector  # noqa: E402

# (slot name, viewport rgb, metallic, roughness) - slot names are the contract with Unity.
MATS = [
    ("Stucco", (0.93, 0.89, 0.80, 1.0), 0.0, 0.85),
    ("DarkGlass", (0.03, 0.05, 0.07, 1.0), 0.9, 0.95),
    ("Trim", (0.96, 0.95, 0.92, 1.0), 0.0, 0.6),
    ("Asphalt", (0.09, 0.09, 0.095, 1.0), 0.0, 0.25),
    ("Concrete", (0.58, 0.57, 0.54, 1.0), 0.0, 0.35),
    ("Metal", (0.40, 0.42, 0.45, 1.0), 0.9, 0.6),
    ("WoodDeck", (0.45, 0.30, 0.17, 1.0), 0.0, 0.3),
]
_MAT_OBJS = {}
KIT_RECORDS = []


def kit_material(name):
    if name in _MAT_OBJS:
        return _MAT_OBJS[name]
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        for n, col, metal, rough in MATS:
            if n == name:
                m.diffuse_color = col
                m.metallic = metal
                m.roughness = rough
    _MAT_OBJS[name] = m
    return m


def chamfer_rect(x0, x1, y0, y1, c00=0.0, c10=0.0, c11=0.0, c01=0.0):
    """CCW XY polygon of a rectangle with optional corner chamfers (BL, BR, TR, TL)."""
    raw = [
        (x0, y0 + c00), (x0 + c00, y0),
        (x1 - c10, y0), (x1, y0 + c10),
        (x1, y1 - c11), (x1 - c11, y1),
        (x0 + c01, y1), (x0, y1 - c01),
    ]
    pts = []
    for p in raw:
        if not pts or abs(p[0] - pts[-1][0]) > 1e-9 or abs(p[1] - pts[-1][1]) > 1e-9:
            pts.append(p)
    if len(pts) > 1 and abs(pts[0][0] - pts[-1][0]) < 1e-9 and abs(pts[0][1] - pts[-1][1]) < 1e-9:
        pts.pop()
    return pts


def rect_xz(x0, x1, z0, z1):
    """CCW rectangle profile in the (X, Z) plane, viewed from -Y (for extrude_y)."""
    return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]


class Kit:
    """Accumulates shared-vertex closed primitives for one module."""

    def __init__(self, name):
        self.name = name
        self.v = []
        self.f = []
        self.m = []

    def _face(self, idxs, mat):
        self.f.append(tuple(idxs))
        self.m.append(mat)

    def quad(self, a, b, c, d, mat):
        i = len(self.v)
        self.v += [tuple(a), tuple(b), tuple(c), tuple(d)]
        self._face((i, i + 1, i + 2, i + 3), mat)

    def box(self, x0, x1, y0, y1, z0, z1, mat):
        if x1 < x0:
            x0, x1 = x1, x0
        if y1 < y0:
            y0, y1 = y1, y0
        if z1 < z0:
            z0, z1 = z1, z0
        i = len(self.v)
        self.v += [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
                   (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
        for f in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (3, 0, 4, 7), (1, 2, 6, 5)):
            self._face(tuple(i + k for k in f), mat)

    def prism_z(self, pts, z0, z1, mat):
        """Extrude a CCW XY polygon (viewed from +Z) from z0 to z1."""
        n = len(pts)
        i = len(self.v)
        self.v += [(x, y, z0) for x, y in pts] + [(x, y, z1) for x, y in pts]
        self._face([i + k for k in reversed(range(n))], mat)
        self._face([i + n + k for k in range(n)], mat)
        for k in range(n):
            a, b = k, (k + 1) % n
            self._face((i + a, i + b, i + n + b, i + n + a), mat)

    def extrude_y(self, prof, y0, y1, mat, z0=0.0, z1=0.0):
        """Extrude a CCW (X, Z) profile along Y. The profile is shifted by z0 at y0 and z1 at y1
        (linear slope) so the same cross-section makes a level slab or a ramp."""
        n = len(prof)
        i = len(self.v)
        self.v += [(x, y0, z + z0) for x, z in prof] + [(x, y1, z + z1) for x, z in prof]
        # caps as triangle fans from profile vertex 0: concave profiles (curb + bullnose) stay
        # valid for Unity's importer, which discards self-intersecting n-gons
        for k in range(1, n - 1):
            self._face((i, i + k, i + k + 1), mat)
            self._face((i + n, i + n + k + 1, i + n + k), mat)
        for k in range(n):
            a, b = k, (k + 1) % n
            self._face((i + a, i + n + a, i + n + b, i + b), mat)

    def cyl_z(self, cx, cy, r, z0, z1, mat, sides=8, r_top=None):
        r1 = r if r_top is None else r_top
        i = len(self.v)
        for s in range(sides):
            a = 2.0 * math.pi * s / sides
            self.v.append((cx + r * math.cos(a), cy + r * math.sin(a), z0))
        for s in range(sides):
            a = 2.0 * math.pi * s / sides
            self.v.append((cx + r1 * math.cos(a), cy + r1 * math.sin(a), z1))
        self._face([i + s for s in reversed(range(sides))], mat)
        self._face([i + sides + s for s in range(sides)], mat)
        for s in range(sides):
            a, b = s, (s + 1) % sides
            self._face((i + a, i + b, i + sides + b, i + sides + a), mat)

    def cyl_y(self, x, z, r, y0, y1, mat, sides=8):
        i = len(self.v)
        for s in range(sides):
            a = 2.0 * math.pi * s / sides
            self.v.append((x + r * math.cos(a), y0, z + r * math.sin(a)))
        for s in range(sides):
            a = 2.0 * math.pi * s / sides
            self.v.append((x + r * math.cos(a), y1, z + r * math.sin(a)))
        self._face([i + s for s in range(sides)], mat)
        self._face([i + sides + s for s in reversed(range(sides))], mat)
        for s in range(sides):
            a, b = s, (s + 1) % sides
            self._face((i + a, i + sides + a, i + sides + b, i + b), mat)

    def beam(self, p1, p2, w, h, mat, up=(0.0, 0.0, 1.0)):
        """Oriented box from p1 to p2 with cross-section w x h."""
        p1 = Vector(p1)
        p2 = Vector(p2)
        d = p2 - p1
        L = d.length
        if L < 1e-6:
            return
        e1 = d / L
        upv = Vector(up)
        if abs(e1.dot(upv)) > 0.95:
            upv = Vector((0.0, 1.0, 0.0)) if abs(e1.y) < 0.9 else Vector((1.0, 0.0, 0.0))
        e2 = upv.cross(e1).normalized()
        e3 = e1.cross(e2).normalized()
        mid = (p1 + p2) * 0.5

        def pt(a, b, c):
            return tuple(mid + e1 * (a * L * 0.5) + e2 * (b * w * 0.5) + e3 * (c * h * 0.5))

        i = len(self.v)
        self.v += [pt(-1, -1, -1), pt(1, -1, -1), pt(1, 1, -1), pt(-1, 1, -1),
                   pt(-1, -1, 1), pt(1, -1, 1), pt(1, 1, 1), pt(-1, 1, 1)]
        for f in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (3, 0, 4, 7), (1, 2, 6, 5)):
            self._face(tuple(i + k for k in f), mat)


# ---------------------------------------------------------------------------- facade helpers
# face: 'F' normal -Y (plane y) | 'B' normal +Y (plane y) | 'L' normal -X (plane x) | 'R' normal +X
# u = horizontal coordinate along the wall (x on F/B, y on L/R), z = height.

def slab(k, face, plane, t, ua, ub, za, zb, mat, out=0.0, inn=None):
    d_in = t if inn is None else inn
    if face == "F":
        k.box(ua, ub, plane - out, plane + d_in, za, zb, mat)
    elif face == "B":
        k.box(ua, ub, plane - d_in, plane + out, za, zb, mat)
    elif face == "L":          # wall faces -X: outward is -X, inward is +X
        k.box(plane - out, plane + d_in, ua, ub, za, zb, mat)
    elif face == "R":          # wall faces +X: outward is +X, inward is -X
        k.box(plane - d_in, plane + out, ua, ub, za, zb, mat)


def wall_openings(k, face, plane, t, u0, u1, z0, z1, openings, mat="Stucco"):
    """Wall slab with real openings: piers between them, sill bands below and header bands above.
    Openings must not overlap in `u` (build one facade() call per floor for stacked windows)."""
    prev_b = None
    cur = u0
    for (a, b, c, d) in sorted(openings):
        if prev_b is not None and a < prev_b - 1e-6:
            raise ValueError("wall_openings: openings overlap in u (%s after %.3f) - call per floor" % ((a, b, c, d), prev_b))
        prev_b = b
        if a > cur + 1e-6:
            slab(k, face, plane, t, cur, a, z0, z1, mat)
        if c > z0 + 1e-6:
            slab(k, face, plane, t, a, b, z0, c, mat)
        if d < z1 - 1e-6:
            slab(k, face, plane, t, a, b, d, z1, mat)
        cur = b
    if cur < u1 - 1e-6:
        slab(k, face, plane, t, cur, u1, z0, z1, mat)


def glass_pane(k, face, plane, ua, ub, za, zb, recess=0.22):
    slab(k, face, plane, 0.04, ua - 0.06, ub + 0.06, za - 0.06, zb + 0.06, "DarkGlass", out=-recess)


def frame_unit(k, face, plane, ua, ub, za, zb, fw=0.075, mullions=1, transom=False, mat="Trim"):
    out, inn = 0.035, 0.15
    slab(k, face, plane, 0.06, ua - fw, ua, za - fw, zb + fw, mat, out=out, inn=inn)
    slab(k, face, plane, 0.06, ub, ub + fw, za - fw, zb + fw, mat, out=out, inn=inn)
    slab(k, face, plane, 0.06, ua - fw, ub + fw, zb, zb + fw, mat, out=out, inn=inn)
    slab(k, face, plane, 0.06, ua - fw, ub + fw, za - fw, za, mat, out=out, inn=inn)
    mw = 0.055
    for i in range(mullions):
        uc = ua + (ub - ua) * (i + 1) / (mullions + 1)
        slab(k, face, plane, 0.06, uc - mw * 0.5, uc + mw * 0.5, za, zb, mat, out=0.02, inn=0.12)
    if transom:
        zc = za + (zb - za) * 0.68
        slab(k, face, plane, 0.06, ua, ub, zc - mw * 0.5, zc + mw * 0.5, mat, out=0.02, inn=0.12)


def sill_unit(k, face, plane, ua, ub, za, mat="Trim"):
    slab(k, face, plane, 0.06, ua - 0.10, ub + 0.10, za - 0.08, za + 0.02, mat, out=0.085, inn=0.28)


def facade(k, face, plane, t, u0, u1, z0, z1, openings, mat="Stucco", mullions=1, transom=False,
           recess=0.22, fw=0.075, sill=True, frame=True):
    wall_openings(k, face, plane, t, u0, u1, z0, z1, openings, mat)
    for (a, b, c, d) in sorted(openings):
        glass_pane(k, face, plane, a, b, c, d, recess)
        if frame:
            frame_unit(k, face, plane, a, b, c, d, fw=fw, mullions=mullions, transom=transom)
        if sill:
            sill_unit(k, face, plane, a, b, c)


def storefront(k, face, plane, a, b, zf, zh, panes=3, recess=0.28):
    """Recessed ground-floor shop window: trim kick plate, dark glass, trim mullions + top rail."""
    slab(k, face, plane, 0.05, a, b, zf, zf + 0.34, "Trim", out=0.025, inn=recess + 0.06)
    slab(k, face, plane, 0.04, a - 0.04, b + 0.04, zf + 0.30, zh + 0.04, "DarkGlass", out=-recess)
    xs = [a, b] + [a + (b - a) * i / panes for i in range(1, panes)]
    for i, xc in enumerate(xs):
        if i == 0:
            lo, hi = xc - 0.02, xc + 0.09
        elif i == len(xs) - 1:
            lo, hi = xc - 0.09, xc + 0.02
        else:
            lo, hi = xc - 0.032, xc + 0.032
        slab(k, face, plane, 0.07, lo, hi, zf, zh + 0.05, "Trim", out=0.04, inn=recess + 0.06)
    slab(k, face, plane, 0.07, a, b, zh - 0.08, zh + 0.05, "Trim", out=0.045, inn=recess + 0.06)


def sign_band(k, face, plane, a, b, z0, z1, out=0.11):
    slab(k, face, plane, 0.08, a, b, z0, z1, "Trim", out=out, inn=0.14)


def awning_mounts(k, plane, stations, z_arm, arm_out=1.0, drop=0.62):
    """Retracted awning frame on a front wall (y = plane): trim wall plate, metal arms, brace and
    a front bar. Awning fabric hangs from the front bar at y = plane - arm_out, z = z_arm."""
    for (a, b) in stations:
        slab(k, "F", plane, 0.05, a, b, z_arm - 0.10, z_arm + 0.08, "Trim", out=0.055, inn=0.04)
        y_out = plane - arm_out
        k.beam((a, y_out, z_arm), (b, y_out, z_arm), 0.055, 0.075, "Metal")
        for i in range(3):
            x = a + (b - a) * i / 2.0
            k.beam((x, plane - 0.01, z_arm), (x, y_out, z_arm), 0.045, 0.055, "Metal")
            k.beam((x, plane - 0.01, z_arm - drop), (x, y_out + 0.04, z_arm - 0.02), 0.035, 0.04, "Metal")


def balcony(k, plane, ua, ub, z, depth=1.0, slab_t=0.14, rail_h=0.92):
    """Front balcony on a -Y wall: trim slab + metal railing."""
    slab(k, "F", plane, 0.04, ua - 0.12, ub + 0.12, z, z + slab_t, "Trim", out=depth, inn=0.12)
    zb = z + slab_t
    y = plane - depth + 0.04
    zt = zb + rail_h
    k.beam((ua, y, zt), (ub, y, zt), 0.055, 0.055, "Metal")
    k.beam((ua, y, zb + 0.11), (ub, y, zb + 0.11), 0.04, 0.04, "Metal")
    n = max(2, int(round((ub - ua) / 0.8)) + 1)
    for i in range(n):
        x = ua + (ub - ua) * i / (n - 1)
        k.beam((x, y, zb), (x, y, zt), 0.04, 0.04, "Metal")
    for x in (ua, ub):
        k.beam((x, plane - 0.05, zt), (x, y, zt), 0.055, 0.055, "Metal")
        k.beam((x, plane - 0.05, zb + 0.11), (x, y, zb + 0.11), 0.04, 0.04, "Metal")
        k.beam((x, plane - 0.05, zb), (x, plane - 0.05, zt), 0.04, 0.04, "Metal")


def cornice(k, face, plane, u0, u1, z0, z1, out=0.35, mat="Trim", inn=0.06):
    slab(k, face, plane, 0.10, u0, u1, z0, z1, mat, out=out, inn=inn)


def parapet_ring(k, x0, x1, y0, y1, z0, z1, t=0.30, mat="Stucco", coping=True, cp=0.055, ct=0.12):
    """Parapet walls around a rectangular roof + trim coping lip."""
    k.box(x0, x1, y0, y0 + t, z0, z1, mat)
    k.box(x0, x1, y1 - t, y1, z0, z1, mat)
    k.box(x0, x0 + t, y0 + t, y1 - t, z0, z1, mat)
    k.box(x1 - t, x1, y0 + t, y1 - t, z0, z1, mat)
    if coping:
        k.box(x0 - cp, x1 + cp, y0 - cp, y0 + t + cp, z1, z1 + ct, "Trim")
        k.box(x0 - cp, x1 + cp, y1 - t - cp, y1 + cp, z1, z1 + ct, "Trim")
        k.box(x0 - cp, x0 + t + cp, y0 + t + cp, y1 - t - cp, z1, z1 + ct, "Trim")
        k.box(x1 - t - cp, x1 + cp, y0 + t + cp, y1 - t - cp, z1, z1 + ct, "Trim")


# ---------------------------------------------------------------------------- mesh object + LOD + export

def box_uv(me):
    """Meter-scale box UVs: project each face along its dominant normal axis (local = module metres)."""
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers[0]
    verts = me.vertices
    loops = me.loops
    for poly in me.polygons:
        n = poly.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for li in poly.loop_indices:
            co = verts[loops[li].vertex_index].co
            if ax >= ay and ax >= az:
                u, v = co.y, co.z
            elif ay >= ax and ay >= az:
                u, v = co.x, co.z
            else:
                u, v = co.x, co.y
            uv.data[li].uv = (u, v)


def build_object(k, name, bevel_width=0.02):
    used = [mn for mn, *_ in MATS if mn in set(k.m)]
    remap = {mn: i for i, mn in enumerate(used)}
    me = bpy.data.meshes.new(name)
    me.from_pydata(k.v, [], k.f)
    me.update()
    for mn in used:
        me.materials.append(kit_material(mn))
    me.polygons.foreach_set("material_index", [remap[m] for m in k.m])
    me.update()
    me.validate(verbose=False)
    box_uv(me)
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.update()
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    if bevel_width > 0:
        b = obj.modifiers.new("Bevel", "BEVEL")
        b.width = bevel_width
        b.segments = 1
        b.limit_method = "ANGLE"
        b.angle_limit = math.radians(35.0)
        try:
            b.miter_outer = "MITER_ARC"
        except Exception:
            pass
        b.use_clamp_overlap = True
        # apply the Bevel, then drop zero-area faces it leaves on thin parts (glass panes):
        # Unity discards those slivers, so cleaning here keeps Blender and Unity tri counts equal
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        for m in list(obj.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)
        n_before = len(obj.data.polygons)
        removed = _drop_degenerate(obj.data)
        C.log("  %s: bevel applied, dropped %d zero-area faces (%d -> %d polys)" % (name, removed, n_before, len(obj.data.polygons)))
    C.add_weighted_normal(obj, mode="FACE_AREA", weight=50)
    return obj


def _drop_degenerate(me):
    """Delete zero-area faces left by the Bevel modifier on thin parts (no vertex is moved,
    so ground-flush faces stay flush)."""
    bm = bmesh.new()
    bm.from_mesh(me)
    n0 = len(bm.faces)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    dead = [f for f in bm.faces if f.calc_area() < 1e-9]
    if dead:
        bmesh.ops.delete(bm, geom=dead, context="FACES_ONLY")
    loose_e = [e for e in bm.edges if not e.link_faces]
    if loose_e:
        bmesh.ops.delete(bm, geom=loose_e, context="EDGES")
    loose_v = [v for v in bm.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    removed = n0 - len(bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()
    return removed


def finish_module(k, lod1_ratio=0.40, bevel=0.02, grid="", notes="", ground_tol=0.003):
    """Build <Asset>_LOD0 (+ optional _LOD1), export, verify, record. Returns the record."""
    asset = "V040_" + k.name
    C.reset_scene()
    _MAT_OBJS.clear()
    obj0 = build_object(k, asset + "_LOD0", bevel)
    bpy.context.view_layer.update()
    tris0 = C.tri_count(obj0, evaluated=True)
    objs = [obj0]
    tris1 = 0
    if lod1_ratio:
        # LOD1 = the same kit mesh built without bevels, decimated (non-destructive Decimate)
        # toward the target share of the full bevelled LOD0. The un-bevelled base is already
        # well below the target, so the ratio clamps to 1.0 and LOD1 stays a clean low-poly mesh.
        lod1 = build_object(k, asset + "_LOD1", bevel_width=0)
        base_tris = max(1, C.tri_count(lod1, evaluated=False))
        target = max(2, round(tris0 * lod1_ratio))
        mod = C.add_decimate(lod1, min(1.0, target / base_tris))
        tris1 = C.tri_count(lod1, evaluated=True)
        C.log("  %s LOD1: base(unbevelled)=%d target=%d got=%d ratio=%.3f (%.1f%% of LOD0)" % (
            asset, base_tris, target, tris1, mod.ratio, 100.0 * tris1 / max(1, tris0)))
        objs.append(lod1)

    out = os.path.join(C.OUT_DIR, asset + ".fbx").replace("\\", "/")
    C.export_fbx(out, objs)
    lo, hi = C.world_bbox(objs)
    expect = (0,) if not lod1_ratio else (0, 1)
    info = C.verify_export(out, asset, expect_lods=expect, ground_tol=ground_tol)
    mats = info["materials"]
    dims = [round(hi.x - lo.x, 2), round(hi.y - lo.y, 2), round(hi.z - lo.z, 2)]
    rec = dict(asset=asset, original_tris=tris0, note=notes + (" | " + grid if grid else ""),
               lod0_tris=tris0, lod1_tris=tris1, lod2_tris=0, materials=mats, fbx=C.rel(out),
               bbox_min=info["bbox_min"], bbox_max=info["bbox_max"], verify_ok=info["ok"],
               wheel_radius_m=None, verified_lods=info["lods"], size_xyz=dims)
    KIT_RECORDS.append(rec)
    C.log("%s tris lod0=%d lod1=%d size(x,y,z)=%s mats=%s" % (asset, tris0, tris1, dims, mats))
    return rec
