"""Probe the Blender 5.3 FBX exporter operator properties (one-off check)."""
import bpy

props = bpy.ops.export_scene.fbx.get_rna_type().properties
for p in props:
    if p.identifier == "rna_type":
        continue
    default = getattr(p, "default", None)
    if p.type == "ENUM":
        items = [i.identifier for i in p.enum_items]
        print("FBXPROP %-32s enum  default=%r items=%s" % (p.identifier, default, items))
    else:
        print("FBXPROP %-32s %-8s default=%r" % (p.identifier, p.type, default))
print("BLENDER", bpy.app.version_string)
