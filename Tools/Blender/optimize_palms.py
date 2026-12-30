"""v0.4.0 palm cleanup + wind-weight baking + LOD pipeline (Blender 5.3, headless).

Run:
  blender.exe --background --python Tools/Blender/optimize_palms.py

Input (read-only):  Assets/PalmTreePack/Models/Palm1/Palm_1_1.fbx
Output:             Assets/ViceCity/V040/Models/V040_Palm_1_1.fbx  (+ reports/palms_report.txt)

What it does:
  * merges duplicate vertices, drops loose geometry, keeps the 3 source material slots
    (Palm_Center, Palm_Trunk, Palm_Leaf)
  * fixes frond normals: every frond / crown card is wound so its front normal points into the
    upper hemisphere (no inside-out cards), then smooth normals are bent toward +Z (canopy
    lighting). The trunk gets smooth radial normals. With a two-sided foliage shader the
    underside then reads as a soft, evenly lit canopy from below, and the top gets the sun.
  * bakes a vertical height gradient into vertex colour R: 0 at the trunk base, 1 at the top of
    the frond tips (G = B = 0, A = 1, exported linear so Unity's color.r = 0..1 height)
  * builds LOD0 (cleaned full), LOD1 (~45 % tris), LOD2 (~20 % tris) with non-destructive
    Decimate on the vehicle/palm LOD objects (weighted tree parts collapse harder, frond cards
    keep most of their triangles so the silhouette stays full)

Axis: FBX export axis_forward='-Z', axis_up='Y'  ->  Blender +Z = Unity +Y (up), -Y = Unity +Z.
"""
import os
import sys
import math

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bl_common as C  # noqa: E402
import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Vector  # noqa: E402

ROOT = C.PROJECT
SRC_PALM = ROOT + "/Assets/PalmTreePack/Models/Palm1/Palm_1_1.fbx"

ASSET = "V040_Palm_1_1"
FOLIAGE_MATS = ("Palm_Leaf", "Palm_Center")
TARGETS = {1: 0.45, 2: 0.20}
LEAF_RATIO = {1: 0.80, 2: 0.50}

records = []


def mat_index(me, names):
    return {i for i, s in enumerate(me.materials) if s is not None and s.name in names}


def clean_topology(obj, merge_dist=0.0005):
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
    # Frond / crown cards: make every front face point into the upper hemisphere.
    foliage = mat_index(me, FOLIAGE_MATS)
    down = [f for f in bm.faces if f.material_index in foliage and f.normal.z < 0.0]
    if down:
        bmesh.ops.reverse_faces(bm, faces=down)
    bm.normal_update()
    for f in bm.faces:
        f.smooth = True
    bm.to_mesh(me)
    bm.free()
    me.update()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.update()
    return len(down)


def fix_normals(obj):
    """Trunk = smooth radial normals. Fronds / crown = smooth normals bent toward +Z."""
    me = obj.data
    foliage = mat_index(me, FOLIAGE_MATS)
    trunk = mat_index(me, ("Palm_Trunk",))
    nv = len(me.vertices)

    # trunk axis: mean (x, y) of trunk-only vertices
    tx = ty = n = 0.0
    for v in me.vertices:
        if all(p.material_index in trunk for p in v.link_faces) if hasattr(v, "link_faces") else False:
            pass
    # vertex -> set of material indices (via polygons)
    vmat = [set() for _ in range(nv)]
    for p in me.polygons:
        for vi in p.vertices:
            vmat[vi].add(p.material_index)
    for vi in range(nv):
        if vmat[vi] and vmat[vi] <= trunk:
            co = me.vertices[vi].co
            tx += co.x
            ty += co.y
            n += 1
    if n == 0:
        tx, ty, n = 0.0, 0.0, 1
    tx /= n
    ty /= n
    C.log("palm trunk axis at x=%.3f y=%.3f (trunk verts=%d)" % (tx, ty, n))

    normals = []
    up = Vector((0.0, 0.0, 1.0))
    for vi in range(nv):
        v = me.vertices[vi]
        vn = v.normal.copy()          # smooth area-weighted vertex normal after the face flip pass
        if vmat[vi] and vmat[vi] <= trunk:
            radial = Vector((v.co.x - tx, v.co.y - ty, 0.0))
            if radial.length > 1e-6:
                radial.normalize()
            else:
                radial = Vector((1.0, 0.0, 0.0))
            nn = (radial + up * 0.12).normalized()
        else:
            # foliage (and trunk/crown boundary): bend the normal toward the sky so the canopy
            # is lit softly; on back faces the shader flips it to a downward bounce normal.
            nn = vn + up * (0.35 if vn.z > 0.0 else 0.35 + abs(vn.z) * 0.55)
            nn.z = max(nn.z, 0.15)      # keep frond normals in the upper hemisphere
            nn.normalize()
        normals.append((nn.x, nn.y, nn.z))
    me.normals_split_custom_set_from_vertices(normals)
    me.update()


def bake_height_colors(obj):
    """Vertex colour R = vertical height gradient: 0 at the base, 1 at the highest frond tip."""
    me = obj.data
    zs = [v.co.z for v in me.vertices]
    z0, z1 = min(zs), max(zs)
    span = max(1e-6, z1 - z0)
    old = me.color_attributes.get("VertexColors")
    if old is not None:
        me.color_attributes.remove(old)
    col = me.color_attributes.new(name="VertexColors", type="BYTE_COLOR", domain="CORNER")
    data = col.data
    for li, loop in enumerate(me.loops):
        h = min(1.0, max(0.0, (me.vertices[loop.vertex_index].co.z - z0) / span))
        data[li].color = (h, 0.0, 0.0, 1.0)
    me.color_attributes.active_color = col
    me.color_attributes.render_color_index = 0
    me.update()
    C.log("palm vertex colour R gradient over z %.3f..%.3f m" % (z0, z1))


def tris_by_material(obj):
    out = {}
    for p in obj.data.polygons:
        name = obj.material_slots[p.material_index].material.name
        out[name] = out.get(name, 0) + max(1, len(p.vertices) - 2)
    return out


def split_by_material_apply_decimate(src, name, ratios):
    """Copy `src`, split a copy per material slot, apply a Decimate modifier on each part and
    join the parts back into one mesh object. Returns the joined object."""
    parts = []
    names = [s.material.name for s in src.material_slots]
    for mi, mn in enumerate(names):
        dup = C.duplicate_object(src, name + "__" + mn)
        for m in list(dup.modifiers):
            dup.modifiers.remove(m)
        bm = bmesh.new()
        bm.from_mesh(dup.data)
        bm.faces.ensure_lookup_table()
        kill = [f for f in bm.faces if f.material_index != mi]
        bmesh.ops.delete(bm, geom=kill, context="FACES")
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context="VERTS")
        bm.to_mesh(dup.data)
        bm.free()
        dup.data.update()
        C.add_decimate(dup, ratios[mn])
        C.select_only([dup])
        bpy.ops.object.modifier_apply(modifier=dup.modifiers[0].name)
        parts.append(dup)
    joined = C.join_objects(parts, name)
    return joined


def main():
    os.makedirs(C.OUT_DIR, exist_ok=True)
    C.reset_scene()
    objs = [o for o in C.import_fbx(SRC_PALM) if o.type == "MESH"]
    assert len(objs) == 1, "expected one mesh in Palm_1_1.fbx"
    palm = objs[0]
    C.bake_world([palm])
    src_mats = [s.material.name for s in palm.material_slots]
    orig_tris = C.tri_count(palm)

    flipped = clean_topology(palm, merge_dist=0.0005)
    C.log("palm: merged duplicates, flipped %d downward frond cards, materials=%s" % (flipped, src_mats))
    fix_normals(palm)
    bake_height_colors(palm)

    palm.name = "%s_LOD0" % ASSET
    palm.data.name = palm.name
    lod0_tris = C.tri_count(palm, evaluated=True)

    export_objs = [palm]
    lods = {0: lod0_tris}
    for k in (1, 2):
        per_mat = tris_by_material(palm)
        total = sum(per_mat.values())
        leaf = sum(v for m, v in per_mat.items() if m == "Palm_Leaf")
        woody = max(1, total - leaf)
        r_leaf = LEAF_RATIO[k]
        r_woody = max(0.03, (TARGETS[k] * total - r_leaf * leaf) / woody)
        ratios = {m: (r_leaf if m == "Palm_Leaf" else r_woody) for m in prev_mat_names(palm)}
        lod = split_by_material_apply_decimate(palm, "%s_LOD%d" % (ASSET, k), ratios)
        # decimation drops custom normals: rebuild them and rewrite the height colour
        fix_normals(lod)
        bake_height_colors(lod)
        export_objs.append(lod)
        lods[k] = C.tri_count(lod, evaluated=True)
        C.log("palm LOD%d: ratios=%s tris=%d (%.1f%% of LOD0)" % (
            k, {m: round(r, 3) for m, r in ratios.items()}, lods[k], 100.0 * lods[k] / max(1, lod0_tris)))

    out = os.path.join(C.OUT_DIR, ASSET + ".fbx").replace("\\", "/")
    C.export_fbx(out, export_objs, colors_type="LINEAR")

    # ---- verify by re-import
    info = C.verify_export(out, ASSET)
    C.reset_scene()
    chk = [o for o in C.import_fbx(out) if o.type == "MESH"]
    col_stats = None
    for o in chk:
        ca = o.data.color_attributes[0] if len(o.data.color_attributes) else None
        if ca is None:
            continue
        mw = o.matrix_world
        wco = [mw @ v.co for v in o.data.vertices]
        z0, z1 = min(c.z for c in wco), max(c.z for c in wco)
        # raw stored colour (color_srgb = the 8-bit values as written to the FBX / read by Unity)
        cols = [d.color_srgb for d in ca.data]
        lo_r = hi_r = None
        lo_z, hi_z = 1e9, -1e9
        for li, loop in enumerate(o.data.loops):
            z = wco[loop.vertex_index].z
            if z < lo_z:
                lo_z, lo_r = z, cols[li][0]
            if z > hi_z:
                hi_z, hi_r = z, cols[li][0]
        col_stats = dict(lo_z=round(lo_z, 3), hi_z=round(hi_z, 3), R_at_base=round(lo_r, 3), R_at_tip=round(hi_r, 3),
                         z0=round(z0, 3), z1=round(z1, 3), domain=ca.domain, dtype=ca.data_type, name=ca.name)
        C.log("palm vertex colour check (%s): %s" % (o.name, col_stats))
        break
    mats = info["materials"]
    C.log("PALM tris original=%d lod0=%d lod1=%d lod2=%d materials=%s" % (
        orig_tris, lods[0], lods[1], lods[2], mats))

    rec = dict(
        asset=ASSET, original_tris=orig_tris, note="Palm_1_1.fbx; vertex colour R = height 0..1 (linear)",
        lod0_tris=lods[0], lod1_tris=lods[1], lod2_tris=lods[2],
        materials=mats, fbx=C.rel(out),
        bbox_min=info["bbox_min"], bbox_max=info["bbox_max"], verify_ok=info["ok"],
        wheel_radius_m=None, verified_lods=info["lods"], vertex_color=col_stats,
    )
    C.save_records("assets.json", [rec])

    lines = ["%-20s %8s %7s %7s %7s %6s %6s  %s  [%s]" % (
        "asset", "original", "lod0", "lod1", "lod2", "r1", "r2", "fbx", "verify"),
        "%-20s %8d %7d %7d %7d %5.1f%% %5.1f%%  %s  [%s]" % (
            ASSET, orig_tris, lods[0], lods[1], lods[2], 100.0 * lods[1] / lods[0], 100.0 * lods[2] / lods[0],
            rec["fbx"], "OK" if rec["verify_ok"] else "FAIL"),
        "    materials: %s | bbox %s .. %s | vertex colour %s" % (
            ", ".join(mats), rec["bbox_min"], rec["bbox_max"], col_stats)]
    C.write_report("palms_report.txt", lines)
    for ln in lines:
        print(ln)
    C.log("PALMS DONE", "OK" if info["ok"] else "WITH PROBLEMS")
    if not info["ok"]:
        sys.exit(3)


def prev_mat_names(obj):
    return [s.material.name for s in obj.material_slots]


if __name__ == "__main__":
    main()
