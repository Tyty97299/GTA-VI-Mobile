"""v0.4.0 modular Vice City / Leonida architecture kit (Blender 5.3, headless).

Run:
  blender.exe --background --python Tools/Blender/build_vice_city_kit.py

Builds beveled, real-world-scaled modules with meter-scale box UVs and exports them to
Assets/ViceCity/V040/Models/. Material slots: Stucco, DarkGlass, Trim, Asphalt, Concrete,
Metal, WoodDeck. Reports go to Tools/Blender/reports/kit_report.txt + assets.json.

Axis: every module has its front / low end / start at the origin, base at Z = 0 (Blender),
front facing -Y. After the shared FBX export (axis_forward='-Z', axis_up='Y') Blender -Y is
Unity +Z (forward), Blender +Z is Unity +Y (up).

Snap grid summary
  Hotels A/B/C         8 x 12 m footprint, front wall on the y = 0 plane, x in [-4, 4]
  Causeway_Span        24 m long (y -12..+12) x 12 m wide (x -6..+6), road surface z = 5.0,
                       lane markings, raised curbs 4.0..4.3, walkway to 5.5, Jersey barrier
                       5.5..6.0, guardrail to z 6.72, piers at y = +-6, light pads at
                       (x = +-4.9, y = +-6)
  Causeway_Ramp        48 m long (y 0..48) x 12 m wide, road z = 0 at y = 0 -> z = 5.0 at
                       y = 48 (10.4 %), same cross-section; piers at y = 22 and 40, light
                       pads at y = 24 and 42. Place so y = 48 meets a span end at z = 5.0.
  Road_Straight        8 m wide (x -4..4) x 12 m long (y 0..12), asphalt surface z = 0,
                       slab down to z = -0.25; tiles every 12 m along Y
  Road_Crosswalk       8 x 12 m, crosswalk bars in y 3.2..6.8, stop bar y 7.5..7.82
  Curb_Sidewalk        12 m long; origin on the road edge: gutter x -0.45..0, rounded curb
                       x 0..0.25 (top z 0.19), sidewalk x 0.25..2.05 (top z 0.18). Place the
                       origin at x = +-4.0 of a road tile (rotate 180 deg for the other side)
  Boardwalk_Plank      4 m wide (x -2..2) x 12 m long (y 0..12), plank tops at z = 0.18
"""
import os
import sys
import math

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bl_common as C  # noqa: E402
import kit_lib as K  # noqa: E402
from kit_lib import (Kit, slab, wall_openings, glass_pane, frame_unit, sill_unit, facade, storefront,  # noqa: E402
                     sign_band, awning_mounts, balcony, cornice, parapet_ring, chamfer_rect, rect_xz)

ELEV = 5.0            # causeway road surface height above grade
RAMP_LEN = 48.0       # ramp run for a 10.4 % grade


# ============================================================================ Art Deco hotels

def hotel_deco_a():
    """3-storey stepped Art Deco hotel, 8 x 12 m, two storefront bays, stepped crown."""
    k = Kit("Hotel_Deco_A")
    t = 0.30
    X0, X1, Y0, Y1 = -4.0, 4.0, 0.0, 12.0
    # front wall (faces -Y): ground storefronts + two upper window rows
    fac = [(-3.45, -0.40, 0.0, 3.30), (0.40, 3.45, 0.0, 3.30)]
    wall_openings(k, "F", Y0, t, X0, X1, 0.0, 4.2, fac, "Stucco")
    for (a, b, c, d) in fac:
        storefront(k, "F", Y0, a, b, 0.0, 3.30, panes=3)
        sign_band(k, "F", Y0, a - 0.18, b + 0.18, 3.30, 3.88)
    awning_mounts(k, Y0, [(-3.35, -0.50), (0.50, 3.35)], z_arm=3.16, arm_out=1.0, drop=0.62)
    up2 = [(-3.25, -1.65, 4.95, 6.85), (-0.80, 0.80, 4.95, 6.85), (1.65, 3.25, 4.95, 6.85)]
    up3 = [(a, b, c + 3.4, d + 3.4) for a, b, c, d in up2]
    facade(k, "F", Y0, t, X0, X1, 4.2, 7.6, up2, "Stucco", mullions=2, transom=True)
    facade(k, "F", Y0, t, X0, X1, 7.6, 11.0, up3, "Stucco", mullions=2, transom=True)
    # side walls (x = +-4)
    side2 = [(2.0, 3.8, 4.95, 6.85), (7.4, 9.2, 4.95, 6.85)]
    side3 = [(a, b, c + 3.4, d + 3.4) for a, b, c, d in side2]
    for face, plane in (("L", X0), ("R", X1)):
        slab(k, face, plane, t, Y0, Y1, 0.0, 4.2, "Stucco")
        facade(k, face, plane, t, Y0, Y1, 4.2, 7.6, side2, "Stucco", mullions=1, transom=True)
        facade(k, face, plane, t, Y0, Y1, 7.6, 11.0, side3, "Stucco", mullions=1, transom=True)
    # back wall (y = 12, faces +Y)
    back2 = [(-3.0, -1.6, 4.95, 6.85), (1.6, 3.0, 4.95, 6.85)]
    back3 = [(a, b, c + 3.4, d + 3.4) for a, b, c, d in back2]
    slab(k, "B", Y1, t, X0, X1, 0.0, 4.2, "Stucco")
    facade(k, "B", Y1, t, X0, X1, 4.2, 7.6, back2, "Stucco", mullions=1)
    facade(k, "B", Y1, t, X0, X1, 7.6, 11.0, back3, "Stucco", mullions=1)
    # protruding eyebrows + cornice
    cornice(k, "F", Y0, -4.08, 4.08, 7.50, 7.68, out=0.62)
    cornice(k, "F", Y0, -4.08, 4.08, 4.06, 4.22, out=0.48)
    cornice(k, "F", Y0, -4.10, 4.10, 10.92, 11.08, out=0.22)
    for face, plane in (("L", X0), ("R", X1)):
        cornice(k, face, plane, Y0, Y1, 7.50, 7.68, out=0.34)
        cornice(k, face, plane, Y0, Y1, 4.06, 4.22, out=0.26)
    # chamfered corner piers with trim caps
    for cx in (-3.76, 3.76):
        k.prism_z(chamfer_rect(cx - 0.44, cx + 0.44, -0.18, 0.70, 0.26, 0.26, 0.26, 0.26), 0.0, 12.45, "Stucco")
        k.prism_z(chamfer_rect(cx - 0.50, cx + 0.50, -0.24, 0.76, 0.28, 0.28, 0.28, 0.28), 12.45, 12.60, "Trim")
    # roof deck, parapet ring with lip, stepped ziggurat crown, flagpole
    k.box(-3.65, 3.65, 0.35, 11.65, 10.72, 11.0, "Concrete")
    parapet_ring(k, X0, X1, Y0, Y1, 11.0, 11.95)
    k.box(-2.45, 2.45, 1.1, 9.2, 11.0, 12.55, "Stucco")
    k.box(-2.53, 2.53, 1.02, 9.28, 12.55, 12.69, "Trim")
    k.box(-1.35, 1.35, 1.8, 6.2, 12.69, 13.70, "Stucco")
    k.box(-1.43, 1.43, 1.72, 6.28, 13.70, 13.84, "Trim")
    k.cyl_z(0.0, 3.2, 0.13, 13.84, 14.10, "Metal", sides=8)
    k.cyl_z(0.0, 3.2, 0.05, 14.10, 16.0, "Metal", sides=8)
    return K.finish_module(
        k, lod1_ratio=0.40, grid="8 x 12 m, front y=0, base z=0",
        notes="3-storey stepped Art Deco hotel; 2 awning mount frames (z=3.16, out 1.0 m); 6 eyebrows")


def hotel_deco_b():
    """5-storey corner-tower hotel with streamline eyebrows, balconies and chamfered tower."""
    k = Kit("Hotel_Deco_B")
    t = 0.30
    X0, X1, Y0, Y1 = -4.0, 4.0, 0.0, 12.0
    floors = [4.4, 7.4, 10.4, 13.4]
    top = 16.4
    # front ground floor storefronts
    fac = [(-3.45, -0.70, 0.0, 3.45), (0.70, 3.45, 0.0, 3.45)]
    wall_openings(k, "F", Y0, t, X0, X1, 0.0, floors[0], fac, "Stucco")
    for (a, b, c, d) in fac:
        storefront(k, "F", Y0, a, b, 0.0, 3.45, panes=3)
        sign_band(k, "F", Y0, a - 0.16, b + 0.16, 3.45, 4.02)
    awning_mounts(k, Y0, [(-3.35, -0.80), (0.80, 3.35)], z_arm=3.30, arm_out=1.0, drop=0.62)
    # upper floors: 4 bays on the front, 2 on each side, 2 at the back (one facade() call per floor)
    bays_x = [(-3.40, -2.10), (-1.50, -0.20), (0.20, 1.50), (2.10, 3.40)]
    bays_y = [(2.2, 3.8), (7.2, 8.8)]
    back = [(-2.6, -1.2), (1.2, 2.6)]
    for face, plane in (("L", X0), ("R", X1)):
        slab(k, face, plane, t, Y0, Y1, 0.0, floors[0], "Stucco")
    slab(k, "B", Y1, t, X0, X1, 0.0, floors[0], "Stucco")
    for i, zf in enumerate(floors):
        z_hi = floors[i + 1] if i + 1 < len(floors) else top
        z_a, z_b = zf + 0.90, zf + 2.60
        facade(k, "F", Y0, t, X0, X1, zf, z_hi, [(a, b, z_a, z_b) for (a, b) in bays_x], "Stucco", mullions=1)
        for face, plane in (("L", X0), ("R", X1)):
            facade(k, face, plane, t, Y0, Y1, zf, z_hi, [(a, b, z_a, z_b) for (a, b) in bays_y], "Stucco", mullions=1)
        facade(k, "B", Y1, t, X0, X1, zf, z_hi, [(a, b, z_a, z_b) for (a, b) in back], "Stucco", mullions=1)
    # continuous streamline eyebrows at every floor line + top cornice
    for zf in floors:
        cornice(k, "F", Y0, -4.10, 4.10, zf - 0.03, zf + 0.14, out=0.42)
        for face, plane in (("L", X0), ("R", X1)):
            cornice(k, face, plane, Y0, Y1, zf - 0.03, zf + 0.14, out=0.30)
        cornice(k, "B", Y1, X0, X1, zf - 0.03, zf + 0.14, out=0.22)
    cornice(k, "F", Y0, -4.10, 4.10, top - 0.12, top + 0.05, out=0.30)
    # vertical centre fin
    k.box(-0.26, 0.26, -0.16, 0.04, floors[0], top + 0.30, "Stucco")
    k.box(-0.32, 0.32, -0.20, 0.04, top + 0.30, top + 0.46, "Trim")
    # balconies on floors 2 and 3 (middle bays)
    for zf in (floors[1], floors[2]):
        for (a, b) in bays_x[1:3]:
            balcony(k, Y0, a, b, zf + 0.16, depth=0.95)
    # front-left chamfered corner column
    k.prism_z(chamfer_rect(-4.22, -3.36, -0.16, 0.70, 0.26, 0.26, 0.26, 0.26), 0.0, 17.25, "Stucco")
    k.prism_z(chamfer_rect(-4.28, -3.30, -0.22, 0.76, 0.28, 0.28, 0.28, 0.28), 17.25, 17.40, "Trim")
    # roof + parapet ring
    k.box(-3.68, 3.68, 0.32, 11.68, top - 0.25, top, "Concrete")
    parapet_ring(k, X0, X1, Y0, Y1, top, 17.20)
    # corner tower: chamfered prism (big front-right chamfer), upper step, trim copings
    k.prism_z(chamfer_rect(0.55, 4.38, -0.36, 4.75, 0.38, 1.02, 0.36, 0.20), top, 18.10, "Stucco")
    k.prism_z(chamfer_rect(0.47, 4.46, -0.44, 4.83, 0.40, 1.06, 0.38, 0.22), 18.10, 18.24, "Trim")
    k.prism_z(chamfer_rect(0.98, 3.95, 0.08, 4.30, 0.62, 0.62, 0.62, 0.62), 18.24, 19.15, "Stucco")
    k.prism_z(chamfer_rect(0.90, 4.03, 0.0, 4.38, 0.65, 0.65, 0.65, 0.65), 19.15, 19.29, "Trim")
    # tower slot windows (dark glass strips with trim lintel/sill)
    for xc in (1.55, 2.42, 3.28):
        k.box(xc - 0.13, xc + 0.13, -0.40, -0.33, 16.85, 17.90, "DarkGlass")
        k.box(xc - 0.21, xc + 0.21, -0.42, -0.35, 17.90, 18.00, "Trim")
        k.box(xc - 0.21, xc + 0.21, -0.42, -0.35, 16.75, 16.85, "Trim")
    # flagpole
    k.cyl_z(2.46, 2.0, 0.14, 19.29, 19.58, "Metal", sides=8)
    k.cyl_z(2.46, 2.0, 0.05, 19.58, 21.6, "Metal", sides=8)
    return K.finish_module(
        k, lod1_ratio=0.40, grid="8 x 12 m, front y=0, base z=0",
        notes="5-storey corner-tower hotel; chamfered tower, 4 streamline eyebrows, 4 balconies, awning mounts (z=3.30)")

def hotel_deco_c():
    """2-storey streamline beach hotel: ribbon windows, deep wrap-around eyebrows, stepped roof."""
    k = Kit("Hotel_Deco_C")
    t = 0.30
    X0, X1, Y0, Y1 = -4.0, 4.0, 0.0, 12.0
    gz, uz0, uz1 = 4.0, 4.0, 7.2
    # front ground floor storefronts
    fac = [(-3.35, -0.35, 0.0, 3.05), (0.35, 3.35, 0.0, 3.05)]
    wall_openings(k, "F", Y0, t, X0, X1, 0.0, gz, fac, "Stucco")
    for (a, b, c, d) in fac:
        storefront(k, "F", Y0, a, b, 0.0, 3.05, panes=3)
        sign_band(k, "F", Y0, a - 0.16, b + 0.16, 3.05, 3.62)
    awning_mounts(k, Y0, [(-3.25, -0.45), (0.45, 3.25)], z_arm=2.92, arm_out=1.0, drop=0.60)
    # upper floor ribbon windows
    up = [(-3.30, -1.30, 4.95, 6.35), (-0.95, 0.95, 4.95, 6.35), (1.30, 3.30, 4.95, 6.35)]
    facade(k, "F", Y0, t, X0, X1, uz0, uz1, up, "Stucco", mullions=2)
    slab(k, "F", Y0, 0.06, -3.46, 3.46, 4.86, 4.97, "Trim", out=0.10, inn=0.28)
    side = [(2.1, 4.0, 4.95, 6.35), (7.1, 9.0, 4.95, 6.35)]
    for face, plane in (("L", X0), ("R", X1)):
        slab(k, face, plane, t, Y0, Y1, 0.0, uz0, "Stucco")
        facade(k, face, plane, t, Y0, Y1, uz0, uz1, side, "Stucco", mullions=1)
    back = [(-2.8, -1.3, 4.95, 6.35), (1.3, 2.8, 4.95, 6.35)]
    slab(k, "B", Y1, t, X0, X1, 0.0, uz0, "Stucco")
    facade(k, "B", Y1, t, X0, X1, uz0, uz1, back, "Stucco", mullions=1)
    # deep eyebrow at the storefront line + chamfered roof-slab collar (wrap-around eyebrow)
    cornice(k, "F", Y0, -4.34, 4.34, 4.00, 4.17, out=0.66)
    for face, plane in (("L", X0), ("R", X1)):
        cornice(k, face, plane, Y0, Y1, 4.00, 4.17, out=0.36)
    k.prism_z(chamfer_rect(-4.38, 4.38, -0.62, 12.38, 0.55, 0.55, 0.55, 0.55), uz1, uz1 + 0.20, "Trim")
    # parapet + stepped streamline centre
    parapet_ring(k, X0, X1, Y0, Y1, uz1 + 0.20, 8.20)
    k.box(-2.65, 2.65, 0.02, 0.42, uz1 + 0.20, 9.25, "Stucco")
    k.box(-2.73, 2.73, -0.05, 0.50, 9.25, 9.39, "Trim")
    for sx in (-1, 1):
        k.box(2.65 * sx, 3.62 * sx, 0.02, 0.42, uz1 + 0.20, 8.78, "Stucco")
        k.box(2.73 * sx, 3.70 * sx, -0.05, 0.50, 8.78, 8.92, "Trim")
    # chamfered corner piers (front with trim caps, back plain)
    for cx in (-3.76, 3.76):
        k.prism_z(chamfer_rect(cx - 0.46, cx + 0.46, -0.20, 0.72, 0.32, 0.32, 0.32, 0.32), 0.0, 8.42, "Stucco")
        k.prism_z(chamfer_rect(cx - 0.52, cx + 0.52, -0.26, 0.78, 0.34, 0.34, 0.34, 0.34), 8.42, 8.57, "Trim")
    for cx in (-3.74, 3.74):
        k.prism_z(chamfer_rect(cx - 0.36, cx + 0.36, 11.44, 12.20, 0.24, 0.24, 0.24, 0.24), 0.0, uz1 + 0.20, "Stucco")
    # rooftop penthouse with louver
    k.box(-1.7, 1.7, 2.2, 7.0, uz1 + 0.20, 9.05, "Stucco")
    k.box(-1.78, 1.78, 2.12, 7.08, 9.05, 9.19, "Trim")
    k.box(-0.72, 0.72, 2.05, 2.22, 7.65, 8.40, "Metal")
    return K.finish_module(
        k, lod1_ratio=0.40, grid="8 x 12 m, front y=0, base z=0",
        notes="2-storey streamline hotel; ribbon windows, wrap-around eyebrows, stepped parapet, awning mounts (z=2.92)")


# ============================================================================ Causeway bridge

def barrier_profile(x_in, x_out, z0):
    """Jersey barrier, base x_in..x_out (0.5 m), 0.18 m top, 0.85 m tall, CCW in (X, Z) from -Y."""
    pts = [(x_in, z0), (x_out, z0), (x_out, z0 + 0.40), (x_out - 0.22, z0 + 0.65),
           (x_out - 0.22, z0 + 0.85), (x_out - 0.40, z0 + 0.85), (x_out - 0.40, z0 + 0.65), (x_in, z0 + 0.40)]
    return pts


def mirror_x(prof):
    return [(-x, z) for x, z in reversed(prof)]


def causeway_section(k, y0, y1, za, zb):
    """Level (za == zb) or sloped (za -> zb) causeway cross-section, all z relative to road top."""
    ext = k.extrude_y
    # asphalt carriageway (top at road level 0)
    ext(rect_xz(-4.0, 4.0, -0.10, 0.0), y0, y1, "Asphalt", za, zb)
    # concrete deck slab + two box girders under it
    ext(rect_xz(-6.0, 6.0, -0.80, -0.10), y0, y1, "Concrete", za, zb)
    ext(rect_xz(1.8, 2.8, -1.35, -0.80), y0, y1, "Concrete", za, zb)
    ext(rect_xz(-2.8, -1.8, -1.35, -0.80), y0, y1, "Concrete", za, zb)
    # raised curb + walkway strip (curb top +0.20, walkway top +0.15)
    walk_r = [(4.0, -0.10), (5.5, -0.10), (5.5, 0.15), (4.3, 0.15), (4.3, 0.20), (4.0, 0.20)]
    walk_l = [(-x, z) for x, z in reversed(walk_r)]
    ext(walk_r, y0, y1, "Concrete", za, zb)
    ext(walk_l, y0, y1, "Concrete", za, zb)
    # Jersey barriers on the walkway edge (top +1.00)
    ext(barrier_profile(5.5, 6.0, 0.15), y0, y1, "Concrete", za, zb)
    ext(mirror_x(barrier_profile(5.5, 6.0, 0.15)), y0, y1, "Concrete", za, zb)


def light_pad(k, x, y, z_base):
    """Concrete pad + metal base plate + 4 anchor bolts for a light pole."""
    k.box(x - 0.36, x + 0.36, y - 0.36, y + 0.36, z_base, z_base + 0.16, "Concrete")
    k.box(x - 0.22, x + 0.22, y - 0.22, y + 0.22, z_base + 0.16, z_base + 0.20, "Metal")
    for dx, dy in ((0.15, 0.15), (0.15, -0.15), (-0.15, 0.15), (-0.15, -0.15)):
        k.cyl_z(x + dx, y + dy, 0.028, z_base + 0.16, z_base + 0.25, "Metal", sides=6)


def pier(k, yc, deck_bottom):
    """Hammerhead pier: footing, chamfered column, tapered cap beam up to deck_bottom (girder soffit)."""
    k.box(-1.5, 1.5, yc - 1.5, yc + 1.5, 0.0, 0.5, "Concrete")
    k.prism_z(chamfer_rect(-0.85, 0.85, yc - 0.85, yc + 0.85, 0.28, 0.28, 0.28, 0.28), 0.5, deck_bottom - 0.42, "Concrete")
    cap_bot = deck_bottom - 0.55
    cap_top = deck_bottom
    prof = [(-1.05, cap_bot), (1.05, cap_bot), (5.2, cap_top - 0.42), (5.2, cap_top), (-5.2, cap_top), (-5.2, cap_top - 0.42)]
    k.extrude_y(prof, yc - 0.75, yc + 0.75, "Concrete")


def causeway_span():
    """24 m elevated bridge span, 12 m wide, road surface at z = 5.0, two hammerhead piers."""
    k = Kit("Causeway_Span")
    y0, y1 = -12.0, 12.0
    causeway_section(k, y0, y1, ELEV, ELEV)
    # piers at y = +-6 (deck soffit = ELEV - 1.35 = 3.65)
    for yc in (-6.0, 6.0):
        pier(k, yc, ELEV - 1.35)
    # guardrail posts + two metal rails on the barriers (barrier top = ELEV + 1.0)
    zt = ELEV + 1.0
    for sx in (-1.0, 1.0):
        x = 5.69 * sx
        for yp in (-10.0, -6.0, -2.0, 2.0, 6.0, 10.0):
            k.beam((x, yp, zt - 0.02), (x, yp, zt + 0.72), 0.07, 0.07, "Metal")
        k.beam((x, y0, zt + 0.66), (x, y1, zt + 0.66), 0.075, 0.065, "Metal")
        k.beam((x, y0, zt + 0.36), (x, y1, zt + 0.36), 0.05, 0.05, "Metal")
    # light-pole mounting pads on the walkways (x = +-4.9) beside both piers
    for sx in (-1.0, 1.0):
        for yp in (-6.0, 6.0):
            light_pad(k, 4.9 * sx, yp, ELEV + 0.15)
    # lane markings (Trim, 6 mm proud of the asphalt)
    for (xa, xb) in ((-3.80, -3.66), (3.66, 3.80)):
        k.box(xa, xb, y0, y1, ELEV, ELEV + 0.006, "Trim")
    for yd in (-12.0, -6.0, 0.0, 6.0):
        k.box(-0.07, 0.07, yd, yd + 3.0, ELEV, ELEV + 0.006, "Trim")
    return K.finish_module(
        k, lod1_ratio=0.40, bevel=0.02, grid="24 x 12 m (y -12..+12), road z=5.0, piers y=+-6",
        notes="elevated causeway span: asphalt deck, raised curbs, walkways, Jersey barriers, metal guardrails, 2 hammerhead piers, 4 light pads")


def causeway_ramp():
    """48 m ramp from grade (road z = 0 at y = 0) up to the span (road z = 5.0 at y = 48)."""
    k = Kit("Causeway_Ramp")
    y0, y1 = 0.0, RAMP_LEN

    def zr(y):
        return ELEV * y / RAMP_LEN

    causeway_section(k, y0, y1, 0.0, ELEV)
    # piers where the deck has clearance (y = 22 and 40)
    for yc in (22.0, 40.0):
        pier(k, yc, zr(yc) - 1.35)
    # guardrail posts (every 6 m) + sloped rails on the barriers
    for sx in (-1.0, 1.0):
        x = 5.69 * sx
        for yp in (3.0, 9.0, 15.0, 21.0, 27.0, 33.0, 39.0, 45.0):
            zt = zr(yp) + 1.0
            k.beam((x, yp, zt - 0.02), (x, yp, zt + 0.72), 0.07, 0.07, "Metal")
        k.beam((x, y0, zr(y0) + 1.66), (x, y1, zr(y1) + 1.66), 0.075, 0.065, "Metal")
        k.beam((x, y0, zr(y0) + 1.36), (x, y1, zr(y1) + 1.36), 0.05, 0.05, "Metal")
    # light-pole mounting pads on both walkways at y = 24 and 42
    for sx in (-1.0, 1.0):
        for yp in (24.0, 42.0):
            light_pad(k, 4.9 * sx, yp, zr(yp) + 0.15)
    # lane markings follow the slope: solid edge lines + 3 m dashes with 3 m gaps
    for (xa, xb) in ((-3.80, -3.66), (3.66, 3.80)):
        k.extrude_y(rect_xz(xa, xb, 0.0, 0.006), y0, y1, "Trim", 0.0, ELEV)
    for yd in (0.0, 6.0, 12.0, 18.0, 24.0, 30.0, 36.0, 42.0):
        k.extrude_y(rect_xz(-0.07, 0.07, 0.0, 0.006), yd, yd + 3.0, "Trim", zr(yd), zr(yd + 3.0))
    return K.finish_module(
        k, lod1_ratio=0.40, bevel=0.02, grid="48 x 12 m (y 0..48), road z 0 -> 5.0 (10.4 %), piers y=22/40",
        notes="causeway ramp: same cross-section as the span; 2 hammerhead piers, 4 light pads, sloped guardrails + markings; low-end substructure sits 1.35 m below grade (hidden)",
        ground_tol=1.36)

# ============================================================================ Road / curb / boardwalk modules

def road_slab(k):
    k.box(-4.0, 4.0, 0.0, 12.0, -0.25, 0.0, "Asphalt")


def road_straight():
    """Straight asphalt lane tile: 8 m wide x 12 m long, surface z = 0, slab 0.25 m thick."""
    k = Kit("Road_Straight")
    road_slab(k)
    for (xa, xb) in ((-3.78, -3.64), (3.64, 3.78)):
        k.box(xa, xb, 0.0, 12.0, 0.0, 0.006, "Trim")
    for yd in (0.75, 6.75):
        k.box(-0.07, 0.07, yd, yd + 3.0, 0.0, 0.006, "Trim")
    return K.finish_module(
        k, lod1_ratio=0, bevel=0.008, grid="8 x 12 m (x -4..4, y 0..12), road z=0, slab to z=-0.25",
        notes="straight 2-lane asphalt tile; centre dashes (3 m / 3 m) + solid edge lines; tiles every 12 m", ground_tol=0.26)


def road_crosswalk():
    """Crosswalk tile: 8 m wide x 12 m long, 8 continental bars in y 3.2..6.8, stop bar, edge stubs."""
    k = Kit("Road_Crosswalk")
    road_slab(k)
    for i in range(8):
        xc = -3.5 + i * 1.0
        k.box(xc - 0.30, xc + 0.30, 3.2, 6.8, 0.0, 0.006, "Trim")
    k.box(-3.78, -0.20, 7.50, 7.82, 0.0, 0.006, "Trim")          # stop bar (approach lane)
    for (xa, xb) in ((-3.78, -3.64), (3.64, 3.78)):
        k.box(xa, xb, 0.0, 2.8, 0.0, 0.006, "Trim")
        k.box(xa, xb, 7.6, 12.0, 0.0, 0.006, "Trim")
    return K.finish_module(
        k, lod1_ratio=0, bevel=0.008, grid="8 x 12 m (x -4..4, y 0..12), road z=0, slab to z=-0.25",
        notes="crosswalk tile: 8 bars (0.6 m wide, 3.6 m long, 1.0 m pitch), stop bar y 7.5..7.82", ground_tol=0.26)


def curb_sidewalk():
    """Gutter edge + raised rounded curb + sidewalk, 12 m long. Origin on the road edge."""
    k = Kit("Curb_Sidewalk")
    # section profile (X, Z) CCW seen from -Y: gutter x -0.45..0, rounded curb x 0..0.25, sidewalk x 0.25..2.05
    prof = [(-0.45, -0.25), (2.05, -0.25), (2.05, 0.18), (0.25, 0.18), (0.25, 0.19), (0.12, 0.19)]
    cx, cz, r = 0.12, 0.07, 0.12                    # quarter-round bullnose, 90 deg -> 180 deg
    for i in range(1, 5):
        a = math.radians(90.0 + i * 22.5)
        prof.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    prof += [(0.0, 0.0), (-0.045, 0.0), (-0.10, -0.006), (-0.20, -0.008), (-0.32, -0.006), (-0.45, 0.0)]
    k.extrude_y(prof, 0.0, 12.0, "Concrete")
    return K.finish_module(
        k, lod1_ratio=0, bevel=0.012, grid="12 m long (y 0..12); gutter x -0.45..0, curb x 0..0.25, sidewalk x 0.25..2.05",
        notes="raised rounded curb (top z=0.19, R0.12 bullnose) + gutter channel (z 0..-0.008) + sidewalk (top z=0.18); origin on the road edge",
        ground_tol=0.26)


def boardwalk_plank():
    """Boardwalk tile: 4 m wide x 12 m long, 80 cross planks with 8 mm gaps, top z = 0.18."""
    k = Kit("Boardwalk_Plank")
    for i in range(80):
        y = i * 0.15
        lift = 0.002 * (i % 3)                       # subtle plank height variation (0..4 mm)
        k.box(-2.0, 2.0, y + 0.004, y + 0.146, 0.14, 0.18 + lift, "WoodDeck")
    for xc in (-1.46, 0.0, 1.46):
        k.box(xc - 0.09, xc + 0.09, 0.0, 12.0, 0.04, 0.14, "WoodDeck")
    for yb in (0.0, 11.88):
        k.box(-2.0, 2.0, yb, yb + 0.12, 0.0, 0.04, "WoodDeck")
    return K.finish_module(
        k, lod1_ratio=0, bevel=0.006, grid="4 x 12 m (x -2..2, y 0..12), plank tops z=0.18",
        notes="boardwalk tile: 80 planks (0.142 m + 8 mm gap), 3 stringers, 2 bearers; top flush with sidewalk (z=0.18)")


# ============================================================================ main

def main():
    os.makedirs(C.OUT_DIR, exist_ok=True)
    builders = [hotel_deco_a, hotel_deco_b, hotel_deco_c, causeway_span, causeway_ramp,
                road_straight, road_crosswalk, curb_sidewalk, boardwalk_plank]
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for b in builders:
        if only and b.__name__ not in only:
            continue
        b()
    C.save_records("assets.json", K.KIT_RECORDS)
    lines = ["%-22s %7s %7s %7s  %-28s %s" % ("asset", "lod0", "lod1", "lod2", "size x,y,z (m)", "materials  |  fbx  [verify]")]
    for r in K.KIT_RECORDS:
        lines.append("%-22s %7d %7d %7d  %-28s %s  |  %s  [%s]" % (
            r["asset"], r["lod0_tris"], r["lod1_tris"], r["lod2_tris"], r.get("size_xyz"),
            ", ".join(r["materials"]), r["fbx"], "OK" if r["verify_ok"] else "FAIL"))
        lines.append("    note: %s | bbox %s .. %s" % (r["note"], r["bbox_min"], r["bbox_max"]))
    C.write_report("kit_report.txt", lines)
    for ln in lines:
        print(ln)
    bad = [r["asset"] for r in K.KIT_RECORDS if not r["verify_ok"]]
    C.log("KIT DONE records=%d %s" % (len(K.KIT_RECORDS), "OK" if not bad else "FAILED: " + ", ".join(bad)))
    if bad:
        sys.exit(3)


if __name__ == "__main__":
    main()
