"""v0.4.0 vehicle optimisation + LOD pipeline (Blender 5.3, headless).

Run:
  blender.exe --background --python Tools/Blender/optimize_vehicles.py

Inputs (read-only, never overwritten):
  Assets/SportCar/Models/SportCar_3/Normal/SportCar_3.fbx  (SUV shell, no wheels)
  Assets/SportCar/Models/Wheel/Wheel.fbx                  (single wheel)
  Assets/HYPER SPORT/V1 Race Cars/R1/R1 FBX/R1 .fbx        (hyper car, already has wheel nodes)

Outputs (Assets/ViceCity/V040/Models/):
  V040_SportCar_3.fbx, V040_R1.fbx
  Tools/Blender/reports/vehicles_report.txt + assets.json

Axis convention: FBX export uses axis_forward='-Z', axis_up='Y'. Blender -Y (front) becomes
Unity +Z (forward), Blender +Z becomes Unity +Y (up), Blender +X (car's left) becomes Unity -X.
So in this script: front = -Y, up = +Z, tyres flush at Z = 0.

Object naming: <Asset>_LOD<k>_<Part>. Vehicle parts: Body + Wheel_FL / Wheel_FR / Wheel_RL /
Wheel_RR. Every wheel object has its origin at the tyre centre and its spin axis on local X so
CarController.cs can steer (Y) and spin (X) it.
"""
import os
import sys
import math

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bl_common as C  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector, Matrix  # noqa: E402

ROOT = C.PROJECT
SRC_SPORTCAR = ROOT + "/Assets/SportCar/Models/SportCar_3/Normal/SportCar_3.fbx"
SRC_WHEEL = ROOT + "/Assets/SportCar/Models/Wheel/Wheel.fbx"
SRC_R1 = ROOT + "/Assets/HYPER SPORT/V1 Race Cars/R1/R1 FBX/R1 .fbx"

LOD_RATIOS = (0.45, 0.20)

# SportCar_3 (Range-Rover-like SUV). Source is 8.73 units long (mud flaps at z=-1.549).
# Measured from a ray-cast side profile of the source mesh (probe_archmap.py):
#   front wheel-arch centre Y=-2.70, rear Y=+2.75, arch top Z=-0.10, fender outer |X|=1.95,
#   arch-fit wheel radius 0.70 units, wheel centre Z=-0.85 -> ground plane Z=-1.55.
SPORTCAR_LENGTH_M = 4.65          # real-world length target (metres)
SPORTCAR_AXLE_FRONT_U = -2.70
SPORTCAR_AXLE_REAR_U = 2.75
SPORTCAR_WHEEL_R_U = 0.70
SPORTCAR_GROUND_U = -1.55
SPORTCAR_FENDER_HALF_U = 1.95
SPORTCAR_TUCK_M = 0.012           # tyre outer face sits 12 mm inside the fender lip

# R1 hyper car: source is 6.17 m long; real-world compact hyper car = 4.56 m (same 0.74 factor
# the v0.3.4 scene used), 2.27 m wide, 1.03 m tall, tyre radius 0.355 m.
R1_SCALE = 0.74

records = []


def body_shell_clean(obj, sharp_deg=38.0, merge=0.0002):
    return C.clean_mesh(obj, merge_dist=merge, sharp_angle_deg=sharp_deg, weighted=True,
                        weighted_mode="FACE_AREA", weight=50)


# ============================================================================ SportCar_3

def build_sportcar():
    C.log("---- SportCar_3")
    C.reset_scene()
    parts = [o for o in C.import_fbx(SRC_SPORTCAR) if o.type == "MESH"]
    C.bake_world(parts)
    orig_tris = sum(C.tri_count(o) for o in parts)

    lo, hi = C.world_bbox(parts, evaluated=False)
    length_u = hi.y - lo.y
    s = SPORTCAR_LENGTH_M / length_u
    xc = 0.5 * (lo.x + hi.x)
    yc = 0.5 * (lo.y + hi.y)
    C.log("source bbox lo=%s hi=%s -> scale %.5f (length %.2f m)" % (
        tuple(round(v, 3) for v in lo), tuple(round(v, 3) for v in hi), s, length_u * s))
    assert abs(lo.z - SPORTCAR_GROUND_U) < 0.02, "ground plane mismatch: %.3f" % lo.z

    # Normalise the body shell: uniform scale, centre X/Y, put ground at Z=0 (tyres flush later).
    M_body = Matrix.Diagonal((s, s, s, 1.0)) @ Matrix.Translation((-xc, -yc, -SPORTCAR_GROUND_U))
    for o in parts:
        o.data.transform(M_body)
        o.data.update()

    # CarController.SetPaint looks for "Car_Body"; all other source slot names stay unchanged.
    C.remap_materials(parts, {"Body": "Car_Body"})
    body = C.join_objects(parts, "SportCarBody")
    body_shell_clean(body, sharp_deg=38.0, merge=0.0002)

    # ---- wheel source (Wheel.fbx: centre already at origin, spin axis X); imported into the same scene
    wheel_objs = [o for o in C.import_fbx(SRC_WHEEL) if o.type == "MESH"]
    C.bake_world(wheel_objs)
    wheel_src = wheel_objs[0]
    wlo, whi = C.world_bbox([wheel_src], evaluated=False)
    wheel_r_src = 0.25 * ((whi.y - wlo.y) + (whi.z - wlo.z))     # radius in Wheel.fbx metres
    wheel_half_w_src = 0.5 * (whi.x - wlo.x)
    wc = (wlo + whi) * 0.5
    wheel_src.data.transform(Matrix.Translation((-wc.x, -wc.y, -wc.z)))   # exact centre pivot
    wheel_src.data.update()
    wheel_r_m = SPORTCAR_WHEEL_R_U * s
    ws = wheel_r_m / wheel_r_src
    wheel_src.data.transform(Matrix.Diagonal((ws, ws, ws, 1.0)))
    wheel_src.data.update()
    C.remap_materials([wheel_src], {"wheel_H_Diffuse": "Wheel"})
    C.clean_mesh(wheel_src, merge_dist=0.0002, sharp_angle_deg=42.0, weighted=True)
    tyre_half_w_m = wheel_half_w_src * ws
    wheel_x = SPORTCAR_FENDER_HALF_U * s - tyre_half_w_m - SPORTCAR_TUCK_M
    axle_f = SPORTCAR_AXLE_FRONT_U * s
    axle_r = SPORTCAR_AXLE_REAR_U * s
    C.log("wheel: radius %.3f m (src %.3f -> scale %.3f), half width %.3f, X=+-%.3f, front Y=%.3f rear Y=%.3f" % (
        wheel_r_m, wheel_r_src, ws, tyre_half_w_m, wheel_x, axle_f, axle_r))
    wheel_pos = {
        "Wheel_FL": Vector((wheel_x, axle_f, wheel_r_m)),
        "Wheel_FR": Vector((-wheel_x, axle_f, wheel_r_m)),
        "Wheel_RL": Vector((wheel_x, axle_r, wheel_r_m)),
        "Wheel_RR": Vector((-wheel_x, axle_r, wheel_r_m)),
    }
    wheel_orig_tris = C.tri_count(wheel_src)

    # ---- assemble LODs (body + 4 wheels). LOD0 = cleaned full, LOD1 ~45 %, LOD2 ~20 %.
    asset = "V040_SportCar_3"
    lod0_tris = C.tri_count(body, evaluated=True)
    export_objs = []
    lod_info = {}

    # LOD0
    body.name = "%s_LOD0_Body" % asset
    body.data.name = body.name
    export_objs.append(body)
    for wn, pos in wheel_pos.items():
        w = C.duplicate_object(wheel_src, "%s_LOD0_%s" % (asset, wn))
        w.location = pos
        export_objs.append(w)

    # LOD1 / LOD2
    for k, ratio in enumerate(LOD_RATIOS, start=1):
        lb = C.make_decimated_lod(body, "%s_LOD%d_Body" % (asset, k), ratio)
        export_objs.append(lb)
        lw = C.make_decimated_lod(wheel_src, "%s_LOD%d_Wheel" % (asset, k), ratio)
        for wn, pos in wheel_pos.items():
            w = lw.copy()
            w.data = lw.data          # share one decimated wheel mesh across the 4 wheels
            w.name = "%s_LOD%d_%s" % (asset, k, wn)
            bpy.context.scene.collection.objects.link(w)
            w.location = pos
            export_objs.append(w)
        bpy.data.objects.remove(lw, do_unlink=True) if lw.users == 0 else None

    for k in range(3):
        lod_info[k] = sum(C.tri_count(o, evaluated=True) for o in export_objs if ("_LOD%d" % k) in o.name)

    # remove the template wheel (not exported)
    bpy.data.objects.remove(wheel_src, do_unlink=True)

    out = os.path.join(C.OUT_DIR, asset + ".fbx").replace("\\", "/")
    C.export_fbx(out, export_objs)

    info = C.verify_export(out, asset)
    mats = info["materials"]
    C.log("SportCar_3 tris original=%d lod0=%d lod1=%d lod2=%d materials=%s" % (
        orig_tris + 4 * wheel_orig_tris, lod_info[0], lod_info[1], lod_info[2], mats))
    records.append(dict(
        asset=asset,
        original_tris=orig_tris + 4 * wheel_orig_tris,
        note="%d shell + 4 x %d wheel from Wheel.fbx" % (orig_tris, wheel_orig_tris),
        lod0_tris=lod_info[0], lod1_tris=lod_info[1], lod2_tris=lod_info[2],
        materials=mats, fbx=C.rel(out),
        bbox_min=info["bbox_min"], bbox_max=info["bbox_max"], verify_ok=info["ok"],
        wheel_radius_m=round(wheel_r_m, 4), verified_lods=info["lods"],
    ))
    return info


# ============================================================================ R1

R1_MATS = {
    "Material.005": "R1_Body",
    "Material.074": "R1_Wheel",
    "Material.075": "R1_Glass",
    "Material.028": "R1_Steering",
    "Material.080": "R1_HeadLight",
    "Material.081": "R1_HeadLight",
    "Material.082": "R1_RearLight",
    "Material.083": "R1_RearLight",
}
R1_WHEEL_KEYS = {
    "FrontLeft": "Front left wheel",
    "FrontRight": "Front right wheel",
    "RearLeft": "Rear left wheel",
    "RearRight": "Rear right wheel",
}


def build_r1():
    C.log("---- R1")
    C.reset_scene()
    all_objs = [o for o in C.import_fbx(SRC_R1) if o.type == "MESH"]
    C.bake_world(all_objs)

    def lod0(name):
        for o in all_objs:
            if o.name == name:
                return o
        raise RuntimeError("missing source object " + name)

    wheels = {}
    for key, src_name in R1_WHEEL_KEYS.items():
        wheels[key] = lod0("R1 " + src_name + "_LOD0")
    body_parts = [lod0("R1_LOD0"), lod0("R1 Head lights_LOD0"), lod0("R1 Rear light_LOD0"),
                  lod0("R1 Steering wheel_LOD0"), lod0("R1 Windscreen_LOD0")]

    # Original source triangle count = the source LOD0 set (the FBX also carries old LOD1/LOD2).
    orig_tris = sum(C.tri_count(o) for o in body_parts) + sum(C.tri_count(o) for o in wheels.values())
    src_lod1 = sum(C.tri_count(o) for o in all_objs if "_LOD1" in o.name)
    src_lod2 = sum(C.tri_count(o) for o in all_objs if "_LOD2" in o.name)

    lo, hi = C.world_bbox(body_parts, evaluated=False)
    wlo = Vector((1e9, 1e9, 1e9))
    for w in wheels.values():
        l, _ = C.world_bbox([w], evaluated=False)
        wlo.z = min(wlo.z, l.z)
    s = R1_SCALE
    xc = 0.5 * (lo.x + hi.x)
    # centre the car on its wheelbase mid-point in Y so it spins about its centre
    y_front = sum(wheels[k].matrix_world.translation.y for k in ("FrontLeft", "FrontRight")) * 0.5
    y_rear = sum(wheels[k].matrix_world.translation.y for k in ("RearLeft", "RearRight")) * 0.5
    yc = 0.5 * (y_front + y_rear)
    M = Matrix.Diagonal((s, s, s, 1.0)) @ Matrix.Translation((-xc, -yc, -wlo.z))
    for o in body_parts + list(wheels.values()):
        o.data.transform(M)
        o.data.update()

    C.remap_materials(body_parts + list(wheels.values()), R1_MATS)
    body = C.join_objects(body_parts, "R1Body")
    body_shell_clean(body, sharp_deg=35.0, merge=0.0002)

    # Re-pivot every wheel on its own bounding-box centre (tyre centre = spin axis on X).
    wheel_centres = {}
    for key, w in wheels.items():
        C.clean_mesh(w, merge_dist=0.0002, sharp_angle_deg=42.0, weighted=True)
        wlo2, whi2 = C.world_bbox([w], evaluated=False)
        c = (wlo2 + whi2) * 0.5
        w.data.transform(Matrix.Translation((-c.x, -c.y, -c.z)))
        w.data.update()
        w.location = c
        wheel_centres[key] = c
        C.log("  wheel %-10s centre=(%.3f, %.3f, %.3f)" % (key, c.x, c.y, c.z))
    bpy.context.view_layer.update()
    for key, w in wheels.items():
        assert (w.location - wheel_centres[key]).length < 1e-5, "wheel pivot not applied"

    asset = "V040_R1"
    export_objs = []
    body.name = "%s_LOD0_Body" % asset
    body.data.name = body.name
    export_objs.append(body)
    for key, w in wheels.items():
        w.name = "%s_LOD0_Wheel_%s" % (asset, key)
        w.data.name = w.name
        export_objs.append(w)

    for k, ratio in enumerate(LOD_RATIOS, start=1):
        lb = C.make_decimated_lod(body, "%s_LOD%d_Body" % (asset, k), ratio)
        export_objs.append(lb)
        for key, w in wheels.items():
            lw = C.make_decimated_lod(w, "%s_LOD%d_Wheel_%s" % (asset, k, key), ratio)
            lw.location = wheel_centres[key]
            export_objs.append(lw)

    lod_info = {k: sum(C.tri_count(o, evaluated=True) for o in export_objs if ("_LOD%d" % k) in o.name) for k in range(3)}

    out = os.path.join(C.OUT_DIR, asset + ".fbx").replace("\\", "/")
    C.export_fbx(out, export_objs)
    info = C.verify_export(out, asset)
    mats = info["materials"]
    C.log("R1 tris original=%d lod0=%d lod1=%d lod2=%d (source LOD1=%d LOD2=%d) materials=%s" % (
        orig_tris, lod_info[0], lod_info[1], lod_info[2], src_lod1, src_lod2, mats))
    records.append(dict(
        asset=asset, original_tris=orig_tris,
        note="source LOD0 set; source LOD1=%d LOD2=%d replaced" % (src_lod1, src_lod2),
        lod0_tris=lod_info[0], lod1_tris=lod_info[1], lod2_tris=lod_info[2],
        materials=mats, fbx=C.rel(out),
        bbox_min=info["bbox_min"], bbox_max=info["bbox_max"], verify_ok=info["ok"],
        wheel_radius_m=None, verified_lods=info["lods"],
    ))
    return info


def main():
    os.makedirs(C.OUT_DIR, exist_ok=True)
    ok = True
    for fn in (build_sportcar, build_r1):
        info = fn()
        ok = ok and info["ok"]

    header = ["asset", "original", "lod0", "lod1", "lod2", "ratio1", "ratio2", "materials", "fbx", "verify"]
    lines = ["%-20s %8s %7s %7s %7s %6s %6s  %s" % tuple(header[:8]) + "  fbx / verify"]
    for r in records:
        r1 = r["lod1_tris"] / max(1, r["lod0_tris"])
        r2 = r["lod2_tris"] / max(1, r["lod0_tris"])
        lines.append("%-20s %8d %7d %7d %7d %5.1f%% %5.1f%%  %s  [%s]" % (
            r["asset"], r["original_tris"], r["lod0_tris"], r["lod1_tris"], r["lod2_tris"],
            100 * r1, 100 * r2, r["fbx"], "OK" if r["verify_ok"] else "FAIL"))
        lines.append("    note: %s | materials: %s | bbox %s .. %s" % (
            r["note"], ", ".join(r["materials"]), r["bbox_min"], r["bbox_max"]))
    C.write_report("vehicles_report.txt", lines)
    C.save_records("assets.json", records)
    for ln in lines:
        print(ln)
    C.log("VEHICLES DONE", "OK" if ok else "WITH PROBLEMS")
    if not ok:
        sys.exit(3)


if __name__ == "__main__":
    main()
