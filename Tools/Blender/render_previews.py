"""QA preview renderer for exported FBXs (writes contact-sheet PNGs to the system temp folder).

Run:
  blender.exe --background --python Tools/Blender/render_previews.py -- <out_dir> <fbx[:mode]> ...

mode: 'car' (side + top + front-3/4), 'palm' (side + below + above), 'kit' (3/4 + side),
      'bridge' (3/4 + side). Every sheet is a horizontal strip of 3 views.
Uses Workbench (solid, material colours, studio light + cavity) so no image assets are needed.
"""
import os
import sys
import math
import tempfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bl_common as C  # noqa: E402
import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector  # noqa: E402

RES = (480, 360)

# Preview-only viewport colours (the real PBR look comes from the Unity materials).
PREVIEW_COLORS = {
    "Stucco": (0.93, 0.86, 0.72, 1), "DarkGlass": (0.04, 0.07, 0.11, 1), "Trim": (0.97, 0.97, 0.95, 1),
    "Asphalt": (0.11, 0.11, 0.12, 1), "Concrete": (0.55, 0.54, 0.51, 1), "Metal": (0.35, 0.38, 0.44, 1),
    "WoodDeck": (0.52, 0.34, 0.18, 1), "Car_Body": (0.85, 0.25, 0.12, 1), "Wheel": (0.06, 0.06, 0.06, 1),
    "Plastic": (0.08, 0.08, 0.09, 1), "Front_Window": (0.10, 0.16, 0.22, 1), "Windows": (0.10, 0.16, 0.22, 1),
    "Under_Car": (0.12, 0.10, 0.09, 1), "Mud": (0.22, 0.18, 0.14, 1), "Projector": (0.85, 0.9, 1.0, 1),
    "Front_Light": (0.9, 0.9, 0.75, 1), "Rear_Light": (0.75, 0.06, 0.05, 1), "Steel": (0.6, 0.62, 0.66, 1),
    "R1_Body": (0.1, 0.55, 0.62, 1), "R1_Wheel": (0.07, 0.07, 0.08, 1), "R1_Glass": (0.1, 0.17, 0.22, 1),
    "R1_Steering": (0.08, 0.08, 0.08, 1), "R1_HeadLight": (0.9, 0.92, 0.85, 1), "R1_RearLight": (0.8, 0.08, 0.05, 1),
    "Palm_Trunk": (0.45, 0.36, 0.26, 1), "Palm_Center": (0.28, 0.42, 0.16, 1), "Palm_Leaf": (0.20, 0.52, 0.18, 1),
}


def paint_preview_materials():
    for m in bpy.data.materials:
        base = m.name.split(".")[0]
        if base in PREVIEW_COLORS:
            m.diffuse_color = PREVIEW_COLORS[base]


def setup_render():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "MATERIAL"
    sc.display.shading.show_cavity = True
    sc.display.shading.cavity_type = "BOTH"
    sc.display.shading.show_shadows = False
    sc.display.shading.show_object_outline = False
    sc.display.shading.background_type = "VIEWPORT"
    sc.display.shading.background_color = (0.62, 0.70, 0.80)
    sc.render.resolution_x, sc.render.resolution_y = RES
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.render.film_transparent = False
    sc.world = bpy.data.worlds.new("W")
    sc.world.color = (0.62, 0.70, 0.80)


def add_camera(name, target, direction, ortho_scale):
    cam_data = bpy.data.cameras.new(name)
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho_scale
    cam_data.clip_end = 1000.0
    cam = bpy.data.objects.new(name, cam_data)
    bpy.context.scene.collection.objects.link(cam)
    d = Vector(direction).normalized()
    cam.location = Vector(target) + d * 120.0
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    return cam


def render_view(path, cam):
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def stitch(paths, out):
    imgs = []
    for p in paths:
        im = bpy.data.images.load(p)
        w, h = im.size
        a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
        imgs.append(a)
        bpy.data.images.remove(im)
    sheet = np.concatenate(imgs, axis=1)
    h, w, _ = sheet.shape
    o = bpy.data.images.new("sheet", w, h, alpha=True)
    o.pixels = sheet.ravel().tolist()
    o.filepath_raw = out
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)


def views_for(mode):
    # (name, direction from target toward camera, view up hint)
    if mode == "car":
        return [("side", (1, 0, 0.05)), ("front34", (-0.75, -1.0, 0.45)), ("rear34", (0.8, 1.0, 0.5))]
    if mode == "palm":
        return [("side", (1, -0.15, 0.08)), ("below", (0.55, -0.75, -0.85)), ("above", (0.55, -0.7, 0.95))]
    if mode == "bridge":
        return [("34", (0.85, -1.0, 0.55)), ("side", (1, 0, 0.12)), ("end", (0.25, -1.0, 0.35))]
    return [("34", (-0.8, -1.0, 0.55)), ("side", (1, 0.02, 0.15)), ("front", (0.05, -1.0, 0.25))]


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out_dir = args[0]
    os.makedirs(out_dir, exist_ok=True)
    tmp = tempfile.mkdtemp(prefix="v040_prev_")
    only_lod0 = True
    for spec in args[1:]:
        path, _, mode = spec.partition(":")
        mode = mode or "kit"
        C.reset_scene()
        setup_render()
        objs = [o for o in C.import_fbx(path) if o.type == "MESH"]
        paint_preview_materials()
        hide = []
        for o in objs:
            if "_LOD0" not in o.name:
                o.hide_render = True
                hide.append(o)
        shown = [o for o in objs if not o.hide_render]
        lo, hi = C.world_bbox(shown, evaluated=False)
        center = (lo + hi) * 0.5
        size = hi - lo
        maxdim = max(size.x, size.y, size.z)
        name = os.path.splitext(os.path.basename(path))[0]
        shots = []
        for vn, direction in views_for(mode):
            cam = add_camera("cam_" + vn, center, direction, maxdim * 1.18)
            p = os.path.join(tmp, "%s_%s.png" % (name, vn))
            render_view(p, cam)
            shots.append(p)
        out = os.path.join(out_dir, name + ".png")
        stitch(shots, out)
        print("PREVIEW", out, "size", tuple(round(v, 2) for v in size), flush=True)


if __name__ == "__main__":
    main()
