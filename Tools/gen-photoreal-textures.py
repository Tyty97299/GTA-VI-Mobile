#!/usr/bin/env python3
"""v0.3.3 photoreal texture generator (procedural, free tools only: numpy + Pillow).

Writes PBR sets into Assets/ViceCity/Textures/Photo:
  *_BC.png  albedo (sRGB)
  *_N.png   tangent-space normal map (OpenGL / Unity green up)
  *_G.png   metallic (R) + smoothness (A) data map (linear)
  *_E.png   emission map (sRGB)

Ground sets are built from scratch (tarmac, concrete paving, sand).
Facades, storefronts and building tiles are upgraded from the existing v0.3.2
textures: the window/trim/glass layout is detected from the old albedo so the
new maps line up pixel for pixel with the city geometry, then re-rendered with
stucco grain, grime streaks, recessed glass, bevel normals and gloss maps.
"""
import os
import sys
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEX = os.path.join(ROOT, "Assets", "ViceCity", "Textures")
OUT = os.path.join(TEX, "Photo")
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(20261229)


# ----------------------------------------------------------------------------- helpers
def load(path, mode="RGB"):
    return np.asarray(Image.open(path).convert(mode)).astype(np.float32) / 255.0


def save(arr, name):
    a = np.clip(arr, 0.0, 1.0)
    if a.ndim == 2:
        a = np.stack([a, a, a], -1)
    im = Image.fromarray((a * 255.0 + 0.5).astype(np.uint8))
    p = os.path.join(OUT, name)
    im.save(p, optimize=True)
    return p


def resize(arr, size):
    if arr.shape[0] == size and arr.shape[1] == size:
        return arr
    ch = arr.shape[2] if arr.ndim == 3 else 1
    a = arr if arr.ndim == 3 else arr[..., None]
    out = np.stack([np.asarray(Image.fromarray((a[..., c] * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)).astype(np.float32) / 255.0 for c in range(ch)], -1)
    return out[..., 0] if arr.ndim == 2 else out


def fbm(n, seed, base=4, octaves=5, persistence=0.5):
    """Tileable fractal value noise in 0..1."""
    r = np.random.default_rng(seed)
    out = np.zeros((n, n), np.float32)
    amp, tot = 1.0, 0.0
    f = max(4, int(base))
    for _ in range(octaves):
        g = r.random((f, f)).astype(np.float32)
        t = np.arange(n, dtype=np.float32) * f / n
        i0 = np.floor(t).astype(int) % f
        i1 = (i0 + 1) % f
        fr = (t - np.floor(t))[:, None]
        fr = fr * fr * fr * (fr * (fr * 6 - 15) + 10)
        a = g[i0][:, i0] * (1 - fr) + g[i0][:, i1] * fr
        b = g[i1][:, i0] * (1 - fr) + g[i1][:, i1] * fr
        v = a * (1 - fr.T) + b * fr.T
        out += v * amp
        tot += amp
        amp *= persistence
        f *= 2
    return out / tot


def blur(a, radius):
    """Tileable box blur (3 passes)."""
    if radius <= 0:
        return a
    n = a.shape[0]
    k = int(max(1, round(radius)))
    out = a.astype(np.float32).copy()
    for _ in range(3):
        for ax in (0, 1):
            c = np.cumsum(np.concatenate([out.take(range(n - k, n), axis=ax), out, out.take(range(0, k), axis=ax)], axis=ax), axis=ax)
            hi = c.take(range(2 * k, 2 * k + n), axis=ax)
            lo = c.take(range(n + k, n + k + n), axis=ax) if False else c.take(range(0, n), axis=ax)
            out = (hi - lo) / (2 * k + 1)
    return out


def box_blur(a, radius):
    if radius <= 0:
        return a
    n = a.shape[0]
    k = int(max(1, round(radius)))
    out = a.astype(np.float32)
    for _ in range(2):
        for ax in (0, 1):
            pad = np.concatenate([out.take(range(n - k, n), axis=ax), out, out.take(range(0, k), axis=ax)], axis=ax)
            c = np.cumsum(pad, axis=ax, dtype=np.float64)
            z = np.zeros_like(c.take(range(1), axis=ax))
            c = np.concatenate([z, c], axis=ax)
            out = ((c.take(range(2 * k + 1, 2 * k + 1 + n), axis=ax) - c.take(range(0, n), axis=ax)) / (2 * k + 1)).astype(np.float32)
    return out


def down_streak(mask, length):
    """Smear a mask downward (image rows go top->bottom; in Unity UV v=0 is the bottom, the PNG top row is v=1)."""
    out = mask.copy()
    acc = np.zeros_like(mask)
    for i in range(1, length + 1):
        acc = acc * 0.82 + np.roll(mask, i, axis=0) * 0.18
        out = np.maximum(out, acc * (1 - i / (length + 1.0)))
    return np.clip(out, 0, 1)


def normal_from_height(h, strength):
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5
    nx = -dx * strength
    ny = dy * strength  # PNG row 0 is +v (top) in Unity, so +row -> +v
    nz = np.ones_like(h)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    n = np.stack([nx / l, ny / l, nz / l], -1)
    return n * 0.5 + 0.5


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a + 1e-9), 0, 1)
    return t * t * (3 - 2 * t)


def gloss_map(metallic, smoothness, n):
    g = np.zeros((n, n, 4), np.float32)
    g[..., 0] = metallic
    g[..., 3] = smoothness
    # put smoothness also into G for shaders that read RGB roughness
    g[..., 1] = smoothness
    return g


# ----------------------------------------------------------------------------- ground: tarmac
def gen_tarmac(n=1024):
    grain = fbm(n, 11, base=256, octaves=2, persistence=0.6)           # fine aggregate
    stones = (fbm(n, 12, base=128, octaves=2, persistence=0.7) > 0.63).astype(np.float32)
    stones = box_blur(stones, 1)
    patch = box_blur(smoothstep(0.55, 0.72, fbm(n, 13, base=5, octaves=4)), 5)      # repaired asphalt patches
    blotch = fbm(n, 14, base=8, octaves=5)
    low = fbm(n, 15, base=4, octaves=4, persistence=0.6)
    # cracks: ridged noise thresholded into thin lines, two scales
    c1 = fbm(n, 16, base=5, octaves=5)
    c2 = fbm(n, 17, base=11, octaves=4)
    crack = np.clip(1.0 - np.abs(c1 - 0.5) * 60.0, 0, 1) * smoothstep(0.45, 0.65, fbm(n, 18, base=3, octaves=3))
    crack = np.maximum(crack, np.clip(1.0 - np.abs(c2 - 0.52) * 90.0, 0, 1) * smoothstep(0.5, 0.7, fbm(n, 19, base=3, octaves=3)) * 0.7)
    crack = box_blur(crack, 1)
    # tar seam (one horizontal joint line every half tile)
    yy = np.arange(n, dtype=np.float32)[:, None]
    seam = np.exp(-((np.minimum(yy % (n // 2), (n // 2) - (yy % (n // 2))) ** 2)) / 3.0) * np.ones((1, n), np.float32)
    # oil stains
    oil = box_blur(smoothstep(0.68, 0.86, fbm(n, 21, base=6, octaves=4)), 4)
    dirt = box_blur(smoothstep(0.58, 0.85, fbm(n, 22, base=7, octaves=4)), 3)

    base_v = 0.185 + 0.055 * (grain - 0.5) + 0.10 * (blotch - 0.5) + 0.035 * (low - 0.5)
    v = base_v + stones * 0.085 + patch * 0.012
    col = np.stack([v * 0.97, v * 0.985, v * 1.03], -1)
    # slight warm dust and cool patches
    col *= (0.92 + 0.16 * blotch)[..., None]
    col += dirt[..., None] * np.array([0.035, 0.030, 0.022], np.float32)
    # repair patch is a bit darker and fresher
    col *= (1.0 - 0.06 * patch)[..., None]
    # cracks + seam: dark crack line with lighter edges
    col *= (1.0 - 0.72 * crack)[..., None]
    col *= (1.0 - 0.45 * seam)[..., None]
    # oil: dark, slightly glossy
    col *= (1.0 - 0.55 * box_blur(oil, 2))[..., None]
    # worn wheel lanes: two soft lighter bands running along the road (v direction)
    xx = np.arange(n, dtype=np.float32)[None, :]
    lane = np.exp(-((np.sin(xx * np.pi * 2.0 / n) ** 2) - 0.15) ** 2 / 0.08)
    lane = box_blur(lane.astype(np.float32) * np.ones((n, 1), np.float32), 24)
    col *= (1.0 + 0.075 * (lane - 0.35))[..., None]

    # height
    h = 0.55 * box_blur(stones, 1) + 0.25 * (grain - 0.5) + 0.18 * (blotch - 0.5) + 0.06 * patch - 0.55 * crack - 0.22 * seam
    nmap = normal_from_height(h, 6.0)

    # metallic / smoothness
    smooth = 0.30 + 0.16 * (stones - 0.35) + 0.14 * (lane - 0.3) + 0.06 * (blotch - 0.5)
    # puddles / damp pools in low spots
    puddle = smoothstep(0.60, 0.70, fbm(n, 23, base=5, octaves=4, persistence=0.55)) * (1.0 - box_blur(stones, 1) * 0.5)
    puddle = box_blur(puddle, 2)
    smooth = smooth * (1 - puddle) + 0.92 * puddle
    smooth += 0.25 * crack + 0.30 * seam + 0.30 * box_blur(oil, 2)
    smooth = np.clip(smooth, 0.05, 0.96)
    metal = np.zeros((n, n), np.float32)
    save(col, "T_Tarmac_BC.png")
    save(nmap, "T_Tarmac_N.png")
    save(gloss_map(metal, smooth, n), "T_Tarmac_G.png")
    save(puddle, "T_Tarmac_Puddle.png")


# ----------------------------------------------------------------------------- ground: concrete paving slabs
def gen_paving(n=1024):
    grain = fbm(n, 31, base=200, octaves=2, persistence=0.6)
    mid = fbm(n, 32, base=12, octaves=5)
    low = fbm(n, 33, base=5, octaves=4)
    cells = 6                                              # 6 x 6 slabs per tile (4 m tile -> 67 cm slabs)
    cs = n // cells
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    lx = xx % cs
    ly = yy % cs
    d = np.minimum(np.minimum(lx, cs - 1 - lx), np.minimum(ly, cs - 1 - ly))
    joint = np.exp(-(d ** 2) / 6.0)
    joint = np.maximum(joint, np.exp(-((d - 2.2) ** 2) / 3.0) * 0.25)
    # slab id for per-slab tint
    sid = (np.floor(xx / cs) + np.floor(yy / cs) * 3.0)
    slab_tint = 0.96 + 0.08 * ((sid * 0.6180339) % 1.0)
    # hairline cracks in a few slabs
    cr = np.clip(1.0 - np.abs(fbm(n, 35, base=7, octaves=5) - 0.5) * 80.0, 0, 1) * smoothstep(0.55, 0.8, fbm(n, 36, base=2, octaves=3))
    cr = cr * (1 - joint)
    # stains, gum, damp
    stain = box_blur(smoothstep(0.58, 0.85, fbm(n, 37, base=7, octaves=4)), 4)
    gum = (fbm(n, 38, base=220, octaves=1) > 0.972).astype(np.float32)
    gum = box_blur(gum, 1)
    damp = box_blur(smoothstep(0.60, 0.72, fbm(n, 39, base=6, octaves=4)), 3)

    base = np.array([0.50, 0.485, 0.45], np.float32)      # warm concrete
    v = (0.74 + 0.22 * (mid - 0.5) + 0.10 * (grain - 0.5)) * slab_tint
    col = base[None, None, :] * v[..., None]
    col *= (0.92 + 0.14 * low)[..., None]
    col *= (1.0 - 0.16 * stain)[..., None]
    col *= (1.0 - 0.80 * gum)[..., None]
    col *= (1.0 - 0.72 * joint)[..., None]
    col *= (1.0 - 0.6 * cr)[..., None]
    col *= (1.0 - 0.25 * damp)[..., None]

    h = 0.35 * (grain - 0.5) + 0.25 * (mid - 0.5) - 0.9 * joint - 0.5 * cr + 0.03 * slab_tint
    nmap = normal_from_height(h, 5.0)

    smooth = 0.22 + 0.10 * (mid - 0.5) - 0.15 * joint + 0.10 * (1 - slab_tint) * 2
    smooth = smooth * (1 - damp) + 0.88 * damp
    smooth = np.clip(smooth, 0.05, 0.95)
    save(col, "T_Paving_BC.png")
    save(nmap, "T_Paving_N.png")
    save(gloss_map(np.zeros((n, n), np.float32), smooth, n), "T_Paving_G.png")
    save(damp, "T_Paving_Puddle.png")


# ----------------------------------------------------------------------------- ground: sand
def gen_sand(n=1024):
    r = np.random.default_rng(41)
    g1 = fbm(n, 42, base=256, octaves=2, persistence=0.65)
    mid = fbm(n, 43, base=10, octaves=4)
    low = fbm(n, 44, base=4, octaves=4)
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    warp = fbm(n, 45, base=5, octaves=4) * 14.0
    # wind ripples running roughly along the u axis, periodic in both directions
    k = 2 * np.pi * 23 / n
    ripple = 0.5 + 0.5 * np.sin(yy * k + warp + 2.0 * np.sin(xx * 2 * np.pi * 2 / n))
    ripple2 = 0.5 + 0.5 * np.sin(yy * k * 2.02 + warp * 1.7 + xx * 0.012)
    rip = 0.72 * ripple + 0.28 * ripple2
    grain = r.random((n, n)).astype(np.float32)
    grain = box_blur(grain, 0) * 0.6 + box_blur(grain, 1) * 0.4

    base = np.array([0.79, 0.70, 0.55], np.float32)
    v = 0.86 + 0.10 * (mid - 0.5) + 0.08 * (low - 0.5) + 0.07 * (rip - 0.5) + 0.07 * (g1 - 0.5) + 0.05 * (grain - 0.5)
    col = base[None, None, :] * v[..., None]
    col[..., 2] *= 0.97
    # darker damp patches and tiny shell/dark grain specks
    damp = box_blur(smoothstep(0.60, 0.80, fbm(n, 46, base=5, octaves=4)), 3)
    col *= (1.0 - 0.16 * damp)[..., None]
    col *= (1.0 - 0.22 * (fbm(n, 47, base=250, octaves=1) > 0.975)).astype(np.float32)[..., None]

    h = 0.45 * gap(rip) + 0.18 * (grain - 0.5) + 0.12 * (mid - 0.5)
    nmap = normal_from_height(h, 5.0)
    smooth = np.clip(0.08 + 0.06 * (1 - damp) + 0.35 * damp, 0, 1)
    save(col, "T_Sand_BC.png")
    save(nmap, "T_Sand_N.png")
    save(gloss_map(np.zeros((n, n), np.float32), smooth, n), "T_Sand_G.png")


def gap(x):
    return x - np.mean(x)


# ----------------------------------------------------------------------------- facades / buildings
def upgrade_facade(bc, e, out_name, wall_smooth=0.28, glass_smooth=0.93, glass_metal=0.62,
                   frame_smooth=0.42, lit_glass_smooth=0.80, grime=0.55, glass_tint=(0.35, 0.55, 0.62),
                   wall_gain=1.0, n_strength=5.5, is_storefront=False):
    """Re-renders a flat v0.3.2 facade/tile as a realistic PBR set that keeps its exact layout."""
    n = bc.shape[0]
    bc = resize(bc, 1024) if n < 1024 else bc
    e = resize(e, 1024) if e.shape[0] < 1024 else e
    n = 1024
    luma = bc @ np.array([0.299, 0.587, 0.114], np.float32)
    el = e.max(2)
    mn = bc.min(2)
    mx = bc.max(2)
    chroma = mx - mn

    # ---- layout masks from the old texture
    lit = smoothstep(0.06, 0.22, box_blur(el, 1))
    if is_storefront:
        glass = smoothstep(0.34, 0.52, luma) * (1 - smoothstep(0.86, 0.96, mn))
        glass = box_blur(np.clip(glass, 0, 1), 2)
    else:
        glass_raw = ((luma < 0.56) & (bc[..., 2] >= bc[..., 0] - 0.03)).astype(np.float32)
        glass = box_blur(glass_raw, 2)
    glass = np.clip(np.maximum(glass, lit), 0, 1)
    frame = ((mn > 0.74) & (chroma < 0.17)).astype(np.float32)
    if is_storefront:
        frame = np.clip(frame + box_blur(((mn > 0.80) & (chroma < 0.10)).astype(np.float32), 1), 0, 1)
    frame = box_blur(frame, 1)
    wall = np.clip(1.0 - glass - frame, 0, 1)

    # ---- procedural detail noises (tileable, world scale)
    fine = fbm(n, 101, base=180, octaves=2, persistence=0.6)
    mid = fbm(n, 102, base=18, octaves=4)
    low = fbm(n, 103, base=5, octaves=4)
    streak_noise = fbm(n, 104, base=40, octaves=3)

    # ---- smoothed flat colours from the old texture (layout palette)
    sm = lambda a, r: np.stack([box_blur(a[..., c], r) for c in range(3)], -1)
    bc_soft = sm(bc, 5)
    glass_col = sm(bc, 7)
    frame_col = sm(bc * np.clip(frame, 0, 1)[..., None], 6) / (box_blur(frame, 6)[..., None] + 0.02)
    frame_col = np.clip(frame_col, 0, 1)
    wall_col = sm(bc * wall[..., None], 9) / (box_blur(wall, 9)[..., None] + 0.02)
    wall_col = np.clip(wall_col, 0, 1)

    # ---- new wall: stucco grain + sun bleach + grime + AO
    w = 0.80 + 0.26 * (mid - 0.5) + 0.14 * (fine - 0.5) + 0.22 * (low - 0.5)
    w = w * wall_gain
    new_wall = wall_col * w[..., None]
    # stucco pitting normalised to keep colour
    # grime streaks below frames and sills, stronger under glass
    src = np.clip(frame * 0.55 + glass * 0.75, 0, 1)
    streak = down_streak(src, 46)
    streak = streak * (0.45 + 0.75 * streak_noise)
    new_wall *= (1.0 - grime * 0.42 * streak)[..., None]
    # dark AO halo around openings
    ao_edge = np.clip(box_blur(src, 7) * 1.35 - src, 0, 1)
    new_wall *= (1.0 - 0.42 * ao_edge)[..., None]
    # large weathering with faint vertical water marks
    vstreak = (fbm(n, 105, base=48, octaves=2) - 0.5)
    vstreak = box_blur(vstreak[:, ::1], 0)
    new_wall *= (1.0 + 0.07 * (low - 0.5) + 0.04 * vstreak)[..., None]

    # ---- new trim / frame: painted stucco, bevel AO
    new_frame = frame_col * (0.86 + 0.22 * (fine - 0.5) * 0.6 + 0.16 * (mid - 0.5) + 0.10 * (low - 0.5))[..., None]
    new_frame *= (1.0 - grime * 0.22 * streak)[..., None]
    # bottom lip of the frame catches dirt
    below = np.roll(frame, 2, axis=0) - frame
    new_frame *= (1.0 - 0.18 * np.clip(below, 0, 1))[..., None]

    # ---- new glass: gradient sky reflection, blinds, per-window variance, lit rooms
    yy = np.linspace(0, 1, n, dtype=np.float32)[:, None] * np.ones((1, n), np.float32)
    cell = fbm(n, 106, base=16, octaves=2)            # per-window-ish variance
    blind = 0.5 + 0.5 * np.sin(yy * 2 * np.pi * 70.0)  # fine blinds slats
    blind = box_blur(blind.astype(np.float32), 1)
    base_glass = np.array(glass_tint, np.float32)
    dark = base_glass[None, None, :] * (0.30 + 0.22 * (cell - 0.5))[..., None] * (0.82 + 0.36 * (1 - yy))[..., None]
    # hold the original glass hue a little
    orig = np.clip(glass_col, 0, 1)
    dark = dark * 0.72 + orig * np.array([0.45, 0.55, 0.58], np.float32) * 0.55
    dark *= (0.90 + 0.12 * blind * (cell > 0.5))[..., None]
    # diagonal soft reflection streak across the panes
    refl = np.clip(1.0 - np.abs(((np.arange(n, dtype=np.float32)[None, :] + np.arange(n, dtype=np.float32)[:, None] * 0.6) % (n * 0.5)) / (n * 0.5) - 0.35) * 7.0, 0, 1)
    dark += refl[..., None] * np.array([0.10, 0.13, 0.17], np.float32) * 0.55

    # lit rooms: warm gradient, brighter top (ceiling lamp), slight colour variance
    lit_noise = fbm(n, 107, base=20, octaves=2)
    warm = np.array([1.0, 0.74, 0.45], np.float32)[None, None, :] * (0.70 + 0.42 * (0.35 + yy * 0.75) + 0.26 * (lit_noise - 0.5))[..., None]
    warm = warm * (0.86 + 0.14 * blind)[..., None] * np.array([1.0, 0.95, 0.86], np.float32)
    lit_soft = np.clip(lit, 0, 1)
    new_glass = dark * (1 - lit_soft[..., None]) + warm * lit_soft[..., None]

    # ---- composite
    comp = new_wall * wall[..., None]
    comp = comp * (1 - np.clip(frame, 0, 1)[..., None]) + new_frame * np.clip(frame, 0, 1)[..., None]
    gfrac = np.clip(glass, 0, 1)
    frame_vis = np.clip(frame - glass, 0, 1)
    comp = comp / (wall[..., None] + frame_vis[..., None] + 1e-4) if False else comp
    comp = new_wall * wall[..., None] + new_frame * frame_vis[..., None]
    comp = comp * (1 - gfrac[..., None]) + new_glass * gfrac[..., None]
    comp = np.clip(comp, 0, 1)

    # ---- emission: soft warm rooms only where the old texture was lit
    e_col = sm(np.clip(e * 3.2, 0, 1), 3) if False else np.clip(e / (el[..., None] + 1e-4) * 0 + np.array([1.0, 0.78, 0.5], np.float32), 0, 1)
    emap = np.clip(lit, 0, 1)[..., None] * np.array([1.0, 0.74, 0.46], np.float32)[None, None, :] * (0.55 + 0.45 * (0.3 + yy * 0.8))[..., None]
    emap = emap * (0.85 + 0.3 * (lit_noise - 0.5))[..., None] * (1.0 - 0.18 * (1 - blind) * (glass > 0.5))[..., None]

    # ---- normal: trim raised, glass recessed, stucco micro relief
    rim = np.clip(box_blur(frame, 3) - box_blur(glass, 3), 0, 1)
    h = 0.62 * box_blur(frame, 2) - 0.95 * box_blur(glass, 3) + 0.30 * rim
    h += 0.10 * (fine - 0.5) + 0.08 * (mid - 0.5)
    # sill shadow line at the bottom of every glass opening
    h -= 0.25 * np.clip(np.roll(glass, 3, axis=0) - glass, 0, 1)
    nmap = normal_from_height(h, n_strength)

    # ---- metallic/smoothness
    metal = glass_metal * np.clip(glass - lit, 0, 1)
    smooth = (glass_smooth * np.clip(glass - lit, 0, 1) + lit_glass_smooth * np.clip(lit, 0, 1)
              + frame_smooth * frame_vis + wall_smooth * wall)
    smooth *= (0.90 + 0.20 * (mid - 0.5))
    smooth *= (1.0 - 0.45 * np.clip(streak * grime, 0, 1)) * (1.0 - 0.30 * ao_edge)
    smooth = np.clip(smooth, 0.04, 0.97)
    metal = np.clip(metal * (1.0 - 0.2 * streak), 0, 1)

    save(comp, out_name + "_BC.png")
    save(nmap, out_name + "_N.png")
    save(gloss_map(metal, smooth, n), out_name + "_G.png")
    save(emap, out_name + "_E.png")


def run_facades():
    ids = ["coral", "tides", "palms", "aurora", "miramar", "neptune", "solana", "veranda", "starlite", "flamingo", "breakwater", "oceana"]
    for i, fid in enumerate(ids):
        bc = load(os.path.join(TEX, "Facades", "T_Facade_%s_BC.png" % fid))
        e = load(os.path.join(TEX, "Facades", "T_Facade_%s_E.png" % fid))
        # white / pastel hotels take a slightly greyer stucco; pink/coral keep a touch of colour
        is_white = fid in ("miramar", "starlite")
        upgrade_facade(bc, e, "F_%s" % fid,
                       wall_smooth=0.30 if is_white else 0.25,
                       glass_tint=(0.30, 0.50, 0.60) if not is_white else (0.34, 0.52, 0.62),
                       wall_gain=1.0, grime=0.62)
        print("facade", fid)


def run_storefronts():
    for st in ["cafe", "boutique", "lobby", "bar", "icecream"]:
        bc = load(os.path.join(TEX, "Storefronts", "T_Storefront_%s_BC.png" % st))
        e = load(os.path.join(TEX, "Storefronts", "T_Storefront_%s_E.png" % st))
        upgrade_facade(bc, e, "S_%s" % st, wall_smooth=0.38, glass_smooth=0.86, glass_metal=0.18,
                       frame_smooth=0.45, lit_glass_smooth=0.8, grime=0.35, wall_gain=1.0,
                       n_strength=4.0, is_storefront=True)
        print("storefront", st)


def run_buildings():
    glass_defs = [("glass_blue", "P_Glass_Blue", (0.20, 0.36, 0.54)), ("glass_teal", "P_Glass_Teal", (0.14, 0.44, 0.48)),
                  ("glass_dark", "P_Glass_Dark", (0.12, 0.17, 0.27)), ("glass_slate", "P_Glass_Slate", (0.30, 0.30, 0.46))]
    for out_id, src, tint in glass_defs:
        bc = load(os.path.join(TEX, "Procedural", src + ".png"))
        e = load(os.path.join(TEX, "Procedural", src + "_E.png"))
        upgrade_facade(bc, e, "B_%s" % out_id, wall_smooth=0.55, glass_smooth=0.94, glass_metal=0.80,
                       frame_smooth=0.55, lit_glass_smooth=0.82, grime=0.22, glass_tint=tint,
                       wall_gain=1.0, n_strength=5.0)
        print("tower", out_id)
    for out_id, src in [("office_cream", "P_Office_Cream"), ("office_coral", "P_Office_Coral"), ("brick", "P_Brick")]:
        bc = load(os.path.join(TEX, "Procedural", src + ".png"))
        e = load(os.path.join(TEX, "Procedural", src + "_E.png"))
        upgrade_facade(bc, e, "B_%s" % out_id, wall_smooth=0.20, glass_smooth=0.93, glass_metal=0.62,
                       frame_smooth=0.40, lit_glass_smooth=0.82, grime=0.55, glass_tint=(0.26, 0.44, 0.58),
                       wall_gain=1.0, n_strength=5.5)
        print("tile", out_id)


def run_paving_panel():
    # P_ConcretePanel upgrade (precast concrete panels, seams, stains)
    n = 1024
    fine = fbm(n, 201, base=170, octaves=2)
    mid = fbm(n, 202, base=14, octaves=4)
    low = fbm(n, 203, base=5, octaves=4)
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    seam_x = np.exp(-((np.minimum(xx % 256, 256 - (xx % 256))) ** 2) / 4.0)
    seam_y = np.exp(-((np.minimum(yy % 256, 256 - (yy % 256))) ** 2) / 4.0)
    seam = np.clip(seam_x + seam_y, 0, 1)
    streak = down_streak(seam_x * (0.4 + 0.6 * fbm(n, 204, base=30, octaves=3)), 70)
    v = 0.86 + 0.22 * (mid - 0.5) + 0.12 * (fine - 0.5) + 0.16 * (low - 0.5)
    col = np.array([0.70, 0.69, 0.66], np.float32)[None, None, :] * v[..., None]
    col *= (1.0 - 0.55 * seam)[..., None] * (1.0 - 0.30 * streak)[..., None]
    col *= (1.0 - 0.22 * box_blur(smoothstep(0.6, 0.85, fbm(n, 205, base=6, octaves=4)), 4))[..., None]
    h = 0.12 * (fine - 0.5) + 0.10 * (mid - 0.5) - 0.7 * seam
    save(col, "B_concrete_panel_BC.png")
    save(normal_from_height(h, 5.0), "B_concrete_panel_N.png")
    save(gloss_map(np.zeros((n, n), np.float32), np.clip(0.24 + 0.10 * (mid - 0.5) - 0.12 * seam, 0.04, 0.9), n), "B_concrete_panel_G.png")


if __name__ == "__main__":
    what = sys.argv[1] if len(sys.argv) > 1 else "all"
    if what in ("all", "ground"):
        gen_tarmac()
        gen_paving()
        gen_sand()
        print("ground done")
    if what in ("all", "facades"):
        run_facades()
    if what in ("all", "storefronts"):
        run_storefronts()
    if what in ("all", "buildings"):
        run_buildings()
        run_paving_panel()
    print("textures written to", OUT)
