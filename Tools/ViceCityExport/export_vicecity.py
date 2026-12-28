"""Reuses the read-only Unreal MapGen Python generators to export the Vice City
map geometry as compact binary meshes (.vcmesh.bytes) and copies textures into
the Unity project under Assets/ViceCity.

Run from the Unity project root:
    python Tools/ViceCityExport/export_vicecity.py
"""
import os
import shutil
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
UNITY_PROJ = os.path.abspath(os.path.join(HERE, "..", ".."))
UNREAL_PROJ = os.path.abspath(os.path.join(UNITY_PROJ, "..", "GTA_VI_Mobile"))
MAPGEN = os.path.join(UNREAL_PROJ, "Tools", "MapGen")
TEX_SRC = os.path.join(UNREAL_PROJ, "Saved", "MapGen", "textures")

ASSETS = os.path.join(UNITY_PROJ, "Assets", "ViceCity")
DATA = os.path.join(ASSETS, "Data")
TEX = os.path.join(ASSETS, "Textures")

sys.path.insert(0, MAPGEN)
import g_road, g_beach, g_buildings, g_props, g_cars, g_sportscar, g_player  # noqa: E402


def to_unity_pos(p):
    # Unreal (X fwd, Y right, Z up) -> Unity (X right, Y up, Z fwd): proper rotation, no mirror.
    return (p[1], p[2], p[0])


def to_unity_n(n):
    return (n[1], n[2], n[0])


def write_mesh(mesh, out_path):
    """Write a meshkit.Mesh in Unity coordinates (Y up, left-handed)."""
    groups = []
    for mat in mesh._order:
        g = mesh.groups[mat]
        if not g["T"]:
            continue
        groups.append((mat, g))
    with open(out_path, "wb") as f:
        f.write(b"VCM1")
        f.write(struct.pack("<i", len(groups)))
        for mat, g in groups:
            mb = mat.encode("utf-8")
            f.write(struct.pack("<i", len(mb)))
            f.write(mb)
            n = len(g["V"])
            t = len(g["T"])
            f.write(struct.pack("<ii", n, t))
            # positions + normals
            buf = bytearray()
            for p in g["V"]:
                buf += struct.pack("<3f", *to_unity_pos(p))
            for nn in g["N"]:
                buf += struct.pack("<3f", *to_unity_n(nn))
            # uv0 (flip v: Unreal top-left -> Unity bottom-left)
            for u, v in g["UV0"]:
                buf += struct.pack("<2f", u, 1.0 - v)
            # uv1
            for u, v in g["UV1"]:
                buf += struct.pack("<2f", u, v)
            # vertex colors (RGBA)
            for c in g["C"]:
                buf += struct.pack("<4f", *c)
            # triangles: proper rotation keeps the original winding
            for a, b, c in g["T"]:
                buf += struct.pack("<3i", a, b, c)
            f.write(buf)
    tri = sum(len(g["T"]) for _, g in groups)
    print("  %-22s groups %2d  tris %6d  (%.1f KB)" % (os.path.basename(out_path), len(groups), tri, os.path.getsize(out_path) / 1024.0))


def copy_textures():
    subfolders = {
        "T_Facade_": "Facades",
        "T_Storefront_": "Storefronts",
        "T_Sign_": "Signs",
        "T_Skyline_": "Skyline",
        "T_Awning_": "Awnings",
        "T_StreetSign_": "Signs",
        "T_Clouds_": "Sky",
    }
    count = 0
    for fn in sorted(os.listdir(TEX_SRC)):
        if not fn.lower().endswith(".png"):
            continue
        sub = "Ground"
        for prefix, folder in subfolders.items():
            if fn.startswith(prefix):
                sub = folder
                break
        dst_dir = os.path.join(TEX, sub)
        os.makedirs(dst_dir, exist_ok=True)
        shutil.copyfile(os.path.join(TEX_SRC, fn), os.path.join(dst_dir, fn))
        count += 1
    print("copied %d textures into %s" % (count, TEX))


def main():
    os.makedirs(DATA, exist_ok=True)
    copy_textures()

    print("exporting environment meshes (reusing Unreal MapGen generators)...")
    env = [
        (g_road.build_road, "SM_Road"),
        (g_beach.build_beach, "SM_Beach"),
        (g_beach.build_ocean, "SM_Ocean"),
        (g_beach.build_foam, "SM_ShoreFoam"),
        (g_buildings.build_artdeco, "SM_ArtDeco_Strip"),
        (g_buildings.build_skyline_only, "SM_Skyline"),
        (g_props.build_street_props, "SM_StreetProps"),
        (g_props.build_palms, "SM_Palms"),
        (g_props.build_beach_props, "SM_BeachProps"),
        (g_cars.build_cars, "SM_ParkedCars"),
    ]
    for fn, name in env:
        write_mesh(fn(), os.path.join(DATA, name + ".vcmesh.bytes"))

    print("exporting character and sports car meshes...")
    gameplay = [
        (g_player.build_torso, "SM_Player_Torso"),
        (lambda: g_player.build_arm("SM_Player_ArmL"), "SM_Player_ArmL"),
        (lambda: g_player.build_arm("SM_Player_ArmR"), "SM_Player_ArmR"),
        (lambda: g_player.build_leg("SM_Player_LegL"), "SM_Player_LegL"),
        (lambda: g_player.build_leg("SM_Player_LegR"), "SM_Player_LegR"),
        (g_sportscar.build_body, "SM_SportsCar"),
        (g_sportscar.build_wheel, "SM_CarWheel"),
    ]
    for fn, name in gameplay:
        write_mesh(fn(), os.path.join(DATA, name + ".vcmesh.bytes"))
    print("done.")


if __name__ == "__main__":
    main()
